using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Animasi prosedural dan VFX sederhana untuk Enemy tanpa mengubah root transform/collider:
/// - Walk bobbing/hop, tilt/wobble, squash & stretch ringan pada child visualRoot
/// - Partikel debu langkah kaki berkala (otomatis lebih terasa pada Swarm/Shielded/Elite/Boss)
/// - Coroutine Attack Lunge (anticipation -> terjangan ke tembok -> impact damage + VFX + micro camera shake -> kembali)
/// - Seluruh coroutine berhenti bersih saat musuh mati, terkena Root, atau stage berakhir (GameOver / Victory).
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemyVisualAnimator : MonoBehaviour
{
    [Header("Visual Hierarchy (Hanya Child Visual, Bukan Root)")]
    [Tooltip("Child transform tempat SpriteRenderer musuh berada. Jika kosong, akan dibuat otomatis dari SpriteRenderer root.")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private SpriteRenderer visualSpriteRenderer;

    [Header("Walk Animation (Bobbing, Tilt, Squash & Stretch)")]
    [SerializeField, Min(0.1f)] private float baseBobSpeed = 7.5f;
    [SerializeField, Min(0f)] private float baseBobHeight = 0.085f;
    [SerializeField, Range(0f, 20f)] private float baseTiltAngle = 5f;
    [SerializeField] private bool enableSquashStretch = true;
    [SerializeField, Range(0f, 0.25f)] private float walkSquashAmount = 0.065f;
    [SerializeField, Min(1f)] private float idleReturnLerpSpeed = 12f;

    [Header("Footstep Dust VFX")]
    [SerializeField] private bool enableFootstepDust = true;
    [SerializeField, Min(0.08f)] private float baseDustInterval = 0.42f;
    [SerializeField] private Color dustColor = new Color(0.76f, 0.72f, 0.64f, 0.55f);

    [Header("Attack Lunge & Impact")]
    [SerializeField, Min(0.02f)] private float anticipationDuration = 0.10f;
    [SerializeField, Min(0.02f)] private float strikeDuration = 0.065f;
    [SerializeField, Min(0.04f)] private float recoveryDuration = 0.16f;
    [SerializeField, Min(0f)] private float anticipationBackOffset = 0.18f;
    [SerializeField, Min(0f)] private float lungeStrikeDistance = 0.42f;
    [SerializeField] private bool enableImpactVfx = true;
    [SerializeField] private bool enableMicroCameraShake = true;

    private static Sprite cachedSoftCircleSprite;
    private static Sprite cachedImpactFlashSprite;

    private Enemy enemy;
    private EnemyHitFeedback hitFeedback;
    private WaveManager waveManager;

    private Vector3 baseLocalPos;
    private Quaternion baseLocalRot;
    private Vector3 baseLocalScale = Vector3.one;

    private float walkPhase;
    private float dustTimer;
    private bool isLunging;
    private bool isStageEnded;
    private Coroutine attackLungeCoroutine;

    // Nilai animasi per-frame (sebelum dikalikan HitFeedback punch)
    private Vector3 animLocalPos;
    private Quaternion animLocalRot = Quaternion.identity;
    private Vector3 animLocalScale = Vector3.one;

    public Transform VisualRoot => visualRoot;
    public SpriteRenderer VisualSpriteRenderer => visualSpriteRenderer;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        waveManager = FindFirstObjectByType<WaveManager>();

        EnsureVisualRoot();

        // Acak fase awal agar musuh dalam wave tidak melompat seragam persis bersamaan
        walkPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        dustTimer = UnityEngine.Random.Range(0.05f, baseDustInterval * 0.6f);
    }

    private void Start()
    {
        // Ambil EnemyHitFeedback setelah semua Awake() selesai agar punch scale menyatu mulus di visualRoot
        if (hitFeedback == null)
        {
            hitFeedback = GetComponent<EnemyHitFeedback>();
        }
    }

    private void OnEnable()
    {
        if (enemy != null)
        {
            enemy.OnAttackRequested += HandleAttackRequested;
            enemy.OnDied += HandleEnemyDied;
        }

        if (waveManager == null)
        {
            waveManager = FindFirstObjectByType<WaveManager>();
        }

        if (waveManager != null)
        {
            waveManager.OnGameOver += HandleStageEnded;
            waveManager.OnAllWavesCleared += HandleStageEnded;
        }
    }

    private void OnDisable()
    {
        if (enemy != null)
        {
            enemy.OnAttackRequested -= HandleAttackRequested;
            enemy.OnDied -= HandleEnemyDied;
        }

        if (waveManager != null)
        {
            waveManager.OnGameOver -= HandleStageEnded;
            waveManager.OnAllWavesCleared -= HandleStageEnded;
        }

        StopAllVisualAnimationsAndReset();
    }

    private void Update()
    {
        if (visualRoot == null || enemy == null) return;

        if (enemy.IsDead || isStageEnded)
        {
            if (isLunging) StopAllVisualAnimationsAndReset();
            return;
        }

        if (enemy.IsRooted)
        {
            if (isLunging) StopAllVisualAnimationsAndReset();
            ReturnSmoothlyToBase();
            ApplyAnimatedTransform();
            return;
        }

        if (!isLunging)
        {
            if (enemy.IsMoving)
            {
                UpdateWalkAnimation();
            }
            else
            {
                ReturnSmoothlyToBase();
            }
        }

        ApplyAnimatedTransform();
    }

    #region Visual Root Setup

    private void EnsureVisualRoot()
    {
        if (visualRoot != null)
        {
            if (visualSpriteRenderer == null)
            {
                visualSpriteRenderer = visualRoot.GetComponentInChildren<SpriteRenderer>();
            }
        }
        else
        {
            Transform existingChild = transform.Find("VisualRoot");
            if (existingChild != null)
            {
                visualRoot = existingChild;
                visualSpriteRenderer = existingChild.GetComponentInChildren<SpriteRenderer>();
            }
            else if (TryGetComponent<SpriteRenderer>(out SpriteRenderer rootSr))
            {
                // Pindahkan visual dari root ke child VisualRoot agar animasi tidak menggeser root/collider
                GameObject childObj = new GameObject("VisualRoot");
                childObj.transform.SetParent(transform, false);
                childObj.transform.localPosition = Vector3.zero;
                childObj.transform.localRotation = Quaternion.identity;
                childObj.transform.localScale = Vector3.one;

                SpriteRenderer childSr = childObj.AddComponent<SpriteRenderer>();
                CopySpriteRendererSettings(rootSr, childSr);
                rootSr.enabled = false;

                visualRoot = childObj.transform;
                visualSpriteRenderer = childSr;
            }
            else
            {
                SpriteRenderer childSr = GetComponentInChildren<SpriteRenderer>();
                if (childSr != null && childSr.transform != transform)
                {
                    visualRoot = childSr.transform;
                    visualSpriteRenderer = childSr;
                }
            }
        }

        if (visualRoot != null)
        {
            baseLocalPos = visualRoot.localPosition;
            baseLocalRot = visualRoot.localRotation;
            baseLocalScale = visualRoot.localScale;
            animLocalPos = baseLocalPos;
            animLocalRot = baseLocalRot;
            animLocalScale = baseLocalScale;
        }

        if (enemy != null && visualSpriteRenderer != null)
        {
            enemy.SetVisualSpriteRenderer(visualSpriteRenderer);
        }
    }

    private static void CopySpriteRendererSettings(SpriteRenderer source, SpriteRenderer dest)
    {
        dest.sprite = source.sprite;
        dest.color = source.color;
        dest.flipX = source.flipX;
        dest.flipY = source.flipY;
        dest.drawMode = source.drawMode;
        dest.size = source.size;
        dest.sharedMaterial = source.sharedMaterial;
        dest.sortingLayerID = source.sortingLayerID;
        dest.sortingOrder = source.sortingOrder;
        dest.maskInteraction = source.maskInteraction;
        dest.spriteSortPoint = source.spriteSortPoint;
    }

    #endregion

    #region Walk Animation & Footstep Dust

    private void UpdateWalkAnimation()
    {
        GetTypeWalkTuning(
            out float speedScale,
            out float heightScale,
            out float tiltScale,
            out float dustIntervalScale,
            out float dustSizeScale
        );

        // Skala frekuensi terhadap EffectiveMoveSpeed agar efek Slow otomatis memperlambat langkah
        float moveSpeedFactor = enemy.Data != null && enemy.Data.moveSpeed > 0.01f
            ? Mathf.Clamp(enemy.EffectiveMoveSpeed / enemy.Data.moveSpeed, 0.25f, 2f)
            : 1f;

        float bobFreq = baseBobSpeed * speedScale * moveSpeedFactor;
        walkPhase += Time.deltaTime * bobFreq;

        float sinWave = Mathf.Sin(walkPhase);
        float hopFactor = Mathf.Abs(sinWave);

        // Konversi offset dunia ke lokal visualRoot agar amplitudo konsisten meski root di-scale (mis. 0.25)
        float invRootScaleY = Mathf.Abs(transform.lossyScale.y) > 0.01f ? 1f / Mathf.Abs(transform.lossyScale.y) : 1f;
        float bobY = hopFactor * (baseBobHeight * heightScale) * invRootScaleY;

        animLocalPos = baseLocalPos + new Vector3(0f, bobY, 0f);
        animLocalRot = baseLocalRot * Quaternion.Euler(0f, 0f, sinWave * baseTiltAngle * tiltScale);

        if (enableSquashStretch && walkSquashAmount > 0f)
        {
            // Saat menyentuh tanah (hopFactor ~ 0): sedikit squash; saat puncak langkah (hopFactor ~ 1): sedikit stretch
            float stretchDelta = (hopFactor - 0.5f) * 2f * walkSquashAmount;
            animLocalScale = new Vector3(
                baseLocalScale.x * (1f - stretchDelta * 0.7f),
                baseLocalScale.y * (1f + stretchDelta),
                baseLocalScale.z
            );
        }
        else
        {
            animLocalScale = baseLocalScale;
        }

        if (enableFootstepDust && dustIntervalScale > 0f)
        {
            dustTimer -= Time.deltaTime * moveSpeedFactor;
            if (dustTimer <= 0f)
            {
                SpawnFootstepDust(dustSizeScale);
                dustTimer = baseDustInterval * dustIntervalScale;
            }
        }
    }

    private void ReturnSmoothlyToBase()
    {
        float t = Mathf.Clamp01(Time.deltaTime * idleReturnLerpSpeed);
        animLocalPos = Vector3.Lerp(animLocalPos, baseLocalPos, t);
        animLocalRot = Quaternion.Slerp(animLocalRot, baseLocalRot, t);
        animLocalScale = Vector3.Lerp(animLocalScale, baseLocalScale, t);
    }

    private void ApplyAnimatedTransform()
    {
        float punch = hitFeedback != null ? hitFeedback.CurrentPunchMultiplier : 1f;
        visualRoot.localPosition = animLocalPos;
        visualRoot.localRotation = animLocalRot;
        visualRoot.localScale = animLocalScale * punch;
    }

    private void GetTypeWalkTuning(
        out float speedScale,
        out float heightScale,
        out float tiltScale,
        out float dustIntervalScale,
        out float dustSizeScale)
    {
        EnemyType type = enemy != null && enemy.Data != null ? enemy.Data.enemyType : EnemyType.Grunt;
        switch (type)
        {
            case EnemyType.Swarm:
                speedScale = 1.45f;
                heightScale = 1.35f;
                tiltScale = 1.35f;
                dustIntervalScale = 0.55f;
                dustSizeScale = 0.85f;
                break;

            case EnemyType.Shielded:
                speedScale = 0.68f;
                heightScale = 0.72f;
                tiltScale = 0.70f;
                dustIntervalScale = 0.85f;
                dustSizeScale = 1.35f;
                break;

            case EnemyType.Elite:
                speedScale = 0.65f;
                heightScale = 0.80f;
                tiltScale = 0.65f;
                dustIntervalScale = 0.80f;
                dustSizeScale = 1.50f;
                break;

            case EnemyType.Boss:
                speedScale = 0.56f;
                heightScale = 0.85f;
                tiltScale = 0.55f;
                dustIntervalScale = 0.90f;
                dustSizeScale = 1.90f;
                break;

            case EnemyType.Ranged:
                speedScale = 0.95f;
                heightScale = 0.85f;
                tiltScale = 0.85f;
                dustIntervalScale = 1.35f;
                dustSizeScale = 0.75f;
                break;

            default: // Grunt
                speedScale = 1.0f;
                heightScale = 1.0f;
                tiltScale = 1.0f;
                dustIntervalScale = 1.15f;
                dustSizeScale = 0.95f;
                break;
        }
    }

    private void SpawnFootstepDust(float sizeScale)
    {
        Vector3 footPos = transform.position;
        if (visualSpriteRenderer != null)
        {
            footPos.y = visualSpriteRenderer.bounds.min.y + 0.06f;
        }

        footPos.x += UnityEngine.Random.Range(-0.14f, 0.14f);

        int count = sizeScale >= 1.3f ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            Vector3 spawnPos = footPos + new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), 0f, 0f);
            Vector3 velocity = new Vector3(
                UnityEngine.Random.Range(-0.45f, 0.45f),
                UnityEngine.Random.Range(0.25f, 0.55f),
                0f
            );

            float startSize = UnityEngine.Random.Range(0.16f, 0.24f) * sizeScale;
            SpawnTransientParticle(
                "FootstepDust",
                spawnPos,
                velocity,
                GetSoftCircleSprite(),
                dustColor,
                startSize,
                startSize * 1.9f,
                duration: 0.28f,
                sortingOrder: 0,
                drag: 2.5f
            );
        }
    }

    #endregion

    #region Attack Lunge & Impact VFX

    private void HandleAttackRequested(Enemy attacker, Action applyImpactDamage)
    {
        if (visualRoot == null || enemy == null || enemy.IsDead || enemy.IsRooted || isStageEnded)
        {
            return;
        }

        if (attackLungeCoroutine != null)
        {
            StopCoroutine(attackLungeCoroutine);
            attackLungeCoroutine = null;
        }

        attackLungeCoroutine = StartCoroutine(AttackLungeRoutine(applyImpactDamage));
    }

    private IEnumerator AttackLungeRoutine(Action applyImpactDamage)
    {
        isLunging = true;

        bool isRangedEnemy = enemy.Data != null && enemy.Data.isRanged;
        float invRootScaleY = Mathf.Abs(transform.lossyScale.y) > 0.01f ? 1f / Mathf.Abs(transform.lossyScale.y) : 1f;

        // Skala waktu agar tidak pernah melebihi attackInterval musuh
        float totalTarget = anticipationDuration + strikeDuration + recoveryDuration;
        float timeScale = enemy.AttackInterval > 0.1f && totalTarget > enemy.AttackInterval * 0.85f
            ? (enemy.AttackInterval * 0.85f) / totalTarget
            : 1f;

        float antTime = anticipationDuration * timeScale;
        float strTime = strikeDuration * timeScale;
        float recTime = recoveryDuration * timeScale;

        float backY = (isRangedEnemy ? anticipationBackOffset * 0.65f : anticipationBackOffset) * invRootScaleY;
        float strikeY = (isRangedEnemy ? lungeStrikeDistance * 0.45f : lungeStrikeDistance) * invRootScaleY;

        Vector3 startPos = animLocalPos;
        Quaternion startRot = animLocalRot;
        Vector3 startScale = animLocalScale;

        Vector3 windupPos = baseLocalPos + new Vector3(0f, backY, 0f);
        Quaternion windupRot = baseLocalRot * Quaternion.Euler(0f, 0f, -6f);
        Vector3 windupScale = new Vector3(baseLocalScale.x * 1.12f, baseLocalScale.y * 0.88f, baseLocalScale.z);

        Vector3 strikePos = baseLocalPos + new Vector3(0f, -strikeY, 0f);
        Quaternion strikeRot = baseLocalRot * Quaternion.Euler(0f, 0f, 7f);
        Vector3 strikeScale = new Vector3(baseLocalScale.x * 0.88f, baseLocalScale.y * 1.16f, baseLocalScale.z);

        // Fase 1: Anticipation (sedikit mundur)
        float elapsed = 0f;
        while (elapsed < antTime)
        {
            if (ShouldAbortAnimation())
            {
                StopAllVisualAnimationsAndReset();
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = SmoothOut(Mathf.Clamp01(elapsed / antTime));
            animLocalPos = Vector3.Lerp(startPos, windupPos, t);
            animLocalRot = Quaternion.Slerp(startRot, windupRot, t);
            animLocalScale = Vector3.Lerp(startScale, windupScale, t);
            yield return null;
        }

        // Fase 2: Lunge Strike (menerjang cepat ke arah tembok)
        elapsed = 0f;
        while (elapsed < strTime)
        {
            if (ShouldAbortAnimation())
            {
                StopAllVisualAnimationsAndReset();
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / strTime);
            t = t * t; // Snap cepat saat benturan
            animLocalPos = Vector3.Lerp(windupPos, strikePos, t);
            animLocalRot = Quaternion.Slerp(windupRot, strikeRot, t);
            animLocalScale = Vector3.Lerp(windupScale, strikeScale, t);
            yield return null;
        }

        // Momen Benturan: terapkan damage + VFX impact + micro camera shake
        if (ShouldAbortAnimation())
        {
            StopAllVisualAnimationsAndReset();
            yield break;
        }

        applyImpactDamage?.Invoke();
        TriggerWallImpactEffects();

        // Fase 3: Recovery (kembali mulus ke posisi dasar)
        elapsed = 0f;
        while (elapsed < recTime)
        {
            if (ShouldAbortAnimation())
            {
                StopAllVisualAnimationsAndReset();
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = SmoothOut(Mathf.Clamp01(elapsed / recTime));
            animLocalPos = Vector3.Lerp(strikePos, baseLocalPos, t);
            animLocalRot = Quaternion.Slerp(strikeRot, baseLocalRot, t);
            animLocalScale = Vector3.Lerp(strikeScale, baseLocalScale, t);
            yield return null;
        }

        animLocalPos = baseLocalPos;
        animLocalRot = baseLocalRot;
        animLocalScale = baseLocalScale;
        isLunging = false;
        attackLungeCoroutine = null;
    }

    private void TriggerWallImpactEffects()
    {
        EnemyType type = enemy != null && enemy.Data != null ? enemy.Data.enemyType : EnemyType.Grunt;
        float weightScale = GetImpactWeightScale(type);

        if (enableImpactVfx && enemy != null && enemy.TargetWall != null)
        {
            Vector3 impactPos = new Vector3(
                transform.position.x,
                enemy.TargetWall.transform.position.y + 0.35f,
                0f
            );
            SpawnWallImpactVfx(impactPos, weightScale);
        }

        if (enableMicroCameraShake)
        {
            float shakeIntensity = 0.03f * weightScale;
            float shakeDuration = Mathf.Clamp(0.085f + 0.035f * weightScale, 0.08f, 0.24f);
            CameraMicroShake.Trigger(shakeIntensity, shakeDuration);
        }
    }

    private static float GetImpactWeightScale(EnemyType type)
    {
        switch (type)
        {
            case EnemyType.Boss: return 4.2f;
            case EnemyType.Elite: return 3.0f;
            case EnemyType.Shielded: return 2.0f;
            case EnemyType.Ranged: return 1.1f;
            case EnemyType.Swarm: return 0.8f;
            default: return 1.0f;
        }
    }

    private static void SpawnWallImpactVfx(Vector3 impactPos, float weightScale)
    {
        float sizeMul = Mathf.Lerp(0.85f, 1.85f, Mathf.Clamp01((weightScale - 0.8f) / 3.4f));

        // 1. Slash / impact flash singkat di titik benturan tembok
        Color flashColor = weightScale >= 2f
            ? new Color(1f, 0.72f, 0.26f, 0.95f)
            : new Color(1f, 0.90f, 0.62f, 0.90f);

        SpawnTransientParticle(
            "WallImpactFlash",
            impactPos,
            Vector3.zero,
            GetImpactFlashSprite(),
            flashColor,
            startSize: 0.45f * sizeMul,
            endSize: 1.05f * sizeMul,
            duration: 0.14f,
            sortingOrder: 8,
            drag: 0f,
            randomRotation: true
        );

        // 2. Percikan api & serpihan batu tembok
        int sparkCount = weightScale >= 3f ? 7 : (weightScale >= 2f ? 5 : 4);
        for (int i = 0; i < sparkCount; i++)
        {
            bool isStoneChip = (i % 2 == 0);
            float angleDeg = UnityEngine.Random.Range(20f, 160f);
            float speed = UnityEngine.Random.Range(1.2f, 2.8f) * Mathf.Sqrt(sizeMul);
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector3 velocity = new Vector3(Mathf.Cos(rad) * speed, Mathf.Sin(rad) * speed, 0f);

            Color pColor = isStoneChip
                ? new Color(0.74f, 0.70f, 0.64f, 0.92f)
                : new Color(1f, 0.80f, 0.30f, 0.98f);

            float pSize = (isStoneChip ? 0.14f : 0.11f) * sizeMul;
            SpawnTransientParticle(
                isStoneChip ? "WallStoneChip" : "WallImpactSpark",
                impactPos + new Vector3(UnityEngine.Random.Range(-0.12f, 0.12f), 0f, 0f),
                velocity,
                GetSoftCircleSprite(),
                pColor,
                startSize: pSize,
                endSize: pSize * 0.25f,
                duration: UnityEngine.Random.Range(0.20f, 0.32f),
                sortingOrder: 8,
                drag: 3.5f,
                gravity: isStoneChip ? 5.5f : 1.5f
            );
        }
    }

    #endregion

    #region Cleanup & Lifecycle Safety

    private bool ShouldAbortAnimation()
    {
        return isStageEnded || enemy == null || enemy.IsDead || enemy.IsRooted || visualRoot == null;
    }

    private void HandleEnemyDied(Enemy deadEnemy)
    {
        StopAllVisualAnimationsAndReset();
    }

    private void HandleStageEnded()
    {
        isStageEnded = true;
        StopAllVisualAnimationsAndReset();
    }

    private void StopAllVisualAnimationsAndReset()
    {
        if (attackLungeCoroutine != null)
        {
            StopCoroutine(attackLungeCoroutine);
            attackLungeCoroutine = null;
        }

        isLunging = false;
        animLocalPos = baseLocalPos;
        animLocalRot = baseLocalRot;
        animLocalScale = baseLocalScale;

        if (visualRoot != null)
        {
            visualRoot.localPosition = baseLocalPos;
            visualRoot.localRotation = baseLocalRot;
            visualRoot.localScale = baseLocalScale;
        }
    }

    #endregion

    #region Procedural VFX Helpers & Micro Camera Shake

    private static float SmoothOut(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }

    private static void SpawnTransientParticle(
        string objectName,
        Vector3 position,
        Vector3 velocity,
        Sprite sprite,
        Color color,
        float startSize,
        float endSize,
        float duration,
        int sortingOrder,
        float drag = 0f,
        float gravity = 0f,
        bool randomRotation = false)
    {
        GameObject obj = new GameObject(objectName);
        obj.transform.position = position;
        if (randomRotation)
        {
            obj.transform.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        }

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;

        TransientSpriteVfx vfx = obj.AddComponent<TransientSpriteVfx>();
        vfx.Initialize(sr, velocity, startSize, endSize, duration, drag, gravity);
    }

    private static Sprite GetSoftCircleSprite()
    {
        if (cachedSoftCircleSprite != null) return cachedSoftCircleSprite;

        const int size = 48;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxR = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center) / maxR;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.8f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        cachedSoftCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedSoftCircleSprite;
    }

    private static Sprite GetImpactFlashSprite()
    {
        if (cachedImpactFlashSprite != null) return cachedImpactFlashSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxR = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 delta = (new Vector2(x, y) - center) / maxR;
                float dist = delta.magnitude;
                float core = Mathf.Pow(Mathf.Clamp01(1f - dist * 1.4f), 2.2f);
                float rays = Mathf.Exp(-Mathf.Abs(delta.x) * 9f) * Mathf.Clamp01(1f - dist)
                           + Mathf.Exp(-Mathf.Abs(delta.y) * 9f) * Mathf.Clamp01(1f - dist);
                float alpha = Mathf.Clamp01(core + rays * 0.75f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        cachedImpactFlashSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedImpactFlashSprite;
    }

    private sealed class TransientSpriteVfx : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Vector3 vel;
        private float startSize;
        private float endSize;
        private float duration;
        private float drag;
        private float gravity;
        private float elapsed;
        private Color baseColor;

        public void Initialize(
            SpriteRenderer renderer,
            Vector3 velocity,
            float sizeStart,
            float sizeEnd,
            float lifeDuration,
            float linearDrag,
            float gravityAccel)
        {
            sr = renderer;
            vel = velocity;
            startSize = sizeStart;
            endSize = sizeEnd;
            duration = Mathf.Max(0.03f, lifeDuration);
            drag = linearDrag;
            gravity = gravityAccel;
            baseColor = renderer != null ? renderer.color : Color.white;
            transform.localScale = new Vector3(startSize, startSize, 1f);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (drag > 0f)
            {
                vel = Vector3.Lerp(vel, Vector3.zero, Mathf.Clamp01(drag * Time.deltaTime));
            }

            if (gravity > 0f)
            {
                vel.y -= gravity * Time.deltaTime;
            }

            transform.position += vel * Time.deltaTime;

            float s = Mathf.Lerp(startSize, endSize, t);
            transform.localScale = new Vector3(s, s, 1f);

            if (sr != null)
            {
                Color c = baseColor;
                c.a = baseColor.a * (1f - t);
                sr.color = c;
            }

            if (elapsed >= duration)
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// Helper micro screen-shake ringan yang menempel otomatis di Camera.main dan selalu kembali ke posisi asal.
    /// </summary>
    private sealed class CameraMicroShake : MonoBehaviour
    {
        private static CameraMicroShake instance;
        private Vector3 restLocalPos;
        private float remainingTime;
        private float totalDuration;
        private float currentIntensity;

        public static void Trigger(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f) return;

            if (instance == null)
            {
                Camera cam = Camera.main;
                if (cam == null) return;

                instance = cam.GetComponent<CameraMicroShake>();
                if (instance == null)
                {
                    instance = cam.gameObject.AddComponent<CameraMicroShake>();
                }
            }

            instance.AddShake(intensity, duration);
        }

        private void Awake()
        {
            restLocalPos = transform.localPosition;
        }

        private void OnDisable()
        {
            transform.localPosition = restLocalPos;
            remainingTime = 0f;
            currentIntensity = 0f;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void AddShake(float intensity, float duration)
        {
            if (remainingTime <= 0f)
            {
                restLocalPos = transform.localPosition;
            }

            currentIntensity = Mathf.Min(0.22f, Mathf.Max(currentIntensity, intensity));
            totalDuration = Mathf.Max(totalDuration, duration);
            remainingTime = Mathf.Max(remainingTime, duration);
        }

        private void LateUpdate()
        {
            if (remainingTime <= 0f) return;

            remainingTime -= Time.deltaTime;
            if (remainingTime <= 0f)
            {
                transform.localPosition = restLocalPos;
                currentIntensity = 0f;
                totalDuration = 0f;
                return;
            }

            float decay = totalDuration > 0f ? Mathf.Clamp01(remainingTime / totalDuration) : 0f;
            Vector2 jitter = UnityEngine.Random.insideUnitCircle * (currentIntensity * decay);
            transform.localPosition = restLocalPos + new Vector3(jitter.x, jitter.y, 0f);
        }
    }

    #endregion
}
