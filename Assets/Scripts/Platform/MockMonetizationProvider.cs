using System;
using System.Collections;
using UnityEngine;

namespace SwordDuel.Platform
{
    /// <summary>
    /// SDK'sız ortamlar için sağlayıcı. Editörde reklam ve satın almayı başarılı sayarak
    /// akışı test ettirir. Gerçek bir build'de SDK tanımlı değilse "simulateSuccess" kapalı
    /// oluşturulur: reklam hazır görünmez, hiçbir ödül veya ürün bedavaya verilmez.
    /// </summary>
    public class MockMonetizationProvider : IMonetizationProvider
    {
        private readonly bool _simulateSuccess;
        private MonetizationConfig _config;
        private Action<string> _onProductGranted;

        public MockMonetizationProvider(bool simulateSuccess)
        {
            _simulateSuccess = simulateSuccess;
        }

        public string Name { get { return _simulateSuccess ? "Mock (editör)" : "Yok"; } }
        public bool IsInitialized { get; private set; }
        public bool SupportsIap { get { return _simulateSuccess; } }
        public bool IsRewardedReady { get { return IsInitialized && _simulateSuccess; } }

        public void Initialize(MonetizationConfig config, Action<string> onProductGranted, Action<bool> onInitialized)
        {
            _config = config;
            _onProductGranted = onProductGranted;
            IsInitialized = true;
            if (onInitialized != null) onInitialized(true);
        }

        public void ShowRewarded(RewardedPlacement placement, Action<bool> onCompleted)
        {
            if (!IsRewardedReady)
            {
                if (onCompleted != null) onCompleted(false);
                return;
            }

            Debug.Log("[Mock] Ödüllü reklam: " + placement);
            _config.host.StartCoroutine(Delay(0.5f, () => { if (onCompleted != null) onCompleted(true); }));
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (!_simulateSuccess)
            {
                if (onClosed != null) onClosed();
                return;
            }

            Debug.Log("[Mock] Geçiş reklamı");
            _config.host.StartCoroutine(Delay(0.3f, onClosed));
        }

        public void Purchase(string productId, Action<bool> onCompleted)
        {
            if (!_simulateSuccess)
            {
                if (onCompleted != null) onCompleted(false);
                return;
            }

            Debug.Log("[Mock] Satın alma: " + productId);
            if (_onProductGranted != null) _onProductGranted(productId);
            if (onCompleted != null) onCompleted(true);
        }

        public void RestorePurchases() { }

        public string GetLocalizedPrice(string productId)
        {
            return _simulateSuccess ? "₺--,--" : string.Empty;
        }

        public void GameplayStart() { }
        public void GameplayStop() { }
        public void HappyTime() { }

        private static IEnumerator Delay(float seconds, Action then)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (then != null) then();
        }
    }
}
