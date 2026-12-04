using SwordDuel.Combat;
using SwordDuel.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>Yetenekler sekmesi: seviye atladıkça kazanılan puanları Güç, Çeviklik ve Dayanıklılığa dağıtır.</summary>
    public class SkillsPanelUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text pointsText;
        [SerializeField] private string pointsFormat = "Dağıtılacak Puan: {0}";

        [Header("Güç")]
        [SerializeField] private TMP_Text strengthText;
        [SerializeField] private Button strengthButton;

        [Header("Çeviklik")]
        [SerializeField] private TMP_Text agilityText;
        [SerializeField] private Button agilityButton;

        [Header("Dayanıklılık")]
        [SerializeField] private TMP_Text enduranceText;
        [SerializeField] private Button enduranceButton;

        [Header("Özet")]
        [SerializeField] private TMP_Text summaryText;

        private PlayerProfile _profile;
        private bool _wired;

        private void OnEnable()
        {
            _profile = GameSession.Instance != null ? GameSession.Instance.Profile : null;
            if (_profile == null) return;

            if (!_wired)
            {
                _wired = true;
                if (strengthButton != null) strengthButton.onClick.AddListener(() => Allocate(StatType.Strength));
                if (agilityButton != null) agilityButton.onClick.AddListener(() => Allocate(StatType.Agility));
                if (enduranceButton != null) enduranceButton.onClick.AddListener(() => Allocate(StatType.Endurance));
            }

            _profile.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (_profile != null) _profile.Changed -= Refresh;
        }

        private void Allocate(StatType type)
        {
            if (_profile != null) _profile.AllocateStat(type);
        }

        private void Refresh()
        {
            bool hasPoints = _profile.StatPoints > 0;

            if (pointsText != null) pointsText.text = string.Format(pointsFormat, _profile.StatPoints);
            if (strengthText != null) strengthText.text = "Güç  " + _profile.GetStat(StatType.Strength);
            if (agilityText != null) agilityText.text = "Çeviklik  " + _profile.GetStat(StatType.Agility);
            if (enduranceText != null) enduranceText.text = "Dayanıklılık  " + _profile.GetStat(StatType.Endurance);

            if (strengthButton != null) strengthButton.interactable = hasPoints;
            if (agilityButton != null) agilityButton.interactable = hasPoints;
            if (enduranceButton != null) enduranceButton.interactable = hasPoints;

            if (summaryText != null)
            {
                PlayerCombatStats s = _profile.ComputeStats();
                summaryText.text =
                    "Can: " + Mathf.RoundToInt(s.maxHealth) +
                    "\nHasar: %" + Mathf.RoundToInt(s.damageMultiplier * 100f) +
                    "\nSaldırı Hızı: %" + Mathf.RoundToInt(s.attackSpeed * 100f) +
                    "\nKritik Şansı: %" + Mathf.RoundToInt(s.critChance * 100f) +
                    "\nKalkan: " + Mathf.RoundToInt(s.shieldDurability) +
                    "\nHasar Azaltma: %" + Mathf.RoundToInt(s.damageReduction * 100f);
            }
        }
    }
}
