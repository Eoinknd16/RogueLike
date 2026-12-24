using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Somebody up on a mushroom with creatures going round it. Come near and they come for you instead, and when there
    /// aren't any left, whoever it is can get down.
    /// </summary>
    public sealed class RescueRoad : RoadSim
    {
        public sealed class Crawler
        {
            [Own] public int id = -1, generation;
            [Own] public bool circling;
        }

        [Own] readonly int family;
        [Own] public readonly List<Crawler> Round = new();
        [Own] float clock;
        [Own] bool came;

        /// <summary>Where whoever it is sits, and how wide what they're on is.</summary>
        public Vector3 Perch => At + Vector3.up * PerchHeight;
        public float PerchHeight => Sight.perch.IsSet ? Sight.perchHeight : cfg.perchHeight;
        public float PerchRadius => Sight.perch.IsSet ? Sight.perchRadius : cfg.perchRadius;
        /// <summary>They've seen somebody.</summary>
        public event Action Noticed;

        protected override float Reach => 20f;

        public RescueRoad(RoadConfig c, RoadDef r, HordeSim h, int seed, int crawlers) : base(c, r, h, seed)
        {
            family = crawlers;
            for (int i = 0; i < (r.howMany > 0 ? r.howMany : c.rescueCount); i++) Round.Add(new Crawler());
        }

        bool Mine(Crawler c) => c.id >= 0 && horde.IsAlive(c.id) && horde.Generation[c.id] == c.generation;

        /// <param name="hop">For something that hops: seconds into it, or below 0 between hops.</param>
        Vector3 Place(int i, out Vector3 facing, out float hop)
        {
            var fam = horde.FamilyConfig(family);
            float ring = Mathf.Max(0.5f, cfg.rescueRing), gone = clock * cfg.rescuePace, up = 0f;
            hop = -1f;
            if (fam.movement == EnemyMovement.Hop)
            {
                // The same way round in jumps, none of them together.
                float each = fam.hopDuration + 0.55f, turn = clock / each + i * 0.37f, into = Mathf.Repeat(turn, 1f) * each, u = Mathf.Clamp01(into / fam.hopDuration);
                gone = (Mathf.Floor(turn) + u) * each * cfg.rescuePace;
                if (u < 1f) (hop, up) = (into, Mathf.Sin(u * Mathf.PI) * fam.hopHeight);
            }
            float a = gone / ring + i * Mathf.PI * 2f / Mathf.Max(1, Round.Count);
            var off = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            // Round and round, looking up at them now and then.
            facing = hop < 0f && Mathf.Repeat(clock * 0.23f + i * 0.37f, 1f) < 0.3f ? -off : new Vector3(off.z, 0f, -off.x);
            return Ground(At + off * ring) + Vector3.up * up;
        }

        protected override void Arrive()
        {
            came = false;
            if (Following || Done || family < 0) return;
            for (int i = 0; i < Round.Count; i++)
            {
                Vector3 at = Place(i, out var facing, out _);
                int id = horde.SpawnLed(family, at);
                if (id < 0) return;
                horde.Lead(id, at, facing);
                (Round[i].id, Round[i].generation, Round[i].circling) = (id, horde.Generation[id], true);
            }
            came = true;
        }

        protected override void Leave()
        {
            foreach (var c in Round)
            {
                if (Mine(c)) horde.Remove(c.id);
                (c.id, c.circling) = (-1, false);
            }
            came = false;
        }

        protected override float Step(in VaultStep s)
        {
            clock += s.dt;
            if (Following || Done || !came) return 0f;
            int left = 0;
            bool seen = false;
            for (int i = 0; i < Round.Count; i++)
            {
                var c = Round[i];
                if (!Mine(c)) { seen |= c.circling; c.circling = false; continue; }
                left++;
                if (!c.circling) continue;
                // One of them's been hurt, or carried off.
                if (horde.Grabbed[c.id] || horde.Flying[c.id] || !horde.Led[c.id] || horde.Health[c.id] < horde.SpawnHealth[c.id] - 0.01f) { seen = true; continue; }
                Vector3 at = Place(i, out var facing, out float hop), was = horde.Facing[c.id];
                horde.Lead(c.id, at, Vector3.RotateTowards(was, facing, 4f * s.dt, 0f));
                horde.HopTime[c.id] = hop;
                seen |= !horde.Peaceful && horde.Whoever(at, s.player, s.alive, out var near) >= 0 && Flat(at, near.position) < cfg.rescueNotices && Mathf.Abs(at.y - near.position.y) < 5f;
            }
            if (left == 0) { Finish(); return 0f; }
            if (!seen) return 0f;
            bool any = false;
            foreach (var c in Round)
            {
                if (!c.circling) continue;
                c.circling = false;
                if (!Mine(c)) continue;
                horde.LetGo(c.id);
                any = true;
            }
            if (any) Noticed?.Invoke();
            return 0f;
        }
    }
}
