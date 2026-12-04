using UnityEngine;

namespace SwordDuel.Data
{
    /// <summary>Bir hikâye bölümü: 4 rakip + sonda Bölüm Sonu Beyi.</summary>
    [CreateAssetMenu(menuName = "Sword Duel/Bölüm", fileName = "Chapter_")]
    public class ChapterDefinition : ScriptableObject
    {
        [Header("Kimlik")]
        public string id;
        public string title;
        [TextArea] public string description;

        [Header("Rakipler (sıralı; sonuncusu Bölüm Sonu Beyi)")]
        public OpponentDefinition[] opponents;

        [Header("Kurallar")]
        [Tooltip("Açıksa oyuncunun kalkanı bu bölümde çalışmaz (Edirne Er Meydanı).")]
        public bool playerShieldDisabled;

        [Header("Arena")]
        [Tooltip("Bölüme özel arena dekoru (isteğe bağlı). Arena kök nesnesinin altına doğar.")]
        public GameObject arenaPrefab;

        [Header("Yenilmezlik Madalyası")]
        [Tooltip("Bölüm hiç yenilmeden bitirilirse verilen altın.")]
        public int medalGoldReward = 20;

        public int OpponentCount { get { return opponents != null ? opponents.Length : 0; } }
    }
}
