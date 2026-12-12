// 〔2026-12-12 Codex 改〕
using System;
using System.IO;
using GameJam.Core;
using UnityEngine;

namespace GameJam.Game
{
    public static class SaveService
    {
        private static string Slot => Path.Combine(Application.persistentDataPath, "save.json");
        public static bool HasSave => File.Exists(Slot);

        public static void Save(GameSession session)
        {
            var path = Slot;
            var json = JsonUtility.ToJson(SaveData.From(session.State));
            Directory.CreateDirectory(Application.persistentDataPath);
            var temp = path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        public static bool TryLoad(out GameSession session, out string reasonKey)
        {
            session = null;
            reasonKey = "save.corrupt";
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(Slot));
                return data != null && data.TryRestore(out session, out reasonKey);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                          error is ArgumentException)
            {
                return false;
            }
        }

        public static void Delete()
        {
            File.Delete(Slot);
            File.Delete(Slot + ".tmp");
        }
    }
}
