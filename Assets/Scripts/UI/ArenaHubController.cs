using System.Collections;
using SwordDuel.Core;
using SwordDuel.Data;
using SwordDuel.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>
    /// Canlı Arena Hub: oyun açıldığında kamera arenada oyuncuyu ve sıradaki rakibi gösterir.
    /// Ortada "SAVAŞ!" butonu, altta Turnuva / Demirci / Yetenekler / Ayarlar sekmeleri.
    /// SAVAŞ'a basılınca menü kapanır, kamera dövüş açısına kayar ve düello başlar.
    /// DuelManager üzerinde "Auto Start" kapalı olmalıdır.
    /// </summary>
    public class ArenaHubController : MonoBehaviour
    {
        [Header("Akış")]
        [SerializeField] private DuelManager duelManager;
        [SerializeField] private GameObject hubRoot;
        [Tooltip("Dövüş arayüzünün kökü (CombatHUD, butonlar). Hub açıkken gizlenir.")]
        [SerializeField] private GameObject combatHudRoot;
        [SerializeField] private Button fightButton;

        [Header("Sıradaki Rakip")]
        [SerializeField] private TMP_Text chapterTitleText;
        [SerializeField] private TMP_Text opponentNameText;
        [SerializeField] private TMP_Text opponentInfoText;
        [SerializeField] private TMP_Text ruleText;
        [SerializeField] private string bossLabel = "BÖLÜM SONU BEYİ";
        [SerializeField] private string opponentFormat = "Rakip {0} / {1}";
        [SerializeField] private string shieldDisabledLabel = "Bu meydanda kalkan yok: kaçın ve karşıla!";

        [Header("Sekmeler (0 Turnuva, 1 Demirci, 2 Yetenekler, 3 Ayarlar)")]
        [SerializeField] private GameObject[] tabPanels;

        [Header("Kamera")]
        [Tooltip("CameraFeelController'lı kameranın ebeveyni.")]
        [SerializeField] private Transform cameraRig;
        [SerializeField] private Transform hubCameraAnchor;
        [SerializeField] private Transform fightCameraAnchor;
        [SerializeField] private float cameraMoveTime = 1.2f;

        private bool _starting;
        private int _openTab = -1;

        private void Start()
        {
            if (hubRoot != null) hubRoot.SetActive(true);
            if (combatHudRoot != null) combatHudRoot.SetActive(false);
            CloseTabs();

            if (cameraRig != null && hubCameraAnchor != null)
                cameraRig.SetPositionAndRotation(hubCameraAnchor.position, hubCameraAnchor.rotation);

            if (fightButton != null) fightButton.onClick.AddListener(OnFightPressed);

            RefreshOpponent();
        }

        private void OnDestroy()
        {
            if (fightButton != null) fightButton.onClick.RemoveListener(OnFightPressed);
        }

        private void RefreshOpponent()
        {
            GameSession session = GameSession.Instance;
            if (session == null) return;

            ChapterDefinition chapter = session.Story.CurrentChapter;
            OpponentDefinition opponent = session.Story.CurrentOpponent;

            if (chapterTitleText != null) chapterTitleText.text = chapter != null ? chapter.title : string.Empty;
            if (opponentNameText != null) opponentNameText.text = opponent != null ? opponent.displayName : string.Empty;

            if (opponentInfoText != null && chapter != null)
            {
                opponentInfoText.text = opponent != null && opponent.isBoss
                    ? bossLabel
                    : string.Format(opponentFormat, session.Story.OpponentIndex + 1, chapter.OpponentCount);
            }

            if (ruleText != null)
            {
                bool noShield = chapter != null && chapter.playerShieldDisabled;
                ruleText.gameObject.SetActive(noShield);
                ruleText.text = shieldDisabledLabel;
            }
        }

        // ------------------------------------------------------------------ Sekmeler

        /// <summary>Alt sekme butonlarının OnClick'ine indeksle bağlanır. Açık sekmeye tekrar basmak kapatır.</summary>
        public void OpenTab(int index)
        {
            if (_starting || tabPanels == null) return;

            int next = index == _openTab ? -1 : index;
            _openTab = next;

            for (int i = 0; i < tabPanels.Length; i++)
            {
                if (tabPanels[i] != null) tabPanels[i].SetActive(i == next);
            }
        }

        public void CloseTabs()
        {
            _openTab = -1;
            if (tabPanels == null) return;
            for (int i = 0; i < tabPanels.Length; i++)
            {
                if (tabPanels[i] != null) tabPanels[i].SetActive(false);
            }
        }

        // ------------------------------------------------------------------ SAVAŞ!

        private void OnFightPressed()
        {
            if (_starting) return;
            _starting = true;
            StartCoroutine(BeginFightRoutine());
        }

        private IEnumerator BeginFightRoutine()
        {
            CloseTabs();
            if (hubRoot != null) hubRoot.SetActive(false);

            if (cameraRig != null && fightCameraAnchor != null)
            {
                Vector3 fromPosition = cameraRig.position;
                Quaternion fromRotation = cameraRig.rotation;
                float elapsed = 0f;

                while (elapsed < cameraMoveTime)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, elapsed / cameraMoveTime);
                    cameraRig.SetPositionAndRotation(
                        Vector3.Lerp(fromPosition, fightCameraAnchor.position, t),
                        Quaternion.Slerp(fromRotation, fightCameraAnchor.rotation, t));
                    yield return null;
                }

                cameraRig.SetPositionAndRotation(fightCameraAnchor.position, fightCameraAnchor.rotation);
            }

            if (combatHudRoot != null) combatHudRoot.SetActive(true);
            if (duelManager != null) duelManager.StartDuel();
        }
    }
}
