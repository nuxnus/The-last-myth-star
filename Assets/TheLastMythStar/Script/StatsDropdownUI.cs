using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel Dropdown statistik pemain dan kartu eksklusif (Epic & Legendary) di kanan atas HUD.
/// Menampilkan daftar kartu Epic & Legendary dalam format teks TextMeshProUGUI sederhana
/// (hanya Nama berwarna rarity & efek singkat) tanpa ketergantungan prefab ikon.
/// Sepenuhnya berbasis event (PlayerStats.OnStatsChanged & UpgradeManager.OnUpgradeSelected)
/// dengan auto-resize via VerticalLayoutGroup + ContentSizeFitter (Preferred Size).
/// </summary>
public class StatsDropdownUI : MonoBehaviour
{
    private const string EpicColorHex = "#C084FC";
    private const string LegendaryColorHex = "#FACC15";
    private const string EmptyTextColorHex = "#8494AD";

    private static readonly Color PanelBgColor = new Color(0.051f, 0.071f, 0.118f, 0.95f);       // #0D121E
    private static readonly Color ToggleBgColor = new Color(0.075f, 0.102f, 0.165f, 0.94f);      // #131A2A
    private static readonly Color GoldTrimColor = new Color(0.84f, 0.69f, 0.30f, 0.90f);         // #D6B04C
    private static readonly Color HeaderGoldColor = new Color(0.961f, 0.773f, 0.259f, 1f);       // #F5C542
    private static readonly Color StatLabelColor = new Color(0.68f, 0.74f, 0.84f, 1f);
    private static readonly Color StatValueColor = new Color(0.97f, 0.98f, 1f, 1f);
    private static readonly Color ExclusiveBodyColor = new Color(0.88f, 0.91f, 0.96f, 0.98f);

    [Header("System References")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private UpgradeManager upgradeManager;

    [Header("Toggle Controls")]
    [SerializeField] private Button toggleButton;
    [SerializeField] private TMP_Text toggleLabelText;
    [SerializeField] private RectTransform toggleArrowIcon;
    [SerializeField] private GameObject dropdownPanel;
    [SerializeField] private bool startOpen = false;
    [SerializeField] private string collapsedToggleText = "STATS ▾";
    [SerializeField] private string expandedToggleText = "STATS ▴";

    [Header("Player Stat Value Labels (NoWrap TMP)")]
    [SerializeField] private TMP_Text atkValueText;
    [SerializeField] private TMP_Text atkSpeedValueText;
    [SerializeField] private TMP_Text atkPenetrationValueText;
    [SerializeField] private TMP_Text critChanceValueText;
    [SerializeField] private TMP_Text critDamageValueText;

    [Header("Exclusive Cards Text (Epic & Legendary — Nama & Efek)")]
    [Tooltip("TextMeshProUGUI untuk menampilkan daftar kartu Epic & Legendary yang sudah diambil.")]
    [SerializeField] private TMP_Text exclusiveBuffsText;

    // Fallback uGUI Text hanya dipakai jika dibangun prosedural saat TMP Essential Resources belum diimpor
    private Text fallbackToggleText;
    private Text fallbackAtkValueText;
    private Text fallbackAtkSpeedValueText;
    private Text fallbackAtkPenValueText;
    private Text fallbackCritChanceValueText;
    private Text fallbackCritDamageValueText;
    private Text fallbackExclusiveBuffsText;

    private readonly List<UpgradeCardDataSO> orderedExclusiveCards = new List<UpgradeCardDataSO>(8);
    private readonly Dictionary<UpgradeCardDataSO, int> exclusiveCardCounts = new Dictionary<UpgradeCardDataSO, int>();
    private readonly StringBuilder exclusiveBuilder = new StringBuilder(256);

    private RectTransform dropdownPanelRect;
    private Sprite proceduralWhiteSprite;
    private TMP_FontAsset proceduralTmpFont;
    private Font proceduralFallbackFont;

    private bool isOpen;
    private bool isInitialized;
    private bool isSubscribed;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        ResolveSystemReferences();
        ConfigureLayoutAndTextSettings();
    }

    private void OnEnable()
    {
        ResolveSystemReferences();
        SubscribeEvents();

        if (!isInitialized)
        {
            isInitialized = true;
            SetOpen(startOpen);
        }
        else if (isOpen)
        {
            RefreshAll();
        }
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    /// <summary>
    /// Mengikat referensi sistem secara eksplisit (dipanggil oleh GameplayDebugHUD atau bootstrapper Canvas).
    /// </summary>
    public void InitializeReferences(PlayerStats stats, UpgradeManager upgrades)
    {
        bool wasSubscribed = isSubscribed;
        if (wasSubscribed) UnsubscribeEvents();

        if (stats != null) playerStats = stats;
        if (upgrades != null) upgradeManager = upgrades;
        ResolveSystemReferences();

        if (isActiveAndEnabled)
        {
            SubscribeEvents();
            if (isOpen)
            {
                RefreshAll();
            }
        }
    }

    /// <summary>
    /// Membuka atau menutup panel dropdown.
    /// </summary>
    public void ToggleDropdown()
    {
        SetOpen(!isOpen);
    }

    /// <summary>
    /// Mengatur status buka/tutup panel dropdown. Saat dibuka, langsung memanggil RefreshAll().
    /// </summary>
    public void SetOpen(bool open)
    {
        isOpen = open;

        if (dropdownPanel != null)
        {
            dropdownPanel.SetActive(isOpen);
        }

        UpdateToggleVisual();

        if (isOpen)
        {
            RefreshAll();
        }
    }

    /// <summary>
    /// Memperbarui statistik dasar, daftar kartu Epic/Legendary dari UpgradeManager.AcquiredHistory,
    /// dan memaksa rebuild layout agar tinggi panel dropdown menyesuaikan jumlah baris teks.
    /// </summary>
    public void RefreshAll()
    {
        ResolveSystemReferences();
        RefreshBasicStats();
        RefreshExclusiveBuffs();
        RebuildPanelLayout();
    }

    /// <summary>
    /// Memperbarui 5 baris statistik dasar pemain.
    /// </summary>
    public void RefreshBasicStats()
    {
        if (playerStats == null)
        {
            SetLabel(atkValueText, fallbackAtkValueText, "-");
            SetLabel(atkSpeedValueText, fallbackAtkSpeedValueText, "-");
            SetLabel(atkPenetrationValueText, fallbackAtkPenValueText, "-");
            SetLabel(critChanceValueText, fallbackCritChanceValueText, "-");
            SetLabel(critDamageValueText, fallbackCritDamageValueText, "-");
            return;
        }

        SetLabel(atkValueText, fallbackAtkValueText, $"{playerStats.AttackDamage:0.#}");
        SetLabel(atkSpeedValueText, fallbackAtkSpeedValueText, $"{playerStats.AttackSpeed:F2}x");
        SetLabel(atkPenetrationValueText, fallbackAtkPenValueText, $"{playerStats.ArmorPenetration * 100f:F0}%");
        SetLabel(critChanceValueText, fallbackCritChanceValueText, $"{playerStats.CritChance * 100f:F0}%");
        SetLabel(critDamageValueText, fallbackCritDamageValueText, $"{playerStats.CritMultiplier * 100f:F0}%");
    }

    /// <summary>
    /// Memperbarui teks daftar kartu Epic & Legendary yang sudah diambil dari UpgradeManager.AcquiredHistory
    /// dengan format sederhana: Nama berwarna rarity — Efek singkat.
    /// </summary>
    public void RefreshExclusiveBuffs()
    {
        orderedExclusiveCards.Clear();
        exclusiveCardCounts.Clear();

        if (upgradeManager != null && upgradeManager.AcquiredHistory != null)
        {
            IReadOnlyList<UpgradeCardDataSO> history = upgradeManager.AcquiredHistory;
            for (int i = 0; i < history.Count; i++)
            {
                UpgradeCardDataSO card = history[i];
                if (card == null) continue;
                if (card.rarity != UpgradeRarity.Epic && card.rarity != UpgradeRarity.Legendary) continue;

                if (exclusiveCardCounts.TryGetValue(card, out int count))
                {
                    exclusiveCardCounts[card] = count + 1;
                }
                else
                {
                    exclusiveCardCounts[card] = 1;
                    orderedExclusiveCards.Add(card);
                }
            }
        }

        string formattedText;
        if (orderedExclusiveCards.Count == 0)
        {
            formattedText = $"<color={EmptyTextColorHex}>- Belum ada -</color>";
        }
        else
        {
            exclusiveBuilder.Clear();
            for (int i = 0; i < orderedExclusiveCards.Count; i++)
            {
                if (i > 0) exclusiveBuilder.Append('\n');
                UpgradeCardDataSO card = orderedExclusiveCards[i];
                exclusiveBuilder.Append(FormatExclusiveCardLine(card, exclusiveCardCounts[card]));
            }

            formattedText = exclusiveBuilder.ToString();
        }

        if (exclusiveBuffsText != null)
        {
            exclusiveBuffsText.richText = true;
            exclusiveBuffsText.textWrappingMode = TextWrappingModes.Normal;
            exclusiveBuffsText.overflowMode = TextOverflowModes.Overflow;
            exclusiveBuffsText.raycastTarget = false;
            exclusiveBuffsText.text = formattedText;
            if (exclusiveBuffsText.gameObject.activeInHierarchy)
            {
                exclusiveBuffsText.ForceMeshUpdate();
            }
        }

        if (fallbackExclusiveBuffsText != null)
        {
            fallbackExclusiveBuffsText.supportRichText = true;
            fallbackExclusiveBuffsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            fallbackExclusiveBuffsText.verticalOverflow = VerticalWrapMode.Overflow;
            fallbackExclusiveBuffsText.raycastTarget = false;
            fallbackExclusiveBuffsText.text = formattedText;
        }
    }

    #region Event Handling (Real-Time, Zero Polling)

    private void ResolveSystemReferences()
    {
        if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
        if (upgradeManager == null) upgradeManager = FindFirstObjectByType<UpgradeManager>();
    }

    private void SubscribeEvents()
    {
        if (isSubscribed) return;

        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(ToggleDropdown);
            toggleButton.onClick.AddListener(ToggleDropdown);
        }

        if (playerStats != null)
        {
            playerStats.OnStatsChanged += HandleStatsChanged;
        }

        if (upgradeManager != null)
        {
            upgradeManager.OnUpgradeSelected += HandleUpgradeSelected;
        }

        isSubscribed = true;
    }

    private void UnsubscribeEvents()
    {
        if (!isSubscribed) return;

        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(ToggleDropdown);
        }

        if (playerStats != null)
        {
            playerStats.OnStatsChanged -= HandleStatsChanged;
        }

        if (upgradeManager != null)
        {
            upgradeManager.OnUpgradeSelected -= HandleUpgradeSelected;
        }

        isSubscribed = false;
    }

    private void HandleStatsChanged()
    {
        if (!isOpen) return;
        RefreshAll();
    }

    private void HandleUpgradeSelected(UpgradeCardDataSO selectedCard)
    {
        if (!isOpen) return;
        RefreshAll();
    }

    #endregion

    #region Formatting & Layout Helpers

    private string FormatExclusiveCardLine(UpgradeCardDataSO card, int stackCount)
    {
        string hexColor = card.rarity == UpgradeRarity.Legendary ? LegendaryColorHex : EpicColorHex;
        string cardTitle = string.IsNullOrWhiteSpace(card.cardName) ? card.name : card.cardName.Trim();

        string stackTag = string.Empty;
        bool isPhantomStackCard = card.phantomMaxStacks > 0 && card.phantomStackAspdPerStack > 0f;
        if (isPhantomStackCard && playerStats != null && playerStats.HasPhantomStack)
        {
            stackTag = $" ({playerStats.CurrentPhantomStacks}/{playerStats.MaxPhantomStacks})";
        }
        else if (stackCount > 1)
        {
            stackTag = $" x{stackCount}";
        }

        string shortEffect = FormatShortEffect(card.description);
        if (string.IsNullOrEmpty(shortEffect))
        {
            return $"<color={hexColor}><b>{cardTitle}{stackTag}</b></color>";
        }

        return $"<color={hexColor}><b>{cardTitle}{stackTag}</b></color> — {shortEffect}";
    }

    private static string FormatShortEffect(string rawDescription)
    {
        if (string.IsNullOrWhiteSpace(rawDescription)) return string.Empty;

        string normalized = rawDescription.Replace("\r\n", "\n").Trim();
        string[] lines = normalized.Split('\n');
        StringBuilder sb = new StringBuilder(normalized.Length);

        for (int i = 0; i < lines.Length; i++)
        {
            string part = lines[i].Trim();
            if (string.IsNullOrEmpty(part)) continue;

            if (sb.Length > 0)
            {
                char prevLast = sb[sb.Length - 1];
                sb.Append(prevLast == ':' || prevLast == '-' ? " " : ", ");
            }

            sb.Append(part);
        }

        return sb.ToString();
    }

    private void ConfigureLayoutAndTextSettings()
    {
        if (dropdownPanel != null)
        {
            dropdownPanelRect = dropdownPanel.GetComponent<RectTransform>();
            EnsureVerticalAutoSize(dropdownPanel);
            DisableRaycastOnPanelTexts(dropdownPanel);
        }

        ConfigureNoWrapLabel(toggleLabelText);
        ConfigureNoWrapLabel(atkValueText);
        ConfigureNoWrapLabel(atkSpeedValueText);
        ConfigureNoWrapLabel(atkPenetrationValueText);
        ConfigureNoWrapLabel(critChanceValueText);
        ConfigureNoWrapLabel(critDamageValueText);

        if (exclusiveBuffsText != null)
        {
            exclusiveBuffsText.richText = true;
            exclusiveBuffsText.textWrappingMode = TextWrappingModes.Normal;
            exclusiveBuffsText.overflowMode = TextOverflowModes.Overflow;
            exclusiveBuffsText.raycastTarget = false;
        }
    }

    private static void ConfigureNoWrapLabel(TMP_Text label)
    {
        if (label == null) return;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
    }

    private static void DisableRaycastOnPanelTexts(GameObject panelRoot)
    {
        if (panelRoot == null) return;

        TMP_Text[] tmpTexts = panelRoot.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < tmpTexts.Length; i++)
        {
            tmpTexts[i].raycastTarget = false;
        }

        Text[] legacyTexts = panelRoot.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < legacyTexts.Length; i++)
        {
            legacyTexts[i].raycastTarget = false;
        }
    }

    private static void EnsureVerticalAutoSize(GameObject target, float spacing = 8f)
    {
        if (target == null) return;

        VerticalLayoutGroup vlg = target.GetComponent<VerticalLayoutGroup>();
        if (vlg == null)
        {
            vlg = target.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
        }

        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter fitter = target.GetComponent<ContentSizeFitter>();
        if (fitter == null)
        {
            fitter = target.AddComponent<ContentSizeFitter>();
        }

        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private void UpdateToggleVisual()
    {
        if (toggleArrowIcon != null)
        {
            toggleArrowIcon.localRotation = Quaternion.Euler(0f, 0f, isOpen ? 180f : 0f);
            SetLabel(toggleLabelText, fallbackToggleText, "STATS");
        }
        else
        {
            string label = isOpen ? expandedToggleText : collapsedToggleText;
            SetLabel(toggleLabelText, fallbackToggleText, label);
        }
    }

    private void RebuildPanelLayout()
    {
        if (dropdownPanelRect == null && dropdownPanel != null)
        {
            dropdownPanelRect = dropdownPanel.GetComponent<RectTransform>();
        }

        if (dropdownPanelRect == null) return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(dropdownPanelRect);
    }

    private static void SetLabel(TMP_Text tmp, Text fallback, string value)
    {
        if (tmp != null) tmp.text = value;
        if (fallback != null) fallback.text = value;
    }

    #endregion

    #region Procedural UI Builder (Dipakai GameplayDebugHUD saat belum ada Canvas manual)

    /// <summary>
    /// Membangun tombol toggle & panel dropdown bergaya dark fantasy secara prosedural
    /// di kanan atas tepat di bawah Wave Progress Bar.
    /// </summary>
    public void BuildProceduralUI(
        PlayerStats stats,
        UpgradeManager upgrades,
        Sprite whiteSprite,
        Sprite circleSprite,
        Sprite arrowDownSprite,
        TMP_FontAsset safeTmpFont,
        Font fallbackBuiltinFont)
    {
        proceduralWhiteSprite = whiteSprite;
        proceduralTmpFont = safeTmpFont;
        proceduralFallbackFont = fallbackBuiltinFont;

        // === TOMBOL TOGGLE (STATS + Panah Bawah) ===
        GameObject toggleObj = CreatePanel("StatsToggleButton", transform, ToggleBgColor);
        RectTransform toggleRt = toggleObj.GetComponent<RectTransform>();
        toggleRt.anchorMin = new Vector2(1f, 1f);
        toggleRt.anchorMax = new Vector2(1f, 1f);
        toggleRt.pivot = new Vector2(1f, 1f);
        toggleRt.anchoredPosition = Vector2.zero;
        toggleRt.sizeDelta = new Vector2(198f, 48f);

        Outline toggleOutline = toggleObj.AddComponent<Outline>();
        toggleOutline.effectColor = GoldTrimColor;
        toggleOutline.effectDistance = new Vector2(2f, -2f);

        toggleButton = toggleObj.AddComponent<Button>();
        toggleButton.targetGraphic = toggleObj.GetComponent<Image>();
        ColorBlock cb = toggleButton.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.10f, 1.10f, 1.14f, 1f);
        cb.pressedColor = new Color(0.84f, 0.86f, 0.92f, 1f);
        toggleButton.colors = cb;

        HorizontalLayoutGroup toggleHlg = toggleObj.AddComponent<HorizontalLayoutGroup>();
        toggleHlg.padding = new RectOffset(18, 16, 4, 4);
        toggleHlg.spacing = 10f;
        toggleHlg.childAlignment = TextAnchor.MiddleCenter;
        toggleHlg.childControlWidth = true;
        toggleHlg.childControlHeight = true;
        toggleHlg.childForceExpandWidth = false;
        toggleHlg.childForceExpandHeight = false;

        CreateDualText(
            "ToggleLabel",
            toggleObj.transform,
            "STATS",
            24,
            FontStyle.Bold,
            HeaderGoldColor,
            TextAnchor.MiddleCenter,
            TextAlignmentOptions.Center,
            noWrap: true,
            out toggleLabelText,
            out fallbackToggleText
        );

        if (arrowDownSprite != null)
        {
            GameObject arrowObj = new GameObject("ArrowIcon");
            arrowObj.transform.SetParent(toggleObj.transform, false);
            Image arrowImg = arrowObj.AddComponent<Image>();
            arrowImg.sprite = arrowDownSprite;
            arrowImg.color = HeaderGoldColor;
            arrowImg.preserveAspect = true;
            arrowImg.raycastTarget = false;

            LayoutElement arrowLe = arrowObj.AddComponent<LayoutElement>();
            arrowLe.preferredWidth = 18f;
            arrowLe.preferredHeight = 14f;
            arrowLe.minWidth = 18f;
            arrowLe.minHeight = 14f;

            toggleArrowIcon = arrowImg.rectTransform;
        }

        // === PANEL DROPDOWN (Expandable dengan VerticalLayoutGroup + ContentSizeFitter) ===
        dropdownPanel = CreatePanel("StatsDropdownPanel", transform, PanelBgColor);
        dropdownPanelRect = dropdownPanel.GetComponent<RectTransform>();
        dropdownPanelRect.anchorMin = new Vector2(1f, 1f);
        dropdownPanelRect.anchorMax = new Vector2(1f, 1f);
        dropdownPanelRect.pivot = new Vector2(1f, 1f);
        dropdownPanelRect.anchoredPosition = new Vector2(0f, -56f);
        dropdownPanelRect.sizeDelta = new Vector2(440f, 0f);

        Outline panelOutline = dropdownPanel.AddComponent<Outline>();
        panelOutline.effectColor = GoldTrimColor;
        panelOutline.effectDistance = new Vector2(2f, -2f);

        VerticalLayoutGroup panelVlg = dropdownPanel.AddComponent<VerticalLayoutGroup>();
        panelVlg.padding = new RectOffset(18, 18, 16, 16);
        panelVlg.spacing = 8f;
        panelVlg.childControlWidth = true;
        panelVlg.childControlHeight = true;
        panelVlg.childForceExpandWidth = true;
        panelVlg.childForceExpandHeight = false;

        ContentSizeFitter panelFitter = dropdownPanel.AddComponent<ContentSizeFitter>();
        panelFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        panelFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 1. Bagian Statistik Pemain (5 baris)
        CreateStatRow(dropdownPanel.transform, "ATK", out atkValueText, out fallbackAtkValueText);
        CreateStatRow(dropdownPanel.transform, "ATK Speed", out atkSpeedValueText, out fallbackAtkSpeedValueText);
        CreateStatRow(dropdownPanel.transform, "ATK Penetration", out atkPenetrationValueText, out fallbackAtkPenValueText);
        CreateStatRow(dropdownPanel.transform, "Crit Chance", out critChanceValueText, out fallbackCritChanceValueText);
        CreateStatRow(dropdownPanel.transform, "Crit Damage", out critDamageValueText, out fallbackCritDamageValueText);

        // 2. Garis Pemisah & Header EPIC & LEGENDARY
        GameObject divider = CreatePanel("Divider", dropdownPanel.transform, new Color(0.84f, 0.69f, 0.30f, 0.45f));
        divider.GetComponent<Image>().raycastTarget = false;
        LayoutElement divLe = divider.AddComponent<LayoutElement>();
        divLe.preferredHeight = 2f;
        divLe.minHeight = 2f;

        GameObject headerObj = CreateDualText(
            "ExclusiveHeader",
            dropdownPanel.transform,
            "EPIC & LEGENDARY",
            20,
            FontStyle.Bold,
            HeaderGoldColor,
            TextAnchor.MiddleLeft,
            TextAlignmentOptions.MidlineLeft,
            noWrap: true,
            out _,
            out _
        );
        LayoutElement headerLe = headerObj.AddComponent<LayoutElement>();
        headerLe.preferredHeight = 28f;

        // 3. Teks Daftar Kartu Epic & Legendary (Hanya Nama & Efek, auto-wrap & tanpa maxHeight)
        CreateDualText(
            "ExclusiveBuffsText",
            dropdownPanel.transform,
            "- Belum ada -",
            20,
            FontStyle.Normal,
            ExclusiveBodyColor,
            TextAnchor.UpperLeft,
            TextAlignmentOptions.TopLeft,
            noWrap: false,
            out exclusiveBuffsText,
            out fallbackExclusiveBuffsText
        );

        if (exclusiveBuffsText != null)
        {
            exclusiveBuffsText.lineSpacing = 8f;
        }
        else if (fallbackExclusiveBuffsText != null)
        {
            fallbackExclusiveBuffsText.lineSpacing = 1.2f;
        }

        ConfigureLayoutAndTextSettings();
        InitializeReferences(stats, upgrades);
        SetOpen(startOpen);
    }

    private void CreateStatRow(
        Transform parent,
        string statLabel,
        out TMP_Text valueTmp,
        out Text valueFallback)
    {
        GameObject row = new GameObject($"StatRow_{statLabel}");
        row.transform.SetParent(parent, false);

        LayoutElement rowLe = row.AddComponent<LayoutElement>();
        rowLe.preferredHeight = 32f;
        rowLe.minHeight = 32f;

        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        GameObject labelObj = CreateDualText(
            "Label",
            row.transform,
            statLabel,
            22,
            FontStyle.Bold,
            StatLabelColor,
            TextAnchor.MiddleLeft,
            TextAlignmentOptions.MidlineLeft,
            noWrap: true,
            out _,
            out _
        );
        LayoutElement labelLe = labelObj.AddComponent<LayoutElement>();
        labelLe.flexibleWidth = 1f;

        GameObject valObj = CreateDualText(
            "Value",
            row.transform,
            "0",
            23,
            FontStyle.Bold,
            StatValueColor,
            TextAnchor.MiddleRight,
            TextAlignmentOptions.MidlineRight,
            noWrap: true,
            out valueTmp,
            out valueFallback
        );
        LayoutElement valLe = valObj.AddComponent<LayoutElement>();
        valLe.minWidth = 88f;
    }

    private GameObject CreatePanel(string objectName, Transform parent, Color color)
    {
        GameObject obj = new GameObject(objectName);
        obj.transform.SetParent(parent, false);
        Image img = obj.AddComponent<Image>();
        img.sprite = proceduralWhiteSprite;
        img.color = color;
        return obj;
    }

    private GameObject CreateDualText(
        string objectName,
        Transform parent,
        string content,
        int fontSize,
        FontStyle legacyFontStyle,
        Color color,
        TextAnchor legacyAlignment,
        TextAlignmentOptions tmpAlignment,
        bool noWrap,
        out TMP_Text tmpText,
        out Text legacyText)
    {
        GameObject obj = new GameObject(objectName);
        obj.transform.SetParent(parent, false);

        if (proceduralTmpFont != null)
        {
            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.font = proceduralTmpFont;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = legacyFontStyle == FontStyle.Bold
                ? FontStyles.Bold
                : (legacyFontStyle == FontStyle.Italic ? FontStyles.Italic : FontStyles.Normal);
            tmp.color = color;
            tmp.alignment = tmpAlignment;
            tmp.richText = true;
            tmp.textWrappingMode = noWrap ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;

            tmpText = tmp;
            legacyText = null;
            return obj;
        }

        Text txt = obj.AddComponent<Text>();
        txt.font = proceduralFallbackFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = legacyFontStyle;
        txt.color = color;
        txt.alignment = legacyAlignment;
        txt.supportRichText = true;
        txt.horizontalOverflow = noWrap ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        Outline outline = obj.AddComponent<Outline>();
        outline.effectColor = new Color(0.02f, 0.03f, 0.06f, 0.90f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        tmpText = null;
        legacyText = txt;
        return obj;
    }

    #endregion
}
