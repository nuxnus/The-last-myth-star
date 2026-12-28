using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Active Skill 2: Binding Chains (Crowd Control).
/// GDD: Cooldown 14s, Durasi 2.5s, Musuh terdepan + area kecil, 25 DMG awal + Root (tidak bisa jalan & menyerang).
/// </summary>
public class BindingChainsSkill : BaseSkill
{
    private readonly List<Enemy> hitBuffer = new List<Enemy>(32);

    private Vector3 activeCenter;
    private float activeRadius;
    private GameObject activeEffectInstance;

    public BindingChainsSkill(SkillDataSO skillData, SkillContext skillContext)
        : base(skillData, skillContext)
    {
    }

    public override bool CanActivate(Vector3? targetPosition = null)
    {
        if (!base.CanActivate(targetPosition)) return false;
        return targetPosition.HasValue || FindFrontlineEnemy() != null;
    }

    protected override bool OnActivate(Vector3? targetPosition)
    {
        Vector3 center;
        if (targetPosition.HasValue)
        {
            center = targetPosition.Value;
        }
        else
        {
            Enemy frontline = FindFrontlineEnemy();
            if (frontline == null) return false;
            center = frontline.transform.position;
        }

        activeCenter = center;
        activeRadius = EffectiveRadius;

        CollectEnemiesInRadius(activeCenter, activeRadius, hitBuffer);
        if (!targetPosition.HasValue && hitBuffer.Count == 0) return false;

        float damage = EffectiveDamage;
        float rootDuration = EffectiveDuration;
        int affectedCount = 0;

        for (int i = 0; i < hitBuffer.Count; i++)
        {
            Enemy enemy = hitBuffer[i];
            if (enemy == null || enemy.IsDead) continue;

            affectedCount++;
            enemy.TakeDamage(damage);

            if (!enemy.IsDead && data.appliesRoot && rootDuration > 0f)
            {
                enemy.ApplyRoot(rootDuration);
            }
        }

        BeginActiveDuration(rootDuration);
        activeEffectInstance = SpawnEffectPrefab(activeCenter, activeRadius);

        Debug.Log(
            $"[Skill] {data.skillName} aktif di {activeCenter} | Target: {affectedCount} musuh | " +
            $"DMG: {damage:F1} | Root: {rootDuration:F1}s | Radius: {activeRadius:F2}",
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

        Gizmos.color = data != null ? data.debugGizmoColor : Color.yellow;
        Gizmos.DrawWireSphere(activeCenter, activeRadius);
    }
}
