using System;
using UnityEngine;

namespace SwordDuel.Combat
{
    /// <summary>Özel yeteneği besleyen öfke barı.</summary>
    public class RageSystem : MonoBehaviour
    {
        [SerializeField] private float maxRage = 100f;
        [Range(0f, 1f)]
        [SerializeField] private float startFraction = 0f;

        public event Action<float> Changed; // 0-1
        public event Action Filled;

        public float Rage { get; private set; }
        public float Normalized { get { return maxRage > 0f ? Rage / maxRage : 0f; } }
        public bool IsFull { get { return Rage >= maxRage; } }

        private void Awake()
        {
            Rage = maxRage * startFraction;
        }

        private void Start()
        {
            Changed?.Invoke(Normalized);
        }

        public void Add(float amount)
        {
            if (amount <= 0f || IsFull) return;

            Rage = Mathf.Min(maxRage, Rage + amount);
            Changed?.Invoke(Normalized);
            if (IsFull) Filled?.Invoke();
        }

        /// <summary>Barın verilen oranı kadar öfke ekler (Öfke İksiri).</summary>
        public void AddFraction(float fraction)
        {
            Add(maxRage * Mathf.Clamp01(fraction));
        }

        /// <summary>Bar doluysa boşaltır ve true döner.</summary>
        public bool Consume()
        {
            if (!IsFull) return false;
            Rage = 0f;
            Changed?.Invoke(0f);
            return true;
        }
    }
}
