using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What a vault puzzle can see of the run.</summary>
    public struct VaultStep
    {
        public float dt;
        public PlayerTarget player;
        public bool alive;
        public Strikes strikes;
        public HordeSim horde;
        /// <summary>Whoever it's after, and whether there's anybody to be after. Alone, that's the player here.</summary>
        public PlayerTarget prey;
        public bool hunted;
    }

    /// <summary>
    /// A room's puzzle, with no GameObjects. Everything is placed in the room's own space: X across, Y up from the
    /// floor, +Z towards the door and -Z towards the plinth. It starts when the player walks in, starts over when
    /// they leave, and stays solved once it is.
    /// </summary>
    public abstract class VaultSim
    {
        /// <summary>Something to shoot.</summary>
        public sealed class Target
        {
            public Vector3 at;
            public float radius;
            /// <summary>Can be hit now. Done: hit enough.</summary>
            public bool live = true, done;
            /// <summary>How brightly it shows, and seconds since it was struck.</summary>
            public float glow, struck = 100f;
            public int hits;
        }

        protected readonly VaultConfig cfg;
        protected readonly System.Random rng;
        float awayFor;

        public VaultDef Room { get; }
        /// <summary>The middle of the room, on the floor.</summary>
        public Vector3 Middle { get; }
        public readonly List<Target> Targets = new();
        public readonly List<GroundWarning> Warnings = new();
        public bool Solved { get; private set; }
        /// <summary>The player's in the room with it.</summary>
        public bool Active { get; private set; }
        public event Action WasSolved;
        public event Action Restarted;
        /// <summary>A sound, where, and a pitch to play it at (1: its own).</summary>
        public event Action<SoundSet, Vector3, float> Sounded;

        protected VaultSim(VaultConfig config, VaultDef room, Vector3 middle, int seed)
        {
            cfg = config;
            Room = room;
            Middle = middle;
            rng = new System.Random(seed);
        }

        public static VaultSim Make(VaultConfig cfg, VaultDef room, Vector3 middle, IReadOnlyList<EnemyFamilyConfig> families, int seed = 5)
        {
            VaultSim sim = room.kind switch
            {
                VaultKind.Lung => new LungVault(cfg, room, middle, seed),
                VaultKind.Nursery => new NurseryVault(cfg, room, middle, seed, Index(families, cfg.broodFamily)),
                VaultKind.Shade => new ShadeVault(cfg, room, middle, seed, Index(families, cfg.shadeAmbush)),
                VaultKind.Spill => new SpillVault(cfg, room, middle, seed),
                VaultKind.Rings => new RingsVault(cfg, room, middle, seed),
                VaultKind.Choir => new ChoirVault(cfg, room, middle, seed),
                _ => new MailVault(cfg, room, middle, seed, Index(families, cfg.mailThieves)),
            };
            sim.Restart();
            return sim;
        }

        static int Index(IReadOnlyList<EnemyFamilyConfig> families, EnemyFamilyConfig f)
        {
            for (int i = 0; i < families.Count; i++) if (families[i] == f && f != null) return i;
            return -1;
        }

        protected Vector3 World(float x, float y, float z) => Middle + new Vector3(x, y, z);
        protected Vector3 Local(Vector3 p) => p - Middle;

        /// <summary>In the chamber itself, past the arch.</summary>
        protected bool InChamber(Vector3 local) => Mathf.Abs(local.x) < cfg.halfWidth && local.z < cfg.before && local.z > -cfg.behind;

        protected void Play(SoundSet set, Vector3 at, float pitch = 1f) => Sounded?.Invoke(set, at, pitch);

        protected void Solve()
        {
            if (Solved) return;
            Solved = true;
            Warnings.Clear();
            Play(cfg.solved, World(0f, 1.5f, -10f));
            WasSolved?.Invoke();
        }

        /// <summary>For a room that was solved before this session.</summary>
        public void AlreadySolved() => Solved = true;

        /// <summary>A friend's worked it out.</summary>
        public void SolvedElsewhere() => Solve();

        public float Tick(in VaultStep s)
        {
            Warnings.Clear();
            foreach (var t in Targets) t.struck += s.dt;
            Vector3 p = Local(s.player.position);
            bool here = s.alive && Mathf.Abs(p.x) < 19f && p.z > -18f && p.z < 20f && Mathf.Abs(p.y) < 12f;
            if (!here)
            {
                if (!Active) return 0f;
                awayFor += s.dt;
                if (awayFor < cfg.resetSeconds) return 0f;
                Active = false;
                Leave(s.horde);
                if (!Solved) { Restart(); Restarted?.Invoke(); }
                return 0f;
            }
            awayFor = 0f;
            Active = true;
            return Solved ? 0f : Step(s, p);
        }

        /// <summary>One step with the player in the room. Returns the damage it did them (put it in the horde's list with Hurt).</summary>
        protected abstract float Step(in VaultStep s, Vector3 local);
        /// <summary>Everything back to how it's found.</summary>
        protected abstract void Restart();
        /// <summary>The player has gone: take back anything that was let loose.</summary>
        protected virtual void Leave(HordeSim horde) { }

        /// <summary>What pressing interact would do here, or null.</summary>
        public virtual string Prompt(Vector3 feet) => null;
        public virtual void Interact(Vector3 feet) { }
        /// <summary>Both hands are busy: no shooting, and this share of walking speed. 1: free.</summary>
        public virtual float Burden => 1f;

        protected static float Hurt(in VaultStep s, Vector3 from, float damage, bool blast) => s.horde.HurtPlayer(-1, from, damage, blast);

        // Counts a hit on a target, once every so often however many pellets landed.
        protected bool Struck(in VaultStep s, Target t, float every)
        {
            if (!t.live || t.done || t.struck < every || !s.strikes.Touched(t.at, t.radius, out _)) return false;
            t.struck = 0f;
            t.hits++;
            return true;
        }
    }

    /// <summary>It breathes. While it draws in, the air is thick with spores except where it stands still; while it lets out, the fans' shutters open.</summary>
    public sealed class LungVault : VaultSim
    {
        public readonly List<Vector3> Pockets = new();
        /// <summary>Drawing in, and how far through this breath, 0 to 1.</summary>
        public bool Inward { get; private set; }
        public float Breath { get; private set; }
        float stingIn;

        public LungVault(VaultConfig c, VaultDef r, Vector3 m, int seed) : base(c, r, m, seed)
        {
            Pockets.Add(World(-5.5f, 0f, -1.5f));
            Pockets.Add(World(5.5f, 0f, -2.5f));
            Pockets.Add(World(0f, 0f, -7f));
            foreach (var at in new[] { new Vector3(-8.6f, 3.4f, -4.5f), new(8.6f, 3.4f, -4.5f), new(0f, 5.4f, 2.2f) })
                Targets.Add(new Target { at = Middle + at, radius = 1f });
        }

        protected override void Restart()
        {
            Inward = false;
            Breath = 0f;
            foreach (var t in Targets) { t.done = false; t.hits = 0; }
        }

        protected override float Step(in VaultStep s, Vector3 local)
        {
            Breath += s.dt / cfg.breathSeconds;
            if (Breath >= 1f)
            {
                Breath = 0f;
                Inward = !Inward;
                Play(cfg.breath, World(0f, 3f, -8f), Inward ? 0.8f : 1.15f);
            }
            int left = 0;
            foreach (var t in Targets)
            {
                t.live = !Inward;
                t.glow = Mathf.MoveTowards(t.glow, t.live && !t.done ? 1f : 0f, s.dt * 4f);
                if (Struck(s, t, 0.12f))
                {
                    t.done = t.hits >= cfg.fanHits;
                    Play(t.done ? cfg.right : cfg.hit, t.at);
                }
                if (!t.done) left++;
            }
            if (left == 0) { Solve(); return 0f; }

            stingIn -= s.dt;
            if (!Inward || Breath < 0.12f || !InChamber(local) || stingIn > 0f) return 0f;
            foreach (var p in Pockets)
            {
                Vector3 d = s.player.position - p;
                if (new Vector2(d.x, d.z).magnitude < cfg.pocketRadius) return 0f;
            }
            stingIn = cfg.sporeEvery;
            return Hurt(s, s.player.position + Vector3.forward, cfg.sporeDamage, blast: false);
        }
    }

    /// <summary>The brood comes in waves, out of the eggs along the walls.</summary>
    public sealed class NurseryVault : VaultSim
    {
        readonly int family;
        readonly List<(int id, int generation)> brood = new();
        float restFor;
        /// <summary>The wave that's out, from 0. Below 0: none yet.</summary>
        public int Wave { get; private set; } = -1;
        public int Waves => cfg.broodWaves.Length;
        public event Action<Vector3> Hatched;

        public NurseryVault(VaultConfig c, VaultDef r, Vector3 m, int seed, int familyIndex) : base(c, r, m, seed) => family = familyIndex;

        protected override void Restart()
        {
            Wave = -1;
            restFor = 0f;
        }

        protected override void Leave(HordeSim horde)
        {
            foreach (var (id, g) in brood) if (horde.IsAlive(id) && horde.Generation[id] == g) horde.Kill(id, byPlayer: false);
            brood.Clear();
        }

        protected override float Step(in VaultStep s, Vector3 local)
        {
            if (Wave < 0 && !InChamber(local)) return 0f;
            var horde = s.horde;
            brood.RemoveAll(b => !horde.IsAlive(b.id) || horde.Generation[b.id] != b.generation);
            if (brood.Count > 0) return 0f;
            restFor += s.dt;
            if (restFor < (Wave < 0 ? 0.2f : cfg.waveRest)) return 0f;
            restFor = 0f;
            Wave++;
            if (Wave >= cfg.broodWaves.Length) { Solve(); return 0f; }
            for (int i = 0; i < cfg.broodWaves[Wave]; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                Vector3 at = World(side * (6.5f + 1.5f * (float)rng.NextDouble()), 0f, -9f + 10f * (float)rng.NextDouble());
                int id = family >= 0 ? horde.Spawn(family, at) : -1;
                if (id < 0) continue;
                brood.Add((id, horde.Generation[id]));
                Hatched?.Invoke(horde.Position[id]);
            }
            Play(cfg.right, World(0f, 1f, -4f), 0.7f);
            return 0f;
        }
    }

    /// <summary>A lamp turns in the middle and its light burns. Get to the plinth through the shadows between the beams. The last shelter isn't one.</summary>
    public sealed class ShadeVault : VaultSim
    {
        readonly int ambush;
        float stingIn, clock;
        int waiting = -1, waitingGen;
        /// <summary>Where the first beam points, degrees clockwise from the door.</summary>
        public float Angle { get; private set; }
        public Vector3 Lamp => World(0f, 0f, -3.5f);
        public bool Burning { get; private set; }

        public ShadeVault(VaultConfig c, VaultDef r, Vector3 m, int seed, int familyIndex) : base(c, r, m, seed) => ambush = familyIndex;

        protected override void Restart() => clock = 0f;

        protected override void Leave(HordeSim horde)
        {
            if (waiting >= 0 && horde.IsAlive(waiting) && horde.Generation[waiting] == waitingGen) horde.Kill(waiting, byPlayer: false);
            waiting = -1;
        }

        protected override float Step(in VaultStep s, Vector3 local)
        {
            if (waiting < 0 && ambush >= 0)
            {
                waiting = s.horde.Spawn(ambush, World(2.6f, 0f, -9.6f));
                if (waiting >= 0) waitingGen = s.horde.Generation[waiting];
            }
            // It slows, stops and turns back, so there's always warning.
            clock += s.dt;
            Angle = Mathf.Repeat(Angle + cfg.beamTurn * Mathf.Clamp(2.2f * Mathf.Cos(clock * Mathf.PI / cfg.beamFlip), -1f, 1f) * s.dt, 360f);
            stingIn -= s.dt;
            Vector3 off = s.player.position - Lamp;
            off.y = 0f;
            Burning = off.magnitude < cfg.beamReach && off.magnitude > 0.5f && InChamber(local) && InLight(off);
            if (Mathf.Abs(local.x) < 2.6f && local.z < -9.6f) { Solve(); return 0f; }
            if (!Burning || stingIn > 0f) return 0f;
            stingIn = cfg.beamEvery;
            Play(cfg.burn, s.player.position);
            return Hurt(s, Lamp, cfg.beamDamage, blast: false);
        }

        bool InLight(Vector3 off)
        {
            float at = Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg;
            for (int i = 0; i < cfg.beams; i++)
                if (Mathf.Abs(Mathf.DeltaAngle(at, Angle + i * 360f / cfg.beams)) < cfg.beamHalf) return true;
            return false;
        }
    }

    /// <summary>The floor is charged: rings of it run out from the middle, to be jumped. Shoot the chains and what they hold comes down and grounds it.</summary>
    public sealed class SpillVault : VaultSim
    {
        public Vector3 Source => World(0f, 0f, -4f);
        /// <summary>How far each ring has got, metres.</summary>
        public readonly List<float> Rings = new();
        float pulseIn, clock;
        readonly List<Vector3> hung = new();

        public SpillVault(VaultConfig c, VaultDef r, Vector3 m, int seed) : base(c, r, m, seed)
        {
            for (int i = 0; i < c.chains; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / c.chains;
                hung.Add(Source + new Vector3(Mathf.Sin(a) * 2.4f, 5.2f, Mathf.Cos(a) * 2.4f));
                Targets.Add(new Target { at = hung[i], radius = 0.55f });
            }
        }

        protected override void Restart()
        {
            Rings.Clear();
            pulseIn = 1.2f;
            foreach (var t in Targets) { t.done = false; t.hits = 0; }
        }

        protected override float Step(in VaultStep s, Vector3 local)
        {
            clock += s.dt;
            int left = 0;
            for (int i = 0; i < Targets.Count; i++)
            {
                var t = Targets[i];
                t.at = hung[i] + new Vector3(Mathf.Sin(clock * 1.7f + i), 0f, Mathf.Cos(clock * 1.3f + i * 2f)) * 0.35f;
                t.glow = 1f;
                if (Struck(s, t, 0.12f))
                {
                    t.done = t.hits >= cfg.chainHits;
                    Play(t.done ? cfg.right : cfg.hit, t.at);
                }
                if (!t.done) left++;
            }
            if (left == 0) { Rings.Clear(); Solve(); return 0f; }

            pulseIn -= s.dt;
            if (pulseIn <= 0f && InChamber(local))
            {
                pulseIn = cfg.pulseEvery;
                Rings.Add(0.8f);
                Play(cfg.zap, Source);
            }
            float hurt = 0f;
            Vector3 off = s.player.position - Source;
            float high = off.y;
            off.y = 0f;
            for (int i = Rings.Count - 1; i >= 0; i--)
            {
                float was = Rings[i], now = was + cfg.pulseSpeed * s.dt;
                Rings[i] = now;
                float r = off.magnitude;
                if (InChamber(local) && r > was - s.player.radius && r <= now + s.player.radius && r > was + s.player.radius - 0.4f && high < cfg.pulseHeight)
                {
                    hurt += Hurt(s, Source, cfg.pulseDamage, blast: false);
                    Rings.RemoveAt(i);
                    continue;
                }
                if (now > cfg.pulseReach) { Rings.RemoveAt(i); continue; }
                Warnings.Add(new GroundWarning { at = Source, radius = now, t = 1f });
            }
            return hurt;
        }
    }

    /// <summary>Three rings of an eye to line up with the ones painted behind them. Either of the outer two drags the middle one round with it.</summary>
    public sealed class RingsVault : VaultSim
    {
        public readonly Vector3[] Stands = new Vector3[3];
        /// <summary>Quarter turns each has now, and should have.</summary>
        public readonly int[] Turned = new int[3], Wanted = new int[3];

        public RingsVault(VaultConfig c, VaultDef r, Vector3 m, int seed) : base(c, r, m, seed)
        {
            for (int i = 0; i < 3; i++) Stands[i] = World((i - 1) * 4.6f, 0f, -4f);
            // Three different answers.
            Wanted[0] = rng.Next(4);
            Wanted[1] = (Wanted[0] + 1 + rng.Next(3)) % 4;
            do Wanted[2] = rng.Next(4); while (Wanted[2] == Wanted[0] || Wanted[2] == Wanted[1]);
        }

        protected override void Restart()
        {
            do { for (int i = 0; i < 3; i++) Turned[i] = rng.Next(4); }
            while (Right(0) || Right(1) || Right(2));   // nothing's right to begin with
        }

        public bool Right(int i) => Turned[i] == Wanted[i];

        int Near(Vector3 feet)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = feet - Stands[i];
                if (new Vector2(d.x, d.z).magnitude < 2.1f && Mathf.Abs(d.y) < 3f) return i;
            }
            return -1;
        }

        public override string Prompt(Vector3 feet) => Solved || Near(feet) < 0 ? null : Near(feet) == 1 ? "Turn the pupil" : "Turn the ring";

        public override void Interact(Vector3 feet)
        {
            int i = Near(feet);
            if (Solved || i < 0) return;
            Turned[i] = (Turned[i] + 1) % 4;
            if (i != 1) Turned[1] = (Turned[1] + 1) % 4;
            bool all = Right(0) && Right(1) && Right(2);
            Play(cfg.turn, Stands[i], Right(i) ? 1.25f : 0.9f);
            if (all) Solve();
        }

        protected override float Step(in VaultStep s, Vector3 local) => 0f;
    }

    /// <summary>Five teeth that sing. Listen, then shoot them in the same order. Each round is a note longer.</summary>
    public sealed class ChoirVault : VaultSim
    {
        readonly List<int> tune = new();
        int round, heard;
        float clock;
        /// <summary>It's singing, and the player should listen.</summary>
        public bool Singing { get; private set; }
        public int Round => round;
        public int Rounds => cfg.tune.Length;
        /// <summary>The notes of this round, for tests.</summary>
        public IReadOnlyList<int> Tune => tune;

        public ChoirVault(VaultConfig c, VaultDef r, Vector3 m, int seed) : base(c, r, m, seed)
        {
            for (int i = 0; i < c.pitches.Length; i++)
            {
                float x = (i - (c.pitches.Length - 1) * 0.5f) * 3f;
                Targets.Add(new Target { at = World(x, 1.9f, -8.5f + Mathf.Abs(x) * 0.35f), radius = 0.85f });
            }
        }

        protected override void Restart()
        {
            round = 0;
            Compose();
        }

        void Compose()
        {
            tune.Clear();
            int notes = cfg.tune[Mathf.Min(round, cfg.tune.Length - 1)];
            while (tune.Count < notes)
            {
                int n = rng.Next(Targets.Count);
                if (tune.Count == 0 || tune[^1] != n) tune.Add(n);   // never the same one twice running, so one burst can't be two notes
            }
            Sing(1.2f);
        }

        void Sing(float after)
        {
            Singing = true;
            heard = 0;
            clock = -after;
        }

        protected override float Step(in VaultStep s, Vector3 local)
        {
            foreach (var t in Targets) t.glow = Mathf.MoveTowards(t.glow, 0f, s.dt * 2.6f);
            if (Singing)
            {
                foreach (var t in Targets) t.live = false;
                if (!InChamber(local) && clock < 0f) return 0f;   // it waits until they're in
                float was = clock;
                clock += s.dt;
                int before = Mathf.FloorToInt(was / cfg.noteSeconds), now = Mathf.FloorToInt(clock / cfg.noteSeconds);
                if (now != before && now >= 0 && now < tune.Count) Ring(tune[now]);
                if (clock > tune.Count * cfg.noteSeconds + 0.25f) { Singing = false; foreach (var t in Targets) t.live = true; }
                return 0f;
            }
            for (int i = 0; i < Targets.Count; i++)
            {
                if (!Struck(s, Targets[i], 0.45f)) continue;
                if (i != tune[heard])
                {
                    Play(cfg.wrong, Targets[i].at);
                    Sing(1.1f);
                    return 0f;
                }
                Ring(i);
                heard++;
                if (heard < tune.Count) continue;
                round++;
                if (round >= cfg.tune.Length) { Solve(); return 0f; }
                Play(cfg.right, World(0f, 2f, -8f));
                Compose();
                return 0f;
            }
            return 0f;
        }

        void Ring(int i)
        {
            Targets[i].glow = 1f;
            Play(cfg.note, Targets[i].at, cfg.pitches[i]);
        }
    }

    /// <summary>Carry the canister to the furnace. It heats up in your hands and has to be stood in a pool on the way, and there are those who want it.</summary>
    public sealed class MailVault : VaultSim
    {
        readonly int thieves;
        readonly List<(int id, int generation)> loose = new();
        readonly List<Vector3> pools = new();
        bool sent;
        public IReadOnlyList<Vector3> Pools => pools;
        public Vector3 Start => World(0f, 0f, 13f);
        public Vector3 Canister { get; private set; }
        public bool Carried { get; private set; }
        /// <summary>0 cool, 1 about to go.</summary>
        public float Heat { get; private set; }
        public bool Cooling { get; private set; }
        /// <summary>It went off here.</summary>
        public event Action<Vector3> Burst;

        public MailVault(VaultConfig c, VaultDef r, Vector3 m, int seed, int familyIndex) : base(c, r, m, seed)
        {
            thieves = familyIndex;
            pools.Add(World(-5.2f, 0f, 1f));
            pools.Add(World(5.4f, 0f, -5f));
        }

        public override float Burden => Carried && !Solved ? cfg.carryPace : 1f;

        protected override void Restart()
        {
            Carried = false;
            Canister = Start;
            Heat = 0f;
            sent = false;
        }

        protected override void Leave(HordeSim horde)
        {
            foreach (var (id, g) in loose) if (horde.IsAlive(id) && horde.Generation[id] == g) horde.Kill(id, byPlayer: false);
            loose.Clear();
        }

        bool Reach(Vector3 feet) => (feet - Canister).sqrMagnitude < 2.2f * 2.2f;

        public override string Prompt(Vector3 feet) => Solved ? null : Carried ? "Put it down" : Reach(feet) ? "Lift the canister" : null;

        public override void Interact(Vector3 feet)
        {
            if (Solved) return;
            if (Carried) { Carried = false; Play(cfg.lift, feet, 0.8f); return; }
            if (!Reach(feet)) return;
            Carried = true;
            Play(cfg.lift, feet);
        }

        protected override float Step(in VaultStep s, Vector3 local)
        {
            Vector3 feet = s.player.position;
            if (Carried) Canister = feet;
            Cooling = false;
            foreach (var p in pools)
            {
                Vector3 d = Canister - p;
                if (new Vector2(d.x, d.z).magnitude < cfg.poolRadius) Cooling = true;
            }
            Vector3 at = Local(Canister);
            bool still = !Carried && !sent;   // cold until someone picks it up
            if (Cooling) Heat = Mathf.Max(0f, Heat - s.dt / cfg.coolSeconds);
            else if (!still) Heat += s.dt / cfg.heatSeconds * (Carried ? 1f : 0.5f);

            if (Carried && !sent && thieves >= 0)
            {
                sent = true;
                for (int i = 0; i < cfg.thieves; i++)
                {
                    int id = s.horde.Spawn(thieves, World((i - (cfg.thieves - 1) * 0.5f) * 3.5f, 0f, -7f));
                    if (id >= 0) loose.Add((id, s.horde.Generation[id]));
                }
            }
            if (Mathf.Abs(at.x) < 2.8f && at.z < -9.2f) { Carried = false; Heat = 0f; Solve(); return 0f; }
            if (Heat < 1f) return 0f;
            Vector3 went = Canister;
            bool near = (feet - went).sqrMagnitude < 9f;
            Carried = false;
            Canister = Start;
            Heat = 0f;
            Burst?.Invoke(went);
            Play(cfg.burn, went, 0.7f);
            return near ? Hurt(s, went - Vector3.forward, cfg.burnDamage, blast: true) : 0f;
        }
    }
}
