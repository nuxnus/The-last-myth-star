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
    private float bonusArmorPenetration;
    private int bonusArrowsPerShot;

    // Epic Archer mechanic modifiers (from Epic Upgrade Cards)
    private int additionalArrowTargets;
    private float additionalArrowDamageRatio;
    private float critCooldownReductionAmount;
    private float phantomStackBonusAspdPerStack;
    private int currentPhantomStacks;
    private int maxPhantomStacks;

    // Temporary buff modifiers (e.g., Reality Marble ultimate)
    private float tempAttackDamage;
    private float tempAttackSpeedPercent;
    private float tempCritChance;
    private float tempCritMultiplier;
    private float tempArmorPenetration;
    private int tempBonusArrowsPerShot;

    public event Action OnStatsChanged;

    public PlayerDataSO Data => playerData;
    public GameObject ArrowPrefab => playerData != null ? playerData.arrowPrefab : null;

    public float BaseAttackDamage => playerData != null ? playerData.baseAttackDamage : 0f;

    public float AttackDamage => playerData != null
        ? Mathf.Max(1f, playerData.baseAttackDamage + bonusAttackDamage + tempAttackDamage)
        : 0f;

    /// <summary>
    /// Total tambahan ATK di atas baseAttackDamage (permanen + temporary buff) untuk scaling damage skill.
    /// </summary>
    public float BonusAttackDamageTotal => Mathf.Max(0f, bonusAttackDamage + tempAttackDamage);

    public float PhantomStackTotalAspdBonus => currentPhantomStacks * phantomStackBonusAspdPerStack;

    public float AttackSpeed => playerData != null
        ? Mathf.Max(0.1f, playerData.baseAttackSpeed * (1f + bonusAttackSpeedPercent + tempAttackSpeedPercent + PhantomStackTotalAspdBonus))
        : 0.1f;

    public float AttackInterval => 1f / AttackSpeed;

    public float CritChance => playerData != null
        ? Mathf.Clamp01(playerData.baseCritChance + bonusCritChance + tempCritChance)
        : 0f;

    public float CritMultiplier => playerData != null
        ? Mathf.Max(1f, playerData.baseCritMultiplier + bonusCritMultiplier + tempCritMultiplier)
        : 1f;

    public float ArmorPenetration => Mathf.Clamp01(bonusArmorPenetration + tempArmorPenetration);

    /// <summary>
    /// Bonus panah sementara efektif (misal dari Ultimate Reality Marble).
    /// Sinergi Epic Twin Arrows: jika pemain memiliki kartu Additional Arrow (additionalArrowTargets > 0)
    /// saat buff panah sementara aktif (tempBonusArrowsPerShot > 0), bonus panah sementara dilipatgandakan 2x
    /// (misal +2 dari Reality Marble menjadi +4 bonus panah per tembakan).
    /// Dihitung dinamis pada getter agar tidak terjadi double-remove atau angka tersangkut saat buff berakhir.
    /// </summary>
    public int EffectiveTempBonusArrows =>
        tempBonusArrowsPerShot > 0 && HasAdditionalArrow
            ? tempBonusArrowsPerShot * 2
            : tempBonusArrowsPerShot;

    public int ArrowsPerShot => playerData != null
        ? Mathf.Max(1, playerData.baseArrowsPerShot + bonusArrowsPerShot + EffectiveTempBonusArrows)
        : 1;

    // Epic Archer mechanic properties
    public int AdditionalArrowTargets => additionalArrowTargets;
    public float AdditionalArrowDamageRatio => additionalArrowDamageRatio;
    public bool HasAdditionalArrow => additionalArrowTargets > 0 && additionalArrowDamageRatio > 0f;
    public float CritCooldownReductionAmount => critCooldownReductionAmount;
    public float PhantomStackBonusAspdPerStack => phantomStackBonusAspdPerStack;
    public int CurrentPhantomStacks => currentPhantomStacks;
    public int MaxPhantomStacks => maxPhantomStacks;
    public bool HasPhantomStack => maxPhantomStacks > 0 && phantomStackBonusAspdPerStack > 0f;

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
        bonusArmorPenetration = 0f;
        bonusArrowsPerShot = 0;

        additionalArrowTargets = 0;
        additionalArrowDamageRatio = 0f;
        critCooldownReductionAmount = 0f;
        phantomStackBonusAspdPerStack = 0f;
        currentPhantomStacks = 0;
        maxPhantomStacks = 0;

        tempAttackDamage = 0f;
        tempAttackSpeedPercent = 0f;
        tempCritChance = 0f;
        tempCritMultiplier = 0f;
        tempArmorPenetration = 0f;
        tempBonusArrowsPerShot = 0;

        OnStatsChanged?.Invoke();
    }

    /// <summary>
    /// Menghitung damage satu anak panah auto-attack termasuk roll critical hit.
    /// </summary>
    public float CalculateAutoAttackDamage(out bool isCrit)
    {
        return RollDamageWithCrit(AttackDamage, out isCrit);
    }

    /// <summary>
    /// Melakukan roll critical hit pada damage apapun (auto-attack, panah tambahan, maupun skill).
    /// </summary>
    public float RollDamageWithCrit(float baseDamage, out bool isCrit, float extraCritMultiplier = 0f)
    {
        if (baseDamage <= 0f)
        {
            isCrit = false;
            return 0f;
        }

        isCrit = UnityEngine.Random.value < CritChance;
        if (!isCrit) return baseDamage;

        float totalCritMul = Mathf.Max(1f, CritMultiplier + extraCritMultiplier);
        return baseDamage * totalCritMul;
    }

    #region Permanent Upgrades (Upgrade Cards)

    public void AddAttackDamage(float flatAmount)
    {
        bonusAttackDamage += flatAmount;
        OnStatsChanged?.Invoke();
    }

    public void AddAttackSpeedPercent(float percent)
    {
        bonusAttackSpeedPercent += percent;
        OnStatsChanged?.Invoke();
    }

    public void AddCritChance(float amount)
    {
        bonusCritChance += amount;
        OnStatsChanged?.Invoke();
    }

    public void AddCritMultiplier(float amount)
    {
        bonusCritMultiplier += amount;
        OnStatsChanged?.Invoke();
    }

    public void AddArmorPenetration(float amount)
    {
        bonusArmorPenetration = Mathf.Clamp01(bonusArmorPenetration + amount);
        OnStatsChanged?.Invoke();
    }

    public void AddBonusArrowsPerShot(int amount)
    {
        bonusArrowsPerShot += amount;
        OnStatsChanged?.Invoke();
    }

    #endregion

    #region Epic Archer Mechanics

    public void AddAdditionalArrowUpgrade(int extraTargets, float damageRatio)
    {
        if (extraTargets > 0)
        {
            additionalArrowTargets += extraTargets;
        }

        if (damageRatio > 0f)
        {
            additionalArrowDamageRatio = Mathf.Max(additionalArrowDamageRatio, damageRatio);
        }

        OnStatsChanged?.Invoke();
    }

    public void AddCritCooldownReduction(float seconds)
    {
        if (seconds <= 0f) return;

        critCooldownReductionAmount += seconds;
        OnStatsChanged?.Invoke();
    }

    public void AddPhantomStackUpgrade(float bonusAspdPerStack, int maxStacksToAdd)
    {
        if (bonusAspdPerStack > 0f)
        {
            phantomStackBonusAspdPerStack = Mathf.Max(phantomStackBonusAspdPerStack, bonusAspdPerStack);
        }

        if (maxStacksToAdd > 0)
        {
            maxPhantomStacks += maxStacksToAdd;
        }

        OnStatsChanged?.Invoke();
    }

    public void AddPhantomStack()
    {
        if (!HasPhantomStack || currentPhantomStacks >= maxPhantomStacks) return;

        currentPhantomStacks = Mathf.Min(maxPhantomStacks, currentPhantomStacks + 1);
        OnStatsChanged?.Invoke();
    }

    public void ResetPhantomStacks()
    {
        if (currentPhantomStacks == 0) return;

        currentPhantomStacks = 0;
        OnStatsChanged?.Invoke();
    }

    #endregion

    #region Temporary Buffs (Ultimate / Skills)

    public void AddTemporaryAttackDamage(float deltaAmount)
    {
        tempAttackDamage += deltaAmount;
        OnStatsChanged?.Invoke();
    }

    public void AddTemporaryAttackSpeedPercent(float deltaPercent)
    {
        tempAttackSpeedPercent += deltaPercent;
        OnStatsChanged?.Invoke();
    }

    public void AddTemporaryCritChance(float deltaAmount)
    {
        tempCritChance += deltaAmount;
        OnStatsChanged?.Invoke();
    }

    public void AddTemporaryCritMultiplier(float deltaAmount)
    {
        tempCritMultiplier += deltaAmount;
        OnStatsChanged?.Invoke();
    }

    public void AddTemporaryArmorPenetration(float deltaAmount)
    {
        tempArmorPenetration += deltaAmount;
        OnStatsChanged?.Invoke();
    }

    public void AddTemporaryBonusArrows(int deltaArrows)
    {
        tempBonusArrowsPerShot = Mathf.Max(0, tempBonusArrowsPerShot + deltaArrows);
        OnStatsChanged?.Invoke();
    }

    #endregion

    #region Debug Tools

    [ContextMenu("Debug/Log Current Stats")]
    private void DebugLogStats()
    {
        Debug.Log(
            $"[PlayerStats] ATK: {AttackDamage:F1} | ASPD: {AttackSpeed:F2}/s ({AttackInterval:F2}s) | " +
            $"Crit: {CritChance * 100f:F0}% (x{CritMultiplier:F2}) | ArmPen: {ArmorPenetration * 100f:F0}% | " +
            $"Arrows: {ArrowsPerShot} | ExtraArrows: +{additionalArrowTargets} ({additionalArrowDamageRatio * 100f:F0}%) | " +
            $"CritCDR: {critCooldownReductionAmount:F2}s | Phantom: {currentPhantomStacks}/{maxPhantomStacks}",
            this
        );
    }

    #endregion
}
