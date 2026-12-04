using System;
using UnityEngine;

namespace SwordDuel.Core
{
    /// <summary>
    /// Dövüş mantığını VFX ve UI'dan ayıran statik olay hattı.
    /// Combat/AI yayınlar; VFX/UI yalnızca dinler.
    /// </summary>
    public static class GameEvents
    {
        public static event Action DuelStarted;
        public static event Action<bool> DuelEnded;                    // true = oyuncu kazandı
        public static event Action<HitInfo> HitResolved;
        public static event Action<int, float> ComboChanged;           // sayı, çarpan
        public static event Action<string, int> CrowdCheer;            // metin, seviye
        public static event Action<float> PunishWindowOpened;          // süre
        public static event Action PunishWindowClosed;
        public static event Action<SwipeDirection, float, bool> Telegraph; // yön, süre, ağır mı
        public static event Action TelegraphCleared;
        public static event Action SpecialStarted;
        public static event Action SpecialEnded;
        public static event Action<int> BossPhaseChanged;

        public static void RaiseDuelStarted() { DuelStarted?.Invoke(); }
        public static void RaiseDuelEnded(bool playerWon) { DuelEnded?.Invoke(playerWon); }
        public static void RaiseHitResolved(HitInfo info) { HitResolved?.Invoke(info); }
        public static void RaiseComboChanged(int count, float multiplier) { ComboChanged?.Invoke(count, multiplier); }
        public static void RaiseCrowdCheer(string text, int tier) { CrowdCheer?.Invoke(text, tier); }
        public static void RaisePunishWindowOpened(float duration) { PunishWindowOpened?.Invoke(duration); }
        public static void RaisePunishWindowClosed() { PunishWindowClosed?.Invoke(); }
        public static void RaiseTelegraph(SwipeDirection dir, float duration, bool heavy) { Telegraph?.Invoke(dir, duration, heavy); }
        public static void RaiseTelegraphCleared() { TelegraphCleared?.Invoke(); }
        public static void RaiseSpecialStarted() { SpecialStarted?.Invoke(); }
        public static void RaiseSpecialEnded() { SpecialEnded?.Invoke(); }
        public static void RaiseBossPhaseChanged(int phase) { BossPhaseChanged?.Invoke(phase); }

        /// <summary>Domain reload kapalıyken eski abonelikler kalmasın.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            DuelStarted = null;
            DuelEnded = null;
            HitResolved = null;
            ComboChanged = null;
            CrowdCheer = null;
            PunishWindowOpened = null;
            PunishWindowClosed = null;
            Telegraph = null;
            TelegraphCleared = null;
            SpecialStarted = null;
            SpecialEnded = null;
            BossPhaseChanged = null;
        }
    }
}
