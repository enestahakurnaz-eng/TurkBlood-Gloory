using System.Collections;
using SwordDuel.AI;
using SwordDuel.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SwordDuel.Core
{
    /// <summary>
    /// Düello akışı: giriş beklemesi, başlatma, bitiş ve yeniden başlatma.
    /// Canlı Arena Hub kullanılıyorsa autoStart kapatılır ve düelloyu
    /// "SAVAŞ!" butonu StartDuel() ile başlatır.
    /// </summary>
    public class DuelManager : MonoBehaviour
    {
        [SerializeField] private PlayerCombatController player;
        [SerializeField] private EnemyAIController enemy;
        [SerializeField] private PunishWindow punishWindow;

        [Header("Akış")]
        [Tooltip("Kapalıysa düello StartDuel() çağrılana kadar başlamaz (hub menüsü).")]
        [SerializeField] private bool autoStart = true;
        [SerializeField] private float introDelay = 1.5f;
        [SerializeField] private float finishSlowMoScale = 0.25f;
        [SerializeField] private float finishSlowMoDuration = 1.4f;

        private bool _enemySubscribed;

        public bool IsRunning { get; private set; }
        public bool HasStarted { get; private set; }
        public EnemyAIController Enemy { get { return enemy; } }

        private void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate = -1; // tarayıcının requestAnimationFrame hızını kullan
#else
            Application.targetFrameRate = 60;
#endif
        }

        private void OnEnable()
        {
            if (player != null) player.Died += HandleDeath;
            SubscribeEnemy();
        }

        private void OnDisable()
        {
            if (player != null) player.Died -= HandleDeath;
            UnsubscribeEnemy();
        }

        private void Start()
        {
            if (InputManager.Instance != null) InputManager.Instance.InputEnabled = false;
            if (autoStart) StartDuel();
        }

        /// <summary>Sahneye sonradan doğan rakibi bağlar (MatchBootstrapper).</summary>
        public void SetEnemy(EnemyAIController value)
        {
            UnsubscribeEnemy();
            enemy = value;
            if (isActiveAndEnabled) SubscribeEnemy();
        }

        public void StartDuel()
        {
            if (HasStarted) return;
            HasStarted = true;
            StartCoroutine(StartRoutine());
        }

        private IEnumerator StartRoutine()
        {
            yield return new WaitForSecondsRealtime(introDelay);

            IsRunning = true;
            if (InputManager.Instance != null) InputManager.Instance.InputEnabled = true;
            if (enemy != null) enemy.BeginFight();
            GameEvents.RaiseDuelStarted();
        }

        private void SubscribeEnemy()
        {
            if (enemy == null || _enemySubscribed) return;
            enemy.Died += HandleDeath;
            _enemySubscribed = true;
        }

        private void UnsubscribeEnemy()
        {
            if (enemy != null && _enemySubscribed) enemy.Died -= HandleDeath;
            _enemySubscribed = false;
        }

        private void HandleDeath(Combatant dead)
        {
            if (!IsRunning) return;
            IsRunning = false;

            if (InputManager.Instance != null) InputManager.Instance.InputEnabled = false;
            if (enemy != null) enemy.StopFight();
            if (punishWindow != null) punishWindow.Close();

            if (TimeController.Instance != null)
                TimeController.Instance.SetSlowMotion(finishSlowMoScale, finishSlowMoDuration);

            GameEvents.RaiseDuelEnded(!dead.IsPlayer);
        }

        /// <summary>Sahneyi yeniden yükler: hub'a döner ve sıradaki rakibi getirir.</summary>
        public void Restart()
        {
            if (TimeController.Instance != null) TimeController.Instance.ResetAll();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void SetPaused(bool paused)
        {
            if (TimeController.Instance != null) TimeController.Instance.SetPaused(paused);
            if (InputManager.Instance != null) InputManager.Instance.InputEnabled = !paused && IsRunning;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            // Android'de uygulama arka plana gidince dövüş devam etmesin.
            if (pauseStatus && IsRunning) SetPaused(true);
        }
    }
}
