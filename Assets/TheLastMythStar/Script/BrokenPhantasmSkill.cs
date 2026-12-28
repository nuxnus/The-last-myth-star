using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Active Skill 3: Broken Phantasm (Single-Target / Burst).
/// GDD: Cooldown 10s, Instan (Next Shot) / Ledakan kecil, 140 DMG utama (Abaikan 50% Armor) + 50 DMG splash sekitar.
/// </summary>
public class BrokenPhantasmSkill : BaseSkill
{
    private const float ExplosionGizmoDuration = 0.6f;

    private readonly List<Enemy> splashBuffer = new List<Enemy>(32);

    private Vector3 lastExplosionCenter;
    private float lastExplosionRadius;
    private float explosionGizmoTimer;

    protected override bool StartCooldownImmediately => false;

    public BrokenPhantasmSkill(SkillDataSO skillData, SkillContext skillContext)
        : base(skillData, skillContext)
    {
    }

    protected override bool OnActivate(Vector3? targetPosition)
    {
        Enemy preferredTarget = targetPosition.HasValue
            ? FindClosestEnemyToPosition(targetPosition.Value)
            : null;

        float mainDamage = EffectiveDamage;
        float splashDamage = EffectiveSplashDamage;
        float splashRadius = EffectiveRadius;
        float armorPen = EffectiveArmorPenetration;

        if (context.playerAutoAttack != null)
        {
            isActive = true;
            activeDurationTotal = 0f;
            activeTimeRemaining = 0f;

            EmpoweredShotData shotData = new EmpoweredShotData
            {
                damage = mainDamage,
                armorPenetration = armorPen,
                projectilePrefabOverride = data.projectilePrefabOverride,
                preferredTarget = preferredTarget,
                onHitCallback = (primaryTarget, hitPos) =>
                {
                    TriggerSplashExplosion(primaryTarget, hitPos, splashRadius, splashDamage);
                },
                onShotFired = HandleEmpoweredShotFired
            };

            context.playerAutoAttack.ArmEmpoweredShot(shotData, resetAttackCooldown: true);

            Debug.Log(
                $"[Skill] {data.skillName} siap (Next Shot) | Main DMG: {mainDamage:F1} " +
                $"(Armor Pen {armorPen * 100f:F0}%) | Splash: {splashDamage:F1} (Radius {splashRadius:F2})",
                context.skillManager
            );

            return true;
        }

        // Fallback jika diuji tanpa PlayerAutoAttack di Scene greybox
        Enemy fallbackTarget = preferredTarget ?? FindFrontlineEnemy();
        if (fallbackTarget == null) return false;

        Vector3 hitPosition = fallbackTarget.transform.position;
        fallbackTarget.TakeDamage(mainDamage, false, armorPen);
        TriggerSplashExplosion(fallbackTarget, hitPosition, splashRadius, splashDamage);
        StartCooldown();

        Debug.Log(
            $"[Skill] {data.skillName} (Direct Fallback) | Main DMG: {mainDamage:F1} " +
            $"(Armor Pen {armorPen * 100f:F0}%) | Splash: {splashDamage:F1}",
            context.skillManager
        );

        return true;
    }

    private void HandleEmpoweredShotFired()
    {
        StartCooldown();
        EndActiveEffect();
    }

    private void TriggerSplashExplosion(
        Enemy primaryTarget,
        Vector3 hitPosition,
        float splashRadius,
        float splashDamage)
    {
        lastExplosionCenter = hitPosition;
        lastExplosionRadius = splashRadius;
        explosionGizmoTimer = ExplosionGizmoDuration;

        SpawnEffectPrefab(hitPosition, splashRadius, autoDestroyAfter: 0.75f);

        if (splashRadius <= 0f || splashDamage <= 0f) return;

        CollectEnemiesInRadius(hitPosition, splashRadius, splashBuffer, exclude: primaryTarget);

        for (int i = 0; i < splashBuffer.Count; i++)
        {
            Enemy nearbyEnemy = splashBuffer[i];
            if (nearbyEnemy == null || nearbyEnemy.IsDead) continue;

            nearbyEnemy.TakeDamage(splashDamage);
        }
    }

    public override void TickActive(float deltaTime)
    {
        if (explosionGizmoTimer > 0f)
        {
            explosionGizmoTimer = Mathf.Max(0f, explosionGizmoTimer - deltaTime);
        }
    }

    public override void ForceEnd()
    {
        if (isActive && context.playerAutoAttack != null)
        {
            context.playerAutoAttack.ClearEmpoweredShot();
        }

        explosionGizmoTimer = 0f;
        base.ForceEnd();
    }

    public override void DrawGizmos()
    {
        if (explosionGizmoTimer <= 0f) return;

        Gizmos.color = data != null ? data.debugGizmoColor : Color.red;
        Gizmos.DrawWireSphere(lastExplosionCenter, lastExplosionRadius);
    }
}
