using System;

namespace SwordDuel.Combat
{
    /// <summary>
    /// Seviye, stat puanları ve ekipmandan hesaplanan dövüş değerleri.
    /// Progression katmanı üretir, PlayerCombatController.ApplyStats ile uygulanır.
    /// </summary>
    [Serializable]
    public struct PlayerCombatStats
    {
        public float maxHealth;
        public float damageMultiplier;
        public float attackSpeed;          // 1 = normal; yüksek = daha hızlı kaydırma tepkisi
        public float critChance;           // 0-1: kombo dışı rastgele kritik şansı
        public float critDamageMultiplier; // kritiklere ek çarpan
        public float bleedDps;
        public float bleedDuration;
        public float guardDamage;          // rakibin gardına / kalkanına verilen hasar
        public float armorPenetration;     // 0-1
        public float parryWindowBonus;     // saniye
        public float shieldDurability;
        public float damageReduction;      // 0-1

        public static PlayerCombatStats Default
        {
            get
            {
                return new PlayerCombatStats
                {
                    maxHealth = 100f,
                    damageMultiplier = 1f,
                    attackSpeed = 1f,
                    critChance = 0f,
                    critDamageMultiplier = 1f,
                    bleedDps = 0f,
                    bleedDuration = 0f,
                    guardDamage = 10f,
                    armorPenetration = 0f,
                    parryWindowBonus = 0f,
                    shieldDurability = 100f,
                    damageReduction = 0f
                };
            }
        }
    }
}
