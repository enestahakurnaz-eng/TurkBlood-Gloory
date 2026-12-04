using SwordDuel.AI;
using UnityEngine;

namespace SwordDuel.Data
{
    /// <summary>
    /// Hikâye modundaki tek bir rakip. Prefab görseli ve AI bileşenini taşır;
    /// buradaki değerler EnemyAIController.Configure ile prefab'ın üzerine yazılır.
    /// </summary>
    [CreateAssetMenu(menuName = "Sword Duel/Rakip", fileName = "Opponent_")]
    public class OpponentDefinition : ScriptableObject
    {
        [Header("Kimlik")]
        public string id;
        public string displayName;
        public bool isBoss;
        public Sprite portrait;

        [Header("Prefab")]
        [Tooltip("EnemyAIController (veya JanissaryBossAI) taşıyan prefab. Boşsa sahnedeki yedek rakip kullanılır.")]
        public EnemyAIController prefab;

        [Header("Dövüş Değerleri")]
        [Tooltip("0 ise prefab'daki can korunur.")]
        public float maxHealth = 120f;
        [Tooltip("Kapalıysa prefab'daki ayarlar korunur (ör. Baş Yeniçeri).")]
        public bool overrideTuning = true;
        public EnemyTuning tuning = new EnemyTuning();
        [Range(0f, 0.8f)] public float armor = 0f;
        [Tooltip("Gard dayanıklılığı. 0 = kırılmaz gard.")]
        public float guardDurability = 60f;

        [Header("Ödüller")]
        public int silverReward = 100;
        public int goldReward = 0;
        public int xpReward = 50;
    }
}
