using System.Collections;
using SwordDuel.AI;
using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.Combat
{
    /// <summary>
    /// Özel yetenek: Osmanlı Tokadı (Şok Darbesi).
    /// Öfke barı doluyken ağır çekimde rakibin gardını düşürür ve sersemletir.
    /// Sıralama gerçek zamanla işler, böylece ağır çekim ve hit-stop'tan etkilenmez.
    /// </summary>
    public class OsmanliTokadi : MonoBehaviour
    {
        [SerializeField] private float damage = 35f;
        [Tooltip("Rakibin gardı düşük ve sersemlemiş kaldığı süre (oyun saniyesi).")]
        [SerializeField] private float stunDuration = 3f;

        [Header("Ağır Çekim")]
        [Range(0.05f, 1f)]
        [SerializeField] private float slowMoScale = 0.2f;
        [Tooltip("Tokadın inmesine kadar geçen gerçek süre (sn).")]
        [SerializeField] private float windupRealtime = 0.6f;
        [Tooltip("Darbeden sonra ağır çekimin sürdüğü gerçek süre (sn).")]
        [SerializeField] private float aftermathRealtime = 0.5f;

        public bool IsRunning { get; private set; }

        public bool TryExecute(PlayerCombatController player, EnemyAIController enemy, RageSystem rage)
        {
            if (IsRunning || player == null || enemy == null || rage == null) return false;
            if (enemy.IsDead || player.IsDead) return false;
            if (!rage.Consume()) return false;

            StartCoroutine(Routine(player, enemy));
            return true;
        }

        private IEnumerator Routine(PlayerCombatController player, EnemyAIController enemy)
        {
            IsRunning = true;
            player.BeginSpecial();
            GameEvents.RaiseSpecialStarted();

            TimeController time = TimeController.Instance;
            if (time != null) time.SetSlowMotion(slowMoScale, windupRealtime + aftermathRealtime + 1f);

            yield return new WaitForSecondsRealtime(windupRealtime);

            // Hit-stop ve sarsıntı, HitResolved olayı üzerinden VFX katmanında tetiklenir.
            enemy.ApplyShockBlow(damage, stunDuration);

            yield return new WaitForSecondsRealtime(aftermathRealtime);

            if (time != null) time.ClearSlowMotion();
            player.EndSpecial();
            GameEvents.RaiseSpecialEnded();
            IsRunning = false;
        }

        private void OnDisable()
        {
            // Rutin yarıda kesilirse zaman ölçeği takılı kalmasın.
            if (!IsRunning) return;
            IsRunning = false;
            if (TimeController.Instance != null) TimeController.Instance.ClearSlowMotion();
            GameEvents.RaiseSpecialEnded();
        }
    }
}
