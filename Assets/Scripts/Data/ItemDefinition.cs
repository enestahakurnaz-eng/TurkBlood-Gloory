using UnityEngine;

namespace SwordDuel.Data
{
    public enum ItemKind
    {
        Weapon,
        Shield,
        Helmet,
        Armor,
        Potion
    }

    /// <summary>Demircide satılan her şeyin ortak tabanı.</summary>
    public abstract class ItemDefinition : ScriptableObject
    {
        [Header("Kimlik")]
        [Tooltip("Kayıt dosyasında kullanılan benzersiz anahtar. Yayından sonra değiştirmeyin.")]
        public string id;
        public string displayName;
        [TextArea] public string description;
        public Sprite icon;

        [Header("Mağaza")]
        public int priceSilver;
        public int priceGold;
        public int requiredLevel = 1;
        [Tooltip("Yalnızca uygulama içi satın alma paketiyle elde edilir.")]
        public bool iapOnly;

        public abstract ItemKind Kind { get; }

        /// <summary>Mağaza satırında gösterilen kısa özellik metni.</summary>
        public virtual string StatSummary { get { return string.Empty; } }

        public bool IsEquippable { get { return Kind != ItemKind.Potion; } }

        protected static string Percent(float value)
        {
            return Mathf.RoundToInt(value * 100f) + "%";
        }

        protected static string SignedPercent(float multiplier)
        {
            int percent = Mathf.RoundToInt((multiplier - 1f) * 100f);
            return (percent >= 0 ? "+" : string.Empty) + percent + "%";
        }
    }
}
