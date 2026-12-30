using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class UpgradeManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private SkillManager skillManager;
    [SerializeField] private WallHealth wallHealth;

    [Header("Upgrade Card Pool (MVP: 11 Kartu)")]
    [SerializeField] private List<UpgradeCardDataSO> allUpgradeCards = new List<UpgradeCardDataSO>();

    [Header("Selection Settings")]
    [Min(1)]
    [Tooltip("Jumlah kartu unik yang ditawarkan setiap selesai wave (GDD: 3).")]
    [SerializeField] private int cardsPerChoice = 3;

    [Min(1)]
    [Tooltip("Nomor wave yang dijamin menawarkan kartu Epic setelah wave selesai (4 = setelah Wave 4 sebelum Wave 5).")]
    [SerializeField] private int guaranteedEpicWaveNumber = 4;

    [Tooltip("Centang jika ingin menonaktifkan jaminan kartu Epic pada Wave tertentu.")]
    [SerializeField] private bool disableGuaranteedEpicWave = false;

    [Tooltip("Otomatis matikan autoStartNextWave di WaveManager agar wave baru lanjut setelah pemain memilih kartu.")]
    [SerializeField] private bool takeControlOfWaveFlow = true;

    [Tooltip("Pause Time.timeScale = 0 saat panel pemilihan kartu terbuka.")]
    [SerializeField] private bool pauseGameDuringSelection = true;

    [Header("Rarity Weights")]
    [Min(0.1f)] [SerializeField] private float commonWeight = 55f;
    [Min(0.1f)] [SerializeField] private float rareWeight = 30f;
    [Min(0.1f)] [SerializeField] private float epicWeight = 11f;
    [Min(0.1f)] [SerializeField] private float legendaryWeight = 4f;

    [Header("Greybox Input (Optional)")]
    [Tooltip("Saat layar upgrade terbuka: tekan tombol 1, 2, atau 3 untuk memilih kartu tanpa UI.")]
    [SerializeField] private bool enableKeyboardShortcuts = true;

    private readonly List<UpgradeCardDataSO> currentChoices = new List<UpgradeCardDataSO>(3);
    private readonly List<UpgradeCardDataSO> acquiredHistory = new List<UpgradeCardDataSO>(16);
    private readonly Dictionary<UpgradeCardDataSO, int> acquiredCounts = new Dictionary<UpgradeCardDataSO, int>();

    private bool isSelectionOpen;
    private bool didPauseTimeScale;
    private float previousTimeScale = 1f;
    private int choicePresentationId;

    public event Action<IReadOnlyList<UpgradeCardDataSO>> OnUpgradeChoicesPresented;
    public event Action<UpgradeCardDataSO> OnUpgradeSelected;
    public event Action OnUpgradeSelectionClosed;

    public IReadOnlyList<UpgradeCardDataSO> CurrentChoices => currentChoices;
    public IReadOnlyList<UpgradeCardDataSO> AcquiredHistory => acquiredHistory;
    public bool IsSelectionOpen => isSelectionOpen;
    public int ChoicePresentationId => choicePresentationId;

    private void OnValidate()
    {
        if (guaranteedEpicWaveNumber < 1) guaranteedEpicWaveNumber = 4;
        if (commonWeight < 0.1f) commonWeight = 55f;
        if (rareWeight < 0.1f) rareWeight = 30f;
        if (epicWeight < 0.1f) epicWeight = 11f;
        if (legendaryWeight < 0.1f) legendaryWeight = 4f;
    }

    private void Awake()
    {
        if (waveManager == null)
        {
            waveManager = FindFirstObjectByType<WaveManager>();
        }

        if (playerStats == null)
        {
            playerStats = FindFirstObjectByType<PlayerStats>();
        }

        if (skillManager == null)
        {
            skillManager = FindFirstObjectByType<SkillManager>();
        }

        if (wallHealth == null)
        {
            wallHealth = FindFirstObjectByType<WallHealth>();
        }
    }

    private void OnEnable()
    {
        if (waveManager != null)
        {
            if (takeControlOfWaveFlow)
            {
                waveManager.SetAutoStartNextWave(false);
            }

            waveManager.OnWaveStateChanged += HandleWaveStateChanged;
        }
    }

    private void OnDisable()
    {
        if (waveManager != null)
        {
            waveManager.OnWaveStateChanged -= HandleWaveStateChanged;
        }

        CloseSelection(resumeWave: false);
    }

    private void OnDestroy()
    {
        ResumeTimeScale();
    }

    private void Update()
    {
        if (!isSelectionOpen || !enableKeyboardShortcuts) return;

        HandleGreyboxKeyboardInput();
    }

    private void HandleWaveStateChanged(WaveState newState)
    {
        if (newState == WaveState.WaitingForUpgrade)
        {
            PresentUpgradeChoices();
        }
        else if (newState == WaveState.GameOver || newState == WaveState.Victory)
        {
            CloseSelection(resumeWave: false);
        }
    }

    /// <summary>
    /// Menyaring kartu valid sesuai Active Skill aktif, mengacak 3 kartu unik, dan membuka fase pemilihan.
    /// Saat menyelesaikan Wave 4 (guaranteedEpicWaveNumber), slot pilihan diprioritaskan berisi kartu Epic yang masih valid
    /// dengan tetap menghormati aturan maxStacks = 1, dan otomatis fallback ke pool normal bila kartu Epic habis/kurang.
    /// </summary>
    public bool PresentUpgradeChoices()
    {
        if (isSelectionOpen) return false;

        List<UpgradeCardDataSO> eligibleCards = BuildEligiblePool();
        int currentWave = waveManager != null ? waveManager.CurrentWaveNumber : -1;
        int effectiveGuaranteedWave = guaranteedEpicWaveNumber > 0 ? guaranteedEpicWaveNumber : 4;
        bool isGuaranteedEpicWave =
            !disableGuaranteedEpicWave &&
            waveManager != null &&
            currentWave == effectiveGuaranteedWave;

        int eligibleCommonCount = 0;
        int eligibleRareCount = 0;
        int eligibleEpicCount = 0;
        int eligibleLegendaryCount = 0;
        for (int i = 0; i < eligibleCards.Count; i++)
        {
            switch (eligibleCards[i].rarity)
            {
                case UpgradeRarity.Common: eligibleCommonCount++; break;
                case UpgradeRarity.Rare: eligibleRareCount++; break;
                case UpgradeRarity.Epic: eligibleEpicCount++; break;
                case UpgradeRarity.Legendary: eligibleLegendaryCount++; break;
            }
        }

        // Debug sementara untuk verifikasi pool Epic/Legendary & Wave 4 di Console Unity (bisa dikomentari nanti)
        Debug.Log(
            $"[UpgradeManager][DEBUG] PresentUpgradeChoices | CurrentWaveNumber: {currentWave} " +
            $"(GuaranteedEpicWave: {effectiveGuaranteedWave}, Active: {isGuaranteedEpicWave}) | " +
            $"AllCards: {(allUpgradeCards != null ? allUpgradeCards.Count : 0)} | " +
            $"Eligible: {eligibleCards.Count} (Common: {eligibleCommonCount}, Rare: {eligibleRareCount}, " +
            $"Epic: {eligibleEpicCount}, Legendary: {eligibleLegendaryCount}) | " +
            $"Weights C/R/E/L: {commonWeight:F1}/{rareWeight:F1}/{epicWeight:F1}/{legendaryWeight:F1}",
            this
        );

        if (eligibleCards.Count == 0)
        {
            Debug.LogWarning(
                "[UpgradeManager] Tidak ada kartu upgrade yang valid di AllUpgradeCards! Melanjutkan ke wave berikutnya.",
                this
            );

            if (waveManager != null && waveManager.CurrentState == WaveState.WaitingForUpgrade)
            {
                waveManager.StartNextWave();
            }

            return false;
        }

        currentChoices.Clear();
        int targetCount = Mathf.Min(cardsPerChoice, eligibleCards.Count);

        if (isGuaranteedEpicWave)
        {
            List<UpgradeCardDataSO> eligibleEpicCards = new List<UpgradeCardDataSO>();
            for (int i = 0; i < eligibleCards.Count; i++)
            {
                if (eligibleCards[i].rarity == UpgradeRarity.Epic)
                {
                    eligibleEpicCards.Add(eligibleCards[i]);
                }
            }

            if (eligibleEpicCards.Count > 0)
            {
                int epicSlotCount = Mathf.Min(targetCount, eligibleEpicCards.Count);
                for (int i = 0; i < epicSlotCount; i++)
                {
                    int pickedEpicIndex = PickWeightedIndex(eligibleEpicCards);
                    UpgradeCardDataSO pickedEpic = eligibleEpicCards[pickedEpicIndex];
                    currentChoices.Add(pickedEpic);
                    eligibleEpicCards.RemoveAt(pickedEpicIndex);
                    eligibleCards.Remove(pickedEpic);
                }

                Debug.Log(
                    $"[UpgradeManager] Jaminan Epic Wave {effectiveGuaranteedWave} aktif: " +
                    $"{epicSlotCount}/{targetCount} slot diisi kartu Epic.",
                    this
                );
            }
            else
            {
                Debug.Log(
                    $"[UpgradeManager] Jaminan Epic Wave {effectiveGuaranteedWave}: semua kartu Epic sudah dimiliki atau belum masuk AllUpgradeCards, " +
                    "otomatis fallback ke pool normal.",
                    this
                );
            }
        }

        // Isi sisa slot pilihan (atau seluruh slot di luar Wave 4 / saat fallback) menggunakan bobot rarity normal.
        while (currentChoices.Count < targetCount && eligibleCards.Count > 0)
        {
            int pickedIndex = PickWeightedIndex(eligibleCards);
            currentChoices.Add(eligibleCards[pickedIndex]);
            eligibleCards.RemoveAt(pickedIndex);
        }

        choicePresentationId++;
        isSelectionOpen = true;
        PauseTimeScaleIfNeeded();

        OnUpgradeChoicesPresented?.Invoke(currentChoices);
        LogCurrentChoices();
        return true;
    }

    /// <summary>
    /// Memilih kartu berdasarkan indeks (0..2) dari CurrentChoices (dipanggil UI Button atau shortcut 1/2/3).
    /// </summary>
    public bool SelectUpgrade(int choiceIndex)
    {
        if (!isSelectionOpen)
        {
            Debug.LogWarning("[UpgradeManager] Pemilihan upgrade sedang tidak aktif.", this);
            return false;
        }

        if (choiceIndex < 0 || choiceIndex >= currentChoices.Count)
        {
            Debug.LogWarning($"[UpgradeManager] Indeks kartu tidak valid: {choiceIndex}", this);
            return false;
        }

        return SelectUpgrade(currentChoices[choiceIndex]);
    }

    /// <summary>
    /// Memilih dan menerapkan kartu upgrade yang dipilih pemain, lalu melanjutkan ke wave berikutnya.
    /// </summary>
    public bool SelectUpgrade(UpgradeCardDataSO chosenCard)
    {
        if (!isSelectionOpen || chosenCard == null) return false;

        if (!currentChoices.Contains(chosenCard))
        {
            Debug.LogWarning($"[UpgradeManager] Kartu {chosenCard.cardName} tidak termasuk dalam pilihan saat ini.", this);
            return false;
        }

        bool applied = chosenCard.Apply(playerStats, skillManager, wallHealth);
        if (!applied)
        {
            Debug.LogWarning($"[UpgradeManager] Gagal menerapkan efek kartu {chosenCard.cardName}.", this);
        }

        acquiredHistory.Add(chosenCard);
        acquiredCounts[chosenCard] = GetStackCount(chosenCard) + 1;

        Debug.Log(
            $"[UpgradeManager] Kartu dipilih: [{chosenCard.rarity}] {chosenCard.cardName} " +
            $"(Stack #{acquiredCounts[chosenCard]}) — {chosenCard.description}",
            this
        );

        OnUpgradeSelected?.Invoke(chosenCard);
        CloseSelection(resumeWave: true);
        return true;
    }

    public int GetStackCount(UpgradeCardDataSO card)
    {
        if (card == null) return 0;
        return acquiredCounts.TryGetValue(card, out int count) ? count : 0;
    }

    public void ResetUpgrades()
    {
        CloseSelection(resumeWave: false);
        acquiredHistory.Clear();
        acquiredCounts.Clear();
    }

    private void CloseSelection(bool resumeWave)
    {
        if (!isSelectionOpen)
        {
            ResumeTimeScale();
            return;
        }

        isSelectionOpen = false;
        currentChoices.Clear();
        ResumeTimeScale();
        OnUpgradeSelectionClosed?.Invoke();

        if (resumeWave && waveManager != null && waveManager.CurrentState == WaveState.WaitingForUpgrade)
        {
            waveManager.StartNextWave();
        }
    }

    private List<UpgradeCardDataSO> BuildEligiblePool()
    {
        List<UpgradeCardDataSO> pool = new List<UpgradeCardDataSO>();
        if (allUpgradeCards == null || allUpgradeCards.Count == 0) return pool;

        SkillId activeSkillId = skillManager != null ? skillManager.SelectedActiveSkillId : SkillId.None;

        for (int i = 0; i < allUpgradeCards.Count; i++)
        {
            UpgradeCardDataSO card = allUpgradeCards[i];
            if (card == null || pool.Contains(card)) continue;

            int currentStackCount = GetStackCount(card);

            // Kartu Epic hanya boleh diambil maksimal 1 kali per jenis dalam satu stage.
            if (card.rarity == UpgradeRarity.Epic && currentStackCount >= 1)
            {
                continue;
            }

            if (card.IsEligibleFor(activeSkillId, currentStackCount))
            {
                pool.Add(card);
            }
        }

        return pool;
    }

    private int PickWeightedIndex(List<UpgradeCardDataSO> candidates)
    {
        float totalWeight = 0f;
        for (int i = 0; i < candidates.Count; i++)
        {
            totalWeight += GetCardWeight(candidates[i]);
        }

        if (totalWeight <= 0f)
        {
            return UnityEngine.Random.Range(0, candidates.Count);
        }

        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float cumulative = 0f;

        for (int i = 0; i < candidates.Count; i++)
        {
            cumulative += GetCardWeight(candidates[i]);
            if (roll <= cumulative)
            {
                return i;
            }
        }

        return candidates.Count - 1;
    }

    private float GetCardWeight(UpgradeCardDataSO card)
    {
        float rarityWeight;
        switch (card.rarity)
        {
            case UpgradeRarity.Common:
                rarityWeight = Mathf.Max(0.1f, commonWeight);
                break;
            case UpgradeRarity.Rare:
                rarityWeight = Mathf.Max(0.1f, rareWeight);
                break;
            case UpgradeRarity.Epic:
                rarityWeight = Mathf.Max(0.1f, epicWeight);
                break;
            case UpgradeRarity.Legendary:
                rarityWeight = Mathf.Max(0.1f, legendaryWeight);
                break;
            default:
                rarityWeight = Mathf.Max(0.1f, commonWeight);
                break;
        }

        return Mathf.Max(0.01f, rarityWeight * Mathf.Max(0.1f, card.customWeightMultiplier));
    }

    private void PauseTimeScaleIfNeeded()
    {
        if (!pauseGameDuringSelection || didPauseTimeScale) return;

        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        didPauseTimeScale = true;
    }

    private void ResumeTimeScale()
    {
        if (!didPauseTimeScale) return;

        Time.timeScale = previousTimeScale;
        didPauseTimeScale = false;
    }

    private void HandleGreyboxKeyboardInput()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.digit1Key.wasPressedThisFrame && currentChoices.Count >= 1)
        {
            SelectUpgrade(0);
        }
        else if (keyboard.digit2Key.wasPressedThisFrame && currentChoices.Count >= 2)
        {
            SelectUpgrade(1);
        }
        else if (keyboard.digit3Key.wasPressedThisFrame && currentChoices.Count >= 3)
        {
            SelectUpgrade(2);
        }
#endif
    }

    private void LogCurrentChoices()
    {
        if (currentChoices.Count == 0) return;

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("[UpgradeManager] Pilih 1 Kartu Upgrade (Tekan 1/2/3 atau pakai ContextMenu):");

        for (int i = 0; i < currentChoices.Count; i++)
        {
            UpgradeCardDataSO card = currentChoices[i];
            sb.AppendLine($"  [{i + 1}] ({card.rarity} | {card.category}) {card.cardName}: {card.description}");
        }

        Debug.Log(sb.ToString(), this);
    }

    #region Greybox Debug Tools

    [ContextMenu("Debug/Open Upgrade Selection Now")]
    private void DebugOpenSelection()
    {
        PresentUpgradeChoices();
    }

    [ContextMenu("Debug/Select Choice 1")]
    private void DebugSelectChoice1()
    {
        SelectUpgrade(0);
    }

    [ContextMenu("Debug/Select Choice 2")]
    private void DebugSelectChoice2()
    {
        SelectUpgrade(1);
    }

    [ContextMenu("Debug/Select Choice 3")]
    private void DebugSelectChoice3()
    {
        SelectUpgrade(2);
    }

    [ContextMenu("Debug/Log Upgrade Status")]
    private void DebugLogUpgradeStatus()
    {
        SkillId activeId = skillManager != null ? skillManager.SelectedActiveSkillId : SkillId.None;
        Debug.Log(
            $"[UpgradeManager] SelectionOpen: {isSelectionOpen} | ActiveSkillFilter: {activeId} | " +
            $"CurrentChoices: {currentChoices.Count} | TotalAcquired: {acquiredHistory.Count}",
            this
        );

        if (isSelectionOpen)
        {
            LogCurrentChoices();
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Editor/Auto-Fill All Upgrade Cards From Project")]
    private void EditorAutoFillAllUpgradeCards()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets(
            "t:UpgradeCardDataSO",
            new[] { "Assets/TheLastMythStar/ScriptableObject/UpgradeCard" }
        );

        allUpgradeCards.Clear();
        for (int i = 0; i < guids.Length; i++)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
            UpgradeCardDataSO card = UnityEditor.AssetDatabase.LoadAssetAtPath<UpgradeCardDataSO>(path);
            if (card != null && !allUpgradeCards.Contains(card))
            {
                allUpgradeCards.Add(card);
            }
        }

        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[UpgradeManager] Berhasil mengisi {allUpgradeCards.Count} kartu UpgradeCardDataSO.", this);
    }
#endif

    #endregion
}
