using System;
using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] private PlayerDataSO playerData;

    // Permanent upgrade modifiers (from Upgrade Cards)
    private float bonusAttackDamage;
    private float bonusAttackSpeedPercent;
    private float bonusCritChance;
    private float bonusCritMultiplier;
    private int bonusArrowsPerShot;

    // Temporary buff modifiers (e.g., Reality Marble ultimate)
    private float tempAttackSpeedPercent;
    private int tempBonusArrowsPerShot;

    public event Action OnStatsChanged;

    public PlayerDataSO Data => playerData;
    public GameObject ArrowPrefab => playerData != null ? playerData.arrowPrefab : null;

    public float AttackDamage => playerData != null
        ? Mathf.Max(1f, playerData.baseAttackDamage + bonusAttackDamage)
        : 0f;

    public float AttackSpeed => playerData != null
        ? Mathf.Max(0.1f, playerData.baseAttackSpeed * (1f + bonusAttackSpeedPercent + tempAttackSpeedPercent))
        : 0.1f;

    public float AttackInterval => 1f / AttackSpeed;

    public float CritChance => playerData != null
        ? Mathf.Clamp01(playerData.baseCritChance + bonusCritChance)
        : 0f;

    public float CritMultiplier => playerData != null
        ? Mathf.Max(1f, playerData.baseCritMultiplier + bonusCritMultiplier)
        : 1f;

    public int ArrowsPerShot => playerData != null
        ? Mathf.Max(1, playerData.baseArrowsPerShot + bonusArrowsPerShot + tempBonusArrowsPerShot)
        : 1;

    private void Awake()
    {
        if (playerData == null)
        {
            Debug.LogError("[PlayerStats] PlayerDataSO belum di-assign di Inspector!", this);
            return;
        }

        ResetStats();
    }

    public void Initialize(PlayerDataSO data)
    {
        playerData = data;
        ResetStats();
    }

    public void ResetStats()
    {
        bonusAttackDamage = 0f;
        bonusAttackSpeedPercent = 0f;
        bonusCritChance = 0f;
        bonusCritMultiplier = 0f;
        bonusArrowsPerShot = 0;

        tempAttackSpeedPercent = 0f;
        tempBonusArrowsPerShot = 0;

        OnStatsChanged?.Invoke();
    }

    /// <summary>
    /// Menghitung damage satu anak panah auto-attack termasuk roll critical hit.
    /// </summary>
    public float CalculateAutoAttackDamage(out bool isCrit)
    {
        isCrit = UnityEngine.Random.value < CritChance;
        return isCrit ? AttackDamage * CritMultiplier : AttackDamage;
    }

    #region Permanent Upgrades (Upgrade Cards)

    /// <summary>
    /// Contoh: Sharpened Arrowheads (+5 Base ATK).
    /// </summary>
    public void AddAttackDamage(float flatAmount)
    {
        bonusAttackDamage += flatAmount;
        OnStatsChanged?.Invoke();
    }

    /// <summary>
    /// Contoh: Swift Draw (+0.15f untuk +15% Attack Speed).
    /// </summary>
    public void AddAttackSpeedPercent(float percent)
    {
        bonusAttackSpeedPercent += percent;
        OnStatsChanged?.Invoke();
    }

    /// <summary>
    /// Contoh: Eagle Eye (+0.10f Crit Chance).
    /// </summary>
    public void AddCritChance(float amount)
    {
        bonusCritChance += amount;
        OnStatsChanged?.Invoke();
    }

    /// <summary>
    /// Contoh: Eagle Eye (+0.25f Crit DMG).
    /// </summary>
    public void AddCritMultiplier(float amount)
    {
        bonusCritMultiplier += amount;
        OnStatsChanged?.Invoke();
    }

    public void AddBonusArrowsPerShot(int amount)
    {
        bonusArrowsPerShot += amount;
        OnStatsChanged?.Invoke();
    }

    #endregion

    #region Temporary Buffs (Ultimate / Skills)

    /// <summary>
    /// Contoh: Reality Marble (+1.0f saat mulai, -1.0f saat selesai).
    /// </summary>
    public void AddTemporaryAttackSpeedPercent(float deltaPercent)
    {
        tempAttackSpeedPercent += deltaPercent;
        OnStatsChanged?.Invoke();
    }

    /// <summary>
    /// Contoh: Reality Marble (+2 saat mulai, -2 saat selesai).
    /// </summary>
    public void AddTemporaryBonusArrows(int deltaArrows)
    {
        tempBonusArrowsPerShot += deltaArrows;
        OnStatsChanged?.Invoke();
    }

    #endregion

    #region Greybox Debug Tools

    [ContextMenu("Debug/Log Current Stats")]
    private void DebugLogStats()
    {
        Debug.Log(
            $"[PlayerStats] ATK: {AttackDamage:F1} | ASPD: {AttackSpeed:F2}/s ({AttackInterval:F2}s) | " +
            $"Crit: {CritChance * 100f:F0}% (x{CritMultiplier:F2}) | Arrows: {ArrowsPerShot} | " +
            $"Est. Base DPS: {AttackDamage * AttackSpeed * ArrowsPerShot:F1}",
            this
        );
    }

    [ContextMenu("Debug/Apply Sharpened Arrowheads (+5 ATK)")]
    private void DebugApplySharpenedArrowheads()
    {
        AddAttackDamage(5f);
        DebugLogStats();
    }

    [ContextMenu("Debug/Apply Swift Draw (+15% ASPD)")]
    private void DebugApplySwiftDraw()
    {
        AddAttackSpeedPercent(0.15f);
        DebugLogStats();
    }

    [ContextMenu("Debug/Apply Eagle Eye (+10% Crit, +25% Crit DMG)")]
    private void DebugApplyEagleEye()
    {
        AddCritChance(0.10f);
        AddCritMultiplier(0.25f);
        DebugLogStats();
    }

    #endregion
}
