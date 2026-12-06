using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DeliveryService.Mok.Saving
{
    // 완료된 파일만 교체한다. 실패한 쓰기가 이전 저장을 훼손하지 않는다.
    public static class SaveStore
    {
        [Serializable] sealed class Envelope { public string payload, checksum; }
#if UNITY_EDITOR
        public static string TestFolder;
#endif
        public static string Folder {
            get {
#if UNITY_EDITOR
                if (!string.IsNullOrEmpty(TestFolder)) return TestFolder;
#endif
                return Path.Combine(Application.persistentDataPath, "Saves");
            }
        }
        public static string PathFor(bool challenge) => Path.Combine(Folder, challenge ? "challenge.json" : "story.json");
        static string Hash(string text) { using var hash = SHA256.Create(); return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text))); }
        public static void Write(string path, SaveData data)
        {
            string payload = JsonUtility.ToJson(data);
            string json = JsonUtility.ToJson(new Envelope { payload = payload, checksum = Hash(payload) });
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            { var bytes = Encoding.UTF8.GetBytes(json); stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
            ReadFile(temporary);
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }
        public static SaveData ReadFile(string path)
        {
            var file = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            if (file == null || string.IsNullOrEmpty(file.payload) || Hash(file.payload) != file.checksum) throw new IOException("저장 파일이 손상되었습니다.");
            var data = JsonUtility.FromJson<SaveData>(file.payload);
            if (data == null || data.version != 1 || string.IsNullOrEmpty(data.scene)) throw new IOException("지원하지 않는 저장 파일입니다.");
            return data;
        }
        public static bool TryRead(bool challenge, out SaveData data, out string error)
        {
            data = null; error = "저장된 게임이 없습니다.";
            foreach (string path in new[] { PathFor(challenge), PathFor(challenge) + ".bak" })
            {
                if (!File.Exists(path)) continue;
                try { var candidate = ReadFile(path); if (candidate.challenge != challenge) throw new IOException("저장 모드가 일치하지 않습니다."); data = candidate; error = ""; return true; }
                catch (Exception e) { error = e.Message; }
            }
            return false;
        }
    }
}
