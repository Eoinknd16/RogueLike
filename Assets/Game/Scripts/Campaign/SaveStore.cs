using System;
using System.IO;
using UnityEngine;

namespace Roguelike.Campaign
{
    /// <summary>
    /// Reads and writes campaign records as JSON. Every write goes to a temp file first, the previous
    /// save becomes a rolling backup, then the temp file replaces it, so a crash mid-write can't lose
    /// both. A save that fails to read falls back to its backup.
    /// </summary>
    public sealed class SaveStore
    {
        public string Root { get; }

        public SaveStore(string root)
        {
            Root = root;
            Directory.CreateDirectory(Path.Combine(Root, "characters"));
            Directory.CreateDirectory(Path.Combine(Root, "worlds"));
        }

        /// <summary>The store under the player's save directory.</summary>
        public static SaveStore Default(string folder) => new(Path.Combine(Application.persistentDataPath, folder));

        string CharacterPath(string id) => Path.Combine(Root, "characters", id + ".json");
        string WorldPath(string id) => Path.Combine(Root, "worlds", id + ".json");

        public void Save(CharacterRecord c) => Write(CharacterPath(c.characterId), JsonUtility.ToJson(c, true));
        public void Save(WorldRecord w) => Write(WorldPath(w.worldId), JsonUtility.ToJson(w, true));

        public CharacterRecord LoadCharacter(string id) => Read<CharacterRecord>(CharacterPath(id), c => c != null && c.characterId == id);
        public WorldRecord LoadWorld(string id) => Read<WorldRecord>(WorldPath(id), w => w != null && w.worldId == id);

        /// <summary>IDs of every saved character, newest first.</summary>
        public string[] CharacterIds() => Ids("characters");
        public string[] WorldIds() => Ids("worlds");

        string[] Ids(string sub)
        {
            var files = new DirectoryInfo(Path.Combine(Root, sub)).GetFiles("*.json");
            Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            var ids = new string[files.Length];
            for (int i = 0; i < files.Length; i++) ids[i] = Path.GetFileNameWithoutExtension(files[i].Name);
            return ids;
        }

        static void Write(string path, string json)
        {
            string tmp = path + ".tmp", bak = path + ".bak";
            File.WriteAllText(tmp, json);
            if (File.Exists(path))
            {
                if (File.Exists(bak)) File.Delete(bak);
                File.Move(path, bak);
            }
            File.Move(tmp, path);
        }

        static T Read<T>(string path, Func<T, bool> valid) where T : class
        {
            foreach (var p in new[] { path, path + ".bak" })
            {
                if (!File.Exists(p)) continue;
                try
                {
                    var record = JsonUtility.FromJson<T>(File.ReadAllText(p));
                    if (valid(record)) return record;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Save {p} couldn't be read ({e.Message}); trying the backup.");
                }
            }
            return null;
        }
    }
}
