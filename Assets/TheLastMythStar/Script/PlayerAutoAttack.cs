using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerAutoAttack : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private Transform firePoint;

    [Header("Auto-Attack Settings")]
    [Tooltip("0 atau negatif berarti jangkauan 100% arena sesuai GDD.")]
    [SerializeField] private float maxRange = 0f;

    [Tooltip("Jarak geser horizontal antar panah saat menembak lebih dari 1 panah (misal saat Reality Marble).")]
    [SerializeField, Min(0f)] private float multiArrowSpawnOffset = 0.25f;

    private readonly List<Enemy> candidateBuffer = new List<Enemy>(32);
    private float attackCooldown;

    public event Action<Enemy> OnAttackFired;

    private void Awake()
    {
        if (playerStats == null)
        {
            playerStats = GetComponent<PlayerStats>();
        }

        if (firePoint == null)
        {
            firePoint = transform;
        }

        if (playerStats == null)
        {
            Debug.LogError("[PlayerAutoAttack] PlayerStats tidak ditemukan!", this);
        }
    }

    private void Update()
    {
        if (playerStats == null || playerStats.ArrowPrefab == null) return;

        if (attackCooldown > 0f)
        {
            attackCooldown -= Time.deltaTime;
            return;
        }

        CollectValidTargets();
        if (candidateBuffer.Count == 0) return;

        FireVolley();
        attackCooldown = playerStats.AttackInterval;
    }

    private void CollectValidTargets()
    {
        candidateBuffer.Clear();

        IReadOnlyList<Enemy> enemies = Enemy.ActiveEnemies;
        Vector3 origin = firePoint.position;
        float maxRangeSqr = maxRange > 0f ? maxRange * maxRange : float.PositiveInfinity;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            if (maxRange > 0f)
            {
                float distSqr = (enemy.transform.position - origin).sqrMagnitude;
                if (distSqr > maxRangeSqr) continue;
            }

            candidateBuffer.Add(enemy);
        }

        // Prioritaskan musuh yang paling dekat dengan tembok (ancaman terdepan)
        candidateBuffer.Sort(CompareThreatPriority);
    }

    private static int CompareThreatPriority(Enemy a, Enemy b)
    {
        return a.DistanceToWall.CompareTo(b.DistanceToWall);
    }

    private void FireVolley()
    {
        int arrowCount = playerStats.ArrowsPerShot;
        Enemy primaryTarget = candidateBuffer[0];

        for (int i = 0; i < arrowCount; i++)
        {
            // Distribusikan panah ke musuh terdepan; jika musuh lebih sedikit dari jumlah panah, fokus ke target utama
            Enemy target = candidateBuffer[i % candidateBuffer.Count];
            Vector3 spawnPos = GetArrowSpawnPosition(i, arrowCount);
            SpawnArrow(spawnPos, target);
        }

        OnAttackFired?.Invoke(primaryTarget);
    }

    private Vector3 GetArrowSpawnPosition(int index, int totalArrows)
    {
        if (totalArrows <= 1 || multiArrowSpawnOffset <= 0f)
        {
            return firePoint.position;
        }

        float centerOffset = (totalArrows - 1) * 0.5f;
        float xOffset = (index - centerOffset) * multiArrowSpawnOffset;
        return firePoint.position + new Vector3(xOffset, 0f, 0f);
    }

    private void SpawnArrow(Vector3 spawnPosition, Enemy target)
    {
        GameObject arrowObj = Instantiate(playerStats.ArrowPrefab, spawnPosition, Quaternion.identity);

        if (!arrowObj.TryGetComponent<ArrowProjectile>(out ArrowProjectile projectile))
        {
            Debug.LogWarning("[PlayerAutoAttack] ArrowPrefab tidak memiliki komponen ArrowProjectile!", arrowObj);
            Destroy(arrowObj);
            return;
        }

        float damage = playerStats.CalculateAutoAttackDamage(out bool isCrit);
        Vector2 direction = (Vector2)(target.transform.position - spawnPosition);

        projectile.Initialize(target, direction, damage, isCrit);
    }

    #region Greybox Debug Tools

    [ContextMenu("Debug/Test Reality Marble Buff (+100% ASPD, +2 Arrows)")]
    private void DebugEnableRealityMarble()
    {
        if (playerStats == null) return;
        playerStats.AddTemporaryAttackSpeedPercent(1f);
        playerStats.AddTemporaryBonusArrows(2);
    }

    [ContextMenu("Debug/Clear Reality Marble Buff")]
    private void DebugDisableRealityMarble()
    {
        if (playerStats == null) return;
        playerStats.AddTemporaryAttackSpeedPercent(-1f);
        playerStats.AddTemporaryBonusArrows(-2);
    }

    #endregion
}
