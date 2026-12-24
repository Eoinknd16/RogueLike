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
        /// <summary>XP and what it was for.</summary>
        public event Action<int, string> XpGained;
        /// <summary>The new level.</summary>
        public event Action<int> LevelledUp;
        /// <summary>Level or points changed, so what they add up to has as well.</summary>
        public event Action StatsChanged;

        /// <summary>In a friend's world: it's theirs, so only the character is saved here.</summary>
        public bool Visiting { get; }
        public SaveStore Store => store;
        /// <summary>Something in the world changed here: its key and its state. For telling friends.</summary>
        public event Action<string, int> FlagSet;

        CampaignSession(SaveStore saveStore, CampaignConfig config, CharacterRecord character, WorldRecord world, bool visiting = false)
        {
            Visiting = visiting;
            store = saveStore;
            cfg = config;
            Character = character;
            World = world;
            world.schemaVersion = Math.Max(world.schemaVersion, WorldRecord.CurrentVersion);
            world.sky ??= new SkyRecord();
            if (config != null && config.sky != null) Sky = new SkyClock(config.sky, world.sky, Environment.TickCount);
        }

        /// <summary>The time of day and the weather in this world. Null: it has neither.</summary>
        public SkyClock Sky { get; }

        /// <summary>This character, in a world somebody else is hosting.</summary>
        public CampaignSession Visit(WorldRecord theirs) => new(store, cfg, Character, theirs, visiting: true);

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
            foreach (var id in store.CharacterIds()) if (Upgrade(store.LoadCharacter(id)) is { } character) return character;
            return null;
        }

        /// <summary>Every character there is, the last one played first.</summary>
        public static List<CharacterRecord> All(SaveStore store)
        {
            var all = new List<CharacterRecord>();
            foreach (var id in store.CharacterIds()) if (Upgrade(store.LoadCharacter(id)) is { } character) all.Add(character);
            return all;
        }

        /// <summary>Carries on with one of them. Null if it's gone.</summary>
        public static CampaignSession Load(SaveStore store, CampaignConfig config, string id) => Upgrade(store.LoadCharacter(id)) is { } character ? Open(store, config, character) : null;

        // Older saves load with the new fields empty, which is what they mean, except that
        // anyone from before the opening existed has long had Pip.
        static CharacterRecord Upgrade(CharacterRecord character)
        {
            if (character == null) return null;
            if (character.schemaVersion < 3) character.opening = OpeningStep.Joined;
            character.schemaVersion = Math.Max(character.schemaVersion, CharacterRecord.CurrentVersion);
            return character;
        }

        static CampaignSession Open(SaveStore store, CampaignConfig config, CharacterRecord character)
        {

            Remount(character.build, config);
            Remount(character.previousBuild, config);
            KeepWhatsFitted(character, config);

            WorldRecord world = null;
            foreach (var id in store.WorldIds())
            {
                var w = store.LoadWorld(id);
                if (w != null && w.ownerCharacterId == character.characterId) { world = w; break; }
            }
            world ??= new WorldRecord { worldId = NewId(), ownerCharacterId = character.characterId };

            var session = new CampaignSession(store, config, character, world);
            session.SettleXp();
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

        // Ranks and frames cost more than they used to. Whatever's being worn stays worn, and is known well enough to be.
        static void KeepWhatsFitted(CharacterRecord c, CampaignConfig cfg)
        {
            foreach (var b in new[] { c.build, c.previousBuild, c.husk?.build })
            {
                if (b == null) continue;
                if (!string.IsNullOrEmpty(b.frame) && cfg.Frame(b.frame) is { } frame && !Surgery.FrameOwned(c, frame)) c.unlocks.Add(Surgery.FrameKey(b.frame));
                foreach (var f in b.fitted)
                    if (cfg.Graft(f.graftId) is { } g) c.AddResearch(SpeciesOf(g.species), Surgery.ResearchNeeded(c, g, f.rank, cfg));
            }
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
            horde.Killed += (family, at, byPlayer) =>
            {
                if (byPlayer) Character.kills++;
                if (!byPlayer || horde.KillDriven) return;   // wardens and husks pay their own way
                bool lucky = cfg.levels != null && luck.NextDouble() < Levels.Total(Character, AttributeEffect.ResearchLuck, cfg.levels);
                int times = lucky ? 2 : 1;
                if (cfg.levels != null && Levels.Chosen(Character, cfg.levels).Find(c => c.perk == Perk.Lesson) is { } lesson && ++taught >= lesson.every)
                {
                    taught = 0;
                    times *= UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(lesson.amount));
                }
                Learn(family, cfg.researchPerKill, cfg.researchPerKillAfter, times);
                if (family >= 0 && family < families.Count) Once("killed/" + SpeciesOf(families[family]));
                if (cfg.levels == null || family < 0 || family >= families.Count) return;
                string species = SpeciesOf(families[family]), name = families[family].displayName;
                Award("species/" + species, cfg.levels.species, "First " + name);
                if (horde.KillElder >= 0 && Award("elder/" + species, cfg.levels.elder, "First " + name + " elder") && cfg.hunts != null) Teach(species, cfg.hunts.elderPays);
            };
            eating.Eaten += (family, total) =>
            {
                if (family < 0 || family >= eatenSeen.Length) return;
                int eaten = total - eatenSeen[family];
                eatenSeen[family] = total;
                if (eaten <= 0) return;
                Character.meals += eaten;
                Learn(family, cfg.researchPerEat, cfg.researchPerEatAfter, eaten);
            };
        }

        readonly Random luck = new();

        /// <summary>Pays XP for something once per character, ever. False if it was already paid.</summary>
        public bool Award(string key, int xp, string why) => Award(key, xp, why, quiet: false);

        bool Award(string key, int xp, string why, bool quiet)
        {
            if (cfg.levels == null || xp <= 0) return false;
            key = "xp/" + key;
            if (HasReceipt(key)) return false;
            Character.receipts.Add(key);
            int before = Levels.LevelFor(Character.xp, cfg.levels);
            Character.xp += xp;
            Character.level = Levels.LevelFor(Character.xp, cfg.levels);
            if (quiet) return true;
            Save();
            XpGained?.Invoke(xp, why);
            if (Character.level > before)
            {
                LevelledUp?.Invoke(Character.level);
                StatsChanged?.Invoke();
            }
            return true;
        }

        // Pays for what a character had already done before there were levels, or before something paid.
        void SettleXp()
        {
            var l = cfg.levels;
            if (l == null) return;
            if (Character.opening >= OpeningStep.HasChassis) Award("opening/chassis", l.chassis, null, quiet: true);
            if (Character.opening >= OpeningStep.FoundPip) Award("opening/pip", l.foundPip, null, quiet: true);
            if (Character.opening >= OpeningStep.Joined) Award("opening/joined", l.joined, null, quiet: true);
            foreach (var p in cfg.patterns) if (Character.unlocks.Contains(Surgery.PatternKey(p.id))) Award("gun/" + p.id, l.gun, null, quiet: true);
            foreach (var r in Character.research) if (r.points > 0) Award("species/" + r.speciesId, l.species, null, quiet: true);
            Character.level = Levels.LevelFor(Character.xp, l);
        }

        /// <summary>Puts one point into an attribute and saves. False with none left, or if it's full.</summary>
        public bool SpendPoint(string attributeId)
        {
            var l = cfg.levels;
            if (l == null || l.Attribute(attributeId) == null || Levels.PointsFree(Character, l) <= 0 || Character.Points(attributeId) >= l.mostPoints) return false;
            var entry = Character.attributes.Find(a => a.id == attributeId);
            if (entry == null) Character.attributes.Add(entry = new AttributeEntry { id = attributeId });
            entry.points++;
            Save();
            StatsChanged?.Invoke();
            return true;
        }

        public static string ChoiceKey(string attributeId, string choiceId) => $"choice/{attributeId}/{choiceId}";

        /// <summary>Takes one of an attribute's choices, in place of the other. False without the points for it.</summary>
        public bool Choose(string attributeId, string choiceId)
        {
            var a = cfg.levels != null ? cfg.levels.Attribute(attributeId) : null;
            if (a == null || Character.Points(attributeId) < cfg.levels.choiceAt || !a.choices.Exists(c => c.id == choiceId)) return false;
            foreach (var c in a.choices) Character.unlocks.Remove(ChoiceKey(attributeId, c.id));
            Character.unlocks.Add(ChoiceKey(attributeId, choiceId));
            Save();
            StatsChanged?.Invoke();
            return true;
        }

        int taught;   // kills since one taught them more than it should have

        public bool CanRespec => cfg.levels != null && Character.level < cfg.levels.freeRespecBelow && Character.attributes.Count > 0;

        /// <summary>Takes every point back. Not while parts are fitted that only fit because of them.</summary>
        public SurgeryResult Respec()
        {
            if (!CanRespec) return SurgeryResult.NoChange;
            var had = Character.attributes;
            Character.attributes = new List<AttributeEntry>();
            var fits = Surgery.Validate(Character, Character.build, cfg, out _);
            if (fits == SurgeryResult.OverBiomass || fits == SurgeryResult.OverStability)
            {
                Character.attributes = had;
                return fits;
            }
            Save();
            StatsChanged?.Invoke();
            return SurgeryResult.Ok;
        }

        /// <summary>Sticks the pin in a species, or takes it out if it's there already.</summary>
        public void Track(string species)
        {
            Character.tracking = string.IsNullOrEmpty(species) || Character.tracking == species ? "" : species;
            Save();
        }

        /// <summary>Remembers the lead they're following. Empty: none.</summary>
        public void Follow(string lead)
        {
            lead ??= "";
            if (Character.following == lead) return;
            Character.following = lead;
            Save();
        }

        /// <summary>Somebody's told them, or shown them.</summary>
        public void Teach(string species, int points)
        {
            if (points <= 0 || string.IsNullOrEmpty(species)) return;
            Character.AddResearch(species, points);
            ResearchGained?.Invoke(species, points);
        }

        /// <summary>Killing one that knew something extra teaches a bit more.</summary>
        public void LearnFromElite(int family, int points) => Gain(family, points);

        // What an ordinary one teaches: a lot at first, then less, and in the end nothing.
        void Learn(int family, int first, int after, int times)
        {
            if (families == null || family < 0 || family >= families.Count) return;
            int have = Character.Research(SpeciesOf(families[family]));
            int points = (cfg.researchNewUntil > 0 && have >= cfg.researchNewUntil ? after : first) * times;
            if (cfg.researchOrdinaryUntil > 0) points = Math.Min(points, Math.Max(0, cfg.researchOrdinaryUntil - have));
            Gain(family, points);
        }

        /// <summary>Ordinary ones have taught them all they can about it.</summary>
        public bool KnowsOrdinary(string species) => cfg.researchOrdinaryUntil > 0 && Character.Research(species) >= cfg.researchOrdinaryUntil;
        /// <summary>They've had its elder.</summary>
        public bool HadElder(string species) => HasReceipt("xp/elder/" + species);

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
            if (result is SurgeryResult.OverBiomass or SurgeryResult.OverStability && Surgery.Lightens(Character, draft, cfg)) result = SurgeryResult.Ok;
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
                if (cfg.levels != null)
                {
                    if (to == OpeningStep.HasChassis) Award("opening/chassis", cfg.levels.chassis, "A chassis");
                    else if (to == OpeningStep.FoundPip) Award("opening/pip", cfg.levels.foundPip, "Found Pip");
                    else if (to == OpeningStep.Joined) Award("opening/joined", cfg.levels.joined, "First surgery");
                }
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
            if (cfg.levels != null) Award("specimen/" + key, cfg.levels.specimen, "Specimen");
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
                if (cfg.levels != null) Award("gun/" + id, cfg.levels.gun, cfg.Pattern(id)?.displayName ?? "A gun");
                return true;
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogError("The gun wasn't saved, so it's still where it was: " + e.Message);
                Character.unlocks.Remove(key);
                return false;
            }
        }

        /// <summary>
        /// The character died. If they had anything fitted, Pip walks off with the lot from here, and they're left with
        /// a bare gun. If he's already out there, that's one more time they've failed to get it back.
        /// </summary>
        public void Fall(UnityEngine.Vector3 at)
        {
            var c = Character;
            c.deaths++;
            if (cfg.husk == null || c.opening != OpeningStep.Joined) return;
            if (c.husk.active) c.husk.losses++;
            else if (c.build.fitted.Count > 0 || !string.IsNullOrEmpty(c.build.pattern) && c.build.pattern != cfg.patterns[0].id)
            {
                c.husk = new HuskRecord { active = true, build = c.build, x = at.x, y = at.y, z = at.z };
                // The frame is only metal: there's always another.
                c.build = new BuildRecord { frame = c.husk.build.frame };
                c.hasPreviousBuild = false;
                c.previousBuild = new BuildRecord();
                c.buildRevision++;
            }
            else return;
            Save();
        }

        /// <summary>Gives back everything the husk was wearing. What was fitted meanwhile can still be put back with an undo.</summary>
        public bool RecoverHusk()
        {
            var c = Character;
            if (!c.husk.active) return false;
            c.previousBuild = c.build;
            c.hasPreviousBuild = true;
            c.build = c.husk.build;
            c.buildRevision++;
            c.husk = new HuskRecord();
            Save();
            return true;
        }

        /// <summary>They've lost to him often enough that he'll come when he's called.</summary>
        public bool CanCallHusk => cfg.husk != null && Character.husk.active && Character.husk.losses >= cfg.husk.callAfter;

        /// <summary>Where they wake if they die.</summary>
        public void RestAt(string marker)
        {
            Character.restMarker = marker ?? "";
            Save();
        }

        /// <summary>The map is remembered in this many squares.</summary>
        public const int MapAcross = 64, MapDown = 48;

        int Square(float x, float z, out int cx, out int cz)
        {
            var a = cfg.mapArea;
            cx = (int)Math.Floor((x - a.xMin) / a.width * MapAcross);
            cz = (int)Math.Floor((z - a.yMin) / a.height * MapDown);
            return cx < 0 || cz < 0 || cx >= MapAcross || cz >= MapDown ? -1 : cz * MapAcross + cx;
        }

        /// <summary>The player has seen everything this close to here. Saved with everything else, not by itself.</summary>
        public void Explore(UnityEngine.Vector3 at, float radius)
        {
            var bits = Character.explored;
            while (bits.Count < MapAcross * MapDown / 32) bits.Add(0);
            float w = cfg.mapArea.width / MapAcross, h = cfg.mapArea.height / MapDown;
            for (float dz = -radius; dz <= radius; dz += h * 0.5f)
                for (float dx = -radius; dx <= radius; dx += w * 0.5f)
                {
                    if (dx * dx + dz * dz > radius * radius) continue;
                    int s = Square(at.x + dx, at.z + dz, out _, out _);
                    if (s >= 0) bits[s >> 5] |= 1 << (s & 31);
                }
        }

        public bool Explored(UnityEngine.Vector3 at)
        {
            int s = Square(at.x, at.z, out _, out _);
            return s >= 0 && s >> 5 < Character.explored.Count && (Character.explored[s >> 5] & 1 << (s & 31)) != 0;
        }

        /// <summary>Fog to lay over the map's picture: clear where they've been. North at the top, west on the left.</summary>
        public UnityEngine.Texture2D ExploredPicture()
        {
            var tex = new UnityEngine.Texture2D(MapAcross, MapDown, UnityEngine.TextureFormat.RGBA32, false) { wrapMode = UnityEngine.TextureWrapMode.Clamp, filterMode = UnityEngine.FilterMode.Bilinear };
            for (int cz = 0; cz < MapDown; cz++)
                for (int cx = 0; cx < MapAcross; cx++)
                {
                    int s = cz * MapAcross + cx;
                    bool seen = s >> 5 < Character.explored.Count && (Character.explored[s >> 5] & 1 << (s & 31)) != 0;
                    // The picture's rows count up from the bottom, which is south (+Z), and its left is west (+X).
                    tex.SetPixel(MapAcross - 1 - cx, MapDown - 1 - cz, new UnityEngine.Color(0.17f, 0.1f, 0.2f, seen ? 0f : 0.94f));
                }
            tex.Apply();
            return tex;
        }

        /// <summary>True the first time it's asked for something, and never again for this character.</summary>
        public bool Once(string key)
        {
            key = "once/" + key;
            if (HasReceipt(key)) return false;
            Character.receipts.Add(key);
            return true;
        }

        /// <summary>They've killed one of these themselves. Research doesn't say so: some of it's given.</summary>
        public bool HasKilled(string species) => HasReceipt("once/killed/" + species);
        /// <summary>This character was there when a hunt or a warden was finished, in whoever's world.</summary>
        public bool WasAtHunt(string id) => HasReceipt("hunt/" + id);
        public bool WasAtWarden(string id) => HasReceipt("warden/" + id);

        public static string KeepsakeKey(string id) => "keepsake/" + id;
        public bool HasKeepsake(string id) => Character.unlocks.Contains(KeepsakeKey(id));

        /// <summary>Found something that helps from now on. False if they had it already.</summary>
        public bool TakeKeepsake(string id)
        {
            if (string.IsNullOrEmpty(id) || HasKeepsake(id)) return false;
            Character.unlocks.Add(KeepsakeKey(id));
            Save();
            StatsChanged?.Invoke();
            return true;
        }

        public const string VaultRegion = "vault";
        public bool VaultSolved(string id) => GetFlag(VaultRegion, id) != 0;

        /// <summary>A room's puzzle is done in this world, for good.</summary>
        public void SolveVault(string id, string name)
        {
            SetFlag(VaultRegion, id, 1);
            Save();
            if (cfg.levels != null) Award("vault/" + id, cfg.levels.vault, name);
        }

        const string WardenRegion = "warden";

        public bool WardenBeaten(string id) => GetFlag(WardenRegion, id) != 0;

        /// <summary>How many wardens are dead in this world. Each lights a socket at the Sun Gate.</summary>
        public int Imprints
        {
            get
            {
                int n = 0;
                foreach (var f in World.flags) if (f.state != 0 && f.key.StartsWith(WardenRegion + "/", StringComparison.Ordinal)) n++;
                return n;
            }
        }

        /// <summary>A warden is dead: the world remembers, and the character is paid once however many worlds they do it in.</summary>
        public void BeatWarden(string id, string name, string species, int research)
        {
            SetFlag(WardenRegion, id, 1);
            string key = "warden/" + id;
            if (!HasReceipt(key))
            {
                Character.receipts.Add(key);
                Character.AddResearch(species, research);
                ResearchGained?.Invoke(species, research);
            }
            Save();
            if (cfg.levels != null) Award(key, cfg.levels.warden, name);
        }

        const string HuntRegion = "hunt";

        /// <summary>A boss nobody had to fight is dead in this world.</summary>
        public bool HuntDone(string id) => GetFlag(HuntRegion, id) != 0;

        /// <summary>Killed one. Pays the character once: research, XP, a frame and a keepsake, whichever it has.</summary>
        public void FinishHunt(string id, string name, string species, int research, int xp, string frame, string keepsake)
        {
            SetFlag(HuntRegion, id, 1);
            string key = "hunt/" + id;
            if (!HasReceipt(key))
            {
                Character.receipts.Add(key);
                Character.AddResearch(species, research);
                if (!string.IsNullOrEmpty(frame) && !Character.unlocks.Contains(Surgery.FrameKey(frame))) Character.unlocks.Add(Surgery.FrameKey(frame));
                ResearchGained?.Invoke(species, research);
            }
            Save();
            TakeKeepsake(keepsake);
            Award(key, xp, name);
        }

        /// <summary>Teaches a bit about the species they know least of, out of those that can teach them a part. Gives its ID, or null if they know them all.</summary>
        public string LearnWhatTheyKnowLeast(int points)
        {
            string least = null;
            int fewest = int.MaxValue;
            foreach (var g in cfg.grafts)
            {
                string id = SpeciesOf(g.species);
                if (string.IsNullOrEmpty(id) || Character.Research(id) >= fewest) continue;
                (least, fewest) = (id, Character.Research(id));
            }
            if (least == null || points <= 0 || (cfg.researchForRank.Length > 0 && fewest >= cfg.researchForRank[^1])) return null;
            Character.AddResearch(least, points);
            ResearchGained?.Invoke(least, points);
            Save();
            return least;
        }

        // ---------- hunts: a trial for every species, and the board at the camp ----------

        public static string TrialKey(string species) => "trial/" + species;

        /// <summary>They know enough about it for its trial, and haven't passed.</summary>
        public bool TrialOpen(string species) =>
            cfg.hunts != null && !string.IsNullOrEmpty(species) && Character.Research(species) >= cfg.hunts.opensAt && !HasReceipt(TrialKey(species));

        public int TrialCount(string species) => Character.trials.Find(t => t.speciesId == species)?.points ?? 0;

        /// <summary>That many count now. Kept until the next save, like a kill's research.</summary>
        public void CountTrial(string species, int now)
        {
            var entry = Character.trials.Find(t => t.speciesId == species);
            if (entry == null) Character.trials.Add(entry = new ResearchEntry { speciesId = species });
            entry.points = now;
        }

        /// <summary>Passed: pays once per character, ever.</summary>
        public bool PassTrial(string species, string title)
        {
            if (!TrialOpen(species)) return false;
            Character.receipts.Add(TrialKey(species));
            Character.trials.RemoveAll(t => t.speciesId == species);
            Teach(species, cfg.hunts.pays);
            Save();
            Award(TrialKey(species), cfg.hunts.xp, title);
            return true;
        }

        /// <summary>Takes a poster off the board, in place of any they had.</summary>
        public void TakeContract(string species, string who, string crime)
        {
            Character.contract = new ContractRecord { speciesId = species ?? "", who = who ?? "", crime = crime ?? "" };
            Save();
        }

        /// <summary>Brought in. As often as they like, one at a time. Gives the species it taught, or null if there was no poster.</summary>
        public string FinishContract()
        {
            var c = Character.contract;
            if (cfg.hunts == null || c == null || !c.Active) return null;
            Character.contract = new ContractRecord();
            Character.contractsDone++;
            Teach(c.speciesId, cfg.hunts.wantedPays);
            Save();
            Award("wanted/" + c.speciesId, cfg.hunts.wantedXp, c.who);
            return c.speciesId;
        }

        /// <summary>
        /// A surgeon's kit, once per key: brings the species they know best, of those short of the second rank, up to it.
        /// Gives its ID, or null if there wasn't one (or they've had this kit).
        /// </summary>
        public string UseKit(string key)
        {
            key = "kit/" + key;
            if (cfg.researchForRank.Length < 2 || HasReceipt(key)) return null;
            Character.receipts.Add(key);
            int need = cfg.researchForRank[1], best = -1;
            string species = null;
            foreach (var g in cfg.grafts)
            {
                string id = SpeciesOf(g.species);
                if (string.IsNullOrEmpty(id)) continue;
                int have = Character.Research(id);
                if (have < need && have > best) (best, species) = (have, id);
            }
            if (species != null)
            {
                Character.AddResearch(species, need - best);
                ResearchGained?.Invoke(species, need - best);
            }
            Save();
            return species;
        }

        /// <summary>Changes a world object's state, keyed "region/object".</summary>
        public void SetFlag(string region, string objectId, int state)
        {
            string key = WorldKey.Of(region, objectId);
            bool changed = !World.TryGet(key, out var had) || had.state != state;
            World.Set(key, state);
            if (changed) FlagSet?.Invoke(key, state);
        }

        /// <summary>A friend changed something in this world.</summary>
        public void HearFlag(string key, int state)
        {
            World.Set(key, state);
            FlagHeard?.Invoke(key, state);
        }
        public event Action<string, int> FlagHeard;
        public int GetFlag(string region, string objectId, int fallback = 0) => World.Get(WorldKey.Of(region, objectId), fallback);

        /// <summary>Counts play time and autosaves.</summary>
        public void Tick(float dt)
        {
            Character.playSeconds += dt;
            // It stays night until Pip's in the gun.
            Sky?.Tick(dt, held: !Visiting && Character.opening != OpeningStep.Joined);
            sinceSave += dt;
            if (cfg.autosaveSeconds > 0f && sinceSave >= cfg.autosaveSeconds) Save();
        }

        public void Save()
        {
            sinceSave = 0f;
            store.Save(Character);
            if (!Visiting) store.Save(World);
        }
    }
}
