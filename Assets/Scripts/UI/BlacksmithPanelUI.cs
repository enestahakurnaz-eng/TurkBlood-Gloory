using System.Collections.Generic;
using SwordDuel.Data;
using SwordDuel.Platform;
using SwordDuel.Progression;
using UnityEngine;

namespace SwordDuel.UI
{
    /// <summary>
    /// Demirci (Mağaza) sekmesi: silahlar, kalkanlar, miğfer / zırh ve iksirler.
    /// Satın alma gümüş / altınla; "PAKET" eşyaları Efsanevi Yatağan Paketi (IAP) ile gelir.
    /// </summary>
    public class BlacksmithPanelUI : MonoBehaviour
    {
        [SerializeField] private ShopItemRowUI rowPrefab;
        [Tooltip("Satırların ekleneceği ScrollView içeriği (Vertical Layout Group).")]
        [SerializeField] private Transform content;

        private readonly List<ShopItemRowUI> _rows = new List<ShopItemRowUI>();
        private PlayerProfile _profile;
        private bool _built;

        private void OnEnable()
        {
            GameSession session = GameSession.Instance;
            if (session == null) return;

            _profile = session.Profile;
            Build(session.Database);

            _profile.Changed += Refresh;
            if (MonetizationManager.Instance != null) MonetizationManager.Instance.PurchasesChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (_profile != null) _profile.Changed -= Refresh;
            if (MonetizationManager.Instance != null) MonetizationManager.Instance.PurchasesChanged -= Refresh;
        }

        private void Build(GameDatabase db)
        {
            if (_built || rowPrefab == null || content == null || db.items == null) return;
            _built = true;

            // Tür sırasına göre (silah, kalkan, miğfer, zırh, iksir), tür içinde fiyata göre.
            List<ItemDefinition> sorted = new List<ItemDefinition>();
            for (int i = 0; i < db.items.Length; i++)
            {
                if (db.items[i] != null) sorted.Add(db.items[i]);
            }
            sorted.Sort((a, b) =>
            {
                int kind = ((int)a.Kind).CompareTo((int)b.Kind);
                return kind != 0 ? kind : a.priceSilver.CompareTo(b.priceSilver);
            });

            for (int i = 0; i < sorted.Count; i++)
            {
                ShopItemRowUI row = Instantiate(rowPrefab, content);
                row.Bind(sorted[i], HandleRowClicked);
                _rows.Add(row);
            }
        }

        private void Refresh()
        {
            MonetizationManager monetization = MonetizationManager.Instance;
            bool iapAvailable = monetization != null && monetization.SupportsIap;
            string iapPrice = iapAvailable ? monetization.GetLocalizedPrice(monetization.LegendaryPackProductId) : string.Empty;

            for (int i = 0; i < _rows.Count; i++) _rows[i].Refresh(_profile, iapAvailable, iapPrice);
        }

        private void HandleRowClicked(ItemDefinition item)
        {
            if (_profile == null || item == null) return;

            if (item.IsEquippable && _profile.Owns(item))
            {
                _profile.Equip(item); // Changed olayı arayüzü ve sahnedeki oyuncuyu günceller
                return;
            }

            if (item.iapOnly)
            {
                MonetizationManager monetization = MonetizationManager.Instance;
                if (monetization != null) monetization.BuyLegendaryYataganPack(null);
                return;
            }

            _profile.Buy(item);
        }
    }
}
