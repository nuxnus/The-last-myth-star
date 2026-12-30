using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Komponen item UI kecil untuk menampilkan satu kartu eksklusif (Epic / Legendary)
/// di dalam panel StatsDropdownUI, lengkap dengan ikon, aksen warna rarity, dan indikator stack aktif.
/// Dapat dipasang sebagai Prefab di Inspector maupun dibangun secara prosedural oleh StatsDropdownUI.
/// </summary>
public class ExclusiveBuffItemUI : MonoBehaviour
{
    public static readonly Color EpicAccentColor = new Color(0.753f, 0.518f, 0.988f, 1f);      // #C084FC
    public static readonly Color LegendaryAccentColor = new Color(0.961f, 0.773f, 0.259f, 1f); // #F5C542
    private static readonly Color EpicBgColor = new Color(0.145f, 0.102f, 0.220f, 0.92f);
    private static readonly Color LegendaryBgColor = new Color(0.210f, 0.155f, 0.065f, 0.94f);

    [Header("UI References (Inspector / Prefab)")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image rarityAccentImage;
    [SerializeField] private Image iconImage;
    [SerializeField] private Image iconFallbackBadge;
    [SerializeField] private TMP_Text cardNameText;
    [SerializeField] private TMP_Text stackBadgeText;

    // Fallback uGUI Text hanya dipakai jika dibangun prosedural saat TMP Essential Resources belum diimpor
    private Text fallbackNameText;
    private Text fallbackStackText;

    private UpgradeCardDataSO boundCard;
    private int boundAcquiredCount;

    public UpgradeCardDataSO BoundCard => boundCard;

    private void Awake()
    {
        ApplyTextSettings();
    }

    public void BindComponents(
        Image background,
        Image rarityAccent,
        Image icon,
        Image fallbackIconBadge,
        TMP_Text nameTmp,
        TMP_Text stackTmp,
        Text nameFallback = null,
        Text stackFallback = null)
    {
        backgroundImage = background;
        rarityAccentImage = rarityAccent;
        iconImage = icon;
        iconFallbackBadge = fallbackIconBadge;
        cardNameText = nameTmp;
        stackBadgeText = stackTmp;
        fallbackNameText = nameFallback;
        fallbackStackText = stackFallback;

        ApplyTextSettings();
    }

    /// <summary>
    /// Mengisi tampilan item berdasarkan kartu Epic/Legendary, jumlah perolehan, dan PlayerStats saat ini.
    /// </summary>
    public void Setup(UpgradeCardDataSO card, int acquiredStackCount, PlayerStats playerStats)
    {
        boundCard = card;
        boundAcquiredCount = Mathf.Max(1, acquiredStackCount);

        if (card == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);
        ApplyTextSettings();

        bool isLegendary = card.rarity == UpgradeRarity.Legendary;
        Color accentColor = isLegendary ? LegendaryAccentColor : EpicAccentColor;
        Color bgColor = isLegendary ? LegendaryBgColor : EpicBgColor;

        if (backgroundImage != null)
        {
            backgroundImage.color = bgColor;
        }

        if (rarityAccentImage != null)
        {
            rarityAccentImage.color = accentColor;
        }

        if (iconImage != null)
        {
            if (card.icon != null)
            {
                iconImage.sprite = card.icon;
                iconImage.color = Color.white;
                iconImage.enabled = true;
            }
            else
            {
                iconImage.sprite = null;
                iconImage.enabled = false;
            }
        }

        if (iconFallbackBadge != null)
        {
            bool showFallback = card.icon == null;
            iconFallbackBadge.enabled = showFallback;
            if (showFallback)
            {
                iconFallbackBadge.color = accentColor;
            }
        }

        SetNameLabel(card.cardName, accentColor);
        RefreshDynamicState(playerStats);
    }

    /// <summary>
    /// Memperbarui indikator stack dinamis (khususnya stack aktif Phantom Stack: current/max)
    /// tanpa perlu menghancurkan atau membangun ulang GameObject item.
    /// </summary>
    public void RefreshDynamicState(PlayerStats playerStats)
    {
        if (boundCard == null) return;

        bool isLegendary = boundCard.rarity == UpgradeRarity.Legendary;
        Color accentColor = isLegendary ? LegendaryAccentColor : EpicAccentColor;

        bool isPhantomStackCard = boundCard.phantomMaxStacks > 0 && boundCard.phantomStackAspdPerStack > 0f;
        if (isPhantomStackCard && playerStats != null && playerStats.HasPhantomStack)
        {
            int current = playerStats.CurrentPhantomStacks;
            int max = playerStats.MaxPhantomStacks;
            Color stackColor = current >= max
                ? LegendaryAccentColor
                : (current > 0 ? accentColor : new Color(0.68f, 0.74f, 0.84f, 0.95f));
            SetStackLabel($"{current}/{max}", stackColor);
            return;
        }

        SetStackLabel($"x{boundAcquiredCount}", new Color(0.95f, 0.96f, 1f, 0.92f));
    }

    private void ApplyTextSettings()
    {
        if (cardNameText != null)
        {
            cardNameText.textWrappingMode = TextWrappingModes.NoWrap;
            cardNameText.overflowMode = TextOverflowModes.Ellipsis;
        }

        if (stackBadgeText != null)
        {
            stackBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
            stackBadgeText.overflowMode = TextOverflowModes.Overflow;
        }
    }

    private void SetNameLabel(string text, Color color)
    {
        if (cardNameText != null)
        {
            cardNameText.text = text;
            cardNameText.color = color;
        }

        if (fallbackNameText != null)
        {
            fallbackNameText.text = text;
            fallbackNameText.color = color;
        }
    }

    private void SetStackLabel(string text, Color color)
    {
        if (stackBadgeText != null)
        {
            stackBadgeText.text = text;
            stackBadgeText.color = color;
        }

        if (fallbackStackText != null)
        {
            fallbackStackText.text = text;
            fallbackStackText.color = color;
        }
    }
}
