using System;
using System.Collections;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The campaign's own things in the world: the surgery table, the specimen vault and, in the practice
    /// range, its ledges and creatures. Finds what the player can interact with and tells the HUD.
    /// Built per world; anything it blocks on the shared ground map is put back when it goes.
    /// </summary>
    public partial class CampaignSite : MonoBehaviour
    {
        sealed class Specimen
        {
            public Transform visual, floating;
            public string key, species, label;
        }

        CampaignConfig cfg;
        RunController run;
        GameInput input;
        CampaignSession session;
        MaterialFactory mats;
        Action openTable;
        GroundMap ground;
        readonly List<Action> undoGround = new();
        readonly List<Specimen> specimens = new();
        Transform cracked;
        Action openCrackedGround;
        Bounds crackedBounds;
        int crackColor;
        readonly List<(Vector3 at, float yaw, string marker)> tables = new();
        Vector3 vaultAt;
        float respawnIn;

        sealed class Door
        {
            public Passage def;
            public Vector3 front, inside, exit, back;
        }
        readonly List<Door> doors = new();
        Vector3 safeSpot;
        float safeYaw, safeIn;
        /// <summary>The player went through a door into this room, and a hint for what's in it.</summary>
        public event Action<string, string> EnteredRoom;

        public bool InRange { get; private set; }
        /// <summary>What pressing interact would do now, or why it can't. Null: nothing near.</summary>
        public string Prompt { get; private set; }
        public bool PromptBlocked { get; private set; }
        /// <summary>The table nearest the player.</summary>
        public Vector3 TablePosition
        {
            get
            {
                Vector3 feet = run.Player.transform.position, best = feet;
                float bestSq = float.MaxValue;
                foreach (var (at, _, _) in tables)
                    if ((at - feet).sqrMagnitude < bestSq) { bestSq = (at - feet).sqrMagnitude; best = at; }
                return best;
            }
        }
        /// <summary>True while the cracked wall still stands.</summary>
        public bool VaultClosed => cracked != null;

        /// <summary>Before the run's first tick: the starter dens, and no random den on the shelter or vault.</summary>
        public static void PrepareTerritory(CampaignConfig cfg, RunSim sim, MapInstance map)
        {
            if (sim.Territory == null) return;
            foreach (var (at, _, _) in Tables(cfg, map)) sim.Territory.KeepClear.Add((at, cfg.tableClearRadius));
            sim.Territory.KeepClear.Add((Vault(cfg, map), cfg.vaultSize + 4f));
            if (cfg.toad != null && map != null && map.TryMarker(cfg.toad.marker, out var lair)) sim.Territory.KeepClear.Add((lair, cfg.toad.leaveRange * 0.8f));
            if (cfg.brassback != null && map != null && map.TryMarker(cfg.brassback.marker, out var bath)) sim.Territory.KeepClear.Add((bath, cfg.brassback.leaveRange * 0.8f));
            ClearRoads(cfg, sim);
            if (ThiefAt(cfg, map) is { } bait) sim.Territory.KeepClear.Add((bait, cfg.thief.leaveRange * 0.7f));
            if (cfg.denArea.width > 0f && cfg.denArea.height > 0f) sim.Territory.Area = cfg.denArea;
            foreach (var den in cfg.starterDens)
            {
                var placed = den;
                if (map != null && map.TryMarker(den.marker, out Vector3 at)) placed.position = at;
                sim.Territory.FixedDens.Add(placed);
            }
            SettleRegions(cfg, sim);
        }

        // The map's own table markers, or the config's position on a map with none.
        static List<(Vector3 at, float yaw, string marker)> Tables(CampaignConfig cfg, MapInstance map)
        {
            var found = new List<(Vector3, float, string)>();
            if (map != null && !string.IsNullOrEmpty(cfg.tableMarker))
                foreach (var m in map.Markers)
                    if (m.name.StartsWith(cfg.tableMarker, StringComparison.Ordinal)) found.Add((m.position, m.yaw, m.name));
            if (found.Count == 0) found.Add((cfg.tablePosition, cfg.tableYaw, ""));
            return found;
        }

        static Vector3 Vault(CampaignConfig cfg, MapInstance map) =>
            map != null && map.TryMarker(cfg.vaultMarker, out Vector3 at) ? at : cfg.vaultPosition;

        public void Init(CampaignConfig config, RunController runController, GameInput gameInput, CampaignSession campaign,
            MaterialFactory materials, Action openTableScreen, bool practice)
        {
            cfg = config;
            run = runController;
            input = gameInput;
            session = campaign;
            mats = materials;
            openTable = openTableScreen;
            InRange = practice;
            InitPlaces();
            if (!practice) InitFear();
            crackColor = run.FxColor(cfg.crackedColor);
            if (practice)
            {
                foreach (var part in cfg.rangeParts) RangeBlock(part);
                run.PlayerHealth.Invincible = true;
                SpawnTargets();
                return;
            }
            ground = run.Map?.Ground;
            foreach (var (at, yaw, marker) in Tables(cfg, run.Map)) BuildTable(OnGround(at), yaw, marker);
            vaultAt = Vault(cfg, run.Map);
            BuildVault();
            FindDoors();
            InitRegions();
            safeSpot = run.Player.transform.position;
            safeYaw = run.Player.transform.eulerAngles.y;
            LayOutGuns();
            InitWarden();
            InitBrassback();
            InitThief();
            InitRoads();
            InitOuter();
            InitElites();
            InitSky();
            InitCamp();
            InitCrown();
            InitHunts();
            InitGrapple();
            OpenShortcuts();

            run.Flask = new FlaskSim(run.PlayerHealth, cfg.flaskSwigs, cfg.flaskHeals, cfg.flaskSeconds) { Thirsty = () => Regions is { } r && r.Dry >= r.Config.thirstyFrom };
            run.Flask.Drunk += () => Regions?.Freshen(cfg.regions.swigFreshens);
            InitHusk();
            InitVaults();
            ApplyStats();   // the flask is there now
            FindTools();
            InitOpening();
            InitBefore();
            InitPeople();
            run.Horde.Exploded += OnExploded;
            run.Bullets.HitWall += OnBulletWall;
            session.FlagHeard += Hear;
        }

        // OnDisable, not OnDestroy: a restart switches the old world off and builds the new one in the same frame.
        void OnDisable()
        {
            if (session != null)
            {
                session.StatsChanged -= ApplyStats;
                session.FlagHeard -= Hear;
            }

            EndBefore();
            EndPeople();
            if (run != null && run.Sim != null)
            {
                run.Horde.Exploded -= OnExploded;
                run.Bullets.HitWall -= OnBulletWall;
            }
            // Newest first, so cells two walls share end up as they began.
            for (int i = undoGround.Count - 1; i >= 0; i--) undoGround[i]();
            undoGround.Clear();
        }

        Vector3 OnGround(Vector3 p) => new(p.x, ground != null ? ground.Height(p) : 0f, p.z);

        GameObject Spawn(PartDef part, Transform parent)
        {
            var go = mats.Primitive(part.shape, part.color, parent, part.name);
            go.GetComponent<Renderer>().sharedMaterial = mats.Furniture(part.color);
            go.transform.localPosition = part.offset;
            go.transform.localRotation = Quaternion.Euler(part.rotation);
            go.transform.localScale = part.scale;
            return go;
        }

        void BuildTable(Vector3 tableAt, float yaw, string marker)
        {
            tables.Add((tableAt, yaw, marker));
            var root = new GameObject("Surgery Table").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(tableAt, Quaternion.Euler(0f, yaw, 0f));
            foreach (var part in cfg.tableParts) Spawn(part, root);
            DressTable(root);
            if (cfg.lampRange > 0f)
            {
                var lamp = new GameObject("Lamp").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = cfg.lampOffset;
                lamp.type = LightType.Point;
                lamp.color = cfg.lampColor;
                lamp.range = cfg.lampRange;
                lamp.intensity = cfg.lampIntensity;
            }
            // Creatures walk around the bench itself.
            Block(tableAt, 0.5f, 0.5f, tableAt.y + 1f);
        }

        Action Block(Vector3 center, float halfX, float halfZ, float top)
        {
            if (ground == null) return null;
            var undo = ground.Block(center, halfX, halfZ, top);
            undoGround.Add(undo);
            return undo;
        }

        // Four walls round the specimens. One panel is cracked: any blast brings it down for good. The
        // walls are low enough to clear with a second jump.
        void BuildVault()
        {
            if (cfg.vaultSize <= 0f) return;
            var root = new GameObject("Specimen Vault").transform;
            root.SetParent(transform, false);
            Vector3 c = OnGround(vaultAt);
            float half = cfg.vaultSize * 0.5f, low = c.y, high = c.y;
            // Judge the height from outside: the wall must beat a single jump from the highest side.
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                float y = OnGround(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (half * 1.5f + 0.5f)).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            float top = high + cfg.vaultWallHeight, bottom = low - 0.5f;
            float t = cfg.vaultWallThickness, door = cfg.vaultDoorWidth, side = (cfg.vaultSize + t - door) * 0.5f;

            // What stops you is a plain slab. What you see is the brick around it.
            GameObject Wall(string wallName, float x, float z, float sx, float sz)
            {
                var go = new GameObject(wallName);
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(c.x + x, (top + bottom) * 0.5f, c.z + z);
                go.AddComponent<BoxCollider>().size = new Vector3(sx, top - bottom, sz);
                return go;
            }
            // The blocked archway faces -X, toward the trail.
            Wall("Vault Wall", half, 0f, t, cfg.vaultSize + t);
            Wall("Vault Wall", 0f, half, cfg.vaultSize - t, t);
            Wall("Vault Wall", 0f, -half, cfg.vaultSize - t, t);
            Wall("Vault Wall", -half, (door + side) * 0.5f, t, side);
            Wall("Vault Wall", -half, -(door + side) * 0.5f, t, side);

            Vector3 Corner(float x, float z) => c + new Vector3(x * half, 0f, z);
            Bricks(root, Corner(1f, -half), Corner(1f, half), bottom, top);
            Bricks(root, Corner(-1f, half), Corner(1f, half), bottom, top);
            Bricks(root, Corner(1f, -half), Corner(-1f, -half), bottom, top);
            Bricks(root, Corner(-1f, half), Corner(-1f, door * 0.5f), bottom, top);
            Bricks(root, Corner(-1f, -door * 0.5f), Corner(-1f, -half), bottom, top);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -half, half })
                    Stretch(cfg.vaultPillar, root, "Pillar", new Vector3(c.x + x * half, bottom, c.z + z), 0f, new Vector3(1f, (top + 0.35f - bottom) / 2.4f, 1f));
            // Its opening is 1.45 wide and it stands 2.8 high at scale 1.
            float gate = OnGround(Corner(-1f, 0f)).y - 0.1f;
            Stretch(cfg.vaultArch, root, "Archway", new Vector3(c.x - half, gate, c.z), 90f, new Vector3(door / 1.45f, (top + 0.7f - gate) / 2.8f, t / 0.5f));
            float tile = (cfg.vaultSize - t) * 0.5f;
            foreach (float x in new[] { -0.5f, 0.5f })
                foreach (float z in new[] { -0.5f, 0.5f })
                {
                    Vector3 on = OnGround(c + new Vector3(x * tile, 0f, z * tile));
                    Stretch(cfg.vaultFloor, root, "Floor", on + Vector3.down * 0.15f, x * z > 0f ? 0f : 90f, new Vector3(tile * 0.5f, 1f, tile * 0.5f));
                }

            foreach (var species in cfg.vaultSpecimens)
            {
                if (species == null) continue;
                int i = specimens.Count;
                string id = CampaignSession.SpeciesOf(species);
                string key = WorldKey.Of(cfg.region, cfg.vaultId + "/" + id);
                float spread = (i - (cfg.vaultSpecimens.Count - 1) * 0.5f) * 1.35f;
                Vector3 lid = Crate(OnGround(c + new Vector3(half * 0.55f, 0f, spread)), 90f + (i * 37 % 20 - 10), 0.8f, root);
                var jar = Jar(species, lid, root, out var floating);
                var s = new Specimen { visual = jar, floating = floating, key = key, species = id, label = species.displayName };
                specimens.Add(s);
                if (session.HasReceipt(key)) jar.gameObject.SetActive(false);
            }

            if (session.GetFlag(cfg.region, cfg.vaultId + "_open") == 0)
            {
                var panel = Wall("Blocked Archway", -half, 0f, t * 0.8f, door);
                float plug = top - 0.35f - gate;
                RockPlug(panel.transform, new Vector3(c.x - half, gate + plug * 0.5f, c.z), door, plug);
                cracked = panel.transform;
                crackedBounds = panel.GetComponent<Collider>().bounds;
            }

            // Creatures and bullets stop at the walls too.
            Block(c + Vector3.right * half, t * 0.5f, half, top);
            Block(c + Vector3.forward * half, half, t * 0.5f, top);
            Block(c + Vector3.back * half, half, t * 0.5f, top);
            if (cracked != null)
                openCrackedGround = Block(c + Vector3.left * half, t * 0.5f, half, top);
        }

        void OnExploded(Vector3 at, float radius)
        {
            if (cracked == null) return;
            Vector3 d = crackedBounds.ClosestPoint(at) - at;
            d.y = 0f;
            if (d.magnitude <= radius) BreakWall();
        }

        // Bomb Sacs burst on the wall itself; a plain seed does nothing. Shots stop at the edge of the wall's
        // ground cell, so follow the line of fire on from there to see what it was about to hit.
        void OnBulletWall(Vector3 at)
        {
            if (cracked == null || run.Mutations.Level(run.Config.bombSacs) <= 0) return;
            Vector3 dir = at - run.Gun.MuzzlePosition;
            if (Physics.Raycast(at, dir.normalized, out var hit, cfg.crackReach, ~0, QueryTriggerInteraction.Ignore) && hit.transform == cracked) BreakWall();
        }

        void BreakWall()
        {
            Vector3 at = cracked.position;
            Destroy(cracked.gameObject);
            cracked = null;
            openCrackedGround?.Invoke();
            session.SetFlag(cfg.region, cfg.vaultId + "_open", 1);
            session.Save();
            run.Rubble(OnGround(at), cfg.vaultDoorWidth * 2f);
            for (int i = 0; i < 46; i++)
                run.Fx.SpawnShard(at + UnityEngine.Random.insideUnitSphere, UnityEngine.Random.onUnitSphere * 6f + Vector3.up * 3f, 20f, 0.12f + 0.35f * UnityEngine.Random.value, 1.3f, crackColor);
        }

        void Update()
        {
            Look();
            if (!InRange && !GameMenu.Frozen) FindWays();
            // They put a hand out for it, whatever it is.
            if (Prompt != null && !PromptBlocked && BodyMotion != null && !GameMenu.Frozen && input.InteractPressed)
                BodyMotion.Reach(run.Player.transform.position + run.Player.transform.forward * 1.1f + Vector3.up * 0.85f);
        }

        void Look()
        {
            if (!GameMenu.Frozen && !InRange) TickGoal(Time.deltaTime);
            Prompt = null;
            PromptBlocked = false;
            if (run.PlayerHealth.IsDead) StopFeeling();
            if (!InRange) KeepTools(run.Player.transform.position, Time.deltaTime);
            if (GameMenu.Frozen || run.PlayerHealth.IsDead) return;
            Vector3 feet = run.Player.transform.position;
            if (going) return;

            if (InRange)
            {
                Prompt = "Change parts or finish testing";
                if (input.InteractPressed) openTable();
                respawnIn -= Time.deltaTime;
                if (run.Horde.Count == 0 && respawnIn <= 0f) SpawnTargets();
                else if (run.Horde.Count > 0) respawnIn = cfg.rangeRespawnSeconds;
                return;
            }

            // Before anything else there is to press it for.
            if (Coop.Current != null && Coop.Current.ToHelp is { } friend) { Prompt = $"Hold to get {friend.Who.Look.name} up"; return; }

            foreach (var s in specimens)
            {
                if (!s.visual.gameObject.activeSelf) continue;
                s.floating.localPosition = Vector3.up * (0.025f * Mathf.Sin(Time.time * 1.3f + s.visual.position.z));
                s.floating.Rotate(0f, 22f * Time.deltaTime, 0f, Space.Self);
                if ((s.visual.position - (feet + Vector3.up * 0.5f)).sqrMagnitude > cfg.specimenReach * cfg.specimenReach) continue;
                if (session.CollectSpecimen(s.key, s.species)) run.Gun.Gulp(1.2f, 0.4f, true);
                Pocket(s.visual, new Color(1f, 0.85f, 0.4f), keep: true);
                s.visual.gameObject.SetActive(false);
            }

            LookAround(feet);
            LookAhead(feet);
            LookForElites(feet);
            TickHunts();
            TickFear(feet, Time.deltaTime);
            Wade(feet);
            TickRegions(feet, Time.deltaTime);
            UseTools(feet);
            Grapple(feet);
            Explore(feet);
            TickBefore(feet);
            TickPeople(feet);
            TickPoles(feet);
            Feel(feet, Time.deltaTime);
            if (Petting_) return;
            if (RipPipOff(feet) || UseVaults(feet) || LookInPack(feet) || UseRoads(feet) || UseKing(feet) || UseStory(feet) || UseShortcuts(feet) || OpenChests(feet) || UseSluice(feet) || UseSocket(feet) || UseBoard(feet) || UsePeople(feet) || UseCamp(feet) || UseRegions(feet)) return;
            if (KeepOnMap(feet) || UpdateOpening(feet) || TakeGun(feet) || UseDoors(feet)) return;

            Vector3 tableAt = TablePosition;
            Vector3 to = tableAt - feet;
            if (new Vector2(to.x, to.z).magnitude > cfg.interactRange || Mathf.Abs(to.y) > 3f) { UseBefore(feet); return; }
            if (step < OpeningStep.FoundPip)
            {
                Prompt = step == OpeningStep.Start ? "You need a gun first. There's one in the sand by the pen" : "You need something alive to put in the gun. Try the Nursery door";
                PromptBlocked = true;
                return;
            }
            if (run.Horde.FindNearest(tableAt, cfg.tableDangerRadius, awakeOnly: true) >= 0)
            {
                Prompt = "You can't operate while you're being hunted";
                PromptBlocked = true;
                return;
            }
            Prompt = step == OpeningStep.FoundPip ? "Lift Pip onto the table" : "Surgery table";
            if (!input.InteractPressed) return;
            foreach (var (at, _, marker) in tables) if (at == tableAt) Rest(marker);
            openTable();
        }

        void FindDoors()
        {
            if (run.Map == null) return;
            foreach (var p in cfg.passages)
            {
                if (run.Map.TryMarker(p.marker + "_Front", out var front) && run.Map.TryMarker(p.marker + "_In", out var inside)
                    && run.Map.TryMarker(p.marker + "_Door", out var exit) && run.Map.TryMarker(p.marker + "_Back", out var back))
                {
                    doors.Add(new Door { def = p, front = front, inside = inside, exit = exit, back = back });
                    Doorstep(front, back);
                }
            }
        }

        // True when a door has the prompt.
        bool UseDoors(Vector3 feet)
        {
            float reach = cfg.passageReach * cfg.passageReach;
            foreach (var d in doors)
            {
                bool leaving = (d.exit - feet).sqrMagnitude <= reach;
                if (!leaving && (d.front - feet).sqrMagnitude > reach) continue;
                if (!leaving && d.def.locked)
                {
                    Prompt = d.def.lockedText;
                    PromptBlocked = true;
                    return true;
                }
                Prompt = (leaving ? "Leave " : "Enter ") + d.def.displayName;
                if (!input.InteractPressed) return true;
                if (leaving) WarpTo(d.back, d.back - d.front);
                else
                {
                    WarpTo(d.inside, d.inside - d.exit);
                    EnteredRoom?.Invoke(d.def.displayName, RoomHint(d.inside));
                }
                return true;
            }
            return false;
        }

        /// <summary>How dark it is on the way through a door, 0 to 1.</summary>
        public float Dark { get; private set; }
        bool going;

        // It goes dark, and they're there.
        void WarpTo(Vector3 at, Vector3 facing)
        {
            if (!going) StartCoroutine(Go(at, facing));
        }

        IEnumerator Go(Vector3 at, Vector3 facing)
        {
            going = true;
            bool could = run.Player.ControlEnabled;
            run.Player.ControlEnabled = false;
            for (Dark = 0f; Dark < 1f; Dark += Time.deltaTime / cfg.doorDarkens) yield return null;
            Dark = 1f;
            // Something may have got them on the doorstep.
            if (!run.PlayerHealth.IsDead)
            {
                Put(at, facing);
                run.Player.ControlEnabled = could;
            }
            yield return null;
            going = false;
            for (; Dark > 0f; Dark -= Time.deltaTime / cfg.doorLightens) yield return null;
            Dark = 0f;
        }

        void Put(Vector3 at, Vector3 facing)
        {
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
            safeSpot = at;
            safeYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            safeIn = cfg.safeSpotSeconds;
            run.Player.Warp(at + Vector3.up * 0.05f, safeYaw);
        }

        // Falling through a gap in the map puts the player back where they last stood. True if it just did.
        bool KeepOnMap(Vector3 feet)
        {
            if (run.Map == null) return false;
            if (feet.y < run.Map.Bottom - cfg.fallMargin)
            {
                run.Player.Warp(safeSpot + Vector3.up * 0.05f, safeYaw);
                return true;
            }
            safeIn -= Time.deltaTime;
            if (safeIn > 0f || ground == null || !ground.Walkable(feet) || Mathf.Abs(ground.Height(feet) - feet.y) > 0.5f) return false;
            safeIn = cfg.safeSpotSeconds;
            safeSpot = feet;
            safeYaw = run.Player.transform.eulerAngles.y;
            return false;
        }

        // The range's creatures, in a loose row ahead of the start. They come back once all are gone.
        void SpawnTargets()
        {
            respawnIn = cfg.rangeRespawnSeconds;
            int slot = 0, total = 0;
            foreach (var t in cfg.rangeTargets) total += t.count;
            foreach (var t in cfg.rangeTargets)
            {
                int family = run.Config.families.IndexOf(t.family);
                if (family < 0) continue;
                for (int i = 0; i < t.count; i++, slot++)
                    run.Horde.Spawn(family, new Vector3((slot - (total - 1) * 0.5f) * 2.5f, 0f, cfg.rangeTargetDistance));
            }
        }
    }
}
