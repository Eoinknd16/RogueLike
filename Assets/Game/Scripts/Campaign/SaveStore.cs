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

        /// <summary>Puts a character out of sight. It's still there, in a folder called deleted, for anybody who changes their mind.</summary>
        public void Retire(string id)
        {
            string bin = Path.Combine(Root, "characters", "deleted");
            Directory.CreateDirectory(bin);
            foreach (var path in new[] { CharacterPath(id), CharacterPath(id) + ".bak" })
            {
                if (!File.Exists(path)) continue;
                string to = Path.Combine(bin, Path.GetFileName(path));
                if (File.Exists(to)) File.Delete(to);
                File.Move(path, to);
            }
        }

        /// <summary>IDs of every saved character, newest first.</summary>
        public string[] CharacterIds() => Ids("characters");
        public string[] WorldIds() => Ids("worlds");

        // A backup whose main file is gone still counts, so an interrupted write never hides a save.
        string[] Ids(string sub)
        {
            var files = new System.Collections.Generic.List<FileInfo>(new DirectoryInfo(Path.Combine(Root, sub)).GetFiles("*.json*"));
            files.RemoveAll(f => !f.Name.EndsWith(".json") && !f.Name.EndsWith(".json.bak"));
            files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            var ids = new System.Collections.Generic.List<string>();
            foreach (var f in files)
            {
                string id = f.Name.Substring(0, f.Name.IndexOf(".json", StringComparison.Ordinal));
                if (!ids.Contains(id)) ids.Add(id);
            }
            return ids.ToArray();
        }

        static void Write(string path, string json)
        {
            string tmp = path + ".tmp", bak = path + ".bak";
            File.WriteAllText(tmp, json);
            // Replace swaps the files and keeps the old one as the backup in one step.
            if (File.Exists(path)) File.Replace(tmp, path, bak);
            else File.Move(tmp, path);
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
