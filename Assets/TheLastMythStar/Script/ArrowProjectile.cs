using System;
using UnityEngine;

public class ArrowProjectile : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(1f)] private float speed = 18f;
    [SerializeField, Min(0.1f)] private float maxLifetime = 3f;
    [SerializeField, Min(0.05f)] private float fallbackHitRadius = 0.35f;

    private Enemy target;
    private Vector2 moveDirection = Vector2.up;
    private float damage;
    private bool isCrit;
    private float armorPenetration;
    private Action<Enemy, Vector3> onHitCallback;
    private float lifetimeTimer;
    private bool hasHit;
    private bool isInitialized;

    public void Initialize(
        Enemy targetEnemy,
        Vector2 initialDirection,
        float arrowDamage,
        bool isCriticalHit,
        float armorPen = 0f,
        Action<Enemy, Vector3> onHit = null)
    {
        target = targetEnemy;
        moveDirection = initialDirection.sqrMagnitude > 0.0001f
            ? initialDirection.normalized
            : Vector2.up;

        damage = arrowDamage;
        isCrit = isCriticalHit;
        armorPenetration = Mathf.Clamp01(armorPen);
        onHitCallback = onHit;
        lifetimeTimer = maxLifetime;
        hasHit = false;
        isInitialized = true;

        UpdateRotation();
    }

    private void Update()
    {
        if (!isInitialized || hasHit) return;

        lifetimeTimer -= Time.deltaTime;
        if (lifetimeTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // Track target selama masih hidup; jika target sudah mati di tengah jalan, lanjut lurus
        if (target != null && !target.IsDead)
        {
            Vector2 toTarget = (Vector2)target.transform.position - (Vector2)transform.position;
            float stepDistance = speed * Time.deltaTime;

            // Fallback hit check agar tetap bekerja di greybox walau Collider2D belum diset
            if (toTarget.sqrMagnitude <= Mathf.Max(fallbackHitRadius * fallbackHitRadius, stepDistance * stepDistance))
            {
                HitEnemy(target);
                return;
            }

            moveDirection = toTarget.normalized;
            UpdateRotation();
        }

        transform.position += (Vector3)(moveDirection * (speed * Time.deltaTime));
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isInitialized || hasHit) return;

        if (other.TryGetComponent<Enemy>(out Enemy hitEnemy) && !hitEnemy.IsDead)
        {
            HitEnemy(hitEnemy);
        }
    }

    private void HitEnemy(Enemy enemy)
    {
        if (hasHit || enemy == null || enemy.IsDead) return;

        hasHit = true;
        Vector3 hitPosition = enemy.transform.position;
        enemy.TakeDamage(damage, isCrit, armorPenetration);
        onHitCallback?.Invoke(enemy, hitPosition);
        Destroy(gameObject);
    }

    private void UpdateRotation()
    {
        // Asumsi sprite panah menghadap ke atas (+Y) sesuai orientasi vertical top-down 9:16
        transform.up = moveDirection;
    }
}
