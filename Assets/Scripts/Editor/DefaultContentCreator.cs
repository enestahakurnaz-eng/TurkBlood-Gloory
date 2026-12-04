using System.Collections.Generic;
using System.IO;
using SwordDuel.AI;
using SwordDuel.Combat;
using SwordDuel.Data;
using UnityEditor;
using UnityEngine;

namespace SwordDuel.EditorTools
{
    /// <summary>
    /// Tools > Sword Duel > Varsayılan İçeriği Oluştur
    /// 5 bölümü (25 rakip), Türk silahlarını, kalkanları, zırhları ve iksirleri
    /// dengelenmiş başlangıç değerleriyle Assets/GameData altına üretir ve GameDatabase'e bağlar.
    /// Rakip prefab'ları ve ikonlar boş bırakılır; sonradan Inspector'dan atanır.
    /// </summary>
    public static class DefaultContentCreator
    {
        private const string Root = "Assets/GameData";
        private const string ItemsFolder = Root + "/Items";
        private const string OpponentsFolder = Root + "/Opponents";
        private const string ChaptersFolder = Root + "/Chapters";
        private const string DatabasePath = Root + "/GameDatabase.asset";

        private struct ChapterSpec
        {
            public string id;
            public string title;
            public string description;
            public string[] names; // 4 rakip + bölüm sonu beyi
            public bool shieldDisabled;
            public float health, healthStep;
            public float damage, damageStep;
            public float telegraph, strike;
            public int minCombo, maxCombo;
            public float block, armor, guard;
            public float idleMin, idleMax;
            public float heavyChance;
        }

        [MenuItem("Tools/Sword Duel/Varsayılan İçeriği Oluştur")]
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath) != null)
            {
                EditorUtility.DisplayDialog(
                    "Sword Duel",
                    "Assets/GameData/GameDatabase zaten var. Mevcut içeriğin ve referansların bozulmaması için " +
                    "üretim iptal edildi. Baştan üretmek için önce Assets/GameData klasörünü silin.",
                    "Tamam");
                return;
            }

            Directory.CreateDirectory(ItemsFolder);
            Directory.CreateDirectory(OpponentsFolder);
            Directory.CreateDirectory(ChaptersFolder);
            AssetDatabase.Refresh();

            List<ItemDefinition> items = new List<ItemDefinition>();

            // ---------------------------------------------------------------- Silahlar
            WeaponDefinition starter = Weapon(items, "weapon_pasli_kilic", "Paslı Kılıç",
                "Meydana ilk adımını atanların kılıcı.", WeaponClass.Kilic,
                1f, 1f, 0f, 1f, 0f, 0f, 10f, 0f, 0, 0, 1, false);

            Weapon(items, "weapon_yatagan", "Yatağan",
                "Çok hızlı savrulur; kritik vuruşları kanatır.", WeaponClass.Yatagan,
                0.95f, 1.25f, 0.15f, 1.3f, 4f, 3f, 8f, 0f, 1200, 0, 3, false);

            Weapon(items, "weapon_semsir", "Şemşir",
                "Eğri ve keskin; kritikleri derin iz bırakır.", WeaponClass.Semsir,
                1.05f, 1.15f, 0.1f, 1.45f, 3f, 3f, 10f, 0f, 2000, 0, 5, false);

            Weapon(items, "weapon_sesper", "Şeşper",
                "Altı dilimli gürz. Yavaştır ama gardı ve kalkanı eritir.", WeaponClass.Sesper,
                1.3f, 0.75f, 0f, 1f, 0f, 0f, 40f, 0.15f, 2500, 0, 6, false);

            Weapon(items, "weapon_teber", "Teber",
                "Muhafız baltası. Ağır zırhı kâğıt gibi deler.", WeaponClass.Teber,
                1.2f, 0.85f, 0f, 1.1f, 0f, 0f, 18f, 0.7f, 3000, 0, 8, false);

            WeaponDefinition legendary = Weapon(items, "weapon_efsanevi_yatagan", "Efsanevi Yatağan",
                "Usta işi, altın kakmalı yatağan. Yalnızca Efsanevi Yatağan Paketi ile.", WeaponClass.Yatagan,
                1.25f, 1.3f, 0.2f, 1.5f, 6f, 4f, 12f, 0.1f, 0, 0, 1, true);

            // ---------------------------------------------------------------- Kalkanlar
            ShieldDefinition starterShield = Shield(items, "shield_ahsap", "Ahşap Kalkan",
                "Sade ama iş görür.", 0f, 0f, 0, 1);

            Shield(items, "shield_sipahi", "Sipahi Kalkanı",
                "Dengeli sipahi kalkanı; kılıç karşılama penceresini genişletir.", 40f, 0.12f, 1800, 4);

            // ---------------------------------------------------------------- Miğfer ve zırh
            Armor(items, "helmet_deri_bork", "Deri Börk", "Hafif başlık.", ArmorSlot.Helmet, 15f, 0.03f, 500, 2);
            Armor(items, "helmet_celik_migfer", "Çelik Miğfer", "Dövme çelik miğfer.", ArmorSlot.Helmet, 30f, 0.08f, 1600, 6);
            Armor(items, "armor_deri", "Deri Zırh", "Esnek deri zırh.", ArmorSlot.Armor, 25f, 0.05f, 700, 2);
            Armor(items, "armor_zincir", "Zincir Zırh", "Örme zincir gömlek.", ArmorSlot.Armor, 60f, 0.12f, 2400, 7);

            // ---------------------------------------------------------------- İksirler
            Potion(items, "potion_can", "Can İksiri", "Dövüş sırasında canının bir kısmını yeniler.", PotionType.Health, 150);
            Potion(items, "potion_ofke", "Öfke İksiri", "Öfke barının yarısını doldurur.", PotionType.Rage, 200);
            Potion(items, "potion_kalkan", "Kalkan Yenileme İksiri", "Kalkanı onarır ve tamamen doldurur.", PotionType.ShieldRestore, 150);

            // ---------------------------------------------------------------- Bölümler
            ChapterSpec[] specs =
            {
                new ChapterSpec
                {
                    id = "chapter_bozkir_toyu", title = "Bölüm 1 – Bozkır Toyu",
                    description = "Göktürk ve Hun meydanı. Bozkırın alpleriyle ilk sınav.",
                    names = new[] { "Genç Alp", "Hun Okçusu", "Göktürk Eri", "Tarkan", "Bozkır Börü Bey" },
                    health = 90f, healthStep = 15f, damage = 8f, damageStep = 1f,
                    telegraph = 0.85f, strike = 0.32f, minCombo = 1, maxCombo = 2,
                    block = 0.18f, armor = 0f, guard = 50f, idleMin = 1.4f, idleMax = 2.6f, heavyChance = 0f
                },
                new ChapterSpec
                {
                    id = "chapter_kervansaray", title = "Bölüm 2 – Selçuklu Kervansaray Avlusu",
                    description = "Ağır zırhlı rakipler. Zırh delen silahlar burada parlar.",
                    names = new[] { "Kervan Muhafızı", "Gulam Askeri", "Zırhlı Sipahi", "Hassa Eri", "Uç Beyi" },
                    health = 150f, healthStep = 20f, damage = 11f, damageStep = 1f,
                    telegraph = 0.78f, strike = 0.32f, minCombo = 2, maxCombo = 3,
                    block = 0.35f, armor = 0.3f, guard = 90f, idleMin = 1.3f, idleMax = 2.4f, heavyChance = 0.2f
                },
                new ChapterSpec
                {
                    id = "chapter_er_meydani", title = "Bölüm 3 – Edirne Er Meydanı",
                    description = "Kalkan yok. Yalnızca kaçınma ve karşı hamle.",
                    names = new[] { "Çırak Pehlivan", "Deste Pehlivan", "Ortaboy Pehlivan", "Başaltı Pehlivan", "Başpehlivan" },
                    shieldDisabled = true,
                    health = 190f, healthStep = 20f, damage = 12f, damageStep = 1.5f,
                    telegraph = 0.8f, strike = 0.3f, minCombo = 2, maxCombo = 3,
                    block = 0.25f, armor = 0.05f, guard = 70f, idleMin = 1.2f, idleMax = 2.2f, heavyChance = 0.1f
                },
                new ChapterSpec
                {
                    id = "chapter_deli_ocagi", title = "Bölüm 4 – Akıncı & Deli Ocağı",
                    description = "Kalkan kullanmazlar ama soluk aldırmadan saldırırlar.",
                    names = new[] { "Akıncı Eri", "Serdengeçti", "Deli Neferi", "Dalkılıç", "Delibaşı" },
                    health = 200f, healthStep = 20f, damage = 11f, damageStep = 1f,
                    telegraph = 0.52f, strike = 0.22f, minCombo = 3, maxCombo = 5,
                    block = 0f, armor = 0f, guard = 0f, idleMin = 0.8f, idleMax = 1.5f, heavyChance = 0f
                },
                new ChapterSpec
                {
                    id = "chapter_yeniceri_ocagi", title = "Bölüm 5 – Yeniçeri Ocağı",
                    description = "Büyük final. Ocağın en iyileri ve Baş Yeniçeri.",
                    names = new[] { "Acemi Oğlan", "Yeniçeri Neferi", "Solak", "Odabaşı", "Baş Yeniçeri" },
                    health = 280f, healthStep = 25f, damage = 14f, damageStep = 1f,
                    telegraph = 0.65f, strike = 0.28f, minCombo = 2, maxCombo = 4,
                    block = 0.45f, armor = 0.15f, guard = 110f, idleMin = 1.1f, idleMax = 2f, heavyChance = 0.25f
                }
            };

            ChapterDefinition[] chapters = new ChapterDefinition[specs.Length];
            for (int c = 0; c < specs.Length; c++) chapters[c] = BuildChapter(specs[c], c, c == specs.Length - 1);

            // ---------------------------------------------------------------- Veritabanı
            GameDatabase database = ScriptableObject.CreateInstance<GameDatabase>();
            database.chapters = chapters;
            database.items = items.ToArray();
            database.startingWeapon = starter;
            database.startingShield = starterShield;
            database.legendaryPackItems = new ItemDefinition[] { legendary };
            AssetDatabase.CreateAsset(database, DatabasePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = database;

            EditorUtility.DisplayDialog(
                "Sword Duel",
                "İçerik Assets/GameData altına üretildi.\n\n" +
                "Yapılacaklar:\n" +
                "1) GameDatabase'i GameSession bileşenine atayın.\n" +
                "2) Rakip asset'lerine prefab atayın (Baş Yeniçeri: JanissaryBossAI'lı prefab).\n" +
                "3) İsterseniz ikonları ve silah modellerini ekleyin.",
                "Tamam");
        }

        // ------------------------------------------------------------------ Üreticiler

        private static ChapterDefinition BuildChapter(ChapterSpec spec, int chapterIndex, bool isFinalChapter)
        {
            OpponentDefinition[] opponents = new OpponentDefinition[spec.names.Length];

            for (int i = 0; i < spec.names.Length; i++)
            {
                bool boss = i == spec.names.Length - 1;
                int globalIndex = chapterIndex * spec.names.Length + i;

                OpponentDefinition opponent = ScriptableObject.CreateInstance<OpponentDefinition>();
                opponent.id = spec.id + "_" + (i + 1);
                opponent.displayName = spec.names[i];
                opponent.isBoss = boss;
                opponent.maxHealth = (spec.health + spec.healthStep * i) * (boss ? 1.4f : 1f);
                opponent.armor = Mathf.Min(0.6f, spec.armor + (spec.armor > 0f ? 0.03f * i : 0f));
                opponent.guardDurability = spec.guard * (boss ? 1.3f : 1f);

                opponent.silverReward = Mathf.RoundToInt((80 + 40 * globalIndex) * (boss ? 2.5f : 1f));
                opponent.xpReward = Mathf.RoundToInt((40 + 15 * globalIndex) * (boss ? 2.5f : 1f));
                opponent.goldReward = boss ? 5 * (chapterIndex + 1) : 0;

                bool noBlock = spec.block <= 0f;
                opponent.tuning = new EnemyTuning
                {
                    baseDamage = spec.damage + spec.damageStep * i,
                    shieldDamage = 18f + 2f * globalIndex * 0.5f,
                    telegraphTime = Mathf.Max(0.4f, spec.telegraph - 0.02f * i),
                    strikeTime = spec.strike,
                    comboGap = spec.strike * 0.6f,
                    idleMin = spec.idleMin,
                    idleMax = spec.idleMax,
                    recoverTime = boss ? 0.6f : 0.8f,
                    minCombo = spec.minCombo,
                    maxCombo = spec.maxCombo + (boss ? 1 : 0),
                    heavyChance = spec.heavyChance + (boss ? 0.1f : 0f),
                    blockChance = noBlock ? 0f : spec.block + (boss ? 0.1f : 0f),
                    adaptiveBlockPerHit = noBlock ? 0f : 0.08f,
                    maxBlockChance = noBlock ? 0f : 0.9f
                };

                // Büyük final: Baş Yeniçeri kendi prefab'ındaki JanissaryBossAI ayarlarını kullanır.
                if (isFinalChapter && boss)
                {
                    opponent.overrideTuning = false;
                    opponent.maxHealth = 0f;
                    opponent.guardDurability = 140f;
                    opponent.silverReward = 3000;
                    opponent.goldReward = 50;
                }

                AssetDatabase.CreateAsset(opponent, OpponentsFolder + "/" + opponent.id + ".asset");
                opponents[i] = opponent;
            }

            ChapterDefinition chapter = ScriptableObject.CreateInstance<ChapterDefinition>();
            chapter.id = spec.id;
            chapter.title = spec.title;
            chapter.description = spec.description;
            chapter.opponents = opponents;
            chapter.playerShieldDisabled = spec.shieldDisabled;
            chapter.medalGoldReward = 20 + 10 * chapterIndex;
            AssetDatabase.CreateAsset(chapter, ChaptersFolder + "/" + spec.id + ".asset");
            return chapter;
        }

        private static WeaponDefinition Weapon(
            List<ItemDefinition> items, string id, string displayName, string description, WeaponClass weaponClass,
            float damage, float speed, float critChance, float critDamage, float bleedDps, float bleedDuration,
            float guardDamage, float armorPenetration, int silver, int gold, int level, bool iapOnly)
        {
            WeaponDefinition weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            weapon.weaponClass = weaponClass;
            weapon.damageMultiplier = damage;
            weapon.attackSpeed = speed;
            weapon.critChanceBonus = critChance;
            weapon.critDamageMultiplier = critDamage;
            weapon.bleedDps = bleedDps;
            weapon.bleedDuration = bleedDuration;
            weapon.guardDamage = guardDamage;
            weapon.armorPenetration = armorPenetration;
            weapon.iapOnly = iapOnly;
            Register(items, weapon, id, displayName, description, silver, gold, level);
            return weapon;
        }

        private static ShieldDefinition Shield(
            List<ItemDefinition> items, string id, string displayName, string description,
            float durabilityBonus, float parryWindowBonus, int silver, int level)
        {
            ShieldDefinition shield = ScriptableObject.CreateInstance<ShieldDefinition>();
            shield.durabilityBonus = durabilityBonus;
            shield.parryWindowBonus = parryWindowBonus;
            Register(items, shield, id, displayName, description, silver, 0, level);
            return shield;
        }

        private static void Armor(
            List<ItemDefinition> items, string id, string displayName, string description, ArmorSlot slot,
            float healthBonus, float damageReduction, int silver, int level)
        {
            ArmorDefinition armor = ScriptableObject.CreateInstance<ArmorDefinition>();
            armor.slot = slot;
            armor.healthBonus = healthBonus;
            armor.damageReduction = damageReduction;
            Register(items, armor, id, displayName, description, silver, 0, level);
        }

        private static void Potion(
            List<ItemDefinition> items, string id, string displayName, string description, PotionType type, int silver)
        {
            PotionDefinition potion = ScriptableObject.CreateInstance<PotionDefinition>();
            potion.potionType = type;
            Register(items, potion, id, displayName, description, silver, 0, 1);
        }

        private static void Register(
            List<ItemDefinition> items, ItemDefinition item, string id, string displayName, string description,
            int silver, int gold, int level)
        {
            item.id = id;
            item.displayName = displayName;
            item.description = description;
            item.priceSilver = silver;
            item.priceGold = gold;
            item.requiredLevel = level;
            AssetDatabase.CreateAsset(item, ItemsFolder + "/" + id + ".asset");
            items.Add(item);
        }
    }
}
