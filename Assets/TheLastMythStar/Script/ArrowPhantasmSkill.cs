using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Active Skill 2 (Archer): Arrow Phantasm (Single-Target / Burst).
/// Cooldown 10s, Instan (Next Shot) / Ledakan kecil, 140 DMG utama (Abaikan 50% Armor) + 50 DMG splash sekitar.
/// Ikut ter-scaling oleh ATK, Crit Chance, Crit DMG, dan Armor Penetration pemain.
/// </summary>
public class ArrowPhantasmSkill : BaseSkill
{
    private const float ExplosionGizmoDuration = 0.6f;

    private readonly List<Enemy> splashBuffer = new List<Enemy>(32);

    private Vector3 lastExplosionCenter;
    private float lastExplosionRadius;
    private float explosionGizmoTimer;

    protected override bool StartCooldownImmediately => false;

    public ArrowPhantasmSkill(SkillDataSO skillData, SkillContext skillContext)
        : base(skillData, skillContext)
    {
    }

    protected override bool OnActivate(Vector3? targetPosition)
    {
        Enemy preferredTarget = targetPosition.HasValue
            ? FindClosestEnemyToPosition(targetPosition.Value)
            : null;

        float mainDamage = RollSkillDamage(EffectiveDamage, out bool mainIsCrit);
        float splashDamage = EffectiveSplashDamage;
        float splashRadius = EffectiveRadius;
        float armorPen = EffectiveTotalArmorPenetration;

        if (context.playerAutoAttack != null)
        {
            isActive = true;
            activeDurationTotal = 0f;
            activeTimeRemaining = 0f;

            EmpoweredShotData shotData = new EmpoweredShotData
            {
                damage = mainDamage,
                isCrit = mainIsCrit,
                armorPenetration = armorPen,
                projectilePrefabOverride = data.projectilePrefabOverride,
                preferredTarget = preferredTarget,
                onHitCallback = (primaryTarget, hitPos) =>
                {
                    TriggerSplashExplosion(primaryTarget, hitPos, splashRadius, splashDamage, armorPen);
                },
                onShotFired = HandleEmpoweredShotFired
            };

            context.playerAutoAttack.ArmEmpoweredShot(shotData, resetAttackCooldown: true);

            Debug.Log(
                $"[Skill] {data.skillName} siap (Next Shot) | Main DMG: {mainDamage:F1}{(mainIsCrit ? " [CRIT]" : "")} " +
                $"(Armor Pen {armorPen * 100f:F0}%) | Splash Base: {splashDamage:F1} (Radius {splashRadius:F2})",
                context.skillManager
            );

            return true;
        }

        // Fallback jika diuji tanpa PlayerAutoAttack di Scene greybox
        Enemy fallbackTarget = preferredTarget ?? FindFrontlineEnemy();
        if (fallbackTarget == null) return false;

        Vector3 hitPosition = fallbackTarget.transform.position;
        fallbackTarget.TakeDamage(mainDamage, mainIsCrit, armorPen);
        TriggerSplashExplosion(fallbackTarget, hitPosition, splashRadius, splashDamage, armorPen);
        StartCooldown();

        Debug.Log(
            $"[Skill] {data.skillName} (Direct Fallback) | Main DMG: {mainDamage:F1}{(mainIsCrit ? " [CRIT]" : "")} " +
            $"(Armor Pen {armorPen * 100f:F0}%) | Splash Base: {splashDamage:F1}",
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
        float splashDamage,
        float armorPen)
    {
        lastExplosionCenter = hitPosition;
        lastExplosionRadius = splashRadius;
        explosionGizmoTimer = ExplosionGizmoDuration;

        AudioManager.Instance?.PlaySkillImpact(data);
        SpawnEffectPrefab(hitPosition, splashRadius, autoDestroyAfter: 0.75f);

        if (splashRadius <= 0f || splashDamage <= 0f) return;

        CollectEnemiesInRadius(hitPosition, splashRadius, splashBuffer, exclude: primaryTarget);

        for (int i = 0; i < splashBuffer.Count; i++)
        {
            Enemy nearbyEnemy = splashBuffer[i];
            if (nearbyEnemy == null || nearbyEnemy.IsDead) continue;

            float rolledSplash = RollSkillDamage(splashDamage, out bool splashCrit);
            nearbyEnemy.TakeDamage(rolledSplash, splashCrit, armorPen);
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
