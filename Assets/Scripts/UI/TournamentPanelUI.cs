using System;
using SwordDuel.Core;
using SwordDuel.Data;
using SwordDuel.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>
    /// Turnuva İlerlemesi sekmesi: 5 bölümün durumu, Yenilmezlik Madalyaları ve
    /// açık bölümleri baştan oynama (madalya için yeniden deneme).
    /// </summary>
    public class TournamentPanelUI : MonoBehaviour
    {
        [Serializable]
        public class ChapterRow
        {
            public TMP_Text titleText;
            public TMP_Text progressText;
            [Tooltip("Yenilmezlik Madalyası simgesi.")]
            public GameObject medalIcon;
            public GameObject lockIcon;
            [Tooltip("Bölümü baştan başlat (isteğe bağlı).")]
            public Button replayButton;
        }

        [SerializeField] private DuelManager duelManager;
        [Tooltip("Veritabanındaki bölüm sırasıyla aynı sırada.")]
        [SerializeField] private ChapterRow[] rows;

        [SerializeField] private string lockedLabel = "Kilitli";
        [SerializeField] private string completedLabel = "Tamamlandı";
        [SerializeField] private string progressFormat = "{0} / {1}";

        private bool _wired;

        private void OnEnable()
        {
            WireButtons();
            Refresh();
        }

        private void WireButtons()
        {
            if (_wired || rows == null) return;
            _wired = true;

            for (int i = 0; i < rows.Length; i++)
            {
                int index = i; // lambda için kopya
                if (rows[i] != null && rows[i].replayButton != null)
                    rows[i].replayButton.onClick.AddListener(() => Replay(index));
            }
        }

        private void Refresh()
        {
            GameSession session = GameSession.Instance;
            if (session == null || rows == null) return;

            GameDatabase db = session.Database;
            StoryProgression story = session.Story;

            for (int i = 0; i < rows.Length; i++)
            {
                ChapterRow row = rows[i];
                if (row == null) continue;

                if (i >= db.ChapterCount)
                {
                    if (row.titleText != null) row.titleText.text = string.Empty;
                    if (row.progressText != null) row.progressText.text = string.Empty;
                    if (row.medalIcon != null) row.medalIcon.SetActive(false);
                    if (row.lockIcon != null) row.lockIcon.SetActive(false);
                    if (row.replayButton != null) row.replayButton.gameObject.SetActive(false);
                    continue;
                }

                ChapterDefinition chapter = db.GetChapter(i);
                ChapterRecord record = story.GetRecord(i);
                bool unlocked = story.IsUnlocked(i);
                bool current = i == story.ChapterIndex;

                if (row.titleText != null) row.titleText.text = chapter.title;

                if (row.progressText != null)
                {
                    if (!unlocked) row.progressText.text = lockedLabel;
                    else if (current) row.progressText.text = string.Format(progressFormat, story.OpponentIndex, chapter.OpponentCount);
                    else if (record.completed) row.progressText.text = completedLabel;
                    else row.progressText.text = string.Format(progressFormat, 0, chapter.OpponentCount);
                }

                if (row.medalIcon != null) row.medalIcon.SetActive(record.medal);
                if (row.lockIcon != null) row.lockIcon.SetActive(!unlocked);
                if (row.replayButton != null) row.replayButton.gameObject.SetActive(unlocked && (!current || story.OpponentIndex > 0));
            }
        }

        private void Replay(int chapterIndex)
        {
            GameSession session = GameSession.Instance;
            if (session == null || duelManager == null || duelManager.HasStarted) return;

            // Sıradaki rakip değişti: sahneyi yenile ki arena ve rakip yeniden kurulsun.
            if (session.Story.RestartChapter(chapterIndex)) duelManager.Restart();
        }
    }
}
