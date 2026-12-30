using System;
using System.Collections.Generic;
using UnityEngine;

public struct SkillContext
{
    public SkillManager skillManager;
    public PlayerStats playerStats;
    public PlayerAutoAttack playerAutoAttack;
    public WallHealth wallHealth;
    public Transform effectContainer;
}

/// <summary>
/// Kelas dasar abstrak untuk seluruh Active Skill dan Ultimate.
/// Dikelola oleh SkillManager dan dikonfigurasi melalui SkillDataSO.
/// Mendukung scaling damage dari stat pemain (PlayerStats ATK, Crit, Armor Penetration)
/// serta modifikasi perilaku skill Epic dan Ultimate Legendary.
/// </summary>
public abstract class BaseSkill
{
    private const float MinEffectiveCooldown = 1.5f;
    private const float DotAttackScalingRatio = 0.35f;
    private const float SplashAttackScalingRatio = 0.50f;

    protected readonly SkillDataSO data;
    protected readonly SkillContext context;

    // Akumulasi upgrade dari kartu (Upgrade Cards)
    private float bonusDamage;
    private float bonusSplashDamage;
    private float bonusRadiusPercent;
    private float bonusFlatRadius;
    private float bonusDuration;
    private float cooldownReduction;
    private float bonusSlowPercent;
    private float bonusArmorPenetration;
    private float bonusCritDamageMultiplier;

    // Epic behavioral modifiers
    private bool focusSingleTarget;
    private float focusedTargetDamageMultiplierBonus;
    private float bonusDotDamagePerTick;
    private float dotTickInterval;

    // Legendary Ultimate modifiers (Reality Marble)
    private float ultimateBonusAttackDamage;
    private float ultimateBonusAttackSpeedPercent;
    private float ultimateBonusCritChance;
    private float ultimateBonusCritMultiplier;
    private float ultimateBonusArmorPenetration;

    private float cooldownRemaining;
    private float lastCooldownDuration;

    protected bool isActive;
    protected float activeTimeRemaining;
    protected float activeDurationTotal;

    public event Action<BaseSkill> OnActivated;
    public event Action<BaseSkill> OnEffectEnded;
    public event Action<BaseSkill, float, float> OnCooldownChanged;
    public event Action<BaseSkill> OnReady;
    public event Action<BaseSkill> OnUpgraded;

    public SkillDataSO Data => data;
    public SkillId Id => data != null ? data.skillId : SkillId.None;
    public SkillSlotType SlotType => data != null ? data.slotType : SkillSlotType.Active;

    /// <summary>
    /// Tambahan ATK dari PlayerStats (permanen + temporary buff) yang ikut men-scaling damage skill.
    /// </summary>
    protected float PlayerBonusAttackDamage =>
        context.playerStats != null ? context.playerStats.BonusAttackDamageTotal : 0f;

    public float EffectiveCooldown => data != null
        ? Mathf.Max(MinEffectiveCooldown, data.baseCooldown - cooldownReduction)
        : MinEffectiveCooldown;

    public float EffectiveDuration => data != null
        ? Mathf.Max(0f, data.baseDuration + bonusDuration)
        : 0f;

    /// <summary>
    /// Damage utama skill: baseDamage + bonus upgrade + scaling dari tambahan ATK pemain.
    /// Skill DoT (tickInterval > 0) menggunakan rasio 35% bonus ATK per tick, skill burst 100% bonus ATK.
    /// </summary>
    public float EffectiveDamage
    {
        get
        {
            if (data == null) return 0f;
            float baseTotal = data.baseDamage + bonusDamage;
            if (baseTotal <= 0f) return 0f;

            float atkScaling = data.tickInterval > 0f ? DotAttackScalingRatio : 1f;
            return Mathf.Max(0f, baseTotal + PlayerBonusAttackDamage * atkScaling);
        }
    }

    /// <summary>
    /// Splash damage skill: baseSplashDamage + bonus upgrade + 50% scaling dari tambahan ATK pemain.
    /// </summary>
    public float EffectiveSplashDamage
    {
        get
        {
            if (data == null) return 0f;
            float baseSplash = data.baseSplashDamage + bonusSplashDamage;
            if (baseSplash <= 0f) return 0f;

            return Mathf.Max(0f, baseSplash + PlayerBonusAttackDamage * SplashAttackScalingRatio);
        }
    }

    public float EffectiveRadius => data != null
        ? Mathf.Max(0f, (data.baseRadius + bonusFlatRadius) * (1f + bonusRadiusPercent))
        : 0f;

    public float EffectiveSlowPercent => data != null
        ? Mathf.Clamp(data.baseSlowPercent + bonusSlowPercent, 0f, 0.85f)
        : 0f;

    public float EffectiveArmorPenetration => data != null
        ? Mathf.Clamp01(data.baseArmorPenetration + bonusArmorPenetration)
        : 0f;

    /// <summary>
    /// Total Armor Penetration skill gabungan dari armor pen skill + armor pen pemain (misal buff Legendary Infinite Creation).
    /// </summary>
    public float EffectiveTotalArmorPenetration
    {
        get
        {
            float playerArmPen = context.playerStats != null ? context.playerStats.ArmorPenetration : 0f;
            return Mathf.Clamp01(EffectiveArmorPenetration + playerArmPen);
        }
    }

    public float BonusCritDamageMultiplier => bonusCritDamageMultiplier;
    public bool IsFocusedSingleTarget => focusSingleTarget;
    public float FocusedTargetDamageMultiplier => 1f + Mathf.Max(0f, focusedTargetDamageMultiplierBonus);

    public float EffectiveDotDamagePerTick => bonusDotDamagePerTick > 0f
        ? bonusDotDamagePerTick + PlayerBonusAttackDamage * DotAttackScalingRatio
        : 0f;

    public float EffectiveDotTickInterval => dotTickInterval > 0f ? Mathf.Max(0.1f, dotTickInterval) : 0.4f;

    public float UltimateBonusAttackDamage => ultimateBonusAttackDamage;
    public float UltimateBonusAttackSpeedPercent => ultimateBonusAttackSpeedPercent;
    public float UltimateBonusCritChance => ultimateBonusCritChance;
    public float UltimateBonusCritMultiplier => ultimateBonusCritMultiplier;
    public float UltimateBonusArmorPenetration => ultimateBonusArmorPenetration;

    public float CooldownRemaining => cooldownRemaining;
    public float CooldownNormalized => lastCooldownDuration > 0f
        ? Mathf.Clamp01(cooldownRemaining / lastCooldownDuration)
        : 0f;

    public bool IsOnCooldown => cooldownRemaining > 0f;
    public bool IsReady => !IsOnCooldown && !isActive;
    public bool IsActive => isActive;
    public float ActiveTimeRemaining => activeTimeRemaining;
    public float ActiveNormalized => activeDurationTotal > 0f
        ? Mathf.Clamp01(activeTimeRemaining / activeDurationTotal)
        : 0f;

    /// <summary>
    /// Pengali kecepatan cooldown Active Skill (dioverride oleh RealityMarbleSkill -> 1.5x saat aktif).
    /// </summary>
    public virtual float ActiveSkillCooldownRateMultiplier => 1f;

    /// <summary>
    /// Secara default cooldown langsung dimulai saat skill diaktifkan.
    /// BrokenPhantasmSkill meng-override ini menjadi false agar cooldown mulai saat panah benar-benar ditembakkan.
    /// </summary>
    protected virtual bool StartCooldownImmediately => true;

    protected BaseSkill(SkillDataSO skillData, SkillContext skillContext)
    {
        data = skillData;
        context = skillContext;
        lastCooldownDuration = EffectiveCooldown;
    }

    /// <summary>
    /// Melakukan roll critical hit untuk damage skill menggunakan CritChance & CritMultiplier pemain
    /// ditambah bonus Crit DMG khusus skill (seperti Piercing Ruin).
    /// </summary>
    protected float RollSkillDamage(float rawSkillDamage, out bool isCrit)
    {
        if (rawSkillDamage <= 0f)
        {
            isCrit = false;
            return 0f;
        }

        if (context.playerStats != null)
        {
            return context.playerStats.RollDamageWithCrit(rawSkillDamage, out isCrit, bonusCritDamageMultiplier);
        }

        isCrit = false;
        return rawSkillDamage;
    }

    public virtual bool CanActivate(Vector3? targetPosition = null)
    {
        return data != null && !IsOnCooldown && !isActive;
    }

    public bool TryActivate(Vector3? targetPosition = null)
    {
        if (!CanActivate(targetPosition)) return false;

        if (!OnActivate(targetPosition)) return false;

        if (StartCooldownImmediately)
        {
            StartCooldown();
        }

        OnActivated?.Invoke(this);
        return true;
    }

    protected abstract bool OnActivate(Vector3? targetPosition);

    /// <summary>
    /// Dipanggil setiap frame oleh SkillManager untuk mengurangi cooldown (sudah dikalikan rate multiplier).
    /// </summary>
    public void TickCooldown(float scaledDeltaTime)
    {
        if (cooldownRemaining <= 0f || scaledDeltaTime <= 0f) return;

        cooldownRemaining = Mathf.Max(0f, cooldownRemaining - scaledDeltaTime);
        OnCooldownChanged?.Invoke(this, cooldownRemaining, lastCooldownDuration);

        if (cooldownRemaining <= 0f)
        {
            OnReady?.Invoke(this);
        }
    }

    /// <summary>
    /// Dipanggil setiap frame oleh SkillManager saat skill sedang aktif (durasi / tick).
    /// </summary>
    public virtual void TickActive(float deltaTime)
    {
    }

    public void ApplyUpgrade(SkillUpgradeModifier modifier)
    {
        bonusDamage += modifier.flatDamageBonus;
        bonusSplashDamage += modifier.flatSplashDamageBonus;
        bonusRadiusPercent += modifier.radiusPercentBonus;
        bonusFlatRadius += modifier.flatRadiusBonus;
        bonusDuration += modifier.flatDurationBonus;
        cooldownReduction += modifier.flatCooldownReduction;
        bonusSlowPercent += modifier.slowPercentBonus;
        bonusArmorPenetration += modifier.armorPenetrationBonus;
        bonusCritDamageMultiplier += modifier.bonusCritDamageMultiplier;

        if (modifier.focusSingleTarget)
        {
            focusSingleTarget = true;
        }
        focusedTargetDamageMultiplierBonus += modifier.focusedTargetDamageMultiplierBonus;

        if (modifier.dotDamagePerTick > 0f)
        {
            bonusDotDamagePerTick += modifier.dotDamagePerTick;
        }
        if (modifier.dotTickInterval > 0f)
        {
            dotTickInterval = modifier.dotTickInterval;
        }

        ultimateBonusAttackDamage += modifier.ultimateBonusAttackDamage;
        ultimateBonusAttackSpeedPercent += modifier.ultimateBonusAttackSpeedPercent;
        ultimateBonusCritChance += modifier.ultimateBonusCritChance;
        ultimateBonusCritMultiplier += modifier.ultimateBonusCritMultiplier;
        ultimateBonusArmorPenetration += modifier.ultimateBonusArmorPenetration;

        // Pastikan sisa cooldown tidak melebihi EffectiveCooldown baru setelah upgrade pengurang CD
        float newEffectiveCooldown = EffectiveCooldown;
        if (cooldownRemaining > newEffectiveCooldown)
        {
            cooldownRemaining = newEffectiveCooldown;
            lastCooldownDuration = newEffectiveCooldown;
            OnCooldownChanged?.Invoke(this, cooldownRemaining, lastCooldownDuration);
        }

        OnUpgraded?.Invoke(this);
    }

    public void ResetCooldown()
    {
        bool wasOnCooldown = cooldownRemaining > 0f;
        cooldownRemaining = 0f;
        lastCooldownDuration = EffectiveCooldown;
        OnCooldownChanged?.Invoke(this, 0f, lastCooldownDuration);

        if (wasOnCooldown)
        {
            OnReady?.Invoke(this);
        }
    }

    /// <summary>
    /// Mengurangi sisa cooldown secara langsung (misalnya dari kartu Epic Crit Cooldown Reduction).
    /// </summary>
    public void ReduceCooldown(float seconds)
    {
        if (seconds <= 0f || cooldownRemaining <= 0f) return;

        cooldownRemaining = Mathf.Max(0f, cooldownRemaining - seconds);
        OnCooldownChanged?.Invoke(this, cooldownRemaining, lastCooldownDuration);

        if (cooldownRemaining <= 0f)
        {
            OnReady?.Invoke(this);
        }
    }

    public virtual void ForceEnd()
    {
        if (!isActive) return;

        isActive = false;
        activeTimeRemaining = 0f;
        activeDurationTotal = 0f;
        OnEffectEnded?.Invoke(this);
    }

    public virtual void ResetSkill()
    {
        ForceEnd();

        bonusDamage = 0f;
        bonusSplashDamage = 0f;
        bonusRadiusPercent = 0f;
        bonusFlatRadius = 0f;
        bonusDuration = 0f;
        cooldownReduction = 0f;
        bonusSlowPercent = 0f;
        bonusArmorPenetration = 0f;
        bonusCritDamageMultiplier = 0f;

        focusSingleTarget = false;
        focusedTargetDamageMultiplierBonus = 0f;
        bonusDotDamagePerTick = 0f;
        dotTickInterval = 0f;

        ultimateBonusAttackDamage = 0f;
        ultimateBonusAttackSpeedPercent = 0f;
        ultimateBonusCritChance = 0f;
        ultimateBonusCritMultiplier = 0f;
        ultimateBonusArmorPenetration = 0f;

        ResetCooldown();
    }

    public virtual void DrawGizmos()
    {
    }

    protected void StartCooldown()
    {
        lastCooldownDuration = EffectiveCooldown;
        cooldownRemaining = lastCooldownDuration;
        OnCooldownChanged?.Invoke(this, cooldownRemaining, lastCooldownDuration);
    }

    protected void BeginActiveDuration(float duration)
    {
        isActive = true;
        activeDurationTotal = Mathf.Max(0f, duration);
        activeTimeRemaining = activeDurationTotal;
    }

    protected void EndActiveEffect()
    {
        if (!isActive) return;

        isActive = false;
        activeTimeRemaining = 0f;
        OnEffectEnded?.Invoke(this);
    }

    protected GameObject SpawnEffectPrefab(Vector3 position, float radiusScale = 0f, float autoDestroyAfter = 0f)
    {
        if (data == null || data.effectPrefab == null) return null;

        Transform parent = context.effectContainer;
        GameObject instance = UnityEngine.Object.Instantiate(data.effectPrefab, position, Quaternion.identity, parent);

        if (radiusScale > 0f)
        {
            float diameter = radiusScale * 2f;
            instance.transform.localScale = new Vector3(diameter, diameter, 1f);
        }

        if (autoDestroyAfter > 0f)
        {
            UnityEngine.Object.Destroy(instance, autoDestroyAfter);
        }

        return instance;
    }

    #region Shared Targeting & AoE Helpers

    protected static Enemy FindFrontlineEnemy()
    {
        IReadOnlyList<Enemy> enemies = Enemy.ActiveEnemies;
        Enemy frontline = null;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            float dist = enemy.DistanceToWall;
            if (dist < closestDistance)
            {
                closestDistance = dist;
                frontline = enemy;
            }
        }

        return frontline;
    }

    protected static Enemy FindClosestEnemyToPosition(Vector3 position)
    {
        IReadOnlyList<Enemy> enemies = Enemy.ActiveEnemies;
        Enemy closest = null;
        float bestSqrDist = float.MaxValue;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            float sqrDist = ((Vector2)enemy.transform.position - (Vector2)position).sqrMagnitude;
            if (sqrDist < bestSqrDist)
            {
                bestSqrDist = sqrDist;
                closest = enemy;
            }
        }

        return closest;
    }

    /// <summary>
    /// Mencari posisi musuh dengan jumlah tetangga terbanyak dalam radius (tie-breaker: paling dekat tembok).
    /// Cocok untuk auto-target skill AoE seperti Rain of Blades.
    /// </summary>
    protected static Vector3? FindBestClusterPosition(float radius)
    {
        IReadOnlyList<Enemy> enemies = Enemy.ActiveEnemies;
        if (enemies.Count == 0) return null;

        float radiusSqr = radius * radius;
        Enemy bestCenter = null;
        int bestCount = -1;
        float bestDistanceToWall = float.MaxValue;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy candidate = enemies[i];
            if (candidate == null || candidate.IsDead) continue;

            Vector2 centerPos = candidate.transform.position;
            int count = 0;

            for (int j = 0; j < enemies.Count; j++)
            {
                Enemy other = enemies[j];
                if (other == null || other.IsDead) continue;

                float sqrDist = ((Vector2)other.transform.position - centerPos).sqrMagnitude;
                if (sqrDist <= radiusSqr)
                {
                    count++;
                }
            }

            float distToWall = candidate.DistanceToWall;
            if (count > bestCount || (count == bestCount && distToWall < bestDistanceToWall))
            {
                bestCount = count;
                bestDistanceToWall = distToWall;
                bestCenter = candidate;
            }
        }

        return bestCenter != null ? bestCenter.transform.position : (Vector3?)null;
    }

    protected static void CollectEnemiesInRadius(
        Vector3 center,
        float radius,
        List<Enemy> results,
        Enemy exclude = null)
    {
        results.Clear();
        if (radius <= 0f) return;

        IReadOnlyList<Enemy> enemies = Enemy.ActiveEnemies;
        float radiusSqr = radius * radius;
        Vector2 center2D = center;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy == null || enemy.IsDead || enemy == exclude) continue;

            float sqrDist = ((Vector2)enemy.transform.position - center2D).sqrMagnitude;
            if (sqrDist <= radiusSqr)
            {
                results.Add(enemy);
            }
        }
    }

    #endregion
}
