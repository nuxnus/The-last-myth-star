using UnityEngine;

public enum UpgradeCategory
{
    PlayerStat,
    ActiveSkill,
    WallDefense,
    UltimateSkill
}

public enum UpgradeRarity
{
    Common,
    Rare,
    Epic,
    Legendary
}

[CreateAssetMenu(fileName = "UpgradeCard", menuName = "The Last Myth Star/Upgrade Card Data")]
public class UpgradeCardDataSO : ScriptableObject
{
    [Header("Identity")]
    public string cardName = "ATK +10";
    [TextArea(2, 4)]
    public string description = "+10 ATK";
    public UpgradeCategory category = UpgradeCategory.PlayerStat;
    public UpgradeRarity rarity = UpgradeRarity.Common;
    public Sprite icon;

    [Header("Filter & Stacking Rules")]
    [Tooltip("Hanya dipakai jika Category = ActiveSkill. Kartu hanya muncul jika cocok dengan Active Skill pemain.")]
    public SkillId requiredActiveSkill = SkillId.None;

    [Min(0)]
    [Tooltip("Batas maksimal kartu ini dapat diambil dalam 1 stage (0 = tidak terbatas; kartu Epic selalu dibatasi maksimal 1).")]
    public int maxStacks = 0;

    [Min(0.1f)]
    [Tooltip("Pengali bobot acak tambahan di atas bobot rarity (default 1.0).")]
    public float customWeightMultiplier = 1f;

    [Header("Player Stat Effects (Common & Rare)")]
    [Tooltip("Tambahan flat Base ATK.")]
    public float bonusAttackDamage = 10f;

    [Tooltip("Tambahan persentase Attack Speed, 0.10 = +10%.")]
    public float bonusAttackSpeedPercent = 0f;

    [Tooltip("Tambahan Crit Chance, 0.10 = +10%.")]
    public float bonusCritChance = 0f;

    [Tooltip("Tambahan Crit DMG Multiplier, 0.30 = +30%.")]
    public float bonusCritMultiplier = 0f;

    [Tooltip("Tambahan Armor Penetration permanen, 0.10 = +10%.")]
    public float bonusArmorPenetration = 0f;

    [Tooltip("Tambahan panah permanen per tembakan (opsional).")]
    public int bonusArrowsPerShot = 0;

    [Header("Epic Archer Mechanics (Category: PlayerStat)")]
    [Min(0)]
    [Tooltip("Additional Arrow: jumlah musuh tambahan di sekitar yang ikut ditembak (misal 2).")]
    public int additionalArrowTargets = 0;

    [Range(0f, 1f)]
    [Tooltip("Additional Arrow: rasio damage panah tambahan dari ATK pemain (0.50 = 50% ATK).")]
    public float additionalArrowDamageRatio = 0f;

    [Min(0f)]
    [Tooltip("Crit Cooldown Reduction: pengurangan sisa CD Active Skill (detik) tiap Critical Hit (misal 1.0 dtk).")]
    public float critCooldownReductionSeconds = 0f;

    [Min(0f)]
    [Tooltip("Phantom Stack: bonus Attack Speed per stack Phantom (0.10 = +10% ASPD/stack).")]
    public float phantomStackAspdPerStack = 0f;

    [Min(0)]
    [Tooltip("Phantom Stack: batas maksimal stack Phantom (misal 8 stack).")]
    public int phantomMaxStacks = 0;

    [Header("Skill Effects (Optional - ActiveSkill / UltimateSkill)")]
    public SkillUpgradeModifier skillModifier;

    [Header("Wall Defense Effects (Optional)")]
    public float wallMaxHPPercentBonus = 0f;
    public float wallHealPercent = 0f;

    /// <summary>
    /// Batas maksimal efektif kartu ini dalam 1 stage.
    /// Seluruh kartu dengan rarity Epic selalu dibatasi maksimal 1 kali per jenis.
    /// </summary>
    public int EffectiveMaxStacks => rarity == UpgradeRarity.Epic ? 1 : maxStacks;

    private void OnValidate()
    {
        if (rarity == UpgradeRarity.Epic && maxStacks != 1)
        {
            maxStacks = 1;
        }
    }

    /// <summary>
    /// Memeriksa apakah kartu ini valid untuk muncul di pool pemilihan berdasarkan Active Skill pemain dan batas stack.
    /// </summary>
    public bool IsEligibleFor(SkillId selectedActiveSkillId, int currentStackCount)
    {
        int effectiveMaxStacks = EffectiveMaxStacks;
        if (effectiveMaxStacks > 0 && currentStackCount >= effectiveMaxStacks)
        {
            return false;
        }

        if (category == UpgradeCategory.ActiveSkill)
        {
            if (requiredActiveSkill == SkillId.None)
            {
                return selectedActiveSkillId != SkillId.None;
            }

            return requiredActiveSkill == selectedActiveSkillId;
        }

        return true;
    }

    /// <summary>
    /// Menerapkan efek kartu upgrade ke PlayerStats, SkillManager, atau WallHealth sesuai kategorinya.
    /// </summary>
    public bool Apply(PlayerStats playerStats, SkillManager skillManager, WallHealth wallHealth)
    {
        switch (category)
        {
            case UpgradeCategory.PlayerStat:
                return ApplyPlayerStatUpgrade(playerStats);

            case UpgradeCategory.ActiveSkill:
                return ApplyActiveSkillUpgrade(skillManager);

            case UpgradeCategory.UltimateSkill:
                return ApplyUltimateSkillUpgrade(skillManager);

            case UpgradeCategory.WallDefense:
                return ApplyWallDefenseUpgrade(wallHealth);

            default:
                Debug.LogWarning($"[UpgradeCardDataSO] Kategori upgrade tidak dikenal: {category}", this);
                return false;
        }
    }

    private bool ApplyPlayerStatUpgrade(PlayerStats playerStats)
    {
        if (playerStats == null)
        {
            Debug.LogError($"[UpgradeCardDataSO] PlayerStats null saat menerapkan kartu {cardName}!", this);
            return false;
        }

        if (!Mathf.Approximately(bonusAttackDamage, 0f))
        {
            playerStats.AddAttackDamage(bonusAttackDamage);
        }

        if (!Mathf.Approximately(bonusAttackSpeedPercent, 0f))
        {
            playerStats.AddAttackSpeedPercent(bonusAttackSpeedPercent);
        }

        if (!Mathf.Approximately(bonusCritChance, 0f))
        {
            playerStats.AddCritChance(bonusCritChance);
        }

        if (!Mathf.Approximately(bonusCritMultiplier, 0f))
        {
            playerStats.AddCritMultiplier(bonusCritMultiplier);
        }

        if (!Mathf.Approximately(bonusArmorPenetration, 0f))
        {
            playerStats.AddArmorPenetration(bonusArmorPenetration);
        }

        if (bonusArrowsPerShot != 0)
        {
            playerStats.AddBonusArrowsPerShot(bonusArrowsPerShot);
        }

        if (additionalArrowTargets > 0 && additionalArrowDamageRatio > 0f)
        {
            playerStats.AddAdditionalArrowUpgrade(additionalArrowTargets, additionalArrowDamageRatio);
        }

        if (critCooldownReductionSeconds > 0f)
        {
            playerStats.AddCritCooldownReduction(critCooldownReductionSeconds);
        }

        if (phantomStackAspdPerStack > 0f && phantomMaxStacks > 0)
        {
            playerStats.AddPhantomStackUpgrade(phantomStackAspdPerStack, phantomMaxStacks);
        }

        return true;
    }

    private bool ApplyActiveSkillUpgrade(SkillManager skillManager)
    {
        if (skillManager == null || skillManager.ActiveSkill == null)
        {
            Debug.LogError($"[UpgradeCardDataSO] SkillManager atau ActiveSkill null saat menerapkan kartu {cardName}!", this);
            return false;
        }

        if (requiredActiveSkill != SkillId.None && skillManager.SelectedActiveSkillId != requiredActiveSkill)
        {
            Debug.LogWarning(
                $"[UpgradeCardDataSO] Kartu {cardName} membutuhkan {requiredActiveSkill}, tetapi skill aktif adalah {skillManager.SelectedActiveSkillId}.",
                this
            );
            return false;
        }

        return skillManager.ApplyActiveSkillUpgrade(skillModifier);
    }

    private bool ApplyUltimateSkillUpgrade(SkillManager skillManager)
    {
        if (skillManager == null || skillManager.UltimateSkill == null)
        {
            Debug.LogError($"[UpgradeCardDataSO] SkillManager atau UltimateSkill null saat menerapkan kartu {cardName}!", this);
            return false;
        }

        return skillManager.ApplyUltimateSkillUpgrade(skillModifier);
    }

    private bool ApplyWallDefenseUpgrade(WallHealth wallHealth)
    {
        if (wallHealth == null)
        {
            Debug.LogError($"[UpgradeCardDataSO] WallHealth null saat menerapkan kartu {cardName}!", this);
            return false;
        }

        if (wallHealth.IsDestroyed) return false;

        if (wallMaxHPPercentBonus > 0f)
        {
            wallHealth.IncreaseMaxHPByPercent(wallMaxHPPercentBonus);
        }

        if (wallHealPercent > 0f)
        {
            wallHealth.HealByPercent(wallHealPercent);
        }

        return true;
    }

    #region Archer Upgrade Presets (9 Cards: 3 Common, 3 Rare, 3 Epic)

    private void ResetAllEffectFields()
    {
        requiredActiveSkill = SkillId.None;
        maxStacks = 0;
        customWeightMultiplier = 1f;

        bonusAttackDamage = 0f;
        bonusAttackSpeedPercent = 0f;
        bonusCritChance = 0f;
        bonusCritMultiplier = 0f;
        bonusArmorPenetration = 0f;
        bonusArrowsPerShot = 0;

        additionalArrowTargets = 0;
        additionalArrowDamageRatio = 0f;
        critCooldownReductionSeconds = 0f;
        phantomStackAspdPerStack = 0f;
        phantomMaxStacks = 0;

        skillModifier = default;

        wallMaxHPPercentBonus = 0f;
        wallHealPercent = 0f;
    }

    // === COMMON (3 Kartu) ===

    [ContextMenu("Apply Preset/Common/1. ATK +10 (Steel Arrowhead)")]
    private void ApplyPresetCommonAtk()
    {
        ResetAllEffectFields();
        cardName = "ATK +10";
        description = "+10 ATK";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Common;
        bonusAttackDamage = 10f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Common/2. ATK Speed +10% (Swift Quiver)")]
    private void ApplyPresetCommonAspd()
    {
        ResetAllEffectFields();
        cardName = "ATK Speed +10%";
        description = "+10% ATK Speed";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Common;
        bonusAttackSpeedPercent = 0.10f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Common/3. Crit Chance +10% (Eagle Feather)")]
    private void ApplyPresetCommonCritChance()
    {
        ResetAllEffectFields();
        cardName = "Crit Chance +10%";
        description = "+10% Crit Chance";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Common;
        bonusCritChance = 0.10f;
        MarkDirty();
    }

    // === RARE (3 Kartu) ===

    [ContextMenu("Apply Preset/Rare/4. ATK +10 & Armor Pen +10% (Piercing Bodkin)")]
    private void ApplyPresetRarePiercingBodkin()
    {
        ResetAllEffectFields();
        cardName = "ATK +10 & Armor Pen +10%";
        description = "+10 ATK\n+10% Armor Penetration";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Rare;
        bonusAttackDamage = 10f;
        bonusArmorPenetration = 0.10f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Rare/5. ATK Speed +30% (Windstring)")]
    private void ApplyPresetRareWindstring()
    {
        ResetAllEffectFields();
        cardName = "ATK Speed +30%";
        description = "+30% ATK Speed";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Rare;
        bonusAttackSpeedPercent = 0.30f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Rare/6. Crit Chance +15% & Crit DMG +30% (Sniper Lens)")]
    private void ApplyPresetRareSniperLens()
    {
        ResetAllEffectFields();
        cardName = "Crit Chance +15% & Crit DMG +30%";
        description = "+15% Crit Chance\n+30% Crit DMG";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Rare;
        bonusCritChance = 0.15f;
        bonusCritMultiplier = 0.30f;
        MarkDirty();
    }

    // === EPIC (3 Kartu — Mekanik Khusus Archer) ===

    [ContextMenu("Apply Preset/Epic/7. Additional Arrow (Twin Arrows)")]
    private void ApplyPresetEpicAdditionalArrow()
    {
        ResetAllEffectFields();
        cardName = "Additional Arrow";
        description = "+2 Panah ke musuh lain\n50% ATK per panah tambahan";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Epic;
        maxStacks = 1;
        additionalArrowTargets = 2;
        additionalArrowDamageRatio = 0.50f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Epic/8. Crit Cooldown Reduction (Arcane Hourglass)")]
    private void ApplyPresetEpicCritCooldownReduction()
    {
        ResetAllEffectFields();
        cardName = "Crit Cooldown Reduction";
        description = "-1.0 dtk CD Active Skill\nsetiap Critical Hit";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Epic;
        maxStacks = 1;
        critCooldownReductionSeconds = 1.0f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Epic/9. Phantom Stack (Phantom Cloak)")]
    private void ApplyPresetEpicPhantomStack()
    {
        ResetAllEffectFields();
        cardName = "Phantom Stack";
        description = "+1 Stack Phantom tiap serangan\n+10% ATK Speed / stack (Maks 8)";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Epic;
        maxStacks = 1;
        phantomStackAspdPerStack = 0.10f;
        phantomMaxStacks = 8;
        MarkDirty();
    }

    private void MarkDirty()
    {
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    #endregion
}
