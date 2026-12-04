using SwordDuel.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>Hub üst çubuğu: seviye, Can / XP barı, Gümüş ve Altın bakiyesi.</summary>
    public class ProfileBarUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private Image xpFill;
        [SerializeField] private TMP_Text xpText;
        [SerializeField] private TMP_Text silverText;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private string levelFormat = "Seviye {0}";
        [SerializeField] private string healthFormat = "Can {0}";

        private PlayerProfile _profile;

        private void OnEnable()
        {
            // GameSession.Awake (-200) bu noktada çoktan çalışmıştır.
            _profile = GameSession.Instance != null ? GameSession.Instance.Profile : null;
            if (_profile == null) return;

            _profile.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (_profile != null) _profile.Changed -= Refresh;
            _profile = null;
        }

        private void Refresh()
        {
            if (levelText != null) levelText.text = string.Format(levelFormat, _profile.Level);

            if (healthText != null)
                healthText.text = string.Format(healthFormat, Mathf.RoundToInt(_profile.ComputeStats().maxHealth));

            int needed = Mathf.Max(1, _profile.XpToNextLevel);
            if (xpFill != null) xpFill.fillAmount = _profile.IsMaxLevel ? 1f : (float)_profile.Xp / needed;
            if (xpText != null) xpText.text = _profile.IsMaxLevel ? "MAX" : _profile.Xp + " / " + needed + " XP";

            if (silverText != null) silverText.text = _profile.Silver.ToString("N0");
            if (goldText != null) goldText.text = _profile.Gold.ToString("N0");
        }
    }
}
