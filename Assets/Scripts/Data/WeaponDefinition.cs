using System.Text;
using UnityEngine;

namespace SwordDuel.Data
{
    public enum WeaponClass
    {
        Kilic,    // başlangıç kılıcı
        Yatagan,  // çok hızlı, yüksek kritik + kanama
        Semsir,   // hızlı, yüksek kritik hasarı + kanama
        Sesper,   // altı dilimli gürz: yavaş, gard / kalkan eritir
        Teber     // muhafız baltası: yüksek zırh delme
    }

    [CreateAssetMenu(menuName = "Sword Duel/Silah", fileName = "Weapon_")]
    public class WeaponDefinition : ItemDefinition
    {
        [Header("Silah")]
        public WeaponClass weaponClass = WeaponClass.Kilic;
        public float damageMultiplier = 1f;
        [Tooltip("Kaydırma tepki hızı. 1 = normal, 1.25 = %25 daha hızlı, 0.75 = ağır silah.")]
        public float attackSpeed = 1f;
        [Range(0f, 0.5f)] public float critChanceBonus = 0f;
        public float critDamageMultiplier = 1f;

        [Header("Kanama (kritik isabette)")]
        public float bleedDps = 0f;
        public float bleedDuration = 0f;

        [Header("Gard ve Zırh")]
        [Tooltip("Rakip blokladığında gardına verilen hasar.")]
        public float guardDamage = 10f;
        [Range(0f, 1f)] public float armorPenetration = 0f;

        [Header("Görsel")]
        [Tooltip("Oyuncunun silah yuvasına yerleştirilecek model (isteğe bağlı).")]
        public GameObject prefab;

        public override ItemKind Kind { get { return ItemKind.Weapon; } }

        public override string StatSummary
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("Hasar ").Append(SignedPercent(damageMultiplier));
                sb.Append("  Hız ").Append(SignedPercent(attackSpeed));
                if (critChanceBonus > 0f) sb.Append("  Kritik +").Append(Percent(critChanceBonus));
                if (bleedDps > 0f) sb.Append("  Kanama ").Append(Mathf.RoundToInt(bleedDps * bleedDuration));
                if (guardDamage > 10f) sb.Append("  Gard Kırma ").Append(Mathf.RoundToInt(guardDamage));
                if (armorPenetration > 0f) sb.Append("  Zırh Delme ").Append(Percent(armorPenetration));
                return sb.ToString();
            }
        }
    }
}
