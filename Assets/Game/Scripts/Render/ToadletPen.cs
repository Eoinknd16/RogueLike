using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The Mother Toad's brood, growing up in a pen. They hop about, look at whoever comes, and keep out of the way of their feet. Looks only.</summary>
    public sealed class ToadletPen : MonoBehaviour
    {
        struct Toadlet { public Vector3 at, from, to; public float yaw, hop, rest, land, size, seed, croak; }

        CampConfig cfg;
        ToadConfig toad;
        Transform watched;
        Func<Vector3, Vector3> ground;
        RigDrawer rig;
        Toadlet[] all;
        float hopSeconds;

        /// <summary>One of them says something, here.</summary>
        public event Action<Vector3> Croaked;
        /// <summary>Whether whoever's come is somebody to keep right away from.</summary>
        public Func<bool> Afraid { get; set; }

        public static ToadletPen Build(CampConfig camp, ToadConfig toadConfig, int count, MaterialFactory mats, Transform parent, Vector3 at, Transform watch, Func<Vector3, Vector3> onGround)
        {
            var pen = new GameObject("Toadlets").AddComponent<ToadletPen>();
            pen.transform.SetParent(parent, false);
            pen.transform.position = at;
            (pen.cfg, pen.toad, pen.watched, pen.ground) = (camp, toadConfig, watch, onGround);
            var family = toadConfig.family;
            pen.rig = new RigDrawer(toadConfig.rig != null ? toadConfig.rig : family.rig, family.anim, hopper: true, mats, count);
            pen.hopSeconds = Mathf.Max(0.2f, family.hopDuration);
            pen.all = new Toadlet[count];
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.39996f;
                pen.all[i] = new Toadlet
                {
                    at = onGround(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (camp.penRadius * 0.8f * Mathf.Sqrt((i + 0.5f) / count))),
                    yaw = i * 77f, hop = -1f, rest = UnityEngine.Random.Range(0.2f, camp.toadletRests.y), land = 1f,
                    size = 0.8f + 0.4f * UnityEngine.Random.value, seed = i * 1.7f, croak = UnityEngine.Random.Range(1f, 9f),
                };
            }
            return pen;
        }

        void LateUpdate()
        {
            Vector3 who = watched != null ? watched.position : transform.position + Vector3.forward * 50f, middle = transform.position;
            if ((who - middle).sqrMagnitude > 70f * 70f) return;
            float dt = Time.deltaTime, time = Time.time, keepsOff = Afraid != null && Afraid() ? cfg.toadletAfraid : cfg.toadletShy;
            var family = toad.family;
            rig.Clear();
            for (int i = 0; i < all.Length; i++)
            {
                ref var t = ref all[i];
                Vector3 to = Flat(who - t.at);
                float near = to.magnitude;
                t.land += dt / 0.16f;
                if (t.hop < 0f)
                {
                    bool shy = near < keepsOff;
                    t.rest -= dt * (shy ? 6f : 1f);
                    // Has a look at whoever's come.
                    if (near < 9f && !shy) t.yaw = Mathf.MoveTowardsAngle(t.yaw, Yaw(to), 220f * dt);
                    if (t.rest <= 0f)
                    {
                        Vector3 goal;
                        // With their backs to the far side already, all they can do is shuffle about there.
                        if (shy && Flat(t.at - middle).magnitude > cfg.penRadius * 0.85f && Vector3.Dot(t.at - middle, to) < 0f) goal = t.at + Quaternion.Euler(0f, UnityEngine.Random.value < 0.5f ? 90f : -90f, 0f) * to.normalized * 0.4f;
                        else if (shy) goal = t.at - to.normalized * 1.3f;
                        else
                        {
                            Vector2 about = UnityEngine.Random.insideUnitCircle * cfg.penRadius;
                            goal = t.at + Vector3.ClampMagnitude(middle + new Vector3(about.x, 0f, about.y) - t.at, 1.2f);
                        }
                        Vector3 off = Flat(goal - middle);
                        if (off.magnitude > cfg.penRadius) goal = middle + off.normalized * cfg.penRadius;
                        if (!shy && Flat(goal - t.at).magnitude < 0.25f) goal = middle + Quaternion.Euler(0f, UnityEngine.Random.Range(-60f, 60f), 0f) * -Flat(t.at - middle) * 0.5f;
                        (t.from, t.to, t.hop) = (t.at, ground(goal), 0f);
                        t.yaw = Yaw(Flat(t.to - t.from));
                    }
                }
                else
                {
                    t.hop += dt / hopSeconds;
                    float u = Mathf.Clamp01(t.hop);
                    t.at = Vector3.Lerp(t.from, t.to, u);
                    if (t.hop >= 1f)
                    {
                        t.hop = -1f;
                        t.land = 0f;
                        t.rest = UnityEngine.Random.Range(cfg.toadletRests.x, cfg.toadletRests.y);
                    }
                }
                if ((t.croak -= dt) <= 0f)
                {
                    t.croak = UnityEngine.Random.Range(5f, 16f);
                    if (near < 25f) Croaked?.Invoke(t.at);
                }
                float up = t.hop >= 0f ? Mathf.Sin(Mathf.Clamp01(t.hop) * Mathf.PI) * 0.45f : 0f, land = Mathf.Clamp01(1f - t.land), crouch = t.hop < 0f && t.rest < 0.15f ? 1f - t.rest / 0.15f : 0f;
                var pose = new RigPose { time = time, seed = t.seed, hop = t.hop, awake = true, land = land, crouch = Mathf.Clamp01(crouch), startle = near < keepsOff + 1f ? 1f : 0f };
                float size = cfg.toadletScale * family.model.scale * t.size, flat = 1f - 0.25f * land - 0.15f * pose.crouch + 0.02f * Mathf.Sin(time * 3f + t.seed);
                rig.Add(Matrix4x4.TRS(t.at + Vector3.up * up, Quaternion.Euler(t.hop >= 0f ? Mathf.Lerp(-16f, 16f, t.hop) : 0f, t.yaw, 0f), new Vector3(2f - flat, flat, 2f - flat) * size), pose);
            }
            rig.Draw();
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        static float Yaw(Vector3 v) => v.sqrMagnitude > 1e-4f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : 0f;
    }
}
