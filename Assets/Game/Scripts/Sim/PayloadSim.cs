using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Pufferfish in the air. Plain C#; RunSim launches and ticks them.</summary>
    public sealed class PayloadSim
    {
        public struct Payload
        {
            public Vector3 at, velocity;
            public float age, damage;
            public int bounces, serial;
        }

        const float LongestStep = 0.02f;

        readonly HordeSim horde;
        readonly BulletSim bullets;
        readonly List<int> near = new();
        PayloadConfig cfg;
        int serial;

        public readonly List<Payload> Live = new();

        /// <summary>It bounced here, this fast.</summary>
        public event Action<Vector3, float> Bounced;
        /// <summary>It burst here, this wide.</summary>
        public event Action<Vector3, float> Burst;
        /// <summary>A creature was caught in a burst.</summary>
        public event Action<int> Caught;

        public PayloadSim(HordeSim hordeSim, BulletSim bulletSim)
        {
            horde = hordeSim;
            bullets = bulletSim;
        }

        /// <summary>How swollen one is, 0 to 1.</summary>
        public float Swollen(in Payload p) => cfg != null ? Mathf.Clamp01(p.age / cfg.fuse) : 0f;

        /// <summary>The speed and direction that carry it from one point to another, or as far that way as it goes.</summary>
        public static Vector3 Lob(PayloadConfig cfg, Vector3 from, Vector3 to)
        {
            Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float x = flat.magnitude, y = to.y - from.y, v2 = cfg.speed * cfg.speed, g = cfg.gravity;
            if (x < 0.05f) return (to - from).normalized * cfg.speed;
            flat /= x;
            if (g <= 0f) return (to - from).normalized * cfg.speed;
            float inside = v2 * v2 - g * (g * x * x + 2f * y * v2);
            float angle = inside >= 0f ? Mathf.Atan((v2 - Mathf.Sqrt(inside)) / (g * x)) : Mathf.PI * 0.25f;
            return (flat * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * cfg.speed;
        }

        public void Launch(PayloadConfig config, Vector3 muzzle, Vector3 aim, float damage)
        {
            cfg = config;
            while (Live.Count >= cfg.most) Explode(0, -1);
            Live.Add(new Payload { at = muzzle, velocity = Lob(cfg, muzzle, aim), damage = damage, serial = ++serial });
        }

        public void Tick(float dt)
        {
            if (cfg == null || dt <= 0f) return;
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                if (i >= Live.Count) continue;   // a burst set off others
                var p = Live[i];
                int steps = Mathf.Max(1, Mathf.CeilToInt(dt / LongestStep)), hit = -1;
                for (int s = 0; s < steps && hit < 0; s++)
                {
                    Step(ref p, dt / steps);
                    if (p.bounces == 0) hit = Touching(p.at);
                }
                Live[i] = p;
                if (hit >= 0 || p.age >= cfg.fuse) Explode(i, hit);
            }
        }

        int Touching(Vector3 at)
        {
            horde.QueryRadius(at, cfg.radius, near);
            foreach (int id in near)
            {
                float r = cfg.radius + horde.Radius(id);
                if (horde.Hostile(id) && (horde.Center(id) - at).sqrMagnitude <= r * r) return id;
            }
            return -1;
        }

        float Floor(Vector3 at) => horde.Ground != null ? horde.Ground.Height(at) : 0f;
        bool Solid(Vector3 at) => horde.Ground != null ? horde.Ground.Solid(at) : at.y < 0f;

        void Step(ref Payload p, float dt)
        {
            p.age += dt;
            p.velocity += Vector3.down * (cfg.gravity * dt);
            Vector3 next = p.at + p.velocity * dt, foot = Vector3.down * cfg.radius;
            if (!Solid(next + foot)) { p.at = next; return; }

            float speed = p.velocity.magnitude;
            Vector3 normal = Normal(p.at, next, foot, p.velocity);
            Vector3 into = Vector3.Project(p.velocity, normal);
            p.velocity = (p.velocity - into) * cfg.slide - into * cfg.bounce;
            p.bounces++;
            if (normal.y > 0.3f)
            {
                next.y = Floor(next) + cfg.radius;
                // Out of bounce: it rolls to a stop.
                if (p.velocity.y < 1f) p.velocity.y = Mathf.Max(0f, p.velocity.y);
                p.at = next;
            }
            if (speed > 1.5f) Bounced?.Invoke(p.at, speed);
        }

        // Which way the thing it ran into faces: a wall if going round it on one side is clear, else the slope of the ground.
        Vector3 Normal(Vector3 at, Vector3 next, Vector3 foot, Vector3 velocity)
        {
            if (horde.Ground == null) return Vector3.up;
            bool wall = Floor(next) > at.y + 0.35f || (!horde.Ground.Walkable(next) && Solid(new Vector3(next.x, at.y + 0.5f, next.z)));
            if (wall)
            {
                bool x = Solid(new Vector3(next.x, at.y, at.z)), z = Solid(new Vector3(at.x, at.y, next.z));
                Vector3 n = new Vector3(x || !z ? -Mathf.Sign(velocity.x) : 0f, 0f, z || !x ? -Mathf.Sign(velocity.z) : 0f);
                return n.normalized;
            }
            const float d = 0.4f;
            return new Vector3(Floor(next - Vector3.right * d) - Floor(next + Vector3.right * d), 2f * d,
                Floor(next - Vector3.forward * d) - Floor(next + Vector3.forward * d)).normalized;
        }

        void Explode(int i, int direct)
        {
            var p = Live[i];
            Live.RemoveAt(i);
            float radius = Mathf.Lerp(cfg.blastRadius.x, cfg.blastRadius.y, Mathf.Clamp01(p.age / cfg.fuse));
            horde.QueryRadius(p.at, radius, near);
            var caught = near.ToArray();
            if (direct >= 0) horde.Damage(direct, cfg.damage * cfg.directBonus * p.damage, byPlayer: true);
            horde.Blast(p.at, radius, cfg.damage * p.damage, null);
            foreach (int id in caught) if (horde.IsAlive(id)) Caught?.Invoke(id);
            for (int s = 0; s < cfg.spines; s++)
            {
                float a = (s + 0.5f * (p.serial % 2)) * Mathf.PI * 2f / cfg.spines, up = s % 2 == 0 ? 0.06f : 0.3f;
                bullets.Fire(p.at + Vector3.up * 0.25f, new Vector3(Mathf.Cos(a), up, Mathf.Sin(a)).normalized * cfg.spineSpeed, cfg.spineDamage * p.damage, 0.08f, cfg.spineLife, isSecondary: true);
            }
            Burst?.Invoke(p.at, radius);
        }
    }
}
