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

    private float attackTimer;
    private bool isInitialized;
    private bool isDead;

    public event Action<Enemy, float, bool> OnDamaged;
    public event Action<float, float> OnHealthChanged;
    public event Action<Enemy> OnDied;

    public EnemyDataSO Data => enemyData;
    public float MaxHP => maxHP;
    public float CurrentHP => currentHP;
    public float HealthNormalized => maxHP > 0f ? currentHP / maxHP : 0f;
    public bool IsDead => isDead;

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
        attackTimer = 0f;
        isDead = false;
        isInitialized = true;

        OnHealthChanged?.Invoke(currentHP, maxHP);
    }

    private void Update()
    {
        if (!isInitialized || isDead) return;
        if (targetWall == null || targetWall.IsDestroyed) return;

        if (isRooted) return;

        if (DistanceToWall > attackRange)
        {
            MoveTowardWall();
        }
        else
        {
            HandleWallAttack();
        }
    }

    private void MoveTowardWall()
    {
        float effectiveSpeed = moveSpeed * moveSpeedMultiplier;
        transform.position += Vector3.down * (effectiveSpeed * Time.deltaTime);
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
            $"ATK: {attackDamage:F1} | DistToWall: {DistanceToWall:F2}/{attackRange:F2}",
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
