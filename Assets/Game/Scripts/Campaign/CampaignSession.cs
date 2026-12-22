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
            CharacterRecord character = null;
            foreach (var id in store.CharacterIds())
                if ((character = store.LoadCharacter(id)) != null) break;
            character ??= new CharacterRecord { characterId = NewId() };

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
