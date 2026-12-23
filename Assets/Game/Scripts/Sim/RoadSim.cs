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

        public static RoadSim Make(RoadConfig cfg, RoadDef sight, HordeSim horde, HostileShots shots, IReadOnlyList<EnemyFamilyConfig> families, bool done, int seed = 7)
        {
            int Index(EnemyFamilyConfig f) { for (int i = 0; i < families.Count; i++) if (f != null && families[i] == f) return i; return -1; }
            RoadSim sim = sight.kind switch
            {
                RoadKind.Bell => new BellRoad(cfg, sight, horde, seed, Index(cfg.bellGuards)),
                RoadKind.Convoy => new ConvoyRoad(cfg, sight, horde, seed, Index(cfg.marchers)),
                RoadKind.Caps => new CapsRoad(cfg, sight, horde, seed),
                RoadKind.Twins => new TwinsRoad(cfg, sight, horde, seed, Index(cfg.twins)),
                _ => new PufferRoad(cfg, sight, horde, seed, Index(cfg.puffer), shots),
            };
            sim.Done = done;
            return sim;
        }

        protected Vector3 Ground(Vector2 p) => Ground(new Vector3(p.x, 0f, p.y));

        protected Vector3 Ground(Vector3 p)
        {
            p.y = horde.Ground != null ? horde.Ground.Height(p) : 0f;
            return p;
        }

        protected void Play(SoundSet set, Vector3 at, float pitch = 1f) => Sounded?.Invoke(set, at, pitch);

        protected void Finish()
        {
            if (Done) return;
            Done = true;
            Play(cfg.done, At + Vector3.up);
            WasDone?.Invoke();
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
                int id = horde.SpawnResident(family, at, At, 5f);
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
