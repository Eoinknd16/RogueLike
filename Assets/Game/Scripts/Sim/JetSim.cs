using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The squid's ink blast: what it does to creatures, and the kick it gives back. Plain C#.</summary>
    public sealed class JetSim
    {
        readonly HordeSim horde;
        readonly List<int> near = new();

        /// <summary>From here, that way.</summary>
        public event Action<Vector3, Vector3> Blasted;
        /// <summary>A creature was caught in it.</summary>
        public event Action<int> Caught;
        /// <summary>Where the nearest creature it caught was.</summary>
        public event Action<Vector3> Struck;

        public JetSim(HordeSim hordeSim) => horde = hordeSim;

        /// <summary>Blasts, and returns the shove the player gets.</summary>
        public Vector3 Blast(JetConfig cfg, Vector3 muzzle, Vector3 aim, float damage)
        {
            Vector3 dir = aim - muzzle;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            horde.QueryRadius(muzzle + dir * (cfg.range * 0.5f), cfg.range * 0.5f + 1.5f, near);
            float closest = float.PositiveInfinity;
            Vector3 struck = default;
            foreach (int id in near.ToArray())
            {
                if (!horde.IsAlive(id) || !horde.Hostile(id)) continue;
                Vector3 centre = horde.Center(id), to = centre - muzzle;
                float r = horde.Radius(id), far = to.magnitude;
                if (far - r > cfg.range) continue;
                // A creature's own width counts, so something big at your feet isn't missed.
                float off = far > r ? Vector3.Angle(dir, to) - Mathf.Asin(r / far) * Mathf.Rad2Deg : 0f;
                if (off > cfg.angle || (horde.Ground != null && !horde.Ground.LineClear(muzzle, centre))) continue;

                float share = Mathf.Lerp(1f, cfg.farShare, Mathf.Clamp01((far - r) / cfg.range));
                if (far < closest) { closest = far; struck = centre; }
                if (horde.Damage(id, cfg.damage * damage * share, byPlayer: true)) continue;
                Caught?.Invoke(id);
                if (!horde.IsAlive(id)) continue;
                horde.Slow(id, cfg.inkPace, cfg.inkSeconds);
                if (horde.IsElder(id)) continue;
                Vector3 away = new Vector3(to.x, 0f, to.z);
                away = away.sqrMagnitude > 1e-4f ? away.normalized : new Vector3(dir.x, 0f, dir.z).normalized;
                horde.Throw(id, (away * cfg.push + Vector3.up * cfg.lift) * share, cfg.impactDamage * damage, cfg.impactRadius, cfg.throwGravity);
            }
            Blasted?.Invoke(muzzle, dir);
            if (!float.IsInfinity(closest)) Struck?.Invoke(struck);

            Vector3 back = new Vector3(-dir.x, 0f, -dir.z);
            back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.zero;
            bool down = -dir.y >= cfg.jumpFrom;
            // The steeper it points, the more of the kick goes up.
            return down ? back * (cfg.jumpKick * Mathf.Sqrt(Mathf.Max(0f, 1f - dir.y * dir.y))) + Vector3.up * (cfg.jump * Mathf.Lerp(0.8f, 1f, Mathf.InverseLerp(cfg.jumpFrom, 0.9f, -dir.y))) : back * cfg.kick;
        }
    }
}
