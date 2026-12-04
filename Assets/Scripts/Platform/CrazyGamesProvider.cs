// CrazyGames Unity SDK v3 sarmalayıcısı.
// Etkinleştirmek için: SDK paketini kurun ve WebGL için Scripting Define Symbols'a
// CRAZYGAMES_SDK ekleyin. Tanım yoksa bu dosya derlenmez ve proje SDK'sız da açılır.
#if UNITY_WEBGL && CRAZYGAMES_SDK
using System;
using CrazyGames;
using UnityEngine;

namespace SwordDuel.Platform
{
    public class CrazyGamesProvider : IMonetizationProvider
    {
        private bool _adInProgress;

        public string Name { get { return "CrazyGames"; } }
        public bool IsInitialized { get; private set; }
        public bool SupportsIap { get { return false; } } // CrazyGames sürümünde IAP yok
        public bool IsRewardedReady { get { return IsInitialized && !_adInProgress; } }

        public void Initialize(MonetizationConfig config, Action<string> onProductGranted, Action<bool> onInitialized)
        {
            if (!CrazySDK.IsAvailable)
            {
                Debug.LogWarning("CrazyGamesProvider: SDK bu ortamda kullanılamıyor.");
                if (onInitialized != null) onInitialized(false);
                return;
            }

            CrazySDK.Init(() =>
            {
                IsInitialized = true;
                if (onInitialized != null) onInitialized(true);
            });
        }

        public void ShowRewarded(RewardedPlacement placement, Action<bool> onCompleted)
        {
            if (!IsRewardedReady)
            {
                if (onCompleted != null) onCompleted(false);
                return;
            }

            _adInProgress = true;
            CrazySDK.Ad.RequestAd(
                CrazyAdType.Rewarded,
                () => { },
                (error) =>
                {
                    // Reklam yok, adblock veya hata: ödül verilmez.
                    _adInProgress = false;
                    Debug.LogWarning("CrazyGamesProvider: ödüllü reklam hatası: " + error);
                    if (onCompleted != null) onCompleted(false);
                },
                () =>
                {
                    _adInProgress = false;
                    if (onCompleted != null) onCompleted(true);
                });
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (!IsInitialized || _adInProgress)
            {
                if (onClosed != null) onClosed();
                return;
            }

            // Midgame reklam sıklığını (yaklaşık 3 dakikada bir) SDK kendisi sınırlar;
            // gösterilmediğinde hata geri çağrısı gelir ve oyun devam eder.
            _adInProgress = true;
            CrazySDK.Ad.RequestAd(
                CrazyAdType.Midgame,
                () => { },
                (error) =>
                {
                    _adInProgress = false;
                    if (onClosed != null) onClosed();
                },
                () =>
                {
                    _adInProgress = false;
                    if (onClosed != null) onClosed();
                });
        }

        public void Purchase(string productId, Action<bool> onCompleted)
        {
            if (onCompleted != null) onCompleted(false);
        }

        public void RestorePurchases() { }

        public string GetLocalizedPrice(string productId)
        {
            return string.Empty;
        }

        public void GameplayStart()
        {
            if (IsInitialized) CrazySDK.Game.GameplayStart();
        }

        public void GameplayStop()
        {
            if (IsInitialized) CrazySDK.Game.GameplayStop();
        }

        public void HappyTime()
        {
            if (IsInitialized) CrazySDK.Game.HappyTime();
        }
    }
}
#endif
