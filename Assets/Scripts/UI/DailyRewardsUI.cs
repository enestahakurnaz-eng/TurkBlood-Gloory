using System;
using SwordDuel.Platform;
using SwordDuel.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>
    /// Hub'daki ödüllü reklam tetikleyicileri:
    /// - Ücretsiz Günlük Sandık (gümüş + altın, 24 saatte bir)
    /// - Kılıç Bileme (sonraki birkaç maç için hasar bonusu)
    /// Ödül yalnızca reklam sonuna kadar izlenirse verilir.
    /// </summary>
    public class DailyRewardsUI : MonoBehaviour
    {
        [Header("Günlük Sandık")]
        [SerializeField] private Button chestButton;
        [SerializeField] private TMP_Text chestLabel;
        [SerializeField] private string chestReadyLabel = "Günlük Sandık (Reklam İzle)";
        [SerializeField] private string chestWaitFormat = "Sandık: {0:00}:{1:00}:{2:00}";

        [Header("Kılıç Bileme")]
        [SerializeField] private Button sharpenButton;
        [SerializeField] private TMP_Text sharpenLabel;
        [SerializeField] private string sharpenReadyLabel = "Kılıcı Bile (Reklam İzle)";
        [SerializeField] private string sharpenActiveFormat = "Bileme aktif: {0} maç";

        [SerializeField] private string adNotReadyLabel = "Reklam hazır değil";

        private float _nextRefresh;
        private bool _busy;

        private void Awake()
        {
            if (chestButton != null) chestButton.onClick.AddListener(HandleChest);
            if (sharpenButton != null) sharpenButton.onClick.AddListener(HandleSharpen);
        }

        private void OnEnable()
        {
            _nextRefresh = 0f;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.5f; // geri sayım ve reklam hazır durumu
            Refresh();
        }

        private void Refresh()
        {
            GameSession session = GameSession.Instance;
            if (session == null) return;

            PlayerProfile profile = session.Profile;
            MonetizationManager monetization = MonetizationManager.Instance;
            bool adReady = monetization != null && monetization.IsRewardedReady && !_busy;

            // Sandık
            TimeSpan wait = profile.TimeUntilDailyChest;
            bool chestAvailable = wait <= TimeSpan.Zero;

            if (chestLabel != null)
            {
                if (!chestAvailable) chestLabel.text = string.Format(chestWaitFormat, (int)wait.TotalHours, wait.Minutes, wait.Seconds);
                else chestLabel.text = adReady ? chestReadyLabel : adNotReadyLabel;
            }
            if (chestButton != null) chestButton.interactable = chestAvailable && adReady;

            // Bileme
            bool sharpenActive = profile.SharpenFightsLeft > 0;

            if (sharpenLabel != null)
            {
                if (sharpenActive) sharpenLabel.text = string.Format(sharpenActiveFormat, profile.SharpenFightsLeft);
                else sharpenLabel.text = adReady ? sharpenReadyLabel : adNotReadyLabel;
            }
            if (sharpenButton != null) sharpenButton.interactable = !sharpenActive && adReady;
        }

        private void HandleChest()
        {
            GameSession session = GameSession.Instance;
            MonetizationManager monetization = MonetizationManager.Instance;
            if (_busy || session == null || monetization == null || !session.Profile.CanClaimDailyChest) return;

            _busy = true;
            monetization.ShowRewarded(RewardedPlacement.DailyChest, watched =>
            {
                _busy = false;
                if (watched) session.Profile.ClaimDailyChest();
                Refresh();
            });
        }

        private void HandleSharpen()
        {
            GameSession session = GameSession.Instance;
            MonetizationManager monetization = MonetizationManager.Instance;
            if (_busy || session == null || monetization == null || session.Profile.SharpenFightsLeft > 0) return;

            _busy = true;
            monetization.ShowRewarded(RewardedPlacement.SharpenBlade, watched =>
            {
                _busy = false;
                if (watched) session.Profile.ActivateSharpen(); // Changed olayı oyuncu değerlerini yeniler
                Refresh();
            });
        }
    }
}
