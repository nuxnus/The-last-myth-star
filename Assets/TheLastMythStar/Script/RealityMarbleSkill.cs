using UnityEngine;

/// <summary>
/// Ultimate Skill (Slot 2 - Tetap): Reality Marble.
/// GDD: Cooldown 45s, Durasi 8s, Global:
/// - Attack Speed +100%
/// - +2 panah tambahan per auto-attack (total 3 panah/tembak)
/// - Cooldown Active Skill berjalan 1.5x lebih cepat.
/// </summary>
public class RealityMarbleSkill : BaseSkill
{
    private float appliedAttackSpeedBonus;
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

        appliedAttackSpeedBonus = data.bonusAttackSpeedPercent;
        appliedArrowBonus = data.bonusArrowsPerShot;

        if (appliedAttackSpeedBonus != 0f)
        {
            context.playerStats.AddTemporaryAttackSpeedPercent(appliedAttackSpeedBonus);
        }

        if (appliedArrowBonus != 0)
        {
            context.playerStats.AddTemporaryBonusArrows(appliedArrowBonus);
        }

        float duration = EffectiveDuration;
        BeginActiveDuration(duration);

        Vector3 fxPosition = context.skillManager != null ? context.skillManager.transform.position : Vector3.zero;
        activeEffectInstance = SpawnEffectPrefab(fxPosition);

        Debug.Log(
            $"[Ultimate] {data.skillName} AKTIF ({duration:F1}s)! " +
            $"ASPD +{appliedAttackSpeedBonus * 100f:F0}% | +{appliedArrowBonus} Panah | " +
            $"Active CD Speed {ActiveSkillCooldownRateMultiplier:F1}x",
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
            if (appliedAttackSpeedBonus != 0f)
            {
                context.playerStats.AddTemporaryAttackSpeedPercent(-appliedAttackSpeedBonus);
            }

            if (appliedArrowBonus != 0)
            {
                context.playerStats.AddTemporaryBonusArrows(-appliedArrowBonus);
            }
        }

        appliedAttackSpeedBonus = 0f;
        appliedArrowBonus = 0;

        if (activeEffectInstance != null)
        {
            UnityEngine.Object.Destroy(activeEffectInstance);
            activeEffectInstance = null;
        }
    }
}
