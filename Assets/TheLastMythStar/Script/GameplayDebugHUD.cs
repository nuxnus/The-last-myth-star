using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public enum WaveProgressDisplayMode
{
    /// <summary>Progres keseluruhan stage: (currentWave - 1 + waveClearRatio) / totalWaves.</summary>
    OverallStage = 0,

    /// <summary>Progres musuh yang dikalahkan pada wave aktif: enemiesKilledInWave / totalEnemiesInWave.</summary>
    CurrentWaveEnemies = 1
}

/// <summary>
/// HUD Gameplay utama berbasis uGUI Canvas (Portrait 1080x1920, gaya dark fantasy):
/// - Wave Progress Bar horizontal dengan teks WAVE X / 15 di tengah & transisi lerp halus
/// - Panel Dropdown statistik & kartu Epic/Legendary di kanan atas bawah Wave Bar (StatsDropdownUI)
/// - Wall HP Bar berkontras tinggi dengan damage-drain trail dan warna adaptif
/// - Bottom Skill Bar dengan icon berbingkai dan radial 360 cooldown sweep
/// - Modal pemilihan Active Skill, kartu Upgrade, serta layar Victory/Game Over.
/// </summary>
public class GameplayDebugHUD : MonoBehaviour
{
    private class SkillButtonView
    {
        public GameObject root;
        public Button button;
        public Image readyGlow;
        public Image iconImage;
        public Image cooldownSweep;
        public Image activeRing;
        public Text centerStatusText;
        public Text nameText;
        public Text hotkeyText;
    }

    [Header("References")]
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private WallHealth wallHealth;
    [SerializeField] private SkillManager skillManager;
    [SerializeField] private UpgradeManager upgradeManager;

    [Header("Wave Progress Bar")]
    [Tooltip("OverallStage = (wave-1 + clearRatio)/totalWaves; CurrentWaveEnemies = killed/totalEnemiesInWave.")]
    [SerializeField] private WaveProgressDisplayMode waveProgressMode = WaveProgressDisplayMode.OverallStage;
    [SerializeField, Min(0.5f)] private float waveBarLerpSpeed = 6f;
    [SerializeField] private Color waveBarBackgroundColor = new Color(0.059f, 0.078f, 0.125f, 1f); // #0F1420
    [SerializeField] private Color waveBarFillColor = new Color(0.961f, 0.773f, 0.259f, 1f);       // #F5C542

    [Header("Optional Custom Canvas Overrides")]
    [Tooltip("Opsional: assign Image Fill dari Canvas buatan sendiri jika tidak ingin memakai bar prosedural.")]
    [SerializeField] private Image externalWaveProgressFill;
    [Tooltip("Opsional: assign TextMeshProUGUI di tengah Wave Bar dari Canvas buatan sendiri.")]
    [SerializeField] private TMP_Text externalWaveProgressText;
    [Tooltip("Opsional: assign StatsDropdownUI dari Canvas buatan sendiri.")]
    [SerializeField] private StatsDropdownUI externalStatsDropdown;

    private static Font cachedFont;
    private static TMP_FontAsset cachedSafeTmpFont;
    private static Sprite cachedWhiteSprite;
    private static Sprite cachedCircleSprite;
    private static Sprite cachedRingSprite;
    private static Sprite cachedDownArrowSprite;

    private Canvas hudCanvas;

    // Top HUD — Wave Progress Bar, Enemy Counter Pill, & Stats Dropdown
    private GameObject topHudSubRow;
    private Image waveProgressFill;
    private TMP_Text waveProgressTmpText;
    private Text waveProgressFallbackText;
    private Text enemyCountText;
    private GameObject realityMarbleBadge;
    private StatsDropdownUI statsDropdownUI;
    private float displayedWaveProgress;
    private int lastDisplayedWave = -1;
    private int lastDisplayedTotalWaves = -1;
    private int lastDisplayedEnemyCount = -1;

    // Bottom Dock & Wall HP Bar
    private GameObject bottomDock;
    private Image wallHpFill;
    private Image wallHpDrainFill;
    private Image wallHpFrame;
    private Text wallHpText;
    private float displayedDrainNormalized = 1f;

    // Bottom Skill Buttons
    private SkillButtonView activeSkillBtn;
    private SkillButtonView ultimateSkillBtn;

    // Modal Overlays
    private GameObject skillSelectOverlay;
    private Transform skillSelectListRoot;
    private bool skillSelectBuilt;

    private GameObject upgradeOverlay;
    private Transform upgradeListRoot;
    private int lastUpgradePresentationId = -1;

    private GameObject endScreenOverlay;
    private Text endTitleText;
    private Text endSubtitleText;

    private void Awake()
    {
        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();
        if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
        if (wallHealth == null) wallHealth = FindFirstObjectByType<WallHealth>();
        if (skillManager == null) skillManager = FindFirstObjectByType<SkillManager>();
        if (upgradeManager == null) upgradeManager = FindFirstObjectByType<UpgradeManager>();

        EnsureEventSystem();
        BuildCanvasUI();
    }

    private void Update()
    {
        UpdateTopBar();
        UpdateWallHealthBar();
        UpdateModalVisibility();
        UpdateSkillButtons();
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esObj.AddComponent<InputSystemUIInputModule>();
#else
        esObj.AddComponent<StandaloneInputModule>();
#endif
    }

    #region UI Construction

    private void BuildCanvasUI()
    {
        GameObject canvasObj = new GameObject("GameplayHUDCanvas");
        canvasObj.transform.SetParent(transform, false);

        hudCanvas = canvasObj.AddComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 60;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        BuildTopStatusBar(canvasObj.transform);
        BuildBottomDock(canvasObj.transform);
        BuildSkillSelectionOverlay(canvasObj.transform);
        BuildUpgradeSelectionOverlay(canvasObj.transform);
        BuildEndScreenOverlay(canvasObj.transform);
    }

    private void BuildTopStatusBar(Transform parent)
    {
        TMP_FontAsset safeTmpFont = GetSafeTMPFont();

        // === 1. WAVE PROGRESS BAR HORIZONTAL (ATAS LAYAR) ===
        if (externalWaveProgressFill != null || externalWaveProgressText != null)
        {
            waveProgressFill = externalWaveProgressFill;
            waveProgressTmpText = externalWaveProgressText;
            if (waveProgressTmpText != null)
            {
                waveProgressTmpText.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }
        else
        {
            GameObject waveFrameObj = CreatePanel("WaveProgressBarFrame", parent, new Color(0.10f, 0.13f, 0.20f, 0.96f));
            RectTransform frameRt = waveFrameObj.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0f, 1f);
            frameRt.anchorMax = new Vector2(1f, 1f);
            frameRt.pivot = new Vector2(0.5f, 1f);
            frameRt.anchoredPosition = new Vector2(0f, -18f);
            frameRt.sizeDelta = new Vector2(-56f, 56f);

            Outline frameOutline = waveFrameObj.AddComponent<Outline>();
            frameOutline.effectColor = new Color(0.84f, 0.69f, 0.30f, 0.92f);
            frameOutline.effectDistance = new Vector2(2.5f, -2.5f);

            // Track gelap kontras (#0F1420)
            GameObject trackObj = CreatePanel("WaveProgressTrack", waveFrameObj.transform, waveBarBackgroundColor);
            StretchFull(trackObj.GetComponent<RectTransform>(), 4f);

            // Horizontal Filled Bar
            GameObject fillObj = new GameObject("WaveProgressFill");
            fillObj.transform.SetParent(trackObj.transform, false);
            waveProgressFill = fillObj.AddComponent<Image>();
            waveProgressFill.sprite = GetWhiteSprite();
            waveProgressFill.type = Image.Type.Filled;
            waveProgressFill.fillMethod = Image.FillMethod.Horizontal;
            waveProgressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            waveProgressFill.fillAmount = 0f;
            waveProgressFill.color = waveBarFillColor;
            waveProgressFill.raycastTarget = false;
            StretchFull(waveProgressFill.rectTransform, 0f);

            // Sorotan glossy tipis di bagian atas bar
            GameObject glossObj = CreatePanel("WaveBarGloss", trackObj.transform, new Color(1f, 1f, 1f, 0.16f));
            glossObj.GetComponent<Image>().raycastTarget = false;
            RectTransform glossRt = glossObj.GetComponent<RectTransform>();
            glossRt.anchorMin = new Vector2(0f, 0.54f);
            glossRt.anchorMax = new Vector2(1f, 1f);
            glossRt.offsetMin = Vector2.zero;
            glossRt.offsetMax = Vector2.zero;

            // Teks WAVE X / 15 tepat di tengah-tengah bar (TextMeshPro bila tersedia)
            if (safeTmpFont != null)
            {
                GameObject labelObj = new GameObject("WaveProgressText");
                labelObj.transform.SetParent(waveFrameObj.transform, false);
                TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
                tmp.font = safeTmpFont;
                tmp.text = "WAVE 1 / 15";
                tmp.fontSize = 30f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = new Color(0.99f, 0.98f, 0.94f, 1f);
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.outlineWidth = 0.22f;
                tmp.outlineColor = new Color32(10, 14, 24, 245);
                tmp.raycastTarget = false;
                StretchFull(tmp.rectTransform, 0f);
                waveProgressTmpText = tmp;
            }
            else
            {
                waveProgressFallbackText = CreateText(
                    "WaveProgressText",
                    waveFrameObj.transform,
                    "WAVE 1 / 15",
                    30,
                    FontStyle.Bold,
                    new Color(0.99f, 0.98f, 0.94f, 1f),
                    TextAnchor.MiddleCenter
                );
                waveProgressFallbackText.horizontalOverflow = HorizontalWrapMode.Overflow;
                StretchFull(waveProgressFallbackText.rectTransform, 0f);
            }
        }

        // === 2. BARIS BAWAH WAVE BAR: BADGE MUSUH (KIRI) & STATS DROPDOWN (KANAN) ===
        topHudSubRow = new GameObject("TopHudSubRow");
        topHudSubRow.transform.SetParent(parent, false);
        RectTransform subRt = topHudSubRow.AddComponent<RectTransform>();
        subRt.anchorMin = new Vector2(0f, 1f);
        subRt.anchorMax = new Vector2(1f, 1f);
        subRt.pivot = new Vector2(0.5f, 1f);
        subRt.anchoredPosition = new Vector2(0f, -84f);
        subRt.sizeDelta = new Vector2(-56f, 48f);

        // Badge ringkas jumlah musuh di kiri atas (di bawah Wave Bar)
        GameObject enemyBadge = CreatePanel("EnemyCountBadge", topHudSubRow.transform, new Color(0.059f, 0.078f, 0.125f, 0.90f));
        enemyBadge.GetComponent<Image>().raycastTarget = false;
        RectTransform enemyBadgeRt = enemyBadge.GetComponent<RectTransform>();
        enemyBadgeRt.anchorMin = new Vector2(0f, 1f);
        enemyBadgeRt.anchorMax = new Vector2(0f, 1f);
        enemyBadgeRt.pivot = new Vector2(0f, 1f);
        enemyBadgeRt.anchoredPosition = Vector2.zero;
        enemyBadgeRt.sizeDelta = new Vector2(210f, 48f);

        Outline enemyOutline = enemyBadge.AddComponent<Outline>();
        enemyOutline.effectColor = new Color(0.84f, 0.69f, 0.30f, 0.65f);
        enemyOutline.effectDistance = new Vector2(1.5f, -1.5f);

        enemyCountText = CreateText(
            "EnemyCountText",
            enemyBadge.transform,
            "MUSUH: 0",
            24,
            FontStyle.Bold,
            new Color(0.96f, 0.54f, 0.46f, 1f),
            TextAnchor.MiddleCenter
        );
        StretchFull(enemyCountText.rectTransform, 0f);

        // Indikator ringkas saat Ultimate Reality Marble aktif (muncul di samping badge musuh)
        realityMarbleBadge = CreatePanel("RealityMarbleBadge", topHudSubRow.transform, new Color(0.24f, 0.12f, 0.34f, 0.92f));
        realityMarbleBadge.GetComponent<Image>().raycastTarget = false;
        RectTransform rmRt = realityMarbleBadge.GetComponent<RectTransform>();
        rmRt.anchorMin = new Vector2(0f, 1f);
        rmRt.anchorMax = new Vector2(0f, 1f);
        rmRt.pivot = new Vector2(0f, 1f);
        rmRt.anchoredPosition = new Vector2(222f, 0f);
        rmRt.sizeDelta = new Vector2(246f, 48f);

        Outline rmOutline = realityMarbleBadge.AddComponent<Outline>();
        rmOutline.effectColor = new Color(0.96f, 0.77f, 0.26f, 0.92f);
        rmOutline.effectDistance = new Vector2(1.5f, -1.5f);

        Text rmText = CreateText(
            "RealityMarbleLabel",
            realityMarbleBadge.transform,
            "REALITY MARBLE",
            21,
            FontStyle.Bold,
            new Color(1f, 0.88f, 0.40f, 1f),
            TextAnchor.MiddleCenter
        );
        StretchFull(rmText.rectTransform, 0f);
        realityMarbleBadge.SetActive(false);

        // Panel Dropdown Statistik & Kartu Epic/Legendary di kanan atas (tepat di bawah Wave Bar)
        if (externalStatsDropdown != null)
        {
            statsDropdownUI = externalStatsDropdown;
            statsDropdownUI.InitializeReferences(playerStats, upgradeManager);
        }
        else
        {
            GameObject dropdownRoot = new GameObject("StatsDropdownUI");
            dropdownRoot.transform.SetParent(topHudSubRow.transform, false);
            RectTransform dropRt = dropdownRoot.AddComponent<RectTransform>();
            dropRt.anchorMin = new Vector2(1f, 1f);
            dropRt.anchorMax = new Vector2(1f, 1f);
            dropRt.pivot = new Vector2(1f, 1f);
            dropRt.anchoredPosition = Vector2.zero;
            dropRt.sizeDelta = new Vector2(400f, 48f);

            statsDropdownUI = dropdownRoot.AddComponent<StatsDropdownUI>();
            statsDropdownUI.BuildProceduralUI(
                playerStats,
                upgradeManager,
                GetWhiteSprite(),
                GetCircleSprite(),
                GetDownArrowSprite(),
                safeTmpFont,
                GetBuiltinFont()
            );
        }
    }

    private void BuildBottomDock(Transform parent)
    {
        bottomDock = CreatePanel("BottomHUDDock", parent, new Color(0.05f, 0.06f, 0.11f, 0.90f));
        RectTransform dockRt = bottomDock.GetComponent<RectTransform>();
        dockRt.anchorMin = new Vector2(0f, 0f);
        dockRt.anchorMax = new Vector2(1f, 0f);
        dockRt.pivot = new Vector2(0.5f, 0f);
        dockRt.anchoredPosition = Vector2.zero;
        dockRt.sizeDelta = new Vector2(0f, 296f);

        // Gold ornamental divider line at top of bottom dock
        GameObject topLine = CreatePanel("DockTopTrim", bottomDock.transform, new Color(0.82f, 0.66f, 0.30f, 0.85f));
        RectTransform trimRt = topLine.GetComponent<RectTransform>();
        trimRt.anchorMin = new Vector2(0f, 1f);
        trimRt.anchorMax = new Vector2(1f, 1f);
        trimRt.pivot = new Vector2(0.5f, 1f);
        trimRt.sizeDelta = new Vector2(0f, 4f);

        // === HIGH-CONTRAST WALL HP BAR ===
        GameObject hpFrameObj = CreatePanel("WallHpFrame", bottomDock.transform, new Color(0.14f, 0.16f, 0.22f, 1f));
        wallHpFrame = hpFrameObj.GetComponent<Image>();
        RectTransform hpFrameRt = hpFrameObj.GetComponent<RectTransform>();
        hpFrameRt.anchorMin = new Vector2(0.5f, 1f);
        hpFrameRt.anchorMax = new Vector2(0.5f, 1f);
        hpFrameRt.pivot = new Vector2(0.5f, 1f);
        hpFrameRt.anchoredPosition = new Vector2(0f, -14f);
        hpFrameRt.sizeDelta = new Vector2(960f, 44f);

        Outline frameOutline = hpFrameObj.AddComponent<Outline>();
        frameOutline.effectColor = new Color(0.86f, 0.72f, 0.36f, 0.92f);
        frameOutline.effectDistance = new Vector2(2.5f, -2.5f);

        // Dark recessed bar track
        GameObject hpTrack = CreatePanel("WallHpTrack", hpFrameObj.transform, new Color(0.06f, 0.07f, 0.11f, 1f));
        StretchFull(hpTrack.GetComponent<RectTransform>(), 4f);

        // Delayed white-amber damage drain bar
        GameObject drainObj = new GameObject("WallHpDrain");
        drainObj.transform.SetParent(hpTrack.transform, false);
        wallHpDrainFill = drainObj.AddComponent<Image>();
        wallHpDrainFill.sprite = GetWhiteSprite();
        wallHpDrainFill.type = Image.Type.Filled;
        wallHpDrainFill.fillMethod = Image.FillMethod.Horizontal;
        wallHpDrainFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        wallHpDrainFill.fillAmount = 1f;
        wallHpDrainFill.color = new Color(1f, 0.90f, 0.60f, 0.85f);
        StretchFull(wallHpDrainFill.rectTransform, 0f);

        // Main vibrant HP fill
        GameObject fillObj = new GameObject("WallHpFill");
        fillObj.transform.SetParent(hpTrack.transform, false);
        wallHpFill = fillObj.AddComponent<Image>();
        wallHpFill.sprite = GetWhiteSprite();
        wallHpFill.type = Image.Type.Filled;
        wallHpFill.fillMethod = Image.FillMethod.Horizontal;
        wallHpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        wallHpFill.fillAmount = 1f;
        wallHpFill.color = new Color(0.18f, 0.82f, 0.44f, 1f);
        StretchFull(wallHpFill.rectTransform, 0f);

        // Subtle top glossy highlight stripe on HP bar
        GameObject gloss = CreatePanel("HpGloss", hpTrack.transform, new Color(1f, 1f, 1f, 0.18f));
        RectTransform glossRt = gloss.GetComponent<RectTransform>();
        glossRt.anchorMin = new Vector2(0f, 0.55f);
        glossRt.anchorMax = new Vector2(1f, 1f);
        glossRt.offsetMin = Vector2.zero;
        glossRt.offsetMax = Vector2.zero;

        // High-contrast HP label
        wallHpText = CreateText("WallHpText", hpFrameObj.transform, "WALL HP  500 / 500", 26, FontStyle.Bold,
            Color.white, TextAnchor.MiddleCenter);
        StretchFull(wallHpText.rectTransform, 0f);

        // === BOTTOM SKILL BUTTONS (MOBILE-FRIENDLY FRAMED ICONS + RADIAL COOLDOWN SWEEP) ===
        GameObject skillRow = new GameObject("SkillButtonRow");
        skillRow.transform.SetParent(bottomDock.transform, false);
        RectTransform rowRt = skillRow.AddComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 0f);
        rowRt.anchorMax = new Vector2(0.5f, 0f);
        rowRt.pivot = new Vector2(0.5f, 0f);
        rowRt.anchoredPosition = new Vector2(0f, 12f);
        rowRt.sizeDelta = new Vector2(760f, 218f);

        HorizontalLayoutGroup hlg = skillRow.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 120f;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        activeSkillBtn = CreateSkillButton("ActiveSkillButton", skillRow.transform, "Q",
            new Color(0.35f, 0.82f, 1f, 1f),
            () => skillManager?.TryCastActiveSkill());

        ultimateSkillBtn = CreateSkillButton("UltimateSkillButton", skillRow.transform, "E",
            new Color(0.95f, 0.72f, 1f, 1f),
            () => skillManager?.TryCastUltimate());
    }

    private SkillButtonView CreateSkillButton(
        string objectName,
        Transform parent,
        string hotkeyLabel,
        Color accentColor,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject root = new GameObject(objectName);
        root.transform.SetParent(parent, false);
        RectTransform rootRt = root.AddComponent<RectTransform>();
        rootRt.sizeDelta = new Vector2(215f, 212f);

        // Touch button target container (174x174 mobile-friendly framed icon area)
        GameObject btnObj = new GameObject("IconButton");
        btnObj.transform.SetParent(root.transform, false);
        RectTransform btnRt = btnObj.AddComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 1f);
        btnRt.anchorMax = new Vector2(0.5f, 1f);
        btnRt.pivot = new Vector2(0.5f, 1f);
        btnRt.anchoredPosition = new Vector2(0f, 0f);
        btnRt.sizeDelta = new Vector2(174f, 174f);

        // Ready subtle outer glow ring behind icon
        GameObject glowObj = new GameObject("ReadyGlow");
        glowObj.transform.SetParent(btnObj.transform, false);
        Image readyGlow = glowObj.AddComponent<Image>();
        readyGlow.sprite = GetCircleSprite();
        readyGlow.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.35f);
        readyGlow.raycastTarget = false;
        RectTransform glowRt = readyGlow.rectTransform;
        glowRt.anchorMin = Vector2.zero;
        glowRt.anchorMax = Vector2.one;
        glowRt.offsetMin = new Vector2(-12f, -12f);
        glowRt.offsetMax = new Vector2(12f, 12f);

        // Framed skill icon image (from SkillDataSO.icon / Skill Icon.png)
        Image iconImg = btnObj.AddComponent<Image>();
        iconImg.sprite = GetCircleSprite();
        iconImg.preserveAspect = true;
        iconImg.color = Color.white;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = iconImg;
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
        colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        colors.disabledColor = new Color(0.72f, 0.72f, 0.76f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        // Radial 360 Cooldown Sweep overlay
        GameObject sweepObj = new GameObject("RadialCooldownSweep");
        sweepObj.transform.SetParent(btnObj.transform, false);
        Image sweepImg = sweepObj.AddComponent<Image>();
        sweepImg.sprite = GetCircleSprite();
        sweepImg.type = Image.Type.Filled;
        sweepImg.fillMethod = Image.FillMethod.Radial360;
        sweepImg.fillOrigin = (int)Image.Origin360.Top;
        sweepImg.fillClockwise = false;
        sweepImg.fillAmount = 0f;
        sweepImg.color = new Color(0.03f, 0.04f, 0.08f, 0.78f);
        sweepImg.raycastTarget = false;
        StretchFull(sweepImg.rectTransform, 14f);

        // Active-state glowing halo ring
        GameObject activeRingObj = new GameObject("ActiveRing");
        activeRingObj.transform.SetParent(btnObj.transform, false);
        Image activeRing = activeRingObj.AddComponent<Image>();
        activeRing.sprite = GetRingSprite();
        activeRing.color = new Color(1f, 0.85f, 0.28f, 0f);
        activeRing.raycastTarget = false;
        RectTransform activeRingRt = activeRing.rectTransform;
        activeRingRt.anchorMin = Vector2.zero;
        activeRingRt.anchorMax = Vector2.one;
        activeRingRt.offsetMin = new Vector2(-8f, -8f);
        activeRingRt.offsetMax = new Vector2(8f, 8f);

        // Center cooldown countdown / active status text
        Text centerText = CreateText("CenterStatus", btnObj.transform, "", 42, FontStyle.Bold,
            Color.white, TextAnchor.MiddleCenter);
        StretchFull(centerText.rectTransform, 6f);

        // Corner keybind pill ([Q] / [E])
        GameObject badgeObj = CreatePanel("HotkeyBadge", btnObj.transform, new Color(0.08f, 0.10f, 0.16f, 0.92f));
        RectTransform badgeRt = badgeObj.GetComponent<RectTransform>();
        badgeRt.anchorMin = new Vector2(1f, 1f);
        badgeRt.anchorMax = new Vector2(1f, 1f);
        badgeRt.pivot = new Vector2(1f, 1f);
        badgeRt.anchoredPosition = new Vector2(6f, 6f);
        badgeRt.sizeDelta = new Vector2(46f, 40f);
        Outline badgeOutline = badgeObj.AddComponent<Outline>();
        badgeOutline.effectColor = new Color(0.86f, 0.72f, 0.34f, 0.9f);
        badgeOutline.effectDistance = new Vector2(1.5f, -1.5f);

        Text hotkeyText = CreateText("HotkeyText", badgeObj.transform, hotkeyLabel, 24, FontStyle.Bold,
            new Color(1f, 0.94f, 0.72f, 1f), TextAnchor.MiddleCenter);
        StretchFull(hotkeyText.rectTransform, 0f);

        // Skill name plate below the framed icon
        Text nameText = CreateText("SkillName", root.transform, "Skill", 24, FontStyle.Bold,
            new Color(0.95f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter);
        RectTransform nameRt = nameText.rectTransform;
        nameRt.anchorMin = new Vector2(0f, 0f);
        nameRt.anchorMax = new Vector2(1f, 0f);
        nameRt.pivot = new Vector2(0.5f, 0f);
        nameRt.anchoredPosition = new Vector2(0f, 2f);
        nameRt.sizeDelta = new Vector2(36f, 38f);

        return new SkillButtonView
        {
            root = root,
            button = btn,
            readyGlow = readyGlow,
            iconImage = iconImg,
            cooldownSweep = sweepImg,
            activeRing = activeRing,
            centerStatusText = centerText,
            nameText = nameText,
            hotkeyText = hotkeyText
        };
    }

    private void BuildSkillSelectionOverlay(Transform parent)
    {
        skillSelectOverlay = CreateModalBackdrop("SkillSelectOverlay", parent);

        GameObject box = CreateModalCard("SkillSelectPanel", skillSelectOverlay.transform, 940f, 820f);
        Text title = CreateText("Title", box.transform, "PILIH 1 ACTIVE SKILL", 42, FontStyle.Bold,
            new Color(1f, 0.88f, 0.48f, 1f), TextAnchor.MiddleCenter);
        RectTransform titleRt = title.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -28f);
        titleRt.sizeDelta = new Vector2(-40f, 64f);

        Text subtitle = CreateText("Subtitle", box.transform, "Pilih skill utama untuk mempertahankan tembok", 25,
            FontStyle.Normal, new Color(0.78f, 0.84f, 0.94f, 0.95f), TextAnchor.MiddleCenter);
        RectTransform subRt = subtitle.rectTransform;
        subRt.anchorMin = new Vector2(0f, 1f);
        subRt.anchorMax = new Vector2(1f, 1f);
        subRt.pivot = new Vector2(0.5f, 1f);
        subRt.anchoredPosition = new Vector2(0f, -92f);
        subRt.sizeDelta = new Vector2(-40f, 40f);

        GameObject listObj = new GameObject("SkillList");
        listObj.transform.SetParent(box.transform, false);
        RectTransform listRt = listObj.AddComponent<RectTransform>();
        listRt.anchorMin = new Vector2(0f, 0f);
        listRt.anchorMax = new Vector2(1f, 1f);
        listRt.offsetMin = new Vector2(36f, 36f);
        listRt.offsetMax = new Vector2(-36f, -152f);

        VerticalLayoutGroup vlg = listObj.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 24f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        skillSelectListRoot = listObj.transform;
        skillSelectOverlay.SetActive(false);
    }

    private void BuildUpgradeSelectionOverlay(Transform parent)
    {
        upgradeOverlay = CreateModalBackdrop("UpgradeSelectOverlay", parent);

        GameObject box = CreateModalCard("UpgradePanel", upgradeOverlay.transform, 950f, 840f);
        Text title = CreateText("Title", box.transform, "WAVE SELESAI! PILIH UPGRADE", 40, FontStyle.Bold,
            new Color(1f, 0.88f, 0.45f, 1f), TextAnchor.MiddleCenter);
        RectTransform titleRt = title.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -26f);
        titleRt.sizeDelta = new Vector2(-40f, 60f);

        Text subtitle = CreateText("Subtitle", box.transform, "Ketuk kartu atau tekan tombol [1] / [2] / [3]", 24,
            FontStyle.Normal, new Color(0.78f, 0.84f, 0.94f, 0.95f), TextAnchor.MiddleCenter);
        RectTransform subRt = subtitle.rectTransform;
        subRt.anchorMin = new Vector2(0f, 1f);
        subRt.anchorMax = new Vector2(1f, 1f);
        subRt.pivot = new Vector2(0.5f, 1f);
        subRt.anchoredPosition = new Vector2(0f, -86f);
        subRt.sizeDelta = new Vector2(-40f, 38f);

        GameObject listObj = new GameObject("UpgradeList");
        listObj.transform.SetParent(box.transform, false);
        RectTransform listRt = listObj.AddComponent<RectTransform>();
        listRt.anchorMin = new Vector2(0f, 0f);
        listRt.anchorMax = new Vector2(1f, 1f);
        listRt.offsetMin = new Vector2(36f, 36f);
        listRt.offsetMax = new Vector2(-36f, -142f);

        VerticalLayoutGroup vlg = listObj.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 22f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        upgradeListRoot = listObj.transform;
        upgradeOverlay.SetActive(false);
    }

    private void BuildEndScreenOverlay(Transform parent)
    {
        endScreenOverlay = CreateModalBackdrop("EndScreenOverlay", parent);

        GameObject box = CreateModalCard("EndScreenPanel", endScreenOverlay.transform, 820f, 440f);
        endTitleText = CreateText("EndTitle", box.transform, "VICTORY!", 48, FontStyle.Bold,
            new Color(1f, 0.86f, 0.35f, 1f), TextAnchor.MiddleCenter);
        RectTransform tRt = endTitleText.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.pivot = new Vector2(0.5f, 1f);
        tRt.anchoredPosition = new Vector2(0f, -44f);
        tRt.sizeDelta = new Vector2(-40f, 80f);

        endSubtitleText = CreateText("EndSubtitle", box.transform, "Wave Tercapai: 1 / 15", 30, FontStyle.Bold,
            Color.white, TextAnchor.MiddleCenter);
        RectTransform sRt = endSubtitleText.rectTransform;
        sRt.anchorMin = new Vector2(0f, 0.5f);
        sRt.anchorMax = new Vector2(1f, 0.5f);
        sRt.pivot = new Vector2(0.5f, 0.5f);
        sRt.anchoredPosition = new Vector2(0f, 16f);
        sRt.sizeDelta = new Vector2(-40f, 60f);

        GameObject btnObj = CreatePanel("ReplayButton", box.transform, new Color(0.20f, 0.54f, 0.34f, 1f));
        RectTransform bRt = btnObj.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0f);
        bRt.anchorMax = new Vector2(0.5f, 0f);
        bRt.pivot = new Vector2(0.5f, 0f);
        bRt.anchoredPosition = new Vector2(0f, 48f);
        bRt.sizeDelta = new Vector2(460f, 92f);

        Outline btnOutline = btnObj.AddComponent<Outline>();
        btnOutline.effectColor = new Color(0.95f, 0.84f, 0.42f, 0.9f);
        btnOutline.effectDistance = new Vector2(2f, -2f);

        Button replayBtn = btnObj.AddComponent<Button>();
        replayBtn.onClick.AddListener(() =>
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        });

        Text replayLabel = CreateText("ReplayLabel", btnObj.transform, "MAIN LAGI", 34, FontStyle.Bold,
            Color.white, TextAnchor.MiddleCenter);
        StretchFull(replayLabel.rectTransform, 0f);

        endScreenOverlay.SetActive(false);
    }

    #endregion

    #region Live HUD Updates

    private void UpdateTopBar()
    {
        if (waveManager != null)
        {
            int currentWave = Mathf.Max(1, waveManager.CurrentWaveNumber);
            int totalWaves = waveManager.TotalWaves;

            if (currentWave != lastDisplayedWave || totalWaves != lastDisplayedTotalWaves)
            {
                lastDisplayedWave = currentWave;
                lastDisplayedTotalWaves = totalWaves;
                string waveLabel = $"WAVE {currentWave} / {totalWaves}";

                if (waveProgressTmpText != null) waveProgressTmpText.text = waveLabel;
                if (waveProgressFallbackText != null) waveProgressFallbackText.text = waveLabel;
            }

            // Transisi lerp halus untuk Wave Progress Bar horizontal
            float targetProgress = waveProgressMode == WaveProgressDisplayMode.CurrentWaveEnemies
                ? waveManager.CurrentWaveClearProgress
                : waveManager.OverallWaveProgress;

            displayedWaveProgress = Mathf.Lerp(
                displayedWaveProgress,
                targetProgress,
                Time.unscaledDeltaTime * waveBarLerpSpeed
            );

            if (Mathf.Abs(displayedWaveProgress - targetProgress) < 0.001f)
            {
                displayedWaveProgress = targetProgress;
            }

            if (waveProgressFill != null)
            {
                waveProgressFill.fillAmount = Mathf.Clamp01(displayedWaveProgress);
            }

            int aliveEnemies = waveManager.AliveEnemyCount;
            if (enemyCountText != null && aliveEnemies != lastDisplayedEnemyCount)
            {
                lastDisplayedEnemyCount = aliveEnemies;
                enemyCountText.text = $"MUSUH: {aliveEnemies}";
            }
        }

        if (realityMarbleBadge != null)
        {
            bool ultActive = skillManager != null &&
                             skillManager.UltimateSkill != null &&
                             skillManager.UltimateSkill.IsActive;
            if (realityMarbleBadge.activeSelf != ultActive)
            {
                realityMarbleBadge.SetActive(ultActive);
            }
        }
    }

    private void UpdateWallHealthBar()
    {
        if (wallHealth == null) return;

        float ratio = Mathf.Clamp01(wallHealth.HealthNormalized);
        wallHpFill.fillAmount = ratio;

        if (displayedDrainNormalized > ratio)
        {
            displayedDrainNormalized = Mathf.MoveTowards(displayedDrainNormalized, ratio, Time.unscaledDeltaTime * 0.45f);
        }
        else
        {
            displayedDrainNormalized = ratio;
        }
        wallHpDrainFill.fillAmount = displayedDrainNormalized;

        Color fillColor;
        if (ratio > 0.60f)
        {
            fillColor = new Color(0.18f, 0.82f, 0.44f, 1f); // Bright emerald
        }
        else if (ratio > 0.30f)
        {
            fillColor = new Color(0.96f, 0.65f, 0.14f, 1f); // Warm amber
        }
        else
        {
            float dangerPulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 8f);
            fillColor = new Color(0.95f * dangerPulse, 0.20f, 0.22f, 1f); // Alert crimson pulse
        }

        wallHpFill.color = fillColor;
        wallHpText.text = $"WALL HP   {wallHealth.CurrentHP:F0} / {wallHealth.MaxHP:F0}  ({ratio * 100f:F0}%)";
    }

    private void UpdateModalVisibility()
    {
        bool showSkillSelect = skillManager != null &&
                               skillManager.ActiveSkill == null &&
                               waveManager != null &&
                               waveManager.CurrentState == WaveState.Idle;

        bool showUpgrade = !showSkillSelect &&
                           upgradeManager != null &&
                           upgradeManager.IsSelectionOpen;

        bool showEnd = !showSkillSelect && !showUpgrade &&
                       waveManager != null &&
                       (waveManager.CurrentState == WaveState.Victory || waveManager.CurrentState == WaveState.GameOver);

        if (showSkillSelect)
        {
            if (!skillSelectBuilt) RebuildSkillSelectionCards();
        }
        skillSelectOverlay.SetActive(showSkillSelect);

        if (showUpgrade)
        {
            int presentationId = upgradeManager.ChoicePresentationId;
            if (presentationId != lastUpgradePresentationId)
            {
                lastUpgradePresentationId = presentationId;
                RebuildUpgradeCards(upgradeManager.CurrentChoices);
            }
        }
        else
        {
            lastUpgradePresentationId = -1;
        }
        upgradeOverlay.SetActive(showUpgrade);

        if (showEnd)
        {
            bool isVictory = waveManager.CurrentState == WaveState.Victory;
            endTitleText.text = isVictory ? "STAGE CLEAR — VICTORY!" : "GAME OVER";
            endTitleText.color = isVictory
                ? new Color(1f, 0.86f, 0.35f, 1f)
                : new Color(1f, 0.38f, 0.34f, 1f);
            endSubtitleText.text = isVictory
                ? $"Seluruh {waveManager.TotalWaves} Wave berhasil ditahan!"
                : $"Tembok hancur di Wave {waveManager.CurrentWaveNumber} / {waveManager.TotalWaves}";
        }
        endScreenOverlay.SetActive(showEnd);

        bool showGameplayHud = !showSkillSelect && !showEnd;
        bottomDock.SetActive(showGameplayHud);
        if (topHudSubRow != null)
        {
            topHudSubRow.SetActive(showGameplayHud);
        }
    }

    private void UpdateSkillButtons()
    {
        if (skillManager == null || !bottomDock.activeSelf) return;

        UpdateSingleSkillButton(activeSkillBtn, skillManager.ActiveSkill, "Active");
        UpdateSingleSkillButton(ultimateSkillBtn, skillManager.UltimateSkill, "Ultimate");
    }

    private void UpdateSingleSkillButton(SkillButtonView view, BaseSkill skill, string fallbackName)
    {
        if (view == null) return;

        if (skill == null || skill.Data == null)
        {
            view.nameText.text = fallbackName;
            view.button.interactable = false;
            view.cooldownSweep.fillAmount = 1f;
            view.centerStatusText.text = "-";
            view.readyGlow.color = Color.clear;
            view.activeRing.color = Color.clear;
            return;
        }

        view.nameText.text = skill.Data.skillName;
        if (skill.Data.icon != null && view.iconImage.sprite != skill.Data.icon)
        {
            view.iconImage.sprite = skill.Data.icon;
        }

        bool canActivate = skill.CanActivate();
        view.button.interactable = canActivate;

        if (skill.IsActive)
        {
            // Skill sedang aktif (Reality Marble / Rain of Arrows) atau Siap Tembak (Arrow Phantasm)
            view.cooldownSweep.fillAmount = 0f;
            view.iconImage.color = Color.white;

            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 8f);
            Color activeColor = skill.SlotType == SkillSlotType.Ultimate
                ? new Color(0.95f, 0.62f, 1f, pulse)
                : new Color(1f, 0.86f, 0.30f, pulse);
            view.activeRing.color = activeColor;
            view.readyGlow.color = new Color(activeColor.r, activeColor.g, activeColor.b, 0.45f * pulse);

            view.centerStatusText.color = new Color(1f, 0.94f, 0.45f, 1f);
            view.centerStatusText.fontSize = skill.ActiveTimeRemaining > 0f ? 40 : 30;
            view.centerStatusText.text = skill.ActiveTimeRemaining > 0f
                ? $"{skill.ActiveTimeRemaining:F1}s"
                : "SIAP!";
        }
        else if (skill.IsOnCooldown)
        {
            // Radial 360 Cooldown Sweep menyapu searah waktu sisa cooldown
            view.cooldownSweep.fillAmount = skill.CooldownNormalized;
            view.iconImage.color = new Color(0.62f, 0.64f, 0.70f, 1f);
            view.activeRing.color = Color.clear;
            view.readyGlow.color = Color.clear;

            view.centerStatusText.color = Color.white;
            view.centerStatusText.fontSize = 44;
            view.centerStatusText.text = skill.CooldownRemaining >= 10f
                ? $"{Mathf.CeilToInt(skill.CooldownRemaining)}"
                : $"{skill.CooldownRemaining:F1}";
        }
        else
        {
            view.cooldownSweep.fillAmount = 0f;
            view.activeRing.color = Color.clear;
            view.centerStatusText.text = string.Empty;

            if (canActivate)
            {
                view.iconImage.color = Color.white;
                float readyPulse = 0.28f + 0.22f * Mathf.Sin(Time.unscaledTime * 4f);
                Color glowTint = skill.SlotType == SkillSlotType.Ultimate
                    ? new Color(0.88f, 0.56f, 1f, readyPulse)
                    : new Color(1f, 0.84f, 0.32f, readyPulse);
                view.readyGlow.color = glowTint;
            }
            else
            {
                // Ready secara cooldown, tetapi belum ada musuh target
                view.iconImage.color = new Color(0.78f, 0.80f, 0.86f, 1f);
                view.readyGlow.color = Color.clear;
            }
        }
    }

    private void RebuildSkillSelectionCards()
    {
        ClearChildren(skillSelectListRoot);
        IReadOnlyList<SkillDataSO> skills = skillManager != null ? skillManager.AvailableActiveSkills : null;
        if (skills == null) return;

        for (int i = 0; i < skills.Count; i++)
        {
            SkillDataSO skill = skills[i];
            if (skill == null) continue;

            GameObject card = CreatePanel($"SkillChoice_{skill.skillId}", skillSelectListRoot,
                new Color(0.11f, 0.14f, 0.22f, 0.98f));
            Outline outline = card.AddComponent<Outline>();
            outline.effectColor = new Color(0.80f, 0.66f, 0.32f, 0.88f);
            outline.effectDistance = new Vector2(2f, -2f);

            Button btn = card.AddComponent<Button>();
            SkillDataSO capturedSkill = skill;
            btn.onClick.AddListener(() =>
            {
                skillManager.SelectActiveSkill(capturedSkill);
                waveManager.StartFirstWave();
            });

            // Framed icon preview on the left
            GameObject iconHolder = new GameObject("Icon");
            iconHolder.transform.SetParent(card.transform, false);
            Image iconImg = iconHolder.AddComponent<Image>();
            iconImg.sprite = skill.icon != null ? skill.icon : GetCircleSprite();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            RectTransform iconRt = iconImg.rectTransform;
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(22f, 0f);
            iconRt.sizeDelta = new Vector2(148f, 148f);

            // Title + Cooldown
            Text titleTxt = CreateText("SkillTitle", card.transform,
                $"{skill.skillName}   (CD {skill.baseCooldown:F0}s)", 32, FontStyle.Bold,
                new Color(1f, 0.90f, 0.52f, 1f), TextAnchor.MiddleLeft);
            RectTransform tRt = titleTxt.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0.52f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.offsetMin = new Vector2(190f, 0f);
            tRt.offsetMax = new Vector2(-24f, -12f);

            // Description
            Text descTxt = CreateText("SkillDesc", card.transform, skill.description, 24, FontStyle.Normal,
                new Color(0.88f, 0.92f, 0.98f, 0.96f), TextAnchor.UpperLeft);
            descTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            descTxt.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform dRt = descTxt.rectTransform;
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 0.54f);
            dRt.offsetMin = new Vector2(190f, 14f);
            dRt.offsetMax = new Vector2(-24f, 0f);
        }

        skillSelectBuilt = true;
    }

    private void RebuildUpgradeCards(IReadOnlyList<UpgradeCardDataSO> choices)
    {
        ClearChildren(upgradeListRoot);
        if (choices == null) return;

        for (int i = 0; i < choices.Count; i++)
        {
            UpgradeCardDataSO cardData = choices[i];
            if (cardData == null) continue;

            Color rarityColor = GetRarityColor(cardData.rarity);
            Color cardBg = cardData.rarity == UpgradeRarity.Legendary
                ? new Color(0.18f, 0.13f, 0.06f, 0.98f)
                : new Color(0.10f, 0.13f, 0.21f, 0.98f);
            GameObject card = CreatePanel($"UpgradeChoice_{i}", upgradeListRoot, cardBg);
            Outline outline = card.AddComponent<Outline>();
            outline.effectColor = rarityColor;
            outline.effectDistance = new Vector2(3f, -3f);

            Button btn = card.AddComponent<Button>();

            // Left rarity stripe
            GameObject stripe = CreatePanel("RarityStripe", card.transform, rarityColor);
            Image stripeImg = stripe.GetComponent<Image>();
            RectTransform stripeRt = stripe.GetComponent<RectTransform>();
            stripeRt.anchorMin = new Vector2(0f, 0f);
            stripeRt.anchorMax = new Vector2(0f, 1f);
            stripeRt.pivot = new Vector2(0f, 0.5f);
            stripeRt.sizeDelta = new Vector2(16f, 0f);

            // Card icon slot (bound to UpgradeCardDataSO.icon with safe null handling)
            GameObject iconObj = new GameObject("CardIcon");
            iconObj.transform.SetParent(card.transform, false);
            Image cardIconImg = iconObj.AddComponent<Image>();
            cardIconImg.preserveAspect = true;
            cardIconImg.raycastTarget = false;
            RectTransform iconRt = cardIconImg.rectTransform;
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(32f, 0f);
            iconRt.sizeDelta = new Vector2(124f, 124f);

            float textLeftOffset = cardData.icon != null ? 176f : 36f;

            Text header = CreateText("Header", card.transform, string.Empty, 32, FontStyle.Bold,
                rarityColor, TextAnchor.MiddleLeft);
            RectTransform hRt = header.rectTransform;
            hRt.anchorMin = new Vector2(0f, 0.62f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.offsetMin = new Vector2(textLeftOffset, 0f);
            hRt.offsetMax = new Vector2(-24f, -8f);

            Text desc = CreateText("Desc", card.transform, string.Empty, 26, FontStyle.Bold,
                new Color(0.96f, 0.97f, 1f, 0.98f), TextAnchor.MiddleLeft);
            desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            desc.verticalOverflow = VerticalWrapMode.Overflow;
            desc.lineSpacing = 1.15f;
            RectTransform dRt = desc.rectTransform;
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 0.62f);
            dRt.offsetMin = new Vector2(textLeftOffset, 10f);
            dRt.offsetMax = new Vector2(-24f, -2f);

            UpgradeCardUI cardUI = card.AddComponent<UpgradeCardUI>();
            cardUI.BindComponents(btn, cardIconImg, stripeImg, outline, header, desc);
            cardUI.Setup(cardData, i, rarityColor, idx => upgradeManager.SelectUpgrade(idx));
        }
    }

    #endregion

    #region UI Helpers & Procedural Sprites

    private static GameObject CreateModalBackdrop(string name, Transform parent)
    {
        GameObject backdrop = CreatePanel(name, parent, new Color(0.02f, 0.03f, 0.06f, 0.78f));
        StretchFull(backdrop.GetComponent<RectTransform>(), 0f);
        return backdrop;
    }

    private static GameObject CreateModalCard(string name, Transform parent, float width, float height)
    {
        GameObject card = CreatePanel(name, parent, new Color(0.07f, 0.09f, 0.15f, 0.97f));
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, height);

        Outline outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.84f, 0.68f, 0.30f, 0.92f);
        outline.effectDistance = new Vector2(3f, -3f);

        return card;
    }

    private static GameObject CreatePanel(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        Image img = obj.AddComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = color;
        return obj;
    }

    private static Text CreateText(
        string name,
        Transform parent,
        string content,
        int fontSize,
        FontStyle fontStyle,
        Color color,
        TextAnchor alignment)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        Text txt = obj.AddComponent<Text>();
        txt.font = GetBuiltinFont();
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = fontStyle;
        txt.color = color;
        txt.alignment = alignment;
        txt.raycastTarget = false;

        Outline outline = obj.AddComponent<Outline>();
        outline.effectColor = new Color(0.03f, 0.04f, 0.08f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);

        return txt;
    }

    private static void StretchFull(RectTransform rt, float padding)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
    }

    private static void ClearChildren(Transform parent)
    {
        if (parent == null) return;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Destroy(parent.GetChild(i).gameObject);
        }
    }

    private static Color GetRarityColor(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Legendary:
                return new Color(1f, 0.78f, 0.22f, 1f);
            case UpgradeRarity.Epic:
                return new Color(0.86f, 0.45f, 1f, 1f);
            case UpgradeRarity.Rare:
                return new Color(0.32f, 0.74f, 1f, 1f);
            default:
                return new Color(0.82f, 0.86f, 0.92f, 1f);
        }
    }

    private static Font GetBuiltinFont()
    {
        if (cachedFont != null) return cachedFont;

        cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (cachedFont == null)
        {
            cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        return cachedFont;
    }

    /// <summary>
    /// Mengembalikan TMP_FontAsset default secara aman jika TMP Essential Resources sudah diimpor.
    /// Mengecek TMP Settings terlebih dahulu agar tidak memicu NullReferenceException saat TMP belum diimpor.
    /// </summary>
    private static TMP_FontAsset GetSafeTMPFont()
    {
        if (cachedSafeTmpFont != null) return cachedSafeTmpFont;

        TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
        if (settings != null)
        {
            cachedSafeTmpFont = TMP_Settings.GetFontAsset();
        }

        return cachedSafeTmpFont;
    }

    private static Sprite GetDownArrowSprite()
    {
        if (cachedDownArrowSprite != null) return cachedDownArrowSprite;

        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Segitiga mengarah ke bawah (V terisi rapi, y=0 bawah di Texture2D)
                float ny = (y - 6f) / 18f; // 0 di ujung bawah, 1 di sisi atas
                float halfWidth = ny * 11f;
                float dx = Mathf.Abs(x - (size - 1) * 0.5f);

                float alpha = 0f;
                if (ny >= 0f && ny <= 1f)
                {
                    float edgeDist = halfWidth - dx;
                    alpha = Mathf.Clamp01(edgeDist + 0.75f);
                }

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        cachedDownArrowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedDownArrowSprite;
    }

    private static Sprite GetWhiteSprite()
    {
        if (cachedWhiteSprite != null) return cachedWhiteSprite;

        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Color[] pixels = { Color.white, Color.white, Color.white, Color.white };
        tex.SetPixels(pixels);
        tex.Apply();
        cachedWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        return cachedWhiteSprite;
    }

    private static Sprite GetCircleSprite()
    {
        if (cachedCircleSprite != null) return cachedCircleSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.49f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                float alpha = Mathf.Clamp01((radius - d) * 1.4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedCircleSprite;
    }

    private static Sprite GetRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxR = size * 0.49f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center) / maxR;
                float ring = Mathf.Exp(-Mathf.Pow((d - 0.92f) / 0.055f, 2f));
                float a = d <= 1.0f ? Mathf.Clamp01(ring) : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedRingSprite;
    }

    #endregion
}
