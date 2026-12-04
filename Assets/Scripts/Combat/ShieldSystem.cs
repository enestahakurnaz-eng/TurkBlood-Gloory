using System;
using UnityEngine;

namespace SwordDuel.Combat
{
    /// <summary>
    /// Kalkan dayanıklılığı. Bloklanan her darbe dayanıklılığı düşürür;
    /// sıfırlanınca kalkan kırılır ve brokenDuration boyunca kullanılamaz.
    /// Bölüm kuralıyla (Edirne Er Meydanı) tamamen devre dışı bırakılabilir.
    /// </summary>
    public class ShieldSystem : MonoBehaviour
    {
        [SerializeField] private float maxDurability = 100f;
        [Tooltip("Kalkan kırıldığında savunmasız kalınan süre (sn).")]
        [SerializeField] private float brokenDuration = 2f;
        [Tooltip("Kırılma sonrası kalkanın geri geldiği doluluk oranı.")]
        [Range(0.1f, 1f)]
        [SerializeField] private float restoreFraction = 0.5f;
        [Tooltip("Son bloktan sonra yenilenmenin başlaması için geçen süre (sn).")]
        [SerializeField] private float regenDelay = 2.5f;
        [SerializeField] private float regenPerSecond = 8f;

        public event Action<float> DurabilityChanged; // 0-1
        public event Action Broken;
        public event Action Restored;

        private float _brokenTimer;
        private float _lastAbsorbTime = -999f;

        public float Durability { get; private set; }
        public float Normalized { get { return maxDurability > 0f ? Durability / maxDurability : 0f; } }
        public bool IsBroken { get; private set; }
        public bool IsDisabled { get; private set; }
        public bool IsUsable { get { return !IsBroken && !IsDisabled; } }
        public float BrokenDuration { get { return brokenDuration; } }

        private void Awake()
        {
            Durability = maxDurability;
        }

        /// <summary>Ekipmandan gelen azami dayanıklılığı uygular ve kalkanı doldurur.</summary>
        public void Configure(float newMaxDurability)
        {
            maxDurability = Mathf.Max(1f, newMaxDurability);
            if (IsDisabled) return;
            IsBroken = false;
            Durability = maxDurability;
            DurabilityChanged?.Invoke(Normalized);
        }

        /// <summary>Kalkanı düello boyunca kapatır veya geri açar.</summary>
        public void SetDisabled(bool disabled)
        {
            IsDisabled = disabled;
            IsBroken = false;
            Durability = disabled ? 0f : maxDurability;
            DurabilityChanged?.Invoke(Normalized);
        }

        /// <summary>Kalkan Yenileme İksiri: kırıksa onarır ve tamamen doldurur.</summary>
        public bool RestoreFull()
        {
            if (IsDisabled) return false;
            if (!IsBroken && Durability >= maxDurability) return false;

            bool wasBroken = IsBroken;
            IsBroken = false;
            Durability = maxDurability;
            DurabilityChanged?.Invoke(Normalized);
            if (wasBroken) Restored?.Invoke();
            return true;
        }

        /// <summary>Bir darbeyi emer. Kalkan bu darbeyle kırıldıysa true döner.</summary>
        public bool Absorb(float shieldDamage)
        {
            if (!IsUsable) return true;

            _lastAbsorbTime = Time.time;
            Durability = Mathf.Max(0f, Durability - Mathf.Max(0f, shieldDamage));
            DurabilityChanged?.Invoke(Normalized);

            if (Durability > 0f) return false;

            IsBroken = true;
            _brokenTimer = brokenDuration;
            Broken?.Invoke();
            return true;
        }

        private void Update()
        {
            if (IsDisabled) return;

            if (IsBroken)
            {
                _brokenTimer -= Time.deltaTime;
                if (_brokenTimer <= 0f)
                {
                    IsBroken = false;
                    Durability = maxDurability * restoreFraction;
                    _lastAbsorbTime = Time.time;
                    DurabilityChanged?.Invoke(Normalized);
                    Restored?.Invoke();
                }
                return;
            }

            if (Durability < maxDurability && Time.time - _lastAbsorbTime >= regenDelay)
            {
                Durability = Mathf.Min(maxDurability, Durability + regenPerSecond * Time.deltaTime);
                DurabilityChanged?.Invoke(Normalized);
            }
        }
    }
}
