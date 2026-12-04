using System;
using System.Collections.Generic;
using SwordDuel.Combat;
using SwordDuel.Core;
using SwordDuel.VFX;
using UnityEngine;

namespace SwordDuel.AI
{
    public enum EnemyState
    {
        Idle,        // gard halinde bekliyor, oyuncu saldırabilir
        Telegraph,   // silah parlıyor, yön ipucu veriliyor
        Strike,      // savurma; süre sonunda darbe iner
        ComboGap,    // kombo içi iki darbe arası
        Recover,     // kombo sonrası toparlanma
        Staggered,   // dengesi bozuk (ceza penceresi)
        Stunned,     // özel yetenekle sersemlemiş, gardı düşük
        Transition,  // faz geçişi (dokunulmaz)
        Dead
    }

    [Serializable]
    public struct EnemyAttackStep
    {
        public SwipeDirection direction;      // darbenin gerçek yönü
        public bool isFeint;
        public SwipeDirection feintDirection; // önce gösterilen sahte yön
        public bool isHeavy;                  // kalkan kıran ağır darbe

        public static EnemyAttackStep Normal(SwipeDirection dir)
        {
            return new EnemyAttackStep { direction = dir };
        }

        public static EnemyAttackStep Heavy(SwipeDirection dir)
        {
            return new EnemyAttackStep { direction = dir, isHeavy = true };
        }

        public static EnemyAttackStep Feint(SwipeDirection fake, SwipeDirection real)
        {
            return new EnemyAttackStep { direction = real, isFeint = true, feintDirection = fake };
        }
    }

    [Serializable]
    public class EnemyTuning
    {
        [Header("Hasar")]
        public float baseDamage = 12f;
        public float shieldDamage = 22f;
        public float heavyDamageMultiplier = 1.8f;
        [Tooltip("Ağır darbenin kalkana verdiği hasar. Kalkanı tek vuruşta kırmak için çok yüksek tutulur.")]
        public float heavyShieldDamage = 9999f;

        [Header("Zamanlama (sn)")]
        public float telegraphTime = 0.75f;
        public float heavyTelegraphScale = 1.3f;
        public float strikeTime = 0.3f;
        public float comboGap = 0.2f;
        public float idleMin = 1.2f;
        public float idleMax = 2.4f;
        public float recoverTime = 0.8f;

        [Header("Kombo")]
        public int minCombo = 1;
        public int maxCombo = 2;
        [Range(0f, 1f)] public float heavyChance = 0f;

        [Header("Savunma")]
        [Range(0f, 1f)] public float blockChance = 0.25f;
        [Tooltip("Üst üste yenen her isabet blok şansını bu kadar artırır (stun-lock önlemi).")]
        [Range(0f, 0.5f)] public float adaptiveBlockPerHit = 0.08f;
        [Range(0f, 1f)] public float maxBlockChance = 0.9f;

        [Header("Ceza")]
        [Tooltip("Parry yiyince dengesiz kalınan süre.")]
        public float parriedStagger = 1.6f;
        [Tooltip("Kombo tamamen savunulunca açılan ceza penceresi süresi.")]
        public float punishDuration = 1.8f;

        [Header("Feint")]
        [Tooltip("Telegraph süresinin sahte yöne ayrılan oranı.")]
        [Range(0.2f, 0.8f)] public float feintFakePortion = 0.55f;
        [Tooltip("Gerçek yön göründükten sonra darbeye kadar garanti edilen en kısa süre.")]
        public float feintMinRealTime = 0.3f;
    }

    /// <summary>
    /// Modüler düşman durum makinesi. Alt sınıflar BuildCombo, GetBlockChance,
    /// SpeedMultiplier ve TryBeginTransition ile davranışı özelleştirir.
    /// Akış: Idle -> (Telegraph -> Strike -> ComboGap)* -> Recover / Staggered -> Idle
    /// </summary>
    public class EnemyAIController : Combatant
    {
        [Header("Referanslar")]
        [SerializeField] protected PlayerCombatController player;
        [SerializeField] protected PunishWindow punishWindow;
        [SerializeField] protected WeaponTelegraphFlash telegraphFlash;
        [SerializeField] protected SwordTrailController weaponTrail;

        [Header("Ayarlar")]
        [SerializeField] protected EnemyTuning tuning = new EnemyTuning();

        [Header("Zırh ve Gard")]
        [Tooltip("Alınan hasarı azaltma oranı. Oyuncunun zırh delmesi (Teber) bunu düşürür.")]
        [Range(0f, 0.8f)]
        [SerializeField] protected float armor = 0f;
        [Tooltip("Gard dayanıklılığı. Bloklanan vuruşlar bunu eritir (Şeşper hızlı eritir). 0 = kırılmaz.")]
        [SerializeField] protected float guardDurability = 0f;
        [Tooltip("Gard kırılınca savunmasız kalınan süre (sn).")]
        [SerializeField] protected float guardBrokenStagger = 1.6f;

        private float _guard;
        private float _bleedDps;
        private float _bleedTimer;

        private readonly List<EnemyAttackStep> _combo = new List<EnemyAttackStep>();
        private int _stepIndex;
        private bool _allDefended;
        private bool _feintPending;
        private float _feintSwitchAt;
        private float _timer;
        private bool _fighting;
        private bool _attackNow;

        public override bool IsPlayer { get { return false; } }
        public EnemyState State { get; private set; }
        protected int ConsecutiveHitsTaken { get; private set; }

        /// <summary>Düşmanın sırası mı? Bu süre boyunca oyuncunun swipe'ları parry denemesidir.</summary>
        public bool IsAttackIncoming
        {
            get
            {
                return State == EnemyState.Telegraph || State == EnemyState.Strike || State == EnemyState.ComboGap;
            }
        }

        public bool IsVulnerable
        {
            get { return State == EnemyState.Staggered || State == EnemyState.Stunned; }
        }

        /// <summary>Tüm saldırı zamanlamalarını bölen hız çarpanı.</summary>
        protected virtual float SpeedMultiplier { get { return 1f; } }

        protected override void Awake()
        {
            base.Awake();
            State = EnemyState.Idle;
            _guard = guardDurability;
        }

        /// <summary>Prefab'dan doğan rakibi sahnedeki oyuncuya bağlar (MatchBootstrapper).</summary>
        public void Bind(PlayerCombatController targetPlayer, PunishWindow window)
        {
            player = targetPlayer;
            punishWindow = window;
        }

        /// <summary>
        /// Rakip tanımındaki değerleri uygular. newMaxHealth 0 veya altıysa ve
        /// tuningOverride null ise prefab'daki değerler korunur.
        /// </summary>
        public void Configure(float newMaxHealth, EnemyTuning tuningOverride, float newArmor, float newGuardDurability)
        {
            if (newMaxHealth > 0f) SetMaxHealth(newMaxHealth, true);

            // Kopyala: ScriptableObject içindeki asıl veri çalışma zamanında değişmesin.
            if (tuningOverride != null)
                tuning = JsonUtility.FromJson<EnemyTuning>(JsonUtility.ToJson(tuningOverride));

            armor = Mathf.Clamp(newArmor, 0f, 0.8f);
            guardDurability = Mathf.Max(0f, newGuardDurability);
            _guard = guardDurability;
        }

        /// <summary>Kanama: süre boyunca saniyede dps hasar. Daha güçlü olan geçerli kalır.</summary>
        public void ApplyBleed(float dps, float duration)
        {
            if (IsDead || dps <= 0f || duration <= 0f) return;
            _bleedDps = Mathf.Max(_bleedDps, dps);
            _bleedTimer = Mathf.Max(_bleedTimer, duration);
        }

        private void TickBleed(float dt)
        {
            if (_bleedTimer <= 0f) return;

            _bleedTimer -= dt;
            float dealt = ApplyDamage(_bleedDps * dt);
            if (_bleedTimer <= 0f) _bleedDps = 0f;

            if (!IsDead && dealt > 0f) OnDamaged(default(AttackData), dealt);
        }

        public void BeginFight()
        {
            if (IsDead) return;
            _fighting = true;
            EnterIdle();
        }

        public void StopFight()
        {
            _fighting = false;
            ClearTelegraph();
            if (!IsDead) State = EnemyState.Idle;
        }

        private void Update()
        {
            if (!_fighting || IsDead) return;

            TickBleed(Time.deltaTime);
            if (IsDead) return;

            _timer -= Time.deltaTime;

            switch (State)
            {
                case EnemyState.Idle:
                    if (_timer <= 0f || _attackNow)
                    {
                        _attackNow = false;
                        StartCombo();
                    }
                    break;

                case EnemyState.Telegraph:
                    if (_feintPending && _timer <= _feintSwitchAt)
                    {
                        // Sahte hamle: yön son anda değişir.
                        _feintPending = false;
                        EnemyAttackStep step = _combo[_stepIndex];
                        AnimTrigger(AnimParams.Feint);
                        ShowTelegraph(step.direction, Mathf.Max(_timer, 0.01f), step.isHeavy);
                    }
                    if (_timer <= 0f) BeginStrike();
                    break;

                case EnemyState.Strike:
                    if (_timer <= 0f) ResolveStrike();
                    break;

                case EnemyState.ComboGap:
                    if (_timer <= 0f) BeginTelegraph();
                    break;

                case EnemyState.Recover:
                    if (_timer <= 0f) EnterIdle();
                    break;

                case EnemyState.Staggered:
                case EnemyState.Stunned:
                    if (_timer <= 0f)
                    {
                        AnimBool(AnimParams.Stunned, false);
                        ConsecutiveHitsTaken = 0;
                        EnterIdle();
                    }
                    break;

                case EnemyState.Transition:
                    if (_timer <= 0f) EnterIdle();
                    break;
            }
        }

        // ------------------------------------------------------------------ Saldırı akışı

        protected void EnterIdle()
        {
            if (TryBeginTransition()) return;

            State = EnemyState.Idle;
            _timer = UnityEngine.Random.Range(tuning.idleMin, tuning.idleMax) / SpeedMultiplier;
            AnimFloat(AnimParams.Speed, SpeedMultiplier);
        }

        private void StartCombo()
        {
            if (player == null || player.IsDead)
            {
                _fighting = false;
                return;
            }

            // Oyuncu özel yetenek sinematiğindeyken saldırı başlatma.
            if (player.IsInSpecial)
            {
                _timer = 0.25f;
                return;
            }

            _combo.Clear();
            BuildCombo(_combo);
            if (_combo.Count == 0)
            {
                EnterIdle();
                return;
            }

            _stepIndex = 0;
            _allDefended = true;
            BeginTelegraph();
        }

        private void BeginTelegraph()
        {
            EnemyAttackStep step = _combo[_stepIndex];
            float speed = SpeedMultiplier;
            float telegraph = tuning.telegraphTime / speed;
            if (step.isHeavy) telegraph *= tuning.heavyTelegraphScale;

            State = EnemyState.Telegraph;
            AnimBool(AnimParams.Heavy, step.isHeavy);

            if (step.isFeint)
            {
                float fakeTime = telegraph * tuning.feintFakePortion;
                float realTime = Mathf.Max(tuning.feintMinRealTime, telegraph - fakeTime);
                _feintPending = true;
                _feintSwitchAt = realTime;
                _timer = fakeTime + realTime;
                ShowTelegraph(step.feintDirection, _timer, step.isHeavy);
            }
            else
            {
                _feintPending = false;
                _timer = telegraph;
                ShowTelegraph(step.direction, telegraph, step.isHeavy);
            }
        }

        private void BeginStrike()
        {
            EnemyAttackStep step = _combo[_stepIndex];
            State = EnemyState.Strike;
            _timer = tuning.strikeTime / SpeedMultiplier;

            AnimInt(AnimParams.Direction, (int)step.direction);
            AnimTrigger(AnimParams.Attack);
            if (weaponTrail != null) weaponTrail.Play(_timer + 0.1f, step.isHeavy ? TrailStyle.Heavy : TrailStyle.Normal);
        }

        private void ResolveStrike()
        {
            EnemyAttackStep step = _combo[_stepIndex];

            AttackData attack = new AttackData
            {
                direction = step.direction,
                damage = tuning.baseDamage * (step.isHeavy ? tuning.heavyDamageMultiplier : 1f),
                shieldDamage = step.isHeavy ? tuning.heavyShieldDamage : tuning.shieldDamage,
                isHeavy = step.isHeavy,
                comboIndex = _stepIndex,
                comboLength = _combo.Count
            };

            HitOutcome outcome = player.ReceiveAttack(attack);
            ClearTelegraph();

            if (outcome == HitOutcome.Parried)
            {
                // Kılıçlar çarpıştı: kombo kesilir, denge bozulur, ceza penceresi açılır.
                EnterStagger(tuning.parriedStagger, true);
                return;
            }

            bool defended = outcome == HitOutcome.Blocked || outcome == HitOutcome.Dodged;
            if (!defended) _allDefended = false;

            if (player.IsDead)
            {
                _fighting = false;
                State = EnemyState.Idle;
                return;
            }

            _stepIndex++;
            float speed = SpeedMultiplier;

            if (_stepIndex < _combo.Count)
            {
                State = EnemyState.ComboGap;
                _timer = tuning.comboGap / speed;
            }
            else if (_allDefended)
            {
                // Kombonun tamamı savunuldu: "ŞİMDİ SALDIR!"
                EnterStagger(tuning.punishDuration, true);
            }
            else
            {
                State = EnemyState.Recover;
                _timer = tuning.recoverTime / speed;
            }
        }

        private void EnterStagger(float duration, bool openPunishWindow)
        {
            ClearTelegraph();
            State = EnemyState.Staggered;
            _timer = duration;
            AnimTrigger(AnimParams.Stagger);
            AnimBool(AnimParams.Stunned, true);

            if (openPunishWindow && punishWindow != null) punishWindow.Open(duration);
        }

        private void ShowTelegraph(SwipeDirection dir, float duration, bool heavy)
        {
            AnimInt(AnimParams.Direction, (int)dir);
            AnimTrigger(AnimParams.Telegraph);
            if (telegraphFlash != null) telegraphFlash.Flash(duration, heavy);
            GameEvents.RaiseTelegraph(dir, duration, heavy);
        }

        private void ClearTelegraph()
        {
            _feintPending = false;
            if (telegraphFlash != null) telegraphFlash.Stop();
            GameEvents.RaiseTelegraphCleared();
        }

        /// <summary>Bekleme süresini atlayıp hemen saldırıya geç (karşı saldırı).</summary>
        protected void RequestImmediateAttack()
        {
            if (State == EnemyState.Idle) _attackNow = true;
        }

        // ------------------------------------------------------------------ Hasar alma

        /// <summary>Oyuncunun vuruşu isabet anında burayı çağırır.</summary>
        public HitOutcome ReceivePlayerAttack(AttackData attack)
        {
            if (IsDead) return HitOutcome.Ignored;

            bool forcedBlock = State == EnemyState.Transition;
            bool canBlock = State == EnemyState.Idle || State == EnemyState.Recover;
            bool blocked = forcedBlock || (canBlock && UnityEngine.Random.value < GetBlockChance(attack));

            HitOutcome outcome;
            float dealt = 0f;
            bool guardBroke = false;

            if (blocked)
            {
                outcome = HitOutcome.Blocked;
                ConsecutiveHitsTaken = 0;
                AnimTrigger(AnimParams.BlockImpact);

                // Bloklanan her vuruş gardı eritir; Şeşper bunu birkaç vuruşta bitirir.
                if (!forcedBlock && guardDurability > 0f)
                {
                    _guard -= attack.shieldDamage;
                    guardBroke = _guard <= 0f;
                }
            }
            else
            {
                outcome = attack.isCritical ? HitOutcome.Critical : HitOutcome.Hit;
                float effectiveArmor = armor * (1f - Mathf.Clamp01(attack.armorPenetration));
                dealt = ApplyDamage(attack.damage * (1f - effectiveArmor));
                ConsecutiveHitsTaken++;
                if (!IsDead)
                {
                    AnimTrigger(AnimParams.Hit);
                    if (attack.isCritical) ApplyBleed(attack.bleedDps, attack.bleedDuration);
                }
            }

            GameEvents.RaiseHitResolved(new HitInfo
            {
                attackerIsPlayer = true,
                attack = attack,
                outcome = outcome,
                damageDealt = dealt,
                point = HitPoint
            });

            if (IsDead) return outcome;

            if (guardBroke)
            {
                _guard = guardDurability;
                GameEvents.RaiseCrowdCheer("Gard kırıldı!", 2);
                EnterStagger(guardBrokenStagger, false);
            }
            else if (blocked)
            {
                OnBlockedPlayerAttack(attack);
            }
            else
            {
                OnDamaged(attack, dealt);
            }

            return outcome;
        }

        /// <summary>Osmanlı Tokadı: her şeyi keser, gardı düşürür ve sersemletir. Bloklanamaz.</summary>
        public void ApplyShockBlow(float damage, float stunDuration)
        {
            if (IsDead) return;

            ClearTelegraph();
            State = EnemyState.Stunned;
            _timer = stunDuration;
            AnimTrigger(AnimParams.Stagger);
            AnimBool(AnimParams.Stunned, true);

            AttackData attack = new AttackData
            {
                direction = SwipeDirection.Left,
                damage = damage,
                isCritical = true,
                isSpecial = true
            };

            float dealt = ApplyDamage(damage);

            GameEvents.RaiseHitResolved(new HitInfo
            {
                attackerIsPlayer = true,
                attack = attack,
                outcome = HitOutcome.Critical,
                damageDealt = dealt,
                point = HitPoint
            });

            if (!IsDead) OnDamaged(attack, dealt);
        }

        protected override void OnDeath()
        {
            _fighting = false;
            ClearTelegraph();
            State = EnemyState.Dead;
            if (punishWindow != null) punishWindow.Close();
            base.OnDeath();
        }

        // ------------------------------------------------------------------ Özelleştirme noktaları

        /// <summary>Bir sonraki komboyu doldurur. Varsayılan: rastgele yönlü 1-2 darbe.</summary>
        protected virtual void BuildCombo(List<EnemyAttackStep> combo)
        {
            int length = UnityEngine.Random.Range(tuning.minCombo, tuning.maxCombo + 1);
            SwipeDirection previous = DirectionUtil.RandomDirection();

            for (int i = 0; i < length; i++)
            {
                SwipeDirection dir = DirectionUtil.RandomOther(previous, 2);
                previous = dir;

                bool heavy = i == length - 1 && UnityEngine.Random.value < tuning.heavyChance;
                combo.Add(heavy ? EnemyAttackStep.Heavy(dir) : EnemyAttackStep.Normal(dir));
            }
        }

        protected virtual float GetBlockChance(AttackData attack)
        {
            float chance = tuning.blockChance + ConsecutiveHitsTaken * tuning.adaptiveBlockPerHit;
            return Mathf.Min(chance, tuning.maxBlockChance);
        }

        /// <summary>Idle'a dönerken çağrılır. true dönerse alt sınıf durumu devralmıştır.</summary>
        protected virtual bool TryBeginTransition()
        {
            return false;
        }

        /// <summary>Alt sınıfın faz geçişini başlatması için.</summary>
        protected void EnterTransition(float duration)
        {
            ClearTelegraph();
            State = EnemyState.Transition;
            _timer = duration;
            ConsecutiveHitsTaken = 0;
        }

        protected virtual void OnDamaged(AttackData attack, float dealt) { }

        protected virtual void OnBlockedPlayerAttack(AttackData attack) { }
    }
}
