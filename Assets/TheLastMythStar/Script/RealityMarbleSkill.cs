using UnityEngine;

/// <summary>
/// Ultimate Skill (Slot 2 - Tetap): Reality Marble.
/// GDD: Cooldown 45s, Durasi 8s, Global:
/// - Attack Speed +100%
/// - +2 panah tambahan per auto-attack (total 3 panah/tembak)
/// - Cooldown Active Skill berjalan 1.5x lebih cepat.
/// Legendary Upgrade (Infinite Creation): menambah buff sementara +ATK, +ASPD, 100% Crit Chance, +50% Crit DMG, +50% Armor Penetration.
/// </summary>
public class RealityMarbleSkill : BaseSkill
{
    private float appliedAttackDamageBonus;
    private float appliedAttackSpeedBonus;
    private float appliedCritChanceBonus;
    private float appliedCritMultiplierBonus;
    private float appliedArmorPenBonus;
    private int appliedArrowBonus;
    private GameObject activeEffectInstance;

    public override float ActiveSkillCooldownRateMultiplier =>
        isActive && data != null ? Mathf.Max(1f, data.activeSkillCooldownRateMultiplier) : 1f;

    public RealityMarbleSkill(SkillDataSO skillData, SkillContext skillContext)
        : base(skillData, skillContext)
    {
    }

    public override bool CanActivate(Vector3? targetPosition = null)
    {
        return base.CanActivate(targetPosition) && context.playerStats != null;
    }

    protected override bool OnActivate(Vector3? targetPosition)
    {
        if (context.playerStats == null)
        {
            Debug.LogError("[RealityMarbleSkill] PlayerStats belum di-assign di SkillManager!", context.skillManager);
            return false;
        }

        appliedAttackDamageBonus = UltimateBonusAttackDamage;
        appliedAttackSpeedBonus = data.bonusAttackSpeedPercent + UltimateBonusAttackSpeedPercent;
        appliedCritChanceBonus = UltimateBonusCritChance;
        appliedCritMultiplierBonus = UltimateBonusCritMultiplier;
        appliedArmorPenBonus = UltimateBonusArmorPenetration;
        appliedArrowBonus = data.bonusArrowsPerShot;

        if (!Mathf.Approximately(appliedAttackDamageBonus, 0f))
        {
            context.playerStats.AddTemporaryAttackDamage(appliedAttackDamageBonus);
        }

        if (!Mathf.Approximately(appliedAttackSpeedBonus, 0f))
        {
            context.playerStats.AddTemporaryAttackSpeedPercent(appliedAttackSpeedBonus);
        }

        if (!Mathf.Approximately(appliedCritChanceBonus, 0f))
        {
            context.playerStats.AddTemporaryCritChance(appliedCritChanceBonus);
        }

        if (!Mathf.Approximately(appliedCritMultiplierBonus, 0f))
        {
            context.playerStats.AddTemporaryCritMultiplier(appliedCritMultiplierBonus);
        }

        if (!Mathf.Approximately(appliedArmorPenBonus, 0f))
        {
            context.playerStats.AddTemporaryArmorPenetration(appliedArmorPenBonus);
        }

        if (appliedArrowBonus != 0)
        {
            context.playerStats.AddTemporaryBonusArrows(appliedArrowBonus);
        }

        float duration = EffectiveDuration;
        BeginActiveDuration(duration);

        Vector3 fxPosition = context.skillManager != null ? context.skillManager.transform.position : Vector3.zero;
        activeEffectInstance = SpawnEffectPrefab(fxPosition);

        int effectiveArrowBonus = context.playerStats.EffectiveTempBonusArrows;
        string synergyTag = context.playerStats.HasAdditionalArrow ? " (Sinergi Twin Arrows 2x)" : string.Empty;
        Debug.Log(
            $"[Ultimate] {data.skillName} AKTIF ({duration:F1}s)! " +
            $"ATK +{appliedAttackDamageBonus:F0} | ASPD +{appliedAttackSpeedBonus * 100f:F0}% | " +
            $"+{effectiveArrowBonus} Panah{synergyTag} (Total {context.playerStats.ArrowsPerShot}) | " +
            $"Crit +{appliedCritChanceBonus * 100f:F0}% (CDMG +{appliedCritMultiplierBonus * 100f:F0}%) | " +
            $"ArmPen +{appliedArmorPenBonus * 100f:F0}%",
            context.skillManager
        );

        return true;
    }

    public override void TickActive(float deltaTime)
    {
        if (!isActive) return;

        activeTimeRemaining -= deltaTime;
        if (activeTimeRemaining <= 0f)
        {
            RemoveBuffsAndCleanup();
            EndActiveEffect();
            Debug.Log($"[Ultimate] {data.skillName} berakhir.", context.skillManager);
        }
    }

    public override void ForceEnd()
    {
        RemoveBuffsAndCleanup();
        base.ForceEnd();
    }

    private void RemoveBuffsAndCleanup()
    {
        if (context.playerStats != null)
        {
            if (!Mathf.Approximately(appliedAttackDamageBonus, 0f))
            {
                context.playerStats.AddTemporaryAttackDamage(-appliedAttackDamageBonus);
            }

            if (!Mathf.Approximately(appliedAttackSpeedBonus, 0f))
            {
                context.playerStats.AddTemporaryAttackSpeedPercent(-appliedAttackSpeedBonus);
            }

            if (!Mathf.Approximately(appliedCritChanceBonus, 0f))
            {
                context.playerStats.AddTemporaryCritChance(-appliedCritChanceBonus);
            }

            if (!Mathf.Approximately(appliedCritMultiplierBonus, 0f))
            {
                context.playerStats.AddTemporaryCritMultiplier(-appliedCritMultiplierBonus);
            }

            if (!Mathf.Approximately(appliedArmorPenBonus, 0f))
            {
                context.playerStats.AddTemporaryArmorPenetration(-appliedArmorPenBonus);
            }

            if (appliedArrowBonus != 0)
            {
                context.playerStats.AddTemporaryBonusArrows(-appliedArrowBonus);
            }
        }

        appliedAttackDamageBonus = 0f;
        appliedAttackSpeedBonus = 0f;
        appliedCritChanceBonus = 0f;
        appliedCritMultiplierBonus = 0f;
        appliedArmorPenBonus = 0f;
        appliedArrowBonus = 0;

        if (activeEffectInstance != null)
        {
            if (activeEffectInstance.TryGetComponent<RealityMarbleAuraVFX>(out RealityMarbleAuraVFX auraVfx))
            {
                auraVfx.FadeOutAndDestroy();
            }
            else
            {
                UnityEngine.Object.Destroy(activeEffectInstance);
            }

            activeEffectInstance = null;
        }
    }
}
