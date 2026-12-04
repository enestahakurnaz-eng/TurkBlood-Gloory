using UnityEngine;

namespace SwordDuel.Data
{
    /// <summary>Kalkan. Sipahi Kalkanı parry zamanlama penceresini genişletir.</summary>
    [CreateAssetMenu(menuName = "Sword Duel/Kalkan", fileName = "Shield_")]
    public class ShieldDefinition : ItemDefinition
    {
        [Header("Kalkan")]
        public float durabilityBonus = 0f;
        [Tooltip("Parry penceresine eklenen süre (sn).")]
        public float parryWindowBonus = 0f;

        public override ItemKind Kind { get { return ItemKind.Shield; } }

        public override string StatSummary
        {
            get
            {
                string text = "Dayanıklılık +" + Mathf.RoundToInt(durabilityBonus);
                if (parryWindowBonus > 0f)
                    text += "  Parry Penceresi +" + Mathf.RoundToInt(parryWindowBonus * 1000f) + " ms";
                return text;
            }
        }
    }
}
