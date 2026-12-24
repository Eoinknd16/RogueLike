using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Where somebody's walked, as a line with a length. Things that come along walk down it, so they go round what the
    /// one in front went round, and stay in a queue, with no finding of ways.
    /// </summary>
    public sealed class Trail
    {
        const float Spacing = 0.4f;
        readonly int most;
        readonly List<Vector3> at = new();
        float dropped;   // the length of what's been forgotten

        public Trail(float remembers = 90f) => most = Mathf.CeilToInt(remembers / Spacing);

        /// <summary>How far they've walked, metres.</summary>
        public float Length => dropped + (at.Count > 0 ? (at.Count - 1) * Spacing : 0f) + over;
        public float Start => dropped;
        public bool Empty => at.Count == 0;
        Vector3 now;
        float over;   // past the last mark

        /// <summary>They're here now. True if they got there without walking, and the line starts again.</summary>
        public bool Step(Vector3 feet)
        {
            if (at.Count == 0) { at.Add(feet); now = feet; return false; }
            now = feet;
            float far = Flat(feet - at[^1]);
            if (far > 12f)
            {
                dropped = Length;
                over = 0f;
                at.Clear();
                at.Add(feet);
                return true;
            }
            while (far >= Spacing)
            {
                at.Add(Vector3.Lerp(at[^1], feet, Spacing / far));
                far = Flat(feet - at[^1]);
            }
            over = far;
            if (at.Count > most + 64)
            {
                at.RemoveRange(0, 64);
                dropped += 64 * Spacing;
            }
            return false;
        }

        /// <summary>The place this far along it.</summary>
        public Vector3 At(float along)
        {
            if (at.Count == 0) return now;
            float i = (along - dropped) / Spacing;
            if (i <= 0f) return at[0];
            int k = (int)i;
            if (k >= at.Count - 1) return Vector3.Lerp(at[^1], now, over > 1e-4f ? (along - dropped - (at.Count - 1) * Spacing) / over : 1f);
            return Vector3.Lerp(at[k], at[k + 1], i - k);
        }

        /// <summary>How far along it the place nearest this is.</summary>
        public float Nearest(Vector3 p)
        {
            float least = float.MaxValue;
            int best = 0;
            for (int i = at.Count - 1; i >= 0; i--)
            {
                float d = (at[i] - p).sqrMagnitude;
                if (d < least) (least, best) = (d, i);
            }
            return dropped + best * Spacing;
        }

        /// <summary>
        /// The same for somebody who's joining now, beside whoever's walking it: the nearest since they last came near.
        /// They may have been this way before, and that isn't the way they're going.
        /// </summary>
        public float Join(Vector3 p, float near = 4f)
        {
            float least = float.MaxValue;
            int best = -1;
            for (int i = at.Count - 1; i >= 0; i--)
            {
                float d = Flat(at[i] - p);
                // They may have walked on a little already. Back to where they were beside it, and no further than that.
                if (d > near) { if (best >= 0) break; continue; }
                if (d < least) (least, best) = (d, i);
            }
            return best >= 0 ? dropped + best * Spacing : Nearest(p);
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }

    /// <summary>How something gets about when it's coming along.</summary>
    public struct Gait
    {
        public bool hops;
        /// <summary>Metres a second when it's where it should be, and when it's been left behind.</summary>
        public Vector2 pace;
        /// <summary>Metres in a hop, likewise.</summary>
        public Vector2 hop;
        public float hopSeconds, hopHeight, hopRest;
        /// <summary>How far off the ground it goes about.</summary>
        public float hover;
    }

    /// <summary>One thing coming along behind somebody.</summary>
    public sealed class Tagalong
    {
        public Vector3 at;
        public float yaw;
        /// <summary>0 to 1 through a hop, or below 0 on the ground.</summary>
        public float hop = -1f;
        /// <summary>Seconds since it last came down.</summary>
        public float landed = 9f;
        /// <summary>It's where it ought to be, or near enough.</summary>
        public bool Settled { get; private set; }

        float along, rest;
        Vector3 from, to;
        bool begun;

        public Tagalong(Vector3 start, float facing) => (at, yaw) = (start, facing);

        /// <summary>It's been put down somewhere. The line's joined again from here.</summary>
        public void Put(Vector3 p) { at = p; hop = -1f; begun = false; }

        /// <summary>One step down the line.</summary>
        /// <param name="back">How far behind the end of it this one belongs, metres.</param>
        /// <param name="lost">Further behind than this, it's just out of sight instead. 0: never.</param>
        public void Follow(Trail trail, float back, in Gait gait, float lost, float dt, Func<Vector3, Vector3> ground, Vector3 leader)
        {
            if (trail.Empty || dt <= 0f) return;
            landed += dt;
            // They've only just got here, or only just set off: it stays where it was put until there's a line to be in.
            if (hop < 0f && trail.Length - back < trail.Start)
            {
                Settled = true;
                Face(leader - at, dt);
                return;
            }
            if (!begun) (begun, along) = (true, trail.Join(at));
            float want = Mathf.Max(trail.Start, trail.Length - back);
            // Left behind, or they've gone through a door.
            if (lost > 0f && hop < 0f && (want - along > lost || along < trail.Start - 1f || Flat(at - trail.At(along)) > lost))
            {
                along = Mathf.Max(trail.Start, want - 9f);
                at = ground(trail.At(along)) + Vector3.up * gait.hover;
            }
            float behind = Mathf.Max(0f, want - along) + Mathf.Max(0f, Flat(trail.At(along) - at) - 0.5f);
            float hurry = Mathf.Clamp01((behind - 0.6f) / 5f);
            Settled = behind < 0.7f;
            if (gait.hops) Hop(trail, want, behind, hurry, gait, dt, ground, leader);
            else Walk(trail, want, behind, hurry, gait, dt, ground, leader);
        }

        void Walk(Trail trail, float want, float behind, float hurry, in Gait gait, float dt, Func<Vector3, Vector3> ground, Vector3 leader)
        {
            float step = Mathf.Min(behind * 2.6f, Mathf.Lerp(gait.pace.x, gait.pace.y, hurry)) * dt;
            if (behind < 0.12f) step = 0f;
            Vector3 off = Flatten(trail.At(along) - at);
            Vector3 way;
            if (off.magnitude > 0.6f) way = off.normalized * Mathf.Min(step, off.magnitude);   // still getting to the line
            else
            {
                along = Mathf.Min(want, along + step);
                // Onto the line over a step or two, not all at once.
                way = Vector3.ClampMagnitude(Flatten(trail.At(along) - at), step * 1.35f + 0.4f * dt);
            }
            at = ground(at + way) + Vector3.up * gait.hover;
            Face(step > 0.02f * dt && way.sqrMagnitude > 1e-6f ? way : leader - at, dt);
        }

        void Hop(Trail trail, float want, float behind, float hurry, in Gait gait, float dt, Func<Vector3, Vector3> ground, Vector3 leader)
        {
            if (hop >= 0f)
            {
                hop += dt / Mathf.Max(0.05f, gait.hopSeconds);
                float u = Mathf.Clamp01(hop);
                at = Vector3.Lerp(from, to, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * gait.hopHeight);
                if (hop >= 1f) (at, hop, landed, rest) = (to, -1f, 0f, gait.hopRest * (1f - hurry));
                return;
            }
            rest -= dt;
            if (behind < 0.7f || rest > 0f) { Face(leader - at, dt); return; }
            float far = Mathf.Lerp(gait.hop.x, gait.hop.y, hurry);
            Vector3 off = Flatten(trail.At(along) - at), goal;
            if (off.magnitude > 0.6f) goal = at + off.normalized * Mathf.Min(far, off.magnitude);
            else
            {
                along = Mathf.Min(want, along + far);
                goal = trail.At(along);
            }
            (from, to, hop) = (at, ground(goal), 0f);
            Vector3 way = Flatten(to - from);
            if (way.sqrMagnitude > 1e-4f) yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        /// <summary>Away from something, looking at it all the while. True once it's as far as it's going.</summary>
        public bool BackAway(Vector3 what, float speed, float to_, in Gait gait, float dt, GroundMap map, Func<Vector3, Vector3> ground)
        {
            hop = -1f;
            Vector3 away = Flatten(at - what);
            float far = away.magnitude;
            Face(-away, dt * 2f);
            if (far >= to_) return true;
            away = far > 0.05f ? away / far : Vector3.forward;
            Vector3 next = at + away * (speed * dt);
            if (map != null) next = map.Move(at, next);
            // Against a wall: that's as far as it goes.
            bool stuck = Flat(next - at) < speed * dt * 0.2f;
            at = ground(next) + Vector3.up * gait.hover;
            return stuck;
        }

        void Face(Vector3 way, float dt)
        {
            way.y = 0f;
            if (way.sqrMagnitude > 1e-4f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 420f * dt);
        }

        public Vector3 Facing => new(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        static Vector3 Flatten(Vector3 v) { v.y = 0f; return v; }
        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
