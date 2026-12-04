using UnityEngine;

namespace SwordDuel.Data
{
    public enum ArmorSlot
    {
        Helmet,
        Armor
    }

    /// <summary>Miğfer ve gövde zırhı.</summary>
    [CreateAssetMenu(menuName = "Sword Duel/Zırh veya Miğfer", fileName = "Armor_")]
    public class ArmorDefinition : ItemDefinition
    {
        [Header("Zırh")]
        public ArmorSlot slot = ArmorSlot.Armor;
        public float healthBonus = 0f;
        [Range(0f, 0.4f)] public float damageReduction = 0f;

        public override ItemKind Kind
        {
            get { return slot == ArmorSlot.Helmet ? ItemKind.Helmet : ItemKind.Armor; }
        }

        public override string StatSummary
        {
            get { return "Can +" + Mathf.RoundToInt(healthBonus) + "  Hasar Azaltma " + Percent(damageReduction); }
        }
    }
}
