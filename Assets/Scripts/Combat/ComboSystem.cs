using System;
using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.Combat
{
    /// <summary>
    /// Ardışık isabetleri sayar, hasar çarpanını ve seyirci tezahüratını üretir.
    /// Her criticalEvery'inci isabet kritik vuruştur (varsayılan: 3 Hit Combo).
    /// </summary>
    public class ComboSystem : MonoBehaviour
    {
        [Serializable]
        public struct CheerTier
        {
            public int hits;
            public string text;
        }

        [Tooltip("İki isabet arasında geçebilecek en uzun süre (sn).")]
        [SerializeField] private float comboWindow = 1.4f;
        [SerializeField] private float multiplierPerHit = 0.15f;
        [SerializeField] private float maxMultiplier = 2.5f;
        [SerializeField] private int criticalEvery = 3;
        [SerializeField] private float criticalMultiplier = 2f;

        [SerializeField] private CheerTier[] cheers =
        {
            new CheerTier { hits = 3, text = "Muazzam!" },
            new CheerTier { hits = 6, text = "Destansı!" },
            new CheerTier { hits = 9, text = "Efsanevi!" },
            new CheerTier { hits = 12, text = "Yenilmez!" }
        };

        private float _timer;

        public int Count { get; private set; }
        public float CriticalMultiplier { get { return criticalMultiplier; } }

        /// <summary>Bir sonraki isabete uygulanacak çarpan.</summary>
        public float Multiplier
        {
            get { return Mathf.Min(maxMultiplier, 1f + Count * multiplierPerHit); }
        }

        public bool IsNextHitCritical
        {
            get { return criticalEvery > 0 && (Count + 1) % criticalEvery == 0; }
        }

        public void RegisterHit()
        {
            Count++;
            _timer = comboWindow;
            GameEvents.RaiseComboChanged(Count, Multiplier);

            for (int i = 0; i < cheers.Length; i++)
            {
                if (cheers[i].hits == Count)
                {
                    GameEvents.RaiseCrowdCheer(cheers[i].text, i);
                    break;
                }
            }
        }

        public void Break()
        {
            if (Count == 0) return;
            Count = 0;
            _timer = 0f;
            GameEvents.RaiseComboChanged(0, 1f);
        }

        private void Update()
        {
            if (Count == 0) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f) Break();
        }
    }
}
