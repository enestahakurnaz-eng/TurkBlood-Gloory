using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.Combat
{
    /// <summary>
    /// "ŞİMDİ SALDIR!" ceza penceresi. Açıkken oyuncunun her isabeti kritiktir.
    /// Düşman, kombosu tamamen savunulduğunda veya parry yediğinde açar.
    /// </summary>
    public class PunishWindow : MonoBehaviour
    {
        [Tooltip("Pencere açıkken isabetlere uygulanan ek hasar çarpanı.")]
        [SerializeField] private float critMultiplier = 1.75f;

        private float _timer;

        public bool IsOpen { get; private set; }
        public float CritMultiplier { get { return critMultiplier; } }

        public void Open(float duration)
        {
            if (duration <= 0f) return;
            IsOpen = true;
            _timer = duration;
            GameEvents.RaisePunishWindowOpened(duration);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _timer = 0f;
            GameEvents.RaisePunishWindowClosed();
        }

        private void Update()
        {
            if (!IsOpen) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f) Close();
        }
    }
}
