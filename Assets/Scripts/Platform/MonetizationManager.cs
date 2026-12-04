using System;
using SwordDuel.Core;
using SwordDuel.Data;
using SwordDuel.Progression;
using UnityEngine;

namespace SwordDuel.Platform
{
    /// <summary>
    /// Oyunun reklam ve satın alma için konuştuğu tek nokta.
    /// Platforma göre sağlayıcı seçer:
    ///   WebGL  + CRAZYGAMES_SDK                 -> CrazyGamesProvider
    ///   Android + GOOGLE_MOBILE_ADS / UNITY_IAP -> AndroidMonetizationProvider
    ///   Editör                                  -> MockMonetizationProvider (her şey başarılı)
    ///   Diğer                                   -> MockMonetizationProvider (her şey kapalı)
    /// GameSession ile aynı kalıcı nesneye eklenebilir.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class MonetizationManager : MonoBehaviour
    {
        public static MonetizationManager Instance { get; private set; }

        [SerializeField] private MonetizationConfig config = new MonetizationConfig();
        [Tooltip("Kaç maçta bir geçiş reklamı gösterilsin.")]
        [SerializeField] private int interstitialEveryNMatches = 2;

        /// <summary>Reklamsız veya paket satın alındığında / geri yüklendiğinde.</summary>
        public event Action PurchasesChanged;

        private IMonetizationProvider _provider;
        private bool _adBreakActive;
        private bool _audioWasPaused;

        public bool IsInitialized { get { return _provider != null && _provider.IsInitialized; } }
        public bool IsRewardedReady { get { return IsInitialized && !_adBreakActive && _provider.IsRewardedReady; } }
        public bool SupportsIap { get { return _provider != null && _provider.SupportsIap; } }
        public string ProviderName { get { return _provider != null ? _provider.Name : string.Empty; } }
        public string RemoveAdsProductId { get { return config.removeAdsProductId; } }
        public string LegendaryPackProductId { get { return config.legendaryPackProductId; } }

        private static PlayerProfile Profile
        {
            get { return GameSession.Instance != null ? GameSession.Instance.Profile : null; }
        }

        public bool NoAds { get { return Profile != null && Profile.NoAds; } }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // GameSession ile aynı nesnedeyse nesneyi o yok eder; yalnızca bu bileşeni kaldır.
                Destroy(this);
                return;
            }

            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);

            config.host = this;
            _provider = CreateProvider();
        }

        private void Start()
        {
            if (Instance != this) return;
            _provider.Initialize(config, HandleProductGranted, ok =>
            {
                if (!ok) Debug.LogWarning("MonetizationManager: " + _provider.Name + " başlatılamadı.");
            });
        }

        private void OnEnable()
        {
            GameEvents.DuelStarted += HandleDuelStarted;
            GameEvents.DuelEnded += HandleDuelEnded;
        }

        private void OnDisable()
        {
            GameEvents.DuelStarted -= HandleDuelStarted;
            GameEvents.DuelEnded -= HandleDuelEnded;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static IMonetizationProvider CreateProvider()
        {
#if UNITY_EDITOR
            return new MockMonetizationProvider(true);
#elif UNITY_WEBGL && CRAZYGAMES_SDK
            return new CrazyGamesProvider();
#elif UNITY_ANDROID && (GOOGLE_MOBILE_ADS || UNITY_IAP)
            return new AndroidMonetizationProvider();
#else
            return new MockMonetizationProvider(false);
#endif
        }

        // ------------------------------------------------------------------ Reklamlar

        /// <summary>
        /// Ödüllü reklam gösterir. onResult(true) yalnızca reklam sonuna kadar izlendiyse gelir;
        /// ödülü çağıran taraf verir (2'ye katlama, günlük sandık, kılıç bileme).
        /// </summary>
        public void ShowRewarded(RewardedPlacement placement, Action<bool> onResult)
        {
            if (!IsRewardedReady)
            {
                if (onResult != null) onResult(false);
                return;
            }

            BeginAdBreak();
            _provider.ShowRewarded(placement, ok =>
            {
                EndAdBreak();
                if (onResult != null) onResult(ok);
            });
        }

        /// <summary>
        /// Maçlar arası geçiş reklamı. "Reklamları Kaldır" alınmışsa veya sıra gelmemişse
        /// hiçbir şey göstermeden devam eder. onDone her durumda bir kez çağrılır.
        /// </summary>
        public void ShowInterstitialIfDue(Action onDone)
        {
            PlayerProfile profile = Profile;
            bool due = IsInitialized && !_adBreakActive && profile != null && !profile.NoAds
                       && profile.TickInterstitialCounter(interstitialEveryNMatches);

            if (!due)
            {
                if (onDone != null) onDone();
                return;
            }

            BeginAdBreak();
            _provider.ShowInterstitial(() =>
            {
                EndAdBreak();
                if (onDone != null) onDone();
            });
        }

        private void BeginAdBreak()
        {
            _adBreakActive = true;
            _audioWasPaused = AudioListener.pause;
            AudioListener.pause = true;
            if (TimeController.Instance != null) TimeController.Instance.SetPaused(true);
        }

        private void EndAdBreak()
        {
            _adBreakActive = false;
            AudioListener.pause = _audioWasPaused;
            if (TimeController.Instance != null) TimeController.Instance.SetPaused(false);
        }

        // ------------------------------------------------------------------ Satın alma (Android)

        public void BuyRemoveAds(Action<bool> onResult)
        {
            Purchase(config.removeAdsProductId, onResult);
        }

        public void BuyLegendaryYataganPack(Action<bool> onResult)
        {
            Purchase(config.legendaryPackProductId, onResult);
        }

        public void RestorePurchases()
        {
            if (SupportsIap) _provider.RestorePurchases();
        }

        public string GetLocalizedPrice(string productId)
        {
            return SupportsIap ? _provider.GetLocalizedPrice(productId) : string.Empty;
        }

        private void Purchase(string productId, Action<bool> onResult)
        {
            if (!SupportsIap)
            {
                if (onResult != null) onResult(false);
                return;
            }

            _provider.Purchase(productId, onResult);
        }

        /// <summary>Mağaza bir ürünü teslim ettiğinde (yeni satın alma veya geri yükleme) içeriği verir.</summary>
        private void HandleProductGranted(string productId)
        {
            GameSession session = GameSession.Instance;
            if (session == null) return;

            PlayerProfile profile = session.Profile;
            GameDatabase db = session.Database;

            if (productId == config.removeAdsProductId)
            {
                profile.SetNoAds();
            }
            else if (productId == config.legendaryPackProductId)
            {
                // Eşyalar her teslimde yeniden verilebilir (zaten varsa değişmez);
                // altın gibi tüketilebilir içerik yalnızca ilk teslimde verilir.
                bool firstTime = profile.MarkProductGranted(productId);

                if (db.legendaryPackItems != null)
                {
                    for (int i = 0; i < db.legendaryPackItems.Length; i++)
                        profile.GrantItem(db.legendaryPackItems[i], firstTime);
                }

                if (firstTime) profile.AddCurrency(0, db.legendaryPackGold);
            }
            else
            {
                Debug.LogWarning("MonetizationManager: bilinmeyen ürün: " + productId);
                return;
            }

            if (PurchasesChanged != null) PurchasesChanged();
        }

        // ------------------------------------------------------------------ Oynanış sinyalleri

        private void HandleDuelStarted()
        {
            if (IsInitialized) _provider.GameplayStart();
        }

        private void HandleDuelEnded(bool playerWon)
        {
            if (!IsInitialized) return;
            _provider.GameplayStop();
            if (playerWon) _provider.HappyTime();
        }
    }
}
