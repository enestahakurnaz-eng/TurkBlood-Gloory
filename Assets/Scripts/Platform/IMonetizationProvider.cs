using System;
using UnityEngine;

namespace SwordDuel.Platform
{
    public enum RewardedPlacement
    {
        DoubleReward,  // maç sonu: "Ödülü 2'ye Katla"
        DailyChest,    // ücretsiz günlük sandık
        SharpenBlade   // kılıç bileme bonusu
    }

    [Serializable]
    public class MonetizationConfig
    {
        [Header("Android - AdMob (varsayılanlar Google'ın resmi test kimlikleridir)")]
        public string androidRewardedAdUnitId = "ca-app-pub-3940256099942544/5224354917";
        public string androidInterstitialAdUnitId = "ca-app-pub-3940256099942544/1033173712";

        [Header("Android - Google Play ürün kimlikleri")]
        public string removeAdsProductId = "remove_ads";
        public string legendaryPackProductId = "legendary_yatagan_pack";

        /// <summary>Sağlayıcıların coroutine çalıştırabilmesi için. MonetizationManager doldurur.</summary>
        [NonSerialized] public MonoBehaviour host;
    }

    /// <summary>
    /// Platform SDK'larının arkasına saklandığı tek arayüz. Oyun kodu yalnızca
    /// MonetizationManager ile konuşur; CrazyGames / AdMob / Play Billing ayrıntıları burada kalır.
    /// </summary>
    public interface IMonetizationProvider
    {
        string Name { get; }
        bool IsInitialized { get; }
        bool SupportsIap { get; }
        bool IsRewardedReady { get; }

        /// <param name="onProductGranted">Satın alma veya geri yükleme ile bir ürün teslim edildiğinde çağrılır.</param>
        void Initialize(MonetizationConfig config, Action<string> onProductGranted, Action<bool> onInitialized);

        /// <summary>onCompleted(true) yalnızca reklam sonuna kadar izlendiyse.</summary>
        void ShowRewarded(RewardedPlacement placement, Action<bool> onCompleted);

        void ShowInterstitial(Action onClosed);

        void Purchase(string productId, Action<bool> onCompleted);
        void RestorePurchases();
        string GetLocalizedPrice(string productId);

        // CrazyGames oynanış sinyalleri; diğer platformlarda boş geçilir.
        void GameplayStart();
        void GameplayStop();
        void HappyTime();
    }
}
