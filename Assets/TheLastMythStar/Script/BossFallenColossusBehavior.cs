using System;
using UnityEngine;

/// <summary>
/// Perilaku khusus Boss Wave 15: Fallen Colossus.
/// GDD:
/// - Fase 1 (100%-50% HP): Summon 2 Shielded tiap 12 detik.
/// - Fase 2 (<50% HP): Enrage (Speed 0.75, Base ATK 110, tembak energi dari jarak 4 unit).
/// </summary>
[RequireComponent(typeof(Enemy))]
public class BossFallenColossusBehavior : MonoBehaviour
{
    [Header("Phase 1 — Summon (100% - 50% HP)")]
    [SerializeField] private EnemyDataSO phase1SummonData;
    [SerializeField] private GameObject phase1SummonPrefab;
    [SerializeField, Min(1)] private int phase1SummonCount = 2;
    [SerializeField, Min(1f)] private float phase1SummonInterval = 12f;
    [SerializeField, Min(0.2f)] private float summonRadius = 1.4f;

    [Header("Phase 2 — Enrage (<50% HP)")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float enrageHealthThreshold = 0.5f;
    [SerializeField, Min(0.1f)] private float enrageMoveSpeed = 0.75f;
    [SerializeField, Min(1f)] private float enrageBaseAttackDamage = 110f;
    [SerializeField, Min(0.5f)] private float enrageAttackRange = 4.0f;
    [SerializeField] private Color enrageTint = new Color(1f, 0.45f, 0.35f, 1f);

    private Enemy ownerEnemy;
    private SpriteRenderer spriteRenderer;
    private WaveManager waveManager;
    private float summonTimer;
    private bool isPhaseTwo;

    public event Action OnPhaseTwoEntered;
    public bool IsPhaseTwo => isPhaseTwo;

    private void Awake()
    {
        ownerEnemy = GetComponent<Enemy>();
        spriteRenderer = ownerEnemy != null && ownerEnemy.VisualSpriteRenderer != null
            ? ownerEnemy.VisualSpriteRenderer
            : GetComponentInChildren<SpriteRenderer>();
        waveManager = FindFirstObjectByType<WaveManager>();
        summonTimer = phase1SummonInterval;
    }

    private void OnEnable()
    {
        if (ownerEnemy != null)
        {
            ownerEnemy.OnHealthChanged += HandleHealthChanged;
        }
    }

    private void OnDisable()
    {
        if (ownerEnemy != null)
        {
            ownerEnemy.OnHealthChanged -= HandleHealthChanged;
        }
    }

    private void Update()
    {
        if (ownerEnemy == null || ownerEnemy.IsDead || ownerEnemy.IsRooted) return;
        if (ownerEnemy.TargetWall == null || ownerEnemy.TargetWall.IsDestroyed) return;

        if (!isPhaseTwo)
        {
            HandlePhaseOneSummon();
        }
    }

    private void HandleHealthChanged(float currentHP, float maxHP)
    {
        if (isPhaseTwo || maxHP <= 0f || ownerEnemy.IsDead) return;

        if (currentHP / maxHP < enrageHealthThreshold)
        {
            EnterPhaseTwo();
        }
    }

    private void HandlePhaseOneSummon()
    {
        if (phase1SummonData == null || phase1SummonPrefab == null) return;

        summonTimer -= Time.deltaTime;
        if (summonTimer <= 0f)
        {
            if (waveManager == null)
            {
                waveManager = FindFirstObjectByType<WaveManager>();
            }

            for (int i = 0; i < phase1SummonCount; i++)
            {
                float xOffset = (i == 0 ? -1f : 1f) * summonRadius;
                Vector3 spawnPos = transform.position + new Vector3(xOffset, 0.25f, 0f);

                GameObject minionObj = Instantiate(phase1SummonPrefab, spawnPos, Quaternion.identity);
                if (!minionObj.TryGetComponent<Enemy>(out Enemy minion))
                {
                    Destroy(minionObj);
                    continue;
                }

                minion.Initialize(phase1SummonData, ownerEnemy.TargetWall, ownerEnemy.WaveNumber);
                if (waveManager != null)
                {
                    waveManager.RegisterExternalEnemy(minion);
                }
            }

            Debug.Log(
                $"[Boss] Fallen Colossus (Fase 1) memanggil {phase1SummonCount}x {phase1SummonData.enemyName}!",
                this
            );
            summonTimer = phase1SummonInterval;
        }
    }

    private void EnterPhaseTwo()
    {
        isPhaseTwo = true;
        ownerEnemy.OverrideCombatStats(enrageMoveSpeed, enrageBaseAttackDamage, enrageAttackRange);

        if (spriteRenderer == null || !spriteRenderer.enabled)
        {
            spriteRenderer = ownerEnemy != null && ownerEnemy.VisualSpriteRenderer != null
                ? ownerEnemy.VisualSpriteRenderer
                : GetComponentInChildren<SpriteRenderer>();
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.color = enrageTint;
        }

        OnPhaseTwoEntered?.Invoke();
        Debug.Log(
            $"[Boss] FALLEN COLOSSUS ENRAGE (Fase 2)! Speed: {enrageMoveSpeed} | Base ATK: {enrageBaseAttackDamage} | Range: {enrageAttackRange}",
            this
        );
    }
}
