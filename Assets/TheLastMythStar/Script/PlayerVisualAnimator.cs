using System.Collections;
using UnityEngine;

/// <summary>
/// Animasi prosedural & VFX untuk Archer (Player) tanpa mengubah root transform/collider:
/// - Aim & Facing ke arah target utama (flipX horizontal pada visualRoot dan/atau rotasi Atan2 pada bowPivot)
/// - Animasi Recoil + Squash & Stretch singkat setiap kali menembak (durasi otomatis menyesuaikan Attack Speed)
/// - VFX Muzzle Flash & String Glow emas singkat di firePoint setiap tembakan
/// - Penguatan Muzzle Flash + partikel aura emas/ungu di sekitar Archer saat Ultimate Reality Marble aktif
/// - Coroutine berhenti bersih saat stage berakhir (GameOver / Victory / Wall hancur).
/// </summary>
[RequireComponent(typeof(PlayerAutoAttack))]
public class PlayerVisualAnimator : MonoBehaviour
{
    [Header("System References")]
    [SerializeField] private PlayerAutoAttack playerAutoAttack;
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private SkillManager skillManager;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private WallHealth wallHealth;

    [Header("Visual Hierarchy (Hanya Child Visual, Bukan Root)")]
    [Tooltip("Child transform tempat SpriteRenderer Archer berada (misal ArcherVisual).")]
    [SerializeField] private Transform visualRoot;
    [Tooltip("Opsional: child pivot busur/tangan untuk rotasi membidik (Atan2) langsung ke target.")]
    [SerializeField] private Transform bowPivot;
    [SerializeField] private SpriteRenderer archerSpriteRenderer;
    [SerializeField] private Transform firePoint;

    [Header("Aim & Facing")]
    [SerializeField] private bool enableHorizontalFlip = true;
    [Tooltip("Centang jika sprite dasar Archer menghadap kanan; matikan jika menghadap kiri.")]
    [SerializeField] private bool spriteDefaultFacesRight = true;
    [SerializeField] private bool mirrorFirePointWithFlip = true;
    [SerializeField, Min(0.01f)] private float flipDeadzoneX = 0.08f;
    [SerializeField] private bool enableSubtleBodyAimTilt = true;
    [SerializeField, Range(0f, 20f)] private float maxBodyTiltAngle = 9f;
    [SerializeField] private float bowRotationOffset = -90f;
    [SerializeField, Min(1f)] private float aimRotateSpeed = 16f;

    [Header("Shoot Recoil (ASPD-Adaptive)")]
    [SerializeField, Min(0.04f)] private float maxRecoilDuration = 0.17f;
    [SerializeField, Min(0f)] private float recoilKickDistance = 0.075f;
    [SerializeField, Range(0f, 0.25f)] private float recoilSquashAmount = 0.11f;

    [Header("Muzzle Flash & Reality Marble Aura VFX")]
    [SerializeField] private bool enableMuzzleFlash = true;
    [SerializeField] private Color normalFlashColor = new Color(1f, 0.90f, 0.45f, 0.95f);
    [SerializeField] private Color normalStringGlowColor = new Color(1f, 0.84f, 0.30f, 0.80f);
    [SerializeField] private Color realityMarbleCoreColor = new Color(1f, 0.95f, 0.62f, 1f);
    [SerializeField] private Color realityMarbleOuterColor = new Color(0.78f, 0.36f, 1f, 0.92f);
    [SerializeField, Min(0.03f)] private float realityMarbleAuraParticleInterval = 0.085f;

    private static Sprite cachedMuzzleFlareSprite;
    private static Sprite cachedSoftGlowSprite;
    private static Sprite cachedStringGlowSprite;

    private Vector3 baseVisualLocalPos;
    private Quaternion baseVisualLocalRot = Quaternion.identity;
    private Vector3 baseVisualLocalScale = Vector3.one;
    private Quaternion baseBowLocalRot = Quaternion.identity;
    private Vector3 baseFirePointLocalPos;

    private Coroutine recoilCoroutine;
    private Vector3 recoilOffsetLocal;
    private Vector3 recoilScaleMul = Vector3.one;
    private float currentBodyTiltZ;
    private float currentBowAngleZ;
    private float auraParticleTimer;
    private bool isStageEnded;
    private bool isFacingLeft;

    private bool IsRealityMarbleActive =>
        skillManager != null &&
        skillManager.UltimateSkill != null &&
        skillManager.UltimateSkill.IsActive;

    private void Awake()
    {
        ResolveReferences();
        CacheBaseTransforms();
    }

    private void OnEnable()
    {
        ResolveReferences();

        if (playerAutoAttack != null)
        {
            playerAutoAttack.OnAttackFired += HandleAttackFired;
        }

        if (wallHealth != null)
        {
            wallHealth.OnWallDestroyed += HandleStageEnded;
        }

        if (waveManager != null)
        {
            waveManager.OnGameOver += HandleStageEnded;
            waveManager.OnAllWavesCleared += HandleStageEnded;
        }
    }

    private void OnDisable()
    {
        if (playerAutoAttack != null)
        {
            playerAutoAttack.OnAttackFired -= HandleAttackFired;
        }

        if (wallHealth != null)
        {
            wallHealth.OnWallDestroyed -= HandleStageEnded;
        }

        if (waveManager != null)
        {
            waveManager.OnGameOver -= HandleStageEnded;
            waveManager.OnAllWavesCleared -= HandleStageEnded;
        }

        StopRecoilAndResetVisuals();
    }

    private void Update()
    {
        if (visualRoot == null) return;

        if (isStageEnded || IsStageOver())
        {
            if (!isStageEnded) HandleStageEnded();
            return;
        }

        UpdateAimAndFacing();
        ApplyVisualTransform();
        UpdateRealityMarbleAuraParticles();
    }

    #region Setup & Resolution

    private void ResolveReferences()
    {
        if (playerAutoAttack == null) playerAutoAttack = GetComponent<PlayerAutoAttack>();
        if (playerStats == null) playerStats = GetComponent<PlayerStats>();
        if (skillManager == null)
        {
            skillManager = GetComponent<SkillManager>();
            if (skillManager == null) skillManager = FindFirstObjectByType<SkillManager>();
        }
        if (wallHealth == null)
        {
            wallHealth = GetComponent<WallHealth>();
            if (wallHealth == null) wallHealth = FindFirstObjectByType<WallHealth>();
        }
        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();

        if (archerSpriteRenderer == null && playerAutoAttack != null && playerAutoAttack.ArcherRenderer != null)
        {
            archerSpriteRenderer = playerAutoAttack.ArcherRenderer;
        }

        if (visualRoot == null)
        {
            if (archerSpriteRenderer != null && archerSpriteRenderer.transform != transform)
            {
                visualRoot = archerSpriteRenderer.transform;
            }
            else
            {
                Transform archerChild = transform.Find("ArcherVisual");
                if (archerChild != null)
                {
                    visualRoot = archerChild;
                    if (archerSpriteRenderer == null)
                    {
                        archerSpriteRenderer = archerChild.GetComponent<SpriteRenderer>();
                    }
                }
            }
        }
        else if (archerSpriteRenderer == null)
        {
            archerSpriteRenderer = visualRoot.GetComponentInChildren<SpriteRenderer>();
        }

        if (firePoint == null)
        {
            if (playerAutoAttack != null && playerAutoAttack.FirePoint != null && playerAutoAttack.FirePoint != transform)
            {
                firePoint = playerAutoAttack.FirePoint;
            }
            else
            {
                firePoint = transform.Find("FirePoint");
            }
        }
    }

    private void CacheBaseTransforms()
    {
        if (visualRoot != null)
        {
            baseVisualLocalPos = visualRoot.localPosition;
            baseVisualLocalRot = visualRoot.localRotation;
            baseVisualLocalScale = visualRoot.localScale;
        }

        if (bowPivot != null)
        {
            baseBowLocalRot = bowPivot.localRotation;
            currentBowAngleZ = bowPivot.localEulerAngles.z;
        }

        if (firePoint != null)
        {
            baseFirePointLocalPos = firePoint.localPosition;
        }
    }

    private bool IsStageOver()
    {
        if (wallHealth != null && wallHealth.IsDestroyed) return true;

        if (waveManager != null)
        {
            WaveState state = waveManager.CurrentState;
            return state == WaveState.GameOver || state == WaveState.Victory;
        }

        return false;
    }

    #endregion

    #region Aim & Facing

    private void UpdateAimAndFacing()
    {
        Enemy target = playerAutoAttack != null ? playerAutoAttack.CurrentPrimaryTarget : null;
        float lerpT = Mathf.Clamp01(Time.deltaTime * aimRotateSpeed);

        if (target == null || target.IsDead)
        {
            currentBodyTiltZ = Mathf.Lerp(currentBodyTiltZ, 0f, lerpT);
            if (bowPivot != null)
            {
                bowPivot.localRotation = Quaternion.Slerp(bowPivot.localRotation, baseBowLocalRot, lerpT);
                currentBowAngleZ = bowPivot.localEulerAngles.z;
            }
            return;
        }

        Vector3 aimOrigin = bowPivot != null
            ? bowPivot.position
            : (visualRoot != null ? visualRoot.position : transform.position);
        Vector2 toTarget = (Vector2)(target.transform.position - aimOrigin);

        // 1. Flip horizontal menghadap kiri/kanan sesuai posisi X target relatif terhadap Archer
        if (enableHorizontalFlip && archerSpriteRenderer != null && Mathf.Abs(toTarget.x) > flipDeadzoneX)
        {
            isFacingLeft = toTarget.x < 0f;
            archerSpriteRenderer.flipX = spriteDefaultFacesRight ? isFacingLeft : !isFacingLeft;

            if (mirrorFirePointWithFlip && firePoint != null && Mathf.Abs(baseFirePointLocalPos.x) > 0.001f)
            {
                float signedX = Mathf.Abs(baseFirePointLocalPos.x) * (isFacingLeft ? -1f : 1f);
                firePoint.localPosition = new Vector3(signedX, baseFirePointLocalPos.y, baseFirePointLocalPos.z);
            }
        }

        // 2. Rotasi bowPivot (Atan2) jika ada, atau kemiringan halus tubuh Archer saat membidik
        if (bowPivot != null && toTarget.sqrMagnitude > 0.0001f)
        {
            float desiredAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg + bowRotationOffset;
            currentBowAngleZ = Mathf.LerpAngle(currentBowAngleZ, desiredAngle, lerpT);
            bowPivot.localRotation = Quaternion.Euler(0f, 0f, currentBowAngleZ);
            currentBodyTiltZ = Mathf.Lerp(currentBodyTiltZ, 0f, lerpT);
        }
        else if (enableSubtleBodyAimTilt && toTarget.sqrMagnitude > 0.0001f)
        {
            // Kemiringan tubuh halus mengarah ke sisi target di lane (-X = miring kiri +Z, +X = miring kanan -Z)
            float normalizedX = Mathf.Clamp(toTarget.x / Mathf.Max(1.5f, Mathf.Abs(toTarget.y) + 1.5f), -1f, 1f);
            float targetTilt = -normalizedX * maxBodyTiltAngle;
            currentBodyTiltZ = Mathf.Lerp(currentBodyTiltZ, targetTilt, lerpT);
        }
    }

    private void ApplyVisualTransform()
    {
        visualRoot.localPosition = baseVisualLocalPos + recoilOffsetLocal;
        visualRoot.localRotation = baseVisualLocalRot * Quaternion.Euler(0f, 0f, currentBodyTiltZ);
        visualRoot.localScale = new Vector3(
            baseVisualLocalScale.x * recoilScaleMul.x,
            baseVisualLocalScale.y * recoilScaleMul.y,
            baseVisualLocalScale.z
        );
    }

    #endregion

    #region Shoot Recoil & Muzzle Flash VFX

    private void HandleAttackFired(Enemy primaryTarget)
    {
        if (isStageEnded || visualRoot == null) return;

        Vector3 originPos = firePoint != null ? firePoint.position : visualRoot.position;
        Vector2 aimDir = (primaryTarget != null && !primaryTarget.IsDead)
            ? ((Vector2)(primaryTarget.transform.position - originPos)).normalized
            : Vector2.up;

        if (aimDir.sqrMagnitude < 0.0001f) aimDir = Vector2.up;

        // Pastikan facing langsung tersinkron pada frame tembakan
        if (enableHorizontalFlip && archerSpriteRenderer != null && Mathf.Abs(aimDir.x) > 0.05f)
        {
            isFacingLeft = aimDir.x < 0f;
            archerSpriteRenderer.flipX = spriteDefaultFacesRight ? isFacingLeft : !isFacingLeft;
        }

        // Jalankan animasi Recoil + Squash & Stretch yang menyesuaikan Attack Speed
        if (recoilCoroutine != null)
        {
            StopCoroutine(recoilCoroutine);
            recoilCoroutine = null;
        }
        recoilCoroutine = StartCoroutine(ShootRecoilRoutine(aimDir));

        // Munculkan Muzzle Flash & String Glow di ujung busur (firePoint)
        if (enableMuzzleFlash)
        {
            SpawnMuzzleFlashVfx(originPos, aimDir, IsRealityMarbleActive);
        }
    }

    private IEnumerator ShootRecoilRoutine(Vector2 aimDirection)
    {
        bool ultActive = IsRealityMarbleActive;
        float interval = playerStats != null ? playerStats.AttackInterval : 0.8f;

        // Durasi otomatis memendek mengikuti Attack Speed agar tidak bertumpuk saat Reality Marble / Phantom Stack tinggi
        float totalDuration = Mathf.Clamp(interval * 0.58f, 0.055f, maxRecoilDuration);
        float kickDuration = totalDuration * 0.28f;
        float recoverDuration = totalDuration - kickDuration;

        float kickScale = ultActive ? 1.25f : 1f;
        float squash = recoilSquashAmount * (ultActive ? 1.20f : 1f);

        Vector2 recoilDir = (-aimDirection * 0.65f + Vector2.down * 0.35f).normalized;
        Vector3 peakOffset = new Vector3(
            recoilDir.x * recoilKickDistance * kickScale,
            recoilDir.y * recoilKickDistance * kickScale,
            0f
        );
        Vector3 peakScaleMul = new Vector3(1f + squash, 1f - squash * 0.9f, 1f);

        Vector3 startOffset = recoilOffsetLocal;
        Vector3 startScaleMul = recoilScaleMul;

        // Fase 1: Hentakan recoil singkat ke belakang/bawah
        float elapsed = 0f;
        while (elapsed < kickDuration)
        {
            if (isStageEnded || visualRoot == null)
            {
                StopRecoilAndResetVisuals();
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = SmoothOut(Mathf.Clamp01(elapsed / kickDuration));
            recoilOffsetLocal = Vector3.Lerp(startOffset, peakOffset, t);
            recoilScaleMul = Vector3.Lerp(startScaleMul, peakScaleMul, t);
            yield return null;
        }

        // Fase 2: Kembali lentur ke posisi & skala normal
        elapsed = 0f;
        while (elapsed < recoverDuration)
        {
            if (isStageEnded || visualRoot == null)
            {
                StopRecoilAndResetVisuals();
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = SmoothOut(Mathf.Clamp01(elapsed / recoverDuration));
            recoilOffsetLocal = Vector3.Lerp(peakOffset, Vector3.zero, t);
            recoilScaleMul = Vector3.Lerp(peakScaleMul, Vector3.one, t);
            yield return null;
        }

        recoilOffsetLocal = Vector3.zero;
        recoilScaleMul = Vector3.one;
        recoilCoroutine = null;
    }

    private void SpawnMuzzleFlashVfx(Vector3 muzzlePos, Vector2 aimDir, bool ultActive)
    {
        float aimAngle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg - 90f;
        float sizeScale = ultActive ? 1.48f : 1.0f;

        // 1. Muzzle Flash cahaya emas utama di ujung busur
        SpawnTransientVfx(
            "BowMuzzleFlash",
            muzzlePos + (Vector3)(aimDir * 0.08f),
            aimAngle,
            Vector3.zero,
            GetMuzzleFlareSprite(),
            ultActive ? realityMarbleCoreColor : normalFlashColor,
            startScale: new Vector3(0.42f, 0.56f, 1f) * sizeScale,
            endScale: new Vector3(0.75f, 0.95f, 1f) * sizeScale,
            duration: ultActive ? 0.11f : 0.085f,
            sortingOrder: 8
        );

        // 2. String Glow tipis melintang di sekitar titik lepas panah
        SpawnTransientVfx(
            "BowStringGlow",
            muzzlePos,
            aimAngle,
            Vector3.zero,
            GetStringGlowSprite(),
            ultActive ? realityMarbleOuterColor : normalStringGlowColor,
            startScale: new Vector3(0.55f, 0.16f, 1f) * sizeScale,
            endScale: new Vector3(0.88f, 0.06f, 1f) * sizeScale,
            duration: ultActive ? 0.12f : 0.08f,
            sortingOrder: 7
        );

        // 3. Penguatan VFX saat Ultimate Reality Marble aktif (burst ungu-emas + percikan cahaya)
        if (ultActive)
        {
            SpawnTransientVfx(
                "RealityMarbleMuzzleHalo",
                muzzlePos,
                aimAngle,
                Vector3.zero,
                GetSoftGlowSprite(),
                realityMarbleOuterColor,
                startScale: new Vector3(0.60f, 0.60f, 1f),
                endScale: new Vector3(1.25f, 1.25f, 1f),
                duration: 0.14f,
                sortingOrder: 6
            );

            for (int i = 0; i < 4; i++)
            {
                float spreadDeg = Random.Range(-32f, 32f);
                Vector2 sparkDir = RotateVector2(aimDir, spreadDeg);
                float speed = Random.Range(1.8f, 3.4f);
                Color sparkColor = (i % 2 == 0) ? realityMarbleCoreColor : realityMarbleOuterColor;

                SpawnTransientVfx(
                    "RealityMarbleSpark",
                    muzzlePos,
                    0f,
                    (Vector3)(sparkDir * speed),
                    GetSoftGlowSprite(),
                    sparkColor,
                    startScale: new Vector3(0.14f, 0.14f, 1f),
                    endScale: new Vector3(0.03f, 0.03f, 1f),
                    duration: Random.Range(0.14f, 0.22f),
                    sortingOrder: 8
                );
            }
        }
    }

    private void UpdateRealityMarbleAuraParticles()
    {
        if (!IsRealityMarbleActive || visualRoot == null)
        {
            auraParticleTimer = 0f;
            return;
        }

        auraParticleTimer -= Time.deltaTime;
        if (auraParticleTimer > 0f) return;

        auraParticleTimer = realityMarbleAuraParticleInterval;

        Vector3 center = visualRoot.position;
        Vector3 spawnPos = center + new Vector3(
            Random.Range(-0.55f, 0.55f),
            Random.Range(-0.35f, 0.25f),
            0f
        );
        Vector3 velocity = new Vector3(
            Random.Range(-0.28f, 0.28f),
            Random.Range(0.85f, 1.55f),
            0f
        );

        bool isGold = Random.value > 0.45f;
        Color auraColor = isGold
            ? new Color(1f, 0.88f, 0.36f, 0.92f)
            : new Color(0.80f, 0.42f, 1f, 0.88f);

        float size = Random.Range(0.14f, 0.24f);
        SpawnTransientVfx(
            "ArcherRealityMarbleEmber",
            spawnPos,
            0f,
            velocity,
            GetSoftGlowSprite(),
            auraColor,
            startScale: new Vector3(size, size, 1f),
            endScale: new Vector3(size * 0.2f, size * 0.2f, 1f),
            duration: Random.Range(0.38f, 0.62f),
            sortingOrder: 4
        );
    }

    #endregion

    #region Cleanup & Procedural Sprites

    private void HandleStageEnded()
    {
        isStageEnded = true;
        StopRecoilAndResetVisuals();
    }

    private void StopRecoilAndResetVisuals()
    {
        if (recoilCoroutine != null)
        {
            StopCoroutine(recoilCoroutine);
            recoilCoroutine = null;
        }

        recoilOffsetLocal = Vector3.zero;
        recoilScaleMul = Vector3.one;
        currentBodyTiltZ = 0f;
        auraParticleTimer = 0f;

        if (visualRoot != null)
        {
            visualRoot.localPosition = baseVisualLocalPos;
            visualRoot.localRotation = baseVisualLocalRot;
            visualRoot.localScale = baseVisualLocalScale;
        }

        if (bowPivot != null)
        {
            bowPivot.localRotation = baseBowLocalRot;
        }

        if (firePoint != null && mirrorFirePointWithFlip)
        {
            firePoint.localPosition = baseFirePointLocalPos;
        }
    }

    private static float SmoothOut(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }

    private static Vector2 RotateVector2(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    private static void SpawnTransientVfx(
        string objectName,
        Vector3 position,
        float zRotation,
        Vector3 velocity,
        Sprite sprite,
        Color color,
        Vector3 startScale,
        Vector3 endScale,
        float duration,
        int sortingOrder)
    {
        GameObject obj = new GameObject(objectName);
        obj.transform.position = position;
        obj.transform.rotation = Quaternion.Euler(0f, 0f, zRotation);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;

        TransientFlashEffect fx = obj.AddComponent<TransientFlashEffect>();
        fx.Initialize(sr, velocity, startScale, endScale, duration);
    }

    private static Sprite GetMuzzleFlareSprite()
    {
        if (cachedMuzzleFlareSprite != null) return cachedMuzzleFlareSprite;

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
                Vector2 d = (new Vector2(x, y) - center) / maxR;
                float dist = d.magnitude;
                float core = Mathf.Pow(Mathf.Clamp01(1f - dist * 1.45f), 2.0f);
                float verticalBeam = Mathf.Exp(-Mathf.Abs(d.x) * 8.5f) * Mathf.Clamp01(1f - dist);
                float horizontalBeam = Mathf.Exp(-Mathf.Abs(d.y) * 9.5f) * Mathf.Clamp01(1f - dist) * 0.7f;
                float alpha = Mathf.Clamp01(core + verticalBeam * 0.85f + horizontalBeam);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        cachedMuzzleFlareSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedMuzzleFlareSprite;
    }

    private static Sprite GetStringGlowSprite()
    {
        if (cachedStringGlowSprite != null) return cachedStringGlowSprite;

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
                Vector2 d = (new Vector2(x, y) - center) / maxR;
                float horiz = Mathf.Clamp01(1f - Mathf.Abs(d.x));
                float vert = Mathf.Exp(-Mathf.Abs(d.y) * 7f);
                float alpha = Mathf.Pow(horiz, 1.3f) * vert;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
            }
        }

        tex.Apply();
        cachedStringGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedStringGlowSprite;
    }

    private static Sprite GetSoftGlowSprite()
    {
        if (cachedSoftGlowSprite != null) return cachedSoftGlowSprite;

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
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.0f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        cachedSoftGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedSoftGlowSprite;
    }

    private sealed class TransientFlashEffect : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Vector3 velocity;
        private Vector3 startScale;
        private Vector3 endScale;
        private float duration;
        private float elapsed;
        private Color baseColor;

        public void Initialize(
            SpriteRenderer renderer,
            Vector3 vel,
            Vector3 scaleStart,
            Vector3 scaleEnd,
            float lifeDuration)
        {
            sr = renderer;
            velocity = vel;
            startScale = scaleStart;
            endScale = scaleEnd;
            duration = Mathf.Max(0.025f, lifeDuration);
            baseColor = renderer != null ? renderer.color : Color.white;
            transform.localScale = startScale;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            transform.position += velocity * Time.deltaTime;
            transform.localScale = Vector3.Lerp(startScale, endScale, t);

            if (sr != null)
            {
                Color c = baseColor;
                c.a = baseColor.a * (1f - t * t);
                sr.color = c;
            }

            if (elapsed >= duration)
            {
                Destroy(gameObject);
            }
        }
    }

    #endregion
}
