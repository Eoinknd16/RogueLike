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
    public abstract class VaultSim : SharedSim
    {
        static readonly Strikes Nothing = new();

        /// <summary>Something to shoot.</summary>
        public sealed class Target
        {
            public Vector3 at;
            public float radius;
            /// <summary>Can be hit now. Done: hit enough.</summary>
            public bool live = true, done;
            /// <summary>How brightly it shows, and seconds since it was struck.</summary>
            [Own] public float glow;
            [Own] public float struck = 100f;
            public int hits;
        }

        protected readonly VaultConfig cfg;
        protected readonly Dice rng;
        /// <summary>The run it's in. Null until its first step.</summary>
        [Own] protected HordeSim horde;
        [Own] float awayFor;
        [Own] VaultStep last;
        [Own] int solvedTargets;

        public VaultDef Room { get; }
        /// <summary>The middle of the room, on the floor.</summary>
        public override Vector3 Middle => middle;
        readonly Vector3 middle;
        public readonly List<Target> Targets = new();
        public readonly List<GroundWarning> Warnings = new();
        [Own] public bool Solved { get; private set; }
        /// <summary>Somebody's in the room with it.</summary>
        public bool Active { get; private set; }
        /// <summary>The player here is.</summary>
        [Own] public bool Here { get; private set; }

        protected override bool Following => horde != null && horde.Visiting;
        public override bool Busy => Active && !Solved;
        public override float Left => 0f;
        /// <summary>What it's up to, as a number.</summary>
        protected virtual int Stage => 0;
        protected sealed override int Doing => Stage * 2 + (Active ? 1 : 0);
        public event Action WasSolved;
        public event Action Restarted;
        /// <summary>A sound, where, and a pitch to play it at (1: its own).</summary>
        public event Action<SoundSet, Vector3, float> Sounded;

        protected VaultSim(VaultConfig config, VaultDef room, Vector3 floor, int seed)
        {
            cfg = config;
            Room = room;
            middle = floor;
            rng = new Dice(seed);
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

        // In a friend's world it's for them to say.
        protected void Solve() { if (!Following) Done(); }

        void Done()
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
        public void SolvedElsewhere() => Done();

        bool Inside(Vector3 at)
        {
            Vector3 p = Local(at);
            return Mathf.Abs(p.x) < 19f && p.z > -18f && p.z < 20f && Mathf.Abs(p.y) < 12f;
        }

        public float Tick(in VaultStep s)
        {
            Warnings.Clear();
            (horde, last) = (s.horde, s);
            foreach (var t in Targets) t.struck += s.dt;
            float owed = Hear(s.dt);
            Here = s.alive && Inside(s.player.position);
            if (!Following)
            {
                bool any = Here;
                foreach (var q in horde.Quarries) any |= Inside(q.target.position);
                if (any)
                {
                    awayFor = 0f;
                    Active = true;
                }
                else if (Active && (awayFor += s.dt) >= cfg.resetSeconds) Empty();
            }
            return Active && !Solved ? owed + Step(After(s), Local(s.player.position)) : owed;
        }

        void Empty()
        {
            Active = false;
            Leave(horde);
            if (Solved) return;
            Restart();
            Restarted?.Invoke();
        }

        // Whoever's furthest in, for the things that only start once somebody is.
        VaultStep After(VaultStep s)
        {
            (s.prey, s.hunted) = (s.player, s.alive);
            float far = Here ? Local(s.player.position).z : float.MaxValue;
            foreach (var q in horde.Quarries)
            {
                float z = Local(q.target.position).z;
                if (Inside(q.target.position) && z < far) (far, s.prey, s.hunted) = (z, q.target, true);
            }
            return s;
        }

        protected sealed override float Again(float dt)
        {
            if (!Active || Solved) return 0f;
            var s = last;
            (s.dt, s.strikes) = (dt, Nothing);
            return Step(After(s), Local(s.player.position));
        }

        protected override void Before(in Headline theirs)
        {
            bool on = (theirs.doing & 1) != 0;
            if (Active && !on) Empty();
            Active = on;
        }

        protected override void Heal(IReadOnlyList<float> shares) { }

        // One more of them's done with than there was here, so it's heard.
        protected override void Caught(int was, bool anew)
        {
            int n = 0;
            foreach (var t in Targets) if (t.done) n++;
            if (n > solvedTargets && Active && !Solved) Play(cfg.right, Targets.Find(t => t.done).at);
            solvedTargets = n;
        }

        // What somebody can do to any of them.
        protected const int Hits = 1, Uses = 2, Gets = 3;

        public override void Told(int slot, int what, int which, Vector3 way, string text)
        {
            if (!Active || Solved) return;
            if (what == Hits && which >= 0 && which < Targets.Count) Knock(which);
            else if (what == Uses) Used(slot, which, way);
            else if (what == Gets) Solve();
        }

        /// <summary>One of the targets has been hit, by anybody. Only on the host.</summary>
        protected virtual void Knock(int which) { }
        /// <summary>Somebody's pressed interact. Only on the host.</summary>
        protected virtual void Used(int slot, int which, Vector3 feet) { }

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
            if (Following) Ask(Hits, Targets.IndexOf(t));
            return true;
        }

        // So many hits and it's finished with.
        void Wear(Target t, int most)
        {
            t.struck = 0f;
            if (t.done) return;
            t.done = ++t.hits >= most;
            Play(t.done ? cfg.right : cfg.hit, t.at);
        }

        /// <summary>Something that breaks after so many hits. In a friend's world it only sounds like it, until they say.</summary>
        protected void WearDown(in VaultStep s, Target t, int most)
        {
            if (!Struck(s, t, 0.12f)) return;
            if (Following) Play(cfg.hit, t.at);
            else Wear(t, most);
        }

        protected void WearDown(int which, int most) => Wear(Targets[which], most);
    }

    /// <summary>It breathes. While it draws in, the air is thick with spores except where it stands still; while it lets out, the fans' shutters open.</summary>
    public sealed class LungVault : VaultSim
    {
        public readonly List<Vector3> Pockets = new();
        /// <summary>Drawing in, and how far through this breath, 0 to 1.</summary>
        public bool Inward { get; private set; }
        public float Breath { get; private set; }
        [Own] float stingIn;

        protected override int Stage => Inward ? 1 : 0;
        public override float Left => (1f - Breath) * cfg.breathSeconds;
        protected override void Knock(int which) { if (Targets[which].live) WearDown(which, cfg.fanHits); }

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
                Next(ran: true);
                Breath = 0f;
                Inward = !Inward;
                Play(cfg.breath, World(0f, 3f, -8f), Inward ? 0.8f : 1.15f);
            }
            int left = 0;
            foreach (var t in Targets)
            {
                t.live = !Inward;
                t.glow = Mathf.MoveTowards(t.glow, t.live && !t.done ? 1f : 0f, s.dt * 4f);
                WearDown(s, t, cfg.fanHits);
                if (!t.done) left++;
            }
            if (left == 0) { Solve(); return 0f; }

            stingIn -= s.dt;
            if (!Here || !Inward || Breath < 0.12f || !InChamber(local) || stingIn > 0f) return 0f;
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
        [Own] readonly List<(int id, int generation)> brood = new();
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
            // The host's hatch for everybody.
            if (Following || Wave < 0 && !InChamber(Local(s.prey.position))) return 0f;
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
        float clock;
        [Own] float stingIn;
        [Own] int waiting = -1, waitingGen;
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
            if (waiting < 0 && ambush >= 0 && !Following)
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
            Burning = Here && off.magnitude < cfg.beamReach && off.magnitude > 0.5f && InChamber(local) && InLight(off);
            if (Here && Mathf.Abs(local.x) < 2.6f && local.z < -9.6f)
            {
                if (Following && !got) Ask(Gets);
                got = true;
                Solve();
                return 0f;
            }
            got = false;
            if (!Burning || stingIn > 0f) return 0f;
            stingIn = cfg.beamEvery;
            Play(cfg.burn, s.player.position);
            return Hurt(s, Lamp, cfg.beamDamage, blast: false);
        }

        [Own] bool got;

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
        /// <summary>How far each ring has got, metres. Everybody's have the same start, and end when they hit somebody.</summary>
        [Own] public readonly List<float> Rings = new();
        float pulseIn, clock;
        [Own] readonly List<Vector3> hung = new();

        protected override void Knock(int which) => WearDown(which, cfg.chainHits);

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
                WearDown(s, t, cfg.chainHits);
                if (!t.done) left++;
            }
            if (left == 0) { Rings.Clear(); Solve(); return 0f; }

            pulseIn -= s.dt;
            if (pulseIn <= 0f && InChamber(Local(s.prey.position)))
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
                if (Here && InChamber(local) && r > was - s.player.radius && r <= now + s.player.radius && r > was + s.player.radius - 0.4f && high < cfg.pulseHeight)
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
        [Own] public readonly Vector3[] Stands = new Vector3[3];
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
            if (Following) { Ask(Uses, i); Play(cfg.turn, Stands[i]); return; }
            Turn(i);
        }

        protected override void Used(int slot, int which, Vector3 feet) { if (which is >= 0 and < 3) Turn(which); }

        void Turn(int i)
        {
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
        protected override int Stage => Singing ? 1 : 0;
        // There's nothing here that has to happen before the host's word is taken.
        public override float Left => 100f;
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
            Next(ran: false);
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
                if (!InChamber(Local(s.prey.position)) && clock < 0f) return 0f;   // it waits until they're in
                float was = clock;
                clock += s.dt;
                int before = Mathf.FloorToInt(was / cfg.noteSeconds), now = Mathf.FloorToInt(clock / cfg.noteSeconds);
                if (now != before && now >= 0 && now < tune.Count) Ring(tune[now]);
                if (clock > tune.Count * cfg.noteSeconds + 0.25f)
                {
                    Next(ran: true);
                    Singing = false;
                    foreach (var t in Targets) t.live = true;
                }
                return 0f;
            }
            for (int i = 0; i < Targets.Count; i++)
            {
                if (!Struck(s, Targets[i], 0.45f)) continue;
                // It rings under your own shot, whatever the host makes of it.
                if (Following) { if (heard < tune.Count && i == tune[heard]) Ring(i); else Play(cfg.wrong, Targets[i].at); }
                else if (Sound(i)) return 0f;
            }
            return 0f;
        }

        protected override void Knock(int which) { if (!Singing) Sound(which); }

        // True if that's the end of this go, one way or the other.
        bool Sound(int i)
        {
            if (i != tune[heard])
            {
                Play(cfg.wrong, Targets[i].at);
                Sing(1.1f);
                return true;
            }
            Ring(i);
            heard++;
            if (heard < tune.Count) return false;
            round++;
            if (round >= cfg.tune.Length) { Solve(); return true; }
            Play(cfg.right, World(0f, 2f, -8f));
            Compose();
            return true;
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
        [Own] readonly List<(int id, int generation)> loose = new();
        [Own] readonly List<Vector3> pools = new();
        bool sent;
        int carrier;
        public IReadOnlyList<Vector3> Pools => pools;
        public Vector3 Start => World(0f, 0f, 13f);
        public Vector3 Canister { get; private set; }
        public bool Carried { get; private set; }
        /// <summary>In the hands of the player here.</summary>
        public bool Mine => Carried && (horde == null || carrier == horde.MySlot);
        protected override int Stage => Carried ? 1 : 0;
        public override float Left => (1f - Heat) * cfg.heatSeconds;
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

        public override float Burden => Mine && !Solved ? cfg.carryPace : 1f;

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

        public override string Prompt(Vector3 feet) => Solved ? null : Mine ? "Put it down" : Carried ? null : Reach(feet) ? "Lift the canister" : null;

        public override void Interact(Vector3 feet)
        {
            if (Solved || Carried && !Mine || !Carried && !Reach(feet)) return;
            if (Following) { Ask(Uses, 0, feet); Play(cfg.lift, feet, Carried ? 0.8f : 1f); return; }
            Used(horde != null ? horde.MySlot : 0, 0, feet);
        }

        protected override void Used(int slot, int which, Vector3 feet)
        {
            if (Carried && carrier != slot || !Carried && !Reach(feet)) return;
            Next(ran: false);
            (Carried, carrier) = (!Carried, slot);
            Play(cfg.lift, feet, Carried ? 1f : 0.8f);
        }

        protected override float Step(in VaultStep s, Vector3 local)
        {
            Vector3 feet = s.player.position;
            if (Carried)
            {
                // Whoever had it has gone, or gone down.
                if (s.horde.Someone(carrier, s.player, s.alive, out var hands)) Canister = hands.position;
                else if (!Following) { Next(ran: false); Carried = false; }
            }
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

            if (Carried && !sent && thieves >= 0 && !Following)
            {
                sent = true;
                for (int i = 0; i < cfg.thieves; i++)
                {
                    int id = s.horde.Spawn(thieves, World((i - (cfg.thieves - 1) * 0.5f) * 3.5f, 0f, -7f));
                    if (id >= 0) loose.Add((id, s.horde.Generation[id]));
                }
            }
            if (Mathf.Abs(at.x) < 2.8f && at.z < -9.2f)
            {
                if (Following) return 0f;
                Carried = false;
                Heat = 0f;
                Solve();
                return 0f;
            }
            if (Heat < 1f) return 0f;
            Vector3 went = Canister;
            bool near = Here && (feet - went).sqrMagnitude < 9f;
            Next(ran: true);
            Carried = false;
            Canister = Start;
            Heat = 0f;
            Burst?.Invoke(went);
            Play(cfg.burn, went, 0.7f);
            return near ? Hurt(s, went - Vector3.forward, cfg.burnDamage, blast: true) : 0f;
        }
    }
}
