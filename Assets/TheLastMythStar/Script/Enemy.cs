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
    private float walkSfxTimer;
    private int currentWaveNumber = 1;
    private bool isInitialized;
    private bool isDead;
    private bool isMoving;
    private SpriteRenderer visualSpriteRenderer;

    public event Action<Enemy, float, bool> OnDamaged;
    public event Action<float, float> OnHealthChanged;
    public event Action<Enemy> OnDied;
    public event Action<Enemy, Action> OnAttackRequested;
    public event Action<Enemy, Vector3> OnAttackImpact;

    public EnemyDataSO Data => enemyData;
    public WallHealth TargetWall => targetWall;
    public int WaveNumber => currentWaveNumber;
    public float MaxHP => maxHP;
    public float CurrentHP => currentHP;
    public float HealthNormalized => maxHP > 0f ? currentHP / maxHP : 0f;
    public bool IsDead => isDead;
    public bool IsMoving => isMoving;
    public bool IsRooted => isRooted || rootTimer > 0f;
    public bool IsSlowed => slowTimer > 0f && timedSlowPercent > 0f;
    public float AttackInterval => attackInterval;
    public SpriteRenderer VisualSpriteRenderer =>
        visualSpriteRenderer != null ? visualSpriteRenderer : GetComponentInChildren<SpriteRenderer>();

    public void SetVisualSpriteRenderer(SpriteRenderer renderer)
    {
        if (renderer != null)
        {
            visualSpriteRenderer = renderer;
        }
    }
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

    private void Awake()
    {
        if (GetComponent<EnemyVisualAnimator>() == null)
        {
            gameObject.AddComponent<EnemyVisualAnimator>();
        }

        if (GetComponent<EnemyHitFeedback>() == null)
        {
            gameObject.AddComponent<EnemyHitFeedback>();
        }
    }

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
        walkSfxTimer = UnityEngine.Random.Range(0.08f, enemyData.EffectiveWalkSfxInterval * 0.65f);
        isDead = false;
        isMoving = false;
        isInitialized = true;

        OnHealthChanged?.Invoke(currentHP, maxHP);
    }

    private void Update()
    {
        if (!isInitialized || isDead)
        {
            isMoving = false;
            return;
        }

        if (targetWall == null || targetWall.IsDestroyed)
        {
            isMoving = false;
            return;
        }

        UpdateStatusEffects();

        if (IsRooted)
        {
            isMoving = false;
            return;
        }

        if (DistanceToWall > attackRange)
        {
            isMoving = true;
            MoveTowardWall();
        }
        else
        {
            isMoving = false;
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
        UpdateWalkSfx();
    }

    private void UpdateWalkSfx()
    {
        if (enemyData == null || enemyData.walkSfx == null) return;

        float speedRatio = enemyData.moveSpeed > 0.01f
            ? Mathf.Clamp(EffectiveMoveSpeed / enemyData.moveSpeed, 0.25f, 2f)
            : 1f;

        walkSfxTimer -= Time.deltaTime * speedRatio;
        if (walkSfxTimer <= 0f)
        {
            AudioManager.Instance?.PlayEnemyWalk(enemyData);
            walkSfxTimer = enemyData.EffectiveWalkSfxInterval;
        }
    }

    private void HandleWallAttack()
    {
        attackTimer -= Time.deltaTime;
        if (attackTimer <= 0f)
        {
            attackTimer = attackInterval;
            PerformAttack();
        }
    }

    private void PerformAttack()
    {
        if (isDead || IsRooted || targetWall == null || targetWall.IsDestroyed) return;

        if (OnAttackRequested != null)
        {
            OnAttackRequested.Invoke(this, ApplyWallAttackImpact);
        }
        else
        {
            ApplyWallAttackImpact();
        }
    }

    private void ApplyWallAttackImpact()
    {
        if (isDead || IsRooted || targetWall == null || targetWall.IsDestroyed) return;

        targetWall.TakeDamage(attackDamage);
        AudioManager.Instance?.PlayEnemyAttack(enemyData);
        Vector3 impactPoint = new Vector3(transform.position.x, targetWall.transform.position.y + 0.35f, 0f);
        OnAttackImpact?.Invoke(this, impactPoint);
    }

    /// <summary>
    /// Menerima damage dengan perhitungan selisih langsung antara armor musuh (DEF) dan armor penetration (0..1).
    /// Jika armorPenetration melebihi armor musuh, effectiveArmor menjadi negatif sehingga kelebihan penetrasi
    /// langsung menjadi bonus damage/ATK: finalDamage = rawDamage * (1 - (armor - clampedPen)).
    /// </summary>
    public void TakeDamage(float rawDamage, bool isCrit = false, float armorPenetration = 0f)
    {
        if (isDead || rawDamage <= 0f) return;

        float clampedPen = Mathf.Clamp(armorPenetration, 0f, 1f);
        float effectiveArmor = armor - clampedPen;
        float finalDamage = rawDamage * (1f - effectiveArmor);

        // Debug sementara untuk verifikasi nilai Armor Penetration saat Play Mode (bisa dikomentari nanti)
        Debug.Log(
            $"[Enemy:{(enemyData != null ? enemyData.enemyName : name)}] TakeDamage | " +
            $"Raw: {rawDamage:F1} | Armor: {armor * 100f:F0}% | ArmPen: {clampedPen * 100f:F0}% | " +
            $"EffArmor: {effectiveArmor * 100f:F0}% | Final: {finalDamage:F1}{(isCrit ? " [CRIT]" : "")}",
            this
        );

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
        isMoving = false;
        activeEnemies.Remove(this);
        AudioManager.Instance?.PlayEnemyDeath(enemyData);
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
