using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Komponen UI untuk menampilkan satu kartu upgrade, termasuk dukungan ikon (UpgradeCardDataSO.icon)
/// dengan null check aman jika ikon belum di-assign di Inspector.
/// </summary>
public class UpgradeCardUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Button selectButton;
    [SerializeField] private Image iconImage;
    [SerializeField] private Image rarityStripeImage;
    [SerializeField] private Outline borderOutline;
    [SerializeField] private Text titleText;
    [SerializeField] private Text descriptionText;

    private int choiceIndex;
    private Action<int> onSelectedCallback;

    public Image IconImage => iconImage;

    public void BindComponents(
        Button button,
        Image icon,
        Image rarityStripe,
        Outline border,
        Text title,
        Text description)
    {
        selectButton = button;
        iconImage = icon;
        rarityStripeImage = rarityStripe;
        borderOutline = border;
        titleText = title;
        descriptionText = description;
    }

    public void Setup(UpgradeCardDataSO card, int index, Color rarityColor, Action<int> onSelected)
    {
        choiceIndex = index;
        onSelectedCallback = onSelected;

        if (card == null) return;

        if (titleText != null)
        {
            titleText.text = $"[{index + 1}]  [{card.rarity.ToString().ToUpper()}]  {card.cardName}";
            titleText.color = rarityColor;
        }

        if (descriptionText != null)
        {
            descriptionText.text = card.description;
        }

        if (rarityStripeImage != null)
        {
            rarityStripeImage.color = rarityColor;
        }

        if (borderOutline != null)
        {
            borderOutline.effectColor = rarityColor;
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

        if (selectButton != null)
        {
            selectButton.onClick.RemoveAllListeners();
            selectButton.onClick.AddListener(HandleClicked);
        }
    }

    private void HandleClicked()
    {
        onSelectedCallback?.Invoke(choiceIndex);
    }
}
