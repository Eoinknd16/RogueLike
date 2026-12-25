using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A bird calls three notes, and some flowers sing them back. One of them gets it wrong, because it isn't a flower:
    /// it's somebody shut in one, whistling for help. Reaching into any of the others is a mistake.
    /// </summary>
    public sealed class SongRoad : RoadSim
    {
        const int Picks = 1, Calls = 2;
        public const int Notes = 3;

        public sealed class Singer
        {
            /// <summary>It's bitten somebody, and it isn't singing any more.</summary>
            public bool shut;
            [Own] public Vector3 at;
            [Own] public float bit = 10f;
            [Own] public bool wasShut;
        }

        [Own] readonly int ambush;
        [Own] float hurtOwed;
        public readonly List<Singer> Singers = new();
        /// <summary>What the bird's just called: 0 low, 2 high.</summary>
        public readonly List<int> Call = new() { 0, 2, 1 };
        /// <summary>Who's singing: -1 the bird, then each of them in turn, then nobody for a bit.</summary>
        public int Turn { get; private set; } = -1;
        public float Time { get; private set; }
        /// <summary>The one that isn't a flower.</summary>
        public int Real { get; private set; }
        public Vector3 Bird { get; }
        [Own] int sung = -1;
        /// <summary>A note: who (-1 the bird), and how high.</summary>
        public event Action<int, int> Sang;
        public event Action<Singer> Snapped;

        protected override int Stage => Turn + 1;
        protected override float Reach => 12f;

        public SongRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int ambushFamily) : base(c, r, h, seed)
        {
            ambush = ambushFamily;
            Bird = At;
            foreach (var spot in r.spots) if (spot.kind == 1) Singers.Add(new Singer { at = Ground(spot.at) });
        }

        float Lasts => Turn >= Singers.Count ? 4.5f : Notes * cfg.songNote + cfg.songGap;

        /// <summary>What one of them sings back.</summary>
        public int Note(int who, int nth) => who == Real ? (Call[nth] + 1) % 3 : Call[nth];

        protected override void Arrive()
        {
            sung = -1;
            foreach (var x in Singers) (x.shut, x.wasShut) = (false, false);
            if (Following || Done) return;
            Real = Singers.Count > 0 ? Mathf.Min(Singers.Count - 1, (int)(horde.NextRandom() * Singers.Count)) : 0;
            Begin(-1);
        }

        void Begin(int who)
        {
            Next(true);
            (Turn, Time) = (who, 0f);
            sung = -1;
            if (who >= 0 || Following) return;
            for (int i = 0; i < Notes; i++) Call[i] = rng.Next(3);
            // Never three the same: there's nothing to hear in that.
            if (Call[0] == Call[1] && Call[1] == Call[2]) Call[1] = (Call[1] + 1) % 3;
        }

        /// <summary>Once more, from the top.</summary>
        public void Again()
        {
            if (Done || Turn == -1) return;
            if (Following) { Ask(Calls); return; }
            Begin(-1);
        }

        public Singer Near(Vector3 feet)
        {
            if (Done) return null;
            foreach (var x in Singers) if (!x.shut && Flat(x.at, feet) < cfg.songReach && Mathf.Abs(x.at.y - feet.y) < 3f) return x;
            return null;
        }

        public void Pick(Singer x)
        {
            int i = Singers.IndexOf(x);
            if (i < 0 || x.shut || Done) return;
            if (Following) { Ask(Picks, i); return; }
            if (i == Real) { Finish(); return; }
            x.shut = true;
            Snap(x);
            for (int k = 0; k < cfg.songAmbushers && ambush >= 0; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / cfg.songAmbushers;
                Vector3 at = x.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 8f;
                if (horde.Ground != null && !horde.Ground.Walkable(at) && !horde.Ground.TryNearestWalkable(at, 6, out at)) continue;
                int id = horde.SpawnResident(ambush, Ground(at), x.at, 9f);
                if (id >= 0) horde.Rouse(id);
            }
        }

        void Snap(Singer x)
        {
            (x.wasShut, x.bit) = (true, 0f);
            Play(cfg.songSnaps, x.at + Vector3.up);
            Snapped?.Invoke(x);
        }

        public override void Told(int slot, int what, int which, Vector3 way, string text)
        {
            if (!Active) return;
            if (what == Picks && which >= 0 && which < Singers.Count) Pick(Singers[which]);
            else if (what == Calls) Again();
        }

        protected override void Caught(int was, bool anew)
        {
            foreach (var x in Singers) if (x.shut && !x.wasShut) Snap(x);
            if (anew) sung = Mathf.FloorToInt(Time / cfg.songNote) - 1;
        }

        protected override float Step(in VaultStep s)
        {
            float hurt = 0f;
            foreach (var x in Singers)
            {
                bool now = x.bit == 0f;
                x.bit += s.dt;
                if (now && s.alive && Flat(x.at, s.player.position) < cfg.songBiteReach) hurt += horde.HurtPlayer(-1, x.at, cfg.songBites, blast: true);
            }
            if (Done) return hurt;
            Time += s.dt;
            int nth = Mathf.FloorToInt(Time / cfg.songNote);
            bool sings = Turn < 0 || Turn < Singers.Count && !Singers[Turn].shut;
            if (sings && nth != sung && nth < Notes)
            {
                sung = nth;
                int note = Turn < 0 ? Call[nth] : Note(Turn, nth);
                Play(cfg.songNotes, (Turn < 0 ? Bird : Singers[Turn].at) + Vector3.up * 1.5f, (Turn < 0 ? 1.5f : 1f) * Mathf.Pow(2f, (note * 4 - 4) / 12f));
                Sang?.Invoke(Turn, note);
            }
            if (Time < Lasts && (sings || Turn >= Singers.Count) || Following) return hurt;
            Begin(Turn >= Singers.Count ? -1 : Turn + 1);
            return hurt;
        }
    }

    /// <summary>
    /// A big soft beetle covered in pollen that's frightened of everything. It'll walk to the flowers if somebody walks
    /// with it and sees off whatever jumps out, and the flowers wake up when it gets there.
    /// </summary>
    public sealed class EscortRoad : RoadSim
    {
        public enum Mood { Dozing, Walking, Scared, Alone, There }

        [Own] readonly int predator;
        [Own] readonly float length;
        public Mood Now { get; private set; } = Mood.Dozing;
        public float Gone { get; private set; }
        [AtStart] int waves;
        [Own] public Vector3 Spotted { get; private set; }
        [Own] public Vector3 Facing { get; private set; } = Vector3.forward;
        /// <summary>Metres walked, for its feet.</summary>
        [Own] public float Walked { get; private set; }
        [Own] float hummed;
        public float Along01 => length > 0f ? Gone / length : 1f;
        protected override int Stage => (int)Now;
        protected override float Reach => length * 0.5f + 12f;
        /// <summary>Where it is.</summary>
        public Vector3 Beetle => Spotted;
        public event Action<Mood> Began;

        public EscortRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int predatorFamily) : base(c, r, h, seed)
        {
            predator = predatorFamily;
            length = r.routes.Count > 0 ? r.routes[0].Length : 0f;
            Put(1f);
        }

        void Put(float turn)
        {
            if (Sight.routes.Count == 0) { Spotted = At; return; }
            var route = Sight.routes[0];
            Vector2 p = route.At(Gone, out var way), on = route.At(Mathf.Min(length, Gone + 3f), out _) - p;
            Spotted = Ground(p);
            Vector3 to = on.sqrMagnitude > 0.1f ? new Vector3(on.x, 0f, on.y).normalized : new Vector3(way.x, 0f, way.y);
            Facing = Vector3.RotateTowards(Facing, to, turn, 0f).normalized;
        }

        protected override void Arrive()
        {
            if (Done) { Gone = length; Now = Mood.There; Put(9f); return; }
            if (Following) return;
            (Gone, waves, Walked) = (0f, 0, 0f);
            Put(9f);
            Go(Mood.Dozing);
        }

        void Go(Mood mood)
        {
            if (mood == Now) return;
            Next(true);
            Now = mood;
            Began?.Invoke(mood);
        }

        protected override void Caught(int was, bool anew) { if (anew) Began?.Invoke(Now); }

        bool Frightened()
        {
            for (int k = 0; k < horde.Count; k++)
            {
                int id = horde.Live[k];
                if (horde.Awake[id] && horde.Hostile(id) && !horde.Led[id] && Flat(horde.Position[id], Spotted) < cfg.escortFears) return true;
            }
            return false;
        }

        protected override float Step(in VaultStep s)
        {
            if (Now == Mood.Walking && !Done)
            {
                float step = cfg.escortPace * s.dt;
                Gone = Mathf.Min(length, Gone + step);
                Walked += step;
                if ((hummed -= s.dt) <= 0f) { hummed = 2.2f; Play(cfg.escortHums, Spotted + Vector3.up); }
            }
            Put(3f * s.dt);
            if (Following || Done) return 0f;
            int who = horde.Whoever(Spotted, s.player, s.alive, out var near);
            bool with = s.hunted && who >= 0 && Flat(near.position, Spotted) < cfg.escortNeeds;
            if (Now == Mood.Dozing)
            {
                if (with && !horde.Peaceful && Flat(near.position, Spotted) < 6f) Go(Mood.Walking);
                return 0f;
            }
            if (waves < cfg.escortWaves.Count && Along01 >= cfg.escortWaves[waves])
            {
                waves++;
                for (int k = 0; k < cfg.escortPredators && predator >= 0; k++)
                {
                    float a = (k + (float)rng.NextDouble()) * Mathf.PI * 2f / cfg.escortPredators;
                    Vector3 at = Spotted + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 11f;
                    if (horde.Ground != null && !horde.Ground.Walkable(at) && !horde.Ground.TryNearestWalkable(at, 7, out at)) continue;
                    int id = horde.SpawnResident(predator, Ground(at), Spotted, 10f);
                    if (id >= 0) horde.Rouse(id);
                }
            }
            Go(Frightened() ? Mood.Scared : with ? Mood.Walking : Mood.Alone);
            if (Gone < length) return 0f;
            Go(Mood.There);
            Play(cfg.escortBlooms, Spotted + Vector3.up);
            Finish();
            return 0f;
        }
    }

    /// <summary>
    /// Three horns grown round the Shepherd's glade, each lending her something. Two of them can be shut, whichever two
    /// they like, and changed for others whenever she isn't fighting. The last one never shuts.
    /// </summary>
    public sealed class HornsRoad : RoadSim
    {
        const int Turns = 1;

        public sealed class Horn
        {
            public bool shut;
            [Own] public Vector3 at;
            [Own] public float turned = 10f;
            [Own] public bool shown;
        }

        public readonly List<Horn> Horns = new();
        /// <summary>She's awake, and nobody's changing anything.</summary>
        [Own] public bool Locked { get; set; }
        public event Action<Horn> Turned;
        protected override float Reach => 45f;

        public HornsRoad(RoadConfig c, RoadDef r, HordeSim h, int seed) : base(c, r, h, seed)
        {
            foreach (var spot in r.spots) Horns.Add(new Horn { at = Ground(spot.at) });
        }

        public int Shut { get { int n = 0; foreach (var h in Horns) if (h.shut) n++; return n; } }
        public bool Open(int i) => i >= 0 && i < Horns.Count && !Horns[i].shut;
        /// <summary>Which are shut, as a number to keep.</summary>
        public int Mask
        {
            get { int m = 0; for (int i = 0; i < Horns.Count; i++) if (Horns[i].shut) m |= 1 << i; return m; }
            set { for (int i = 0; i < Horns.Count; i++) Horns[i].shut = Horns[i].shown = (value & 1 << i) != 0; }
        }

        public Horn Near(Vector3 feet)
        {
            foreach (var h in Horns) if (Flat(h.at, feet) < cfg.hornReach && Mathf.Abs(h.at.y - feet.y) < 3f) return h;
            return null;
        }

        /// <summary>It'll turn.</summary>
        public bool Can(Horn h) => !Locked && (h.shut || Shut < Horns.Count - 1);

        public void Turn(Horn h)
        {
            int i = Horns.IndexOf(h);
            if (i < 0 || !Can(h)) return;
            if (Following) { Ask(Turns, i); return; }
            h.shut = !h.shut;
            Show(h);
            if (Shut >= Horns.Count - 1) Finish();
        }

        void Show(Horn h)
        {
            (h.shown, h.turned) = (h.shut, 0f);
            Play(cfg.hornTurns, h.at + Vector3.up * cfg.hornHigh, h.shut ? 0.8f : 1.15f);
            Turned?.Invoke(h);
        }

        public override void Told(int slot, int what, int which, Vector3 way, string text)
        {
            if (what == Turns && which >= 0 && which < Horns.Count) Turn(Horns[which]);
        }

        protected override void Caught(int was, bool anew)
        {
            foreach (var h in Horns) if (h.shown != h.shut) Show(h);
        }

        protected override float Step(in VaultStep s)
        {
            foreach (var h in Horns) h.turned += s.dt;
            return 0f;
        }
    }
}
