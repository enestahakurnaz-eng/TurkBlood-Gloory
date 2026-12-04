using SwordDuel.AI;
using SwordDuel.Core;
using SwordDuel.VFX;
using UnityEngine;

namespace SwordDuel.Combat
{
    public enum PlayerState
    {
        Idle,
        Attacking,
        Blocking,
        Dodging,
        Stunned,
        Special,
        Dead
    }

    /// <summary>
    /// Oyuncunun dövüş durum makinesi: 8 yönlü saldırı, blok, kaçınma, parry ve özel yetenek.
    /// Düşman saldırı halindeyken yapılan swipe'lar saldırı değil parry denemesidir.
    /// </summary>
    [RequireComponent(typeof(ShieldSystem), typeof(ComboSystem), typeof(RageSystem))]
    public class PlayerCombatController : Combatant
    {
        [Header("Referanslar")]
        [SerializeField] private EnemyAIController enemy;
        [SerializeField] private PunishWindow punishWindow;
        [SerializeField] private OsmanliTokadi special;
        [SerializeField] private SwordTrailController swordTrail;

        [Header("Saldırı")]
        [SerializeField] private float baseDamage = 10f;
        [Tooltip("Swipe ile vuruşun isabet anı arasındaki süre (sn).")]
        [SerializeField] private float attackWindup = 0.1f;
        [Tooltip("Bir vuruşun toplam süresi (sn).")]
        [SerializeField] private float attackDuration = 0.38f;
        [Tooltip("Zincirleme penceresi bu andan sonra açılır. Daha erken swipe komboyu bozar.")]
        [SerializeField] private float chainOpenTime = 0.16f;

        [Header("Parry")]
        [Tooltip("Darbe anından geriye doğru geçerli swipe penceresi (sn).")]
        [SerializeField] private float parryWindow = 0.28f;
        [Tooltip("Bir parry denemesinden sonra yenisinin yapılamadığı süre (sn). Rastgele swipe'ı cezalandırır.")]
        [SerializeField] private float parryLockout = 0.4f;
        [Tooltip("0 = tam ters yön şart. 1 = 45° sapmaya izin ver (mobilde daha affedici).")]
        [Range(0, 1)]
        [SerializeField] private int parryToleranceSteps = 0;

        [Header("Kaçınma")]
        [SerializeField] private float dodgeDuration = 0.4f;
        [SerializeField] private float dodgeCooldown = 0.25f;

        [Header("Hasar Alma")]
        [SerializeField] private float hitStunDuration = 0.35f;

        [Header("Öfke Kazanımı")]
        [SerializeField] private float rageOnHit = 6f;
        [SerializeField] private float rageOnCritical = 10f;
        [SerializeField] private float rageOnParry = 15f;
        [SerializeField] private float rageOnDodge = 6f;
        [SerializeField] private float rageOnBlock = 3f;
        [SerializeField] private float rageOnHurt = 8f;

        private InputManager _input;
        private ShieldSystem _shield;
        private ComboSystem _combo;
        private RageSystem _rage;

        private float _stateTimer;
        private float _attackElapsed;
        private bool _attackResolved;
        private SwipeDirection _attackDir;
        private bool _hasBufferedSwipe;
        private SwipeDirection _bufferedSwipe;

        private float _parryTime = -999f;
        private SwipeDirection _parryDir;
        private float _parryLockoutUntil;

        private DodgeDirection _dodgeDir;
        private float _dodgeReadyAt;

        private PlayerCombatStats _stats = PlayerCombatStats.Default;

        // Silah hızı tüm saldırı zamanlamalarını ölçekler (Yatağan hızlı, Şeşper yavaş).
        private float AttackWindup { get { return attackWindup / _stats.attackSpeed; } }
        private float AttackDuration { get { return attackDuration / _stats.attackSpeed; } }
        private float ChainOpenTime { get { return chainOpenTime / _stats.attackSpeed; } }

        public PlayerCombatStats Stats { get { return _stats; } }

        public override bool IsPlayer { get { return true; } }
        public PlayerState State { get; private set; }
        public bool IsInSpecial { get { return State == PlayerState.Special; } }
        public ShieldSystem Shield { get { return _shield; } }
        public ComboSystem Combo { get { return _combo; } }
        public RageSystem Rage { get { return _rage; } }

        private bool CanAct
        {
            get
            {
                return State != PlayerState.Dead && State != PlayerState.Stunned && State != PlayerState.Special;
            }
        }

        private bool EnemyAttackIncoming
        {
            get { return enemy != null && enemy.IsAttackIncoming; }
        }

        protected override void Awake()
        {
            base.Awake();
            _shield = GetComponent<ShieldSystem>();
            _combo = GetComponent<ComboSystem>();
            _rage = GetComponent<RageSystem>();
            State = PlayerState.Idle;
        }

        /// <summary>Sahneye sonradan doğan rakibi bağlar (MatchBootstrapper).</summary>
        public void SetEnemy(EnemyAIController value)
        {
            enemy = value;
        }

        /// <summary>Seviye, stat ve ekipman değerlerini uygular; canı ve kalkanı doldurur.</summary>
        public void ApplyStats(PlayerCombatStats stats)
        {
            stats.attackSpeed = Mathf.Clamp(stats.attackSpeed, 0.4f, 2.5f);
            stats.damageReduction = Mathf.Clamp(stats.damageReduction, 0f, 0.8f);
            _stats = stats;

            SetMaxHealth(stats.maxHealth, true);
            _shield.Configure(stats.shieldDurability);
            AnimFloat(AnimParams.Speed, stats.attackSpeed); // hızlı silah = hızlı savurma animasyonu
        }

        private void Start()
        {
            _input = InputManager.Instance;
            if (_input == null)
            {
                Debug.LogError("PlayerCombatController: Sahnede InputManager yok.", this);
                return;
            }

            _input.Swipe += HandleSwipe;
            _input.Dodge += HandleDodge;
            _input.Special += HandleSpecial;
        }

        private void OnDestroy()
        {
            if (_input == null) return;
            _input.Swipe -= HandleSwipe;
            _input.Dodge -= HandleDodge;
            _input.Special -= HandleSpecial;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            switch (State)
            {
                case PlayerState.Attacking:
                    _attackElapsed += dt;

                    if (!_attackResolved && _attackElapsed >= AttackWindup)
                    {
                        _attackResolved = true;
                        ResolveAttack();
                        if (State != PlayerState.Attacking) break;
                    }

                    if (_attackElapsed >= AttackDuration)
                    {
                        bool chain = _hasBufferedSwipe && !EnemyAttackIncoming;
                        _hasBufferedSwipe = false;
                        if (chain) StartAttack(_bufferedSwipe);
                        else EnterNeutral();
                    }
                    break;

                case PlayerState.Dodging:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f) EnterNeutral();
                    break;

                case PlayerState.Stunned:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        AnimBool(AnimParams.Stunned, false);
                        EnterNeutral();
                    }
                    break;

                case PlayerState.Idle:
                case PlayerState.Blocking:
                    EnterNeutral(); // blok tuşuyla senkron kal
                    break;
            }
        }

        // ------------------------------------------------------------------ Girdi

        private void HandleSwipe(SwipeDirection dir)
        {
            if (!CanAct) return;

            // Düşmanın sırası: swipe bir parry denemesidir.
            if (EnemyAttackIncoming)
            {
                TryParry(dir);
                return;
            }

            if (State == PlayerState.Dodging) return;

            if (State == PlayerState.Attacking)
            {
                if (_attackElapsed < ChainOpenTime)
                {
                    _combo.Break(); // zamanlamasız (erken) swipe
                    return;
                }

                _bufferedSwipe = dir;
                _hasBufferedSwipe = true;
                return;
            }

            StartAttack(dir);
        }

        private void HandleDodge(DodgeDirection dir)
        {
            if (!CanAct || State == PlayerState.Dodging) return;
            if (Time.time < _dodgeReadyAt) return;

            _hasBufferedSwipe = false;
            _dodgeDir = dir;
            _stateTimer = dodgeDuration;
            _dodgeReadyAt = Time.time + dodgeDuration + dodgeCooldown;
            SetState(PlayerState.Dodging);

            AnimInt(AnimParams.DodgeDir, (int)dir);
            AnimTrigger(AnimParams.Dodge);
        }

        private void HandleSpecial()
        {
            if (!CanAct || special == null || enemy == null || enemy.IsDead) return;
            if (!_rage.IsFull) return;

            special.TryExecute(this, enemy, _rage);
        }

        // ------------------------------------------------------------------ Saldırı

        private void StartAttack(SwipeDirection dir)
        {
            _attackDir = dir;
            _attackElapsed = 0f;
            _attackResolved = false;
            SetState(PlayerState.Attacking);

            AnimInt(AnimParams.Direction, (int)dir);
            AnimTrigger(AnimParams.Attack);

            if (swordTrail != null)
            {
                bool crit = _combo.IsNextHitCritical || (punishWindow != null && punishWindow.IsOpen);
                swordTrail.Play(AttackDuration, crit ? TrailStyle.Critical : TrailStyle.Normal);
            }
        }

        private void ResolveAttack()
        {
            if (enemy == null || enemy.IsDead) return;

            bool punishCrit = punishWindow != null && punishWindow.IsOpen;
            bool comboCrit = _combo.IsNextHitCritical;

            bool luckyCrit = _stats.critChance > 0f && Random.value < _stats.critChance;
            bool isCritical = punishCrit || comboCrit || luckyCrit;

            float damage = baseDamage * _stats.damageMultiplier * _combo.Multiplier;
            if (comboCrit) damage *= _combo.CriticalMultiplier;
            else if (luckyCrit) damage *= 1.5f;
            if (punishCrit) damage *= punishWindow.CritMultiplier;
            if (isCritical) damage *= _stats.critDamageMultiplier;

            AttackData attack = new AttackData
            {
                direction = _attackDir,
                damage = damage,
                shieldDamage = _stats.guardDamage,
                isCritical = isCritical,
                comboIndex = _combo.Count,
                comboLength = _combo.Count + 1,
                armorPenetration = _stats.armorPenetration,
                bleedDps = _stats.bleedDps,
                bleedDuration = _stats.bleedDuration
            };

            HitOutcome outcome = enemy.ReceivePlayerAttack(attack);

            switch (outcome)
            {
                case HitOutcome.Hit:
                    _combo.RegisterHit();
                    _rage.Add(rageOnHit);
                    break;

                case HitOutcome.Critical:
                    _combo.RegisterHit();
                    _rage.Add(rageOnCritical);
                    break;

                case HitOutcome.Blocked:
                    _combo.Break();
                    _hasBufferedSwipe = false;
                    break;
            }
        }

        // ------------------------------------------------------------------ Savunma

        private void TryParry(SwipeDirection dir)
        {
            if (Time.time < _parryLockoutUntil) return;

            _parryDir = dir;
            _parryTime = Time.time;
            _parryLockoutUntil = Time.time + parryLockout;
            _hasBufferedSwipe = false;

            if (State == PlayerState.Attacking) EnterNeutral();

            AnimInt(AnimParams.Direction, (int)dir);
            AnimTrigger(AnimParams.Parry);
            if (swordTrail != null) swordTrail.Play(0.2f, TrailStyle.Normal);
        }

        /// <summary>
        /// Düşman darbesinin isabet anında çağrılır. Öncelik: Parry > Kaçınma > Blok > Hasar.
        /// </summary>
        public HitOutcome ReceiveAttack(AttackData attack)
        {
            if (State == PlayerState.Dead || State == PlayerState.Special) return HitOutcome.Ignored;

            HitOutcome outcome;
            float dealt = 0f;
            Vector3 point = HitPoint;

            // Sipahi Kalkanı gibi ekipmanlar parry penceresini genişletir.
            float window = parryWindow + _stats.parryWindowBonus;
            bool parryTimed = State != PlayerState.Stunned && Time.time - _parryTime <= window;
            bool parryAimed = DirectionUtil.StepsBetween(_parryDir, attack.direction.Opposite()) <= parryToleranceSteps;

            if (parryTimed && parryAimed)
            {
                outcome = HitOutcome.Parried;
                _parryTime = -999f;
                _parryLockoutUntil = 0f;
                _rage.Add(rageOnParry);
                AnimTrigger(AnimParams.ParryImpact);
                point = Vector3.Lerp(WeaponTipPosition, enemy != null ? enemy.WeaponTipPosition : HitPoint, 0.5f);
                GameEvents.RaiseCrowdCheer("Usta işi!", 1);
            }
            else if (State == PlayerState.Dodging && DodgeAvoids(attack.direction))
            {
                outcome = HitOutcome.Dodged;
                _rage.Add(rageOnDodge);
            }
            else if (State == PlayerState.Blocking && _shield.IsUsable)
            {
                bool broke = _shield.Absorb(attack.shieldDamage);
                AnimTrigger(AnimParams.BlockImpact);

                if (broke)
                {
                    outcome = HitOutcome.ShieldBroken;
                    _combo.Break();
                    EnterStun(_shield.BrokenDuration); // kalkan kırıldı: 2 sn savunmasız
                }
                else
                {
                    outcome = HitOutcome.Blocked;
                    _rage.Add(rageOnBlock);
                }
            }
            else
            {
                outcome = HitOutcome.Hit;
                dealt = ApplyDamage(attack.damage * (1f - _stats.damageReduction)); // miğfer + zırh
                _combo.Break();
                _rage.Add(rageOnHurt);

                // Zaten sersemlemişse kalan süreyi kısaltma.
                if (!IsDead && !(State == PlayerState.Stunned && _stateTimer > hitStunDuration))
                {
                    AnimTrigger(AnimParams.Hit);
                    EnterStun(hitStunDuration);
                }
            }

            GameEvents.RaiseHitResolved(new HitInfo
            {
                attackerIsPlayer = false,
                attack = attack,
                outcome = outcome,
                damageDealt = dealt,
                point = point
            });

            return outcome;
        }

        /// <summary>
        /// Saldırının yatay bileşeninin tersine kaçınmak gerekir.
        /// Tam dikey (yukarı/aşağı) saldırılarda iki yön de geçerlidir.
        /// </summary>
        private bool DodgeAvoids(SwipeDirection attackDir)
        {
            int horizontal = attackDir.HorizontalSign();
            if (horizontal == 0) return true;
            return (int)_dodgeDir == -horizontal;
        }

        // ------------------------------------------------------------------ Durum

        private void EnterStun(float duration)
        {
            _hasBufferedSwipe = false;
            _stateTimer = duration;
            SetState(PlayerState.Stunned);
            AnimBool(AnimParams.Stunned, true);
        }

        private void EnterNeutral()
        {
            bool block = _input != null && _input.IsBlockHeld && _shield.IsUsable;
            SetState(block ? PlayerState.Blocking : PlayerState.Idle);
        }

        private void SetState(PlayerState next)
        {
            if (State == next) return;
            State = next;
            AnimBool(AnimParams.Block, next == PlayerState.Blocking);
        }

        /// <summary>Özel yetenek süresince oyuncu dokunulmazdır.</summary>
        public void BeginSpecial()
        {
            if (State == PlayerState.Dead) return;
            _hasBufferedSwipe = false;
            AnimBool(AnimParams.Stunned, false);
            SetState(PlayerState.Special);
            AnimTrigger(AnimParams.Special);
            if (swordTrail != null) swordTrail.Play(0.6f, TrailStyle.Critical);
        }

        public void EndSpecial()
        {
            if (State == PlayerState.Special) EnterNeutral();
        }

        protected override void OnDeath()
        {
            _hasBufferedSwipe = false;
            State = PlayerState.Dead;
            base.OnDeath();
        }
    }
}
