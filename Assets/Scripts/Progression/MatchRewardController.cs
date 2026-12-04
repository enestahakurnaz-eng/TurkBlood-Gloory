using System;
using SwordDuel.Core;
using SwordDuel.Data;
using UnityEngine;

namespace SwordDuel.Progression
{
    public struct MatchResult
    {
        public bool won;
        public string opponentName;
        public int silver;
        public int gold;
        public int xp;
        public bool doubled;
        public bool leveledUp;
        public StoryOutcome story;
    }

    /// <summary>
    /// Düello bitince ödülü hesaplar ve hemen verir (oyun kapansa da kaybolmaz),
    /// hikâyeyi ilerletir. "Ödülü 2'ye Katla" reklamı izlenirse aynı miktar bir kez daha eklenir.
    /// </summary>
    public class MatchRewardController : MonoBehaviour
    {
        [SerializeField] private MatchBootstrapper bootstrapper;

        public event Action<MatchResult> ResultReady;

        private bool _hasResult;
        private MatchResult _result;

        public bool HasResult { get { return _hasResult; } }
        public MatchResult Result { get { return _result; } }
        public bool CanDouble { get { return _hasResult && !_result.doubled && (_result.silver > 0 || _result.xp > 0); } }

        private void OnEnable()
        {
            GameEvents.DuelEnded += HandleDuelEnded;
        }

        private void OnDisable()
        {
            GameEvents.DuelEnded -= HandleDuelEnded;
        }

        private void HandleDuelEnded(bool playerWon)
        {
            GameSession session = GameSession.Instance;
            if (session == null || _hasResult) return;

            GameDatabase db = session.Database;
            PlayerProfile profile = session.Profile;
            OpponentDefinition opponent = bootstrapper != null ? bootstrapper.Opponent : session.Story.CurrentOpponent;

            int silver = opponent != null ? opponent.silverReward : 0;
            int gold = opponent != null ? opponent.goldReward : 0;
            int xp = opponent != null ? opponent.xpReward : 0;

            if (!playerWon)
            {
                // Yenilgide teselli ödülü; altın yalnızca galibiyette.
                silver = Mathf.RoundToInt(silver * db.lossSilverFraction);
                xp = Mathf.RoundToInt(xp * db.lossXpFraction);
                gold = 0;
            }

            // Hikâyeyi ödülden önce ilerlet: madalya altını aynı ödüle eklenir.
            StoryOutcome story = session.Story.ReportResult(playerWon);
            gold += story.medalGold;

            int levelBefore = profile.Level;
            profile.ConsumeSharpenFight();
            profile.AddCurrency(silver, gold);
            profile.AddXp(xp);

            _result = new MatchResult
            {
                won = playerWon,
                opponentName = opponent != null ? opponent.displayName : string.Empty,
                silver = silver,
                gold = gold,
                xp = xp,
                leveledUp = profile.Level > levelBefore,
                story = story
            };
            _hasResult = true;

            ResultReady?.Invoke(_result);
        }

        /// <summary>Ödüllü reklam tamamlanınca çağrılır. Gümüş ve XP ikiye katlanır (altın ve madalya hariç).</summary>
        public bool DoubleReward()
        {
            if (!CanDouble) return false;

            PlayerProfile profile = GameSession.Instance.Profile;
            int levelBefore = profile.Level;

            profile.AddCurrency(_result.silver, 0);
            profile.AddXp(_result.xp);

            _result.silver *= 2;
            _result.xp *= 2;
            _result.doubled = true;
            if (profile.Level > levelBefore) _result.leveledUp = true;

            ResultReady?.Invoke(_result);
            return true;
        }
    }
}
