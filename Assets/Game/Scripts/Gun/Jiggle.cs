using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A weight on a spring at the end of a short arm. It keeps up with whatever carries it at a steady speed, and
    /// lags, swings and settles when that starts, stops or turns. Gives something attached some weight of its own.
    /// </summary>
    public struct Jiggle
    {
        const float Step = 1f / 120f;
        Vector3 at, velocity, lastHome;
        bool live;

        /// <summary>Knocks it, m/s.</summary>
        public void Push(Vector3 speed) => velocity += speed;

        /// <summary>How far it has swung about its root, as a turn in the world.</summary>
        /// <param name="root">Where it's attached.</param>
        /// <param name="way">Which way it stands out when nothing is moving.</param>
        /// <param name="loose">0: rigid. 1: as loose as the config allows.</param>
        public Quaternion Swing(Vector3 root, Vector3 way, float loose, float size, PipBodyConfig cfg, float dt)
        {
            if (cfg == null || loose <= 0f) return Quaternion.identity;
            float arm = cfg.partArm * size;
            Vector3 home = root + way * arm;
            // Starting out, or moved across the map.
            if (!live || (home - lastHome).sqrMagnitude > 4f) { at = lastHome = home; velocity = Vector3.zero; live = true; }
            if (dt > 0f)
            {
                Vector3 carried = (home - lastHome) / dt, from = lastHome;
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt / Step), 1, 12);
                float h = dt / steps;
                for (int i = 1; i <= steps; i++)
                {
                    // Where it hangs from now, not where that's about to be: otherwise it leans ahead at a steady run.
                    Vector3 rest = Vector3.Lerp(from, home, (i - 1) / (float)steps);
                    velocity += ((rest - at) * cfg.partStiffness - (velocity - carried) * cfg.partDamping + Vector3.down * (cfg.partWeight * size)) * h;
                    at += velocity * h;
                }
                lastHome = home;
            }
            Vector3 to = at - root;
            if (to.sqrMagnitude < 1e-8f) return Quaternion.identity;
            return Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(way, to), cfg.partMost * loose);
        }
    }
}
