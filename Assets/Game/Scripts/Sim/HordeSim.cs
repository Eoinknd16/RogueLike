using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public struct PlayerTarget
    {
        public Vector3 position;   // feet
        public float radius;
        public float height;
    }

    /// <summary>One thing that hurt the player this tick: a bite or a blast.</summary>
    public struct PlayerHit
    {
        /// <summary>The creature that bit, or -1 for a blast with no creature left behind.</summary>
        public int id;
        /// <summary>Where it came from, for knockback.</summary>
        public Vector3 from;
        public float damage;
        public bool blast;
        /// <summary>One of many small ones: it hardly pushes.</summary>
        public bool slight;
    }

    /// <summary>
    /// Every enemy in the run, stored as flat arrays indexed by slot id. No GameObjects and
    /// no physics: steering toward the player, separation through a spatial grid, hops,
    /// fuses and contact damage. Rendering reads these arrays; it never writes them.
    /// </summary>
    public sealed partial class HordeSim
    {
        public readonly Vector3[] Position;     // feet
        public readonly Vector3[] Facing;       // unit, XZ
        public readonly float[] Health;
        public readonly int[] Family;
        public readonly float[] HopTime;        // < 0 resting, else seconds into the current hop
        public readonly float[] RestTime;       // seconds until the next hop
        public readonly float[] FuseLeft;       // < 0 not lit
        public readonly float[] ContactCooldown;
        public readonly float[] HitFlash;       // 1 at the moment of a hit, falls to 0
        /// <summary>Held by the tongue: skips its own movement, fuse and contact damage.</summary>
        public readonly bool[] Grabbed;
        /// <summary>Bumped on every spawn, so a stored id can tell if its slot was reused.</summary>
        public readonly int[] Generation;
        /// <summary>Poison damage per second, and seconds of poison left (0 = not poisoned).</summary>
        public readonly float[] PoisonDps;
        public readonly float[] PoisonLeft;
        /// <summary>Hunting the player. Calm creatures (territory residents) wander near Home instead.</summary>
        public readonly bool[] Awake;
        public readonly Vector3[] Home;
        /// <summary>How far from Home it wanders while calm. 0 = no home: it never calms down.</summary>
        public readonly float[] HomeRadius;
        readonly Vector3[] wanderTarget;
        readonly float[] wanderWait, lostFor;
        /// <summary>Size multiple of this one creature (1 normally, big for an elder).</summary>
        public readonly float[] Scale;
        /// <summary>Index into Territory.elders for an elder, or -1.</summary>
        public readonly int[] Elder;
        /// <summary>Seconds left of an elder's slam wind-up (it stands still), or below 0 when not winding up.</summary>
        public readonly float[] SlamWindup;
        readonly float[] slamCooldown;
        /// <summary>Seconds left stunned (shock): it can't move, bite or light its fuse. 0 = not stunned.</summary>
        /// <summary>Seconds until a winding-up attack strikes, or below 0 when not attacking.</summary>
        public readonly float[] AttackLeft;
        public readonly float[] StunLeft;
        readonly float[] slowLeft, slowPace;
        /// <summary>Seconds left fighting for the player (spore cap): it hunts other creatures instead. 0 = hostile.</summary>
        public readonly float[] CharmLeft;
        readonly float[] charmBite, charmRetarget;
        readonly bool[] charmBurst;
        readonly int[] charmTarget;
        /// <summary>Flung through the air (crab claws): it flies until it hits a creature or the ground.</summary>
        public readonly bool[] Flying;
        readonly Vector3[] flyVelocity;
        readonly float[] flyDamage, flyRadius, flyGravity;
        /// <summary>Burrowers (sandworm): 0 on the surface, 1 fully underground. Past halfway down it can't be hit and can't bite.</summary>
        public readonly float[] Burrow;
        /// <summary>Ambushers (stone mimic): holding still, passing for a rock, until the player comes close or it's hurt.</summary>
        public readonly bool[] Lurking;
        /// <summary>Moved and fought by something else (a warden). The horde only lets it be hit.</summary>
        public readonly bool[] Driven;
        /// <summary>An ordinary creature that something else is walking about for now: drawn, hurt, eaten and paid for like any other.</summary>
        public readonly bool[] Led;
        /// <summary>Share of damage that gets through right now, on top of its family's. 1 for everything but a warden.</summary>
        public readonly float[] Softness;
        /// <summary>Share of the player's blasts that gets through, as well. They're made for crowds, so a warden shrugs most of one off.</summary>
        public readonly float[] BlastShare;
        /// <summary>Health it spawned with, so mutations can tell how hurt it is.</summary>
        public readonly float[] SpawnHealth;
        readonly float[] hover;   // floaters' hover height now; divers sink toward their dive height
        readonly float[] upFor;   // seconds since it last came up out of the ground
        readonly bool[] caught;   // the player hurt it while it was passing for a rock
        readonly bool[] charging;
        int deaths;
        /// <summary>Everything that hurt the player in the last Tick, in order. Shields and knockback read it.</summary>
        public readonly List<PlayerHit> PlayerHits = new();

        readonly HordeConfig cfg;
        readonly EnemyFamilyConfig[] families;
        readonly SlotPool pool;
        readonly SpatialGrid grid;
        readonly float arenaHalf;
        readonly System.Random rng;
        float maxRadius;
        readonly List<int> pendingExplode = new();
        readonly List<int> queryScratch = new();
        readonly List<int> pendingPoisonKill = new();
        readonly List<int> pendingSlam = new();
        readonly List<int> pendingCharmEnd = new();
        readonly List<int> pendingLanding = new();
        readonly List<(int target, float damage, int by)> pendingAllyHits = new();
        readonly List<int> stateScratch = new();
        List<Vector3> pendingAlerts = new(), alertsNow = new();
        float elapsed;

        /// <summary>family index, position, killed by the player (counts as eaten)</summary>
        public event Action<int, Vector3, bool> Killed;
        /// <summary>One blew itself up: its family, and how many others went with it.</summary>
        public event Action<int, int> WentOff;
        /// <summary>position, radius</summary>
        public event Action<Vector3, float> Exploded;
        /// <summary>Something that was thrown has landed: where, how wide, how hard, and whose throw it was.</summary>
        public event Action<Vector3, float, float, int> Crashed;
        /// <summary>True while Exploded is raised for an elder hitting the ground: dust and stones, not fire.</summary>
        public bool BlastIsSlam { get; private set; }
        /// <summary>A calm creature just woke up and is coming for the player. Its id.</summary>
        public event Action<int> Woke;
        /// <summary>An elder started its slam wind-up: id, slam radius, wind-up seconds. For the warning ring.</summary>
        public event Action<int, float, float> SlamStarted;

        /// <summary>Sight, alert and wander settings for calm creatures. Null: everything is always awake.</summary>
        public TerritoryConfig Territory { get; set; }

        /// <param name="seedOverride">Replaces the config's random seed, e.g. so a bot can play many different runs.</param>
        public HordeSim(HordeConfig config, IReadOnlyList<EnemyFamilyConfig> familyConfigs, float arenaHalfExtent, int? seedOverride = null)
        {
            cfg = config;
            families = new EnemyFamilyConfig[familyConfigs.Count];
            for (int f = 0; f < families.Length; f++)
            {
                families[f] = familyConfigs[f];
                maxRadius = Mathf.Max(maxRadius, families[f].radius);
            }

            int n = cfg.capacity;
            Position = new Vector3[n];
            Facing = new Vector3[n];
            Health = new float[n];
            Family = new int[n];
            HopTime = new float[n];
            RestTime = new float[n];
            FuseLeft = new float[n];
            ContactCooldown = new float[n];
            HitFlash = new float[n];
            Grabbed = new bool[n];
            Generation = new int[n];
            PoisonDps = new float[n];
            PoisonLeft = new float[n];
            Awake = new bool[n];
            Home = new Vector3[n];
            HomeRadius = new float[n];
            wanderTarget = new Vector3[n];
            wanderWait = new float[n];
            lostFor = new float[n];
            Scale = new float[n];
            Elder = new int[n];
            SlamWindup = new float[n];
            slamCooldown = new float[n];
            AttackLeft = new float[n];
            StunLeft = new float[n];
            slowLeft = new float[n];
            slowPace = new float[n];
            CharmLeft = new float[n];
            charmBite = new float[n];
            charmRetarget = new float[n];
            charmBurst = new bool[n];
            charmTarget = new int[n];
            Flying = new bool[n];
            flyVelocity = new Vector3[n];
            flyDamage = new float[n];
            flyRadius = new float[n];
            flyGravity = new float[n];
            Burrow = new float[n];
            Lurking = new bool[n];
            SpawnHealth = new float[n];
            Driven = new bool[n];
            Led = new bool[n];
            Softness = new float[n];
            BlastShare = new float[n];
            hover = new float[n];
            upFor = new float[n];
            caught = new bool[n];
            charging = new bool[n];
            MakeShared(n);
            MakeSpring(n);

            pool = new SlotPool(n);
            arenaHalf = arenaHalfExtent;
            grid = new SpatialGrid(arenaHalfExtent, cfg.gridCellSize, n);
            rng = new System.Random(seedOverride ?? cfg.randomSeed);
        }

        /// <summary>The map's walkable ground, or null for the flat arena at y = 0.</summary>
        public GroundMap Ground
        {
            get => ground;
            set { ground = value; flow = value != null ? new FlowField(value, cfg.flowFieldRadius) : null; flowTimer = 0f; }
        }
        GroundMap ground;
        FlowField flow;
        float flowTimer;

        float GroundHeight(Vector3 p) => Ground != null ? Ground.Height(p) : 0f;

        public int Count => pool.Count;
        public int Capacity => pool.Capacity;
        public int[] Live => pool.Live;
        public float MaxRadius => maxRadius;
        public EnemyFamilyConfig FamilyConfig(int familyIndex) => families[familyIndex];
        public int FamilyCount => families.Length;
        public bool IsAlive(int id) => pool.IsLive(id);
        public float NextRandom() => (float)rng.NextDouble();

        /// <param name="healthMultiplier">Scales the family's max health, e.g. from the spawner's ramp.</param>
        public int Spawn(int familyIndex, Vector3 feet, float healthMultiplier = 1f)
        {
            int id = pool.Allocate();
            if (id < 0) return -1;
            var fam = families[familyIndex];
            Family[id] = familyIndex;
            Vector3 at = ClampToArena(new Vector3(feet.x, 0f, feet.z), fam.radius);
            if (Ground != null && !Ground.Walkable(at) && Ground.TryNearestWalkable(at, 16, out Vector3 near)) at = new Vector3(near.x, 0f, near.z);
            at.y = GroundHeight(at);
            Position[id] = at;
            Facing[id] = Vector3.forward;
            Clean(id, fam);
            Health[id] = SpawnHealth[id] = fam.maxHealth * healthMultiplier * Toughen(id, at);
            if (fam.movement == EnemyMovement.Float) Position[id].y += fam.floatHeight;
            Generation[id]++;
            return id;
        }

        // As it is before anything's happened to it, whatever had this slot last.
        void Clean(int id, EnemyFamilyConfig fam)
        {
            ResetShared(id);
            ResetSpring(id);
            HopTime[id] = -1f;
            RestTime[id] = fam.hopInterval * NextRandom();   // stagger so hoppers don't sync up
            FuseLeft[id] = -1f;
            ContactCooldown[id] = 0f;
            HitFlash[id] = 0f;
            Grabbed[id] = false;
            PoisonDps[id] = 0f;
            PoisonLeft[id] = 0f;
            Awake[id] = true;
            HomeRadius[id] = 0f;
            lostFor[id] = 0f;
            Scale[id] = 1f;
            Elder[id] = -1;
            SlamWindup[id] = -1f;
            StunLeft[id] = stunOk[id] = 0f;
            slowLeft[id] = 0f;
            CharmLeft[id] = 0f;
            Flying[id] = false;
            AttackLeft[id] = -1f;
            Burrow[id] = fam.burrows ? 1f : 0f;
            Lurking[id] = fam.ambushRange > 0f;
            Driven[id] = Led[id] = false;
            Softness[id] = BlastShare[id] = 1f;
            hover[id] = fam.floatHeight;
            upFor[id] = fam.burrows ? 0f : 1e3f;
            caught[id] = charging[id] = false;
        }

        /// <summary>
        /// Spawns a calm territory resident: it wanders within homeRadius of home until it sees the
        /// player, hears a fight or gets hurt.
        /// </summary>
        public int SpawnResident(int familyIndex, Vector3 feet, Vector3 home, float homeRadius, float healthMultiplier = 1f)
        {
            int id = Spawn(familyIndex, feet, healthMultiplier);
            if (id < 0) return -1;
            Awake[id] = false;
            Home[id] = new Vector3(home.x, 0f, home.z);
            HomeRadius[id] = Mathf.Max(0.5f, homeRadius);
            wanderTarget[id] = Position[id];
            wanderWait[id] = Territory != null ? Mathf.Lerp(Territory.wanderPauseMin, Territory.wanderPauseMax, NextRandom()) : 1f;
            return id;
        }

        /// <summary>Spawns a family's elder, calm in its lair. elderIndex points into Territory.elders.</summary>
        public int SpawnElder(int elderIndex, int familyIndex, Vector3 lair, float healthMultiplier = 1f)
        {
            var def = Territory.elders[elderIndex];
            int id = SpawnResident(familyIndex, lair, lair, def.guardRadius, healthMultiplier * def.healthMultiplier);
            if (id < 0) return -1;
            Scale[id] = def.scale;
            Elder[id] = elderIndex;
            slamCooldown[id] = 0f;
            maxRadius = Mathf.Max(maxRadius, Radius(id));
            Position[id].y = GroundHeight(Position[id]) + (families[familyIndex].movement == EnemyMovement.Float ? families[familyIndex].floatHeight * def.scale : 0f);
            return id;
        }

        /// <summary>Spawns a body for something else to move and fight with: a warden. Everything can hit it; nothing can carry, turn, stun or shove it.</summary>
        public int SpawnDriven(int familyIndex, Vector3 feet, float scale, float health)
        {
            int id = Spawn(familyIndex, feet);
            if (id < 0) return -1;
            Driven[id] = true;
            Scale[id] = scale;
            Health[id] = SpawnHealth[id] = health;
            Lurking[id] = false;
            Burrow[id] = 0f;
            maxRadius = Mathf.Max(maxRadius, Radius(id));
            return id;
        }

        /// <summary>Spawns an ordinary creature to be led: it goes where Lead puts it until LetGo.</summary>
        public int SpawnLed(int familyIndex, Vector3 feet)
        {
            int id = Spawn(familyIndex, feet);
            if (id < 0) return -1;
            Led[id] = true;
            Awake[id] = false;   // minding its own business
            Burrow[id] = 0f;
            Lurking[id] = false;
            return id;
        }

        public void Lead(int id, Vector3 at, Vector3 facing)
        {
            if (!pool.IsLive(id) || !Led[id]) return;
            Position[id] = at;
            if (facing.sqrMagnitude > 1e-4f) Facing[id] = facing;
        }

        /// <summary>
        /// Takes a creature that was minding its own business, to be led. False for one that's something else's, busy,
        /// or somebody else's machine's.
        /// </summary>
        public bool Befriend(int id)
        {
            if (!pool.IsLive(id) || Driven[id] || Led[id] || Awake[id] || Grabbed[id] || Flying[id] || EchoOf[id] >= 0) return false;
            Led[id] = true;
            HopTime[id] = -1f;
            return true;
        }

        /// <summary>It goes back to whatever it was doing, from here.</summary>
        public void SetFree(int id)
        {
            if (!pool.IsLive(id) || !Led[id]) return;
            Led[id] = false;
            HopTime[id] = -1f;
            RestTime[id] = families[Family[id]].hopInterval;
            wanderTarget[id] = Position[id];
        }

        /// <summary>It's on its own again, and it's seen the player.</summary>
        public void LetGo(int id)
        {
            if (!pool.IsLive(id) || !Led[id]) return;
            Led[id] = false;
            Home[id] = new Vector3(Position[id].x, 0f, Position[id].z);
            HomeRadius[id] = 6f;
            Awake[id] = false;
            WakeUp(id);
        }

        /// <summary>Makes one this many times its family's size.</summary>
        public void Grow(int id, float scale)
        {
            if (!pool.IsLive(id)) return;
            Scale[id] = scale;
            maxRadius = Mathf.Max(maxRadius, Radius(id));
        }

        /// <summary>Takes something away without killing it: nobody was looking.</summary>
        public void Remove(int id) { if (pool.IsLive(id) && EchoOf[id] < 0) pool.Release(id); }

        /// <summary>The same for a body that's driven, whoever's machine it's on.</summary>
        public void Release(int id) { if (pool.IsLive(id) && Driven[id]) pool.Release(id); }

        /// <summary>Puts a driven body somewhere.</summary>
        public void Place(int id, Vector3 at, Vector3 facing)
        {
            if (!pool.IsLive(id) || !Driven[id]) return;
            Position[id] = at;
            if (facing.sqrMagnitude > 1e-4f) Facing[id] = facing;
        }

        /// <summary>Something heavy hits the ground: dust and stones, and the player hurt if they're in it. Returns the damage.</summary>
        public float SlamAt(Vector3 at, float radius, float damage, in PlayerTarget player)
        {
            BlastIsSlam = true;
            float hurt = HitPlayer(-1, at, Explode(at, radius, 0f, damage, false, player), true);
            BlastIsSlam = false;
            return hurt;
        }

        /// <summary>A driven body hurts the player. Goes in the list of hits, so shields and dodges count.</summary>
        public float HurtPlayer(int id, Vector3 from, float damage, bool blast) => HitPlayer(id, from, damage, blast);

        /// <summary>What a creature's health is out of, for health bars.</summary>
        public float MaxHealth(int id) => SpawnHealth[id];

        /// <summary>Nothing wakes or hurts the player: the campaign before Pip is a weapon.</summary>
        public bool Peaceful { get; set; }
        /// <summary>Share of their normal sight creatures have of the player (stone skin). 1: normal.</summary>
        public float PlayerSight { get; set; } = 1f;
        /// <summary>And the same from what they've got on their feet. The two multiply.</summary>
        public float PlayerQuiet { get; set; } = 1f;
        /// <summary>While above 0, hunters that aren't close lose the player after this many seconds.</summary>
        public float PlayerForgetSeconds { get; set; }
        /// <summary>Multiplier on the player's damage to a creature that hasn't noticed them (sandworm spine).</summary>
        public float SurpriseMultiplier { get; set; } = 1f;

        /// <summary>How far things see and hear from place to place (campaign). Null: the same everywhere.</summary>
        public IHorizon Horizon { get; set; }

        /// <summary>Somebody's fired. It's heard as far off as it would be there.</summary>
        public void ShotHeard(Vector3 at, float radius) => Noise(at, Horizon != null ? radius * Horizon.NoiseAt(at) : radius);

        /// <summary>Wakes a calm creature. It wakes its calm neighbours next tick, and they theirs.</summary>
        public void WakeUp(int id)
        {
            if (Peaceful || !pool.IsLive(id) || Awake[id] || EchoOf[id] >= 0) return;
            Awake[id] = true;
            lostFor[id] = 0f;
            pendingAlerts.Add(Position[id]);
            Woke?.Invoke(id);
        }

        /// <summary>Wakes one that's come looking for somebody. It isn't going to sit there passing for a rock.</summary>
        public void Rouse(int id)
        {
            if (pool.IsLive(id) && EchoOf[id] < 0) Lurking[id] = false;
            WakeUp(id);
        }

        /// <summary>A loud noise (a shot, a fight): wakes calm creatures within radius.</summary>
        public void Noise(Vector3 at, float radius)
        {
            if (radius <= 0f) return;
            queryScratch.Clear();
            QueryRadius(at, radius, queryScratch);
            foreach (int id in queryScratch) WakeUp(id);
        }

        // Each creature that woke up last tick wakes the calm ones around it, so a den swarms in a
        // ripple rather than all at once.
        void SpreadAlerts()
        {
            if (pendingAlerts.Count == 0 || Territory == null) { pendingAlerts.Clear(); return; }
            (alertsNow, pendingAlerts) = (pendingAlerts, alertsNow);
            pendingAlerts.Clear();
            foreach (var at in alertsNow) Noise(at, Territory.alertRadius);
            alertsNow.Clear();
        }

        bool CanSee(Vector3 from, Vector3 playerFeet)
        {
            if (Ground == null) return true;
            float eye = Territory.eyeHeight;
            return Ground.LineClear(from + Vector3.up * eye, playerFeet + Vector3.up * eye);
        }

        /// <summary>Deals damage after the family's armour multiplier. Returns true if it killed.</summary>
        /// <param name="flash">False for damage over time, so the enemy doesn't pulse every frame.</param>
        /// <param name="pastArmour">Armour doesn't soften it.</param>
        public bool Damage(int id, float amount, bool byPlayer, bool flash = true, bool pastArmour = false)
        {
            if (!pool.IsLive(id) || amount <= 0f) return false;
            var fam = families[Family[id]];
            if (Rivals.Count > 0 && Rivals.TryGetValue(id, out int rival)) { HitRival(id, rival, amount, byPlayer, flash); return false; }
            if (byPlayer && !Awake[id] && Attacker == 0) amount *= SurpriseMultiplier;
            if (byPlayer && Attacker == 0 && Elder[id] < 0 && !Driven[id]) amount /= Wary;
            if (EchoOf[id] >= 0)
            {
                Ask(id, new Claim { deed = Deed.Damage, a = amount, byPlayer = byPlayer, flash = flash, pastArmour = pastArmour });
                if (flash) HitFlash[id] = 1f;
                // Near enough for a health bar, until the host says.
                Health[id] = Mathf.Max(0.01f, Health[id] - amount * fam.damageTakenMultiplier);
                return false;
            }
            if (Bodies.TryGetValue(id, out int code))
            {
                amount *= Softness[id] * (pastArmour ? Mathf.Max(1f, fam.damageTakenMultiplier) : fam.damageTakenMultiplier);
                if (flash) HitFlash[id] = 1f;
                HitBody(id, code, amount);
                return false;
            }
            if (byPlayer) helped[id] |= 1 << Attacker;
            amount *= Softness[id];
            Health[id] -= amount * (pastArmour ? Mathf.Max(1f, fam.damageTakenMultiplier) : fam.damageTakenMultiplier);
            if (flash) HitFlash[id] = 1f;
            if (Lurking[id] && byPlayer) caught[id] = true;
            Lurking[id] = false;
            if (byPlayer) WakeUp(id);
            if (Health[id] > 0f) return false;
            Kill(id, byPlayer);
            return true;
        }

        /// <summary>How many times as much it takes the player here to kill an ordinary one: they've seen what they're wearing, and they're ready.</summary>
        public float Wary { get; set; } = 1f;

        /// <summary>Poisons an enemy. A new dose refreshes the timer and keeps the stronger damage; it doesn't stack.</summary>
        public void Poison(int id, float damagePerSecond, float duration)
        {
            duration *= StatusTime;
            if (!pool.IsLive(id) || damagePerSecond <= 0f || duration <= 0f) return;
            if (Ask(id, new Claim { deed = Deed.Poison, a = damagePerSecond, b = duration })) return;
            helped[id] |= 1 << Attacker;
            PoisonDps[id] = PoisonLeft[id] > 0f ? Mathf.Max(PoisonDps[id], damagePerSecond) : damagePerSecond;
            PoisonLeft[id] = Mathf.Max(PoisonLeft[id], duration);
        }

        /// <summary>
        /// Still fighting the player: not held (tongue, claws), not flying through the air and not charmed.
        /// Only these are targets for the gun and the mutations.
        /// </summary>
        public bool Hostile(int id) => !Grabbed[id] && !Flying[id] && CharmLeft[id] <= 0f && Burrow[id] < 0.5f;

        /// <summary>Moves a creature along the ground by <paramref name="delta"/> (a pull), staying out of walls and cliffs.</summary>
        public void Nudge(int id, Vector3 delta)
        {
            if (!pool.IsLive(id) || Flying[id] || Grabbed[id] || Driven[id]) return;
            if (Ask(id, new Claim { deed = Deed.Nudge, v = delta })) return;
            Vector3 from = Position[id];
            Vector3 to = from + new Vector3(delta.x, 0f, delta.z);
            to = ClampToArena(to, Radius(id));
            if (Ground != null) to = Ground.Move(from, to);
            to.y = from.y;
            Position[id] = to;
        }

        /// <summary>How much longer than usual poison, stuns and slowness last. 1: as usual.</summary>
        public float StatusTime { get; set; } = 1f;

        /// <summary>Stuns an enemy: it stands frozen and harmless. A new stun only ever lengthens it.</summary>
        public void Stun(int id, float seconds)
        {
            seconds *= StatusTime;
            if (!pool.IsLive(id) || seconds <= 0f || Driven[id] || ElderLeaping(id)) return;
            if (Ask(id, new Claim { deed = Deed.Stun, a = seconds })) return;
            if (StunAgain > 0f)
            {
                if (elapsed < stunOk[id]) return;
                stunOk[id] = elapsed + seconds + StunAgain;
            }
            StunLeft[id] = Mathf.Max(StunLeft[id], seconds);
        }

        /// <summary>Seconds after a stun's worn off before the same one can be stunned again. 0: at once.</summary>
        public float StunAgain { get; set; }

        /// <summary>Stuns everything hostile this near somewhere.</summary>
        public void StunRound(Vector3 at, float radius, float seconds)
        {
            var near = new List<int>();
            QueryRadius(at, radius, near);
            foreach (int id in near) if (Hostile(id)) Stun(id, seconds);
        }

        /// <summary>Slows an enemy to a share of its speed for a while. The slowest of several counts.</summary>
        public void Slow(int id, float pace, float seconds)
        {
            seconds *= StatusTime;
            if (!pool.IsLive(id) || seconds <= 0f || Driven[id]) return;
            if (Ask(id, new Claim { deed = Deed.Slow, a = pace, b = seconds })) return;
            slowPace[id] = slowLeft[id] > 0f ? Mathf.Min(slowPace[id], pace) : pace;
            slowLeft[id] = Mathf.Max(slowLeft[id], seconds);
        }

        public bool IsSlowed(int id) => pool.IsLive(id) && slowLeft[id] > 0f;

        /// <summary>
        /// Turns an enemy to the player's side for a while: it hunts the nearest hostile creature and bites
        /// it. Elders can't be turned.
        /// </summary>
        /// <param name="bite">Damage of each of its bites.</param>
        /// <param name="burstAtEnd">When the time runs out it bursts and dies (counts as a player kill).</param>
        public void Charm(int id, float seconds, float bite, bool burstAtEnd)
        {
            if (!pool.IsLive(id) || seconds <= 0f || IsElder(id)) return;
            if (Ask(id, new Claim { deed = Deed.Charm, a = seconds, b = bite, flash = burstAtEnd })) return;
            helped[id] |= 1 << Attacker;
            charmedBy[id] = Attacker;
            CharmLeft[id] = seconds;
            charmBite[id] = bite;
            charmBurst[id] = burstAtEnd;
            charmTarget[id] = -1;
            charmRetarget[id] = 0f;
            FuseLeft[id] = -1f;
            StunLeft[id] = 0f;
            Awake[id] = true;
            AttackLeft[id] = -1f;
        }

        /// <summary>
        /// Flings an enemy. It flies on its own until it hits another creature or the ground, then lands
        /// with a crash that hurts everything near (itself included).
        /// </summary>
        public void Throw(int id, Vector3 velocity, float impactDamage, float impactRadius, float gravity)
        {
            if (!pool.IsLive(id) || Driven[id]) return;
            Grabbed[id] = false;
            if (Ask(id, new Claim { deed = Deed.Throw, v = velocity, a = impactDamage, b = impactRadius, c = gravity })) return;
            heldBy[id] = 0;
            thrownBy[id] = Attacker;
            Flying[id] = true;
            flyVelocity[id] = velocity;
            flyDamage[id] = impactDamage;
            flyRadius[id] = impactRadius;
            flyGravity[id] = gravity;
            AttackLeft[id] = -1f;
            HopTime[id] = -1f;
            FuseLeft[id] = -1f;
        }

        /// <summary>Host: something's gone off that friends should see and feel too. What it does here has been done.</summary>
        public void Spread(Vector3 center, float radius, float hurts) => Boomed?.Invoke(center, radius, hurts, BlastIsSlam);

        /// <summary>
        /// A player blast: damages every enemy in the radius (allies are spared) and adds the position of
        /// each one it killed to <paramref name="killedAt"/> (when not null).
        /// </summary>
        public void Blast(Vector3 center, float radius, float damage, List<Vector3> killedAt)
        {
            Exploded?.Invoke(center, radius);
            Boomed?.Invoke(center, radius, 0f, BlastIsSlam);
            if (damage <= 0f) return;
            QueryRadius(center, radius, queryScratch);
            foreach (int id in queryScratch)
            {
                if (CharmLeft[id] > 0f || Burrow[id] >= 0.5f) continue;   // allies and burrowers are spared
                Vector3 at = Position[id];
                if (Damage(id, damage * BlastShare[id], byPlayer: true)) killedAt?.Add(at);
            }
        }

        /// <summary>True while the Killed event runs for a creature that was poisoned when it died.</summary>
        public bool KillPoisoned { get; private set; }

        /// <summary>True while the Killed event runs for a creature the gun swallowed whole (the tongue), so it doesn't drop a morsel.</summary>
        public bool KillSwallowed { get; private set; }
        /// <summary>While the Killed event runs: the dead creature's body radius, and its elder index (-1 if not an elder).</summary>
        public float KillRadius { get; private set; }
        public int KillElder { get; private set; } = -1;
        /// <summary>While the Killed event runs: it was a warden's body.</summary>
        public bool KillDriven { get; private set; }

        /// <summary>What one was up to when it died.</summary>
        public struct Death
        {
            public int id, generation;
            /// <summary>Off the ground (a hop, or thrown), rearing up to bite, and coming at the player at a run.</summary>
            public bool airborne, rearing, charging;
            /// <summary>It was first hurt while it passed for a rock.</summary>
            public bool pretending;
            /// <summary>Seconds since it came up out of the ground. Large for those that don't dig.</summary>
            public float upFor;
        }
        /// <summary>The last one that died. Set before Killed runs.</summary>
        public Death LastDeath { get; private set; }

        /// <param name="swallowed">The gun ate it whole (the tongue): it's eaten now instead of dropping a morsel.</param>
        public void Kill(int id, bool byPlayer, bool swallowed = false)
        {
            if (!pool.IsLive(id)) return;
            if (Ask(id, new Claim { deed = Deed.Kill, byPlayer = byPlayer, swallowed = swallowed }))
            {
                // It's gone as far as this player's concerned, and the host will find out in a moment.
                buried[(EchoOf[id], echoGeneration[id])] = elapsed;
                helped[id] = byPlayer ? 1 : 0;
            }
            else if (byPlayer) helped[id] |= 1 << Attacker;
            Die(id, byPlayer ? helped[id] : 0, swallowed);
        }

        // Whoever had a hand in it: a bit for each slot, and the player here is the first.
        void Die(int id, int credit, bool swallowed)
        {
            bool byPlayer = (credit & 1) != 0;
            int fam = Family[id];
            Vector3 pos = Position[id];
            if (EchoOf[id] >= 0) { echoes.Remove(EchoOf[id]); EchoOf[id] = -1; }
            else if (!Driven[id]) Died?.Invoke(new Departure { id = id, generation = Generation[id], credit = credit, by = Attacker, swallowed = swallowed, family = fam });
            KillRadius = Radius(id);
            KillElder = Elder[id];
            KillDriven = Driven[id];
            KillPoisoned = PoisonLeft[id] > 0f;
            LastDeath = new Death
            {
                id = id, generation = Generation[id],
                airborne = Flying[id] || HopTime[id] >= 0f && !Grabbed[id],
                rearing = AttackLeft[id] >= 0f, charging = charging[id], pretending = caught[id], upFor = upFor[id],
            };
            deaths++;
            pool.Release(id);
            KillSwallowed = swallowed;
            Killed?.Invoke(fam, pos, byPlayer);
            KillElder = -1;
            KillDriven = false;
            KillSwallowed = false;
            KillPoisoned = false;
        }

        public void Clear() => pool.Clear();

        /// <summary>Centre of the enemy's body, for aiming and hit tests.</summary>
        public Vector3 Center(int id) => Position[id] + Vector3.up * Radius(id);

        /// <summary>Body radius of this creature: its family's, times its own scale.</summary>
        public float Radius(int id) => families[Family[id]].radius * Scale[id];
        /// <summary>Too big to eat whole, carry or turn: an elder or a warden.</summary>
        public bool IsElder(int id) => pool.IsLive(id) && (Elder[id] >= 0 || Driven[id]);

        /// <summary>Nearest live enemy to <paramref name="from"/> within range, or -1.</summary>
        /// <param name="includeElders">False for things that can't handle an elder, like the tongue.</param>
        /// <param name="awakeOnly">Skip calm territory residents.</param>
        public int FindNearest(Vector3 from, float range, bool includeElders = true, bool awakeOnly = false)
        {
            int best = -1;
            float bestSq = range * range;
            int[] live = pool.Live;
            for (int k = 0; k < pool.Count; k++)
            {
                int id = live[k];
                if (!Hostile(id) || (!includeElders && IsElder(id)) || (awakeOnly && !Awake[id])) continue;
                Vector3 d = Position[id] - from;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = id;
                }
            }
            return best;
        }

        /// <summary>How near a line comes to somebody hostile: 1 on them, down to 0 this many degrees off.</summary>
        public float NearLine(Vector3 origin, Vector3 dir, float minDistance, float maxDistance, float within)
        {
            if (within <= 0f) return 0f;
            float best = within;
            int[] live = pool.Live;
            for (int k = 0; k < pool.Count; k++)
            {
                int id = live[k];
                Vector3 to = Center(id) - origin;
                float along = Vector3.Dot(to, dir);
                if (along < minDistance || along > maxDistance || !Hostile(id)) continue;
                float off = Mathf.Max(0f, (to - dir * along).magnitude - Radius(id)) / along * Mathf.Rad2Deg;   // small enough for its own tangent
                // Not through a rock. The line itself may well be in the sand at their feet: that's no matter.
                if (off < best && (Ground == null || Ground.LineClear(origin, origin + to))) best = off;
            }
            return 1f - best / within;
        }

        /// <summary>
        /// First live enemy body (a sphere at Center) along a ray, between minDistance and maxDistance.
        /// Returns its id and the distance to where the ray enters it, or -1.
        /// </summary>
        public int Raycast(Vector3 origin, Vector3 dir, float minDistance, float maxDistance, out float hitDistance)
        {
            int best = -1;
            hitDistance = maxDistance;
            int[] live = pool.Live;
            for (int k = 0; k < pool.Count; k++)
            {
                int id = live[k];
                if (!Hostile(id)) continue;
                float r = Radius(id);
                Vector3 oc = Center(id) - origin;
                float along = Vector3.Dot(oc, dir);
                if (along < minDistance - r || along > hitDistance + r) continue;
                float missSq = oc.sqrMagnitude - along * along;
                if (missSq > r * r) continue;
                float t = along - Mathf.Sqrt(r * r - missSq);
                if (t < minDistance) t = along;   // the ray starts inside it: count its middle
                if (t < minDistance || t >= hitDistance) continue;
                hitDistance = t;
                best = id;
            }
            return best;
        }

        /// <summary>
        /// Adds live enemies whose body overlaps the XZ circle at p to results.
        /// Uses the grid from the last Tick, so it's slightly conservative.
        /// </summary>
        public void QueryRadius(Vector3 p, float radius, List<int> results)
        {
            results.Clear();
            float reach = radius + maxRadius;
            int x0 = grid.CellX(p.x - reach), x1 = grid.CellX(p.x + reach);
            int z0 = grid.CellZ(p.z - reach), z1 = grid.CellZ(p.z + reach);
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                grid.CellRange(cx, cz, out int s, out int e);
                for (int k = s; k < e; k++)
                {
                    int id = grid.Item(k);
                    if (!pool.IsLive(id)) continue;
                    float r = radius + Radius(id);
                    Vector3 d = Position[id] - p;
                    d.y = 0f;
                    if (d.sqrMagnitude <= r * r) results.Add(id);
                }
            }
        }

        /// <summary>Damages everything in the radius. Returns damage dealt to the player.</summary>
        public float Explode(Vector3 center, float radius, float enemyDamage, float playerDamage, bool byPlayer, in PlayerTarget player)
        {
            Exploded?.Invoke(center, radius);

            if (enemyDamage > 0f)
            {
                QueryRadius(center, radius, queryScratch);
                foreach (int id in queryScratch) if (!byPlayer || CharmLeft[id] <= 0f) Damage(id, enemyDamage, byPlayer);
            }

            if (playerDamage <= 0f) return 0f;
            Vector3 d = player.position - center;
            d.y = 0f;
            float reach = radius + player.radius;
            return d.sqrMagnitude <= reach * reach ? playerDamage : 0f;
        }

        /// <summary>Advances every enemy. Returns damage dealt to the player this tick.</summary>
        /// <param name="me">The player at this machine. With friends about, each creature goes for whoever's nearest it.</param>
        public float Tick(float dt, in PlayerTarget me)
        {
            int[] live = pool.Live;
            int count = pool.Count;
            grid.Build(Position, live, count);

            elapsed += dt;
            float damageToPlayer = 0f;
            PlayerHits.Clear();
            FriendHits.Clear();
            WatchPrey(dt, me);
            if (flow != null && (flowTimer -= dt) <= 0f)
            {
                flow.Build(me.position);
                BuildFriendFlow();
                flowTimer = cfg.flowFieldRefresh;
            }
            pendingExplode.Clear();
            pendingSlam.Clear();
            pendingPoisonKill.Clear();
            pendingCharmEnd.Clear();
            pendingLanding.Clear();
            pendingAllyHits.Clear();
            SpreadAlerts();
            var terr = Territory;

            for (int k = 0; k < count; k++)
            {
                int id = live[k];
                var fam = families[Family[id]];
                if (EchoOf[id] >= 0) { Echo(id, dt); continue; }
                if (Grabbed[id] && StillHeld(id, dt))
                {
                    // The tongue moves it; it only keeps its hit flash ticking.
                    HitFlash[id] = cfg.hitFlashDuration > 0f ? Mathf.Max(0f, HitFlash[id] - dt / cfg.hitFlashDuration) : 0f;
                    continue;
                }
                // Poison. Kills wait until after the loop, since killing reorders the live list.
                if (PoisonLeft[id] > 0f)
                {
                    PoisonLeft[id] -= dt;
                    float sting = PoisonDps[id] * Mathf.Min(dt, PoisonLeft[id] + dt) * fam.damageTakenMultiplier;
                    if (Rivals.TryGetValue(id, out int rival)) HitRival(id, rival, sting, true, false);
                    else if (Bodies.TryGetValue(id, out int code)) HitBody(id, code, sting);
                    else Health[id] -= sting;
                    if (Health[id] <= 0f)
                    {
                        pendingPoisonKill.Add(id);
                        continue;
                    }
                }

                if (Driven[id] || Led[id] && !Flying[id]) { TickFlash(id, dt); continue; }

                if (Flying[id])
                {
                    Fly(id, dt, me);
                    TickFlash(id, dt);
                    continue;
                }
                if (StunLeft[id] > 0f)
                {
                    // Frozen where it stands: no steering, no bite, no fuse.
                    StunLeft[id] = Mathf.Max(0f, StunLeft[id] - dt);
                    DropSpring(id);
                    if (ElderBusy(id)) Done(minds[id]);   // whatever it was rearing up for, it starts again
                    HopTime[id] = -1f;
                    if (fam.movement != EnemyMovement.Float) Position[id].y = GroundHeight(Position[id]);
                    TickFlash(id, dt);
                    continue;
                }
                if (CharmLeft[id] > 0f)
                {
                    CharmLeft[id] -= dt;
                    if (CharmLeft[id] <= 0f)
                    {
                        CharmLeft[id] = 0f;
                        if (charmBurst[id]) pendingCharmEnd.Add(id);
                    }
                    else Ally(id, fam, dt, me);
                    TickFlash(id, dt);
                    continue;
                }

                Vector3 p = Position[id];

                var player = me;
                int whose = Nearest(p, ref player);
                // Hiding and passing for a rock are the player here's own tricks.
                float sight = whose == 0 ? PlayerSight * PlayerQuiet : 1f, forgets = whose == 0 ? PlayerForgetSeconds : 0f;
                Vector3 toPlayer = player.position - p;
                toPlayer.y = 0f;
                float dist = toPlayer.magnitude;
                Vector3 dir = dist > 1e-4f ? toPlayer / dist : Vector3.zero;
                // On a map, follow the path around rocks until close; outside the field, head straight in.
                if (dist > cfg.flowDirectRange && FlowTo(whose) is { } way)
                {
                    Vector3 path = way.Direction(p);
                    if (path != Vector3.zero) dir = path;
                }

                // Calm territory residents: wake on sight, otherwise wander near home. Awake ones with
                // a home calm down again if the player has been far away for a while.
                float pace = 1f;
                float held = 1f;
                if (slowLeft[id] > 0f)
                {
                    slowLeft[id] -= dt;
                    held = slowPace[id];
                }
                if (terr != null)
                {
                    if (!Awake[id] && dist <= terr.sightRange * sight && (Horizon == null || dist <= terr.sightRange * sight * Horizon.SightAt(p)) && CanSee(p, player.position)) WakeUp(id);
                    if (!Awake[id])
                    {
                        dir = Wander(id, p, dt);
                        pace = terr.wanderSpeed;
                    }
                    else if (HomeRadius[id] > 0f)
                    {
                        // Lost from far away, or from anywhere but right beside it while the player passes for a rock.
                        bool hidden = forgets > 0f && dist > terr.sightRange * sight;
                        lostFor[id] = dist > terr.loseRange || hidden ? lostFor[id] + dt : 0f;
                        if (lostFor[id] >= (hidden ? forgets : terr.loseSeconds))
                        {
                            Awake[id] = false;
                            wanderTarget[id] = Home[id];
                            wanderWait[id] = 0f;
                        }
                    }
                }

                // Elders: slower and heavier, and when the player is close they rear up (standing
                // still while a warning ring shows) then slam the ground.
                bool elder = Elder[id] >= 0 && terr != null;
                bool winding = false;
                if (elder)
                {
                    var ed = terr.elders[Elder[id]];
                    pace *= ed.speedMultiplier;
                    slamCooldown[id] = Mathf.Max(0f, slamCooldown[id] - dt);
                    if (SlamWindup[id] >= 0f)
                    {
                        winding = true;
                        SlamWindup[id] -= dt;
                        if (SlamWindup[id] < 0f)
                        {
                            SlamWindup[id] = -1f;
                            slamCooldown[id] = ed.slamCooldown;
                            pendingSlam.Add(id);
                        }
                    }
                    else if (Awake[id] && slamCooldown[id] <= 0f && ed.slamDamage > 0f && dist <= ed.slamRange + Radius(id) && !ElderBusy(id))
                    {
                        winding = true;
                        SlamWindup[id] = ed.slamWindup;
                        SlamStarted?.Invoke(id, ed.slamRadius, ed.slamWindup);
                    }
                    if (winding) { dir = Vector3.zero; HopTime[id] = -1f; }
                    else if (ElderActs(id, dt, player, whose, dist)) { TickFlash(id, dt); continue; }
                }

                // Ambushers sit tight, passing for a rock, until the player is close (or they get hurt).
                if (Lurking[id])
                {
                    if (!Peaceful && dist <= fam.ambushRange) { Lurking[id] = false; Awake[id] = true; Woke?.Invoke(id); }
                    else dir = Vector3.zero;
                }
                // Burrowers travel underground and come up to bite.
                if (fam.burrows)
                {
                    bool under = dist > fam.surfaceRange && AttackLeft[id] < 0f;
                    // One that size has to be got at sometimes: it's up for its slam, and for a while after it surfaces.
                    if (elder && threat != null) under = !winding && AttackLeft[id] < 0f && dist > fam.surfaceRange * threat.elderUpFrom && (Burrow[id] >= 0.5f || upFor[id] > threat.elderStaysUp);
                    Burrow[id] = Mathf.MoveTowards(Burrow[id], under ? 1f : 0f, dt / Mathf.Max(0.05f, fam.burrowTime));
                    upFor[id] = Burrow[id] >= 0.5f ? 0f : upFor[id] + dt;
                }

                var spring = SpringOf(id);
                if (spring is { damage: > 0f }) held *= ReadySpring(id, spring, dt, ref dir, p, player, whose);
                // Winding up an attack: planted, glaring at the player.
                else if (AttackLeft[id] >= 0f)
                {
                    if (dist > 1e-4f) Facing[id] = toPlayer / dist;
                    dir = Vector3.zero;
                }

                // Steering. An elder doesn't spring, but it comes after you as fast as any of them.
                var quick = Awake[id] ? spring ?? QuickAs(id) : null;
                Vector3 desired;
                if (fam.movement == EnemyMovement.Hop)
                {
                    if (HopTime[id] < 0f)
                    {
                        desired = Vector3.zero;
                        RestTime[id] -= dt;
                        // A calm hopper with nowhere to go stays sat.
                        if (RestTime[id] <= 0f && dir != Vector3.zero)
                        {
                            HopTime[id] = 0f;
                            Facing[id] = dir;
                        }
                    }
                    else
                    {
                        desired = Facing[id] * ((quick != null ? quick.hopSpeed : fam.hopSpeed) * pace * held);
                        HopTime[id] += dt;
                        if (HopTime[id] >= fam.hopDuration)
                        {
                            HopTime[id] = -1f;
                            float jitter = 1f + (NextRandom() * 2f - 1f) * cfg.hopIntervalJitter;
                            RestTime[id] = (quick != null ? quick.hopRest : fam.hopInterval) * jitter;
                        }
                    }
                }
                else
                {
                    float speed = (quick != null ? quick.speed : fam.moveSpeed) * pace * held
                        * (FuseLeft[id] >= 0f ? spring is { fusePace: > 0f } ? spring.fusePace : fam.fuseMoveMultiplier : 1f);
                    charging[id] = Awake[id] && fam.chargeRange > 0f && dist <= fam.chargeRange;
                    if (charging[id]) speed *= fam.chargeSpeedMultiplier;
                    if (Burrow[id] >= 0.5f) speed *= fam.burrowSpeedMultiplier;
                    desired = dir * speed;
                    if (dir != Vector3.zero) Facing[id] = dir;
                }

                if (spring != null) desired += Leap(id, spring, dt);
                Vector3 move = desired + Separation(id, p, Radius(id)) * cfg.separationStrength;
                p += move * dt;

                // Keep out of the player's body.
                float touch = Radius(id) + player.radius;
                Vector3 fromPlayer = p - player.position;
                fromPlayer.y = 0f;
                float pd = fromPlayer.magnitude;
                if (pd < touch && pd > 1e-4f)
                {
                    p += fromPlayer / pd * (touch - pd);
                    pd = touch;
                }

                p = ClampToArena(p, Radius(id));
                // On a map: no walking into walls or up cliffs, and stand on the ground.
                if (Ground != null) p = Ground.Move(Position[id], p);
                float ground = GroundHeight(p);
                if (fam.movement == EnemyMovement.Float)
                {
                    // Divers drop toward the player while charging, then climb back.
                    bool diving = fam.diveSpeed > 0f && Awake[id] && fam.chargeRange > 0f && dist <= fam.chargeRange;
                    hover[id] = fam.diveSpeed > 0f ? Mathf.MoveTowards(hover[id], diving ? fam.diveHeight : fam.floatHeight, fam.diveSpeed * dt) : fam.floatHeight;
                }
                if (fam.movement == EnemyMovement.Float)
                    // Each enemy gets its own bob phase from its id so a swarm doesn't bob in step.
                    p.y = ground + (hover[id] + Mathf.Sin((elapsed * fam.bobSpeed + id * 0.618f) * Mathf.PI * 2f) * fam.bobHeight) * Scale[id];
                else
                    p.y = ground + (HopTime[id] >= 0f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(HopTime[id] / fam.hopDuration)) * fam.hopHeight * Scale[id] : 0f)
                        + (spring != null ? LeapHeight(id, spring) : 0f);
                Position[id] = p;

                // Contact damage, skipped while the player is clear above the enemy.
                bool playerAbove = player.position.y > p.y + Radius(id) * 2f
                    || p.y > player.position.y + player.height   // flying high overhead
                    || Burrow[id] >= 0.5f;                         // underground
                ContactCooldown[id] = Mathf.Max(0f, ContactCooldown[id] - dt);
                float bite = fam.contactDamage * (elder ? terr.elders[Elder[id]].damageMultiplier * (threat != null ? threat.elderBites : 1f) : 1f);
                if (spring is { damage: > 0f }) damageToPlayer += TickSpring(id, spring, dt, p, pd, touch, playerAbove, player, whose);
                else if (AttackLeft[id] >= 0f)
                {
                    // The lunge: it lands if the player hasn't got clear.
                    AttackLeft[id] -= dt;
                    if (AttackLeft[id] < 0f)
                    {
                        AttackLeft[id] = -1f;
                        if (!playerAbove && pd <= touch + cfg.contactReach + cfg.attackLunge) damageToPlayer += Bite(whose, id, p, bite);
                        ContactCooldown[id] = fam.contactCooldown;
                    }
                }
                else if (!Peaceful && fam.contactDamage > 0f && !playerAbove && pd <= touch + cfg.contactReach && ContactCooldown[id] <= 0f)
                {
                    if (fam.attackWindup > 0f) AttackLeft[id] = BiteWindup(id, fam);
                    else
                    {
                        damageToPlayer += Bite(whose, id, p, bite);
                        ContactCooldown[id] = fam.contactCooldown;
                    }
                }

                // Fuse. An elder bomb doesn't blow itself up.
                if (fam.explodes && !elder)
                {
                    if (FuseLeft[id] < 0f && Awake[id] && pd <= (spring is { fuseRange: > 0f } ? spring.fuseRange : fam.fuseRange)) FuseLeft[id] = spring is { fuse: > 0f } ? spring.fuse : fam.fuseTime;
                    if (FuseLeft[id] >= 0f)
                    {
                        FuseLeft[id] -= dt;
                        if (FuseLeft[id] <= 0f) pendingExplode.Add(id);
                    }
                }

                HitFlash[id] = cfg.hitFlashDuration > 0f ? Mathf.Max(0f, HitFlash[id] - dt / cfg.hitFlashDuration) : 0f;
            }

            AnswerCalls();
            damageToPlayer += LandElders(me);
            damageToPlayer += TakeEchoes(me);
            foreach (int id in pendingPoisonKill) if (pool.IsLive(id)) Die(id, helped[id], false);

            // Allies' bites, thrown creatures crashing down, and allies whose time ran out bursting.
            foreach (var (target, bite, by) in pendingAllyHits)
            {
                Attacker = by;
                if (pool.IsLive(target) && Hostile(target)) Damage(target, bite, byPlayer: true);
            }
            foreach (int id in pendingLanding)
            {
                if (!pool.IsLive(id)) continue;
                Attacker = thrownBy[id];
                Vector3 lands = Position[id] + Vector3.up * Radius(id);
                Blast(lands, flyRadius[id], flyDamage[id], null);
                Crashed?.Invoke(lands, flyRadius[id], flyDamage[id], Attacker);
            }
            Attacker = 0;
            foreach (int id in pendingCharmEnd)
                if (pool.IsLive(id) && CharmLeft[id] <= 0f) Die(id, helped[id], false);

            // Elder slams land: they hurt the player only, so the elder doesn't flatten its own kin.
            foreach (int id in pendingSlam)
            {
                if (!pool.IsLive(id) || Elder[id] < 0 || Territory == null) continue;
                var ed = Territory.elders[Elder[id]];
                BlastIsSlam = families[Family[id]].explosionRadius <= 0f;   // a bomb slams with a bang
                Vector3 ground = Position[id];
                ground.y = GroundHeight(ground);
                damageToPlayer += HitPlayer(id, ground, Explode(ground, ed.slamRadius, 0f, ed.slamDamage, false, me), true);
                Boomed?.Invoke(ground, ed.slamRadius, ed.slamDamage, BlastIsSlam);
                BlastIsSlam = false;
            }

            // Explosions run after the loop so removals can't disturb the iteration.
            foreach (int id in pendingExplode)
            {
                if (!pool.IsLive(id)) continue;
                var fam = families[Family[id]];
                Vector3 at = Position[id];
                int which = Family[id];
                Kill(id, byPlayer: false);
                int before = deaths;
                damageToPlayer += HitPlayer(-1, at, Explode(at, fam.explosionRadius, fam.explosionEnemyDamage, fam.explosionPlayerDamage, false, me), true);
                Boomed?.Invoke(at, fam.explosionRadius, fam.explosionPlayerDamage, false);
                WentOff?.Invoke(which, deaths - before);
            }

            return damageToPlayer;
        }

        float HitPlayer(int id, Vector3 from, float damage, bool blast)
        {
            if (damage > 0f) PlayerHits.Add(new PlayerHit { id = id, from = from, damage = damage, blast = blast });
            return damage;
        }

        /// <summary>Another player's hit the one here. In the list with the bites, so whatever stops those stops this.</summary>
        public float ShootPlayer(Vector3 from, float damage)
        {
            if (damage > 0f) PlayerHits.Add(new PlayerHit { id = -1, from = from, damage = damage, slight = true });
            return damage;
        }

        void TickFlash(int id, float dt) =>
            HitFlash[id] = cfg.hitFlashDuration > 0f ? Mathf.Max(0f, HitFlash[id] - dt / cfg.hitFlashDuration) : 0f;

        // A thrown creature: falls along its arc until it meets another creature or the ground.
        void Fly(int id, float dt, in PlayerTarget me)
        {
            Vector3 v = flyVelocity[id];
            v.y -= flyGravity[id] * dt;
            flyVelocity[id] = v;
            Vector3 p = ClampToArena(Position[id] + v * dt, Radius(id));
            Position[id] = p;
            if (v.sqrMagnitude > 1e-4f) Facing[id] = new Vector3(v.x, 0f, v.z).normalized;

            float r = Radius(id);
            bool landed = p.y <= GroundHeight(p);
            if (!landed)
            {
                QueryRadius(p, r, stateScratch);
                Vector3 c = p + Vector3.up * r;
                foreach (int other in stateScratch)
                {
                    if (other == id || !Hostile(other) || Rivals.TryGetValue(other, out int whose) && whose == thrownBy[id]) continue;   // not on whoever threw it
                    float reach = r + Radius(other);
                    if ((Center(other) - c).sqrMagnitude <= reach * reach) { landed = true; break; }
                }
                // The player here hasn't a body among them, but they're as much in the way of what somebody else threw.
                if (!landed && InTheWay && thrownBy[id] != MySlot)
                {
                    float reach = r + me.radius + 0.3f;
                    landed = (me.position + Vector3.up * (me.height * 0.5f) - c).sqrMagnitude <= reach * reach;
                }
            }
            if (!landed) return;
            Position[id].y = GroundHeight(p);
            Flying[id] = false;
            pendingLanding.Add(id);
        }

        // A charmed creature: chases the nearest hostile one and bites it, or trots after the player.
        void Ally(int id, EnemyFamilyConfig fam, float dt, in PlayerTarget player)
        {
            Vector3 p = Position[id];
            int target = charmTarget[id];
            charmRetarget[id] -= dt;
            if (charmRetarget[id] <= 0f || target < 0 || !pool.IsLive(target) || !Hostile(target))
            {
                charmRetarget[id] = cfg.allyRetarget;
                target = NearestHostile(p, cfg.allySeekRange, id);
                charmTarget[id] = target;
            }

            Vector3 goal = target >= 0 ? Position[target] : player.position;
            Vector3 to = goal - p;
            to.y = 0f;
            float d = to.magnitude;
            float reach = target >= 0 ? Radius(id) + Radius(target) + cfg.contactReach : Radius(id) + player.radius + cfg.allyFollowDistance;
            float speed = fam.movement == EnemyMovement.Hop ? fam.hopSpeed * 0.5f : fam.moveSpeed;
            Vector3 move = d > reach && d > 1e-4f ? to / d * speed : Vector3.zero;
            if (d > 1e-4f) Facing[id] = to / d;
            move += Separation(id, p, Radius(id)) * cfg.separationStrength;
            p = ClampToArena(p + move * dt, Radius(id));
            if (Ground != null) p = Ground.Move(Position[id], p);
            float ground = GroundHeight(p);
            p.y = fam.movement == EnemyMovement.Float ? ground + fam.floatHeight * Scale[id] : ground;
            Position[id] = p;

            ContactCooldown[id] = Mathf.Max(0f, ContactCooldown[id] - dt);
            if (target >= 0 && d <= reach && ContactCooldown[id] <= 0f)
            {
                pendingAllyHits.Add((target, charmBite[id], charmedBy[id]));
                ContactCooldown[id] = cfg.allyBiteInterval;
            }
        }

        int NearestHostile(Vector3 p, float range, int self)
        {
            QueryRadius(p, range, stateScratch);
            int best = -1;
            float bestSq = float.MaxValue;
            foreach (int id in stateScratch)
            {
                if (id == self || !Hostile(id) || Rivals.TryGetValue(id, out int whose) && whose == charmedBy[self]) continue;   // it's on that one's side
                float sq = (Position[id] - p).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = id; }
            }
            return best;
        }

        // Calm wandering: wait a bit, then stroll to a random spot near home. Zero while waiting.
        Vector3 Wander(int id, Vector3 p, float dt)
        {
            Vector3 to = wanderTarget[id] - p;
            to.y = 0f;
            if (to.sqrMagnitude > 0.5f * 0.5f) return to.normalized;
            wanderWait[id] -= dt;
            if (wanderWait[id] > 0f) return Vector3.zero;
            wanderWait[id] = Mathf.Lerp(Territory.wanderPauseMin, Territory.wanderPauseMax, NextRandom());
            float a = NextRandom() * Mathf.PI * 2f, r = Mathf.Sqrt(NextRandom()) * HomeRadius[id];
            Vector3 next = Home[id] + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            if (Ground == null || Ground.Walkable(next)) wanderTarget[id] = next;
            return Vector3.zero;
        }

        Vector3 Separation(int self, Vector3 p, float radius)
        {
            Vector3 push = Vector3.zero;
            int cx = grid.CellX(p.x), cz = grid.CellZ(p.z);
            int x0 = Mathf.Max(0, cx - 1), x1 = Mathf.Min(grid.Width - 1, cx + 1);
            int z0 = Mathf.Max(0, cz - 1), z1 = Mathf.Min(grid.Height - 1, cz + 1);
            for (int gz = z0; gz <= z1; gz++)
            for (int gx = x0; gx <= x1; gx++)
            {
                grid.CellRange(gx, gz, out int s, out int e);
                for (int k = s; k < e; k++)
                {
                    int other = grid.Item(k);
                    if (other == self || Rivals.Count > 0 && Rivals.ContainsKey(other)) continue;   // it wants to be near those
                    float want = (radius + Radius(other)) * cfg.separationSpacing;
                    Vector3 d = p - Position[other];
                    d.y = 0f;
                    float sq = d.sqrMagnitude;
                    if (sq >= want * want) continue;
                    if (sq < 1e-8f)
                    {
                        // Exactly stacked: nudge apart in a direction picked from the ids.
                        float a = (self * 2.399f) % (Mathf.PI * 2f);
                        push += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        continue;
                    }
                    float dist = Mathf.Sqrt(sq);
                    push += d / dist * (1f - dist / want);
                }
            }
            return push;
        }

        Vector3 ClampToArena(Vector3 p, float radius)
        {
            float lim = arenaHalf - radius;
            p.x = Mathf.Clamp(p.x, -lim, lim);
            p.z = Mathf.Clamp(p.z, -lim, lim);
            return p;
        }
    }
}
