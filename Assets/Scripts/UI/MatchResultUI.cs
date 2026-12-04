using System.Collections;
using SwordDuel.Core;
using SwordDuel.Platform;
using SwordDuel.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>
    /// Maç sonu ekranı: kazanılan gümüş / altın / XP, Yenilmezlik Madalyası,
    /// "Ödülü 2'ye Katla (Reklam İzle)" butonu ve Devam.
    /// Bu bileşen her zaman aktif bir nesnede durmalı; "panel" ayrı bir çocuk nesnedir.
    /// </summary>
    public class MatchResultUI : MonoBehaviour
    {
        [SerializeField] private MatchRewardController rewards;
        [SerializeField] private DuelManager duelManager;

        [Header("Panel")]
        [SerializeField] private GameObject panel;
        [Tooltip("Bitiş ağır çekimi oynasın diye panelden önceki bekleme (gerçek sn).")]
        [SerializeField] private float showDelay = 2f;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text rewardText;
        [SerializeField] private TMP_Text extraText;

        [Header("Butonlar")]
        [SerializeField] private Button doubleButton;
        [SerializeField] private Button continueButton;

        [Header("Metinler")]
        [SerializeField] private string victoryTitle = "ZAFER!";
        [SerializeField] private string defeatTitle = "YENİLDİN";
        [SerializeField] private string medalLabel = "YENİLMEZLİK MADALYASI kazanıldı!";
        [SerializeField] private string chapterDoneLabel = "Bölüm tamamlandı!";
        [SerializeField] private string storyDoneLabel = "Baş Yeniçeri'yi yendin. Meydan senin!";
        [SerializeField] private string levelUpLabel = "Seviye atladın!";
        [SerializeField] private string doubledLabel = "Ödül ikiye katlandı!";

        private bool _shown;
        private bool _busy;

        private void Awake()
        {
            if (panel != null) panel.SetActive(false);
            if (doubleButton != null) doubleButton.onClick.AddListener(HandleDouble);
            if (continueButton != null) continueButton.onClick.AddListener(HandleContinue);
        }

        private void OnEnable()
        {
            if (rewards != null) rewards.ResultReady += HandleResult;
        }

        private void OnDisable()
        {
            if (rewards != null) rewards.ResultReady -= HandleResult;
        }

        private void HandleResult(MatchResult result)
        {
            if (_shown)
            {
                Render(result); // ödül katlandı: rakamları güncelle
                return;
            }

            _shown = true;
            StartCoroutine(ShowRoutine());
        }

        private IEnumerator ShowRoutine()
        {
            yield return new WaitForSecondsRealtime(showDelay);
            if (panel != null) panel.SetActive(true);
            Render(rewards.Result);
        }

        private void Render(MatchResult result)
        {
            if (titleText != null) titleText.text = result.won ? victoryTitle : defeatTitle;

            if (rewardText != null)
            {
                string text = "+" + result.silver.ToString("N0") + " Gümüş";
                if (result.gold > 0) text += "\n+" + result.gold.ToString("N0") + " Altın";
                text += "\n+" + result.xp.ToString("N0") + " XP";
                rewardText.text = text;
            }

            if (extraText != null)
            {
                string extra = string.Empty;
                if (result.story.storyCompleted) extra += storyDoneLabel + "\n";
                else if (result.story.chapterCompleted) extra += chapterDoneLabel + "\n";
                if (result.story.medalEarned) extra += medalLabel + "\n";
                if (result.leveledUp) extra += levelUpLabel + "\n";
                if (result.doubled) extra += doubledLabel;
                extraText.text = extra.TrimEnd('\n');
            }

            RefreshDoubleButton();
        }

        private void RefreshDoubleButton()
        {
            if (doubleButton == null) return;

            MonetizationManager monetization = MonetizationManager.Instance;
            bool available = rewards != null && rewards.CanDouble && monetization != null;

            // Zaten katlandıysa veya reklam altyapısı yoksa buton hiç görünmez.
            doubleButton.gameObject.SetActive(available);
            if (available) doubleButton.interactable = !_busy && monetization.IsRewardedReady;
        }

        private void Update()
        {
            // Reklam sonradan yüklenebilir; panel açıkken butonu güncel tut.
            if (panel != null && panel.activeSelf && !_busy) RefreshDoubleButton();
        }

        private void HandleDouble()
        {
            MonetizationManager monetization = MonetizationManager.Instance;
            if (_busy || monetization == null || rewards == null || !rewards.CanDouble) return;

            _busy = true;
            monetization.ShowRewarded(RewardedPlacement.DoubleReward, watched =>
            {
                _busy = false;
                if (watched) rewards.DoubleReward(); // ResultReady yeniden gelir ve ekranı günceller
                else RefreshDoubleButton();
            });
        }

        private void HandleContinue()
        {
            if (_busy) return;
            _busy = true;

            MonetizationManager monetization = MonetizationManager.Instance;
            if (monetization != null) monetization.ShowInterstitialIfDue(ReturnToHub);
            else ReturnToHub();
        }

        private void ReturnToHub()
        {
            if (duelManager != null) duelManager.Restart();
        }
    }
}
