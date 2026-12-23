using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws what's on a road from what its rules say is happening. One class for all of them: each only sets up its own things.</summary>
    public sealed class RoadView : MonoBehaviour
    {
        RoadSim sim;
        RoadConfig cfg;
        RunController run;
        MaterialFactory mats;
        Action draw;
        int gold, dust;
        float fxIn;

        public static RoadView Build(RoadSim sim, RoadConfig cfg, RunController run, MaterialFactory mats, Transform parent)
        {
            var view = new GameObject("Road: " + sim.Sight.id).AddComponent<RoadView>();
            view.transform.SetParent(parent, false);
            view.transform.position = sim.At;
            (view.sim, view.cfg, view.run, view.mats) = (sim, cfg, run, mats);
            view.gold = run.FxColor(new Color(1f, 0.8f, 0.3f));
            view.dust = run.SoftFx(run.Config.horde.slamDust);
            switch (sim)
            {
                case BellRoad bell: view.Bell(bell); break;
                case ConvoyRoad convoy: view.Convoy(convoy); break;
                case CapsRoad caps: view.Caps(caps); break;
                case TwinsRoad twins: view.Twins(twins); break;
                case PufferRoad puffer: view.Puffer(puffer); break;
            }
            return view;
        }

        void LateUpdate()
        {
            if (sim != null && sim.Active) draw?.Invoke();
        }

        // ---------- pieces ----------

        Transform Model(in PrefabModel model, Vector3 at, Quaternion turn, float scale = 1f)
        {
            var root = new GameObject("Piece").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(at, turn);
            root.localScale = Vector3.one * scale;
            mats.Convert(model.Spawn(root, "Model"));
            return root;
        }

        bool Every(float seconds)
        {
            if ((fxIn -= Time.deltaTime) > 0f) return false;
            fxIn = seconds;
            return true;
        }

        void Spray(Vector3 at, int many, float speed, int color, float size = 0.16f)
        {
            for (int i = 0; i < many; i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.25f;
                run.Fx.SpawnShard(at, way * (speed * (0.4f + 0.7f * UnityEngine.Random.value)), 15f, size * (0.6f + UnityEngine.Random.value), 0.9f, color);
            }
        }

        // ---------- the bell ----------

        void Bell(BellRoad bell)
        {
            // On its side, dug in where it fell.
            var hub = new GameObject("Hub").transform;
            hub.SetParent(transform, false);
            hub.SetPositionAndRotation(bell.Middle, Quaternion.identity);
            var lying = Quaternion.LookRotation(bell.Forward) * Quaternion.Euler(74f, 0f, 8f);
            var model = Model(cfg.bell, bell.Middle, lying);
            model.SetParent(hub, true);
            var solid = hub.gameObject.AddComponent<SphereCollider>();
            solid.radius = cfg.bellRadius * 0.9f;
            bell.Rang += caught =>
            {
                run.Fx.Spawn(bell.Middle, cfg.bellRadius, cfg.bellReach * 0.55f, 0.45f, gold, 0.35f);
                Spray(bell.Middle, 18, 7f, gold, 0.1f);
                run.SlowTime(caught >= cfg.bellCatch ? 0.25f : 0f);
            };
            draw = () =>
            {
                float t = bell.SinceRung, swing = Mathf.Exp(-t * 1.6f) * 15f * Mathf.Sin(t * 26f);
                hub.localRotation = Quaternion.AngleAxis(swing, Vector3.Cross(Vector3.up, bell.Way));
                // The air shakes round it while it hums.
                if (t < 2f && Every(0.16f)) run.Fx.Spawn(bell.Middle, cfg.bellRadius, cfg.bellRadius * (2.2f + 2f * t), 0.35f, gold, 0.2f * (1f - t * 0.5f));
            };
        }

        // ---------- the convoy ----------

        void Convoy(ConvoyRoad convoy)
        {
            var pods = new List<(ConvoyRoad.Pod pod, Transform model, float phase)>();
            foreach (var p in convoy.Pods)
            {
                Vector3 off = (pods.Count % 2 == 0 ? 1f : -1f) * cfg.podStalkReach * SideOf(p);
                Vector3 root = p.ground + off;
                if (run.Horde.Ground != null) root.y = run.Horde.Ground.Height(root);
                var stalk = Model(cfg.podStalk, root, Quaternion.LookRotation(Vector3.Cross(-off.normalized, Vector3.up)));
                // Reaches from the roadside to where the pod hangs.
                stalk.localScale = new Vector3(1f, (p.at.y - root.y + cfg.podRadius) / 6f, 1f);
                pods.Add((p, Model(cfg.pod, p.at, Quaternion.identity), UnityEngine.Random.value * 6f));
            }
            int red = run.FxColor(new Color(0.95f, 0.25f, 0.2f));
            convoy.Burst += (at, radius) => Spray(at + Vector3.up * 0.4f, 10, 8f, red);
            draw = () =>
            {
                foreach (var (pod, model, phase) in pods)
                {
                    float time = Time.time;
                    if (pod.falling >= 0f)
                    {
                        float t = Mathf.Clamp01(pod.falling / Mathf.Max(0.05f, cfg.podFall));
                        model.position = Vector3.Lerp(pod.at, pod.ground, t * t);
                        model.Rotate(260f * Time.deltaTime, 0f, 120f * Time.deltaTime);
                        continue;
                    }
                    float ripe = pod.grown, throb = ripe >= 1f ? 1f + 0.05f * Mathf.Sin(time * 4f + phase) : 1f;
                    model.SetPositionAndRotation(pod.at, Quaternion.Euler(5f * Mathf.Sin(time * 1.3f + phase), phase * 50f, 6f * Mathf.Sin(time * 1.1f + phase)));
                    model.localScale = Vector3.one * (Mathf.Max(0.02f, Mathf.SmoothStep(0f, 1f, ripe)) * throb);
                }
            };

            Vector3 SideOf(ConvoyRoad.Pod p)
            {
                // Square to the way they march there.
                Vector3 a = p.ground, best = sim.Side;
                float near = float.MaxValue;
                var path = sim.Sight.path;
                for (int i = 1; i < path.Count; i++)
                {
                    Vector3 from = new(path[i - 1].x, 0f, path[i - 1].y), to = new(path[i].x, 0f, path[i].y), mid = (from + to) * 0.5f;
                    float d = new Vector2(mid.x - a.x, mid.z - a.z).magnitude;
                    if (d < near) { near = d; best = Vector3.Cross(Vector3.up, (to - from).normalized); }
                }
                return best;
            }
        }

        // ---------- the caps ----------

        void Caps(CapsRoad caps)
        {
            var models = new List<Transform>();
            for (int i = 0; i < caps.Count; i++) models.Add(Model(cfg.cap, caps.Cap(i), Quaternion.Euler(0f, i * 73f, 0f)));
            int spores = run.SoftFx(new Color(0.55f, 1f, 0.85f, 0.4f));
            var before = new float[caps.Count];
            for (int i = 0; i < before.Length; i++) before[i] = 100f;
            draw = () =>
            {
                for (int i = 0; i < models.Count; i++)
                {
                    float t = caps.Sprung[i];
                    if (t < before[i])
                    {
                        for (int k = 0; k < 9; k++)
                        {
                            Vector3 way = UnityEngine.Random.insideUnitSphere * 3f;
                            way.y = 1.5f + UnityEngine.Random.value * 2f;
                            run.Fx.SpawnShard(caps.Cap(i) + Vector3.up * cfg.capHeight + way * 0.3f, way, 1f, 0.9f, 0.8f, spores);
                        }
                    }
                    before[i] = t;
                    // Flat for a moment, then up past where it was, and wobbling till it settles.
                    float dip = -0.55f * Mathf.Exp(-t * 5f) * Mathf.Cos(t * 21f), idle = 0.02f * Mathf.Sin(Time.time * 1.7f + i * 2f), tall = 1f + dip + idle;
                    models[i].localScale = new Vector3(1f - dip * 0.45f, tall, 1f - dip * 0.45f);
                }
            };
        }

        // ---------- the two caches ----------

        void Twins(TwinsRoad twins)
        {
            var family = cfg.twins;
            var rig = new RigDrawer(family.rig, family.anim, hopper: false, mats, 2);
            var spit = mats.Primitive(PrimitiveType.Sphere, cfg.twinSpit, transform, "Spit", keepCollider: false).transform;
            spit.GetComponent<Renderer>().sharedMaterial = mats.Glow(cfg.twinSpit);
            spit.gameObject.SetActive(false);
            int slime = run.FxColor(cfg.twinSpit);
            var there = new bool[2];
            var solid = new SphereCollider[2];
            float size = cfg.twinScale * family.model.scale;
            for (int i = 0; i < 2; i++)
            {
                solid[i] = new GameObject("Bulk").AddComponent<SphereCollider>();
                solid[i].transform.SetParent(transform, false);
                solid[i].transform.position = twins.Pair[i].at + Vector3.up * (size * 0.5f);
                solid[i].radius = size * 0.55f;
            }
            twins.Splashed += i => Spray(twins.Pair[i].at + Vector3.up * size * 0.7f - twins.Pair[i].facing * -size * 0.4f, 16, 7f, slime, 0.2f);
            twins.Burst += i => run.SlowTime(0.35f);
            draw = () =>
            {
                float time = Time.time;
                rig.Clear();
                for (int i = 0; i < 2; i++)
                {
                    var t = twins.Pair[i];
                    bool alive = twins.Alive(i);
                    if (there[i] && !alive)
                    {
                        run.BurstOpen(t.at + Vector3.up * size * 0.6f, size * 0.9f);
                        Spray(t.at + Vector3.up * size * 0.6f, 40, 11f, slime, 0.25f);
                    }
                    there[i] = alive;
                    solid[i].enabled = alive;
                    if (!alive) continue;
                    float w = t.Winding, hit = Mathf.Exp(-t.shocked * 5f), out_ = Mathf.Exp(-t.spat * 7f);
                    var pose = new RigPose
                    {
                        time = time, seed = i * 2.3f, hop = -1f, awake = twins.Angry, hit = run.Horde.HitFlash[t.id],
                        windup = Mathf.SmoothStep(0f, 1f, w), bite = t.spat < 0.25f ? Mathf.Sin(t.spat / 0.25f * Mathf.PI) : 0f,
                        asleep = twins.Angry ? 0f : 1f, startle = hit,
                    };
                    // Swells as it works one up, jerks back as it goes, and rocks when it's hit.
                    var squash = new Vector3(1f + 0.14f * w, 1f - 0.08f * w + 0.03f * Mathf.Sin(time * 2f + i), 1f + 0.1f * w) + new Vector3(0.18f, -0.22f, 0.18f) * (hit * Mathf.Cos(t.shocked * 24f));
                    var turn = Quaternion.LookRotation(t.facing) * Quaternion.Euler(-14f * w + 12f * out_ - 20f * hit * Mathf.Cos(t.shocked * 14f), 0f, w * 3f * Mathf.Sin(time * 50f));
                    rig.Add(Matrix4x4.TRS(t.at - t.facing * (out_ * 0.5f), turn, squash * size), pose);
                }
                rig.Draw();
                if (spit.gameObject.activeSelf != twins.Flying) spit.gameObject.SetActive(twins.Flying);
                if (!twins.Flying) return;
                float wob = Mathf.Sin(time * 40f) * 0.18f;
                spit.position = twins.Spit;
                spit.localScale = new Vector3(1f + wob, 1f - wob, 1f) * (cfg.twinSpitRadius * 2f);
                if (Every(0.03f)) run.Fx.SpawnShard(twins.Spit + UnityEngine.Random.insideUnitSphere * 0.4f, UnityEngine.Random.insideUnitSphere * 1.5f, 9f, 0.2f, 0.6f, slime);
            };
        }

        // ---------- the puffer ----------

        void Puffer(PufferRoad puffer)
        {
            var family = cfg.puffer;
            var rig = new RigDrawer(family.rig, family.anim, hopper: false, mats, 1);
            float size = cfg.pufferScale * family.model.scale, puff = 0.9f, tall = 0.9f;
            var solid = new GameObject("Bulk").AddComponent<SphereCollider>();
            solid.transform.SetParent(transform, false);
            int air = run.SoftFx(new Color(1f, 0.95f, 0.85f, 0.35f));
            puffer.Volleyed += () => { puff *= 0.9f; tall *= 1.12f; };
            puffer.Popped += () =>
            {
                run.BurstOpen(puffer.At + Vector3.up * size * 0.7f, size * 0.8f);
                Spray(puffer.At + Vector3.up * size * 0.7f, 30, 12f, run.FxColor(cfg.pufferSpine), 0.14f);
                run.SlowTime(0.35f);
            };
            draw = () =>
            {
                solid.enabled = puffer.Alive;
                if (!puffer.Alive) return;
                float dt = Time.deltaTime, time = Time.time, t = puffer.T, wantWide = 0.92f, wantTall = 0.92f, quick = 6f;
                var pose = new RigPose { time = time, seed = 0.7f, hop = -1f, awake = puffer.Now != PufferRoad.Phase.Dozing, hit = puffer.HitFlash };
                var tip = Vector3.zero;
                switch (puffer.Now)
                {
                    case PufferRoad.Phase.Dozing:
                        wantTall = 0.92f + 0.05f * Mathf.Sin(time * 1.5f);
                        wantWide = 0.92f - 0.02f * Mathf.Sin(time * 1.5f);
                        pose.asleep = 1f;
                        break;
                    case PufferRoad.Phase.Filling:
                        wantWide = wantTall = Mathf.Lerp(0.95f, 1.42f, Mathf.SmoothStep(0f, 1f, t)) + 0.02f * t * Mathf.Sin(time * 47f);
                        pose.windup = t;
                        tip.x = -10f * t;
                        quick = 14f;
                        break;
                    case PufferRoad.Phase.Firing:
                        wantWide = wantTall = 1.12f;
                        pose.bite = 1f;
                        quick = 9f;
                        break;
                    case PufferRoad.Phase.Flat:
                    {
                        // Nothing left in it: a skin on the road, whistling.
                        float back = Mathf.Clamp01((t - 0.75f) * 4f);
                        wantTall = Mathf.Lerp(0.36f + 0.03f * Mathf.Sin(time * 9f), 0.92f, back);
                        wantWide = Mathf.Lerp(1.3f, 0.95f, back);
                        tip.z = Mathf.Sin(time * 7f) * 5f * (1f - back);
                        pose.asleep = 0.5f * (1f - back);
                        quick = 8f;
                        if (t < 0.6f && Every(0.07f)) run.Fx.SpawnShard(puffer.At + Vector3.up * size * 0.5f, new Vector3(Mathf.Sin(time * 9f), 2f, Mathf.Cos(time * 7f)) * 2f, -1f, 0.7f, 0.7f, air);
                        break;
                    }
                }
                float ease = 1f - Mathf.Exp(-quick * dt);
                puff = Mathf.Lerp(puff, wantWide, ease);
                tall = Mathf.Lerp(tall, wantTall, ease);
                rig.Clear();
                rig.Add(Matrix4x4.TRS(puffer.At, Quaternion.LookRotation(puffer.Forward) * Quaternion.Euler(tip), new Vector3(puff, tall, puff) * size), pose);
                rig.Draw();
                solid.transform.position = puffer.At + Vector3.up * (size * 0.6f * tall);
                solid.radius = size * 0.5f * Mathf.Min(puff, 1f);
            };
        }
    }
}
