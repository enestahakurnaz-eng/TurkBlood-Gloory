using SwordDuel.AI;
using SwordDuel.Combat;
using SwordDuel.Core;
using SwordDuel.Data;
using SwordDuel.UI;
using UnityEngine;

namespace SwordDuel.Progression
{
    /// <summary>
    /// Arena sahnesini kayıttaki duruma göre kurar: sıradaki rakibi doğurur ve bağlar,
    /// oyuncuya seviye / ekipman değerlerini uygular, bölüm kuralını ve arena dekorunu yükler.
    /// Start içinde çalışır (tüm Awake'lerden sonra, diğer Start'lardan önce).
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class MatchBootstrapper : MonoBehaviour
    {
        [Header("Sahne Referansları")]
        [SerializeField] private PlayerCombatController player;
        [SerializeField] private DuelManager duelManager;
        [SerializeField] private CombatHUD hud;
        [SerializeField] private PunishWindow punishWindow;
        [SerializeField] private PotionBelt potionBelt;

        [Header("Rakip")]
        [Tooltip("Rakip tanımında prefab yoksa kullanılacak sahnedeki rakip.")]
        [SerializeField] private EnemyAIController fallbackEnemy;
        [SerializeField] private Transform enemySpawnPoint;

        [Header("Görsel (isteğe bağlı)")]
        [SerializeField] private Transform arenaRoot;
        [Tooltip("Kuşanılan silahın modeli bu yuvanın altına doğar.")]
        [SerializeField] private Transform weaponSocket;

        private GameObject _weaponInstance;

        public EnemyAIController Enemy { get; private set; }
        public OpponentDefinition Opponent { get; private set; }
        public ChapterDefinition Chapter { get; private set; }

        private void Start()
        {
            GameSession session = GameSession.Instance;
            if (session == null)
            {
                Debug.LogWarning("MatchBootstrapper: GameSession yok, sahne varsayılan değerlerle çalışacak.", this);
                Enemy = fallbackEnemy;
                return;
            }

            Chapter = session.Story.CurrentChapter;
            Opponent = session.Story.CurrentOpponent;

            SpawnEnemy();
            ApplyPlayerLoadout();

            if (Chapter != null)
            {
                player.Shield.SetDisabled(Chapter.playerShieldDisabled);
                if (Chapter.arenaPrefab != null && arenaRoot != null) Instantiate(Chapter.arenaPrefab, arenaRoot);
            }

            if (potionBelt != null) potionBelt.Bind(session.Profile);

            session.Profile.Changed += HandleProfileChanged;
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null && GameSession.Instance.Profile != null)
                GameSession.Instance.Profile.Changed -= HandleProfileChanged;
        }

        private void SpawnEnemy()
        {
            Enemy = fallbackEnemy;

            if (Opponent != null && Opponent.prefab != null)
            {
                if (fallbackEnemy != null) fallbackEnemy.gameObject.SetActive(false);

                Vector3 position = enemySpawnPoint != null ? enemySpawnPoint.position : transform.position;
                Quaternion rotation = enemySpawnPoint != null ? enemySpawnPoint.rotation : transform.rotation;
                Enemy = Instantiate(Opponent.prefab, position, rotation);
            }

            if (Enemy == null)
            {
                Debug.LogError("MatchBootstrapper: Rakip prefab'ı da yedek rakip de yok.", this);
                return;
            }

            Enemy.Bind(player, punishWindow);

            if (Opponent != null)
            {
                Enemy.Configure(
                    Opponent.maxHealth,
                    Opponent.overrideTuning ? Opponent.tuning : null,
                    Opponent.armor,
                    Opponent.guardDurability);
            }

            player.SetEnemy(Enemy);
            if (duelManager != null) duelManager.SetEnemy(Enemy);
            if (hud != null) hud.SetEnemy(Enemy);
        }

        /// <summary>Hub'da ekipman / stat değişince düello başlamadan önce yeniden uygulanır.</summary>
        private void HandleProfileChanged()
        {
            if (duelManager != null && duelManager.HasStarted) return;
            ApplyPlayerLoadout();
        }

        private void ApplyPlayerLoadout()
        {
            PlayerProfile profile = GameSession.Instance.Profile;
            player.ApplyStats(profile.ComputeStats());

            // ApplyStats kalkanı doldurur; bölüm kuralı kapalı tutuyorsa yeniden kapat.
            if (Chapter != null && Chapter.playerShieldDisabled) player.Shield.SetDisabled(true);

            if (weaponSocket == null) return;

            WeaponDefinition weapon = profile.EquippedWeapon;
            if (_weaponInstance != null) Destroy(_weaponInstance);
            if (weapon != null && weapon.prefab != null) _weaponInstance = Instantiate(weapon.prefab, weaponSocket);
        }
    }
}
