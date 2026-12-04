using System;
using SwordDuel.Data;
using SwordDuel.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>Demirci listesindeki tek satır. BlacksmithPanelUI tarafından prefab'dan üretilir.</summary>
    public class ShopItemRowUI : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text statsText;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private Button actionButton;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private GameObject equippedBadge;

        private Action<ItemDefinition> _onClick;

        public ItemDefinition Item { get; private set; }

        private void Awake()
        {
            if (actionButton != null) actionButton.onClick.AddListener(HandleClick);
        }

        public void Bind(ItemDefinition item, Action<ItemDefinition> onClick)
        {
            Item = item;
            _onClick = onClick;

            if (icon != null)
            {
                icon.sprite = item.icon;
                icon.enabled = item.icon != null;
            }
            if (statsText != null) statsText.text = item.StatSummary;
        }

        public void Refresh(PlayerProfile profile, bool iapAvailable, string iapPrice)
        {
            if (Item == null || profile == null) return;

            PotionDefinition potion = Item as PotionDefinition;
            bool owned = potion == null && profile.Owns(Item);
            bool equipped = owned && profile.IsEquipped(Item);

            string title = Item.displayName;
            if (potion != null) title += "  x" + profile.GetPotionCount(potion.potionType);
            if (nameText != null) nameText.text = title;

            if (equippedBadge != null) equippedBadge.SetActive(equipped);

            string label;
            string price = string.Empty;
            bool interactable;

            if (equipped)
            {
                label = "KUŞANILDI";
                interactable = false;
            }
            else if (owned)
            {
                label = "KUŞAN";
                interactable = true;
            }
            else if (Item.iapOnly)
            {
                label = "PAKET";
                price = iapPrice;
                interactable = iapAvailable;
            }
            else if (profile.Level < Item.requiredLevel)
            {
                label = "Seviye " + Item.requiredLevel;
                price = FormatPrice(Item);
                interactable = false;
            }
            else
            {
                label = "SATIN AL";
                price = FormatPrice(Item);
                interactable = profile.CanBuy(Item);
            }

            if (actionLabel != null) actionLabel.text = label;
            if (priceText != null) priceText.text = price;
            if (actionButton != null) actionButton.interactable = interactable;
        }

        private static string FormatPrice(ItemDefinition item)
        {
            string text = string.Empty;
            if (item.priceSilver > 0) text = item.priceSilver.ToString("N0") + " Gümüş";
            if (item.priceGold > 0) text += (text.Length > 0 ? " + " : string.Empty) + item.priceGold.ToString("N0") + " Altın";
            return text.Length > 0 ? text : "Ücretsiz";
        }

        private void HandleClick()
        {
            if (_onClick != null && Item != null) _onClick(Item);
        }
    }
}
