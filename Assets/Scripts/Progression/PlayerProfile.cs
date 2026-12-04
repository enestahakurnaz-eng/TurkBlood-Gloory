using System;
using SwordDuel.Combat;
using SwordDuel.Data;
using UnityEngine;

namespace SwordDuel.Progression
{
    public enum StatType
    {
        Strength,   // Güç
        Agility,    // Çeviklik
        Endurance   // Dayanıklılık
    }

    /// <summary>
    /// Kayıt verisinin üzerindeki oyun mantığı: seviye, statlar, ekonomi, envanter,
    /// iksirler, günlük bonuslar ve dövüş değerlerinin hesabı. Her değişiklik kaydedilir.
    /// </summary>
    public class PlayerProfile : IPotionInventory
    {
        // Stat puanı başına kazanımlar
        private const float DamagePerStrength = 0.03f;
        private const float GuardDamagePerStrength = 0.02f;
        private const float SpeedPerAgility = 0.015f;
        private const float MaxAgilitySpeedBonus = 0.4f;
        private const float CritPerAgility = 0.01f;
        private const float MaxCritChance = 0.6f;
        private const float HealthPerEndurance = 8f;
        private const float ShieldPerEndurance = 4f;
        private const float HealthPerLevel = 5f;
        private const float MaxDamageReduction = 0.6f;

        private readonly SaveData _data;
        private readonly GameDatabase _db;
        private readonly Action _save;

        /// <summary>Herhangi bir değer değişince tetiklenir; arayüzler bununla yenilenir.</summary>
        public event Action Changed;
        public event Action<int> LeveledUp;

        public PlayerProfile(SaveData data, GameDatabase database, Action save)
        {
            _data = data;
            _db = database;
            _save = save;
            EnsureDefaults();
        }

        public int Level { get { return _data.level; } }
        public int Xp { get { return _data.xp; } }
        public int XpToNextLevel { get { return _db.XpForLevel(_data.level); } }
        public bool IsMaxLevel { get { return _data.level >= _db.maxLevel; } }
        public int Silver { get { return _data.silver; } }
        public int Gold { get { return _data.gold; } }
        public int StatPoints { get { return _data.statPoints; } }
        public bool NoAds { get { return _data.noAds; } }
        public int SharpenFightsLeft { get { return _data.sharpenFightsLeft; } }

        public float MasterVolume
        {
            get { return _data.masterVolume; }
            set
            {
                _data.masterVolume = Mathf.Clamp01(value);
                Commit();
            }
        }

        private void EnsureDefaults()
        {
            if (_data.initialized) return;

            _data.initialized = true;
            _data.silver = _db.startingSilver;
            _data.healthPotions = _db.startingHealthPotions;

            if (_db.startingWeapon != null)
            {
                AddOwned(_db.startingWeapon.id);
                _data.equippedWeapon = _db.startingWeapon.id;
            }

            if (_db.startingShield != null)
            {
                AddOwned(_db.startingShield.id);
                _data.equippedShield = _db.startingShield.id;
            }

            _save();
        }

        private void Commit()
        {
            _save();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ Ekonomi

        public void AddCurrency(int silver, int gold)
        {
            if (silver <= 0 && gold <= 0) return;
            _data.silver += Mathf.Max(0, silver);
            _data.gold += Mathf.Max(0, gold);
            Commit();
        }

        public bool CanAfford(int silver, int gold)
        {
            return _data.silver >= silver && _data.gold >= gold;
        }

        private bool TrySpend(int silver, int gold)
        {
            if (!CanAfford(silver, gold)) return false;
            _data.silver -= silver;
            _data.gold -= gold;
            return true;
        }

        // ------------------------------------------------------------------ Seviye ve statlar

        public void AddXp(int amount)
        {
            if (amount <= 0 || IsMaxLevel) return;

            _data.xp += amount;
            bool leveled = false;

            while (!IsMaxLevel && _data.xp >= XpToNextLevel)
            {
                _data.xp -= XpToNextLevel;
                _data.level++;
                _data.statPoints += _db.statPointsPerLevel;
                leveled = true;
            }

            if (IsMaxLevel) _data.xp = 0;

            Commit();
            if (leveled) LeveledUp?.Invoke(_data.level);
        }

        public int GetStat(StatType type)
        {
            switch (type)
            {
                case StatType.Strength: return _data.strength;
                case StatType.Agility: return _data.agility;
                default: return _data.endurance;
            }
        }

        public bool AllocateStat(StatType type)
        {
            if (_data.statPoints <= 0) return false;

            _data.statPoints--;
            switch (type)
            {
                case StatType.Strength: _data.strength++; break;
                case StatType.Agility: _data.agility++; break;
                default: _data.endurance++; break;
            }

            Commit();
            return true;
        }

        // ------------------------------------------------------------------ Envanter

        public bool Owns(ItemDefinition item)
        {
            return item != null && _data.ownedItems.Contains(item.id);
        }

        private void AddOwned(string id)
        {
            if (!string.IsNullOrEmpty(id) && !_data.ownedItems.Contains(id)) _data.ownedItems.Add(id);
        }

        public bool CanBuy(ItemDefinition item)
        {
            if (item == null || item.iapOnly) return false;
            if (_data.level < item.requiredLevel) return false;
            if (!CanAfford(item.priceSilver, item.priceGold)) return false;

            PotionDefinition potion = item as PotionDefinition;
            if (potion != null) return GetPotionCount(potion.potionType) < potion.maxStack;

            return !Owns(item);
        }

        /// <summary>Gümüş / altın ile satın alır. Ekipman ilk alındığında otomatik kuşanılmaz.</summary>
        public bool Buy(ItemDefinition item)
        {
            if (!CanBuy(item)) return false;
            if (!TrySpend(item.priceSilver, item.priceGold)) return false;

            PotionDefinition potion = item as PotionDefinition;
            if (potion != null) AddPotionInternal(potion.potionType, 1);
            else AddOwned(item.id);

            Commit();
            return true;
        }

        /// <summary>Ücretsiz verir (IAP paketi, ödül). Zaten varsa bir şey yapmaz.</summary>
        public void GrantItem(ItemDefinition item, bool equip)
        {
            if (item == null) return;

            PotionDefinition potion = item as PotionDefinition;
            if (potion != null)
            {
                AddPotionInternal(potion.potionType, 1);
            }
            else
            {
                AddOwned(item.id);
                if (equip) SetEquipped(item);
            }

            Commit();
        }

        public bool Equip(ItemDefinition item)
        {
            if (item == null || !item.IsEquippable || !Owns(item)) return false;
            SetEquipped(item);
            Commit();
            return true;
        }

        private void SetEquipped(ItemDefinition item)
        {
            switch (item.Kind)
            {
                case ItemKind.Weapon: _data.equippedWeapon = item.id; break;
                case ItemKind.Shield: _data.equippedShield = item.id; break;
                case ItemKind.Helmet: _data.equippedHelmet = item.id; break;
                case ItemKind.Armor: _data.equippedArmor = item.id; break;
            }
        }

        public bool IsEquipped(ItemDefinition item)
        {
            if (item == null) return false;
            switch (item.Kind)
            {
                case ItemKind.Weapon: return _data.equippedWeapon == item.id;
                case ItemKind.Shield: return _data.equippedShield == item.id;
                case ItemKind.Helmet: return _data.equippedHelmet == item.id;
                case ItemKind.Armor: return _data.equippedArmor == item.id;
                default: return false;
            }
        }

        public WeaponDefinition EquippedWeapon { get { return _db.FindItem<WeaponDefinition>(_data.equippedWeapon); } }
        public ShieldDefinition EquippedShield { get { return _db.FindItem<ShieldDefinition>(_data.equippedShield); } }
        public ArmorDefinition EquippedHelmet { get { return _db.FindItem<ArmorDefinition>(_data.equippedHelmet); } }
        public ArmorDefinition EquippedArmor { get { return _db.FindItem<ArmorDefinition>(_data.equippedArmor); } }

        // ------------------------------------------------------------------ İksirler

        public int GetPotionCount(PotionType type)
        {
            switch (type)
            {
                case PotionType.Health: return _data.healthPotions;
                case PotionType.Rage: return _data.ragePotions;
                default: return _data.shieldPotions;
            }
        }

        public bool ConsumePotion(PotionType type)
        {
            if (GetPotionCount(type) <= 0) return false;
            AddPotionInternal(type, -1);
            Commit();
            return true;
        }

        private void AddPotionInternal(PotionType type, int delta)
        {
            switch (type)
            {
                case PotionType.Health: _data.healthPotions = Mathf.Max(0, _data.healthPotions + delta); break;
                case PotionType.Rage: _data.ragePotions = Mathf.Max(0, _data.ragePotions + delta); break;
                default: _data.shieldPotions = Mathf.Max(0, _data.shieldPotions + delta); break;
            }
        }

        // ------------------------------------------------------------------ Günlük sandık ve kılıç bileme

        public TimeSpan TimeUntilDailyChest
        {
            get
            {
                if (_data.lastDailyChestTicks <= 0) return TimeSpan.Zero;

                DateTime next = new DateTime(_data.lastDailyChestTicks, DateTimeKind.Utc)
                    .AddHours(_db.dailyChestCooldownHours);
                TimeSpan left = next - DateTime.UtcNow;

                // Cihaz saati geri alınmışsa bekleme süresi bir tam periyodu aşamaz.
                TimeSpan max = TimeSpan.FromHours(_db.dailyChestCooldownHours);
                if (left > max) left = max;
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }

        public bool CanClaimDailyChest { get { return TimeUntilDailyChest <= TimeSpan.Zero; } }

        public bool ClaimDailyChest()
        {
            if (!CanClaimDailyChest) return false;
            _data.lastDailyChestTicks = DateTime.UtcNow.Ticks;
            _data.silver += _db.dailyChestSilver;
            _data.gold += _db.dailyChestGold;
            Commit();
            return true;
        }

        public void ActivateSharpen()
        {
            _data.sharpenFightsLeft = _db.sharpenFights;
            Commit();
        }

        public void ConsumeSharpenFight()
        {
            if (_data.sharpenFightsLeft <= 0) return;
            _data.sharpenFightsLeft--;
            Commit();
        }

        // ------------------------------------------------------------------ Para kazanma durumu

        public void SetNoAds()
        {
            if (_data.noAds) return;
            _data.noAds = true;
            Commit();
        }

        /// <summary>Bir ürünün içeriği yalnızca bir kez verilsin diye işaretler. İlk seferde true döner.</summary>
        public bool MarkProductGranted(string productId)
        {
            if (_data.grantedProducts.Contains(productId)) return false;
            _data.grantedProducts.Add(productId);
            Commit();
            return true;
        }

        /// <summary>Geçiş reklamı sayacı. Sıra geldiyse sayacı sıfırlar ve true döner.</summary>
        public bool TickInterstitialCounter(int everyNMatches)
        {
            _data.matchesSinceInterstitial++;
            bool due = _data.matchesSinceInterstitial >= Mathf.Max(1, everyNMatches);
            if (due) _data.matchesSinceInterstitial = 0;
            _save();
            return due;
        }

        // ------------------------------------------------------------------ Dövüş değerleri

        /// <summary>Seviye + stat puanları + kuşanılan ekipman + kılıç bileme bonusu.</summary>
        public PlayerCombatStats ComputeStats()
        {
            PlayerCombatStats s = PlayerCombatStats.Default;

            // Seviye ve statlar
            s.maxHealth += (_data.level - 1) * HealthPerLevel + _data.endurance * HealthPerEndurance;
            s.shieldDurability += _data.endurance * ShieldPerEndurance;
            s.damageMultiplier *= 1f + _data.strength * DamagePerStrength;
            s.guardDamage *= 1f + _data.strength * GuardDamagePerStrength;
            s.attackSpeed *= 1f + Mathf.Min(MaxAgilitySpeedBonus, _data.agility * SpeedPerAgility);
            s.critChance += _data.agility * CritPerAgility;

            WeaponDefinition weapon = EquippedWeapon;
            if (weapon != null)
            {
                s.damageMultiplier *= weapon.damageMultiplier;
                s.attackSpeed *= weapon.attackSpeed;
                s.critChance += weapon.critChanceBonus;
                s.critDamageMultiplier *= weapon.critDamageMultiplier;
                s.bleedDps = weapon.bleedDps;
                s.bleedDuration = weapon.bleedDuration;
                s.guardDamage *= weapon.guardDamage / 10f; // 10 = temel gard hasarı
                s.armorPenetration = weapon.armorPenetration;
            }

            ShieldDefinition shield = EquippedShield;
            if (shield != null)
            {
                s.shieldDurability += shield.durabilityBonus;
                s.parryWindowBonus += shield.parryWindowBonus;
            }

            ArmorDefinition helmet = EquippedHelmet;
            if (helmet != null)
            {
                s.maxHealth += helmet.healthBonus;
                s.damageReduction += helmet.damageReduction;
            }

            ArmorDefinition armor = EquippedArmor;
            if (armor != null)
            {
                s.maxHealth += armor.healthBonus;
                s.damageReduction += armor.damageReduction;
            }

            if (_data.sharpenFightsLeft > 0) s.damageMultiplier *= 1f + _db.sharpenDamageBonus;

            s.critChance = Mathf.Clamp(s.critChance, 0f, MaxCritChance);
            s.damageReduction = Mathf.Clamp(s.damageReduction, 0f, MaxDamageReduction);
            return s;
        }
    }
}
