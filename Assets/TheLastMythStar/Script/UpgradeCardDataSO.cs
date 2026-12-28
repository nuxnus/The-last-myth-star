using UnityEngine;

public enum UpgradeCategory
{
    PlayerStat,
    ActiveSkill,
    WallDefense
}

public enum UpgradeRarity
{
    Common,
    Rare,
    Epic
}

[CreateAssetMenu(fileName = "UpgradeCard", menuName = "The Last Myth Star/Upgrade Card Data")]
public class UpgradeCardDataSO : ScriptableObject
{
    [Header("Identity")]
    public string cardName = "Sharpened Arrowheads";
    [TextArea(2, 4)]
    public string description = "+5 Base ATK pada auto-attack.";
    public UpgradeCategory category = UpgradeCategory.PlayerStat;
    public UpgradeRarity rarity = UpgradeRarity.Common;
    public Sprite icon;

    [Header("Filter & Stacking Rules")]
    [Tooltip("Hanya dipakai jika Category = ActiveSkill. Kartu hanya muncul jika cocok dengan Active Skill pemain.")]
    public SkillId requiredActiveSkill = SkillId.None;

    [Min(0)]
    [Tooltip("Batas maksimal kartu ini dapat diambil dalam 1 stage (0 = tidak terbatas).")]
    public int maxStacks = 0;

    [Min(0.1f)]
    [Tooltip("Pengali bobot acak tambahan di atas bobot rarity (default 1.0).")]
    public float customWeightMultiplier = 1f;

    [Header("Player Stat Effects (Category: PlayerStat)")]
    [Tooltip("Tambahan flat Base ATK (Sharpened Arrowheads: +5).")]
    public float bonusAttackDamage = 5f;

    [Tooltip("Tambahan persentase Attack Speed, 0.15 = +15% (Swift Draw: +0.15).")]
    public float bonusAttackSpeedPercent = 0f;

    [Tooltip("Tambahan Crit Chance, 0.10 = +10% (Eagle Eye: +0.10).")]
    public float bonusCritChance = 0f;

    [Tooltip("Tambahan Crit DMG Multiplier, 0.25 = +25% (Eagle Eye: +0.25).")]
    public float bonusCritMultiplier = 0f;

    [Tooltip("Tambahan panah permanen per tembakan (opsional).")]
    public int bonusArrowsPerShot = 0;

    [Header("Active Skill Effects (Category: ActiveSkill)")]
    public SkillUpgradeModifier skillModifier;

    [Header("Wall Defense Effects (Category: WallDefense)")]
    [Tooltip("Tambahan Max HP tembok dalam persentase, 0.15 = +15% (Fortified Masonry: +0.15).")]
    public float wallMaxHPPercentBonus = 0f;

    [Tooltip("Heal HP tembok dalam persentase Max HP, 0.25 = 25% (Fortified Masonry: 0.25, Field Repair: 0.40).")]
    public float wallHealPercent = 0f;

    /// <summary>
    /// Memeriksa apakah kartu ini valid untuk muncul di pool pemilihan berdasarkan Active Skill pemain dan batas stack.
    /// </summary>
    public bool IsEligibleFor(SkillId selectedActiveSkillId, int currentStackCount)
    {
        if (maxStacks > 0 && currentStackCount >= maxStacks)
        {
            return false;
        }

        if (category == UpgradeCategory.ActiveSkill)
        {
            return requiredActiveSkill != SkillId.None && requiredActiveSkill == selectedActiveSkillId;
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

        if (bonusArrowsPerShot != 0)
        {
            playerStats.AddBonusArrowsPerShot(bonusArrowsPerShot);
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

    #region GDD Presets (1-Click Inspector Setup - 11 MVP Cards)

    private void ResetAllEffectFields()
    {
        requiredActiveSkill = SkillId.None;
        maxStacks = 0;
        customWeightMultiplier = 1f;

        bonusAttackDamage = 0f;
        bonusAttackSpeedPercent = 0f;
        bonusCritChance = 0f;
        bonusCritMultiplier = 0f;
        bonusArrowsPerShot = 0;

        skillModifier = default;

        wallMaxHPPercentBonus = 0f;
        wallHealPercent = 0f;
    }

    [ContextMenu("Apply Preset/Player Stat/Sharpened Arrowheads (Common)")]
    private void ApplyPresetSharpenedArrowheads()
    {
        ResetAllEffectFields();
        cardName = "Sharpened Arrowheads";
        description = "+5 Base ATK pada auto-attack.";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Common;
        bonusAttackDamage = 5f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Player Stat/Swift Draw (Common)")]
    private void ApplyPresetSwiftDraw()
    {
        ResetAllEffectFields();
        cardName = "Swift Draw";
        description = "+15% Attack Speed.";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Common;
        bonusAttackSpeedPercent = 0.15f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Player Stat/Eagle Eye (Rare)")]
    private void ApplyPresetEagleEye()
    {
        ResetAllEffectFields();
        cardName = "Eagle Eye";
        description = "+10% Crit Chance & +25% Crit DMG.";
        category = UpgradeCategory.PlayerStat;
        rarity = UpgradeRarity.Rare;
        bonusCritChance = 0.10f;
        bonusCritMultiplier = 0.25f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Active Skill/Tempest of Steel (Rain of Blades - Rare)")]
    private void ApplyPresetTempestOfSteel()
    {
        ResetAllEffectFields();
        cardName = "Tempest of Steel";
        description = "Rain of Blades: +4 DMG per tick dan +15% Radius area hujan pedang.";
        category = UpgradeCategory.ActiveSkill;
        rarity = UpgradeRarity.Rare;
        requiredActiveSkill = SkillId.RainOfBlades;
        skillModifier = new SkillUpgradeModifier
        {
            flatDamageBonus = 4f,
            radiusPercentBonus = 0.15f
        };
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Active Skill/Frostbound Blades (Rain of Blades - Common)")]
    private void ApplyPresetFrostboundBlades()
    {
        ResetAllEffectFields();
        cardName = "Frostbound Blades";
        description = "Rain of Blades: Memperkuat efek Slow (+15%, dari 20% menjadi 35%) dan +0.5 detik durasi.";
        category = UpgradeCategory.ActiveSkill;
        rarity = UpgradeRarity.Common;
        requiredActiveSkill = SkillId.RainOfBlades;
        skillModifier = new SkillUpgradeModifier
        {
            slowPercentBonus = 0.15f,
            flatDurationBonus = 0.5f
        };
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Active Skill/Ironclad Shackles (Binding Chains - Rare)")]
    private void ApplyPresetIroncladShackles()
    {
        ResetAllEffectFields();
        cardName = "Ironclad Shackles";
        description = "Binding Chains: Durasi Root/Ikat bertambah +1.0 detik dan +20 DMG awal.";
        category = UpgradeCategory.ActiveSkill;
        rarity = UpgradeRarity.Rare;
        requiredActiveSkill = SkillId.BindingChains;
        skillModifier = new SkillUpgradeModifier
        {
            flatDurationBonus = 1.0f,
            flatDamageBonus = 20f
        };
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Active Skill/Rapid Snare (Binding Chains - Common)")]
    private void ApplyPresetRapidSnare()
    {
        ResetAllEffectFields();
        cardName = "Rapid Snare";
        description = "Binding Chains: Mengurangi Cooldown -2 detik (14s -> 12s) dan memperluas area ikat (+15% Radius).";
        category = UpgradeCategory.ActiveSkill;
        rarity = UpgradeRarity.Common;
        requiredActiveSkill = SkillId.BindingChains;
        skillModifier = new SkillUpgradeModifier
        {
            flatCooldownReduction = 2.0f,
            radiusPercentBonus = 0.15f
        };
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Active Skill/Armor Shatter (Broken Phantasm - Epic)")]
    private void ApplyPresetArmorShatter()
    {
        ResetAllEffectFields();
        cardName = "Armor Shatter";
        description = "Broken Phantasm: +60 DMG utama dan menaikkan Armor Penetration (+25%, dari 50% menjadi 75%).";
        category = UpgradeCategory.ActiveSkill;
        rarity = UpgradeRarity.Epic;
        requiredActiveSkill = SkillId.BrokenPhantasm;
        skillModifier = new SkillUpgradeModifier
        {
            flatDamageBonus = 60f,
            armorPenetrationBonus = 0.25f
        };
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Active Skill/Volatile Core (Broken Phantasm - Rare)")]
    private void ApplyPresetVolatileCore()
    {
        ResetAllEffectFields();
        cardName = "Volatile Core";
        description = "Broken Phantasm: +35 Splash DMG dan mengurangi Cooldown -1.5 detik.";
        category = UpgradeCategory.ActiveSkill;
        rarity = UpgradeRarity.Rare;
        requiredActiveSkill = SkillId.BrokenPhantasm;
        skillModifier = new SkillUpgradeModifier
        {
            flatSplashDamageBonus = 35f,
            flatCooldownReduction = 1.5f
        };
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Wall Defense/Fortified Masonry (Common)")]
    private void ApplyPresetFortifiedMasonry()
    {
        ResetAllEffectFields();
        cardName = "Fortified Masonry";
        description = "+15% Max HP Tembok dan langsung Heal 25% HP.";
        category = UpgradeCategory.WallDefense;
        rarity = UpgradeRarity.Common;
        wallMaxHPPercentBonus = 0.15f;
        wallHealPercent = 0.25f;
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Wall Defense/Field Repair (Common)")]
    private void ApplyPresetFieldRepair()
    {
        ResetAllEffectFields();
        cardName = "Field Repair";
        description = "Heal 40% HP Tembok (tanpa menaikkan Max HP).";
        category = UpgradeCategory.WallDefense;
        rarity = UpgradeRarity.Common;
        wallMaxHPPercentBonus = 0f;
        wallHealPercent = 0.40f;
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
