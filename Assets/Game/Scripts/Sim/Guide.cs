using System.Threading.Tasks;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The way to somewhere on foot, as the next place to head for: round the rocks, not through them. Working it out
    /// takes a while over a long way, so it's done to one side, and until it's ready the answer is straight there.
    /// </summary>
    public sealed class Guide
    {
        // Metres: the goal's moved, room round the outside for going the long way, and as far as it'll look.
        const float Moved = 20f, Round = 60f, Furthest = 620f;
        // Nearer than this isn't somewhere to head for, it's here.
        const float Here = 9f, Feet = 4f;

        readonly GroundMap ground;
        readonly float ahead, within;
        FlowField field;
        Task<bool> working;
        Vector3 goal, aim;
        bool has, aimed;
        float reach, lookIn;

        /// <summary>Metres still to walk, as well as can be told.</summary>
        public float Far { get; private set; }

        /// <param name="lookAhead">Metres it looks along the way for somewhere to point at.</param>
        /// <param name="sameWay">The way there sets off within this many degrees of straight there: point straight there.</param>
        public Guide(GroundMap map, float lookAhead, float sameWay) => (ground, ahead, within) = (map, lookAhead, sameWay);

        /// <summary>Where to point somebody who's standing here. Call every frame, with the time since the last.</summary>
        public Vector3 Next(Vector3 from, Vector3 to, float dt)
        {
            float straight = Flat(to - from);
            if (ground == null) { Far = straight; return to; }
            bool moved = !has || Flat(to - goal) > Moved, beyond = straight > reach - Round * 0.5f && reach < Furthest;
            if ((moved || beyond) && (working == null || working.IsCompleted) && straight < Furthest) Work(to, straight);
            if (moved && !(working is { IsCompleted: true })) { Far = straight; aimed = false; return to; }

            lookIn -= dt;
            if (lookIn <= 0f || !aimed)
            {
                lookIn = 0.2f;
                Vector3 want = Look(from, to, straight);
                // It slides round a bend with them. Somewhere else altogether, it's just there.
                bool jump = !aimed || Flat(want - aim) > ahead;
                (aim, aimed, turnTo) = (jump ? want : aim, true, want);
            }
            aim = Vector3.Lerp(aim, turnTo, 1f - Mathf.Exp(-5f * dt));
            return aim;
        }
        Vector3 turnTo;

        /// <summary>Waits for the way to be worked out. For tests.</summary>
        public void Wait() => working?.Wait();

        void Work(Vector3 to, float straight)
        {
            (goal, has, aimed) = (to, true, false);
            reach = Mathf.Min(Furthest, straight * 1.35f + Round);
            var next = new FlowField(ground, reach);
            field = next;
            working = Task.Run(() => next.Build(to));
        }

        Vector3 Look(Vector3 from, Vector3 to, float straight)
        {
            Far = straight;
            if (working is not { IsCompleted: true, Status: TaskStatus.RanToCompletion } || !field.Valid) return to;
            Vector3 p = from;
            if (!ground.Walkable(p) && !ground.TryNearestWalkable(p, 6, out p)) return to;
            float walk = field.Distance(p);
            if (float.IsInfinity(walk)) return to;
            Far = Mathf.Max(straight, walk);
            if (Straight(p, to, 0f)) return to;

            // Wide of the corners if there's room, and otherwise as close as it takes. Never at their feet: there it's
            // a little way round whatever this is, whether or not that can be walked straight to.
            Vector3 best = Along(p, ground.CellSize * 0.8f, 0f);
            if (Flat(best - p) < Here)
            {
                Vector3 close = Along(p, 0f, 0f);
                if (Flat(close - p) > Flat(best - p)) best = close;
            }
            if (Flat(best - p) < Feet) best = Along(p, 0f, Here);
            // Not by how much further it is on foot: right up against a wall that's hardly any, and it's still a wall.
            if (best == p || Vector3.Angle(Level(best - p), Level(to - p)) < within) return to;
            best.y = ground.Height(best);
            return best;
        }

        // As far along the way as can be walked straight to from here, keeping this far from anything, and at least so far.
        Vector3 Along(Vector3 from, float clear, float least)
        {
            float step = ground.CellSize;
            Vector3 at = from, best = from;
            for (float d = 0f; d < ahead; d += step)
            {
                Vector3 way = field.Direction(at);
                if (way == Vector3.zero) break;
                at += way * step;
                if (d >= least && !Straight(from, at, clear)) break;
                best = at;
            }
            return best;
        }

        // It can be walked without going round anything.
        bool Straight(Vector3 a, Vector3 b, float clear)
        {
            Vector3 along = b - a;
            along.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, along.normalized) * clear;
            int steps = Mathf.Max(1, Mathf.CeilToInt(along.magnitude / (ground.CellSize * 0.7f)));
            float high = CellHigh(a);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / steps);
                if (!ground.Walkable(p)) return false;
                // A ledge is as good as a wall.
                float now = CellHigh(p);
                if (Mathf.Abs(now - high) > ground.MaxStep) return false;
                high = now;
                if (clear > 0f && (!ground.Walkable(p + side) || !ground.Walkable(p - side))) return false;
            }
            return true;
        }

        float CellHigh(Vector3 p) => ground.CellHeight(ground.CellX(p.x), ground.CellZ(p.z));
        static Vector3 Level(Vector3 d) => new(d.x, 0f, d.z);
        static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;
    }
}
