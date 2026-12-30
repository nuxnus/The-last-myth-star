using System;
using System.Collections.Generic;
using UnityEngine;

public struct EmpoweredShotData
{
    public float damage;
    public bool isCrit;
    public float armorPenetration;
    public GameObject projectilePrefabOverride;
    public Enemy preferredTarget;
    public Action<Enemy, Vector3> onHitCallback;
    public Action onShotFired;
}

public class PlayerAutoAttack : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private SkillManager skillManager;
    [SerializeField] private WallHealth wallHealth;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private Transform firePoint;

    [Header("Archer Firing Pose Feedback (Optional)")]
    [SerializeField] private SpriteRenderer archerRenderer;
    [SerializeField] private Sprite idleSprite;
    [SerializeField] private Sprite fireSprite;
    [SerializeField, Min(0.03f)] private float firePoseDuration = 0.14f;

    [Header("Auto-Attack Settings")]
    [Tooltip("0 atau negatif berarti jangkauan 100% arena sesuai GDD.")]
    [SerializeField] private float maxRange = 0f;

    [Tooltip("Jarak geser horizontal antar panah saat menembak lebih dari 1 panah (misal saat Reality Marble).")]
    [SerializeField, Min(0f)] private float multiArrowSpawnOffset = 0.38f;

    [Tooltip("Sudut sebar awal antar panah saat menembak multi-panah agar lintasan terlihat jelas.")]
    [SerializeField, Range(0f, 35f)] private float multiArrowFanAngle = 14f;

    [Tooltip("Offset posisi spawn horizontal (±X) untuk Additional Arrow agar tidak menumpuk di satu titik saat fokus ke 1 target.")]
    [SerializeField, Min(0f)] private float additionalArrowSpawnOffset = 0.18f;

    [Tooltip("Variasi sudut sebar tipis (derajat) untuk Additional Arrow agar lintasan melengkung rapi.")]
    [SerializeField, Range(0f, 30f)] private float additionalArrowSpreadAngle = 10f;

    [Tooltip("Jeda/offset vertikal mikro (Y) antar Additional Arrow agar panah ke target yang sama terlihat berlapis.")]
    [SerializeField, Min(0f)] private float additionalArrowVerticalStagger = 0.06f;

    private readonly List<Enemy> candidateBuffer = new List<Enemy>(32);
    private float attackCooldown;
    private float firePoseTimer;
    private bool hasEmpoweredShot;
    private EmpoweredShotData empoweredShot;

    public event Action<Enemy> OnAttackFired;
    public bool HasEmpoweredShot => hasEmpoweredShot;
    public Transform FirePoint => firePoint;
    public SpriteRenderer ArcherRenderer => archerRenderer;

    /// <summary>
    /// Mengembalikan musuh paling mengancam (terdekat tembok) yang valid saat ini untuk kebutuhan aim visual Archer.
    /// </summary>
    public Enemy CurrentPrimaryTarget => FindCurrentPrimaryTarget();

    private void Awake()
    {
        if (playerStats == null)
        {
            playerStats = GetComponent<PlayerStats>();
        }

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

        if (waveManager == null)
        {
            waveManager = FindFirstObjectByType<WaveManager>();
        }

        if (firePoint == null)
        {
            firePoint = transform;
        }

        if (archerRenderer == null)
        {
            Transform archerChild = transform.Find("ArcherVisual");
            if (archerChild != null) archerRenderer = archerChild.GetComponent<SpriteRenderer>();
        }

        if (idleSprite == null && archerRenderer != null)
        {
            idleSprite = archerRenderer.sprite;
        }

        if (GetComponent<PlayerVisualAnimator>() == null)
        {
            gameObject.AddComponent<PlayerVisualAnimator>();
        }

        if (playerStats == null)
        {
            Debug.LogError("[PlayerAutoAttack] PlayerStats tidak ditemukan!", this);
        }
    }

    private void OnEnable()
    {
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
        if (wallHealth != null)
        {
            wallHealth.OnWallDestroyed -= HandleStageEnded;
        }

        if (waveManager != null)
        {
            waveManager.OnGameOver -= HandleStageEnded;
            waveManager.OnAllWavesCleared -= HandleStageEnded;
        }

        ClearEmpoweredShot();
    }

    private bool IsStageEnded
    {
        get
        {
            if (wallHealth != null && wallHealth.IsDestroyed) return true;

            if (waveManager != null)
            {
                WaveState state = waveManager.CurrentState;
                if (state == WaveState.GameOver || state == WaveState.Victory)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private void HandleStageEnded()
    {
        ClearEmpoweredShot();
        playerStats?.ResetPhantomStacks();
        firePoseTimer = 0f;
        if (archerRenderer != null && idleSprite != null)
        {
            archerRenderer.sprite = idleSprite;
        }
    }

    private void Update()
    {
        if (IsStageEnded)
        {
            if (hasEmpoweredShot)
            {
                HandleStageEnded();
            }
            return;
        }

        UpdateArcherPose();

        if (playerStats == null || playerStats.ArrowPrefab == null) return;

        if (attackCooldown > 0f)
        {
            attackCooldown -= Time.deltaTime;
            return;
        }

        CollectValidTargets();
        if (candidateBuffer.Count == 0) return;

        FireVolley();
        attackCooldown = playerStats.AttackInterval;
    }

    private void UpdateArcherPose()
    {
        if (firePoseTimer <= 0f || archerRenderer == null) return;

        firePoseTimer -= Time.deltaTime;
        if (firePoseTimer <= 0f && idleSprite != null)
        {
            archerRenderer.sprite = idleSprite;
        }
    }

    private void TriggerArcherFirePose()
    {
        if (archerRenderer == null || fireSprite == null) return;

        archerRenderer.sprite = fireSprite;
        firePoseTimer = Mathf.Min(firePoseDuration, playerStats != null ? playerStats.AttackInterval * 0.65f : firePoseDuration);
    }

    private bool IsRealityMarbleActive =>
        skillManager != null &&
        skillManager.UltimateSkill != null &&
        skillManager.UltimateSkill.IsActive;

    private Enemy FindCurrentPrimaryTarget()
    {
        if (IsStageEnded) return null;

        IReadOnlyList<Enemy> enemies = Enemy.ActiveEnemies;
        if (enemies.Count == 0) return null;

        Vector3 origin = firePoint != null ? firePoint.position : transform.position;
        float maxRangeSqr = maxRange > 0f ? maxRange * maxRange : float.PositiveInfinity;

        Enemy best = null;
        float bestDistToWall = float.MaxValue;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            if (maxRange > 0f)
            {
                float distSqr = (enemy.transform.position - origin).sqrMagnitude;
                if (distSqr > maxRangeSqr) continue;
            }

            float distToWall = enemy.DistanceToWall;
            if (distToWall < bestDistToWall)
            {
                bestDistToWall = distToWall;
                best = enemy;
            }
        }

        return best;
    }

    private void CollectValidTargets()
    {
        candidateBuffer.Clear();

        IReadOnlyList<Enemy> enemies = Enemy.ActiveEnemies;
        Vector3 origin = firePoint.position;
        float maxRangeSqr = maxRange > 0f ? maxRange * maxRange : float.PositiveInfinity;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            if (maxRange > 0f)
            {
                float distSqr = (enemy.transform.position - origin).sqrMagnitude;
                if (distSqr > maxRangeSqr) continue;
            }

            candidateBuffer.Add(enemy);
        }

        // Prioritaskan musuh yang paling dekat dengan tembok (ancaman terdepan)
        candidateBuffer.Sort(CompareThreatPriority);
    }

    private static int CompareThreatPriority(Enemy a, Enemy b)
    {
        return a.DistanceToWall.CompareTo(b.DistanceToWall);
    }

    /// <summary>
    /// Menyiapkan tembakan khusus untuk auto-attack berikutnya (digunakan oleh skill Arrow Phantasm).
    /// </summary>
    public void ArmEmpoweredShot(EmpoweredShotData shotData, bool resetAttackCooldown = true)
    {
        if (IsStageEnded) return;

        empoweredShot = shotData;
        hasEmpoweredShot = true;

        if (resetAttackCooldown)
        {
            attackCooldown = 0f;
        }
    }

    public void ClearEmpoweredShot()
    {
        hasEmpoweredShot = false;
        empoweredShot = default;
    }

    private void FireVolley()
    {
        int arrowCount = playerStats.ArrowsPerShot;
        Enemy primaryTarget = candidateBuffer[0];
        ArrowVisualStyle normalStyle = (IsRealityMarbleActive || arrowCount > 1)
            ? ArrowVisualStyle.RealityMarble
            : ArrowVisualStyle.Normal;

        TriggerArcherFirePose();

        // Epic Phantom Stack: setiap serangan menambah 1 stack Phantom (+10% ASPD/stack hingga batas maks)
        if (playerStats.HasPhantomStack)
        {
            playerStats.AddPhantomStack();
        }

        if (hasEmpoweredShot)
        {
            EmpoweredShotData shot = empoweredShot;
            hasEmpoweredShot = false;
            empoweredShot = default;

            Enemy empoweredTarget = (shot.preferredTarget != null && !shot.preferredTarget.IsDead)
                ? shot.preferredTarget
                : primaryTarget;

            Vector3 spawnPos = GetArrowSpawnPosition(0, arrowCount);
            SpawnEmpoweredArrow(spawnPos, empoweredTarget, shot);
            shot.onShotFired?.Invoke();

            for (int i = 1; i < arrowCount; i++)
            {
                Enemy target = candidateBuffer[i % candidateBuffer.Count];
                Vector3 extraSpawnPos = GetArrowSpawnPosition(i, arrowCount);
                float fanAngle = GetFanAngle(i, arrowCount);
                SpawnArrow(extraSpawnPos, target, fanAngle, normalStyle, damageRatio: 1f);
            }

            FireAdditionalArrows(empoweredTarget, normalStyle);
            OnAttackFired?.Invoke(empoweredTarget);
            return;
        }

        for (int i = 0; i < arrowCount; i++)
        {
            // Distribusikan panah ke musuh terdepan; jika musuh lebih sedikit dari jumlah panah, fokus ke target utama
            Enemy target = candidateBuffer[i % candidateBuffer.Count];
            Vector3 spawnPos = GetArrowSpawnPosition(i, arrowCount);
            float fanAngle = GetFanAngle(i, arrowCount);
            SpawnArrow(spawnPos, target, fanAngle, normalStyle, damageRatio: 1f);
        }

        FireAdditionalArrows(primaryTarget, normalStyle);
        OnAttackFired?.Invoke(primaryTarget);
    }

    /// <summary>
    /// Epic Additional Arrow (Twin Arrows): menyebar panah ekstra ke musuh-musuh terdekat lain;
    /// jika hanya tersisa 1 musuh (atau jumlah musuh lebih sedikit dari total panah tambahan),
    /// seluruh sisa panah otomatis diarahkan ke target yang tersedia dengan sedikit offset spawn & spread sudut.
    /// </summary>
    private void FireAdditionalArrows(Enemy primaryTarget, ArrowVisualStyle style)
    {
        if (!playerStats.HasAdditionalArrow || candidateBuffer.Count == 0) return;

        int maxExtra = playerStats.AdditionalArrowTargets;
        float ratio = playerStats.AdditionalArrowDamageRatio;
        int candidateCount = candidateBuffer.Count;

        // Mulai dari musuh setelah primaryTarget agar tersebar ke musuh lain dulu,
        // lalu otomatis wrap-around kembali ke target yang tersedia (termasuk primaryTarget saat hanya 1 musuh).
        int primaryIndex = candidateBuffer.IndexOf(primaryTarget);
        int startIndex = primaryIndex >= 0 ? primaryIndex + 1 : 0;

        float effectiveXOffset = additionalArrowSpawnOffset > 0f
            ? additionalArrowSpawnOffset
            : Mathf.Clamp(multiArrowSpawnOffset * 0.45f, 0.12f, 0.20f);
        float effectiveSpread = additionalArrowSpreadAngle > 0f
            ? additionalArrowSpreadAngle
            : Mathf.Max(8f, multiArrowFanAngle * 0.7f);
        float effectiveYStagger = additionalArrowVerticalStagger > 0f
            ? additionalArrowVerticalStagger
            : 0.06f;

        for (int i = 0; i < maxExtra; i++)
        {
            Enemy extraTarget = candidateBuffer[(startIndex + i) % candidateCount];
            if (extraTarget == null || extraTarget.IsDead)
            {
                extraTarget = primaryTarget;
            }

            if (extraTarget == null || extraTarget.IsDead) continue;

            float sideSign = (i % 2 == 0) ? -1f : 1f;
            int pairTier = (i / 2) + 1;
            float xOffset = sideSign * effectiveXOffset * pairTier;
            float yOffset = -effectiveYStagger * (i + 1);
            Vector3 spawnPos = firePoint.position + new Vector3(xOffset, yOffset, 0f);
            float fanAngle = -sideSign * (effectiveSpread * pairTier);

            SpawnArrow(spawnPos, extraTarget, fanAngle, style, damageRatio: ratio);
        }
    }

    private Vector3 GetArrowSpawnPosition(int index, int totalArrows)
    {
        if (totalArrows <= 1 || multiArrowSpawnOffset <= 0f)
        {
            return firePoint.position;
        }

        float centerOffset = (totalArrows - 1) * 0.5f;
        float xOffset = (index - centerOffset) * multiArrowSpawnOffset;
        return firePoint.position + new Vector3(xOffset, 0f, 0f);
    }

    private float GetFanAngle(int index, int totalArrows)
    {
        if (totalArrows <= 1 || multiArrowFanAngle <= 0f) return 0f;

        float centerOffset = (totalArrows - 1) * 0.5f;
        return -(index - centerOffset) * multiArrowFanAngle;
    }

    private void SpawnArrow(
        Vector3 spawnPosition,
        Enemy target,
        float fanAngleDeg,
        ArrowVisualStyle style,
        float damageRatio)
    {
        GameObject arrowObj = Instantiate(playerStats.ArrowPrefab, spawnPosition, Quaternion.identity);

        if (!arrowObj.TryGetComponent<ArrowProjectile>(out ArrowProjectile projectile))
        {
            Debug.LogWarning("[PlayerAutoAttack] ArrowPrefab tidak memiliki komponen ArrowProjectile!", arrowObj);
            Destroy(arrowObj);
            return;
        }

        float baseDamage = playerStats.AttackDamage * Mathf.Max(0.05f, damageRatio);
        float damage = playerStats.RollDamageWithCrit(baseDamage, out bool isCrit);

        // Epic Crit Cooldown Reduction: setiap Critical Hit dari auto-attack mengurangi CD Active Skill
        if (isCrit && playerStats.CritCooldownReductionAmount > 0f && skillManager != null)
        {
            skillManager.ReduceActiveSkillCooldown(playerStats.CritCooldownReductionAmount);
        }

        Vector2 direction = (Vector2)(target.transform.position - spawnPosition);
        if (Mathf.Abs(fanAngleDeg) > 0.01f)
        {
            direction = RotateVector2(direction, fanAngleDeg);
        }

        projectile.Initialize(target, direction, damage, isCrit, playerStats.ArmorPenetration, null, style);
    }

    private void SpawnEmpoweredArrow(Vector3 spawnPosition, Enemy target, EmpoweredShotData shot)
    {
        GameObject prefab = shot.projectilePrefabOverride != null
            ? shot.projectilePrefabOverride
            : playerStats.ArrowPrefab;

        if (prefab == null)
        {
            Debug.LogWarning("[PlayerAutoAttack] Prefab panah tidak tersedia untuk Empowered Shot!", this);
            return;
        }

        GameObject arrowObj = Instantiate(prefab, spawnPosition, Quaternion.identity);

        if (!arrowObj.TryGetComponent<ArrowProjectile>(out ArrowProjectile projectile))
        {
            Debug.LogWarning("[PlayerAutoAttack] Empowered ArrowPrefab tidak memiliki komponen ArrowProjectile!", arrowObj);
            Destroy(arrowObj);
            return;
        }

        Vector2 direction = (Vector2)(target.transform.position - spawnPosition);
        projectile.Initialize(
            target,
            direction,
            shot.damage,
            shot.isCrit,
            shot.armorPenetration,
            shot.onHitCallback,
            ArrowVisualStyle.ArrowPhantasm
        );
    }

    private static Vector2 RotateVector2(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    #region Debug Tools

    [ContextMenu("Debug/Test Reality Marble Buff (+100% ASPD, +2 Arrows)")]
    private void DebugEnableRealityMarble()
    {
        if (playerStats == null) return;
        playerStats.AddTemporaryAttackSpeedPercent(1f);
        playerStats.AddTemporaryBonusArrows(2);
    }

    [ContextMenu("Debug/Clear Reality Marble Buff")]
    private void DebugDisableRealityMarble()
    {
        if (playerStats == null) return;
        playerStats.AddTemporaryAttackSpeedPercent(-1f);
        playerStats.AddTemporaryBonusArrows(-2);
    }

    #endregion
}
