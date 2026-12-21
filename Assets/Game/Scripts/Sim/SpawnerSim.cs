using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Spawns enemies around the player at a rate that ramps up over the run.
    /// Placement prefers spots the camera can't see.
    /// </summary>
    public sealed class SpawnerSim
    {
        readonly SpawnerConfig cfg;
        readonly HordeSim horde;
        readonly int[] entryFamily;
        readonly float[] weights;
        float elapsed;
        float budget;

        public float Elapsed => elapsed;
        public bool Enabled { get; set; } = true;
        /// <summary>Multiplies the spawn rate. Main mode turns it down, since most creatures live in dens.</summary>
        public float RateScale { get; set; } = 1f;

        public SpawnerSim(SpawnerConfig config, HordeSim hordeSim, IList<EnemyFamilyConfig> families)
        {
            cfg = config;
            horde = hordeSim;
            entryFamily = new int[cfg.entries.Count];
            weights = new float[cfg.entries.Count];
            for (int i = 0; i < cfg.entries.Count; i++)
            {
                entryFamily[i] = families.IndexOf(cfg.entries[i].family);
                if (entryFamily[i] < 0)
                    Debug.LogError($"Spawner entry {i} uses a family that isn't in GameConfig.families.");
            }
        }

        /// <summary>0 at the start of the run, 1 once the ramp is complete.</summary>
        public float Ramp => Mathf.Clamp01((elapsed - cfg.startDelay) / cfg.rampSeconds);

        /// <summary>Health multiplier for enemies spawned now.</summary>
        public float HealthMultiplier => Mathf.Lerp(1f, cfg.healthMultiplierEnd, Mathf.Pow(Ramp, cfg.healthRampPower));

        /// <param name="isVisible">Returns true if a world point is on screen. Null for headless runs.</param>
        public void Tick(float dt, Vector3 playerPos, Func<Vector3, bool> isVisible)
        {
            elapsed += dt;
            if (!Enabled || elapsed < cfg.startDelay) return;

            budget += Mathf.Lerp(cfg.spawnRateStart, cfg.spawnRateEnd, Ramp) * RateScale * dt;
            while (budget >= 1f)
            {
                budget -= 1f;
                if (horde.Count >= cfg.maxAlive) { budget = 0f; break; }
                int family = PickFamily();
                if (family >= 0) horde.Spawn(family, PickPosition(playerPos, isVisible), HealthMultiplier);
            }
        }

        /// <summary>Spawns a batch right away, ignoring rate and cap. Used by debug keys.</summary>
        public void SpawnBurst(int count, Vector3 playerPos, Func<Vector3, bool> isVisible, int family = -1)
        {
            for (int i = 0; i < count; i++)
            {
                int f = family >= 0 ? family : PickFamily();
                if (f < 0 || horde.Spawn(f, PickPosition(playerPos, isVisible), HealthMultiplier) < 0) break;
            }
        }

        int PickFamily()
        {
            float total = 0f;
            float t = Ramp;
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = entryFamily[i] < 0 ? 0f : Mathf.Lerp(cfg.entries[i].weightStart, cfg.entries[i].weightEnd, t);
                total += weights[i];
            }
            if (total <= 0f) return -1;

            float roll = horde.NextRandom() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (roll <= 0f) return entryFamily[i];
            }
            return entryFamily[weights.Length - 1];
        }

        Vector3 PickPosition(Vector3 playerPos, Func<Vector3, bool> isVisible)
        {
            Vector3 p = playerPos;
            for (int attempt = 0; attempt < cfg.outOfViewAttempts; attempt++)
            {
                float angle = horde.NextRandom() * Mathf.PI * 2f;
                float dist = Mathf.Lerp(cfg.spawnDistanceMin, cfg.spawnDistanceMax, horde.NextRandom());
                p = playerPos + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * dist;
                // On a map, only open ground counts; HordeSim snaps anything else to the nearest walkable cell.
                if (horde.Ground != null && !horde.Ground.Walkable(p)) continue;
                if (isVisible == null || !isVisible(p)) break;
            }
            p.y = 0f;
            return p;
        }
    }
}
