using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Three caravans going back and forth over the salt, and two of them aren't there. The real one leaves tracks.
    /// Stop one that isn't and it's gone, and what was waiting under it isn't.
    /// </summary>
    public sealed class CaravanRoad : RoadSim
    {
        const int Hails = 1;

        public sealed class Caravan
        {
            public float gone, turnedFor;
            public bool back, popped;
            [Own] public Vector3 at, facing = Vector3.forward;
            /// <summary>Seconds since it turned out to be nothing.</summary>
            [Own] public float since = 100f;
            [Own] public bool shown;
            /// <summary>Metres walked, for its feet.</summary>
            [Own] public float walked;
        }

        [Own] readonly int ambush;
        [Own] readonly List<float> lengths = new();
        public readonly List<Caravan> Caravans = new();
        /// <summary>Which of them is there.</summary>
        public int Real { get; private set; }
        /// <summary>It's been stopped, and it's staying stopped.</summary>
        public bool Stopped { get; private set; }
        public event Action<Caravan> Popped;
        protected override float Reach => 215f;
        protected override int Stage => Stopped ? 1 : 0;

        public CaravanRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int ambushFamily) : base(c, r, h, seed)
        {
            ambush = ambushFamily;
            foreach (var way in r.routes)
            {
                lengths.Add(way.Length);
                var one = new Caravan { gone = way.Length * 0.35f };
                Caravans.Add(one);
                Put(one);
            }
        }

        void Put(Caravan c)
        {
            var route = Sight.routes[Caravans.IndexOf(c)];
            Vector2 p = route.At(c.gone, out var way), on = route.At(c.gone + (c.back ? -4f : 4f), out _) - p;
            c.at = Ground(p);
            Vector3 to = on.sqrMagnitude > 0.1f ? new Vector3(on.x, 0f, on.y).normalized : new Vector3(way.x, 0f, way.y) * (c.back ? -1f : 1f);
            c.facing = c.facing == Vector3.zero ? to : Vector3.RotateTowards(c.facing, to, 0.05f, 0f);
        }

        protected override void Arrive()
        {
            foreach (var c in Caravans) (c.since, c.shown) = (100f, false);
            if (Following || Done) return;
            Real = Caravans.Count > 0 ? Mathf.Min(Caravans.Count - 1, (int)(horde.NextRandom() * Caravans.Count)) : 0;
            foreach (var c in Caravans) c.popped = false;
        }

        /// <summary>The one near enough to stop. Null: none is.</summary>
        public Caravan Near(Vector3 feet)
        {
            if (Done || Stopped) return null;
            foreach (var c in Caravans) if (!c.popped && Flat(c.at, feet) < cfg.caravanHail && Mathf.Abs(c.at.y - feet.y) < 4f) return c;
            return null;
        }

        public void Hail(Caravan c)
        {
            int i = Caravans.IndexOf(c);
            if (i < 0 || c.popped || Stopped || Done) return;
            if (Following) { Ask(Hails, i); return; }
            if (i == Real)
            {
                Next(true);
                Stopped = true;
                Finish();
                return;
            }
            Pop(c);
            for (int k = 0; k < cfg.caravanAmbushers && ambush >= 0; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / cfg.caravanAmbushers;
                Vector3 at = c.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 6.5f;
                if (horde.Ground != null && !horde.Ground.Walkable(at) && !horde.Ground.TryNearestWalkable(at, 6, out at)) continue;
                int id = horde.SpawnResident(ambush, Ground(at), c.at, 9f);
                if (id >= 0) horde.Rouse(id);
            }
        }

        void Pop(Caravan c)
        {
            (c.popped, c.shown, c.since) = (true, true, 0f);
            Play(cfg.caravanPops, c.at + Vector3.up);
            Popped?.Invoke(c);
        }

        public override void Told(int slot, int what, int which, Vector3 way, string text)
        {
            if (what == Hails && Active && which >= 0 && which < Caravans.Count) Hail(Caravans[which]);
        }

        protected override void Caught(int was, bool anew)
        {
            foreach (var c in Caravans)
            {
                if (c.popped && !c.shown) Pop(c);
                else if (!c.popped) c.shown = false;
            }
        }

        protected override float Step(in VaultStep s)
        {
            for (int i = 0; i < Caravans.Count; i++)
            {
                var c = Caravans[i];
                if (c.popped) c.since += s.dt;
                if (c.popped || Stopped || Done) continue;
                // A breather at each end, while it thinks about it.
                if ((c.turnedFor -= s.dt) > 0f) { Put(c); continue; }
                float step = cfg.caravanPace * s.dt;
                c.gone += c.back ? -step : step;
                c.walked += step;
                if (c.gone >= lengths[i] || c.gone <= 0f)
                {
                    c.gone = Mathf.Clamp(c.gone, 0f, lengths[i]);
                    (c.back, c.turnedFor) = (!c.back, 2.5f);
                }
                Put(c);
            }
            return 0f;
        }
    }

    /// <summary>
    /// A lamp, some mirrors, and somewhere the light has to get to. Each mirror sends it on to one of a few places, and
    /// turning it goes through them. Whatever's standing in the light cooks.
    /// </summary>
    public sealed class BeamRoad : RoadSim
    {
        const int Turns = 1;

        public sealed class Mirror
        {
            public int spot, aim;
            [Own] public float turned = 10f;
        }

        [Own] readonly List<Vector3> spots = new();
        [Own] readonly List<int> hit = new();
        public readonly List<Mirror> Mirrors = new();
        /// <summary>Where the light goes, corner by corner.</summary>
        [Own] public readonly List<Vector3> Light = new();
        float held;
        [Own] float hurtIn, singeIn;
        [Own] bool wasLit;

        public event Action<Mirror> Turned;
        /// <summary>The light's where it's wanted, and how nearly it's been there long enough, 0 to 1.</summary>
        [Own] public bool Lit { get; private set; }
        public float Held01 => Done ? 1f : Mathf.Clamp01(held / Mathf.Max(0.05f, cfg.beamHolds));
        protected override float Reach => 62f;
        public override Vector3 Middle => spots.Count > 0 ? spots[spots.Count / 2] : At;

        public BeamRoad(RoadConfig c, RoadDef r, HordeSim h, int seed) : base(c, r, h, seed)
        {
            for (int i = 0; i < r.spots.Count; i++)
            {
                spots.Add(Ground(r.spots[i].at));
                if (r.spots[i].kind == 1) Mirrors.Add(new Mirror { spot = i });
            }
            Shine();
        }

        public Vector3 Spot(int i) => spots[i];
        /// <summary>The middle of the glass, or of the lamp.</summary>
        public Vector3 Glass(int i) => spots[i] + Vector3.up * (Sight.spots[i].kind == 3 ? 0.1f : cfg.beamHigh);

        /// <summary>Which way a mirror's facing: halfway between where the light comes from and where it's going.</summary>
        public Vector3 Facing(Mirror m)
        {
            Vector3 from = spots[0];
            for (int i = 1; i < Path.Count; i++) if (Path[i] == m.spot) from = spots[Path[i - 1]];
            Vector3 a = from - spots[m.spot], b = spots[Sight.spots[m.spot].links[m.aim]] - spots[m.spot];
            a.y = b.y = 0f;
            Vector3 n = a.normalized + b.normalized;
            return n.sqrMagnitude > 0.01f ? n.normalized : Vector3.Cross(Vector3.up, b).normalized;
        }

        /// <summary>The spots the light goes through, in order.</summary>
        [Own] public readonly List<int> Path = new();

        void Shine()
        {
            Path.Clear();
            Light.Clear();
            int at = 0;
            while (at >= 0 && !Path.Contains(at))
            {
                Path.Add(at);
                Light.Add(Glass(at));
                var spot = Sight.spots[at];
                if (spot.links.Count == 0) break;
                var m = Mirrors.Find(x => x.spot == at);
                int next = spot.links[m != null ? m.aim % spot.links.Count : 0];
                // Back where it's been: it goes there, and that's all.
                if (Path.Contains(next)) { Light.Add(Glass(next)); break; }
                at = next;
            }
            Lit = Sight.spots[Path[^1]].kind == 2;
        }

        public Mirror Near(Vector3 feet)
        {
            if (Done) return null;
            foreach (var m in Mirrors) if (Flat(spots[m.spot], feet) < cfg.beamReach && Mathf.Abs(spots[m.spot].y - feet.y) < 3f) return m;
            return null;
        }

        public void Turn(Mirror m)
        {
            int i = Mirrors.IndexOf(m);
            if (i < 0 || Done) return;
            m.aim = (m.aim + 1) % Mathf.Max(1, Sight.spots[m.spot].links.Count);
            m.turned = 0f;
            Shine();
            Play(cfg.beamTurns, spots[m.spot] + Vector3.up, 0.95f + 0.1f * m.aim);
            Turned?.Invoke(m);
            if (Following) Ask(Turns, i);
        }

        public override void Told(int slot, int what, int which, Vector3 way, string text)
        {
            if (what == Turns && which >= 0 && which < Mirrors.Count) Turn(Mirrors[which]);
        }

        protected override void Arrive() => Solve();
        protected override void Caught(int was, bool anew) => Solve();

        // Once it's been done it stays done, whatever way they were left.
        void Solve()
        {
            if (Done && !Lit)
            {
                // The way there, worked back from the end.
                var from = new Dictionary<int, int>();
                var next = new Queue<int>();
                next.Enqueue(0);
                while (next.Count > 0)
                {
                    int i = next.Dequeue();
                    foreach (int j in Sight.spots[i].links) if (j != 0 && !from.ContainsKey(j)) { from[j] = i; next.Enqueue(j); }
                }
                int at = Sight.spots.FindIndex(x => x.kind == 2);
                while (from.TryGetValue(at, out int before))
                {
                    if (Mirrors.Find(m => m.spot == before) is { } m) m.aim = Sight.spots[before].links.IndexOf(at);
                    at = before;
                }
            }
            Shine();
        }

        static Vector3 Closest(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 step = b - a;
            return a + step * Mathf.Clamp01(Vector3.Dot(p - a, step) / Mathf.Max(1e-4f, step.sqrMagnitude));
        }

        protected override float Step(in VaultStep s)
        {
            foreach (var m in Mirrors) m.turned += s.dt;
            if (Lit && !wasLit) Play(cfg.beamLights, Light[^1]);
            wasLit = Lit;
            if (!Done)
            {
                held = Lit ? held + s.dt : 0f;
                if (held >= cfg.beamHolds) Finish();
            }
            float hurt = 0f;
            hurtIn -= s.dt;
            bool singe = (singeIn -= s.dt) <= 0f;
            if (singe) singeIn = 0.2f;
            for (int i = 0; i + 1 < Light.Count; i++)
            {
                Vector3 a = Light[i], b = Light[i + 1];
                if (s.alive && hurtIn <= 0f)
                {
                    Vector3 chest = s.player.position + Vector3.up * (s.player.height * 0.5f), on = Closest(a, b, chest);
                    if (Flat(on, chest) < cfg.beamWide + s.player.radius && Mathf.Abs(on.y - chest.y) < s.player.height * 0.5f + cfg.beamWide)
                    {
                        hurtIn = cfg.beamEvery;
                        hurt += horde.HurtPlayer(-1, on, cfg.beamHurts, blast: false);
                    }
                }
                if (!singe || Following) continue;
                near.Clear();
                horde.QueryRadius((a + b) * 0.5f, (b - a).magnitude * 0.5f + 1f, near);
                foreach (int id in near)
                {
                    Vector3 c = horde.Center(id), on = Closest(a, b, c);
                    float r = horde.Radius(id) + cfg.beamWide;
                    if (horde.Driven[id] || (on - c).sqrMagnitude > r * r * 1.4f) continue;
                    burnt.Add(id);
                }
            }
            foreach (int id in burnt) horde.Damage(id, cfg.beamBurns * 0.2f, byPlayer: true);
            burnt.Clear();
            return hurt;
        }
        [Own] readonly List<int> near = new(), burnt = new();
    }
}
