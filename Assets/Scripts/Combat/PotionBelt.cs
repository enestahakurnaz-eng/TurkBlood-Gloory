using System;
using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.Combat
{
    public enum PotionType
    {
        Health = 0,
        Rage = 1,
        ShieldRestore = 2
    }

    /// <summary>İksir stoğunun sahibi (PlayerProfile uygular). Combat katmanı kayıt sistemini tanımaz.</summary>
    public interface IPotionInventory
    {
        int GetPotionCount(PotionType type);
        bool ConsumePotion(PotionType type);
    }

    /// <summary>
    /// Dövüş içi 3 iksir: Can, Öfke, Kalkan Yenileme. Oyuncu nesnesine eklenir.
    /// Klavyede 1 / 2 / 3, mobilde PotionBarUI butonları.
    /// </summary>
    public class PotionBelt : MonoBehaviour
    {
        [SerializeField] private PlayerCombatController player;
        [Range(0f, 1f)]
        [SerializeField] private float healFraction = 0.35f;
        [Range(0f, 1f)]
        [SerializeField] private float rageFraction = 0.5f;
        [Tooltip("İki iksir arasında beklenmesi gereken süre (sn).")]
        [SerializeField] private float cooldown = 1.5f;

        [SerializeField] private KeyCode healthKey = KeyCode.Alpha1;
        [SerializeField] private KeyCode rageKey = KeyCode.Alpha2;
        [SerializeField] private KeyCode shieldKey = KeyCode.Alpha3;

        public event Action Changed;

        private IPotionInventory _inventory;
        private float _readyAt;

        public void Bind(IPotionInventory inventory)
        {
            _inventory = inventory;
            Changed?.Invoke();
        }

        public int GetCount(PotionType type)
        {
            return _inventory != null ? _inventory.GetPotionCount(type) : 0;
        }

        private void Update()
        {
            if (Input.GetKeyDown(healthKey)) Use(PotionType.Health);
            if (Input.GetKeyDown(rageKey)) Use(PotionType.Rage);
            if (Input.GetKeyDown(shieldKey)) Use(PotionType.ShieldRestore);
        }

        /// <summary>İksiri kullanır. Etkisi olmayacaksa (can dolu vb.) stok harcanmaz.</summary>
        public bool Use(PotionType type)
        {
            if (_inventory == null || player == null || player.IsDead) return false;
            if (InputManager.Instance == null || !InputManager.Instance.InputEnabled) return false; // düello dışında kullanılmaz
            if (Time.unscaledTime < _readyAt) return false;
            if (_inventory.GetPotionCount(type) <= 0) return false;

            bool useful;
            switch (type)
            {
                case PotionType.Health:
                    useful = player.Health < player.MaxHealth;
                    break;
                case PotionType.Rage:
                    useful = !player.Rage.IsFull;
                    break;
                default:
                    useful = !player.Shield.IsDisabled &&
                             (player.Shield.IsBroken || player.Shield.Normalized < 1f);
                    break;
            }

            if (!useful || !_inventory.ConsumePotion(type)) return false;

            switch (type)
            {
                case PotionType.Health: player.Heal(player.MaxHealth * healFraction); break;
                case PotionType.Rage: player.Rage.AddFraction(rageFraction); break;
                default: player.Shield.RestoreFull(); break;
            }

            _readyAt = Time.unscaledTime + cooldown;
            Changed?.Invoke();
            return true;
        }
    }
}
