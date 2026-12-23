using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Everywhere the player's shots, blasts and sprays went since last asked, so things in the world that aren't
    /// creatures (bells, fans, teeth, chains) can tell they've been struck, whatever gun did it.
    /// </summary>
    public sealed class Strikes
    {
        struct Path { public Vector3 from, step; public float radius; }

        readonly List<Path> paths = new();

        public void Clear() => paths.Clear();

        public void Along(Vector3 from, Vector3 to, float radius) => paths.Add(new Path { from = from, step = to - from, radius = radius });

        public void At(Vector3 middle, float radius) => paths.Add(new Path { from = middle, radius = radius });

        /// <summary>Takes in where every bullet went during the last step.</summary>
        public void Read(BulletSim bullets, float dt)
        {
            for (int k = 0; k < bullets.Count; k++)
            {
                int b = bullets.Live[k];
                Vector3 step = bullets.Velocity[b] * dt;
                Along(bullets.Position[b] - step, bullets.Position[b], bullets.Radius[b]);
            }
        }

        /// <summary>True if anything touched a ball here. Gives the way it was going.</summary>
        public bool Touched(Vector3 middle, float radius, out Vector3 way)
        {
            foreach (var p in paths)
            {
                Vector3 rel = middle - p.from;
                float length = p.step.sqrMagnitude, t = length > 1e-6f ? Mathf.Clamp01(Vector3.Dot(rel, p.step) / length) : 0f, reach = radius + p.radius;
                if ((rel - p.step * t).sqrMagnitude > reach * reach) continue;
                way = length > 1e-6f ? p.step.normalized : rel.sqrMagnitude > 1e-6f ? rel.normalized : Vector3.forward;
                return true;
            }
            way = Vector3.zero;
            return false;
        }
    }
}
