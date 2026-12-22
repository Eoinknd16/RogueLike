using System;
using System.Collections.Generic;

namespace Roguelike.Campaign
{
    // Saved records. Plain serialisable data, keyed by stable string IDs, never by list index, so a
    // later host can own the world record while each player keeps their own character record.

    /// <summary>One player's character: travels between worlds (their own, or a friend's).</summary>
    [Serializable]
    public class CharacterRecord
    {
        public const int CurrentVersion = 1;

        public int schemaVersion = CurrentVersion;
        public string characterId;
        public string displayName = "Scavenger";
        public int level = 1;
        public int xp;
        public List<ResearchEntry> research = new();
        public List<string> unlocks = new();
        public double playSeconds;

        public int Research(string speciesId)
        {
            foreach (var r in research) if (r.speciesId == speciesId) return r.points;
            return 0;
        }

        public void AddResearch(string speciesId, int points)
        {
            if (string.IsNullOrEmpty(speciesId) || points == 0) return;
            foreach (var r in research)
                if (r.speciesId == speciesId) { r.points += points; return; }
            research.Add(new ResearchEntry { speciesId = speciesId, points = points });
        }
    }

    [Serializable]
    public class ResearchEntry
    {
        public string speciesId;
        public int points;
    }

    /// <summary>One world: what has changed in it. Owned by whoever hosts it.</summary>
    [Serializable]
    public class WorldRecord
    {
        public const int CurrentVersion = 1;

        public int schemaVersion = CurrentVersion;
        public string worldId;
        public string ownerCharacterId;
        public int phase;
        public List<WorldFlag> flags = new();

        public bool TryGet(string key, out WorldFlag flag)
        {
            foreach (var f in flags) if (f.key == key) { flag = f; return true; }
            flag = null;
            return false;
        }

        /// <summary>Sets a state. Each change bumps the flag's version, so stale writes can be spotted.</summary>
        public WorldFlag Set(string key, int state)
        {
            if (!TryGet(key, out var f))
            {
                f = new WorldFlag { key = key };
                flags.Add(f);
            }
            if (f.state != state || f.version == 0)
            {
                f.state = state;
                f.version++;
            }
            return f;
        }

        public int Get(string key, int fallback = 0) => TryGet(key, out var f) ? f.state : fallback;
    }

    /// <summary>A changed thing in the world, keyed "region/object" (e.g. "basin/dry_lock_open").</summary>
    [Serializable]
    public class WorldFlag
    {
        public string key;
        public int state;
        public int version;
    }

    /// <summary>Builds the stable key for a world object.</summary>
    public static class WorldKey
    {
        public static string Of(string region, string objectId) => region + "/" + objectId;
    }
}
