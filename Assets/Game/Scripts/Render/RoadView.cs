using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws what's on a road from what its rules say is happening. One class for all of them: each only sets up its own things.</summary>
    public sealed partial class RoadView : MonoBehaviour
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
                case PumpRoad pump: view.Pump(pump); break;
                case ChoirRoad choir: view.Choir(choir); break;
                case WormRoad worm: view.Worm(worm); break;
                case BeltRoad belt: view.Belt(belt); break;
                case MirrorRoad mirrors: view.Mirrors(mirrors); break;
                case PlumeRoad plume: view.Plume(plume); break;
                case RescueRoad rescue: view.Rescue(rescue); break;
                case CaravanRoad caravans: view.Caravans(caravans); break;
                case BeamRoad beam: view.Beam(beam); break;
                case SongRoad song: view.Song(song); break;
                case EscortRoad escort: view.Escort(escort); break;
                case HornsRoad horns: view.Horns(horns); break;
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

        // ---------- somebody up a mushroom ----------

        void Rescue(RescueRoad road)
        {
            var perch = Model(road.Sight.perch.IsSet ? road.Sight.perch : cfg.perch, road.At, Quaternion.Euler(0f, road.Sight.yaw, 0f));
            var solid = perch.gameObject.AddComponent<CapsuleCollider>();
            (solid.radius, solid.height, solid.center) = (road.PerchRadius * 0.92f, road.PerchRadius * 2f, Vector3.up * (road.PerchHeight - road.PerchRadius));
            var scarves = new List<(Transform cloth, float yaw, float seed)>();
            float Floor(Vector3 p) => run.Horde.Ground != null ? run.Horde.Ground.Height(p) : 0f;
            for (int i = 0; i < road.Sight.path.Count; i++)
            {
                var at = new Vector3(road.Sight.path[i].x, 0f, road.Sight.path[i].y);
                at.y = Floor(at);
                // They blow the way to go.
                var next = i + 1 < road.Sight.path.Count ? new Vector3(road.Sight.path[i + 1].x, 0f, road.Sight.path[i + 1].y) : road.At;
                float yaw = Mathf.Atan2(next.x - at.x, next.z - at.z) * Mathf.Rad2Deg;
                Model(cfg.scarfPole, at, Quaternion.Euler(4f, i * 80f, -5f));
                scarves.Add((Model(cfg.scarf, at + Vector3.up * cfg.scarfHigh, Quaternion.Euler(0f, yaw, 0f)), yaw, i * 1.7f));
            }
            draw = () =>
            {
                float t = Time.time;
                foreach (var (cloth, yaw, seed) in scarves)
                    cloth.rotation = Quaternion.Euler(12f + 9f * Mathf.Sin(t * 2.3f + seed), yaw + 14f * Mathf.Sin(t * 1.4f + seed) + 5f * Mathf.Sin(t * 5.1f + seed), 11f * Mathf.Sin(t * 3.2f + seed));
            };
        }

        // ---------- the mirrors ----------

        void Mirrors(MirrorRoad road)
        {
            var family = cfg.vain;
            var real = new RigDrawer(family.rig, family.anim, hopper: false, mats, 1);
            var shown = new RigDrawer(family.rig, family.anim, hopper: false, mats, Mathf.Max(1, road.Mirrors.Count), shadows: false);
            int silver = run.FxColor(new Color(0.8f, 0.95f, 1f)), feather = run.FxColor(family.uiColor);
            // The one shadow. Drawn, because there's no sun down there.
            var dark = mats.GetTransparent(new Color(0.13f, 0.02f, 0.14f, 0.62f));
            Transform Blot(string what)
            {
                var t = mats.Primitive(PrimitiveType.Cylinder, Color.black, transform, what, keepCollider: false).transform;
                var look = t.GetComponent<Renderer>();
                (look.sharedMaterial, look.shadowCastingMode) = (dark, UnityEngine.Rendering.ShadowCastingMode.Off);
                return t;
            }
            Transform body = Blot("Shadow"), wings = Blot("Wings");
            float Floor(Vector3 p) => run.Horde.Ground != null ? run.Horde.Ground.Height(p) : 0f;
            var glasses = new List<Transform>();
            foreach (var m in road.Mirrors)
            {
                var turn = Quaternion.LookRotation(m.facing);
                var frame = Model(cfg.mirrorFrame, m.at, turn);
                var solid = frame.gameObject.AddComponent<BoxCollider>();
                (solid.center, solid.size) = (new Vector3(0f, 1.7f, 0f), new Vector3(2.3f, 3.4f, 0.4f));
                glasses.Add(Model(cfg.mirrorGlass, m.at, turn));
            }
            road.Cracked += m => Spray(m.middle + m.facing * 0.2f, 5, 4f, silver, 0.09f);
            road.Shattered += m =>
            {
                for (int i = 0; i < 5; i++) Spray(m.at + Vector3.up * (0.6f + 0.6f * i), 9, 6f, silver, 0.2f);
                run.SlowTime(0.15f);
            };
            road.Fell += at => { run.BurstOpen(at, family.radius * cfg.vainScale); Spray(at, 30, 7f, feather, 0.22f); };
            draw = () =>
            {
                float time = Time.time;
                for (int i = 0; i < glasses.Count; i++)
                {
                    var m = road.Mirrors[i];
                    if (glasses[i].gameObject.activeSelf == m.broken) glasses[i].gameObject.SetActive(!m.broken);
                    float shake = Mathf.Exp(-m.struck * 9f);
                    glasses[i].position = m.at + Vector3.Cross(Vector3.up, m.facing) * (0.05f * shake * Mathf.Sin(time * 80f));
                }
                var there = road.Birds.Find(b => b.Real);
                if (body.gameObject.activeSelf != (there != null)) { body.gameObject.SetActive(there != null); wings.gameObject.SetActive(there != null); }
                if (there != null)
                {
                    Vector3 p = there.at;
                    p.y = Floor(p);
                    var flat = Vector3.Cross(new Vector3(0f, Floor(p + Vector3.forward) - Floor(p + Vector3.back), 2f), new Vector3(2f, Floor(p + Vector3.right) - Floor(p + Vector3.left), 0f)).normalized;
                    var lie = Quaternion.LookRotation(Vector3.ProjectOnPlane(there.facing, flat), flat);
                    float near = Mathf.Clamp01(1f - (there.at.y - p.y) / 9f), r = family.radius * cfg.vainScale;
                    body.SetPositionAndRotation(p + flat * 0.05f, lie);
                    body.localScale = new Vector3(r * (1.5f + 0.7f * near), 0.004f, r * (2.9f + near));
                    wings.SetPositionAndRotation(p + flat * 0.06f, lie);
                    wings.localScale = new Vector3(r * (4.2f + 1.8f * Mathf.Sin(time * 11f)), 0.004f, r * 1.25f);
                }
                real.Clear();
                shown.Clear();
                var model = family.model;
                foreach (var b in road.Birds)
                {
                    float gone = Mathf.Clamp01(1f - b.through / 0.35f), size = cfg.vainScale * model.scale;
                    bool rear = road.Now == MirrorRoad.Phase.Rearing, dive = road.Now == MirrorRoad.Phase.Diving;
                    // Every one of them does the same thing: nothing about how they move gives it away.
                    float pitch = rear ? -32f * road.T : dive ? Mathf.Lerp(48f, -42f, road.T) : 6f * Mathf.Sin(time * 2f + b.slot);
                    var pose = new RigPose { time = time * (rear ? 1.7f : 1f), seed = b.slot * 1.3f, hop = -1f, awake = true, run = 1f, windup = rear ? road.T : dive ? 0.7f : 0f, hit = b.Real ? run.Horde.HitFlash[b.id] : 0f };
                    var turn = Quaternion.LookRotation(b.facing) * Quaternion.Euler(pitch, 0f, dive ? 0f : -14f);
                    // A shot through a reflection sets it rippling.
                    var scale = new Vector3(size * (1f + 0.5f * gone * Mathf.Sin(time * 50f)), size * (1f - 0.35f * gone * Mathf.Sin(time * 50f)), size);
                    (b.Real ? real : shown).Add(Matrix4x4.TRS(b.at, turn, scale) * Matrix4x4.TRS(model.offset / Mathf.Max(0.01f, model.scale), Quaternion.Euler(model.rotation), Vector3.one), pose);
                }
                real.Draw();
                shown.Draw();
            };
        }

        // ---------- the plume ----------

        void Plume(PlumeRoad road)
        {
            var turn = Quaternion.LookRotation(road.Way);
            Vector3 across = Vector3.Cross(Vector3.up, road.Way);
            const int slats = 7;
            float Floor(Vector3 p) => run.Horde.Ground != null ? run.Horde.Ground.Height(p) : 0f;
            var lids = new List<Transform>();
            var lies = new Quaternion[2];
            for (int g = 0; g < 2; g++)
            {
                // Lies the way the road does, just proud of it.
                Vector3 at = road.Grate(g), a = road.Way * 1.8f, b = across * 1.8f;
                Vector3 along = a * 2f + Vector3.up * (Floor(at + a) - Floor(at - a)), over = b * 2f + Vector3.up * (Floor(at + b) - Floor(at - b)), n = Vector3.Cross(along, over).normalized;
                if (n.y < 0f) n = -n;
                float mean = (Floor(at + a) + Floor(at - a) + Floor(at + b) + Floor(at - b)) * 0.25f;
                at.y = Mathf.Max(at.y, mean) + 0.1f;
                var lie = lies[g] = Quaternion.LookRotation(along, n);
                Model(cfg.plumeGrate, at, lie);
                for (int i = 0; i < slats; i++) lids.Add(Model(cfg.plumeSlat, at + lie * new Vector3(0f, 0.16f, (i - (slats - 1) * 0.5f) * 0.42f), lie));
            }
            var post = Model(cfg.plumeLever, road.Lever + Vector3.up * 0.12f, turn);
            var solid = post.gameObject.AddComponent<BoxCollider>();
            (solid.center, solid.size) = (Vector3.up * 0.6f, new Vector3(0.6f, 1.2f, 0.6f));
            var handle = Model(cfg.plumeHandle, road.Lever + Vector3.up * 1.07f, turn);
            int spore = run.SoftFx(cfg.sporeColor), wind = run.SoftFx(new Color(0.85f, 1f, 0.95f, 0.22f)), bright = run.FxColor(new Color(0.55f, 1f, 0.8f));
            float open = road.Open ? 1f : 0f, thick = open, gust = 0f, sporeIn = 0f;
            road.Flung += (_, _) => run.SlowTime(0f);
            draw = () =>
            {
                float dt = Time.deltaTime, time = Time.time;
                open = Mathf.MoveTowards(open, road.Open ? 1f : 0f, dt * 2.2f);
                thick = Mathf.MoveTowards(thick, road.Open ? 1f : 0f, dt * 0.4f);
                float rattle = road.Open ? 5f * Mathf.Sin(time * 43f) : 0f, bang = 18f * Mathf.Exp(-road.SinceTurned * 5f) * Mathf.Sin(road.SinceTurned * 30f);
                for (int i = 0; i < lids.Count; i++) lids[i].rotation = lies[i / slats] * Quaternion.Euler(82f * open + rattle * open + bang * (1f - open), 0f, 0f);
                handle.rotation = turn * Quaternion.Euler(Mathf.Lerp(48f, -48f, open) + bang, 0f, 0f);
                Vector3 me = run.Player.transform.position;
                // Straight up out of the grates.
                gust -= dt;
                if (open > 0.5f && gust <= 0f)
                {
                    gust = 0.035f;
                    for (int g = 0; g < 2; g++)
                    {
                        if ((road.Grate(g) - me).sqrMagnitude > 60f * 60f) continue;
                        Vector2 off = UnityEngine.Random.insideUnitCircle * 1.25f;
                        Vector3 from = road.Grate(g) + new Vector3(off.x, 0.3f, off.y);
                        run.Fx.SpawnShard(from, new Vector3(off.x * 0.5f, 11f + 4f * UnityEngine.Random.value, off.y * 0.5f), 7f, 0.55f, 0.85f, wind);
                        if (UnityEngine.Random.value < 0.4f) run.Fx.SpawnShard(from, new Vector3(off.x, 9f + 5f * UnityEngine.Random.value, off.y) + road.Way * (g == 0 ? 2f : -2f), 6f, 0.1f, 1.4f, bright);
                    }
                }
                // And what they stir up in between, thickest near whoever's looking.
                sporeIn -= dt;
                if (thick <= 0.05f || sporeIn > 0f) return;
                sporeIn = 0.03f / thick;
                for (int i = 0; i < 2; i++)
                {
                    float along = Mathf.Lerp(cfg.sporeShort, road.Length - cfg.sporeShort, UnityEngine.Random.value), aside = (UnityEngine.Random.value * 2f - 1f) * cfg.sporeWide * 0.9f;
                    Vector3 p = road.Grate(0) + road.Way * along + across * aside;
                    if (run.Horde.Ground != null) p.y = run.Horde.Ground.Height(p);
                    p.y += UnityEngine.Random.value * cfg.sporeTall;
                    Vector3 drift = road.Way * (1.4f * Mathf.Sin(along * 0.2f + time * 0.6f)) + across * (0.6f * Mathf.Sin(time + along)) + Vector3.up * 0.25f;
                    run.Fx.SpawnShard(p, drift, 0f, i == 0 ? 1.7f + 1.2f * UnityEngine.Random.value : 0.12f, 2.6f, i == 0 ? spore : bright);
                }
            };
        }

        // ---------- the belt ----------

        void Belt(BeltRoad belt)
        {
            var turn = Quaternion.LookRotation(belt.Forward);
            Vector3 On(float x, float y, float z) => belt.At + belt.Side * x + Vector3.up * y + belt.Forward * z;
            Model(cfg.belt, belt.At, turn);
            var solid = new GameObject("Solid").AddComponent<BoxCollider>();
            solid.transform.SetParent(transform, false);
            solid.transform.SetPositionAndRotation(belt.At, turn);
            (solid.center, solid.size) = (new Vector3(0f, cfg.beltHeight * 0.5f, 0f), new Vector3(cfg.beltLength + 1.6f, cfg.beltHeight, 1.3f));
            var stamp = Model(cfg.beltStamp, On(0f, cfg.beltHeight, 0f), turn);
            var latch = Model(cfg.beltLatch, belt.Latch, turn);
            Model(cfg.beltBasket, belt.Basket, turn);

            float half = cfg.beltLength * 0.5f;
            var slats = new List<Transform>();
            const float slat = 0.5f;
            int slatCount = Mathf.RoundToInt(cfg.beltLength / slat);
            for (int i = 0; i < slatCount; i++) slats.Add(Model(cfg.beltSlat, belt.At, turn));

            var eggs = new List<Transform>();
            int onIt = Mathf.Max(1, Mathf.RoundToInt(cfg.beltLength / cfg.beltGap));
            for (int i = 0; i < onIt && cfg.beltEggs.Count > 0; i++) eggs.Add(Model(cfg.beltEggs[i % cfg.beltEggs.Count], belt.At, turn, 0.62f));
            var fell = new List<(Transform egg, Vector3 from, float wait)>();
            float X(int i) => Mathf.Repeat(belt.Travelled + i * cfg.beltLength / onIt, cfg.beltLength) - half;
            Vector3 Nest(int i) => belt.Basket + Quaternion.Euler(0f, i * 120f + 40f, 0f) * Vector3.forward * 0.3f + Vector3.up * (0.28f + 0.05f * i);

            // The ones nearest the end of the belt go in the basket.
            void Roll(bool now)
            {
                var order = new List<int>();
                for (int i = 0; i < eggs.Count; i++) order.Add(i);
                order.Sort((a, b) => Mathf.Abs(X(a) - cfg.basketAt.x).CompareTo(Mathf.Abs(X(b) - cfg.basketAt.x)));
                for (int k = 0; k < cfg.beltTakes && k < order.Count; k++)
                    fell.Add((eggs[order[k]], On(X(order[k]), cfg.beltHeight + 0.06f, 0f), now ? 0.35f + 0.45f * k : -10f));
            }
            var landed = new bool[Mathf.Max(1, cfg.beltTakes)];
            float ring = 0f;
            belt.Stamped += () => Spray(On(0f, cfg.beltHeight + 0.1f, 0.4f), 4, 2.6f, dust, 0.12f);
            belt.Clanged += at => { ring = 1f; Spray(at + belt.Forward * 0.5f, 5, 4f, gold, 0.07f); };
            belt.Broke += () => { Roll(true); Spray(belt.Latch, 16, 6f, gold, 0.12f); run.SlowTime(0.25f); };
            if (belt.Done) { Roll(false); for (int k = 0; k < landed.Length; k++) landed[k] = true; }

            draw = () =>
            {
                float t = belt.Beat, dt = Time.deltaTime;
                // Up slowly, then down all at once.
                float up = belt.Done ? 1f : t < 0.2f ? 0f : t < cfg.stampUp.x ? Mathf.SmoothStep(0f, 1f, (t - 0.2f) / (cfg.stampUp.x - 0.2f)) : t < cfg.stampUp.y ? 1f : 1f - Mathf.Pow((t - cfg.stampUp.y) / (1f - cfg.stampUp.y), 2f);
                ring = Mathf.MoveTowards(ring, 0f, dt * 2.5f);
                stamp.SetPositionAndRotation(On(0.04f * ring * Mathf.Sin(Time.time * 70f), cfg.beltHeight + up * cfg.stampLift, 0f), turn * Quaternion.Euler(0f, 0f, 3f * ring * Mathf.Sin(Time.time * 60f)));
                float open = Mathf.Clamp01(belt.SinceBroken * 4f);
                latch.SetPositionAndRotation(belt.Latch, turn * Quaternion.Euler(0f, 0f, belt.Done ? -150f * open + 14f * Mathf.Exp(-belt.SinceBroken * 2f) * Mathf.Sin(belt.SinceBroken * 13f) : 4f * Mathf.Sin(Time.time * 9f)));
                for (int i = 0; i < slats.Count; i++)
                    slats[i].position = On(Mathf.Repeat(belt.Travelled + i * slat, cfg.beltLength) - half, cfg.beltHeight, 0f);
                for (int i = 0; i < eggs.Count; i++)
                {
                    if (fell.Exists(f => f.egg == eggs[i])) continue;
                    float x = X(i), flat = !belt.Done && Mathf.Abs(x) < 0.42f && t < 0.24f ? 0.5f : 1f, spring = !belt.Done && x > 0f && x < 1f ? 0.16f * Mathf.Exp(-x * 4f) * Mathf.Sin(x * 26f) : 0f;
                    eggs[i].SetPositionAndRotation(On(x, cfg.beltHeight + 0.06f, 0f), turn * Quaternion.Euler(0f, i * 70f, 5f * Mathf.Sin(Time.time * 5f + i)));
                    float s = 0.62f;
                    eggs[i].localScale = new Vector3(s * (1.5f - 0.5f * flat - spring), s * (flat + spring), s * (1.5f - 0.5f * flat - spring));
                }
                for (int k = 0; k < fell.Count; k++)
                {
                    var (egg, from, wait) = fell[k];
                    if (egg.gameObject.activeSelf == belt.Emptied) egg.gameObject.SetActive(!belt.Emptied);
                    float u = Mathf.Clamp01((belt.SinceBroken - wait) / 0.75f);
                    Vector3 to = Nest(k), p = Vector3.Lerp(from, to, u);
                    p.y = Mathf.Lerp(from.y, to.y, u) + Mathf.Sin(u * Mathf.PI) * 0.9f;
                    egg.SetPositionAndRotation(p, turn * Quaternion.Euler(0f, k * 120f, (1f - u) * -400f + 12f * (k - 1)));
                    egg.localScale = Vector3.one * 0.62f;
                    if (u < 1f || landed[k]) continue;
                    landed[k] = true;
                    Spray(to, 5, 2.4f, run.FxColor(new Color(0.95f, 0.8f, 0.4f)), 0.1f);
                    EggLanded?.Invoke(to, k);
                }
            };
        }

        /// <summary>An egg landed in the basket: here, and which.</summary>
        public event Action<Vector3, int> EggLanded;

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

        // ---------- the worm ----------

        void Worm(WormRoad worm)
        {
            var family = cfg.worm;
            var rig = new RigDrawer(family.rig, family.anim, hopper: false, mats, 1);
            float size = cfg.wormScale * family.model.scale, sunk = 1f, wide = 1f, tall = 1f, holeSize = 0f, spin = 0f;
            const float height = 1.8f;
            var trail = new BurrowTrail(cfg.wormMound, 26, run, mats, transform);
            var lead = Model(cfg.wormMound, worm.Position, Quaternion.identity);
            var hole = Model(cfg.wormHole, worm.Position, Quaternion.identity);
            hole.gameObject.SetActive(false);
            Quaternion leaning = Quaternion.LookRotation(worm.Forward) * Quaternion.Euler(-13f, 34f, 9f);
            var cart = Model(cfg.cart, worm.Cart + Vector3.down * 0.3f, leaning);
            var broken = Model(cfg.cartBroken, worm.Cart + Vector3.down * 0.15f, leaning);
            var solid = cart.gameObject.AddComponent<BoxCollider>();
            (solid.center, solid.size) = (new Vector3(0f, 0.9f, 0f), new Vector3(2.1f, 1.9f, 2.8f));
            cart.gameObject.SetActive(!worm.Done);
            broken.gameObject.SetActive(worm.Done);
            int sand = run.FxColor(new Color(0.82f, 0.42f, 0.13f)), wood = run.FxColor(new Color(0.6f, 0.36f, 0.18f));
            bool wearing = false;
            worm.Erupted += at =>
            {
                (sunk, wide, tall, spin) = (0.6f, 0.7f, 1.4f, 700f);
                hole.gameObject.SetActive(true);
                hole.position = at;
                for (int i = 0; i < 26; i++)
                {
                    Vector3 way = UnityEngine.Random.insideUnitSphere;
                    way.y = 0.7f + UnityEngine.Random.value * 1.3f;
                    run.Fx.SpawnShard(at + way * 0.4f, way * (4f + 4f * UnityEngine.Random.value), 15f, 0.12f + 0.25f * UnityEngine.Random.value, 1f, sand);
                }
            };
            worm.CartBurst += () =>
            {
                wearing = worm.Alive;
                cart.gameObject.SetActive(false);
                broken.gameObject.SetActive(true);
                Spray(worm.Cart + Vector3.up, 34, 10f, wood, 0.24f);
                Spray(worm.Cart + Vector3.up, 16, 8f, gold, 0.14f);
                run.SlowTime(0.35f);
            };
            worm.Fell += at => run.BurstOpen(at + Vector3.up * size * 0.8f, size * 0.8f);
            // What he takes with him.
            var hat = Model(cfg.wormMound, worm.Cart, Quaternion.identity);
            foreach (Transform child in hat) Destroy(child.gameObject);
            for (int i = 0; i < 4; i++)
            {
                var plank = mats.Primitive(PrimitiveType.Cube, new Color(0.6f, 0.36f, 0.18f), hat, "Plank", keepCollider: false).transform;
                plank.localPosition = new Vector3(0.24f * (i - 1.5f), 0.1f + 0.05f * (i % 2), 0f);
                plank.localRotation = Quaternion.Euler(4f * (i - 1.5f), 6f * (i % 2), 5f * (i - 2f));
                plank.localScale = new Vector3(0.21f, 0.05f, 1.1f);
            }
            hat.gameObject.SetActive(false);
            draw = () =>
            {
                float dt = Time.deltaTime, time = Time.time, t = worm.T;
                trail.Tick(dt);
                bool under = worm.Alive && worm.Buried;
                if (lead.gameObject.activeSelf != under) lead.gameObject.SetActive(under);
                holeSize = Mathf.MoveTowards(holeSize, worm.Now is WormRoad.Phase.Up or WormRoad.Phase.Sinking ? 1f : 0f, dt * (worm.Now == WormRoad.Phase.Up ? 9f : 1.6f));
                if (holeSize <= 0f) hole.gameObject.SetActive(false);
                hole.localScale = new Vector3(holeSize, Mathf.Clamp01(holeSize * 1.5f), holeSize) * (1.32f * size);
                if (!worm.Alive) { hat.gameObject.SetActive(false); return; }
                if (under)
                {
                    trail.Dig(worm.Position);
                    float swell = worm.Now == WormRoad.Phase.Rising ? 0.75f + 0.35f * t : worm.Now == WormRoad.Phase.Hunting ? 0.8f : 0.55f;
                    lead.SetPositionAndRotation(worm.Position + Vector3.down * 0.12f, Quaternion.LookRotation(worm.Facing) * Quaternion.Euler(0f, Mathf.Sin(time * 31f) * 9f, 0f));
                    lead.localScale = new Vector3(2.1f, 2f * (1f + 0.07f * Mathf.Sin(time * 47f)), 2.1f) * swell;
                }
                else trail.Start(worm.Position);
                float down = worm.Now == WormRoad.Phase.Up ? 0f : worm.Now == WormRoad.Phase.Sinking ? Mathf.Clamp01(t * 1.5f) : 1f, ease = 1f - Mathf.Exp(-14f * dt);
                sunk = Mathf.Lerp(sunk, down, ease);
                wide = Mathf.Lerp(wide, 1f, ease * 0.7f);
                tall = Mathf.Lerp(tall, 1f + 0.03f * Mathf.Sin(time * 5f), ease * 0.7f);
                spin = Mathf.Lerp(spin, 0f, 1f - Mathf.Exp(-4f * dt));
                hat.gameObject.SetActive(wearing && sunk < 0.9f);
                if (sunk > 0.97f) return;
                var turn = Quaternion.LookRotation(worm.Facing) * Quaternion.Euler(6f * Mathf.Sin(time * 2.3f), spin * 0.4f, 8f * Mathf.Sin(time * 1.7f));
                var place = Matrix4x4.TRS(worm.Position + Vector3.down * (sunk * height * size), turn, new Vector3(wide, tall, wide) * size);
                rig.Clear();
                rig.Add(place, new RigPose { time = time, seed = 0.9f, hop = -1f, awake = true, hit = worm.HitFlash, startle = wearing ? 1f : 0.3f, bite = worm.Now == WormRoad.Phase.Up && worm.Time < 0.3f ? 1f : 0f });
                rig.Draw();
                hat.SetPositionAndRotation(place.MultiplyPoint3x4(new Vector3(0f, 1.62f, 0.35f)), turn * Quaternion.Euler(8f, 20f, -9f));
                hat.localScale = Vector3.one * size;
            };
        }

        // ---------- the choir ----------

        void Choir(ChoirRoad choir)
        {
            var family = cfg.singers;
            var rig = new RigDrawer(family.rig, family.anim, hopper: true, mats, choir.Singers.Count);
            float size = cfg.singerScale * family.model.scale, clapping = 0f;
            int note = run.FxColor(new Color(1f, 0.9f, 0.45f));
            choir.Croaked += lane =>
            {
                // The road jumps, all the way across.
                Vector3 mid = choir.Lane(lane);
                for (int i = 0; i < 16; i++)
                {
                    Vector3 at = mid + choir.Side * (cfg.laneAcross * (i / 15f - 0.5f)) + choir.Forward * UnityEngine.Random.Range(-1.4f, 1.4f);
                    if (run.Horde.Ground != null) at.y = run.Horde.Ground.Height(at);
                    if (choir.Done) { if (i % 5 == 0) run.Fx.SpawnShard(at + Vector3.up * 0.2f, Vector3.up * 1.6f, 1f, 0.12f, 1f, note); continue; }
                    run.Fx.SpawnShard(at, Vector3.up * UnityEngine.Random.Range(1.5f, 3.5f), 14f, 0.18f, 0.5f, i % 2 == 0 ? dust : run.FxColor(new Color(0.82f, 0.42f, 0.13f)));
                }
            };
            choir.Fell += at => run.BurstOpen(at + Vector3.up * size * 0.6f, size * 0.7f);
            choir.Applauded += () => clapping = 4f;
            draw = () =>
            {
                float time = Time.time;
                clapping = Mathf.Max(0f, clapping - Time.deltaTime);
                rig.Clear();
                for (int i = 0; i < choir.Singers.Count; i++)
                {
                    var s = choir.Singers[i];
                    if (s.gone || !choir.Alive(s)) continue;
                    // Swells to the note, lets it out, and nods along in between.
                    float out_ = Mathf.Exp(-s.sang * 7f), nod = Mathf.Sin((choir.Beat01 + s.lane * 0.33f) * Mathf.PI * 2f), hop = clapping > 0f ? Mathf.Repeat(time * 2.2f + i * 0.37f, 1f) : -1f;
                    var pose = new RigPose { time = time, seed = i * 1.3f, hop = hop, awake = true, windup = out_ * 0.8f, bite = s.sang < 0.18f ? Mathf.Sin(s.sang / 0.18f * Mathf.PI) : 0f, hit = run.Horde.HitFlash[s.id], asleep = 0.45f * (1f - out_) };
                    var squash = new Vector3(1f + 0.22f * out_, 1f + 0.16f * out_ + 0.025f * nod, 1f + 0.22f * out_) * (s.lane == 1 ? 1.12f : i % 2 == 0 ? 0.94f : 1.02f);
                    float up = hop >= 0f ? Mathf.Sin(hop * Mathf.PI) * 0.7f : 0f;
                    rig.Add(Matrix4x4.TRS(s.at + Vector3.up * up, Quaternion.LookRotation(s.facing) * Quaternion.Euler(-13f * out_ + 3f * nod, 0f, 3f * nod), squash * size), pose);
                }
                rig.Draw();
            };
        }

        // ---------- the pump ----------

        void Pump(PumpRoad pump)
        {
            var family = cfg.plug;
            var rig = new RigDrawer(family.rig, family.anim, hopper: false, mats, 1);
            float size = cfg.plugScale * family.model.scale, gait = 0f, valve = 0f, flow = pump.Running ? 1f : 0f, thrust = 0f, fallen = 0f;
            var facing = Quaternion.LookRotation(pump.Forward);
            var body = Model(cfg.pumpBody, pump.Pump, facing);
            var solid = body.gameObject.AddComponent<CapsuleCollider>();
            (solid.center, solid.height, solid.radius) = (Vector3.up * 1.2f, 2.6f, 0.85f);
            var wheel = Model(cfg.pumpValve, body.TransformPoint(cfg.valveAt), facing);
            var shield = Model(cfg.pumpShield, pump.At, facing, size);
            var wet = mats.Shiny(cfg.water, 0.9f, 0.3f);
            Transform Water(PrimitiveType shape, Vector3 at, Vector3 scale)
            {
                var t = mats.Primitive(shape, cfg.water, body, "Water", keepCollider: false).transform;
                t.GetComponent<Renderer>().sharedMaterial = wet;
                t.localPosition = at;
                t.localScale = scale;
                return t;
            }
            var jet = Water(PrimitiveType.Cylinder, cfg.spoutAt, Vector3.one);
            var trough = Water(PrimitiveType.Cube, new Vector3(0f, 0.4f, cfg.spoutAt.z + 0.12f), new Vector3(1.36f, 0.02f, 0.66f));
            int drops = run.FxColor(cfg.water), metal = run.FxColor(new Color(1f, 0.85f, 0.5f));
            var last = pump.Position;
            Vector3 squash = Vector3.one, lean = Vector3.zero, shieldFrom = Vector3.zero, shieldTo = Vector3.zero;
            float shieldFlies = -1f, clangIn = 0f;
            var bulk = new GameObject("Bulk").AddComponent<SphereCollider>();
            bulk.transform.SetParent(transform, false);
            bulk.radius = pump.Radius * 0.8f;
            pump.Disarmed += (from, to) =>
            {
                Vector3 way = Vector3.ProjectOnPlane(to - from, Vector3.up);
                (shieldFrom, shieldFlies) = (from, 0f);
                shieldTo = from + way * 0.7f + Vector3.Cross(Vector3.up, way.normalized) * 1.6f;
                if (run.Horde.Ground != null) shieldTo.y = run.Horde.Ground.Height(shieldTo) + 0.12f;
                Spray(from, 14, 8f, metal, 0.1f);
            };
            pump.Bashed += at => thrust = 1f;
            pump.Crashed += at => { run.Rubble(at, 2.6f); Spray(at + Vector3.up, 20, 8f, metal, 0.1f); };
            run.Bullets.Hit += (at, id, secondary) =>
            {
                if (!pump.Alive || !pump.Shielded || Time.time < clangIn || (at - pump.Position).sqrMagnitude > 16f || run.Horde.Softness[id] > 0.3f) return;
                clangIn = Time.time + 0.08f;
                Spray(at, 3, 5f, metal, 0.07f);
            };
            pump.Fell += () =>
            {
                run.BurstOpen(pump.Position + Vector3.up * size * 0.7f, size * 0.8f);
                run.SlowTime(0.35f);
                if (pump.Shielded)
                {
                    (shieldFrom, shieldFlies) = (shield.position, 0f);
                    shieldTo = pump.Position + pump.Facing * 2.6f;
                    if (run.Horde.Ground != null) shieldTo.y = run.Horde.Ground.Height(shieldTo) + 0.12f;
                }
            };
            shield.gameObject.SetActive(!pump.Running);
            draw = () =>
            {
                float dt = Time.deltaTime, time = Time.time;
                // The works.
                float on = pump.Running && !pump.Alive ? 1f : 0f;
                flow = Mathf.MoveTowards(flow, on, dt * 0.5f);
                valve += dt * (flow > 0.02f && flow < 0.98f ? 420f : 0f);
                wheel.localRotation = Quaternion.LookRotation(body.right, Vector3.up) * Quaternion.Euler(0f, 0f, valve + (on < 0.5f ? 4f * Mathf.Sin(time * 3f) : 0f));
                bool wetNow = flow > 0.3f;
                if (jet.gameObject.activeSelf != wetNow) { jet.gameObject.SetActive(wetNow); trough.gameObject.SetActive(wetNow); }
                if (wetNow)
                {
                    float fall = cfg.spoutAt.y - 0.4f, wob = 1f + 0.12f * Mathf.Sin(time * 31f) + 0.07f * Mathf.Sin(time * 53f);
                    jet.localPosition = cfg.spoutAt + Vector3.down * (fall * 0.5f);
                    jet.localScale = new Vector3(0.17f * wob, fall * 0.5f, 0.17f * (2f - wob)) * Mathf.Clamp01(flow * 1.4f);
                    if (Every(0.05f)) run.Fx.SpawnShard(body.TransformPoint(new Vector3(cfg.spoutAt.x, 0.45f, cfg.spoutAt.z)), new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), UnityEngine.Random.Range(1.2f, 2.6f), UnityEngine.Random.Range(-1.4f, 1.4f)), 11f, 0.09f, 0.5f, drops);
                }
                else if (!pump.Running && Every(0.9f)) run.Fx.SpawnShard(body.TransformPoint(cfg.spoutAt), Vector3.zero, 9f, 0.09f, 0.5f, drops);   // it drips

                // The shield on its way, or where it fell.
                if (shieldFlies >= 0f)
                {
                    shieldFlies = Mathf.Min(1f, shieldFlies + dt / 0.6f);
                    shield.position = Vector3.Lerp(shieldFrom, shieldTo, shieldFlies) + Vector3.up * (Mathf.Sin(shieldFlies * Mathf.PI) * 2.2f);
                    shield.rotation = shieldFlies < 1f ? Quaternion.Euler(shieldFlies * 700f, shieldFlies * 400f, 0f) : Quaternion.Euler(-84f, 30f, 0f);
                }

                bulk.enabled = pump.Alive && pump.Now != PumpRoad.Phase.Ramming;
                if (!pump.Alive) return;
                bulk.transform.position = pump.Position + Vector3.up * (pump.Radius * 0.75f);
                float moved = Vector3.ProjectOnPlane(pump.Position - last, Vector3.up).magnitude, speed = dt > 0f ? moved / dt : 0f, t = pump.T;
                last = pump.Position;
                gait += moved / Mathf.Max(0.05f, rig.Stride * size) * Mathf.PI;
                var pose = new RigPose { time = time, seed = 1.1f, hop = -1f, awake = pump.Awake, hit = pump.HitFlash, gait = gait, run = Mathf.Clamp01(speed / 5f), asleep = pump.Awake ? 0f : 0.6f };
                Vector3 want = Vector3.one, tip = Vector3.zero;
                float quick = 10f, wantThrust = 0f;
                switch (pump.Now)
                {
                    case PumpRoad.Phase.Guarding: pose.windup = pump.Shielded ? 0.35f : 0.1f; break;
                    case PumpRoad.Phase.Bashing: tip.x = -16f * t; wantThrust = -0.35f * t; pose.windup = t; break;
                    case PumpRoad.Phase.Aiming:
                        gait += dt * 12f;
                        pose.run = 0.7f;
                        tip = new Vector3(12f * t, 0f, 2f * Mathf.Sin(time * 44f) * t);
                        want.y = 1f - 0.1f * t;
                        if (Every(0.05f)) run.Fx.SpawnShard(pump.Position - pump.Facing * pump.Radius, -pump.Facing * 4f + Vector3.up * 2f + UnityEngine.Random.insideUnitSphere * 2f, 3f, 0.9f, 0.6f, dust);
                        break;
                    case PumpRoad.Phase.Ramming: pose.run = 1f; tip.x = 13f; wantThrust = 0.25f; quick = 20f; break;
                    case PumpRoad.Phase.Dazed:
                    {
                        float still = Mathf.Clamp01((1f - t) * 4f);
                        tip = new Vector3(-8f + 6f * Mathf.Sin(time * 2.6f), 0f, 13f * Mathf.Sin(time * 3.3f)) * still;
                        pose.asleep = 0.45f * still;
                        pose.startle = 1f;
                        break;
                    }
                }
                float ease = 1f - Mathf.Exp(-quick * dt);
                squash = Vector3.Lerp(squash, want, ease);
                lean = Vector3.Lerp(lean, tip, ease);
                thrust = Mathf.Lerp(thrust, wantThrust, 1f - Mathf.Exp(-9f * dt));
                fallen = Mathf.Lerp(fallen, pump.Now == PumpRoad.Phase.Dazed ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
                var place = Matrix4x4.TRS(pump.Position, Quaternion.LookRotation(pump.Facing) * Quaternion.Euler(lean), squash * size);
                rig.Clear();
                rig.Add(place, pose);
                rig.Draw();
                if (!pump.Shielded) return;
                // Held up in front, or let slip to one side while his head's ringing.
                shield.position = place.MultiplyPoint3x4(new Vector3(0.75f * fallen, 0.74f - 0.3f * fallen, 1.02f + thrust));
                shield.rotation = Quaternion.LookRotation(pump.Facing) * Quaternion.Euler(lean) * Quaternion.Euler(-4f - 30f * fallen, 40f * fallen, 24f * fallen);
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
