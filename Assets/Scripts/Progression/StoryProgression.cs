using System;
using SwordDuel.Data;
using UnityEngine;

namespace SwordDuel.Progression
{
    public struct StoryOutcome
    {
        public bool chapterCompleted;
        public bool medalEarned;     // Yenilmezlik Madalyası bu maçla kazanıldı
        public bool storyCompleted;  // Baş Yeniçeri ilk kez yenildi
        public int medalGold;
    }

    /// <summary>
    /// 5 bölümlük hikâye ilerlemesi. Her bölüm sırayla dövüşülen rakiplerden oluşur;
    /// bölüm hiç yenilmeden biterse Yenilmezlik Madalyası verilir.
    /// </summary>
    public class StoryProgression
    {
        private readonly SaveData _data;
        private readonly GameDatabase _db;
        private readonly Action _save;

        public event Action Changed;

        public StoryProgression(SaveData data, GameDatabase database, Action save)
        {
            _data = data;
            _db = database;
            _save = save;
            Sanitize();
        }

        public int ChapterIndex { get { return _data.chapterIndex; } }
        public int OpponentIndex { get { return _data.opponentIndex; } }
        public bool StoryCompleted { get { return _data.storyCompleted; } }
        public ChapterDefinition CurrentChapter { get { return _db.GetChapter(_data.chapterIndex); } }

        public OpponentDefinition CurrentOpponent
        {
            get
            {
                ChapterDefinition chapter = CurrentChapter;
                if (chapter == null || chapter.OpponentCount == 0) return null;
                return chapter.opponents[Mathf.Clamp(_data.opponentIndex, 0, chapter.OpponentCount - 1)];
            }
        }

        public bool IsUnlocked(int chapterIndex)
        {
            return chapterIndex >= 0 && chapterIndex <= _data.highestUnlockedChapter;
        }

        /// <summary>Bölüm kaydını döndürür; yoksa oluşturur.</summary>
        public ChapterRecord GetRecord(int chapterIndex)
        {
            ChapterDefinition chapter = _db.GetChapter(chapterIndex);
            string id = chapter != null ? chapter.id : "chapter_" + chapterIndex;

            for (int i = 0; i < _data.chapters.Count; i++)
            {
                if (_data.chapters[i].chapterId == id) return _data.chapters[i];
            }

            ChapterRecord record = new ChapterRecord { chapterId = id };
            _data.chapters.Add(record);
            return record;
        }

        /// <summary>İçerik değiştiyse (bölüm silindi vb.) kayıttaki indeksleri geçerli aralığa çeker.</summary>
        private void Sanitize()
        {
            int lastChapter = Mathf.Max(0, _db.ChapterCount - 1);
            _data.highestUnlockedChapter = Mathf.Clamp(_data.highestUnlockedChapter, 0, lastChapter);
            _data.chapterIndex = Mathf.Clamp(_data.chapterIndex, 0, _data.highestUnlockedChapter);

            ChapterDefinition chapter = CurrentChapter;
            int lastOpponent = chapter != null ? Mathf.Max(0, chapter.OpponentCount - 1) : 0;
            _data.opponentIndex = Mathf.Clamp(_data.opponentIndex, 0, lastOpponent);
        }

        /// <summary>Maç sonucunu işler: sıradaki rakibe geçer, bölümü kapatır, madalyayı verir.</summary>
        public StoryOutcome ReportResult(bool won)
        {
            StoryOutcome outcome = new StoryOutcome();
            ChapterDefinition chapter = CurrentChapter;
            if (chapter == null) return outcome;

            ChapterRecord record = GetRecord(_data.chapterIndex);

            if (!won)
            {
                record.lossesThisRun++;
                Commit();
                return outcome;
            }

            _data.opponentIndex++;

            if (_data.opponentIndex >= chapter.OpponentCount)
            {
                outcome.chapterCompleted = true;
                record.completed = true;

                if (record.lossesThisRun == 0 && !record.medal)
                {
                    record.medal = true;
                    outcome.medalEarned = true;
                    outcome.medalGold = chapter.medalGoldReward;
                }

                int lastChapter = _db.ChapterCount - 1;
                if (_data.chapterIndex >= lastChapter)
                {
                    // Büyük final bitti: son bölüm tekrar oynanabilir kalır.
                    if (!_data.storyCompleted) outcome.storyCompleted = true;
                    _data.storyCompleted = true;
                }
                else
                {
                    _data.chapterIndex++;
                    _data.highestUnlockedChapter = Mathf.Max(_data.highestUnlockedChapter, _data.chapterIndex);
                }

                _data.opponentIndex = 0;
                GetRecord(_data.chapterIndex).lossesThisRun = 0; // yeni deneme temiz başlar
            }

            Commit();
            return outcome;
        }

        /// <summary>Açık bir bölümü baştan başlatır (madalya için yeniden deneme).</summary>
        public bool RestartChapter(int chapterIndex)
        {
            if (!IsUnlocked(chapterIndex)) return false;

            _data.chapterIndex = chapterIndex;
            _data.opponentIndex = 0;
            GetRecord(chapterIndex).lossesThisRun = 0;
            Commit();
            return true;
        }

        private void Commit()
        {
            _save();
            Changed?.Invoke();
        }
    }
}
