using System;
using UnityEngine;

public enum SkillId
{
    None = 0,
    RainOfArrows = 1,
    ArrowPhantasm = 3,
    RealityMarble = 4
}

public enum SkillSlotType
{
    Active,
    Ultimate
}

public enum SkillArchetype
{
    AoEControl,
    SingleTargetBurst,
    UltimateBuff
}

/// <summary>
/// Modifier stat skill yang dapat diterapkan oleh Kartu Upgrade.
/// </summary>
[Serializable]
public struct SkillUpgradeModifier
{
    [Tooltip("Tambahan damage utama / damage per tick.")]
    public float flatDamageBonus;

    [Tooltip("Tambahan splash damage.")]
    public float flatSplashDamageBonus;

    [Tooltip("Tambahan persentase radius area, 0.15 = +15%.")]
    public float radiusPercentBonus;

    [Tooltip("Tambahan radius flat dalam Unity unit (opsional).")]
    public float flatRadiusBonus;

    [Tooltip("Tambahan durasi skill dalam detik.")]
    public float flatDurationBonus;

    [Tooltip("Pengurangan cooldown dalam detik (nilai positif mengurangi CD).")]
    public float flatCooldownReduction;

    [Tooltip("Tambahan persentase slow.")]
    public float slowPercentBonus;

    [Tooltip("Tambahan persentase armor penetration.")]
    public float armorPenetrationBonus;

    [Tooltip("Tambahan Crit DMG Multiplier khusus skill.")]
    public float bonusCritDamageMultiplier;

    [Header("Skill Behavior Modifiers")]
    [Tooltip("Rain of Arrows: hujan panah mengunci dan mengikuti 1 target musuh.")]
    public bool focusSingleTarget;

    [Tooltip("Bonus pengali damage saat mode fokus aktif.")]
    public float focusedTargetDamageMultiplierBonus;

    [Tooltip("Tambahan damage berkelanjutan (DoT) per tick (opsional).")]
    public float dotDamagePerTick;

    [Tooltip("Interval tick DoT dalam detik (default 0.4 dtk).")]
    public float dotTickInterval;

    [Header("Ultimate Modifiers (Reality Marble)")]
    [Tooltip("Tambahan flat ATK sementara saat Reality Marble aktif.")]
    public float ultimateBonusAttackDamage;

    [Tooltip("Tambahan persentase ASPD sementara saat Reality Marble aktif.")]
    public float ultimateBonusAttackSpeedPercent;

    [Tooltip("Tambahan Crit Chance sementara saat Reality Marble aktif.")]
    public float ultimateBonusCritChance;

    [Tooltip("Tambahan Crit DMG sementara saat Reality Marble aktif.")]
    public float ultimateBonusCritMultiplier;

    [Tooltip("Tambahan Armor Penetration sementara saat Reality Marble aktif.")]
    public float ultimateBonusArmorPenetration;
}

[CreateAssetMenu(fileName = "SkillData", menuName = "The Last Myth Star/Skill Data")]
public class SkillDataSO : ScriptableObject
{
    [Header("Identity")]
    public SkillId skillId = SkillId.RainOfArrows;
    public string skillName = "Rain of Arrows";
    [TextArea(2, 4)]
    public string description = "Menghujani area dengan panah selama 3 detik (12 DMG tiap 0.3 dtk) dan memperlambat musuh 20%.";
    public SkillSlotType slotType = SkillSlotType.Active;
    public SkillArchetype archetype = SkillArchetype.AoEControl;
    public Sprite icon;

    [Header("Core Timing")]
    [Min(0.5f)]
    [Tooltip("Cooldown dasar dalam detik (Rain of Arrows: 12, Arrow Phantasm: 10, Reality Marble: 45).")]
    public float baseCooldown = 12f;

    [Min(0f)]
    [Tooltip("Durasi efek dalam detik (Rain of Arrows: 3, Arrow Phantasm: 0, Reality Marble: 8).")]
    public float baseDuration = 3f;

    [Header("Damage & Area")]
    [Min(0f)]
    [Tooltip("Damage utama atau damage per tick (Rain of Arrows: 12/tick, Arrow Phantasm: 140).")]
    public float baseDamage = 12f;

    [Min(0f)]
    [Tooltip("Interval tick damage untuk skill DoT/AoE (Rain of Arrows: 0.3 dtk).")]
    public float tickInterval = 0.3f;

    [Min(0f)]
    [Tooltip("Radius area efek/ledakan dalam Unity unit (Rain of Arrows: ~2.2, Arrow Phantasm: ~1.5).")]
    public float baseRadius = 2.2f;

    [Min(0f)]
    [Tooltip("Damage splash area sekitar target utama (Arrow Phantasm: 50).")]
    public float baseSplashDamage = 0f;

    [Range(0f, 1f)]
    [Tooltip("Persentase armor musuh yang diabaikan 0..1 (Arrow Phantasm: 0.50 = 50%).")]
    public float baseArmorPenetration = 0f;

    [Header("Crowd Control")]
    [Range(0f, 0.95f)]
    [Tooltip("Persentase slow 0..0.95 (Rain of Arrows: 0.20 = 20%).")]
    public float baseSlowPercent = 0.20f;

    [Min(0f)]
    [Tooltip("Durasi singkat efek slow setiap kali terkena tick AoE agar terasa mulus.")]
    public float slowLingerDuration = 0.4f;

    [Tooltip("Opsional: skill yang menerapkan Root.")]
    public bool appliesRoot = false;

    [Header("Ultimate Buff Modifiers (Reality Marble)")]
    [Min(0f)]
    [Tooltip("Bonus Attack Speed sementara, 1.0 = +100% (Reality Marble: 1.0).")]
    public float bonusAttackSpeedPercent = 0f;

    [Min(0)]
    [Tooltip("Jumlah panah tambahan per auto-attack (Reality Marble: +2, total 3 panah).")]
    public int bonusArrowsPerShot = 0;

    [Min(1f)]
    [Tooltip("Pengali kecepatan cooldown Active Skill saat Ultimate aktif (Reality Marble: 1.5x).")]
    public float activeSkillCooldownRateMultiplier = 1f;

    [Header("Visuals & Debug")]
    [Tooltip("Opsional: prefab VFX / indikator AoE saat skill aktif.")]
    public GameObject effectPrefab;

    [Tooltip("Opsional: override prefab proyektil khusus (misal panah Arrow Phantasm).")]
    public GameObject projectilePrefabOverride;

    public Color debugGizmoColor = new Color(0.2f, 0.85f, 1f, 0.85f);

    [Header("Audio (Voice Line & SFX — Optional)")]
    [Tooltip("Voice line karakter mengucapkan nama skill (diputar via voiceSource).")]
    public AudioClip castVoiceSfx;

    [Tooltip("SFX utama saat skill diaktifkan (Rain of Arrows: hujan panah, Arrow Phantasm: panah berat, Reality Marble: charge-up power-up).")]
    public AudioClip castSfx;

    [Tooltip("Opsional: SFX ledakan/benturan saat skill mengenai target (sangat cocok untuk ledakan Arrow Phantasm).")]
    public AudioClip impactSfx;

    [Tooltip("Opsional: SFX dengungan aura looping selama durasi skill aktif (cocok untuk Reality Marble; otomatis berhenti saat efek selesai).")]
    public AudioClip activeLoopSfx;

    #region Archer Presets (1-Click Inspector Setup)

    [ContextMenu("Apply Preset/Rain of Arrows (Active)")]
    private void ApplyPresetRainOfArrows()
    {
        skillId = SkillId.RainOfArrows;
        skillName = "Rain of Arrows";
        description = "Menghujani area dengan panah selama 3 detik (12 DMG tiap 0.3 dtk) dan memperlambat musuh 20%.";
        slotType = SkillSlotType.Active;
        archetype = SkillArchetype.AoEControl;

        baseCooldown = 12f;
        baseDuration = 3f;
        baseDamage = 12f;
        tickInterval = 0.3f;
        baseRadius = 2.2f;
        baseSplashDamage = 0f;
        baseArmorPenetration = 0f;

        baseSlowPercent = 0.20f;
        slowLingerDuration = 0.4f;
        appliesRoot = false;

        bonusAttackSpeedPercent = 0f;
        bonusArrowsPerShot = 0;
        activeSkillCooldownRateMultiplier = 1f;
        debugGizmoColor = new Color(0.25f, 0.85f, 1f, 0.85f);
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Arrow Phantasm (Active)")]
    private void ApplyPresetArrowPhantasm()
    {
        skillId = SkillId.ArrowPhantasm;
        skillName = "Arrow Phantasm";
        description = "Tembakan panah peledak berikutnya memberi 140 DMG utama (abaikan 50% Armor) dan 50 DMG splash sekitar.";
        slotType = SkillSlotType.Active;
        archetype = SkillArchetype.SingleTargetBurst;

        baseCooldown = 10f;
        baseDuration = 0f;
        baseDamage = 140f;
        tickInterval = 0f;
        baseRadius = 1.5f;
        baseSplashDamage = 50f;
        baseArmorPenetration = 0.50f;

        baseSlowPercent = 0f;
        slowLingerDuration = 0f;
        appliesRoot = false;

        bonusAttackSpeedPercent = 0f;
        bonusArrowsPerShot = 0;
        activeSkillCooldownRateMultiplier = 1f;
        debugGizmoColor = new Color(1f, 0.35f, 0.25f, 0.85f);
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Reality Marble (Ultimate)")]
    private void ApplyPresetRealityMarble()
    {
        skillId = SkillId.RealityMarble;
        skillName = "Reality Marble";
        description = "Selama 8 detik: Attack Speed +100%, +2 panah tambahan per tembakan (total 3), dan Cooldown Active Skill 1.5x lebih cepat.";
        slotType = SkillSlotType.Ultimate;
        archetype = SkillArchetype.UltimateBuff;

        baseCooldown = 45f;
        baseDuration = 8f;
        baseDamage = 0f;
        tickInterval = 0f;
        baseRadius = 0f;
        baseSplashDamage = 0f;
        baseArmorPenetration = 0f;

        baseSlowPercent = 0f;
        slowLingerDuration = 0f;
        appliesRoot = false;

        bonusAttackSpeedPercent = 1.0f;
        bonusArrowsPerShot = 2;
        activeSkillCooldownRateMultiplier = 1.5f;
        debugGizmoColor = new Color(0.85f, 0.25f, 1f, 0.85f);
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
