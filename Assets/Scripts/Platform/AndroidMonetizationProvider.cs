// Google Play sarmalayıcısı: AdMob (ödüllü + geçiş reklamı) ve Unity IAP (klasik 4.x API).
// Etkinleştirmek için Android Scripting Define Symbols'a ekleyin:
//   GOOGLE_MOBILE_ADS  -> Google Mobile Ads Unity eklentisi kuruluysa
//   UNITY_IAP          -> com.unity.purchasing paketi kuruluysa
// İkisi birbirinden bağımsızdır; tanımlı olmayan bölüm derlenmez.
#if UNITY_ANDROID && (GOOGLE_MOBILE_ADS || UNITY_IAP)
using System;
using System.Collections;
using UnityEngine;
#if GOOGLE_MOBILE_ADS
using GoogleMobileAds.Api;
#endif
#if UNITY_IAP
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;
#endif

namespace SwordDuel.Platform
{
    public class AndroidMonetizationProvider : IMonetizationProvider
#if UNITY_IAP
        , IDetailedStoreListener
#endif
    {
        private MonetizationConfig _config;
        private Action<string> _onProductGranted;

        public string Name { get { return "Google Play"; } }
        public bool IsInitialized { get; private set; }

        public void Initialize(MonetizationConfig config, Action<string> onProductGranted, Action<bool> onInitialized)
        {
            _config = config;
            _onProductGranted = onProductGranted;

            InitializeIap();
            InitializeAds(() =>
            {
                IsInitialized = true;
                if (onInitialized != null) onInitialized(true);
            });
        }

        public void GameplayStart() { }
        public void GameplayStop() { }
        public void HappyTime() { }

        // ================================================================== AdMob
#if GOOGLE_MOBILE_ADS
        private RewardedAd _rewarded;
        private InterstitialAd _interstitial;
        private bool _rewardEarned;
        private Action<bool> _rewardedCallback;
        private Action _interstitialCallback;

        public bool IsRewardedReady { get { return _rewarded != null && _rewarded.CanShowAd(); } }

        private void InitializeAds(Action done)
        {
            // Reklam olayları Unity ana iş parçacığında gelsin (aksi halde Unity API çağrıları çöker).
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.Initialize((InitializationStatus status) =>
            {
                LoadRewarded();
                LoadInterstitial();
                done();
            });
        }

        private void LoadRewarded()
        {
            if (_rewarded != null)
            {
                _rewarded.Destroy();
                _rewarded = null;
            }

            RewardedAd.Load(_config.androidRewardedAdUnitId, new AdRequest(), (RewardedAd ad, LoadAdError error) =>
            {
                if (error != null || ad == null)
                {
                    Debug.LogWarning("AdMob: ödüllü reklam yüklenemedi: " + error);
                    _config.host.StartCoroutine(Delay(30f, LoadRewarded));
                    return;
                }

                _rewarded = ad;
                ad.OnAdFullScreenContentClosed += () =>
                {
                    // Ödül bildirimi kapanıştan hemen sonra gelebilir; kısa bir pay bırak.
                    _config.host.StartCoroutine(Delay(0.3f, FinishRewarded));
                };
                ad.OnAdFullScreenContentFailed += (AdError adError) =>
                {
                    Debug.LogWarning("AdMob: ödüllü reklam gösterilemedi: " + adError);
                    FinishRewarded();
                };
            });
        }

        public void ShowRewarded(RewardedPlacement placement, Action<bool> onCompleted)
        {
            if (!IsRewardedReady || _rewardedCallback != null)
            {
                if (onCompleted != null) onCompleted(false);
                return;
            }

            _rewardEarned = false;
            _rewardedCallback = onCompleted;
            _rewarded.Show((Reward reward) => { _rewardEarned = true; });
        }

        private void FinishRewarded()
        {
            Action<bool> callback = _rewardedCallback;
            _rewardedCallback = null;
            bool earned = _rewardEarned;
            _rewardEarned = false;

            LoadRewarded(); // bir reklam yalnızca bir kez gösterilebilir
            if (callback != null) callback(earned);
        }

        private void LoadInterstitial()
        {
            if (_interstitial != null)
            {
                _interstitial.Destroy();
                _interstitial = null;
            }

            InterstitialAd.Load(_config.androidInterstitialAdUnitId, new AdRequest(), (InterstitialAd ad, LoadAdError error) =>
            {
                if (error != null || ad == null)
                {
                    Debug.LogWarning("AdMob: geçiş reklamı yüklenemedi: " + error);
                    return;
                }

                _interstitial = ad;
                ad.OnAdFullScreenContentClosed += FinishInterstitial;
                ad.OnAdFullScreenContentFailed += (AdError adError) => { FinishInterstitial(); };
            });
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (_interstitial == null || !_interstitial.CanShowAd())
            {
                if (_interstitial == null) LoadInterstitial();
                if (onClosed != null) onClosed();
                return;
            }

            _interstitialCallback = onClosed;
            _interstitial.Show();
        }

        private void FinishInterstitial()
        {
            Action callback = _interstitialCallback;
            _interstitialCallback = null;

            LoadInterstitial();
            if (callback != null) callback();
        }
#else
        public bool IsRewardedReady { get { return false; } }

        private void InitializeAds(Action done) { done(); }

        public void ShowRewarded(RewardedPlacement placement, Action<bool> onCompleted)
        {
            if (onCompleted != null) onCompleted(false);
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (onClosed != null) onClosed();
        }
#endif

        // ================================================================== Unity IAP
#if UNITY_IAP
        private IStoreController _store;
        private Action<bool> _purchaseCallback;
        private string _pendingProductId;

        public bool SupportsIap { get { return true; } }

        private void InitializeIap()
        {
            ConfigurationBuilder builder = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());
            builder.AddProduct(_config.removeAdsProductId, ProductType.NonConsumable);
            builder.AddProduct(_config.legendaryPackProductId, ProductType.NonConsumable);
            UnityPurchasing.Initialize(this, builder);
        }

        public void Purchase(string productId, Action<bool> onCompleted)
        {
            if (_store == null || _purchaseCallback != null)
            {
                if (onCompleted != null) onCompleted(false);
                return;
            }

            Product product = _store.products.WithID(productId);
            if (product == null || !product.availableToPurchase)
            {
                if (onCompleted != null) onCompleted(false);
                return;
            }

            _purchaseCallback = onCompleted;
            _pendingProductId = productId;
            _store.InitiatePurchase(product);
        }

        /// <summary>
        /// Google Play, sahip olunan kalıcı ürünleri başlatma sırasında ProcessPurchase ile
        /// kendiliğinden yeniden teslim eder; ayrı bir geri yükleme çağrısı gerekmez.
        /// </summary>
        public void RestorePurchases() { }

        public string GetLocalizedPrice(string productId)
        {
            if (_store == null) return string.Empty;
            Product product = _store.products.WithID(productId);
            return product != null ? product.metadata.localizedPriceString : string.Empty;
        }

        public void OnInitialized(IStoreController controller, IExtensionProvider extensions)
        {
            _store = controller;
        }

        public void OnInitializeFailed(InitializationFailureReason error)
        {
            Debug.LogWarning("IAP: başlatılamadı: " + error);
        }

        public void OnInitializeFailed(InitializationFailureReason error, string message)
        {
            Debug.LogWarning("IAP: başlatılamadı: " + error + " " + message);
        }

        public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs purchaseEvent)
        {
            string id = purchaseEvent.purchasedProduct.definition.id;

            // İçeriği MonetizationManager verir (tekrar teslimde iki kez vermemeyi o garanti eder).
            if (_onProductGranted != null) _onProductGranted(id);
            CompletePurchase(id, true);
            return PurchaseProcessingResult.Complete;
        }

        public void OnPurchaseFailed(Product product, PurchaseFailureReason failureReason)
        {
            Debug.LogWarning("IAP: satın alma başarısız: " + failureReason);
            CompletePurchase(product != null ? product.definition.id : _pendingProductId, false);
        }

        public void OnPurchaseFailed(Product product, PurchaseFailureDescription failureDescription)
        {
            Debug.LogWarning("IAP: satın alma başarısız: " + failureDescription.reason + " " + failureDescription.message);
            CompletePurchase(product != null ? product.definition.id : _pendingProductId, false);
        }

        private void CompletePurchase(string productId, bool success)
        {
            if (_purchaseCallback == null || productId != _pendingProductId) return;

            Action<bool> callback = _purchaseCallback;
            _purchaseCallback = null;
            _pendingProductId = null;
            callback(success);
        }
#else
        public bool SupportsIap { get { return false; } }

        private void InitializeIap() { }

        public void Purchase(string productId, Action<bool> onCompleted)
        {
            if (onCompleted != null) onCompleted(false);
        }

        public void RestorePurchases() { }

        public string GetLocalizedPrice(string productId)
        {
            return string.Empty;
        }
#endif

        private static IEnumerator Delay(float seconds, Action then)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (then != null) then();
        }
    }
}
#endif
