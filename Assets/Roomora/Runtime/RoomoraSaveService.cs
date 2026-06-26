using System.IO;
using UnityEngine;

namespace Roomora
{
    public static class RoomoraSaveService
    {
        private const string SaveFileName = "roomora_layout.json";

        public static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        public static void Save(RoomLayoutData layout)
        {
            var json = JsonUtility.ToJson(layout, true);
            File.WriteAllText(SavePath, json);
            Debug.Log("Roomora layout saved to " + SavePath);
        }

        public static bool TryLoad(out RoomLayoutData layout)
        {
            layout = null;
            if (!File.Exists(SavePath))
            {
                return false;
            }

            var json = File.ReadAllText(SavePath);
            layout = JsonUtility.FromJson<RoomLayoutData>(json);
            return layout != null;
        }

        public static void Delete()
        {
            if (File.Exists(SavePath))
            {
                File.Delete(SavePath);
            }
        }
    }
}
