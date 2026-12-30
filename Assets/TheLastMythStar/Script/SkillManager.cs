using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SkillManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private PlayerAutoAttack playerAutoAttack;
    [SerializeField] private WallHealth wallHealth;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private Transform effectContainer;

    [Header("Skill Catalog (Archer)")]
    [Tooltip("Daftar 2 Active Skill Archer yang bisa dipilih di awal stage (Rain of Arrows, Arrow Phantasm).")]
    [SerializeField] private List<SkillDataSO> availableActiveSkills = new List<SkillDataSO>();

    [Tooltip("Active Skill default untuk greybox (jika kosong, memakai elemen pertama dari Available Active Skills).")]
    [SerializeField] private SkillDataSO defaultActiveSkill;

    [Tooltip("Otomatis equip Default Active Skill saat Start (matikan nanti jika sudah ada UI pemilihan skill di awal stage).")]
    [SerializeField] private bool autoEquipDefaultActiveSkill = true;

    [Tooltip("Slot 2 Ultimate tetap: Reality Marble.")]
    [SerializeField] private SkillDataSO ultimateSkillData;

    [Header("Greybox Input (Optional)")]
    [Tooltip("Aktifkan shortcut keyboard saat Play Mode: Q / 1 = Active Skill, E / 2 = Ultimate.")]
    [SerializeField] private bool enableKeyboardShortcuts = true;

    private BaseSkill activeSkill;
    private BaseSkill ultimateSkill;
    private int currentDebugActiveIndex = -1;
    private bool wasCastAllowedLastFrame;

    public event Action<BaseSkill> OnActiveSkillEquipped;
    public event Action<BaseSkill> OnUltimateSkillEquipped;
    public event Action<SkillSlotType, BaseSkill> OnSkillActivated;
    public event Action<SkillSlotType, BaseSkill> OnSkillEffectEnded;
    public event Action<SkillSlotType, float, float> OnSkillCooldownChanged; // (slot, remaining, total)
    public event Action<SkillSlotType, BaseSkill> OnSkillReady;
    public event Action<BaseSkill> OnActiveSkillUpgraded;
    public event Action<BaseSkill> OnUltimateSkillUpgraded;

    public IReadOnlyList<SkillDataSO> AvailableActiveSkills => availableActiveSkills;
    public BaseSkill ActiveSkill => activeSkill;
    public BaseSkill UltimateSkill => ultimateSkill;
    public SkillId SelectedActiveSkillId => activeSkill != null ? activeSkill.Id : SkillId.None;
    public float CurrentActiveCooldownRate => ultimateSkill != null
        ? ultimateSkill.ActiveSkillCooldownRateMultiplier
        : 1f;

    private bool CanCastInCurrentGameState
    {
        get
        {
            if (wallHealth != null && wallHealth.IsDestroyed) return false;

            if (waveManager != null)
            {
                WaveState state = waveManager.CurrentState;
                if (state == WaveState.GameOver || state == WaveState.Victory || state == WaveState.WaitingForUpgrade)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private void Awake()
    {
        if (playerStats == null)
        {
            playerStats = GetComponent<PlayerStats>();
            if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
        }

        if (playerAutoAttack == null)
        {
            playerAutoAttack = GetComponent<PlayerAutoAttack>();
            if (playerAutoAttack == null) playerAutoAttack = FindFirstObjectByType<PlayerAutoAttack>();
        }

        if (wallHealth == null)
        {
            wallHealth = FindFirstObjectByType<WallHealth>();
        }

        if (waveManager == null)
        {
            waveManager = FindFirstObjectByType<WaveManager>();
        }

        if (ultimateSkillData != null)
        {
            EquipUltimateSkill(ultimateSkillData);
        }
    }

    private void OnEnable()
    {
        if (waveManager != null)
        {
            waveManager.OnGameOver += HandleStageEnded;
            waveManager.OnAllWavesCleared += HandleStageEnded;
        }
    }

    private void OnDisable()
    {
        if (waveManager != null)
        {
            waveManager.OnGameOver -= HandleStageEnded;
            waveManager.OnAllWavesCleared -= HandleStageEnded;
        }

        activeSkill?.ForceEnd();
        ultimateSkill?.ForceEnd();
    }

    private void OnDestroy()
    {
        UnbindSkillEvents(activeSkill);
        UnbindSkillEvents(ultimateSkill);
    }

    private void Start()
    {
        if (autoEquipDefaultActiveSkill && activeSkill == null)
        {
            SkillDataSO initialSkill = defaultActiveSkill != null
                ? defaultActiveSkill
                : (availableActiveSkills != null && availableActiveSkills.Count > 0 ? availableActiveSkills[0] : null);

            if (initialSkill != null)
            {
                SelectActiveSkill(initialSkill);
            }
            else
            {
                Debug.LogWarning("[SkillManager] Belum ada Active Skill yang di-assign di Inspector.", this);
            }
        }
    }

    private void Update()
    {
        if (!CanCastInCurrentGameState)
        {
            wasCastAllowedLastFrame = false;
            return;
        }

        float dt = Time.deltaTime;
        float activeCooldownRate = CurrentActiveCooldownRate;

        if (ultimateSkill != null)
        {
            ultimateSkill.TickCooldown(dt);
            ultimateSkill.TickActive(dt);
        }

        if (activeSkill != null)
        {
            activeSkill.TickCooldown(dt * activeCooldownRate);
            activeSkill.TickActive(dt);
        }

        if (enableKeyboardShortcuts && wasCastAllowedLastFrame)
        {
            HandleGreyboxKeyboardInput();
        }

        wasCastAllowedLastFrame = true;
    }

    /// <summary>
    /// Memilih 1 dari 3 Active Skill di awal stage (Slot 1).
    /// </summary>
    public bool SelectActiveSkill(SkillDataSO skillData)
    {
        if (skillData == null)
        {
            Debug.LogError("[SkillManager] SkillDataSO tidak boleh null saat SelectActiveSkill!", this);
            return false;
        }

        if (skillData.slotType != SkillSlotType.Active)
        {
            Debug.LogWarning($"[SkillManager] {skillData.skillName} bukan Active Skill!", this);
            return false;
        }

        BaseSkill createdSkill = CreateSkillInstance(skillData);
        if (createdSkill == null) return false;

        if (activeSkill != null)
        {
            activeSkill.ForceEnd();
            UnbindSkillEvents(activeSkill);
        }

        activeSkill = createdSkill;
        BindSkillEvents(activeSkill);
        currentDebugActiveIndex = availableActiveSkills != null ? availableActiveSkills.IndexOf(skillData) : -1;

        OnActiveSkillEquipped?.Invoke(activeSkill);
        OnSkillCooldownChanged?.Invoke(SkillSlotType.Active, activeSkill.CooldownRemaining, activeSkill.EffectiveCooldown);

        Debug.Log($"[SkillManager] Active Skill terpasang: {skillData.skillName}", this);
        return true;
    }

    public bool SelectActiveSkillById(SkillId skillId)
    {
        if (availableActiveSkills == null) return false;

        for (int i = 0; i < availableActiveSkills.Count; i++)
        {
            SkillDataSO candidate = availableActiveSkills[i];
            if (candidate != null && candidate.skillId == skillId)
            {
                return SelectActiveSkill(candidate);
            }
        }

        Debug.LogWarning($"[SkillManager] Active Skill dengan ID {skillId} tidak ditemukan di AvailableActiveSkills.", this);
        return false;
    }

    public bool EquipUltimateSkill(SkillDataSO skillData)
    {
        if (skillData == null) return false;

        BaseSkill createdSkill = CreateSkillInstance(skillData);
        if (createdSkill == null) return false;

        if (ultimateSkill != null)
        {
            ultimateSkill.ForceEnd();
            UnbindSkillEvents(ultimateSkill);
        }

        ultimateSkill = createdSkill;
        BindSkillEvents(ultimateSkill);

        OnUltimateSkillEquipped?.Invoke(ultimateSkill);
        OnSkillCooldownChanged?.Invoke(SkillSlotType.Ultimate, ultimateSkill.CooldownRemaining, ultimateSkill.EffectiveCooldown);
        return true;
    }

    public bool TryCastActiveSkill(Vector3? targetPosition = null)
    {
        return TryCastSkill(SkillSlotType.Active, targetPosition);
    }

    public bool TryCastUltimate(Vector3? targetPosition = null)
    {
        return TryCastSkill(SkillSlotType.Ultimate, targetPosition);
    }

    public bool TryCastSkill(SkillSlotType slot, Vector3? targetPosition = null)
    {
        if (!CanCastInCurrentGameState) return false;

        BaseSkill skill = slot == SkillSlotType.Active ? activeSkill : ultimateSkill;
        if (skill == null)
        {
            Debug.LogWarning($"[SkillManager] Slot {slot} belum memiliki skill terpasang.", this);
            return false;
        }

        return skill.TryActivate(targetPosition);
    }

    /// <summary>
    /// Versi tanpa parameter agar mudah di-bind langsung ke Unity UI Button OnClick().
    /// </summary>
    public void CastActiveSkillFromUI()
    {
        TryCastActiveSkill();
    }

    /// <summary>
    /// Versi tanpa parameter agar mudah di-bind langsung ke Unity UI Button OnClick().
    /// </summary>
    public void CastUltimateFromUI()
    {
        TryCastUltimate();
    }

    /// <summary>
    /// Menerapkan kartu upgrade khusus Active Skill (dipanggil oleh UpgradeManager).
    /// </summary>
    public bool ApplyActiveSkillUpgrade(SkillUpgradeModifier modifier)
    {
        if (activeSkill == null)
        {
            Debug.LogWarning("[SkillManager] Tidak bisa menerapkan upgrade karena Active Skill belum dipilih.", this);
            return false;
        }

        activeSkill.ApplyUpgrade(modifier);
        return true;
    }

    /// <summary>
    /// Menerapkan kartu upgrade Legendary untuk Ultimate Skill (Reality Marble).
    /// </summary>
    public bool ApplyUltimateSkillUpgrade(SkillUpgradeModifier modifier)
    {
        if (ultimateSkill == null)
        {
            Debug.LogWarning("[SkillManager] Tidak bisa menerapkan upgrade karena Ultimate Skill belum terpasang.", this);
            return false;
        }

        ultimateSkill.ApplyUpgrade(modifier);
        return true;
    }

    public void ResetAllCooldowns()
    {
        activeSkill?.ResetCooldown();
        ultimateSkill?.ResetCooldown();
    }

    /// <summary>
    /// Mengurangi sisa cooldown Active Skill (dipanggil oleh PlayerAutoAttack saat terjadi Critical Hit
    /// jika kartu Epic Crit Cooldown Reduction dimiliki).
    /// </summary>
    public void ReduceActiveSkillCooldown(float seconds)
    {
        if (activeSkill == null || seconds <= 0f) return;
        activeSkill.ReduceCooldown(seconds);
    }

    public void ResetAllSkills()
    {
        activeSkill?.ResetSkill();
        ultimateSkill?.ResetSkill();
    }

    private SkillContext BuildContext()
    {
        return new SkillContext
        {
            skillManager = this,
            playerStats = playerStats,
            playerAutoAttack = playerAutoAttack,
            wallHealth = wallHealth,
            effectContainer = effectContainer
        };
    }

    private BaseSkill CreateSkillInstance(SkillDataSO skillData)
    {
        SkillContext context = BuildContext();

        switch (skillData.skillId)
        {
            case SkillId.RainOfArrows:
                return new RainOfArrowsSkill(skillData, context);

            case SkillId.ArrowPhantasm:
                return new ArrowPhantasmSkill(skillData, context);

            case SkillId.RealityMarble:
                return new RealityMarbleSkill(skillData, context);

            default:
                Debug.LogError($"[SkillManager] SkillId {skillData.skillId} belum didukung!", this);
                return null;
        }
    }

    private void BindSkillEvents(BaseSkill skill)
    {
        if (skill == null) return;

        skill.OnActivated += HandleSkillActivated;
        skill.OnEffectEnded += HandleSkillEffectEnded;
        skill.OnCooldownChanged += HandleSkillCooldownChanged;
        skill.OnReady += HandleSkillReady;
        skill.OnUpgraded += HandleSkillUpgraded;
    }

    private void UnbindSkillEvents(BaseSkill skill)
    {
        if (skill == null) return;

        skill.OnActivated -= HandleSkillActivated;
        skill.OnEffectEnded -= HandleSkillEffectEnded;
        skill.OnCooldownChanged -= HandleSkillCooldownChanged;
        skill.OnReady -= HandleSkillReady;
        skill.OnUpgraded -= HandleSkillUpgraded;
    }

    private void HandleSkillActivated(BaseSkill skill)
    {
        OnSkillActivated?.Invoke(skill.SlotType, skill);
    }

    private void HandleSkillEffectEnded(BaseSkill skill)
    {
        OnSkillEffectEnded?.Invoke(skill.SlotType, skill);
    }

    private void HandleSkillCooldownChanged(BaseSkill skill, float remaining, float total)
    {
        OnSkillCooldownChanged?.Invoke(skill.SlotType, remaining, total);
    }

    private void HandleSkillReady(BaseSkill skill)
    {
        OnSkillReady?.Invoke(skill.SlotType, skill);
    }

    private void HandleSkillUpgraded(BaseSkill skill)
    {
        if (skill == activeSkill)
        {
            OnActiveSkillUpgraded?.Invoke(skill);
        }
        else if (skill == ultimateSkill)
        {
            OnUltimateSkillUpgraded?.Invoke(skill);
        }
    }

    private void HandleStageEnded()
    {
        activeSkill?.ForceEnd();
        ultimateSkill?.ForceEnd();
    }

    private void HandleGreyboxKeyboardInput()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.qKey.wasPressedThisFrame || keyboard.digit1Key.wasPressedThisFrame)
        {
            TryCastActiveSkill();
        }

        if (keyboard.eKey.wasPressedThisFrame || keyboard.digit2Key.wasPressedThisFrame)
        {
            TryCastUltimate();
        }
#endif
    }

    private void OnDrawGizmos()
    {
        activeSkill?.DrawGizmos();
        ultimateSkill?.DrawGizmos();
    }

    #region Greybox Debug Tools

    [ContextMenu("Debug/Log Skill Status")]
    private void DebugLogSkillStatus()
    {
        string activeInfo = activeSkill != null
            ? $"{activeSkill.Data.skillName} (Ready: {activeSkill.IsReady}, Active: {activeSkill.IsActive}, CD: {activeSkill.CooldownRemaining:F1}/{activeSkill.EffectiveCooldown:F1}s, DMG: {activeSkill.EffectiveDamage:F1}, Rad: {activeSkill.EffectiveRadius:F2})"
            : "None";

        string ultInfo = ultimateSkill != null
            ? $"{ultimateSkill.Data.skillName} (Ready: {ultimateSkill.IsReady}, Active: {ultimateSkill.IsActive}, CD: {ultimateSkill.CooldownRemaining:F1}/{ultimateSkill.EffectiveCooldown:F1}s, ActiveRem: {ultimateSkill.ActiveTimeRemaining:F1}s)"
            : "None";

        Debug.Log(
            $"[SkillManager] Active: {activeInfo} | Ultimate: {ultInfo} | Active CD Rate: {CurrentActiveCooldownRate:F1}x",
            this
        );
    }

    [ContextMenu("Debug/Cast Active Skill")]
    private void DebugCastActiveSkill()
    {
        bool success = TryCastActiveSkill();
        if (!success)
        {
            Debug.Log("[SkillManager] Active Skill gagal dipakai (sedang CD / aktif / belum ada musuh).", this);
        }
    }

    [ContextMenu("Debug/Cast Ultimate (Reality Marble)")]
    private void DebugCastUltimate()
    {
        bool success = TryCastUltimate();
        if (!success)
        {
            Debug.Log("[SkillManager] Ultimate gagal dipakai (sedang CD / aktif / PlayerStats null).", this);
        }
    }

    [ContextMenu("Debug/Reset All Cooldowns")]
    private void DebugResetAllCooldowns()
    {
        ResetAllCooldowns();
        DebugLogSkillStatus();
    }

    [ContextMenu("Debug/Cycle Active Skill")]
    private void DebugCycleActiveSkill()
    {
        if (availableActiveSkills == null || availableActiveSkills.Count == 0)
        {
            Debug.LogWarning("[SkillManager] AvailableActiveSkills kosong!", this);
            return;
        }

        currentDebugActiveIndex = (currentDebugActiveIndex + 1) % availableActiveSkills.Count;
        SelectActiveSkill(availableActiveSkills[currentDebugActiveIndex]);
    }

    #endregion
}
