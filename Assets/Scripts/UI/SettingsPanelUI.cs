using SwordDuel.Platform;
using SwordDuel.Progression;
using SwordDuel.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>
    /// Ayarlar sekmesi: ses, stilize darbe efektleri (PEGI 12 seçeneği) ve
    /// yalnızca IAP destekleyen platformda görünen "Reklamları Kaldır" bölümü.
    /// </summary>
    public class SettingsPanelUI : MonoBehaviour
    {
        [Header("Genel")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Toggle stylizedImpactsToggle;
        [SerializeField] private ImpactVFXManager impactVfx;

        [Header("Satın Alma (Android)")]
        [Tooltip("IAP olmayan platformlarda (CrazyGames) tamamen gizlenir.")]
        [SerializeField] private GameObject iapSection;
        [SerializeField] private Button removeAdsButton;
        [SerializeField] private TMP_Text removeAdsLabel;
        [SerializeField] private Button restoreButton;
        [SerializeField] private string removeAdsFormat = "Reklamları Kaldır  {0}";
        [SerializeField] private string removeAdsOwnedLabel = "Reklamlar Kaldırıldı";

        private bool _wired;

        private void OnEnable()
        {
            if (!_wired)
            {
                _wired = true;
                if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(HandleVolumeChanged);
                if (stylizedImpactsToggle != null) stylizedImpactsToggle.onValueChanged.AddListener(HandleStylizedChanged);
                if (removeAdsButton != null) removeAdsButton.onClick.AddListener(HandleRemoveAds);
                if (restoreButton != null) restoreButton.onClick.AddListener(HandleRestore);
            }

            GameSession session = GameSession.Instance;
            if (session != null && volumeSlider != null) volumeSlider.SetValueWithoutNotify(session.Profile.MasterVolume);
            if (impactVfx != null && stylizedImpactsToggle != null)
                stylizedImpactsToggle.SetIsOnWithoutNotify(impactVfx.StylizedImpactsEnabled);

            if (MonetizationManager.Instance != null) MonetizationManager.Instance.PurchasesChanged += RefreshIap;
            RefreshIap();
        }

        private void OnDisable()
        {
            if (MonetizationManager.Instance != null) MonetizationManager.Instance.PurchasesChanged -= RefreshIap;
        }

        private void HandleVolumeChanged(float value)
        {
            AudioListener.volume = value;
            if (GameSession.Instance != null) GameSession.Instance.Profile.MasterVolume = value;
        }

        private void HandleStylizedChanged(bool value)
        {
            if (impactVfx != null) impactVfx.StylizedImpactsEnabled = value;
        }

        private void HandleRemoveAds()
        {
            if (MonetizationManager.Instance != null) MonetizationManager.Instance.BuyRemoveAds(null);
        }

        private void HandleRestore()
        {
            if (MonetizationManager.Instance != null) MonetizationManager.Instance.RestorePurchases();
        }

        private void RefreshIap()
        {
            MonetizationManager monetization = MonetizationManager.Instance;
            bool supported = monetization != null && monetization.SupportsIap;

            if (iapSection != null) iapSection.SetActive(supported);
            if (!supported) return;

            bool owned = monetization.NoAds;
            if (removeAdsButton != null) removeAdsButton.interactable = !owned;
            if (removeAdsLabel != null)
            {
                removeAdsLabel.text = owned
                    ? removeAdsOwnedLabel
                    : string.Format(removeAdsFormat, monetization.GetLocalizedPrice(monetization.RemoveAdsProductId));
            }
        }
    }
}
