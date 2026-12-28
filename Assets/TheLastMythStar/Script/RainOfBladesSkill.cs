using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Active Skill 1: Rain of Blades (AoE / Control).
/// GDD: Cooldown 12s, Durasi 3s, 12 DMG tiap 0.3s (~120 DMG total) + Slow 20%.
/// </summary>
public class RainOfBladesSkill : BaseSkill
{
    private readonly List<Enemy> hitBuffer = new List<Enemy>(32);

    private Vector3 activeCenter;
    private float activeRadius;
    private float activeTickInterval;
    private float tickTimer;
    private GameObject activeEffectInstance;

    public RainOfBladesSkill(SkillDataSO skillData, SkillContext skillContext)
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

        Vector3? resolvedCenter = targetPosition ?? FindBestClusterPosition(activeRadius);
        if (!resolvedCenter.HasValue) return false;

        activeCenter = resolvedCenter.Value;
        activeTickInterval = Mathf.Max(0.05f, data.tickInterval);

        float duration = EffectiveDuration;
        BeginActiveDuration(duration);
        activeEffectInstance = SpawnEffectPrefab(activeCenter, activeRadius);

        // Tick pertama langsung mengenai musuh saat diaktifkan agar terasa responsif
        ApplyBladeTick();
        tickTimer = activeTickInterval;

        Debug.Log(
            $"[Skill] {data.skillName} aktif di {activeCenter} | Radius: {activeRadius:F2} | " +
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
            EndActiveEffect();
            return;
        }

        tickTimer -= deltaTime;
        while (tickTimer <= 0f && isActive)
        {
            ApplyBladeTick();
            tickTimer += activeTickInterval;
        }
    }

    private void ApplyBladeTick()
    {
        CollectEnemiesInRadius(activeCenter, activeRadius, hitBuffer);

        float damage = EffectiveDamage;
        float slowPercent = EffectiveSlowPercent;
        float slowDuration = Mathf.Max(activeTickInterval + 0.1f, data.slowLingerDuration);

        for (int i = 0; i < hitBuffer.Count; i++)
        {
            Enemy enemy = hitBuffer[i];
            if (enemy == null || enemy.IsDead) continue;

            enemy.TakeDamage(damage);

            if (!enemy.IsDead && slowPercent > 0f)
            {
                enemy.ApplySlow(slowPercent, slowDuration);
            }
        }
    }

    public override void ForceEnd()
    {
        CleanupEffect();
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
        Gizmos.DrawWireSphere(activeCenter, activeRadius);
    }
}
