using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The Mother Toad's lost ones. They sit about calling until somebody finds them, hop along behind in a line, and go
    /// over the fence into the pen one after another. They run for it by themselves if it all goes wrong. Looks only.
    /// </summary>
    public sealed class Ducklings : MonoBehaviour
    {
        enum Doing { Lost, Along, Home, In }

        sealed class Toadlet
        {
            public Tagalong walk;
            public Doing doing;
            public float seed, size, call, wait, joy, look;
            public Vector3 from, to;
            public float leap = -1f;
            public bool settled;   // the pen draws it now
            public Light glow;
        }

        BeforeConfig cfg;
        ToadConfig toad;
        Transform leader;
        Trail trail;
        Func<Vector3, Vector3> ground;
        RigDrawer rig;
        readonly List<Toadlet> all = new();
        Vector3 pen;
        float penRadius, along;

        /// <summary>One of them says something: where, and how high.</summary>
        public event Action<Vector3, float> Called;
        /// <summary>The last of them's in the pen.</summary>
        public event Action AllIn;

        public int Count => all.Count;
        /// <summary>Which are home, or nearly: one bit each. For saving.</summary>
        public int HomeMask { get; private set; }
        /// <summary>How many are behind the player now, and how many are, or are about to be, in the pen.</summary>
        public int Following { get; private set; }
        public int Homeward { get; private set; }
        public int Found => Following + Homeward;
        /// <summary>How many are on their way in, or waiting there for the others.</summary>
        public int OnTheWay { get; private set; }
        /// <summary>How far back the last of them is: whoever's next goes behind that.</summary>
        public float LineLength => Following > 0 ? cfg.firstBehind * 0.6f + Following * cfg.toadletGap : 0f;

        public static Ducklings Build(BeforeConfig config, ToadConfig toadConfig, MaterialFactory mats, Transform parent, Transform follow, Trail footsteps, Func<Vector3, Vector3> onGround, Vector3 penAt, float radius, int home)
        {
            var d = new GameObject("Lost Toadlets").AddComponent<Ducklings>();
            d.transform.SetParent(parent, false);
            (d.cfg, d.toad, d.leader, d.trail, d.ground, d.pen, d.penRadius) = (config, toadConfig, follow, footsteps, onGround, penAt, radius);
            var family = toadConfig.family;
            d.rig = new RigDrawer(toadConfig.rig != null ? toadConfig.rig : family.rig, family.anim, hopper: true, mats, config.toadletsAt.Count);
            for (int i = 0; i < config.toadletsAt.Count; i++)
            {
                Vector3 at = onGround(new Vector3(config.toadletsAt[i].x, 0f, config.toadletsAt[i].y));
                var t = new Toadlet { walk = new Tagalong(at, i * 97f), seed = i * 2.3f + 0.7f, size = 0.86f + 0.09f * (i * 3 % 4), call = i * 0.8f };
                d.all.Add(t);
                if ((home & 1 << i) != 0)
                {
                    // Taken home another day. The pen draws it.
                    (t.doing, t.settled) = (Doing.In, true);
                    d.HomeMask |= 1 << i;
                    d.Homeward++;
                    continue;
                }
                if (config.lostGlowRange <= 0f) continue;
                t.glow = new GameObject("Glow").AddComponent<Light>();
                t.glow.transform.SetParent(d.transform, false);
                t.glow.transform.position = at + Vector3.up * 1.3f;
                (t.glow.type, t.glow.color, t.glow.range, t.glow.intensity) = (LightType.Point, config.lostGlow, config.lostGlowRange, config.lostGlowIntensity);
            }
            return d;
        }

        /// <summary>A lost one near enough to pick up, or -1.</summary>
        public int Near(Vector3 feet)
        {
            for (int i = 0; i < all.Count; i++)
                if (all[i].doing == Doing.Lost && (all[i].walk.at - feet).sqrMagnitude < cfg.toadletReach * cfg.toadletReach) return i;
            return -1;
        }

        public void Take(int i)
        {
            all[i].doing = Doing.Along;
            PutOut(all[i]);
            all[i].joy = 1f;
            // It may have been jumping up and down on the spot, which is no way to set off.
            all[i].walk.Put(all[i].walk.at);
            all[i].call = 0f;
            Following++;
        }

        /// <summary>Everybody who's here, over the fence.</summary>
        public void LetIn(bool frightened = false)
        {
            int n = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].doing != Doing.Along) continue;
                (all[i].doing, all[i].wait) = (Doing.Home, (frightened ? 0.12f : 0.32f) * n++);
                HomeMask |= 1 << i;
            }
            Homeward += Following;
            OnTheWay += Following;
            Following = 0;
        }

        /// <summary>The player's somewhere else all of a sudden: each of these to a place of its own.</summary>
        public void Gather(Func<int, Vector3> place)
        {
            int n = 0;
            foreach (var t in all) if (t.doing == Doing.Along) t.walk.Put(place(n++));
        }

        /// <summary>The ones nobody found aren't there any more.</summary>
        public void ForgetLost()
        {
            foreach (var t in all) if (t.doing == Doing.Lost) PutOut(t);
            all.RemoveAll(t => t.doing == Doing.Lost);
        }

        static void PutOut(Toadlet t) { if (t.glow != null) Destroy(t.glow.gameObject); }

        void LateUpdate()
        {
            if (rig == null || leader == null) return;
            float dt = GameMenu.Frozen ? 0f : Time.deltaTime, time = Time.time;
            var family = toad.family;
            var gait = new Gait { hops = true, pace = cfg.pace, hop = cfg.hop * 0.62f, hopSeconds = family.hopDuration * 0.72f, hopHeight = 0.42f, hopRest = 0.16f };
            rig.Clear();
            int place = 0;
            bool someIn = false, allIn = true;
            foreach (var t in all)
            {
                var w = t.walk;
                float near = Flat(leader.position - w.at).magnitude;
                t.joy = Mathf.MoveTowards(t.joy, 0f, dt * 0.7f);
                if (t.glow != null) t.glow.enabled = near < 60f;
                if (t.doing == Doing.Along) w.Follow(trail, cfg.firstBehind * 0.6f + place++ * cfg.toadletGap, gait, cfg.lostAt, dt, ground, leader.position);
                else if (t.doing == Doing.Lost)
                {
                    w.landed += dt;
                    // Somebody! It can hardly keep still.
                    if (near < 11f) w.yaw = Mathf.MoveTowardsAngle(w.yaw, Yaw(leader.position - w.at), 260f * dt);
                    else if ((t.look -= dt) <= 0f) (t.look, w.yaw) = (UnityEngine.Random.Range(1.2f, 3f), w.yaw + UnityEngine.Random.Range(-70f, 70f));
                    if (w.hop >= 0f && (w.hop += dt / gait.hopSeconds) >= 1f) (w.hop, w.landed) = (-1f, 0f);
                    else if (w.hop < 0f && near < 11f && w.landed > 0.5f + 0.4f * Mathf.Repeat(t.seed, 1f)) w.hop = 0f;
                }
                else if (t.doing == Doing.Home) GoHome(t, gait, dt);
                someIn |= t.doing == Doing.In;
                allIn &= t.doing != Doing.Home;

                if (t.doing != Doing.In && (t.call -= dt) <= 0f)
                {
                    t.call = t.doing == Doing.Lost ? UnityEngine.Random.Range(cfg.calls.x, cfg.calls.y) : UnityEngine.Random.Range(4f, 11f);
                    if (near < cfg.heard) Called?.Invoke(w.at, 0.94f + 0.16f * Mathf.Repeat(t.seed * 0.7f, 1f) + 0.2f * t.joy);
                }
                if (t.settled || near > 90f) continue;
                Draw(t, gait, family, time);
            }
            rig.Draw();
            if (!someIn || !allIn || OnTheWay == 0) return;
            OnTheWay = 0;
            foreach (var t in all) t.settled |= t.doing == Doing.In;
            AllIn?.Invoke();
        }

        // To the fence, over it, and in.
        void GoHome(Toadlet t, in Gait gait, float dt)
        {
            var w = t.walk;
            if (t.leap < 0f)
            {
                if (w.hop >= 0f)
                {
                    // Called half way through a hop: down it comes first.
                    w.at.y = Mathf.MoveTowards(w.at.y, ground(w.at).y, 3f * dt);
                    if (w.at.y <= ground(w.at).y + 0.01f) (w.hop, w.landed) = (-1f, 0f);
                }
                if ((t.wait -= dt) > 0f) return;
                Vector3 to = Flat(pen - w.at);
                float far = to.magnitude;
                bool over = far < penRadius + 2.6f;
                float a = t.seed * 2.4f;
                Vector3 goal = over ? pen + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (penRadius * 0.45f) : w.at + to.normalized * Mathf.Min(gait.hop.y * 1.25f, far - penRadius - 1.4f);
                (t.from, t.to, t.leap, w.yaw) = (w.at, ground(goal), 0f, Yaw(to));
                t.wait = 0.05f;
                return;
            }
            bool last = Flat(t.to - pen).magnitude < penRadius;
            t.leap += dt / (gait.hopSeconds * (last ? 1.5f : 0.85f));
            float u = Mathf.Clamp01(t.leap);
            w.hop = u < 1f ? u : -1f;
            w.at = Vector3.Lerp(t.from, t.to, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * (last ? 1.9f : gait.hopHeight));
            if (u < 1f) return;
            (t.leap, w.landed, w.at) = (-1f, 0f, t.to);
            if (last) t.doing = Doing.In;
        }

        void Draw(Toadlet t, in Gait gait, EnemyFamilyConfig family, float time)
        {
            var w = t.walk;
            float up = t.doing == Doing.Lost && w.hop >= 0f ? Mathf.Sin(Mathf.Clamp01(w.hop) * Mathf.PI) * 0.22f : 0f, land = Mathf.Clamp01(1f - w.landed / 0.16f);
            var pose = new RigPose { time = time, seed = t.seed, hop = w.hop, awake = true, land = land, startle = Mathf.Max(t.joy, t.doing == Doing.Lost ? 0.5f : 0f) };
            float size = cfg.toadletScale * family.model.scale * t.size, flat = 1f - 0.25f * land + 0.02f * Mathf.Sin(time * 3f + t.seed);
            rig.Add(Matrix4x4.TRS(w.at + Vector3.up * up, Quaternion.Euler(w.hop >= 0f ? Mathf.Lerp(-16f, 16f, w.hop) : 0f, w.yaw, 0f), new Vector3(2f - flat, flat, 2f - flat) * size), pose);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        static float Yaw(Vector3 v) => v.x * v.x + v.z * v.z > 1e-4f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : 0f;
    }
}
