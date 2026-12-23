using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// One thing on a road, with no GameObjects. It wakes when the player's near, goes back to how it was when they've
    /// been gone a while, and pays the first time they get the better of it. Most stay useful, or dangerous, after that.
    /// </summary>
    public abstract class RoadSim
    {
        protected readonly RoadConfig cfg;
        protected readonly System.Random rng;
        protected readonly HordeSim horde;
        float awayFor;

        public RoadDef Sight { get; }
        public Vector3 At { get; }
        public Vector3 Forward { get; }
        public Vector3 Side { get; }
        /// <summary>The player's near enough for it to matter.</summary>
        public bool Active { get; private set; }
        /// <summary>They've had the better of it, now or before.</summary>
        public bool Done { get; private set; }
        /// <summary>It ended the other way.</summary>
        public bool Otherwise { get; private set; }
        public readonly List<GroundWarning> Warnings = new();
        public event Action WasDone;
        public event Action<SoundSet, Vector3, float> Sounded;

        protected RoadSim(RoadConfig config, RoadDef sight, HordeSim hordeSim, int seed)
        {
            cfg = config;
            Sight = sight;
            horde = hordeSim;
            rng = new System.Random(seed);
            At = Ground(sight.at);
            Forward = Quaternion.Euler(0f, sight.yaw, 0f) * Vector3.forward;
            Side = Quaternion.Euler(0f, sight.yaw, 0f) * Vector3.right;
        }

        public static RoadSim Make(RoadConfig cfg, RoadDef sight, HordeSim horde, HostileShots shots, IReadOnlyList<EnemyFamilyConfig> families, bool done, bool otherwise = false, int seed = 7)
        {
            int Index(EnemyFamilyConfig f) { for (int i = 0; i < families.Count; i++) if (f != null && families[i] == f) return i; return -1; }
            RoadSim sim = sight.kind switch
            {
                RoadKind.Bell => new BellRoad(cfg, sight, horde, seed, Index(cfg.bellGuards)),
                RoadKind.Convoy => new ConvoyRoad(cfg, sight, horde, seed, Index(cfg.marchers)),
                RoadKind.Caps => new CapsRoad(cfg, sight, horde, seed),
                RoadKind.Twins => new TwinsRoad(cfg, sight, horde, seed, Index(cfg.twins)),
                RoadKind.Pump => new PumpRoad(cfg, sight, horde, seed, Index(cfg.plug)),
                RoadKind.Choir => new ChoirRoad(cfg, sight, horde, seed, Index(cfg.singers)),
                RoadKind.Worm => new WormRoad(cfg, sight, horde, seed, Index(cfg.worm)),
                RoadKind.Belt => new BeltRoad(cfg, sight, horde, seed),
                RoadKind.Mirrors => new MirrorRoad(cfg, sight, horde, seed, Index(cfg.vain)),
                RoadKind.Plume => new PlumeRoad(cfg, sight, horde, seed, shut: done && !otherwise),
                _ => new PufferRoad(cfg, sight, horde, seed, Index(cfg.puffer), shots),
            };
            (sim.Done, sim.Otherwise) = (done, otherwise);
            return sim;
        }

        protected Vector3 Ground(Vector2 p) => Ground(new Vector3(p.x, 0f, p.y));

        protected Vector3 Ground(Vector3 p)
        {
            p.y = horde.Ground != null ? horde.Ground.Height(p) : 0f;
            return p;
        }

        protected void Play(SoundSet set, Vector3 at, float pitch = 1f) => Sounded?.Invoke(set, at, pitch);

        protected void Finish(bool otherwise = false)
        {
            if (Done) return;
            (Done, Otherwise) = (true, otherwise);
            Play(cfg.done, At + Vector3.up);
            WasDone?.Invoke();
        }

        /// <summary>A friend's had the better of it, where they are.</summary>
        public void DoneElsewhere(bool otherwise)
        {
            if (Done) return;
            bool on = Active;
            if (on) Leave();
            Finish(otherwise);
            if (on) Arrive();
        }

        /// <summary>One step. Returns the damage it did to the player, which is also in the horde's list of hits.</summary>
        public float Tick(in VaultStep s)
        {
            Warnings.Clear();
            Vector3 d = s.player.position - At;
            d.y = 0f;
            bool near = s.alive && d.magnitude < cfg.wakeRange + Reach;
            if (near)
            {
                awayFor = 0f;
                if (!Active) { Active = true; Arrive(); }
            }
            else if (Active && (awayFor += s.dt) > cfg.resetSeconds)
            {
                Active = false;
                Leave();
            }
            return Active ? Step(s) : 0f;
        }

        /// <summary>How far it stretches from its middle.</summary>
        protected virtual float Reach => 0f;
        protected virtual void Arrive() { }
        protected virtual void Leave() { }
        protected abstract float Step(in VaultStep s);

        protected static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }

    /// <summary>
    /// A bird between some mirrors, and as many reflections of it. They all go round, and they all dive at once, but
    /// only one of them has a shadow, and only that one hurts or can be hurt. A broken mirror is one reflection less.
    /// </summary>
    public sealed class MirrorRoad : RoadSim
    {
        public enum Phase { Circling, Rearing, Diving, Climbing, Gone }

        public sealed class Bird
        {
            public int id = -1, generation, slot;
            /// <summary>Its mirror, or -1: the real one.</summary>
            public int mirror = -1;
            public Vector3 at, facing = Vector3.forward, from;
            /// <summary>Seconds since something went through it.</summary>
            public float through = 10f;
            public bool Real => mirror < 0;
        }

        public sealed class Glass
        {
            public Vector3 at, middle, facing;
            public int hits;
            public float struck = 10f;
            public bool broken;
        }

        readonly int family;
        readonly List<int> slots = new();
        float length, turn;
        bool struck;

        public readonly List<Bird> Birds = new();
        public readonly List<Glass> Mirrors = new();
        public Phase Now { get; private set; } = Phase.Gone;
        public float Time { get; private set; }
        public float T => length > 0f ? Mathf.Clamp01(Time / length) : 0f;
        public Vector3 Target { get; private set; }
        public event Action<Glass> Cracked, Shattered;
        /// <summary>The real one's dead, here.</summary>
        public event Action<Vector3> Fell;

        public MirrorRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int vainFamily) : base(c, r, h, seed)
        {
            family = vainFamily;
            foreach (var m in c.mirrors)
            {
                Vector3 at = Ground(At + Side * m.x + Forward * m.y), to = At - at;
                to.y = 0f;
                Mirrors.Add(new Glass { at = at, middle = at + Vector3.up * c.mirrorHigh, facing = to.sqrMagnitude > 0.01f ? to.normalized : Forward });
            }
        }

        bool Alive(Bird b) => b.id >= 0 && horde.IsAlive(b.id) && horde.Generation[b.id] == b.generation;

        protected override void Arrive()
        {
            if (Done || family < 0) { Now = Phase.Gone; return; }
            Clear();
            foreach (var m in Mirrors) (m.broken, m.hits, m.struck) = (false, 0, 10f);
            for (int i = -1; i < Mirrors.Count; i++)
            {
                var b = new Bird { mirror = i, slot = i + 1 };
                b.at = Spot(b.slot);
                b.id = horde.SpawnDriven(family, b.at, cfg.vainScale, cfg.vainHealth);
                if (b.id < 0) continue;
                b.generation = horde.Generation[b.id];
                horde.Softness[b.id] = b.Real ? 1f : 0f;
                Birds.Add(b);
            }
            Shuffle();
            Go(Phase.Circling, Between(cfg.vainCircles));
        }

        protected override void Leave() => Clear();

        void Clear()
        {
            foreach (var b in Birds) if (Alive(b)) horde.Remove(b.id);
            Birds.Clear();
        }

        float Between(Vector2 v) => Mathf.Lerp(v.x, v.y, (float)rng.NextDouble());

        void Go(Phase phase, float seconds)
        {
            (Now, Time, length, struck) = (phase, 0f, seconds, false);
            foreach (var b in Birds) b.from = b.at;
        }

        // Who's where on the circle next.
        void Shuffle()
        {
            slots.Clear();
            for (int i = 0; i < Birds.Count; i++) slots.Add(i);
            foreach (var b in Birds) { int k = rng.Next(slots.Count); b.slot = slots[k]; slots.RemoveAt(k); }
        }

        Vector3 Spot(int slot)
        {
            float a = (turn + slot * 360f / Mathf.Max(1, Birds.Count)) * Mathf.Deg2Rad;
            Vector3 p = At + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * cfg.vainRing;
            return Ground(p) + Vector3.up * (cfg.vainHigh + 0.35f * Mathf.Sin(turn * 0.09f + slot * 2f));
        }

        // Down through the target and up the other side.
        Vector3 Swoop(Bird b, float t)
        {
            Vector3 low = Target + Vector3.up * 0.75f, over = low - b.from;
            over.y = 0f;
            Vector3 far = low + over.normalized * Mathf.Max(4f, over.magnitude * 0.9f);
            far.y = Ground(far).y + cfg.vainHigh * 0.8f;
            Vector3 bend = low * 2f - (b.from + far) * 0.5f;
            return Vector3.Lerp(Vector3.Lerp(b.from, bend, t), Vector3.Lerp(bend, far, t), t);
        }

        protected override float Step(in VaultStep s)
        {
            foreach (var m in Mirrors)
            {
                m.struck += s.dt;
                if (m.broken || m.struck < 0.1f || !s.strikes.Touched(m.middle, cfg.mirrorRadius, out _)) continue;
                m.struck = 0f;
                m.hits++;
                if (m.hits < cfg.mirrorHits) { Play(cfg.mirrorTinks, m.middle, 1f + 0.1f * m.hits); Cracked?.Invoke(m); continue; }
                m.broken = true;
                Play(cfg.mirrorBreaks, m.middle);
                Shattered?.Invoke(m);
                int which = Mirrors.IndexOf(m);
                foreach (var b in Birds) if (b.mirror == which && Alive(b)) horde.Remove(b.id);
                Birds.RemoveAll(b => b.mirror == which);
            }
            if (Now == Phase.Gone) return 0f;

            var real = Birds.Find(b => b.Real);
            if (real == null || !Alive(real))
            {
                Vector3 at = real != null ? real.at : At;
                Clear();
                Now = Phase.Gone;
                Play(cfg.vainCalls, at, 0.6f);
                Fell?.Invoke(at);
                Finish();
                return 0f;
            }

            Time += s.dt;
            float hurt = 0f;
            if (Now is Phase.Circling or Phase.Climbing) turn += cfg.vainTurns * s.dt;
            foreach (var b in Birds)
            {
                Vector3 was = b.at;
                switch (Now)
                {
                    case Phase.Circling: b.at = Spot(b.slot); break;
                    case Phase.Climbing: b.at = Vector3.Lerp(b.from, Spot(b.slot), Mathf.SmoothStep(0f, 1f, T)); break;
                    case Phase.Rearing: b.at = b.from + Vector3.up * (0.7f * Mathf.Sin(T * Mathf.PI * 0.5f)); break;
                    case Phase.Diving: b.at = Swoop(b, T); break;
                }
                Vector3 way = Now == Phase.Rearing ? s.player.position - b.at : b.at - was;
                way.y = 0f;
                if (way.sqrMagnitude > 1e-6f) b.facing = Vector3.RotateTowards(b.facing, way.normalized, 9f * s.dt, 0f).normalized;
                b.through += s.dt;
                if (!Alive(b)) continue;
                horde.Place(b.id, b.at, b.facing);
                horde.Awake[b.id] = true;
                if (b.Real || horde.HitFlash[b.id] < 0.9f) continue;
                horde.HitFlash[b.id] = 0f;
                b.through = 0f;
                Play(cfg.mirrorTinks, b.at, 1.5f);
            }

            switch (Now)
            {
                case Phase.Circling:
                    if (T >= 1f && s.alive && !horde.Peaceful && Flat(s.player.position, At) < cfg.vainMinds) { Target = s.player.position; Play(cfg.vainCalls, real.at); Go(Phase.Rearing, cfg.vainRears); }
                    break;
                case Phase.Rearing:
                    if (T < cfg.vainFollows) Target = Ground(s.player.position);
                    Warnings.Add(new GroundWarning { at = Target, radius = cfg.vainReach + 0.5f, t = T });
                    if (T >= 1f) { Play(cfg.vainSwoops, Target); Go(Phase.Diving, cfg.vainDives); }
                    break;
                case Phase.Diving:
                    if (T < 0.5f) Warnings.Add(new GroundWarning { at = Target, radius = cfg.vainReach + 0.5f, t = 1f });
                    // There's nothing to the others. Out of the ring is out of it.
                    if (!struck && s.alive && Flat(Target, s.player.position) < cfg.vainReach + 0.5f && (real.at - (s.player.position + Vector3.up * 0.8f)).magnitude < cfg.vainReach)
                    {
                        struck = true;
                        hurt = horde.HurtPlayer(real.id, real.at, cfg.vainHurts, blast: false);
                    }
                    if (T >= 1f) { Go(Phase.Climbing, cfg.vainClimbs); Shuffle(); }
                    break;
                case Phase.Climbing:
                    if (T >= 1f) Go(Phase.Circling, Between(cfg.vainCircles));
                    break;
            }
            return hurt;
        }
    }

    /// <summary>
    /// A grate at each end of a gully full of spores, blowing hard enough to throw anybody over the lot. Shut them and the
    /// spores settle, but then it's a walk.
    /// </summary>
    public sealed class PlumeRoad : RoadSim
    {
        readonly Vector3[] grates = new Vector3[2];
        float again, breath;

        public bool Open { get; private set; }
        /// <summary>Seconds since the lever was last pulled, and since each grate threw somebody.</summary>
        public float SinceTurned { get; private set; } = 100f;
        public readonly float[] Blown = { 100f, 100f };
        public Vector3 Grate(int i) => grates[i];
        public Vector3 Lever { get; }
        /// <summary>From the first grate to the second.</summary>
        public Vector3 Way { get; }
        public float Length { get; }
        /// <summary>They're breathing it in.</summary>
        public bool Choking { get; private set; }
        public float Gravity { get; set; } = 32f;
        public event Action<Vector3, float> Flung;
        public event Action Turned;

        protected override float Reach => Length * 0.5f;

        public PlumeRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, bool shut) : base(c, r, h, seed)
        {
            Open = !shut;
            for (int i = 0; i < 2; i++) grates[i] = i < r.path.Count ? Ground(r.path[i]) : At;
            Vector3 way = grates[1] - grates[0];
            way.y = 0f;
            Length = way.magnitude;
            Way = Length > 0.1f ? way / Length : Forward;
            Vector3 across = Vector3.Cross(Vector3.up, Way);
            Lever = Ground(grates[0] + across * c.leverAt.x - Way * c.leverAt.y);
        }

        /// <summary>As it was left.</summary>
        public void Set(bool open) => Open = open;

        /// <summary>A friend's pulled the lever.</summary>
        public void Hear(bool open)
        {
            Open = open;
            SinceTurned = 0f;
            Play(cfg.plumeCloses, Lever, Open ? 1.2f : 0.9f);
        }

        public void Pull()
        {
            Open = !Open;
            SinceTurned = 0f;
            Play(cfg.plumeCloses, Lever, Open ? 1.2f : 0.9f);
            Turned?.Invoke();
            if (!Open) Finish();
        }

        /// <summary>Is this in among the spores?</summary>
        public bool Among(Vector3 p)
        {
            Vector3 to = p - grates[0];
            float along = Vector3.Dot(to, Way), aside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, Way)));
            return Open && along > cfg.sporeShort && along < Length - cfg.sporeShort && aside < cfg.sporeWide && p.y - Ground(p).y < cfg.sporeTall;
        }

        protected override float Step(in VaultStep s)
        {
            SinceTurned += s.dt;
            again -= s.dt;
            for (int i = 0; i < 2; i++)
            {
                Blown[i] += s.dt;
                float high = s.player.position.y - grates[i].y;
                if (!Open || !s.alive || again > 0f || high < -0.8f || high > 1.2f || Flat(s.player.position, grates[i]) > cfg.plumeRadius) continue;
                Vector3 to = Ground(grates[1 - i] + Way * (i == 0 ? cfg.plumePast : -cfg.plumePast)), from = s.player.position;
                float top = Mathf.Max(from.y, to.y) + cfg.plumeRise, up = Mathf.Sqrt(2f * Gravity * (top - from.y)), seconds = up / Gravity + Mathf.Sqrt(2f * (top - to.y) / Gravity);
                Vector3 flat = to - from;
                flat.y = 0f;
                again = seconds + 0.3f;
                Blown[i] = 0f;
                Play(cfg.plumeBlows, grates[i]);
                Flung?.Invoke(flat / seconds + Vector3.up * up, seconds);
                Finish(otherwise: true);
            }
            Choking = s.alive && Among(s.player.position);
            breath = Choking ? breath + s.dt : 0f;
            if (breath < cfg.sporeEvery) return 0f;
            breath -= cfg.sporeEvery;
            Play(cfg.sporeCough, s.player.position + Vector3.up);
            return horde.HurtPlayer(-1, s.player.position - Way, cfg.sporeHurts, blast: false);
        }
    }

    /// <summary>
    /// Eggs going by on a belt, each stamped on the way to somewhere they're wanted. The latch that holds the belt is behind
    /// the stamp, so there's only a shot at it while the stamp's up.
    /// </summary>
    public sealed class BeltRoad : RoadSim
    {
        /// <summary>0 to 1 from one stamp to the next: it lands at 0.</summary>
        public float Beat { get; private set; }
        public bool Up => Beat >= cfg.stampUp.x && Beat <= cfg.stampUp.y;
        /// <summary>How far the belt's gone, metres, and seconds since the latch did.</summary>
        public float Travelled { get; private set; }
        public float SinceBroken { get; private set; } = 100f;
        public Vector3 Latch { get; }
        public Vector3 Basket { get; }
        /// <summary>Somebody's had the eggs home.</summary>
        public bool Emptied { get; set; }
        /// <summary>A shot met the stamp instead.</summary>
        public event Action<Vector3> Clanged;
        public event Action Stamped, Broke;

        public BeltRoad(RoadConfig c, RoadDef r, HordeSim h, int seed) : base(c, r, h, seed)
        {
            Latch = At + Side * c.latchAt.x + Vector3.up * c.latchAt.y + Forward * c.latchAt.z;
            Basket = Ground(At + Side * c.basketAt.x + Forward * c.basketAt.y);
        }

        protected override float Step(in VaultStep s)
        {
            SinceBroken += s.dt;
            if (Done) return 0f;
            Beat += s.dt / cfg.stampSeconds;
            Travelled += cfg.beltPace * s.dt;
            if (Beat >= 1f)
            {
                Beat -= 1f;
                Play(cfg.stampLands, At + Vector3.up * cfg.beltHeight, 0.92f + 0.16f * (float)rng.NextDouble());
                Stamped?.Invoke();
            }
            if (!s.strikes.Touched(Latch, cfg.latchRadius, out _)) return 0f;
            if (!Up)
            {
                Play(cfg.stampClangs, Latch);
                Clanged?.Invoke(Latch);
                return 0f;
            }
            SinceBroken = 0f;
            Play(cfg.latchGoes, Latch);
            Broke?.Invoke();
            Finish();
            return 0f;
        }
    }

    /// <summary>A bell off its post, with frogs sat round it. Anything that strikes it rings it, and whatever hears it stands there with its ears ringing.</summary>
    public sealed class BellRoad : RoadSim
    {
        readonly int family;
        readonly List<int> heard = new();
        readonly List<(int id, int generation)> guards = new();

        /// <summary>Seconds since it last rang.</summary>
        public float SinceRung { get; private set; } = 100f;
        public Vector3 Way { get; private set; } = Vector3.forward;
        public Vector3 Middle => At + Vector3.up * (cfg.bellRadius * 0.8f);
        /// <summary>It rang, and stunned this many.</summary>
        public event Action<int> Rang;

        public BellRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int guardFamily) : base(c, r, h, seed) => family = guardFamily;

        protected override void Arrive()
        {
            guards.RemoveAll(g => !horde.IsAlive(g.id) || horde.Generation[g.id] != g.generation);
            for (int i = guards.Count; family >= 0 && i < cfg.bellGuardCount; i++)
            {
                float a = i * Mathf.PI * 2f / cfg.bellGuardCount + 0.6f;
                Vector3 at = Ground(At + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (cfg.bellRadius + 2.2f));
                int id = horde.Visiting ? -1 : horde.SpawnResident(family, at, At, 5f);   // the host's are here already
                if (id >= 0) guards.Add((id, horde.Generation[id]));
            }
        }

        protected override float Step(in VaultStep s)
        {
            SinceRung += s.dt;
            if (SinceRung < cfg.bellRests || !s.strikes.Touched(Middle, cfg.bellRadius, out var way)) return 0f;
            SinceRung = 0f;
            Way = Vector3.ProjectOnPlane(way, Vector3.up).sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(way, Vector3.up).normalized : Forward;
            Play(cfg.ring, Middle);
            horde.QueryRadius(At, cfg.bellReach, heard);
            int caught = 0;
            foreach (int id in heard)
            {
                if (horde.IsElder(id) || !horde.Hostile(id)) continue;
                horde.WakeUp(id);
                horde.Stun(id, cfg.bellStuns);
                caught++;
            }
            Rang?.Invoke(caught);
            if (caught >= cfg.bellCatch) Finish();
            return 0f;
        }
    }

    /// <summary>
    /// Bombs marching up and down a road nose to tail, under some pods. One going off sets off the next. Get too near
    /// before that and they all come for you at once.
    /// </summary>
    public sealed class ConvoyRoad : RoadSim
    {
        struct Marcher { public int id, generation; public Vector3 last; public bool marching; }

        public sealed class Pod
        {
            public Vector3 at, ground;
            /// <summary>Seconds into its fall, or below 0 while it hangs; 0 to 1, how far it's grown back.</summary>
            public float falling = -1f, grown = 1f;
        }

        readonly int family;
        readonly List<Vector3> way = new();
        readonly List<float> along = new();
        readonly List<Marcher> line = new();
        readonly List<(Vector3 at, float left)> fuses = new();
        float gone, firstAt = -100f, clock;
        int together;

        public readonly List<Pod> Pods = new();
        public float Length => along.Count > 0 ? along[^1] : 0f;
        public int Marching { get; private set; }
        /// <summary>One went off here, or a pod burst.</summary>
        public event Action<Vector3, float> Burst;
        /// <summary>They've seen somebody.</summary>
        public event Action Broke;

        protected override float Reach => Length * 0.5f;

        public ConvoyRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int marcherFamily) : base(c, r, h, seed)
        {
            family = marcherFamily;
            foreach (var p in r.path)
            {
                Vector3 at = Ground(p);
                along.Add(way.Count > 0 ? along[^1] + Flat(way[^1], at) : 0f);
                way.Add(at);
            }
            for (int i = 0; i < c.pods && Length > 1f; i++)
            {
                Vector3 g = On(Length * (i + 1f) / (c.pods + 1f), out _);
                Pods.Add(new Pod { ground = g, at = g + Vector3.up * c.podHeight });
            }
        }

        // A point on the way, and which way it runs there.
        Vector3 On(float d, out Vector3 facing)
        {
            int i = 1;
            while (i < way.Count - 1 && along[i] < d) i++;
            Vector3 a = way[i - 1], b = way[i];
            facing = Vector3.ProjectOnPlane(b - a, Vector3.up).normalized;
            return Ground(Vector3.Lerp(a, b, Mathf.InverseLerp(along[i - 1], along[i], d)));
        }

        // Up one side and back down the other.
        Vector3 Place(float d, out Vector3 facing)
        {
            float round = Mathf.Repeat(d, Length * 2f);
            bool back = round > Length;
            Vector3 at = On(back ? Length * 2f - round : round, out facing);
            if (back) facing = -facing;
            return Ground(at + Vector3.Cross(Vector3.up, facing) * cfg.marchSide);
        }

        protected override void Arrive()
        {
            foreach (var m in line) if (Mine(m)) return;   // some are still about
            line.Clear();
            together = 0;
            for (int i = 0; i < cfg.marcherCount && family >= 0 && Length > 1f; i++)
            {
                Vector3 at = Place(gone - i * cfg.marchGap, out var facing);
                int id = horde.SpawnLed(family, at);
                if (id < 0) return;
                horde.Lead(id, at, facing);
                line.Add(new Marcher { id = id, generation = horde.Generation[id], last = at, marching = true });
            }
        }

        // Nobody watching: the ones still in line go home.
        protected override void Leave()
        {
            foreach (var m in line) if (Mine(m) && m.marching) horde.Remove(m.id);
            line.Clear();
            fuses.Clear();
        }

        bool Mine(in Marcher m) => horde.IsAlive(m.id) && horde.Generation[m.id] == m.generation;

        protected override float Step(in VaultStep s)
        {
            float hurt = 0f;
            clock += s.dt;
            gone += cfg.marchPace * s.dt;
            bool seen = false;
            for (int i = 0; i < line.Count; i++)
            {
                var m = line[i];
                if (!m.marching) continue;
                if (!Mine(m)) { m.marching = false; line[i] = m; fuses.Add((m.last, cfg.marchFuse)); continue; }
                if (horde.Grabbed[m.id] || horde.Flying[m.id] || !horde.Led[m.id])   // something's carried it off
                {
                    horde.LetGo(m.id);
                    m.marching = false;
                    line[i] = m;
                    continue;
                }
                Vector3 at = Place(gone - i * cfg.marchGap, out var facing);
                horde.Lead(m.id, at, facing);
                m.last = at;
                line[i] = m;
                seen |= s.alive && !horde.Peaceful && Flat(at, s.player.position) < cfg.marchNotices && Mathf.Abs(at.y - s.player.position.y) < 5f;
            }
            if (seen)
            {
                for (int i = 0; i < line.Count; i++)
                {
                    var m = line[i];
                    if (m.marching && Mine(m)) horde.LetGo(m.id);
                    m.marching = false;
                    line[i] = m;
                }
                Broke?.Invoke();
            }
            Marching = 0;
            foreach (var m in line) if (m.marching) Marching++;

            foreach (var p in Pods)
            {
                if (p.falling >= 0f)
                {
                    p.falling += s.dt;
                    if (p.falling < cfg.podFall) continue;
                    p.falling = -1f;
                    p.grown = 0f;
                    hurt += Boom(p.ground, cfg.podBlast, s.player);
                    continue;
                }
                p.grown = Mathf.Min(1f, p.grown + s.dt / Mathf.Max(0.1f, cfg.podGrows));
                if (p.grown < 1f || !s.strikes.Touched(p.at, cfg.podRadius, out _)) continue;
                p.falling = 0f;
                Play(cfg.podDrop, p.at);
            }

            for (int i = fuses.Count - 1; i >= 0; i--)
            {
                var f = fuses[i];
                f.left -= s.dt;
                fuses[i] = f;
                if (f.left > 0f) continue;
                fuses.RemoveAt(i);
                if (clock - firstAt > cfg.marchWithin) { firstAt = clock; together = 0; }
                together++;
                hurt += Boom(f.at, cfg.marchBlast, s.player);
                if (together >= cfg.marchTogether) Finish();
            }
            return hurt;
        }

        float Boom(Vector3 at, float radius, in PlayerTarget player)
        {
            float hurts = horde.Explode(at, radius, cfg.marchDamage, cfg.marchHurts, byPlayer: true, player);
            Burst?.Invoke(at, radius);
            return hurts > 0f ? horde.HurtPlayer(-1, at, hurts, blast: true) : 0f;
        }
    }

    /// <summary>A row of mushrooms with a lot of give in them. Each throws whoever lands on it at the next.</summary>
    public sealed class CapsRoad : RoadSim
    {
        // The first and last are only places to come down.
        readonly List<Vector3> stops = new();
        readonly List<int> found = new();
        float again;
        Vector3 lastAt, went;

        public int Count => Mathf.Max(0, stops.Count - 2);
        public Vector3 Cap(int i) => stops[i + 1];
        /// <summary>Seconds since each was last landed on.</summary>
        public readonly List<float> Sprung = new();
        /// <summary>The player's thrown: how fast, and for how long.</summary>
        public event Action<Vector3, float> Flung;

        protected override float Reach => stops.Count > 1 ? Flat(stops[0], stops[^1]) * 0.5f : 0f;

        public CapsRoad(RoadConfig c, RoadDef r, HordeSim h, int seed) : base(c, r, h, seed)
        {
            foreach (var p in r.path) stops.Add(Ground(p));
            for (int i = 0; i < Count; i++) Sprung.Add(100f);
        }

        /// <summary>The throw that gets from here to there, over the top of both, and how long it takes.</summary>
        public Vector3 Throw(Vector3 from, Vector3 to, float gravity, out float seconds)
        {
            float top = Mathf.Max(from.y, to.y) + cfg.capRise, up = Mathf.Sqrt(2f * gravity * (top - from.y));
            seconds = up / gravity + Mathf.Sqrt(2f * (top - to.y) / gravity);
            Vector3 flat = to - from;
            flat.y = 0f;
            return flat / seconds + Vector3.up * up;
        }

        protected override float Step(in VaultStep s)
        {
            again -= s.dt;
            Vector3 moved = s.player.position - lastAt;
            lastAt = s.player.position;
            moved.y = 0f;
            if (moved.magnitude < 3f) went = Vector3.Lerp(went, moved / Mathf.Max(1e-4f, s.dt), 1f - Mathf.Exp(-12f * s.dt));
            for (int i = 0; i < Count; i++)
            {
                Sprung[i] += s.dt;
                Vector3 cap = Cap(i);
                float high = s.player.position.y - cap.y;
                if (s.alive && again <= 0f && Flat(s.player.position, cap) < cfg.capRadius && high > -0.8f && high < cfg.capHeight + 0.45f) Bounce(i, s.player.position);
                if (Sprung[i] < 0.5f) continue;
                horde.QueryRadius(cap, cfg.capRadius * 0.6f, found);
                foreach (int id in found)
                {
                    if (!horde.Awake[id] || !horde.Hostile(id) || horde.IsElder(id) || Mathf.Abs(horde.Position[id].y - cap.y) > cfg.capHeight + 1f) continue;
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    horde.Throw(id, new Vector3(Mathf.Cos(a) * 0.55f, 1f, Mathf.Sin(a) * 0.55f) * cfg.capThrows, cfg.capThrowDamage, 1.6f, Gravity);
                    Sprung[i] = 0f;
                    Play(cfg.bounce, cap, 1.25f);
                }
            }
            return 0f;
        }

        public float Gravity { get; set; } = 32f;

        void Bounce(int i, Vector3 from)
        {
            // On, whichever way they were heading.
            Vector3 on = stops[i + 2] - stops[i + 1], back = stops[i] - stops[i + 1];
            on.y = back.y = 0f;
            Vector3 heading = went.sqrMagnitude > 0.5f ? went.normalized : Vector3.zero;
            Vector3 to = stops[Vector3.Dot(heading, on.normalized) >= Vector3.Dot(heading, back.normalized) ? i + 2 : i];
            bool cap = to != stops[0] && to != stops[^1];
            if (cap) to += Vector3.up * cfg.capHeight;
            var speed = Throw(from, to, Gravity, out float seconds);
            again = 0.35f;
            Sprung[i] = 0f;
            Play(cfg.bounce, stops[i + 1]);
            Flung?.Invoke(speed, seconds);
            Finish();
        }
    }

    /// <summary>
    /// Two caches either side of the road, and neither is a cache. Hit one and it spits; it can only spit straight
    /// ahead, which is at the other one, and that one takes it personally.
    /// </summary>
    public sealed class TwinsRoad : RoadSim
    {
        public sealed class Twin
        {
            public int id = -1, generation;
            public Vector3 at, facing;
            public float health, windup = -1f, whole, shocked = 10f, spat = 10f;
            public int taken;
            /// <summary>0 to 1 through working one up, or 0.</summary>
            public float Winding => windup >= 0f && whole > 0f ? 1f - Mathf.Clamp01(windup / whole) : 0f;
        }

        readonly int family;
        public readonly Twin[] Pair = { new(), new() };
        /// <summary>The spit in the air.</summary>
        public bool Flying { get; private set; }
        public Vector3 Spit { get; private set; }
        Vector3 speed;
        int by;
        float wait;
        bool stung;

        /// <summary>One of them spat, or was hit by the other's.</summary>
        public event Action<int> Spat, Splashed;
        /// <summary>One of them has had enough: which.</summary>
        public event Action<int> Burst;

        public TwinsRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int twinFamily) : base(c, r, h, seed)
        {
            family = twinFamily;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Pair[i].at = Ground(At + Side * (side * c.twinGap * 0.5f));
                Pair[i].facing = -Side * side;
            }
        }

        public bool Alive(int i) => Pair[i].id >= 0 && horde.IsAlive(Pair[i].id) && horde.Generation[Pair[i].id] == Pair[i].generation;
        /// <summary>They've started on each other.</summary>
        public bool Angry => wait < 1f;

        protected override void Arrive()
        {
            if (Done) return;   // one's gone, and the other isn't talking about it
            foreach (var t in Pair)
            {
                if (t.id >= 0 && horde.IsAlive(t.id) && horde.Generation[t.id] == t.generation) continue;
                t.id = family >= 0 ? horde.SpawnDriven(family, t.at, cfg.twinScale, cfg.twinHealth) : -1;
                if (t.id < 0) continue;
                t.generation = horde.Generation[t.id];
                t.health = cfg.twinHealth;
                t.taken = 0;
            }
            wait = 1f;
        }

        protected override void Leave()
        {
            for (int i = 0; i < 2; i++) if (Alive(i)) horde.Remove(Pair[i].id);
            Flying = false;
        }

        protected override float Step(in VaultStep s)
        {
            float hurt = 0f;
            for (int i = 0; i < 2; i++)
            {
                var t = Pair[i];
                t.shocked += s.dt;
                t.spat += s.dt;
                if (!Alive(i)) { t.windup = -1f; wait = 1f; continue; }
                horde.Place(t.id, t.at, t.facing);
                horde.Awake[t.id] = Angry;
                horde.Softness[t.id] = (t.windup >= 0f || t.spat < 0.5f ? 1f : cfg.twinShut) / Mathf.Max(0.05f, cfg.twins.damageTakenMultiplier);
                // Being shot at is all it takes to start it off.
                if (horde.Health[t.id] < t.health - 0.01f && t.windup < 0f && !Flying && !Angry) { wait = 0f; Work(i); }
                t.health = horde.Health[t.id];
                if (t.windup < 0f) continue;
                Warnings.Add(new GroundWarning { at = t.at, along = t.facing, radius = cfg.twinSpitRadius + 0.35f, length = cfg.twinGap, t = t.Winding });
                if ((t.windup -= s.dt) > 0f) continue;
                t.windup = -1f;
                t.spat = 0f;
                Flying = true;
                stung = false;
                by = i;
                Spit = t.at + t.facing * (horde.Radius(t.id) * 0.8f) + Vector3.up * (horde.Radius(t.id) * 0.75f);
                Vector3 to = Pair[1 - i].at + Vector3.up * (cfg.twins.radius * cfg.twinScale * 0.75f);
                speed = (to - Spit).normalized * cfg.twinSpitSpeed;
                Play(cfg.spit, Spit, 1f + 0.06f * (Pair[0].taken + Pair[1].taken));
                Spat?.Invoke(i);
            }
            if (!Flying) return hurt;

            Spit += speed * s.dt;
            Vector3 off = s.player.position + Vector3.up * 0.9f - Spit;
            if (!stung && s.alive && new Vector2(off.x, off.z).magnitude < cfg.twinSpitRadius + s.player.radius && Mathf.Abs(off.y) < 1.7f)
            {
                stung = true;
                hurt += horde.HurtPlayer(-1, Spit - speed.normalized, cfg.twinSpitHurts, blast: true);
                Play(cfg.spitHit, Spit);
            }
            var other = Pair[1 - by];
            if (Vector3.Dot(other.at - Spit, speed) > 0f && Flat(other.at, Spit) > cfg.twins.radius * cfg.twinScale * 0.5f) return hurt;
            Flying = false;
            if (!Alive(1 - by)) { wait = 1f; return hurt; }   // spat where somebody used to be
            other.shocked = 0f;
            other.taken++;
            Play(cfg.spitHit, Spit);
            Splashed?.Invoke(1 - by);
            if (other.taken >= cfg.twinTakes)
            {
                Burst?.Invoke(1 - by);
                horde.Kill(other.id, byPlayer: true);
                wait = 1f;
                Finish();
                return hurt;
            }
            Work(1 - by);
            return hurt;
        }

        void Work(int i)
        {
            var t = Pair[i];
            t.whole = Mathf.Max(cfg.twinShortest, cfg.twinWindup * Mathf.Pow(cfg.twinQuicker, Pair[0].taken + Pair[1].taken));
            t.windup = t.whole;
        }
    }

    /// <summary>
    /// A worm under a stretch of loose sand. He feels feet: anyone on the sand is followed, faster than they can walk
    /// and slower than they can run, and he can't feel them on the old paving. There's a cart buried here, and he'll
    /// come up through anything.
    /// </summary>
    public sealed class WormRoad : RoadSim
    {
        public enum Phase { Roaming, Hunting, Rising, Up, Sinking, Gone }

        readonly int family;
        int id = -1, generation;
        float length, wander;
        Vector3 roamTo;

        public Phase Now { get; private set; } = Phase.Roaming;
        public float Time { get; private set; }
        public float T => length > 0f ? Mathf.Clamp01(Time / length) : 0f;
        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; }
        public Vector3 Cart { get; }
        public readonly List<Vector3> Slabs = new();
        public bool Buried => Now is Phase.Roaming or Phase.Hunting or Phase.Rising;
        public bool Alive => id >= 0 && horde.IsAlive(id) && horde.Generation[id] == generation;
        public float HitFlash => Alive ? horde.HitFlash[id] : 0f;
        public event Action<Vector3> Erupted;
        public event Action CartBurst;
        public event Action<Vector3> Fell;

        protected override float Reach => cfg.wormSand.x;

        public WormRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int wormFamily) : base(c, r, h, seed)
        {
            family = wormFamily;
            Cart = Place(c.cartAt);
            foreach (var s in c.slabs) Slabs.Add(Place(s));
            Position = roamTo = Ground(At + Forward * (c.wormSand.x * 0.5f));
            Facing = Forward;
        }

        Vector3 Place(Vector2 p) => Ground(At + Side * p.x + Forward * p.y);

        // Loose sand, and not a slab.
        public bool Feels(Vector3 p)
        {
            Vector3 d = p - At;
            float along = Vector3.Dot(d, Forward) / cfg.wormSand.x, across = Vector3.Dot(d, Side) / cfg.wormSand.y;
            if (along * along + across * across > 1f || p.y - Ground(p).y > 0.7f) return false;
            foreach (var s in Slabs) if (Mathf.Abs(Vector3.Dot(p - s, Side)) < cfg.slabSize * 0.5f + 0.2f && Mathf.Abs(Vector3.Dot(p - s, Forward)) < cfg.slabSize * 0.5f + 0.2f) return false;
            return true;
        }

        protected override void Arrive()
        {
            if (Done || family < 0) { Now = Phase.Gone; return; }
            if (!Alive)
            {
                id = horde.SpawnDriven(family, Position, cfg.wormScale, cfg.wormHealth);
                generation = id >= 0 ? horde.Generation[id] : 0;
            }
            Go(Phase.Roaming, 0f);
        }

        protected override void Leave()
        {
            if (Alive) horde.Remove(id);
        }

        void Go(Phase phase, float seconds) => (Now, Time, length) = (phase, 0f, seconds);

        protected override float Step(in VaultStep s)
        {
            if (Now == Phase.Gone) return 0f;
            float hurt = 0f;
            if (!Alive)
            {
                // Dead, he comes apart all over it.
                Fell?.Invoke(Position);
                CartBurst?.Invoke();
                Go(Phase.Gone, 0f);
                Finish(otherwise: true);
                return 0f;
            }
            Time += s.dt;
            bool feels = s.alive && !horde.Peaceful && Feels(s.player.position);
            switch (Now)
            {
                case Phase.Roaming:
                    if (feels && Time > cfg.wormRests) { Go(Phase.Hunting, 0f); Play(cfg.wormRumble, Position); break; }
                    if ((wander -= s.dt) <= 0f || Flat(Position, roamTo) < 1f)
                    {
                        wander = 5f;
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                        roamTo = Place(new Vector2(Mathf.Cos(a) * cfg.wormSand.y * 0.8f, Mathf.Sin(a) * cfg.wormSand.x * 0.8f));
                    }
                    Dig(roamTo, cfg.wormSpeed * 0.45f, s.dt);
                    break;
                case Phase.Hunting:
                    if (!feels) { Go(Phase.Roaming, 0f); break; }
                    Dig(s.player.position, cfg.wormSpeed, s.dt);
                    if (Flat(Position, s.player.position) < cfg.wormFar) { Go(Phase.Rising, cfg.wormWindup); Play(cfg.wormRumble, Position, 1.5f); }
                    break;
                case Phase.Rising:
                    if (T < cfg.wormFollows && feels) Dig(s.player.position, cfg.wormSpeed, s.dt);
                    Warnings.Add(new GroundWarning { at = Position, radius = cfg.wormRadius, t = T });
                    if (T < 1f) break;
                    hurt += horde.SlamAt(Position, cfg.wormRadius, cfg.wormHurts, s.player);
                    Play(cfg.wormErupt, Position);
                    Erupted?.Invoke(Position);
                    Go(Phase.Up, cfg.wormUp);
                    if (Flat(Position, Cart) < cfg.cartReach)
                    {
                        // Up through the cart, and off with what's left of it on his head.
                        CartBurst?.Invoke();
                        Finish();
                    }
                    break;
                case Phase.Up:
                    if (T >= 1f) Go(Phase.Sinking, 0.5f);
                    break;
                case Phase.Sinking:
                    if (T < 1f) break;
                    if (Done) { horde.Remove(id); Go(Phase.Gone, 0f); return hurt; }
                    Go(Phase.Roaming, 0f);
                    break;
            }
            horde.Place(id, Position, Facing);
            horde.Burrow[id] = Buried ? 1f : 0f;
            horde.Awake[id] = Now != Phase.Roaming;
            return hurt;
        }

        void Dig(Vector3 to, float speed, float dt)
        {
            Vector3 way = to - Position;
            way.y = 0f;
            if (way.magnitude < 0.05f) return;
            Facing = Vector3.RotateTowards(Facing, way.normalized, 7f * dt, 0f);
            Position = Ground(Vector3.MoveTowards(Position, new Vector3(to.x, Position.y, to.z), speed * dt));
        }
    }

    /// <summary>
    /// Six fat frogs either side of a road, singing in three parts. Every croak shakes its own lane across the road;
    /// cross all three in the rests, or in the air. Or make them stop.
    /// </summary>
    public sealed class ChoirRoad : RoadSim
    {
        public const int Lanes = 3;

        public sealed class Singer
        {
            public int id = -1, generation, lane;
            public Vector3 at, facing;
            /// <summary>Seconds since it last croaked.</summary>
            public float sang = 10f;
            public bool gone;
        }

        readonly int family;
        readonly bool[] crossed = new bool[Lanes];
        float clock;
        int beat = -1;
        float from;

        public readonly List<Singer> Singers = new();
        public Vector3 Lane(int i) => Ground(At + Forward * ((i - 1) * cfg.laneGap));
        /// <summary>0 to 1 through this beat.</summary>
        public float Beat01 => Mathf.Repeat(clock / Mathf.Max(0.1f, cfg.beatSeconds), 1f);
        /// <summary>A lane has just been shaken.</summary>
        public event Action<int> Croaked;
        /// <summary>One's been shot.</summary>
        public event Action<Vector3> Fell;
        public event Action Applauded;

        public ChoirRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int singerFamily) : base(c, r, h, seed)
        {
            family = singerFamily;
            for (int i = 0; i < Lanes; i++)
                foreach (float s in new[] { -1f, 1f })
                    Singers.Add(new Singer { lane = i, at = Ground(Lane(i) + Side * (s * (c.laneAcross * 0.5f + 1f))), facing = -Side * s });
        }

        public bool Alive(Singer s) => s.id >= 0 && horde.IsAlive(s.id) && horde.Generation[s.id] == s.generation;

        // Does this lane sing on this beat?
        bool Sings(int lane, int on)
        {
            if (lane >= cfg.parts.Count || cfg.parts[lane].Length == 0) return false;
            string part = cfg.parts[lane];
            if (part[on % part.Length] != 'x') return false;
            foreach (var s in Singers) if (s.lane == lane && !s.gone) return true;
            return false;
        }

        protected override void Arrive()
        {
            foreach (var s in Singers)
            {
                s.gone = Otherwise;
                if (s.gone || Alive(s)) continue;
                s.id = family >= 0 ? horde.SpawnDriven(family, s.at, cfg.singerScale, cfg.singerHealth) : -1;
                s.generation = s.id >= 0 ? horde.Generation[s.id] : 0;
            }
            Array.Clear(crossed, 0, Lanes);
            from = 0f;
        }

        protected override void Leave()
        {
            foreach (var s in Singers) if (Alive(s)) horde.Remove(s.id);
        }

        protected override float Step(in VaultStep s)
        {
            float hurt = 0f;
            int left = 0;
            foreach (var one in Singers)
            {
                one.sang += s.dt;
                if (one.gone) continue;
                if (!Alive(one)) { one.gone = true; Fell?.Invoke(one.at); continue; }
                horde.Place(one.id, one.at, one.facing);
                horde.Awake[one.id] = false;   // they're busy
                left++;
            }
            if (left == 0) { if (!Otherwise) Finish(otherwise: true); return 0f; }

            clock += s.dt;
            int now = Mathf.FloorToInt(clock / Mathf.Max(0.1f, cfg.beatSeconds));
            float t = Beat01, half = cfg.laneAcross * 0.5f;
            Vector3 p = s.player.position - At;
            float along = Vector3.Dot(p, Forward), across = Vector3.Dot(p, Side);
            for (int i = 0; i < Lanes; i++)
            {
                // Marked through the beat before it comes.
                if (!Done && Sings(i, now + 1)) Warnings.Add(new GroundWarning { at = Lane(i) - Side * half, along = Side, radius = cfg.laneWide * 0.5f, length = cfg.laneAcross, t = t });
                if (now == beat || !Sings(i, now)) continue;
                foreach (var one in Singers) if (one.lane == i) one.sang = 0f;
                Play(cfg.croak, Lane(i), i < cfg.pitches.Count ? cfg.pitches[i] : 1f);
                Croaked?.Invoke(i);
                bool inIt = Mathf.Abs(along - (i - 1) * cfg.laneGap) < cfg.laneWide * 0.5f && Mathf.Abs(across) < half;
                if (Done || !s.alive || !inIt || s.player.position.y - Ground(s.player.position).y > cfg.croakClears) continue;
                // Thrown back the way they came.
                float back = from != 0f ? from : along >= 0f ? 1f : -1f;
                hurt += horde.HurtPlayer(-1, s.player.position - Forward * back, cfg.croakHurts, blast: true);
            }
            beat = now;
            if (Done || !s.alive) return hurt;

            // In at one end, through every lane, and out at the other.
            float end = cfg.laneGap + cfg.laneWide * 0.5f + 0.5f;
            if (Mathf.Abs(across) > half + 2f) { Array.Clear(crossed, 0, Lanes); from = 0f; return hurt; }
            for (int i = 0; i < Lanes; i++) if (Mathf.Abs(along - (i - 1) * cfg.laneGap) < cfg.laneWide * 0.5f) crossed[i] = true;
            if (Mathf.Abs(along) <= end) return hurt;
            float side = Mathf.Sign(along);
            if (from != 0f && side != from && crossed[0] && crossed[1] && crossed[2])
            {
                Play(cfg.applause, At);
                Applauded?.Invoke();
                Finish();
            }
            else if (from != side) Array.Clear(crossed, 0, Lanes);
            from = side;
            return hurt;
        }
    }

    /// <summary>
    /// A crab with a manhole cover, stood in front of a pump. Four ways past the cover: something of Pip's can pull it
    /// off him, a blast goes round it, he can't turn as fast as you can run, and he'll ram anything, walls included.
    /// </summary>
    public sealed class PumpRoad : RoadSim
    {
        public enum Phase { Guarding, Bashing, Aiming, Ramming, Dazed, Gone }

        readonly int family;
        int id = -1, generation;
        float length, bashIn, ramIn, ran;
        bool struck;

        public Phase Now { get; private set; } = Phase.Guarding;
        public float Time { get; private set; }
        public float T => length > 0f ? Mathf.Clamp01(Time / length) : 0f;
        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; }
        public bool Shielded { get; private set; } = true;
        public bool Alive => id >= 0 && horde.IsAlive(id) && horde.Generation[id] == generation;
        public float Health01 => Alive ? Mathf.Clamp01(horde.Health[id] / cfg.plugHealth) : 0f;
        public float HitFlash => Alive ? horde.HitFlash[id] : 0f;
        public float Radius => cfg.plug.radius * cfg.plugScale;
        public bool Awake { get; private set; }
        /// <summary>The pump's running.</summary>
        public bool Running => Done;
        public Vector3 Pump { get; }

        /// <summary>His shield's gone: from here, and towards whoever pulled it.</summary>
        public event Action<Vector3, Vector3> Disarmed;
        public event Action<Vector3> Crashed, Bashed;
        public event Action Fell;

        public PumpRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int plugFamily) : base(c, r, h, seed)
        {
            family = plugFamily;
            Pump = Ground(At + Side * c.pumpAt.x + Forward * c.pumpAt.y);
            (Position, Facing) = (At, Forward);
        }

        protected override void Arrive()
        {
            if (Done || family < 0) { Now = Phase.Gone; return; }
            if (!Alive)
            {
                id = horde.SpawnDriven(family, At, cfg.plugScale, cfg.plugHealth);
                generation = id >= 0 ? horde.Generation[id] : 0;
            }
            else horde.Health[id] = cfg.plugHealth;
            (Position, Facing, Shielded, Awake, bashIn, ramIn) = (At, Forward, true, false, 0f, 1f);
            Go(Phase.Guarding, 0f);
        }

        protected override void Leave()
        {
            if (Alive) horde.Remove(id);
        }

        void Go(Phase phase, float seconds) => (Now, Time, length, struck) = (phase, 0f, seconds, false);

        bool Covered(Vector3 player)
        {
            Vector3 to = player - Position;
            to.y = 0f;
            return Shielded && Now != Phase.Dazed && Vector3.Angle(Facing, to) < cfg.plugCovers;
        }

        /// <summary>Somebody with the right part, near enough and in front of him, could have it off him.</summary>
        public bool CanPull(Vector3 player) => Alive && Shielded && Awake && Flat(player, Position) < cfg.pullReach;

        public void Pull(Vector3 player)
        {
            if (!CanPull(player)) return;
            Shielded = false;
            Play(cfg.pull, Position);
            Disarmed?.Invoke(Position + Facing * Radius + Vector3.up * Radius, player);
            Go(Phase.Dazed, cfg.ramDazed * 0.6f);
        }

        protected override float Step(in VaultStep s)
        {
            if (Now == Phase.Gone) return 0f;
            if (!Alive)
            {
                Go(Phase.Gone, 0f);
                Fell?.Invoke();
                Play(cfg.gush, Pump);
                Finish();
                return 0f;
            }
            float dt = s.dt, hurt = 0f;
            Time += dt; bashIn -= dt; ramIn -= dt;
            Vector3 to = s.player.position - Position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 toward = dist > 0.01f ? to / dist : Facing;
            if (!Awake) Awake = s.alive && !horde.Peaceful && (dist < cfg.plugSees || horde.Health[id] < cfg.plugHealth - 0.01f);
            else if (!s.alive || Flat(s.player.position, At) > cfg.plugLeaves) Awake = false;

            float soft = Now == Phase.Dazed ? cfg.plugDazed : !Shielded ? cfg.plugBare : Covered(s.player.position) ? cfg.plugShield : cfg.plugBack;
            horde.Softness[id] = soft / Mathf.Max(0.05f, cfg.plug.damageTakenMultiplier);
            horde.BlastShare[id] = Mathf.Max(1f, cfg.plugBlasts / Mathf.Max(0.01f, soft));   // round the shield

            switch (Now)
            {
                case Phase.Guarding:
                {
                    if (!Awake)
                    {
                        // Back to his post, and he gets his breath back.
                        Vector3 home = At - Position;
                        home.y = 0f;
                        if (home.magnitude > 0.3f) { Turn(home.normalized, dt, 1.5f); Walk(home.normalized * cfg.plugWalks, dt); }
                        else Turn(Forward, dt, 1f);
                        horde.Health[id] = Mathf.Min(cfg.plugHealth, horde.Health[id] + cfg.plugHealth * 0.1f * dt);
                        break;
                    }
                    Turn(toward, dt, Shielded ? 1f : 1.8f);
                    // Stays between them and the pump. Without the shield he just comes for them.
                    Vector3 post = Shielded ? Vector3.ClampMagnitude(s.player.position - At, 5f) + At - Position : to;
                    post.y = 0f;
                    if (post.magnitude > 0.6f && (Shielded || dist > cfg.bashReach * 0.7f)) Walk(post.normalized * (cfg.plugWalks * (Shielded ? 1f : 1.9f)), dt);
                    if (Vector3.Angle(Facing, toward) > 30f) break;
                    if (dist < cfg.bashReach && bashIn <= 0f) { Go(Phase.Bashing, cfg.bashWindup); break; }
                    if (Shielded && dist > cfg.ramFrom && ramIn <= 0f) { Go(Phase.Aiming, cfg.ramWindup); Play(cfg.clang, Position, 0.7f); }
                    break;
                }
                case Phase.Bashing:
                {
                    Vector3 at = Ground(Position + Facing * cfg.bashAhead);
                    Warnings.Add(new GroundWarning { at = at, radius = cfg.bashRadius, t = T });
                    if (T < 1f) break;
                    hurt += horde.SlamAt(at, cfg.bashRadius, cfg.bashDamage, s.player);
                    Play(cfg.bash, at);
                    Bashed?.Invoke(at);
                    bashIn = cfg.bashRests * (Shielded ? 1f : 0.7f);
                    Go(Phase.Guarding, 0f);
                    break;
                }
                case Phase.Aiming:
                    if (T < 0.75f) Turn(toward, dt, 1.6f);
                    Warnings.Add(new GroundWarning { at = Position, along = Facing, radius = cfg.ramWidth * 0.5f, length = Run(), t = T });
                    if (T < 1f) break;
                    ran = 0f;
                    Go(Phase.Ramming, 0f);
                    Play(cfg.ram, Position);
                    break;
                case Phase.Ramming:
                {
                    float go = cfg.ramSpeed * Mathf.Clamp01(0.4f + Time * 4f) * dt;
                    ran += go;
                    ramIn = cfg.ramRests;
                    Vector3 nose = Position + Facing * (go + Radius * 0.7f);
                    if (!Clear(nose))
                    {
                        Play(cfg.crash, nose);
                        Crashed?.Invoke(nose);
                        Go(Phase.Dazed, cfg.ramDazed);
                        break;
                    }
                    Position = Ground(Position + Facing * go);
                    float along = Vector3.Dot(to, Facing), aside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, Facing)));
                    if (!struck && s.alive && along > -Radius && along < Radius + s.player.radius && aside < cfg.ramWidth * 0.5f + s.player.radius)
                    {
                        struck = true;
                        hurt += horde.HurtPlayer(id, s.player.position - Facing, cfg.ramDamage, blast: true);
                    }
                    if (ran >= cfg.ramLength) Go(Phase.Guarding, 0f);
                    break;
                }
                case Phase.Dazed:
                    if (T >= 1f) Go(Phase.Guarding, 0f);
                    break;
            }
            horde.Place(id, Position, Facing);
            horde.Awake[id] = Awake;
            return hurt;
        }

        void Turn(Vector3 toward, float dt, float quick) => Facing = Vector3.RotateTowards(Facing, toward, cfg.plugTurns * quick * Mathf.Deg2Rad * dt, 0f).normalized;

        void Walk(Vector3 velocity, float dt)
        {
            Vector3 next = Position + velocity * dt;
            if (horde.Ground != null) next = horde.Ground.Move(Position, next);
            Position = Ground(next);
        }

        bool Clear(Vector3 p) => horde.Ground == null || horde.Ground.Walkable(p) && Mathf.Abs(horde.Ground.Height(p) - Position.y) < 1.6f;

        float Run()
        {
            for (float d = Radius * 0.7f; d < cfg.ramLength; d += 0.8f) if (!Clear(Position + Facing * d)) return d;
            return cfg.ramLength;
        }
    }

    /// <summary>A very large puffer sat in the middle of the road. It fills up, lets everything go at once, and then it's empty.</summary>
    public sealed class PufferRoad : RoadSim
    {
        public enum Phase { Dozing, Filling, Firing, Flat, Gone }

        readonly int family;
        readonly HostileShots shots;
        int id = -1, generation, rings;
        float length, gapIn, turn;

        public Phase Now { get; private set; } = Phase.Dozing;
        public float Time { get; private set; }
        public float T => length > 0f ? Mathf.Clamp01(Time / length) : 0f;
        public bool Alive => id >= 0 && horde.IsAlive(id) && horde.Generation[id] == generation;
        public float Health01 => Alive ? Mathf.Clamp01(horde.Health[id] / cfg.pufferHealth) : 0f;
        public float HitFlash => Alive ? horde.HitFlash[id] : 0f;
        public float Radius => cfg.puffer.radius * cfg.pufferScale;
        public event Action Volleyed, Popped;

        public PufferRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int pufferFamily, HostileShots hostile) : base(c, r, h, seed)
        {
            family = pufferFamily;
            shots = hostile;
        }

        protected override void Arrive()
        {
            if (Done || family < 0) { Now = Phase.Gone; return; }
            if (!Alive)
            {
                id = horde.SpawnDriven(family, At, cfg.pufferScale, cfg.pufferHealth);
                generation = id >= 0 ? horde.Generation[id] : 0;
            }
            Go(Phase.Dozing, 0f);
        }

        protected override void Leave()
        {
            if (Alive) horde.Remove(id);
        }

        void Go(Phase phase, float seconds) => (Now, Time, length) = (phase, 0f, seconds);

        protected override float Step(in VaultStep s)
        {
            if (Now == Phase.Gone) return 0f;
            if (!Alive)
            {
                Go(Phase.Gone, 0f);
                Popped?.Invoke();
                Finish();
                return 0f;
            }
            Time += s.dt;
            horde.Place(id, At, Forward);
            horde.Awake[id] = Now != Phase.Dozing;
            horde.Softness[id] = (Now == Phase.Flat ? cfg.pufferSoft : Now == Phase.Dozing ? 1f : cfg.pufferRound) / Mathf.Max(0.05f, cfg.puffer.damageTakenMultiplier);
            float dist = Flat(s.player.position, At);
            switch (Now)
            {
                case Phase.Dozing:
                    if (!s.alive || horde.Peaceful || dist > cfg.pufferSees && horde.Health[id] >= cfg.pufferHealth - 0.01f) break;
                    Go(Phase.Filling, cfg.pufferBreath);
                    Play(cfg.inhale, At);
                    break;
                case Phase.Filling:
                    Warnings.Add(new GroundWarning { at = At, radius = Radius + 1.6f, t = T });
                    if (T < 1f) break;
                    rings = cfg.pufferRings;
                    gapIn = 0f;
                    turn = (float)rng.NextDouble() * 360f;
                    Go(Phase.Firing, cfg.pufferRings * cfg.pufferRingGap);
                    break;
                case Phase.Firing:
                    if ((gapIn -= s.dt) > 0f) break;
                    if (rings-- <= 0)
                    {
                        Go(Phase.Flat, cfg.pufferFlat);
                        Play(cfg.sigh, At);
                        break;
                    }
                    gapIn = cfg.pufferRingGap;
                    turn += 180f / cfg.pufferSpines;   // each ring goes through the gaps of the last
                    for (int i = 0; i < cfg.pufferSpines; i++)
                    {
                        Vector3 way = Quaternion.Euler(0f, turn + i * 360f / cfg.pufferSpines, 0f) * Vector3.forward;
                        Vector3 from = At + way * (Radius * 0.8f) + Vector3.up * 1.05f;
                        shots.Fire(from, way * cfg.pufferSpineSpeed, cfg.pufferSpineHurts, 0.22f, cfg.pufferSpine, 0f, 2.6f);
                    }
                    Play(cfg.volley, At);
                    Volleyed?.Invoke();
                    break;
                case Phase.Flat:
                    if (T < 1f) break;
                    if (!s.alive || dist > cfg.pufferSees + 10f) Go(Phase.Dozing, 0f);
                    else { Go(Phase.Filling, cfg.pufferBreath); Play(cfg.inhale, At); }
                    break;
            }
            return 0f;
        }
    }
}
