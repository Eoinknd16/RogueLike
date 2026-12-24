using System;
using System.Collections.Generic;

namespace Roguelike.Campaign
{
    // Saved records. Plain serialisable data, keyed by stable string IDs, never by list index, so a
    // later host can own the world record while each player keeps their own character record.

    /// <summary>How far the campaign's opening has got. Saved as a number, so only ever add to the end.</summary>
    public enum OpeningStep
    {
        Start = 0,
        HasChassis = 1,
        FoundPip = 2,
        /// <summary>Pip is in the gun: the opening is over and the parts loop begins.</summary>
        Joined = 3,
    }

    /// <summary>One player's character: travels between worlds (their own, or a friend's).</summary>
    [Serializable]
    public class CharacterRecord
    {
        public const int CurrentVersion = 6;

        public int schemaVersion = CurrentVersion;
        public string characterId;
        public string displayName = "Scavenger";
        /// <summary>Which hero they play, from version 3 on. Empty means the first one.</summary>
        public string heroId = "";
        public OpeningStep opening;
        public int level = 1;
        public int xp;
        /// <summary>Points put into attributes, from version 4 on. Changes only through CampaignSession.</summary>
        public List<AttributeEntry> attributes = new();
        public List<ResearchEntry> research = new();
        public List<string> unlocks = new();
        public double playSeconds;
        /// <summary>What's fitted, from version 2 on. Changes only through CampaignSession.</summary>
        public BuildRecord build = new();
        /// <summary>The build before the last surgery, for undo.</summary>
        public BuildRecord previousBuild = new();
        public bool hasPreviousBuild;
        /// <summary>Goes up with every surgery, so a draft based on an older build is spotted.</summary>
        public int buildRevision;
        /// <summary>The body Pip walked off in, from version 5 on. One at most.</summary>
        public HuskRecord husk = new();
        /// <summary>The table this character last rested at (its marker in the map). Empty: none yet.</summary>
        public string restMarker = "";
        /// <summary>Where they've been, one bit for each square of the map (CampaignSession.MapAcross by MapDown).</summary>
        public List<int> explored = new();
        /// <summary>One-time rewards already paid, by key.</summary>
        public List<string> receipts = new();
        /// <summary>How far they've got with each species' trial, from version 6 on. A passed one is a receipt.</summary>
        public List<ResearchEntry> trials = new();
        /// <summary>The poster they've taken off the board, from version 6 on, and how many they've brought in.</summary>
        public ContractRecord contract = new();
        public int contractsDone;
        /// <summary>The species their pin's stuck in: its dens show on the map. Empty: none.</summary>
        public string tracking = "";
        /// <summary>The lead they picked on the map (its ID), so dying doesn't lose it. Empty: none.</summary>
        public string following = "";
        /// <summary>What it's come to, from version 6 on.</summary>
        public int kills, meals, deaths;

        public int Research(string speciesId)
        {
            foreach (var r in research) if (r.speciesId == speciesId) return r.points;
            return 0;
        }

        public int TotalResearch
        {
            get
            {
                int total = 0;
                foreach (var r in research) total += r.points;
                return total;
            }
        }

        public int Points(string attributeId)
        {
            foreach (var a in attributes) if (a.id == attributeId) return a.points;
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
    public class AttributeEntry
    {
        public string id;
        public int points;
    }

    /// <summary>What walked off when the character died: the whole build, and where it is.</summary>
    [Serializable]
    public class HuskRecord
    {
        public bool active;
        public BuildRecord build = new();
        public float x, y, z;
        /// <summary>Times the character has died since, without getting it back.</summary>
        public int losses;
    }

    /// <summary>One creature somebody wants dead. No species: nobody.</summary>
    [Serializable]
    public class ContractRecord
    {
        public string speciesId = "", who = "", crime = "";
        public bool Active => !string.IsNullOrEmpty(speciesId);
    }

    /// <summary>One fitted graft: which mount, which graft, at what rank.</summary>
    [Serializable]
    public class FittedGraft
    {
        public string mount;
        public string graftId;
        public int rank;
    }

    /// <summary>A whole build, by stable IDs. A part this version doesn't know stays in it untouched.</summary>
    [Serializable]
    public class BuildRecord
    {
        /// <summary>The gun frame's ID. Empty means the starting frame.</summary>
        public string frame = "";
        /// <summary>Which gun Pip is in (a GunPattern ID). Empty means the one he started in.</summary>
        public string pattern = "";
        public List<FittedGraft> fitted = new();

        public FittedGraft Get(string mount)
        {
            foreach (var f in fitted) if (f.mount == mount) return f;
            return null;
        }

        /// <summary>Fits a graft on a mount, or empties it (null graft or rank 0).</summary>
        public void Set(string mount, string graftId, int rank)
        {
            fitted.RemoveAll(f => f.mount == mount);
            if (!string.IsNullOrEmpty(graftId) && rank > 0) fitted.Add(new FittedGraft { mount = mount, graftId = graftId, rank = rank });
        }

        public BuildRecord Clone()
        {
            var copy = new BuildRecord { frame = frame, pattern = pattern };
            foreach (var f in fitted) copy.fitted.Add(new FittedGraft { mount = f.mount, graftId = f.graftId, rank = f.rank });
            return copy;
        }

        public bool SameAs(BuildRecord other)
        {
            if (other == null || (other.frame ?? "") != (frame ?? "") || (other.pattern ?? "") != (pattern ?? "") || other.fitted.Count != fitted.Count) return false;
            foreach (var f in fitted)
            {
                var o = other.Get(f.mount);
                if (o == null || o.graftId != f.graftId || o.rank != f.rank) return false;
            }
            return true;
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
        public const int CurrentVersion = 2;

        public int schemaVersion = CurrentVersion;
        public string worldId;
        public string ownerCharacterId;
        public int phase;
        public List<WorldFlag> flags = new();
        /// <summary>The time of day and the weather, from version 2 on. Changes only through SkyClock.</summary>
        public SkyRecord sky = new();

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

    /// <summary>What time it is in a world, and what the weather's doing.</summary>
    [Serializable]
    public class SkyRecord
    {
        /// <summary>False in a world from before there was a sky, or a new one: it starts at the beginning.</summary>
        public bool started;
        /// <summary>0 to 24, and midnights passed.</summary>
        public float hour;
        public int day;
        /// <summary>The weather's ID, and seconds left of it, and of nothing rough being allowed.</summary>
        public string weather = "";
        public float weatherLeft, calm;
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
