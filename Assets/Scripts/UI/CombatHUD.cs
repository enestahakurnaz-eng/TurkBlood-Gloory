using SwordDuel.AI;
using SwordDuel.Combat;
using SwordDuel.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>
    /// Dövüş arayüzü: can / kalkan barları, dairesel öfke barı, kombo sayacı,
    /// sağ ekranda seyirci tezahüratı, "ŞİMDİ SALDIR!" uyarısı ve saldırı yön oku.
    /// Tüm alanlar isteğe bağlıdır; atanmayanlar atlanır.
    /// TMP fontunda Türkçe karakterler (Ş, İ, ı, ğ) bulunmalıdır.
    /// </summary>
    public class CombatHUD : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField] private PlayerCombatController player;
        [SerializeField] private EnemyAIController enemy;

        [Header("Barlar (Image Type = Filled)")]
        [SerializeField] private Image playerHealthFill;
        [SerializeField] private Image enemyHealthFill;
        [SerializeField] private Image shieldFill;
        [SerializeField] private Color shieldNormalColor = new Color(0.45f, 0.75f, 1f);
        [SerializeField] private Color shieldBrokenColor = new Color(1f, 0.25f, 0.2f);
        [SerializeField] private float barSmoothSpeed = 8f;

        [Header("Öfke (sağ alt, Radial 360)")]
        [SerializeField] private Image rageRingFill;
        [SerializeField] private RectTransform specialButton;
        [SerializeField] private CanvasGroup specialButtonGroup;

        [Header("Metinler")]
        [SerializeField] private TMP_Text comboText;
        [Tooltip("Ekranın sağ tarafına sabitlenmiş seyirci tezahüratı.")]
        [SerializeField] private TMP_Text crowdText;
        [SerializeField] private TMP_Text punishText;
        [SerializeField] private TMP_Text bannerText;

        [SerializeField] private string comboFormat = "{0} Hit Combo!";
        [SerializeField] private string criticalLabel = "Critical Strike!";
        [SerializeField] private string punishLabel = "ŞİMDİ SALDIR!";
        [SerializeField] private string parryLabel = "KARŞILAMA!";
        [SerializeField] private string shieldBrokenLabel = "KALKAN KIRILDI!";
        [SerializeField] private string phase2Label = "ÖFKE VE MEHTER MODU!";
        [SerializeField] private string victoryLabel = "ZAFER!";
        [SerializeField] private string defeatLabel = "YENİLDİN";

        [SerializeField] private Color[] crowdTierColors =
        {
            new Color(1f, 0.92f, 0.6f),
            new Color(1f, 0.75f, 0.3f),
            new Color(1f, 0.5f, 0.2f),
            new Color(1f, 0.3f, 0.3f)
        };

        [Header("Telegraph Oku (sprite yukarıyı göstermeli)")]
        [SerializeField] private RectTransform telegraphArrow;
        [SerializeField] private Image telegraphArrowImage;
        [SerializeField] private Color telegraphNormalColor = new Color(1f, 0.85f, 0.4f);
        [SerializeField] private Color telegraphHeavyColor = new Color(1f, 0.2f, 0.15f);

        private float _playerHealthTarget = 1f;
        private float _enemyHealthTarget = 1f;
        private float _shieldTarget = 1f;
        private float _rageTarget;
        private bool _rageFull;

        private TextPop _comboPop;
        private TextPop _crowdPop;
        private TextPop _bannerPop;

        private bool _punishOpen;
        private Vector3 _punishBaseScale = Vector3.one;
        private Vector3 _specialBaseScale = Vector3.one;
        private float _telegraphTimer;
        private bool _duelOver;
        private bool _started;

        /// <summary>Sahneye sonradan doğan rakibi bağlar (MatchBootstrapper).</summary>
        public void SetEnemy(EnemyAIController value)
        {
            if (_started && enemy != null) enemy.HealthChanged -= HandleEnemyHealth;
            enemy = value;
            if (_started && enemy != null)
            {
                enemy.HealthChanged += HandleEnemyHealth;
                _enemyHealthTarget = enemy.HealthNormalized;
            }
        }

        // ------------------------------------------------------------------ Yaşam döngüsü

        private void Awake()
        {
            _comboPop = new TextPop(comboText);
            _crowdPop = new TextPop(crowdText);
            _bannerPop = new TextPop(bannerText);

            if (punishText != null)
            {
                _punishBaseScale = punishText.rectTransform.localScale;
                punishText.text = punishLabel;
                punishText.gameObject.SetActive(false);
            }

            if (specialButton != null) _specialBaseScale = specialButton.localScale;
            if (telegraphArrow != null) telegraphArrow.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            GameEvents.HitResolved += HandleHit;
            GameEvents.ComboChanged += HandleComboChanged;
            GameEvents.CrowdCheer += HandleCrowdCheer;
            GameEvents.PunishWindowOpened += HandlePunishOpened;
            GameEvents.PunishWindowClosed += HandlePunishClosed;
            GameEvents.Telegraph += HandleTelegraph;
            GameEvents.TelegraphCleared += HandleTelegraphCleared;
            GameEvents.BossPhaseChanged += HandlePhaseChanged;
            GameEvents.DuelEnded += HandleDuelEnded;
        }

        private void OnDisable()
        {
            GameEvents.HitResolved -= HandleHit;
            GameEvents.ComboChanged -= HandleComboChanged;
            GameEvents.CrowdCheer -= HandleCrowdCheer;
            GameEvents.PunishWindowOpened -= HandlePunishOpened;
            GameEvents.PunishWindowClosed -= HandlePunishClosed;
            GameEvents.Telegraph -= HandleTelegraph;
            GameEvents.TelegraphCleared -= HandleTelegraphCleared;
            GameEvents.BossPhaseChanged -= HandlePhaseChanged;
            GameEvents.DuelEnded -= HandleDuelEnded;
        }

        private void Start()
        {
            if (player != null)
            {
                player.HealthChanged += HandlePlayerHealth;
                player.Shield.DurabilityChanged += HandleShieldChanged;
                player.Shield.Broken += HandleShieldBroken;
                player.Shield.Restored += HandleShieldRestored;
                player.Rage.Changed += HandleRageChanged;

                _rageTarget = player.Rage.Normalized;
                _rageFull = player.Rage.IsFull;
            }

            _started = true;
            if (enemy != null) enemy.HealthChanged += HandleEnemyHealth;
            _shieldTarget = player != null ? player.Shield.Normalized : 1f;

            if (shieldFill != null) shieldFill.color = shieldNormalColor;
            if (playerHealthFill != null) playerHealthFill.fillAmount = 1f;
            if (enemyHealthFill != null) enemyHealthFill.fillAmount = 1f;
            if (shieldFill != null) shieldFill.fillAmount = 1f;
            if (rageRingFill != null) rageRingFill.fillAmount = _rageTarget;
        }

        private void OnDestroy()
        {
            if (player != null)
            {
                player.HealthChanged -= HandlePlayerHealth;
                if (player.Shield != null)
                {
                    player.Shield.DurabilityChanged -= HandleShieldChanged;
                    player.Shield.Broken -= HandleShieldBroken;
                    player.Shield.Restored -= HandleShieldRestored;
                }
                if (player.Rage != null) player.Rage.Changed -= HandleRageChanged;
            }

            if (enemy != null) enemy.HealthChanged -= HandleEnemyHealth;
        }

        private void Update()
        {
            // Arayüz gerçek zamanla akar: hit-stop ve ağır çekimde takılmaz.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = 1f - Mathf.Exp(-barSmoothSpeed * dt);

            Smooth(playerHealthFill, _playerHealthTarget, k);
            Smooth(enemyHealthFill, _enemyHealthTarget, k);
            Smooth(shieldFill, _shieldTarget, k);
            Smooth(rageRingFill, _rageTarget, k);

            _comboPop.Tick(dt);
            _crowdPop.Tick(dt);
            _bannerPop.Tick(dt);

            // Öfke doluyken özel yetenek butonu nabız gibi atar.
            if (specialButton != null)
            {
                float pulse = _rageFull ? 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 8f) : 1f;
                specialButton.localScale = _specialBaseScale * pulse;
            }
            if (specialButtonGroup != null) specialButtonGroup.alpha = _rageFull ? 1f : 0.45f;

            if (_punishOpen && punishText != null)
            {
                float pulse = 1f + 0.1f * Mathf.Sin(Time.unscaledTime * 16f);
                punishText.rectTransform.localScale = _punishBaseScale * pulse;
            }

            if (_telegraphTimer > 0f)
            {
                _telegraphTimer -= Time.deltaTime; // telegraph oyun zamanıyla ilerler
                if (_telegraphTimer <= 0f) HandleTelegraphCleared();
            }
        }

        private static void Smooth(Image image, float target, float k)
        {
            if (image != null) image.fillAmount = Mathf.Lerp(image.fillAmount, target, k);
        }

        // ------------------------------------------------------------------ Olaylar

        private void HandlePlayerHealth(float current, float max)
        {
            _playerHealthTarget = max > 0f ? current / max : 0f;
        }

        private void HandleEnemyHealth(float current, float max)
        {
            _enemyHealthTarget = max > 0f ? current / max : 0f;
        }

        private void HandleShieldChanged(float normalized)
        {
            _shieldTarget = normalized;
        }

        private void HandleShieldBroken()
        {
            if (shieldFill != null) shieldFill.color = shieldBrokenColor;
        }

        private void HandleShieldRestored()
        {
            if (shieldFill != null) shieldFill.color = shieldNormalColor;
        }

        private void HandleRageChanged(float normalized)
        {
            _rageTarget = normalized;
            _rageFull = normalized >= 1f;
        }

        private void HandleHit(HitInfo info)
        {
            if (_duelOver) return;

            if (info.attackerIsPlayer)
            {
                if (info.outcome == HitOutcome.Critical && !info.attack.isSpecial)
                    _bannerPop.Show(criticalLabel, new Color(1f, 0.85f, 0.3f), 0.9f);
            }
            else if (info.outcome == HitOutcome.Parried)
            {
                _bannerPop.Show(parryLabel, Color.white, 0.8f);
            }
            else if (info.outcome == HitOutcome.ShieldBroken)
            {
                _bannerPop.Show(shieldBrokenLabel, shieldBrokenColor, 1.4f);
            }
        }

        private void HandleComboChanged(int count, float multiplier)
        {
            if (count < 2)
            {
                _comboPop.Hide();
                return;
            }

            _comboPop.Show(string.Format(comboFormat, count), Color.white, 1.5f);
        }

        private void HandleCrowdCheer(string text, int tier)
        {
            Color color = Color.white;
            if (crowdTierColors != null && crowdTierColors.Length > 0)
                color = crowdTierColors[Mathf.Clamp(tier, 0, crowdTierColors.Length - 1)];

            _crowdPop.Show(text, color, 1.6f);
        }

        private void HandlePunishOpened(float duration)
        {
            _punishOpen = true;
            if (punishText != null) punishText.gameObject.SetActive(true);
        }

        private void HandlePunishClosed()
        {
            _punishOpen = false;
            if (punishText != null)
            {
                punishText.rectTransform.localScale = _punishBaseScale;
                punishText.gameObject.SetActive(false);
            }
        }

        private void HandleTelegraph(SwipeDirection direction, float duration, bool heavy)
        {
            if (telegraphArrow == null) return;

            _telegraphTimer = duration;
            telegraphArrow.gameObject.SetActive(true);
            telegraphArrow.localEulerAngles = new Vector3(0f, 0f, direction.ZRotation());
            if (telegraphArrowImage != null)
                telegraphArrowImage.color = heavy ? telegraphHeavyColor : telegraphNormalColor;
        }

        private void HandleTelegraphCleared()
        {
            _telegraphTimer = 0f;
            if (telegraphArrow != null) telegraphArrow.gameObject.SetActive(false);
        }

        private void HandlePhaseChanged(int phase)
        {
            if (phase >= 2) _bannerPop.Show(phase2Label, new Color(1f, 0.3f, 0.2f), 2.2f);
        }

        private void HandleDuelEnded(bool playerWon)
        {
            _duelOver = true;
            HandlePunishClosed();
            HandleTelegraphCleared();
            _comboPop.Hide();

            // Çok uzun ömür: yeniden başlatılana kadar ekranda kalır.
            _bannerPop.Show(
                playerWon ? victoryLabel : defeatLabel,
                playerWon ? new Color(1f, 0.85f, 0.3f) : new Color(0.85f, 0.2f, 0.2f),
                9999f);
        }

        // ------------------------------------------------------------------ Metin animasyonu

        /// <summary>Beliren, kısa bir ölçek darbesi yapan ve sönerek kaybolan metin.</summary>
        private sealed class TextPop
        {
            private const float PunchTime = 0.18f;
            private const float PunchScale = 0.45f;
            private const float FadePortion = 0.3f;

            private readonly TMP_Text _text;
            private readonly Vector3 _baseScale = Vector3.one;
            private float _age;
            private float _life;
            private bool _active;

            public TextPop(TMP_Text text)
            {
                _text = text;
                if (_text == null) return;
                _baseScale = _text.rectTransform.localScale;
                _text.gameObject.SetActive(false);
            }

            public void Show(string value, Color color, float life)
            {
                if (_text == null) return;
                _text.text = value;
                _text.color = color;
                _age = 0f;
                _life = Mathf.Max(0.1f, life);
                _active = true;
                _text.gameObject.SetActive(true);
                _text.rectTransform.localScale = _baseScale * (1f + PunchScale);
            }

            public void Hide()
            {
                if (_text == null || !_active) return;
                _active = false;
                _text.rectTransform.localScale = _baseScale;
                _text.gameObject.SetActive(false);
            }

            public void Tick(float dt)
            {
                if (!_active) return;

                _age += dt;
                float progress = _age / _life;
                if (progress >= 1f)
                {
                    Hide();
                    return;
                }

                float punch = Mathf.Max(0f, 1f - _age / PunchTime);
                _text.rectTransform.localScale = _baseScale * (1f + PunchScale * punch * punch);

                float fadeStart = 1f - FadePortion;
                Color color = _text.color;
                color.a = progress < fadeStart ? 1f : 1f - (progress - fadeStart) / FadePortion;
                _text.color = color;
            }
        }
    }
}
