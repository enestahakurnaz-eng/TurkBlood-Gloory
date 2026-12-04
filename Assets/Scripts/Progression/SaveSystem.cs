using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace SwordDuel.Progression
{
    /// <summary>
    /// JSON tabanlı kayıt. Güvenlik önlemleri:
    /// - Bütünlük imzası (HMAC-SHA256): elle düzenlenen veya bozulan dosya reddedilir.
    /// - Atomik yazma: önce geçici dosyaya yazılır, sonra asıl dosyanın yerine konur.
    /// - Yedek: son geçerli kayıt .bak olarak tutulur, asıl dosya bozulursa ondan dönülür.
    /// Anahtar istemcide durduğu için bu, kararlı bir saldırganı durdurmaz; sıradan
    /// kurcalamayı ve bozuk dosyaları yakalar. Gerçek para içeren değerler sunucuda doğrulanmalıdır.
    /// WebGL'de dosya sistemi yerine PlayerPrefs (IndexedDB) kullanılır.
    /// </summary>
    public static class SaveSystem
    {
        private const string FileName = "save.json";
        private const string PrefsKey = "sword_duel_save";
        private const string Secret = "sd-7Qm2-kervansaray-4xT9"; // projeye özel bir değerle değiştirin

        [Serializable]
        private class Envelope
        {
            public string payload;
            public string signature;
        }

        private static string MainPath { get { return Path.Combine(Application.persistentDataPath, FileName); } }
        private static string BackupPath { get { return MainPath + ".bak"; } }
        private static string TempPath { get { return MainPath + ".tmp"; } }

        public static void Save(SaveData data)
        {
            if (data == null) return;

            try
            {
                string payload = JsonUtility.ToJson(data);
                Envelope envelope = new Envelope { payload = payload, signature = Sign(payload) };
                string text = JsonUtility.ToJson(envelope);

#if UNITY_WEBGL && !UNITY_EDITOR
                PlayerPrefs.SetString(PrefsKey, text);
                PlayerPrefs.Save();
#else
                File.WriteAllText(TempPath, text, Encoding.UTF8);
                if (File.Exists(MainPath)) File.Copy(MainPath, BackupPath, true);
                File.Copy(TempPath, MainPath, true);
                File.Delete(TempPath);
#endif
            }
            catch (Exception e)
            {
                Debug.LogError("SaveSystem: kayıt yazılamadı: " + e.Message);
            }
        }

        /// <summary>Geçerli kaydı döndürür; yoksa veya bozuksa yeni (boş) bir kayıt.</summary>
        public static SaveData Load()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SaveData data = Parse(PlayerPrefs.GetString(PrefsKey, string.Empty));
#else
            SaveData data = Parse(ReadFile(MainPath));
            if (data == null)
            {
                data = Parse(ReadFile(BackupPath));
                if (data != null) Debug.LogWarning("SaveSystem: asıl kayıt okunamadı, yedekten dönüldü.");
            }
#endif
            return data ?? new SaveData();
        }

        public static void DeleteAll()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
#else
            try
            {
                if (File.Exists(MainPath)) File.Delete(MainPath);
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
            }
            catch (Exception e)
            {
                Debug.LogError("SaveSystem: kayıt silinemedi: " + e.Message);
            }
#endif
        }

        private static string ReadFile(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("SaveSystem: dosya okunamadı: " + e.Message);
                return null;
            }
        }

        private static SaveData Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            try
            {
                Envelope envelope = JsonUtility.FromJson<Envelope>(text);
                if (envelope == null || string.IsNullOrEmpty(envelope.payload)) return null;

                if (Sign(envelope.payload) != envelope.signature)
                {
                    Debug.LogWarning("SaveSystem: imza uyuşmuyor, kayıt reddedildi.");
                    return null;
                }

                return JsonUtility.FromJson<SaveData>(envelope.payload);
            }
            catch (Exception e)
            {
                Debug.LogWarning("SaveSystem: kayıt çözümlenemedi: " + e.Message);
                return null;
            }
        }

        private static string Sign(string payload)
        {
            using (HMACSHA256 hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Secret)))
            {
                return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
            }
        }
    }
}
