using System;
using System.Collections.Generic;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    private static readonly List<Enemy> activeEnemies = new List<Enemy>();
    public static IReadOnlyList<Enemy> ActiveEnemies => activeEnemies;

    [Header("Configuration")]
    [SerializeField] private EnemyDataSO enemyData;
    [SerializeField] private WallHealth targetWall;
    [SerializeField, Min(1)] private int initialWaveNumber = 1;

    private float maxHP;
    private float currentHP;
    private float armor;
    private float moveSpeed;
    private float attackDamage;
    private float attackInterval;
    private float attackRange;

    // Lightweight status-effect hooks (ready for Slow & Root skills)
    private float moveSpeedMultiplier = 1f;
    private bool isRooted;
    private float timedSlowPercent;
    private float slowTimer;
    private float rootTimer;

    private float attackTimer;
    private int currentWaveNumber = 1;
    private bool isInitialized;
    private bool isDead;

    public event Action<Enemy, float, bool> OnDamaged;
    public event Action<float, float> OnHealthChanged;
    public event Action<Enemy> OnDied;

    public EnemyDataSO Data => enemyData;
    public WallHealth TargetWall => targetWall;
    public int WaveNumber => currentWaveNumber;
    public float MaxHP => maxHP;
    public float CurrentHP => currentHP;
    public float HealthNormalized => maxHP > 0f ? currentHP / maxHP : 0f;
    public bool IsDead => isDead;
    public bool IsRooted => isRooted || rootTimer > 0f;
    public bool IsSlowed => slowTimer > 0f && timedSlowPercent > 0f;
    public float EffectiveMoveSpeed => moveSpeed * Mathf.Clamp(
        moveSpeedMultiplier * (1f - (slowTimer > 0f ? timedSlowPercent : 0f)),
        0f,
        2f
    );

    /// <summary>
    /// Jarak vertikal musuh ke posisi tembok (semakin kecil = semakin dekat / mengancam tembok).
    /// </summary>
    public float DistanceToWall => targetWall != null
        ? Mathf.Max(0f, transform.position.y - targetWall.transform.position.y)
        : float.MaxValue;

    private void OnEnable()
    {
        if (!activeEnemies.Contains(this))
        {
            activeEnemies.Add(this);
        }
    }

    private void OnDisable()
    {
        activeEnemies.Remove(this);
    }

    private void Start()
    {
        // Fallback otomatis untuk greybox jika Enemy ditaruh manual di Scene tanpa WaveSpawner
        if (!isInitialized && enemyData != null)
        {
            if (targetWall == null)
            {
                targetWall = FindFirstObjectByType<WallHealth>();
            }

            Initialize(enemyData, targetWall, initialWaveNumber);
        }
    }

    /// <summary>
    /// Menginisialisasi stat musuh berdasarkan EnemyDataSO dan rumus Wave Scaling dari GDD:
    /// HP  = Base HP  * (1 + (Wave - 1) * 0.10)
    /// ATK = Base ATK * (1 + (Wave - 1) * 0.06)
    /// </summary>
    public void Initialize(EnemyDataSO data, WallHealth wall, int waveNumber = 1)
    {
        if (data == null)
        {
            Debug.LogError("[Enemy] EnemyDataSO tidak boleh null!", this);
            return;
        }

        enemyData = data;
        targetWall = wall != null ? wall : FindFirstObjectByType<WallHealth>();

        int clampedWave = Mathf.Max(1, waveNumber);
        currentWaveNumber = clampedWave;
        float hpScale = 1f + (clampedWave - 1) * 0.10f;
        float atkScale = 1f + (clampedWave - 1) * 0.06f;

        maxHP = enemyData.baseMaxHP * hpScale;
        currentHP = maxHP;
        armor = Mathf.Clamp(enemyData.armor, 0f, 0.9f);
        moveSpeed = enemyData.moveSpeed;
        attackDamage = enemyData.baseAttackDamage * atkScale;
        attackInterval = enemyData.attackInterval;
        attackRange = enemyData.attackRange;

        moveSpeedMultiplier = 1f;
        isRooted = false;
        timedSlowPercent = 0f;
        slowTimer = 0f;
        rootTimer = 0f;
        attackTimer = 0f;
        isDead = false;
        isInitialized = true;

        OnHealthChanged?.Invoke(currentHP, maxHP);
    }

    private void Update()
    {
        if (!isInitialized || isDead) return;
        if (targetWall == null || targetWall.IsDestroyed) return;

        UpdateStatusEffects();

        if (IsRooted) return;

        if (DistanceToWall > attackRange)
        {
            MoveTowardWall();
        }
        else
        {
            HandleWallAttack();
        }
    }

    private void UpdateStatusEffects()
    {
        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f)
            {
                slowTimer = 0f;
                timedSlowPercent = 0f;
            }
        }

        if (rootTimer > 0f)
        {
            rootTimer = Mathf.Max(0f, rootTimer - Time.deltaTime);
        }
    }

    private void MoveTowardWall()
    {
        transform.position += Vector3.down * (EffectiveMoveSpeed * Time.deltaTime);
    }

    private void HandleWallAttack()
    {
        attackTimer -= Time.deltaTime;
        if (attackTimer <= 0f)
        {
            targetWall.TakeDamage(attackDamage);
            attackTimer = attackInterval;
        }
    }

    /// <summary>
    /// Menerima damage dengan perhitungan armor dan opsional armor penetration (0..1).
    /// </summary>
    public void TakeDamage(float rawDamage, bool isCrit = false, float armorPenetration = 0f)
    {
        if (isDead || rawDamage <= 0f) return;

        float effectiveArmor = armor * (1f - Mathf.Clamp01(armorPenetration));
        float finalDamage = rawDamage * (1f - effectiveArmor);

        currentHP = Mathf.Max(0f, currentHP - finalDamage);

        OnDamaged?.Invoke(this, finalDamage, isCrit);
        OnHealthChanged?.Invoke(currentHP, maxHP);

        if (currentHP <= 0f)
        {
            Die();
        }
    }

    public void SetMoveSpeedMultiplier(float multiplier)
    {
        moveSpeedMultiplier = Mathf.Clamp(multiplier, 0f, 2f);
    }

    public void SetRooted(bool rooted)
    {
        isRooted = rooted;
    }

    /// <summary>
    /// Menerapkan efek Slow sementara (slowPercent 0..0.95, misal 0.20 = lambat 20%).
    /// </summary>
    public void ApplySlow(float slowPercent, float duration)
    {
        if (isDead || slowPercent <= 0f || duration <= 0f) return;

        float clampedSlow = Mathf.Clamp(slowPercent, 0f, 0.95f);
        timedSlowPercent = Mathf.Max(timedSlowPercent, clampedSlow);
        slowTimer = Mathf.Max(slowTimer, duration);
    }

    /// <summary>
    /// Menerapkan efek Root/Ikat sementara (musuh tidak dapat bergerak maupun menyerang tembok).
    /// </summary>
    public void ApplyRoot(float duration)
    {
        if (isDead || duration <= 0f) return;

        rootTimer = Mathf.Max(rootTimer, duration);
    }

    /// <summary>
    /// Memperbarui stat tempur secara dinamis saat runtime (misal Boss Fase 2 Enrage).
    /// Attack damage tetap dikalikan skala wave saat ini.
    /// </summary>
    public void OverrideCombatStats(float newMoveSpeed, float newBaseAttackDamage, float newAttackRange)
    {
        if (isDead) return;

        float atkScale = 1f + (Mathf.Max(1, currentWaveNumber) - 1) * 0.06f;
        moveSpeed = Mathf.Max(0.1f, newMoveSpeed);
        attackDamage = Mathf.Max(1f, newBaseAttackDamage) * atkScale;
        attackRange = Mathf.Max(0.1f, newAttackRange);
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        activeEnemies.Remove(this);
        OnDied?.Invoke(this);

        Destroy(gameObject);
    }

    #region Greybox Debug Tools

    [ContextMenu("Debug/Log Enemy State")]
    private void DebugLogState()
    {
        string nameLabel = enemyData != null ? enemyData.enemyName : "Unassigned";
        Debug.Log(
            $"[Enemy:{nameLabel}] HP: {currentHP:F1}/{maxHP:F1} | Armor: {armor * 100f:F0}% | " +
            $"ATK: {attackDamage:F1} | DistToWall: {DistanceToWall:F2}/{attackRange:F2} | " +
            $"Rooted: {IsRooted} ({rootTimer:F1}s) | Slow: {(IsSlowed ? timedSlowPercent * 100f : 0f):F0}% ({slowTimer:F1}s)",
            this
        );
    }

    [ContextMenu("Debug/Take 15 Damage")]
    private void DebugTakeDamage()
    {
        TakeDamage(15f);
        DebugLogState();
    }

    #endregion
}
