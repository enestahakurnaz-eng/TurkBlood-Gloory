using System;
using System.Collections.Generic;

namespace SwordDuel.Progression
{
    [Serializable]
    public class ChapterRecord
    {
        public string chapterId;
        public bool completed;
        public bool medal;          // Yenilmezlik Madalyası
        public int lossesThisRun;   // bölümün bu denemesindeki yenilgi sayısı
    }

    /// <summary>Diske yazılan tüm oyuncu durumu. JsonUtility ile serileşir.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public bool initialized;

        // Seviye ve statlar
        public int level = 1;
        public int xp;
        public int statPoints;
        public int strength;
        public int agility;
        public int endurance;

        // Ekonomi
        public int silver;
        public int gold;

        // Envanter
        public List<string> ownedItems = new List<string>();
        public string equippedWeapon = "";
        public string equippedShield = "";
        public string equippedHelmet = "";
        public string equippedArmor = "";
        public int healthPotions;
        public int ragePotions;
        public int shieldPotions;

        // Hikâye
        public int chapterIndex;
        public int opponentIndex;
        public int highestUnlockedChapter;
        public bool storyCompleted;
        public List<ChapterRecord> chapters = new List<ChapterRecord>();

        // Para kazanma
        public bool noAds;
        public List<string> grantedProducts = new List<string>();
        public long lastDailyChestTicks;
        public int sharpenFightsLeft;
        public int matchesSinceInterstitial;

        // Ayarlar
        public float masterVolume = 1f;
    }
}
