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
/// </summary>
public abstract class BaseSkill
{
    private const float MinEffectiveCooldown = 1.5f;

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

    public float EffectiveCooldown => data != null
        ? Mathf.Max(MinEffectiveCooldown, data.baseCooldown - cooldownReduction)
        : MinEffectiveCooldown;

    public float EffectiveDuration => data != null
        ? Mathf.Max(0f, data.baseDuration + bonusDuration)
        : 0f;

    public float EffectiveDamage => data != null
        ? Mathf.Max(0f, data.baseDamage + bonusDamage)
        : 0f;

    public float EffectiveSplashDamage => data != null
        ? Mathf.Max(0f, data.baseSplashDamage + bonusSplashDamage)
        : 0f;

    public float EffectiveRadius => data != null
        ? Mathf.Max(0f, (data.baseRadius + bonusFlatRadius) * (1f + bonusRadiusPercent))
        : 0f;

    public float EffectiveSlowPercent => data != null
        ? Mathf.Clamp(data.baseSlowPercent + bonusSlowPercent, 0f, 0.85f)
        : 0f;

    public float EffectiveArmorPenetration => data != null
        ? Mathf.Clamp01(data.baseArmorPenetration + bonusArmorPenetration)
        : 0f;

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
