using SwordDuel.Combat;
using UnityEngine;

namespace SwordDuel.Data
{
    /// <summary>Dövüş içi iksir. Satın alınca stok bir artar; etkisi PotionBelt üzerinde ayarlanır.</summary>
    [CreateAssetMenu(menuName = "Sword Duel/İksir", fileName = "Potion_")]
    public class PotionDefinition : ItemDefinition
    {
        [Header("İksir")]
        public PotionType potionType = PotionType.Health;
        public int maxStack = 9;

        public override ItemKind Kind { get { return ItemKind.Potion; } }

        public override string StatSummary
        {
            get
            {
                switch (potionType)
                {
                    case PotionType.Health: return "Dövüşte can yeniler";
                    case PotionType.Rage: return "Öfke barını doldurur";
                    default: return "Kalkanı onarır ve doldurur";
                }
            }
        }
    }
}
