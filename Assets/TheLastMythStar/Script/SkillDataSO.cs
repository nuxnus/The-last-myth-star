using System;
using UnityEngine;

public enum SkillId
{
    None = 0,
    RainOfBlades = 1,
    BindingChains = 2,
    BrokenPhantasm = 3,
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
    CrowdControl,
    SingleTargetBurst,
    UltimateBuff
}

/// <summary>
/// Modifier stat skill yang dapat diterapkan oleh Kartu Upgrade (Upgrade Cards).
/// </summary>
[Serializable]
public struct SkillUpgradeModifier
{
    [Tooltip("Tambahan damage utama / damage per tick (misal Tempest of Steel: +4, Ironclad Shackles: +20, Armor Shatter: +60).")]
    public float flatDamageBonus;

    [Tooltip("Tambahan splash damage (misal Volatile Core: +35).")]
    public float flatSplashDamageBonus;

    [Tooltip("Tambahan persentase radius area, 0.15 = +15% (misal Tempest of Steel: +0.15, Rapid Snare: +0.15).")]
    public float radiusPercentBonus;

    [Tooltip("Tambahan radius flat dalam Unity unit (opsional).")]
    public float flatRadiusBonus;

    [Tooltip("Tambahan durasi skill dalam detik (misal Frostbound Blades: +0.5, Ironclad Shackles: +1.0).")]
    public float flatDurationBonus;

    [Tooltip("Pengurangan cooldown dalam detik, nilai positif mengurangi CD (misal Rapid Snare: 2.0, Volatile Core: 1.5).")]
    public float flatCooldownReduction;

    [Tooltip("Tambahan persentase slow, 0.15 membawa 20% -> 35% (misal Frostbound Blades: +0.15).")]
    public float slowPercentBonus;

    [Tooltip("Tambahan persentase armor penetration, 0.25 membawa 50% -> 75% (misal Armor Shatter: +0.25).")]
    public float armorPenetrationBonus;
}

[CreateAssetMenu(fileName = "SkillData", menuName = "The Last Myth Star/Skill Data")]
public class SkillDataSO : ScriptableObject
{
    [Header("Identity")]
    public SkillId skillId = SkillId.RainOfBlades;
    public string skillName = "Rain of Blades";
    [TextArea(2, 4)]
    public string description = "Menghujani area dengan pedang, memberi damage berkala dan efek Slow.";
    public SkillSlotType slotType = SkillSlotType.Active;
    public SkillArchetype archetype = SkillArchetype.AoEControl;
    public Sprite icon;

    [Header("Core Timing")]
    [Min(0.5f)]
    [Tooltip("Cooldown dasar dalam detik (Rain of Blades: 12, Binding Chains: 14, Broken Phantasm: 10, Reality Marble: 45).")]
    public float baseCooldown = 12f;

    [Min(0f)]
    [Tooltip("Durasi efek dalam detik (Rain of Blades: 3, Binding Chains: 2.5, Broken Phantasm: 0, Reality Marble: 8).")]
    public float baseDuration = 3f;

    [Header("Damage & Area")]
    [Min(0f)]
    [Tooltip("Damage utama atau damage per tick (Rain of Blades: 12/tick, Binding Chains: 25, Broken Phantasm: 140).")]
    public float baseDamage = 12f;

    [Min(0f)]
    [Tooltip("Interval tick damage untuk skill DoT/AoE (Rain of Blades: 0.3 dtk).")]
    public float tickInterval = 0.3f;

    [Min(0f)]
    [Tooltip("Radius area efek/ledakan dalam Unity unit (Rain of Blades: ~2.2, Binding Chains: ~1.6, Broken Phantasm: ~1.5).")]
    public float baseRadius = 2.2f;

    [Min(0f)]
    [Tooltip("Damage splash area sekitar target utama (Broken Phantasm: 50).")]
    public float baseSplashDamage = 0f;

    [Range(0f, 1f)]
    [Tooltip("Persentase armor musuh yang diabaikan 0..1 (Broken Phantasm: 0.50 = 50%).")]
    public float baseArmorPenetration = 0f;

    [Header("Crowd Control")]
    [Range(0f, 0.95f)]
    [Tooltip("Persentase slow 0..0.95 (Rain of Blades: 0.20 = 20%).")]
    public float baseSlowPercent = 0.20f;

    [Min(0f)]
    [Tooltip("Durasi singkat efek slow setiap kali terkena tick AoE agar terasa mulus.")]
    public float slowLingerDuration = 0.4f;

    [Tooltip("Aktifkan untuk skill yang mengikat musuh agar tidak bisa jalan & menyerang (Binding Chains).")]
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

    [Header("Visuals & Greybox Debug")]
    [Tooltip("Opsional: prefab VFX / indikator AoE saat skill aktif.")]
    public GameObject effectPrefab;

    [Tooltip("Opsional: override prefab proyektil khusus (misal panah Broken Phantasm).")]
    public GameObject projectilePrefabOverride;

    public Color debugGizmoColor = new Color(0.2f, 0.85f, 1f, 0.85f);

    #region GDD Presets (1-Click Inspector Setup)

    [ContextMenu("Apply Preset/Rain of Blades (Active)")]
    private void ApplyPresetRainOfBlades()
    {
        skillId = SkillId.RainOfBlades;
        skillName = "Rain of Blades";
        description = "Menghujani area dengan pedang selama 3 detik (12 DMG tiap 0.3 dtk) dan memperlambat musuh 20%.";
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

    [ContextMenu("Apply Preset/Binding Chains (Active)")]
    private void ApplyPresetBindingChains()
    {
        skillId = SkillId.BindingChains;
        skillName = "Binding Chains";
        description = "Mengikat musuh terdepan dan area kecil di sekitarnya selama 2.5 detik (25 DMG awal + Root).";
        slotType = SkillSlotType.Active;
        archetype = SkillArchetype.CrowdControl;

        baseCooldown = 14f;
        baseDuration = 2.5f;
        baseDamage = 25f;
        tickInterval = 0f;
        baseRadius = 1.6f;
        baseSplashDamage = 0f;
        baseArmorPenetration = 0f;

        baseSlowPercent = 0f;
        slowLingerDuration = 0f;
        appliesRoot = true;

        bonusAttackSpeedPercent = 0f;
        bonusArrowsPerShot = 0;
        activeSkillCooldownRateMultiplier = 1f;
        debugGizmoColor = new Color(1f, 0.82f, 0.2f, 0.85f);
        MarkDirty();
    }

    [ContextMenu("Apply Preset/Broken Phantasm (Active)")]
    private void ApplyPresetBrokenPhantasm()
    {
        skillId = SkillId.BrokenPhantasm;
        skillName = "Broken Phantasm";
        description = "Tembakan berikutnya meledak dengan 140 DMG utama (abaikan 50% Armor) dan 50 DMG splash sekitar.";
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
