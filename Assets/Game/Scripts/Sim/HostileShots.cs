using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Shots fired at the player, as a plain list. Straight ones hit the first thing they meet; lobbed ones come
    /// down on a marked spot and burst. Anything that shoots can use it.
    /// </summary>
    public sealed class HostileShots
    {
        public struct Shot
        {
            public Vector3 position, velocity, target;
            public float radius, damage, life, burst, gravity, flight;
            public Color color;
            /// <summary>0: a hot ball. Otherwise something its owner draws: the first thing it throws is 1.</summary>
            public int thing;
        }

        public const int Most = 160;
        readonly HordeSim horde;
        readonly List<Shot> shots = new();

        public IReadOnlyList<Shot> Live => shots;
        /// <summary>Places lobbed shots are about to land.</summary>
        public readonly List<GroundWarning> Warnings = new();
        /// <summary>Where one ended, how wide it burst (0: it just hit something), and its colour.</summary>
        public event Action<Vector3, float, Color> Ended;

        public HostileShots(HordeSim hordeSim) => horde = hordeSim;

        public void Clear() => shots.Clear();

        public void Fire(Vector3 from, Vector3 velocity, float damage, float radius, Color color, float burst = 0f, float life = 4f)
        {
            if (shots.Count >= Most) return;
            shots.Add(new Shot { position = from, velocity = velocity, damage = damage, radius = radius, life = life, burst = burst, color = color, flight = life });
        }

        /// <summary>Throws one to come down on a spot after this many seconds.</summary>
        public void Lob(Vector3 from, Vector3 at, float seconds, float damage, float radius, float burst, Color color, int thing = 0)
        {
            if (shots.Count >= Most) return;
            const float gravity = 14f;
            seconds = Mathf.Max(0.3f, seconds);
            Vector3 v = (at - from) / seconds;
            v.y += 0.5f * gravity * seconds;
            shots.Add(new Shot { position = from, velocity = v, target = at, damage = damage, radius = radius, life = seconds, flight = seconds, burst = burst, gravity = gravity, color = color, thing = thing });
        }

        /// <summary>Moves them all. Returns the damage to the player, which is also in the horde's list of hits.</summary>
        public float Tick(float dt, in PlayerTarget player, bool playerAlive)
        {
            Warnings.Clear();
            float hurt = 0f;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                Vector3 from = s.position;
                s.velocity.y -= s.gravity * dt;
                s.position += s.velocity * dt;
                s.life -= dt;
                bool lobbed = s.gravity > 0f;
                if (lobbed) Warnings.Add(new GroundWarning { at = s.target, radius = s.burst, t = 1f - Mathf.Clamp01(s.life / s.flight) });
                bool hit = playerAlive && !lobbed && Touches(from, s.position, s.radius, player);
                bool ground = !lobbed && Under(s.position);
                if (hit || ground || s.life <= 0f)
                {
                    if (lobbed) s.position = s.target;
                    if (s.burst > 0f)
                    {
                        Vector3 d = player.position - s.position;
                        float high = d.y;
                        d.y = 0f;
                        if (playerAlive && (hit || (d.magnitude <= s.burst + player.radius && Mathf.Abs(high) < s.burst + player.height)))
                            hurt += horde.HurtPlayer(-1, s.position, s.damage, blast: true);
                    }
                    else if (hit) hurt += horde.HurtPlayer(-1, from, s.damage, blast: false);
                    if (hit || ground || s.burst > 0f) Ended?.Invoke(s.position, s.burst, s.color);
                    shots.RemoveAt(i);
                    continue;
                }
                shots[i] = s;
            }
            return hurt;
        }

        bool Under(Vector3 p) => horde.Ground != null ? horde.Ground.Solid(p) : p.y <= 0f;

        // The shot's path this step against the player's body, a standing capsule.
        static bool Touches(Vector3 a, Vector3 b, float radius, in PlayerTarget player)
        {
            float reach = radius + player.radius;
            Vector3 step = b - a;
            float lengthSq = new Vector2(step.x, step.z).sqrMagnitude;
            Vector3 to = player.position - a;
            float t = lengthSq > 1e-8f ? Mathf.Clamp01((to.x * step.x + to.z * step.z) / lengthSq) : 0f;
            Vector3 near = a + step * t;
            return new Vector2(player.position.x - near.x, player.position.z - near.z).sqrMagnitude <= reach * reach
                && near.y > player.position.y - radius && near.y < player.position.y + player.height + radius;
        }
    }
}
