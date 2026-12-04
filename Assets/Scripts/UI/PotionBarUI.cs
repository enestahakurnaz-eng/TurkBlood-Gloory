using SwordDuel.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>
    /// Dövüş içi iksir butonları. Diziler PotionType sırasıyla doldurulur:
    /// 0 = Can, 1 = Öfke, 2 = Kalkan Yenileme.
    /// </summary>
    public class PotionBarUI : MonoBehaviour
    {
        [SerializeField] private PotionBelt belt;
        [SerializeField] private Button[] buttons = new Button[3];
        [SerializeField] private TMP_Text[] countTexts = new TMP_Text[3];

        private bool _wired;

        private void OnEnable()
        {
            if (belt == null) return;

            if (!_wired)
            {
                _wired = true;
                for (int i = 0; i < buttons.Length; i++)
                {
                    PotionType type = (PotionType)i; // lambda için kopya
                    if (buttons[i] != null) buttons[i].onClick.AddListener(() => belt.Use(type));
                }
            }

            belt.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (belt != null) belt.Changed -= Refresh;
        }

        private void Refresh()
        {
            for (int i = 0; i < 3; i++)
            {
                int count = belt.GetCount((PotionType)i);
                if (i < countTexts.Length && countTexts[i] != null) countTexts[i].text = count.ToString();
                if (i < buttons.Length && buttons[i] != null) buttons[i].interactable = count > 0;
            }
        }
    }
}
