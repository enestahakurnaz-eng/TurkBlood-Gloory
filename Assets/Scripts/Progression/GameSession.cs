using SwordDuel.Data;
using UnityEngine;

namespace SwordDuel.Progression
{
    /// <summary>
    /// Sahneler arası kalıcı oturum: kaydı yükler, profil ve hikâye servislerini sunar.
    /// Arena sahnesine bir kez konur; sahne yeniden yüklendiğinde kopyası kendini yok eder.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }

        [SerializeField] private GameDatabase database;

        private SaveData _data;

        public GameDatabase Database { get { return database; } }
        public PlayerProfile Profile { get; private set; }
        public StoryProgression Story { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            if (database == null)
            {
                Debug.LogError("GameSession: GameDatabase atanmamış.", this);
                return;
            }

            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            _data = SaveSystem.Load();
            Profile = new PlayerProfile(_data, database, Save);
            Story = new StoryProgression(_data, database, Save);

            AudioListener.volume = Profile.MasterVolume;
        }

        public void Save()
        {
            if (_data != null) SaveSystem.Save(_data);
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && Instance == this) Save();
        }

        private void OnApplicationQuit()
        {
            if (Instance == this) Save();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
