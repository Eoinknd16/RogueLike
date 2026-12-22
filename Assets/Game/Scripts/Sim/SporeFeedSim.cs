using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The Spore Thrower's firing: patches of painted ground, the pressure that spraying builds, and the
    /// clouds that pressure is spent on. Plain C#; RunSim ticks it for a gun that has a SporeFeedConfig.
    /// </summary>
    public sealed class SporeFeedSim
    {
        public struct Patch
        {
            public Vector3 at;
            public float radius, age, left;
            /// <summary>Different for every patch, so the view can tell a new one from an old one in the same place.</summary>
            public int serial;
        }

        public struct Cloud
        {
            public Vector3 at;
            public float radius, damage, age, left;
            public int serial;
        }

        public struct Lob
        {
            public Vector3 from, to;
            public float t, pressure;
        }

        const float BiteEvery = 0.25f;

        readonly HordeSim horde;
        readonly BulletSim bullets;
        readonly System.Random rng = new(41);
        readonly List<int> near = new();
        readonly HashSet<int> inPatch = new(), inCloud = new();
        float held, sprayIn, biteIn;
        int globs, serial;
        bool wasHeld;

        public readonly List<Patch> Patches = new();
        public readonly List<Cloud> Clouds = new();
        public readonly List<Lob> Lobs = new();
        /// <summary>0 to 1. Built by spraying, spent on a cloud.</summary>
        public float Pressure { get; private set; }
        public bool Spraying { get; private set; }

        /// <summary>A glob left the muzzle.</summary>
        public event Action Sprayed;
        /// <summary>A cloud was thrown.</summary>
        public event Action Thrown;
        /// <summary>Tapped with too little pressure.</summary>
        public event Action Empty;
        /// <summary>A cloud opened here, this wide.</summary>
        public event Action<Vector3, float> Burst;
        /// <summary>A creature is standing in spores (a few times a second), for whatever else is in the feed.</summary>
        public event Action<int> Touched;

        public SporeFeedSim(HordeSim hordeSim, BulletSim bulletSim)
        {
            horde = hordeSim;
            bullets = bulletSim;
        }

        /// <summary>A different gun is in hand. What's already on the ground stays.</summary>
        public void LetGo()
        {
            held = 0f;
            wasHeld = Spraying = false;
            Pressure = 0f;
        }

        /// <param name="cfg">The feed of the gun in hand, or null for one without.</param>
        /// <param name="trigger">Fire button held, by someone alive to hold it.</param>
        /// <param name="damage">Multiplier on everything it does.</param>
        /// <param name="turnChance">Chance a second that a creature in a cloud changes sides (Spore Cap).</param>
        public void Tick(float dt, SporeFeedConfig cfg, bool trigger, Vector3 muzzle, Vector3 aim, float damage, float turnChance)
        {
            if (dt <= 0f)
            {
                // Frozen behind a menu. The finger's off the trigger, but that isn't a tap.
                held = 0f;
                wasHeld = Spraying = false;
                return;
            }
            Spraying = false;
            if (cfg != null) Trigger(dt, cfg, trigger, muzzle, aim, damage);
            TickLobs(dt, cfg);
            for (int i = Patches.Count - 1; i >= 0; i--)
            {
                var p = Patches[i];
                p.age += dt;
                p.left -= dt;
                if (p.left <= 0f) Patches.RemoveAt(i); else Patches[i] = p;
            }
            for (int i = Clouds.Count - 1; i >= 0; i--)
            {
                var c = Clouds[i];
                c.age += dt;
                c.left -= dt;
                if (c.left <= 0f) Clouds.RemoveAt(i); else Clouds[i] = c;
            }
            biteIn -= dt;
            if (biteIn > 0f || (Patches.Count == 0 && Clouds.Count == 0)) return;
            biteIn = BiteEvery;
            Bite(damage, turnChance);
        }

        void Trigger(float dt, SporeFeedConfig cfg, bool trigger, Vector3 muzzle, Vector3 aim, float damage)
        {
            sprayIn = Mathf.Max(0f, sprayIn - dt);
            lastFeed = cfg;
            if (!trigger)
            {
                if (wasHeld && held <= cfg.tapSeconds) Throw(cfg, muzzle, aim);
                held = 0f;
                wasHeld = false;
                return;
            }
            wasHeld = true;
            held += dt;
            if (held <= cfg.tapSeconds) return;

            Spraying = true;
            Pressure = Mathf.Min(1f, Pressure + dt / cfg.fillSeconds);
            if (sprayIn > 0f) return;
            sprayIn = cfg.sprayInterval;
            Vector3 dir = Off(Direction(muzzle, aim), cfg.globSpread);
            bullets.Fire(muzzle, dir * cfg.globSpeed, cfg.globDamage * damage, cfg.globRadius, cfg.sprayRange / cfg.globSpeed, isSecondary: globs++ % cfg.procEvery != 0);
            Paint(cfg, Land(muzzle, dir, Mathf.Min(cfg.sprayRange, Vector3.Distance(muzzle, aim))));
            Sprayed?.Invoke();
        }

        SporeFeedConfig lastFeed;

        static Vector3 Direction(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        Vector3 Off(Vector3 dir, float degrees)
        {
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            return Quaternion.AngleAxis((float)rng.NextDouble() * 360f, dir) * Quaternion.AngleAxis((float)rng.NextDouble() * degrees, side) * dir;
        }

        // Where something thrown that way ends up on the ground.
        Vector3 Land(Vector3 from, Vector3 dir, float reach)
        {
            Vector3 at = from + dir * reach;
            at.y = horde.Ground != null ? horde.Ground.Height(at) : 0f;
            return at;
        }

        // Spraying one place feeds the patch that's there. Elsewhere it starts a new one.
        void Paint(SporeFeedConfig cfg, Vector3 at)
        {
            float close = cfg.patchRadius * 0.6f;
            for (int i = 0; i < Patches.Count; i++)
            {
                Vector3 d = Patches[i].at - at;
                if (d.x * d.x + d.z * d.z > close * close || Mathf.Abs(d.y) > 2f) continue;
                var p = Patches[i];
                p.left = cfg.patchSeconds;
                Patches[i] = p;
                return;
            }
            while (Patches.Count >= cfg.maxPatches) Patches.RemoveAt(0);
            Patches.Add(new Patch { at = at, radius = cfg.patchRadius, left = cfg.patchSeconds, serial = ++serial });
        }

        void Throw(SporeFeedConfig cfg, Vector3 muzzle, Vector3 aim)
        {
            if (Pressure < cfg.cloudNeeds) { Empty?.Invoke(); return; }
            Lobs.Add(new Lob { from = muzzle, to = Land(muzzle, Direction(muzzle, aim), Mathf.Min(cfg.cloudRange, Vector3.Distance(muzzle, aim))), pressure = Pressure });
            Pressure = 0f;
            Thrown?.Invoke();
        }

        void TickLobs(float dt, SporeFeedConfig cfg)
        {
            cfg = cfg != null ? cfg : lastFeed;
            for (int i = Lobs.Count - 1; i >= 0; i--)
            {
                var l = Lobs[i];
                l.t += dt / cfg.cloudFlight;
                if (l.t < 1f) { Lobs[i] = l; continue; }
                Lobs.RemoveAt(i);
                float full = Mathf.InverseLerp(cfg.cloudNeeds, 1f, l.pressure);
                var cloud = new Cloud
                {
                    at = l.to, radius = Mathf.Lerp(cfg.cloudRadius.x, cfg.cloudRadius.y, full),
                    damage = Mathf.Lerp(cfg.cloudDamage.x, cfg.cloudDamage.y, full), left = cfg.cloudSeconds, serial = ++serial,
                };
                Clouds.Add(cloud);
                Burst?.Invoke(cloud.at, cloud.radius);
            }
        }

        // A few times a second: everything standing in spores, once each however many patches overlap.
        void Bite(float damage, float turnChance)
        {
            inPatch.Clear();
            inCloud.Clear();
            foreach (var p in Patches) Gather(p.at, p.radius, inPatch);
            var feed = lastFeed;
            foreach (int id in inPatch)
            {
                horde.Slow(id, feed.patchPace, BiteEvery * 2f);
                if (horde.Damage(id, feed.patchDamage * damage * BiteEvery, byPlayer: true, flash: false)) continue;
                Touched?.Invoke(id);
            }
            // Clouds don't stack either: the strongest one counts.
            Clouds.Sort((a, b) => b.damage.CompareTo(a.damage));
            foreach (var c in Clouds)
            {
                horde.QueryRadius(c.at, c.radius, near);
                foreach (int id in near.ToArray())
                {
                    if (!horde.IsAlive(id) || !horde.Hostile(id) || !inCloud.Add(id)) continue;
                    if (turnChance > 0f && !horde.IsElder(id) && rng.NextDouble() < turnChance * BiteEvery) { Turned?.Invoke(id); continue; }
                    if (!horde.Damage(id, c.damage * damage * BiteEvery, byPlayer: true, flash: false)) Touched?.Invoke(id);
                }
            }
        }

        /// <summary>Spores in a cloud got into this creature's head (Spore Cap).</summary>
        public event Action<int> Turned;

        void Gather(Vector3 at, float radius, HashSet<int> into)
        {
            horde.QueryRadius(at, radius, near);
            foreach (int id in near) if (horde.Hostile(id) && Mathf.Abs(horde.Position[id].y - at.y) < 2.5f) into.Add(id);
        }
    }
}
