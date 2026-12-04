using UnityEngine;

namespace SwordDuel.Data
{
    /// <summary>Oyunun tüm içerik ve ekonomi verisinin tek kök asset'i. GameSession'a atanır.</summary>
    [CreateAssetMenu(menuName = "Sword Duel/Oyun Veritabanı", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        [Header("Hikâye")]
        public ChapterDefinition[] chapters;

        [Header("Demirci")]
        public ItemDefinition[] items;

        [Header("Başlangıç")]
        public WeaponDefinition startingWeapon;
        public ShieldDefinition startingShield;
        public int startingSilver = 200;
        public int startingHealthPotions = 2;

        [Header("Seviye")]
        public int maxLevel = 50;
        public int baseXpPerLevel = 100;
        [Tooltip("Her seviyede gereken XP bu oranda artar.")]
        public float xpGrowth = 1.2f;
        public int statPointsPerLevel = 3;

        [Header("Maç Ödülleri")]
        [Range(0f, 1f)] public float lossSilverFraction = 0.25f;
        [Range(0f, 1f)] public float lossXpFraction = 0.2f;

        [Header("Günlük Sandık (ödüllü reklam)")]
        public int dailyChestSilver = 250;
        public int dailyChestGold = 5;
        public float dailyChestCooldownHours = 24f;

        [Header("Kılıç Bileme (ödüllü reklam)")]
        public int sharpenFights = 3;
        [Range(0f, 1f)] public float sharpenDamageBonus = 0.15f;

        [Header("Efsanevi Yatağan Paketi (IAP)")]
        public ItemDefinition[] legendaryPackItems;
        public int legendaryPackGold = 100;

        public ItemDefinition FindItem(string id)
        {
            if (string.IsNullOrEmpty(id) || items == null) return null;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null && items[i].id == id) return items[i];
            }
            return null;
        }

        public T FindItem<T>(string id) where T : ItemDefinition
        {
            return FindItem(id) as T;
        }

        public ChapterDefinition GetChapter(int index)
        {
            if (chapters == null || chapters.Length == 0) return null;
            return chapters[Mathf.Clamp(index, 0, chapters.Length - 1)];
        }

        public int ChapterCount { get { return chapters != null ? chapters.Length : 0; } }

        /// <summary>Verilen seviyeden bir sonrakine geçmek için gereken XP.</summary>
        public int XpForLevel(int level)
        {
            return Mathf.RoundToInt(baseXpPerLevel * Mathf.Pow(xpGrowth, Mathf.Max(0, level - 1)));
        }
    }
}
