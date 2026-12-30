using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Active Skill 1 (Archer): Rain of Arrows (AoE / Control).
/// Cooldown 12s, Durasi 3s, 12 DMG tiap 0.3s + Slow 20%.
/// </summary>
public class RainOfArrowsSkill : BaseSkill
{
    private readonly List<Enemy> hitBuffer = new List<Enemy>(32);

    private Vector3 activeCenter;
    private float activeRadius;
    private float activeTickInterval;
    private float tickTimer;
    private Enemy lockedTarget;
    private GameObject activeEffectInstance;

    public RainOfArrowsSkill(SkillDataSO skillData, SkillContext skillContext)
        : base(skillData, skillContext)
    {
    }

    public override bool CanActivate(Vector3? targetPosition = null)
    {
        if (!base.CanActivate(targetPosition)) return false;
        return targetPosition.HasValue || Enemy.ActiveEnemies.Count > 0;
    }

    protected override bool OnActivate(Vector3? targetPosition)
    {
        activeRadius = EffectiveRadius;
        activeTickInterval = Mathf.Max(0.05f, data.tickInterval);
        lockedTarget = null;

        float vfxRadius = activeRadius;

        if (IsFocusedSingleTarget)
        {
            lockedTarget = targetPosition.HasValue
                ? FindClosestEnemyToPosition(targetPosition.Value)
                : FindFrontlineEnemy();

            if (lockedTarget == null) return false;

            activeCenter = lockedTarget.transform.position;
            vfxRadius = Mathf.Max(0.85f, activeRadius * 0.55f);
        }
        else
        {
            Vector3? resolvedCenter = targetPosition ?? FindBestClusterPosition(activeRadius);
            if (!resolvedCenter.HasValue) return false;
            activeCenter = resolvedCenter.Value;
        }

        float duration = EffectiveDuration;
        BeginActiveDuration(duration);
        activeEffectInstance = SpawnEffectPrefab(activeCenter, vfxRadius);

        // Tick pertama langsung mengenai musuh saat diaktifkan agar terasa responsif
        ApplyArrowTick();
        tickTimer = activeTickInterval;

        Debug.Log(
            $"[Skill] {data.skillName}{(IsFocusedSingleTarget ? " [Focused]" : "")} aktif di {activeCenter} | " +
            $"DMG/tick: {EffectiveDamage:F1} | Slow: {EffectiveSlowPercent * 100f:F0}% | Durasi: {duration:F1}s",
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
            CleanupEffect();
            lockedTarget = null;
            EndActiveEffect();
            return;
        }

        if (IsFocusedSingleTarget)
        {
            if (lockedTarget == null || lockedTarget.IsDead)
            {
                lockedTarget = FindFrontlineEnemy();
            }

            if (lockedTarget != null && !lockedTarget.IsDead)
            {
                activeCenter = lockedTarget.transform.position;
                if (activeEffectInstance != null)
                {
                    activeEffectInstance.transform.position = activeCenter;
                }
            }
        }

        tickTimer -= deltaTime;
        while (tickTimer <= 0f && isActive)
        {
            ApplyArrowTick();
            tickTimer += activeTickInterval;
        }
    }

    private void ApplyArrowTick()
    {
        float baseTickDamage = EffectiveDamage;
        float slowPercent = EffectiveSlowPercent;
        float slowDuration = Mathf.Max(activeTickInterval + 0.1f, data.slowLingerDuration);
        float armorPen = EffectiveTotalArmorPenetration;

        if (IsFocusedSingleTarget)
        {
            if (lockedTarget == null || lockedTarget.IsDead)
            {
                lockedTarget = FindFrontlineEnemy();
            }

            if (lockedTarget == null || lockedTarget.IsDead) return;

            activeCenter = lockedTarget.transform.position;
            if (activeEffectInstance != null)
            {
                activeEffectInstance.transform.position = activeCenter;
            }

            float focusedDamage = RollSkillDamage(baseTickDamage * FocusedTargetDamageMultiplier, out bool isCrit);
            lockedTarget.TakeDamage(focusedDamage, isCrit, armorPen);

            if (!lockedTarget.IsDead && slowPercent > 0f)
            {
                lockedTarget.ApplySlow(slowPercent, slowDuration);
            }
            return;
        }

        CollectEnemiesInRadius(activeCenter, activeRadius, hitBuffer);

        for (int i = 0; i < hitBuffer.Count; i++)
        {
            Enemy enemy = hitBuffer[i];
            if (enemy == null || enemy.IsDead) continue;

            float tickDamage = RollSkillDamage(baseTickDamage, out bool isCrit);
            enemy.TakeDamage(tickDamage, isCrit, armorPen);

            if (!enemy.IsDead && slowPercent > 0f)
            {
                enemy.ApplySlow(slowPercent, slowDuration);
            }
        }
    }

    public override void ForceEnd()
    {
        CleanupEffect();
        lockedTarget = null;
        base.ForceEnd();
    }

    private void CleanupEffect()
    {
        if (activeEffectInstance != null)
        {
            UnityEngine.Object.Destroy(activeEffectInstance);
            activeEffectInstance = null;
        }
    }

    public override void DrawGizmos()
    {
        if (!isActive) return;

        Gizmos.color = data != null ? data.debugGizmoColor : Color.cyan;
        float gizmoRadius = IsFocusedSingleTarget ? Mathf.Max(0.85f, activeRadius * 0.55f) : activeRadius;
        Gizmos.DrawWireSphere(activeCenter, gizmoRadius);
    }
}
