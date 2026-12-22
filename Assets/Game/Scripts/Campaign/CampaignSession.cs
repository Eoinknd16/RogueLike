using System;
using System.Collections.Generic;

namespace Roguelike.Campaign
{
    /// <summary>
    /// The campaign in progress: the local player's character and the world they're in. Every change to
    /// saved state goes through here, which is where a host will take over authority once co-op exists.
    /// Lives across world rebuilds; <see cref="Bind"/> attaches it to each new run.
    /// </summary>
    public sealed class CampaignSession
    {
        readonly SaveStore store;
        readonly CampaignConfig cfg;
        float sinceSave;
        int[] eatenSeen;
        List<EnemyFamilyConfig> families;

        public CharacterRecord Character { get; }
        public WorldRecord World { get; }
        /// <summary>Species ID and points, whenever research is earned.</summary>
        public event Action<string, int> ResearchGained;

        CampaignSession(SaveStore saveStore, CampaignConfig config, CharacterRecord character, WorldRecord world)
        {
            store = saveStore;
            cfg = config;
            Character = character;
            World = world;
        }

        /// <summary>Continues the most recent character and its world, or starts both fresh.</summary>
        public static CampaignSession LoadOrCreate(SaveStore store, CampaignConfig config)
        {
            var character = Latest(store) ?? new CharacterRecord { characterId = NewId() };
            return Open(store, config, character);
        }

        /// <summary>Starts a new character in a new world. Earlier ones stay on disk.</summary>
        public static CampaignSession Create(SaveStore store, CampaignConfig config, string heroId) =>
            Open(store, config, new CharacterRecord { characterId = NewId(), heroId = heroId ?? "" });

        /// <summary>The most recently played character, or null if there's none.</summary>
        public static CharacterRecord Latest(SaveStore store)
        {
            foreach (var id in store.CharacterIds())
            {
                var character = store.LoadCharacter(id);
                if (character == null) continue;
                // Older saves load with the new fields empty, which is what they mean, except that
                // anyone from before the opening existed has long had Pip.
                if (character.schemaVersion < 3) character.opening = OpeningStep.Joined;
                character.schemaVersion = Math.Max(character.schemaVersion, CharacterRecord.CurrentVersion);
                return character;
            }
            return null;
        }

        static CampaignSession Open(SaveStore store, CampaignConfig config, CharacterRecord character)
        {

            Remount(character.build, config);
            Remount(character.previousBuild, config);

            WorldRecord world = null;
            foreach (var id in store.WorldIds())
            {
                var w = store.LoadWorld(id);
                if (w != null && w.ownerCharacterId == character.characterId) { world = w; break; }
            }
            world ??= new WorldRecord { worldId = NewId(), ownerCharacterId = character.characterId };

            var session = new CampaignSession(store, config, character, world);
            session.Save();
            return session;
        }

        // A mount this version no longer has (the body used to be one): its part moves to where it fits now.
        static void Remount(BuildRecord build, CampaignConfig cfg)
        {
            foreach (var f in build.fitted)
                if (cfg.Mount(f.mount) == null && cfg.Graft(f.graftId) is { } graft && cfg.Mount(graft.mount) != null && build.Get(graft.mount) == null)
                    f.mount = graft.mount;
        }

        static string NewId() => Guid.NewGuid().ToString("N");

        /// <summary>The stable species ID for a family (its asset name if none is set).</summary>
        public static string SpeciesOf(EnemyFamilyConfig family) =>
            family == null ? null : !string.IsNullOrEmpty(family.speciesId) ? family.speciesId : family.name;

        /// <summary>Starts earning from a freshly built run.</summary>
        public void Bind(RunSim sim, List<EnemyFamilyConfig> familyList) => Bind(sim.Horde, sim.Eating, familyList);

        public void Bind(HordeSim horde, EatingTracker eating, List<EnemyFamilyConfig> familyList)
        {
            families = familyList;
            eatenSeen = new int[families.Count];
            horde.Killed += (family, at, byPlayer) => { if (byPlayer) Gain(family, cfg.researchPerKill); };
            eating.Eaten += (family, total) =>
            {
                if (family < 0 || family >= eatenSeen.Length) return;
                int eaten = total - eatenSeen[family];
                eatenSeen[family] = total;
                if (eaten > 0) Gain(family, eaten * cfg.researchPerEat);
            };
        }

        void Gain(int family, int points)
        {
            if (points <= 0 || families == null || family < 0 || family >= families.Count) return;
            string species = SpeciesOf(families[family]);
            Character.AddResearch(species, points);
            ResearchGained?.Invoke(species, points);
        }

        /// <summary>
        /// Fits a whole draft at once, or changes nothing: ownership, mounts, room and revision are checked
        /// together, and it's on disk before this returns Ok.
        /// </summary>
        public SurgeryResult CommitBuild(BuildRecord draft, int revision)
        {
            if (revision != Character.buildRevision) return SurgeryResult.Stale;
            if (draft.SameAs(Character.build)) return SurgeryResult.NoChange;
            var result = Surgery.Validate(Character, draft, cfg, out _);
            return result != SurgeryResult.Ok ? result : Replace(draft.Clone());
        }

        /// <summary>Puts back the build from before the last surgery. Undoing twice redoes it.</summary>
        public SurgeryResult UndoBuild() =>
            Character.hasPreviousBuild ? Replace(Character.previousBuild.Clone()) : SurgeryResult.NoChange;

        SurgeryResult Replace(BuildRecord next)
        {
            var (build, previous, had, revision) = (Character.build, Character.previousBuild, Character.hasPreviousBuild, Character.buildRevision);
            Character.previousBuild = build;
            Character.build = next;
            Character.hasPreviousBuild = true;
            Character.buildRevision++;
            try
            {
                store.Save(Character);   // one file, one atomic write: the whole change or none of it
                return SurgeryResult.Ok;
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogError("Surgery wasn't saved, so it was rolled back: " + e.Message);
                (Character.build, Character.previousBuild, Character.hasPreviousBuild, Character.buildRevision) = (build, previous, had, revision);
                return SurgeryResult.SaveFailed;
            }
        }

        /// <summary>Moves the opening on by one step and saves. False (and nothing changes) out of order or if the save fails.</summary>
        public bool AdvanceOpening(OpeningStep to)
        {
            var from = Character.opening;
            if (to != from + 1) return false;
            Character.opening = to;
            try
            {
                store.Save(Character);
                return true;
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogError("The opening's progress wasn't saved, so it was rolled back: " + e.Message);
                Character.opening = from;
                return false;
            }
        }

        public bool HasReceipt(string key) => Character.receipts.Contains(key);

        /// <summary>Takes a specimen found in the world. Each key pays once per character, ever.</summary>
        public bool CollectSpecimen(string key, string species)
        {
            if (HasReceipt(key)) return false;
            Character.receipts.Add(key);
            Character.AddResearch(species, cfg.researchPerSpecimen);
            ResearchGained?.Invoke(species, cfg.researchPerSpecimen);
            Save();
            return true;
        }

        /// <summary>Found a gun: it's this character's for good. False if they had it already, or it couldn't be saved.</summary>
        public bool UnlockPattern(string id)
        {
            string key = Surgery.PatternKey(id);
            if (string.IsNullOrEmpty(id) || Character.unlocks.Contains(key)) return false;
            Character.unlocks.Add(key);
            try
            {
                store.Save(Character);
                return true;
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogError("The gun wasn't saved, so it's still where it was: " + e.Message);
                Character.unlocks.Remove(key);
                return false;
            }
        }

        /// <summary>Changes a world object's state, keyed "region/object".</summary>
        public void SetFlag(string region, string objectId, int state) => World.Set(WorldKey.Of(region, objectId), state);
        public int GetFlag(string region, string objectId, int fallback = 0) => World.Get(WorldKey.Of(region, objectId), fallback);

        /// <summary>Counts play time and autosaves.</summary>
        public void Tick(float dt)
        {
            Character.playSeconds += dt;
            sinceSave += dt;
            if (cfg.autosaveSeconds > 0f && sinceSave >= cfg.autosaveSeconds) Save();
        }

        public void Save()
        {
            sinceSave = 0f;
            store.Save(Character);
            store.Save(World);
        }
    }
}
