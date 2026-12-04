using System.Collections.Generic;
using SwordDuel.Combat;
using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.AI
{
    /// <summary>
    /// Final boss: Baş Yeniçeri (Yeniçeri Ağası). Börk, kaftan, yatağan ve kalkan.
    /// Faz 1 (%100-%50): yüksek kalkan disiplini, 3'lü hızlı yatağan komboları.
    /// Faz 2 (%50 altı, Öfke ve Mehter Modu): daha hızlı, sahte hamleler (feint),
    /// kalkan kıran ağır darbeler ve bloktan karşı saldırı.
    /// </summary>
    public class JanissaryBossAI : EnemyAIController
    {
        [Header("Faz 1 - Kalkan Disiplini")]
        [Range(0f, 1f)]
        [SerializeField] private float phase1BlockChance = 0.6f;
        [Range(0f, 1f)]
        [SerializeField] private float phase1CounterChance = 0.25f;

        [Header("Faz 2 - Öfke ve Mehter Modu")]
        [Range(0.1f, 0.9f)]
        [SerializeField] private float phase2HealthThreshold = 0.5f;
        [SerializeField] private float phase2SpeedMultiplier = 1.35f;
        [Range(0f, 1f)]
        [SerializeField] private float phase2BlockChance = 0.4f;
        [Range(0f, 1f)]
        [SerializeField] private float phase2CounterChance = 0.55f;
        [Range(0f, 1f)]
        [SerializeField] private float feintChance = 0.4f;
        [SerializeField] private int maxFeintsPerCombo = 2;
        [Range(0f, 1f)]
        [SerializeField] private float heavyFinisherChance = 0.45f;
        [Tooltip("Faz geçişindeki kükreme süresi; bu sürede boss dokunulmazdır.")]
        [SerializeField] private float transitionDuration = 1.8f;

        // Öğrenilebilir yatağan kalıpları: oyuncu tekrar ettikçe ritmi okur.
        private static readonly SwipeDirection[][] Phase1Patterns =
        {
            new[] { SwipeDirection.Right, SwipeDirection.Left, SwipeDirection.Down },
            new[] { SwipeDirection.DownLeft, SwipeDirection.DownRight, SwipeDirection.Up },
            new[] { SwipeDirection.Left, SwipeDirection.Right, SwipeDirection.Left },
            new[] { SwipeDirection.Up, SwipeDirection.DownRight, SwipeDirection.DownLeft },
            new[] { SwipeDirection.Down, SwipeDirection.UpLeft, SwipeDirection.Right }
        };

        private static readonly SwipeDirection[][] Phase2Patterns =
        {
            new[] { SwipeDirection.Right, SwipeDirection.Left, SwipeDirection.Right, SwipeDirection.Down },
            new[] { SwipeDirection.UpLeft, SwipeDirection.DownRight, SwipeDirection.UpRight, SwipeDirection.DownLeft },
            new[] { SwipeDirection.Left, SwipeDirection.Down, SwipeDirection.Right, SwipeDirection.Up, SwipeDirection.Down },
            new[] { SwipeDirection.DownRight, SwipeDirection.DownLeft, SwipeDirection.Up },
            new[] { SwipeDirection.Up, SwipeDirection.Left, SwipeDirection.Right, SwipeDirection.DownLeft, SwipeDirection.DownRight }
        };

        private bool _phase2Pending;
        private int _lastPattern = -1;

        public int Phase { get; private set; } = 1;

        protected override float SpeedMultiplier
        {
            get { return Phase >= 2 ? phase2SpeedMultiplier : 1f; }
        }

        /// <summary>Bileşen eklendiğinde boss'a uygun varsayılanlar.</summary>
        private void Reset()
        {
            maxHealth = 420f;
            tuning = new EnemyTuning
            {
                baseDamage = 14f,
                shieldDamage = 24f,
                heavyDamageMultiplier = 2f,
                telegraphTime = 0.6f,
                heavyTelegraphScale = 1.35f,
                strikeTime = 0.28f,
                comboGap = 0.16f,
                idleMin = 1.1f,
                idleMax = 2f,
                recoverTime = 0.7f,
                minCombo = 3,
                maxCombo = 3,
                blockChance = 0.6f,
                adaptiveBlockPerHit = 0.1f,
                maxBlockChance = 0.92f,
                parriedStagger = 1.4f,
                punishDuration = 1.7f,
                feintFakePortion = 0.55f,
                feintMinRealTime = 0.3f
            };
        }

        protected override void BuildCombo(List<EnemyAttackStep> combo)
        {
            SwipeDirection[][] patterns = Phase >= 2 ? Phase2Patterns : Phase1Patterns;

            int index = Random.Range(0, patterns.Length);
            if (index == _lastPattern) index = (index + 1) % patterns.Length;
            _lastPattern = index;

            SwipeDirection[] pattern = patterns[index];

            if (Phase < 2)
            {
                // Faz 1: 3'lü hızlı, dürüst yatağan kombosu.
                for (int i = 0; i < pattern.Length; i++) combo.Add(EnemyAttackStep.Normal(pattern[i]));
                return;
            }

            // Faz 2: araya sahte hamleler, sona kalkan kıran ağır darbe.
            int feints = 0;
            for (int i = 0; i < pattern.Length; i++)
            {
                SwipeDirection real = pattern[i];
                bool isLast = i == pattern.Length - 1;

                if (isLast && Random.value < heavyFinisherChance)
                {
                    combo.Add(EnemyAttackStep.Heavy(real));
                }
                else if (feints < maxFeintsPerCombo && Random.value < feintChance)
                {
                    // Çoğunlukla tam ters yönden, bazen çaprazdan gelir.
                    SwipeDirection fake = Random.value < 0.6f
                        ? real.Opposite()
                        : DirectionUtil.RandomOther(real, 2);
                    combo.Add(EnemyAttackStep.Feint(fake, real));
                    feints++;
                }
                else
                {
                    combo.Add(EnemyAttackStep.Normal(real));
                }
            }
        }

        protected override float GetBlockChance(AttackData attack)
        {
            float baseChance = Phase >= 2 ? phase2BlockChance : phase1BlockChance;
            float chance = baseChance + ConsecutiveHitsTaken * tuning.adaptiveBlockPerHit;
            return Mathf.Min(chance, tuning.maxBlockChance);
        }

        protected override void OnBlockedPlayerAttack(AttackData attack)
        {
            float counterChance = Phase >= 2 ? phase2CounterChance : phase1CounterChance;
            if (Random.value < counterChance) RequestImmediateAttack();
        }

        protected override void OnDamaged(AttackData attack, float dealt)
        {
            if (Phase != 1 || _phase2Pending) return;
            if (HealthNormalized > phase2HealthThreshold) return;

            _phase2Pending = true;

            // Gard halindeyse hemen kükre; sersemlemişse/dengesizse toparlanınca geçer.
            if (State == EnemyState.Idle || State == EnemyState.Recover) EnterIdle();
        }

        protected override bool TryBeginTransition()
        {
            if (!_phase2Pending) return false;

            _phase2Pending = false;
            Phase = 2;

            if (punishWindow != null) punishWindow.Close();
            EnterTransition(transitionDuration);
            AnimTrigger(AnimParams.Roar);
            AnimFloat(AnimParams.Speed, phase2SpeedMultiplier);

            GameEvents.RaiseBossPhaseChanged(2);
            return true;
        }
    }
}
