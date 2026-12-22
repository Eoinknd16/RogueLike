using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Sandworm jaws: the gun bites and swallows weakened creatures near its mouth (several at once from
    /// level 2), and at level 3 sucks nearby creatures toward the mouth.
    /// </summary>
    public sealed class SandwormJawsSim
    {
        readonly SandwormJawsMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<int> scratch = new();
        readonly List<int> candidates = new();
        float biteTimer;

        /// <summary>Where creatures were swallowed this tick.</summary>
        public readonly List<Vector3> SwallowedThisTick = new();
        /// <summary>True while the vacuum pulls (level 3 with something in range).</summary>
        public bool Vacuuming { get; private set; }

        public SandwormJawsSim(SandwormJawsMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        /// <summary>Extra morsel slurp reach at this level, metres.</summary>
        public float SlurpBonus(int level) => MutationConfig.PerLevel(cfg.slurpBonus, level);

        public void Tick(float dt, int level, Vector3 muzzle)
        {
            SwallowedThisTick.Clear();
            Vacuuming = false;
            if (level <= 0) return;

            Vector3 mouth = new(muzzle.x, 0f, muzzle.z);
            float vacuum = MutationConfig.PerLevel(cfg.vacuumRadius, level);
            float pull = MutationConfig.PerLevel(cfg.vacuumSpeed, level);
            if (vacuum > 0f && pull > 0f)
            {
                horde.QueryRadius(muzzle, vacuum, scratch);
                foreach (int id in scratch)
                {
                    if (!horde.Hostile(id) || horde.IsElder(id)) continue;
                    Vector3 d = mouth - horde.Position[id];
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist < 0.3f || dist > vacuum) continue;
                    // Stronger closer in, so the last few metres are a gulp.
                    float speed = pull * (2f - dist / vacuum);
                    horde.Nudge(id, d / dist * Mathf.Min(speed * dt, dist - 0.3f));
                    Vacuuming = true;
                }
            }

            biteTimer -= dt;
            if (biteTimer > 0f) return;
            float range = MutationConfig.PerLevel(cfg.biteRange, level);
            float share = MutationConfig.PerLevel(cfg.biteHealthShare, level);
            int count = Mathf.Max(1, Mathf.RoundToInt(MutationConfig.PerLevel(cfg.biteCount, level)));
            candidates.Clear();
            horde.QueryRadius(muzzle, range + horde.MaxRadius, scratch);
            foreach (int id in scratch)
            {
                if (!horde.Hostile(id) || (!cfg.biteElders && horde.IsElder(id))) continue;
                Vector3 d = horde.Position[id] - mouth;
                d.y = 0f;
                if (d.magnitude > range + horde.Radius(id)) continue;
                if (horde.Health[id] > share * horde.SpawnHealth[id]) continue;
                candidates.Add(id);
            }
            if (candidates.Count == 0)
            {
                biteTimer = 0.1f;   // look again soon
                return;
            }
            // The weakest first.
            candidates.Sort((a, b) => horde.Health[a].CompareTo(horde.Health[b]));
            for (int i = 0; i < candidates.Count && i < count; i++)
            {
                int id = candidates[i];
                SwallowedThisTick.Add(horde.Center(id));
                horde.Kill(id, byPlayer: true, swallowed: true);
            }
            biteTimer = cfg.biteInterval;
        }
    }
}
