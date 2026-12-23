using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Draws the Pack Thief from what his fight says he's doing: the lump he pushes along under the sand, the worm
    /// that comes out of it, and what he's got in his teeth.
    /// </summary>
    public sealed class PackThiefView : MonoBehaviour
    {
        const int Stars = 5, Lumps = 44;
        // In his model's own units: the tip of his drill, where he carries things, and how tall he is.
        static readonly Vector3 Tip = new(0f, 1.17f, 1.2f), Teeth = new(0f, 0.78f, 1.05f);
        const float Height = 1.8f;

        PackThiefSim sim;
        PackThiefConfig cfg;
        RunController run;
        MaterialFactory mats;
        RigDrawer whole, split;
        Transform bait, hole, stars, lead;
        CapsuleCollider bulk;
        Action burst;
        readonly Transform[] lumps = new Transform[Lumps];
        readonly float[] lumpAge = new float[Lumps], lumpSize = new float[Lumps];
        int nextLump, dust, cloth, sand;
        Vector3 lastLump, squash = Vector3.one, lean;
        float sunk = 1f, holeSize, spin, spinRate, dying = -1f, bit = 10f, fxIn, twitchIn = 2f, twitch;
        Matrix4x4 place = Matrix4x4.identity;

        float Size => cfg.drawScale * cfg.family.model.scale;

        /// <param name="onBurst">Called when he's finally gone.</param>
        public static PackThiefView Build(PackThiefSim sim, RunController run, MaterialFactory mats, Transform parent, Action onBurst)
        {
            var view = new GameObject(sim.Config.displayName).AddComponent<PackThiefView>();
            view.transform.SetParent(parent, false);
            view.Init(sim, run, mats, onBurst);
            return view;
        }

        void Init(PackThiefSim thief, RunController controller, MaterialFactory materials, Action onBurst)
        {
            (sim, cfg, run, mats, burst) = (thief, thief.Config, controller, materials, onBurst);
            var plain = cfg.rig != null ? cfg.rig : cfg.family.rig;
            whole = new RigDrawer(plain, cfg.family.anim, hopper: false, mats, 1);
            split = new RigDrawer(cfg.splitRig != null ? cfg.splitRig : plain, cfg.family.anim, hopper: false, mats, 1);
            dust = run.SoftFx(run.Config.horde.slamDust);
            cloth = run.FxColor(new Color(0.75f, 0.5f, 0.28f));
            sand = run.FxColor(cfg.sand);
            bait = Put(cfg.bait, "Bait");
            hole = Put(cfg.hole, "Hole");
            hole.gameObject.SetActive(false);
            lead = Put(cfg.mound, "Lump");
            lead.gameObject.SetActive(false);
            for (int i = 0; i < Lumps; i++)
            {
                lumps[i] = Put(cfg.mound, "Trail");
                lumps[i].gameObject.SetActive(false);
                lumpAge[i] = 99f;
            }
            stars = new GameObject("Stars").transform;
            stars.SetParent(transform, false);
            var gold = mats.Glow(new Color(1f, 0.85f, 0.3f));
            for (int i = 0; i < Stars; i++) mats.Primitive(PrimitiveType.Cube, Color.yellow, stars, "Star", keepCollider: false).GetComponent<Renderer>().sharedMaterial = gold;
            bulk = new GameObject("Bulk").AddComponent<CapsuleCollider>();
            bulk.transform.SetParent(transform, false);
            (bulk.radius, bulk.height, bulk.center) = (0.42f * Size, 1.5f * Size, Vector3.up * (0.7f * Size));
            foreach (var j in cfg.junk) things.Add(new Thing(j, mats));
            sim.Began += OnBegan;
            sim.Erupted += OnErupted;
            sim.PackSplit += OnSplit;
            sim.Coughed += OnCoughed;
            sim.Died += OnDied;
        }

        Transform Put(in PrefabModel model, string called)
        {
            var root = new GameObject(called).transform;
            root.SetParent(transform, false);
            mats.Convert(model.Spawn(root, "Model"));
            return root;
        }

        void OnDestroy()
        {
            if (sim == null) return;
            sim.Began -= OnBegan;
            sim.Erupted -= OnErupted;
            sim.PackSplit -= OnSplit;
            sim.Coughed -= OnCoughed;
            sim.Died -= OnDied;
        }

        Vector3 OnGround(Vector3 p)
        {
            if (run.Horde.Ground != null) p.y = run.Horde.Ground.Height(p);
            return p;
        }

        void OnBegan(ThiefMove move)
        {
            if (move == ThiefMove.Lunging) bit = 0f;
            if (move == ThiefMove.Stuck) run.Rubble(OnGround(sim.Position + sim.Facing * (Tip.z * 1.7f * Size)), 1.8f);
            if (move == ThiefMove.Waiting) { sunk = 1f; hole.gameObject.SetActive(false); }
        }

        void OnErupted(Vector3 at)
        {
            sunk = 0.55f;
            squash = new Vector3(0.7f, 1.45f, 0.7f);
            spinRate = 900f;
            hole.gameObject.SetActive(true);
            hole.SetPositionAndRotation(at, Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f));
            Sand(at, 34, 9f);
        }

        void OnSplit()
        {
            Vector3 back = sim.Position + Vector3.up * Size;
            Scraps(back, 30, 8f);
            for (int i = 0; i < 5; i++) Litter(back, 6f);
            run.SlowTime(0.3f);
        }

        void OnDied()
        {
            dying = 0f;
            run.SlowTime(0.6f);
        }

        void Sand(Vector3 at, int many, float speed)
        {
            for (int i = 0; i < many; i++)
            {
                Vector3 way = UnityEngine.Random.insideUnitSphere;
                way.y = 0.6f + UnityEngine.Random.value * 1.4f;
                run.Fx.SpawnShard(at + way * 0.4f, way * (speed * (0.4f + 0.6f * UnityEngine.Random.value)), 15f, 0.12f + 0.3f * UnityEngine.Random.value, 1.1f, sand);
                if (i % 3 == 0) run.Fx.SpawnShard(at + way * 0.5f, way * (speed * 0.35f), 2f, 1.6f, 0.9f, dust);
            }
        }

        void Scraps(Vector3 at, int many, float speed)
        {
            for (int i = 0; i < many; i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.3f;
                run.Fx.SpawnShard(at, way * (speed * (0.4f + UnityEngine.Random.value)), 11f, 0.1f + 0.2f * UnityEngine.Random.value, 1.1f, cloth);
            }
        }

        // ---------- what he's got ----------

        const float HeldSize = 2.4f, FlightSeconds = 0.55f;
        Transform held;
        Action returned;
        Vector3 flewFrom;
        float flight = -1f;

        /// <summary>
        /// Puts something in his teeth (or nothing to see). When he coughs it up it goes back to Pip, and
        /// <paramref name="onReturn"/> is called as it gets there.
        /// </summary>
        public void Hold(Transform thing, Action onReturn)
        {
            if (held != null) Destroy(held.gameObject);
            held = thing;
            returned = onReturn;
            if (held != null) held.SetParent(transform, true);
        }

        void OnCoughed(string what)
        {
            flight = 0f;
            flewFrom = place.MultiplyPoint3x4(Teeth);
            Scraps(flewFrom, 8, 4f);
        }

        void Carry(float dt, float time)
        {
            if (flight >= 0f)
            {
                flight += dt / FlightSeconds;
                if (held != null)
                {
                    held.gameObject.SetActive(true);
                    held.position = Vector3.Lerp(flewFrom, run.Gun.transform.position, flight) + Vector3.up * (Mathf.Sin(Mathf.Clamp01(flight) * Mathf.PI) * 2.2f);
                    held.Rotate(new Vector3(500f, 720f, 90f) * dt, Space.Self);
                    held.localScale = Vector3.one * Mathf.Lerp(HeldSize, 1f, flight);
                }
                if (flight < 1f) return;
                flight = -1f;
                if (held != null) Destroy(held.gameObject);
                held = null;
                var done = returned;
                returned = null;
                done?.Invoke();
                return;
            }
            if (held == null) return;
            held.gameObject.SetActive(sunk < 0.85f);
            held.position = place.MultiplyPoint3x4(Teeth);
            held.rotation = Quaternion.LookRotation(sim.Facing) * Quaternion.Euler(20f * Mathf.Sin(time * 5f), 90f, 24f * Mathf.Sin(time * 3.7f));
            held.localScale = Vector3.one * HeldSize;
        }

        // ---------- every frame ----------

        void LateUpdate()
        {
            if (sim == null) return;
            float dt = Time.deltaTime, time = Time.time;
            stars.gameObject.SetActive(false);
            TickLumps(dt);
            TickLitter(dt);
            DrawThings(time);
            Carry(dt, time);
            LieInWait(dt, time);
            if (sim.Move == ThiefMove.Dead)
            {
                bulk.enabled = false;
                lead.gameObject.SetActive(false);
                if (dying < 0f) return;
                dying += dt;
                if (dying >= cfg.burstSeconds) { Burst(); return; }
            }
            Pose(dt, time);
            Tunnel(dt, time);
        }

        // It's just a pack. Now and then it isn't quite still.
        void LieInWait(float dt, float time)
        {
            bool there = sim.Move is ThiefMove.Waiting or ThiefMove.Swallowing;
            if (bait.gameObject.activeSelf != there) bait.gameObject.SetActive(there);
            if (!there) return;
            if ((twitchIn -= dt) <= 0f) { twitchIn = UnityEngine.Random.Range(3f, 7f); twitch = 1f; }
            twitch = Mathf.MoveTowards(twitch, 0f, dt * 2f);
            float shake = sim.Move == ThiefMove.Swallowing ? sim.T : twitch * 0.35f;
            bait.SetPositionAndRotation(sim.Bait + Vector3.up * (0.1f * shake * Mathf.Abs(Mathf.Sin(time * 31f))), Quaternion.Euler(Mathf.Sin(time * 43f) * 9f * shake, 160f, Mathf.Sin(time * 37f) * 9f * shake));
        }

        void Pose(float dt, float time)
        {
            var move = sim.Move;
            float t = sim.T, quick = 10f, down = 0f, rate = 0f, sinkQuick = 12f;
            var want = Vector3.one;
            var tip = Vector3.zero;
            var pose = new RigPose { time = time, seed = 0.3f, hop = -1f, awake = true, hit = sim.HitFlash };
            bit += dt;
            pose.bite = bit < 0.3f ? Mathf.Sin(bit / 0.3f * Mathf.PI) : 0f;
            switch (move)
            {
                case ThiefMove.Up:
                    // Never quite still, and pleased with himself.
                    tip = new Vector3(4f * Mathf.Sin(time * 2.3f), 0f, 7f * Mathf.Sin(time * 1.6f));
                    want.y = 1f + 0.03f * Mathf.Sin(time * 4.6f);
                    pose.startle = Mathf.Clamp01(1f - sim.MoveTime * 2f);
                    break;
                case ThiefMove.Aiming:
                {
                    float back = Mathf.SmoothStep(0f, 1f, t);
                    tip.x = -30f * back;
                    want = new Vector3(1f + 0.1f * back, 1f - 0.2f * back, 1f - 0.1f * back);
                    pose.windup = back;
                    rate = 260f * back;
                    break;
                }
                case ThiefMove.Lunging:
                    tip.x = 44f;
                    want = new Vector3(0.8f, 1.85f, 1.85f);
                    pose.startle = 1f;
                    quick = 34f;
                    break;
                case ThiefMove.Stuck:
                {
                    // Head down, bottom up, pulling.
                    float pull = Mathf.Max(0f, Mathf.Sin(time * 9f));
                    tip = new Vector3(47f - 4f * pull, 0f, Mathf.Sin(time * 23f) * 4f * pull);
                    want = new Vector3(1f - 0.06f * pull, 1.18f + 0.1f * pull, 1.18f + 0.1f * pull);
                    pose.startle = 1f;
                    quick = 20f;
                    if (Every(0.12f)) Sand(OnGround(sim.Position + sim.Facing * (Tip.z * 1.75f * Size)), 2, 4f);
                    break;
                }
                case ThiefMove.Throwing:
                {
                    // A shrug that empties the pack over his head.
                    float beat = sim.MoveTime < cfg.throwWindup ? sim.MoveTime / Mathf.Max(0.05f, cfg.throwWindup)
                        : 0.5f + 0.5f * Mathf.Sin(sim.MoveTime / Mathf.Max(0.05f, cfg.throwGap) * Mathf.PI * 2f);
                    tip = new Vector3(24f - 14f * beat, 0f, 5f * Mathf.Sin(time * 17f));
                    want.y = 1f - 0.12f * beat;
                    pose.windup = 0.4f;
                    quick = 22f;
                    break;
                }
                case ThiefMove.Diving:
                    down = Mathf.Lerp(-0.06f, 1f, Mathf.Clamp01((t - 0.2f) * 1.4f));
                    sinkQuick = 26f;
                    rate = 1100f * t;
                    want = new Vector3(1f - 0.2f * t, 1f + 0.12f * t, 1f - 0.2f * t);
                    break;
                case ThiefMove.Ploughing:
                    down = 0.36f;
                    sinkQuick = 20f;
                    tip.x = 24f;
                    want = new Vector3(0.95f, 1f, 1.2f);
                    pose.windup = 0.5f;
                    if (Every(0.03f)) Sand(sim.Position + sim.Way * 1.5f, 3, 6f);
                    break;
                case ThiefMove.Dazed:
                {
                    float still = Mathf.Clamp01((1f - t) * 4f);
                    down = 0.14f;
                    tip = new Vector3(22f * Mathf.Sin(time * 2.1f), 0f, 26f * Mathf.Cos(time * 2.1f)) * still;
                    pose.asleep = 0.5f * still;
                    Dizzy(time);
                    break;
                }
                case ThiefMove.Dead:
                {
                    float u = dying / cfg.burstSeconds;
                    want = Vector3.one * (1f + 0.25f * u * u + 0.05f * u * Mathf.Sin(time * 55f));
                    tip = new Vector3(14f * Mathf.Sin(time * 31f), 0f, 18f * Mathf.Sin(time * 27f)) * u;
                    pose.startle = 1f;
                    quick = 30f;
                    if (Every(Mathf.Lerp(0.14f, 0.04f, u))) Scraps(sim.Position + Vector3.up * Size, 2, 6f);
                    break;
                }
                default:
                    down = 1f;
                    sinkQuick = 30f;
                    break;
            }
            float ease = 1f - Mathf.Exp(-quick * dt);
            squash = Vector3.Lerp(squash, want, ease);
            lean = Vector3.Lerp(lean, tip, ease);
            sunk = Mathf.Lerp(sunk, down, 1f - Mathf.Exp(-sinkQuick * dt));
            spinRate = Mathf.Lerp(spinRate, rate, 1f - Mathf.Exp(-5f * dt));
            spin = spinRate > 40f ? spin + spinRate * dt : Mathf.MoveTowardsAngle(Mathf.Repeat(spin, 360f), 0f, 700f * dt);

            var turn = Quaternion.LookRotation(sim.Facing, Vector3.up) * Quaternion.Euler(0f, spin, 0f) * Quaternion.Euler(lean);
            place = Matrix4x4.TRS(sim.Position + Vector3.down * (sunk * Height * Size + 0.05f), turn, squash * Size);
            if (sunk < 0.97f)
            {
                var rig = sim.Split ? split : whole;
                rig.Clear();
                rig.Add(place, pose);
                rig.Draw();
            }

            // The hole closes over once he's gone.
            bool open = !sim.Buried && move != ThiefMove.Ploughing;
            holeSize = Mathf.MoveTowards(holeSize, open ? 1f : 0f, dt * (open ? 9f : 1.6f));
            if (holeSize <= 0f) hole.gameObject.SetActive(false);
            hole.localScale = new Vector3(holeSize, Mathf.Clamp01(holeSize * 1.5f), holeSize) * (1.32f * Size);

            bulk.transform.position = sim.Position;
            bulk.enabled = move is ThiefMove.Up or ThiefMove.Throwing or ThiefMove.Aiming && !SqueezeOut(dt);
        }

        // As with the other bosses: he isn't solid while someone's inside him.
        bool SqueezeOut(float dt)
        {
            var body = run.Player != null ? run.Player.GetComponent<CharacterController>() : null;
            if (body == null || !body.enabled) return false;
            Vector3 off = run.Player.transform.position - sim.Position;
            if (Mathf.Abs(off.y) > bulk.height) return false;
            off.y = 0f;
            float clear = bulk.radius + body.radius + body.skinWidth + 0.05f, far = off.magnitude;
            if (far >= clear) return false;
            body.Move((far > 0.05f ? off / far : sim.Facing) * Mathf.Min(clear - far, 16f * dt));
            return true;
        }

        void Dizzy(float time)
        {
            stars.gameObject.SetActive(true);
            stars.position = place.MultiplyPoint3x4(new Vector3(0f, 1.75f, 0.4f));
            for (int i = 0; i < stars.childCount; i++)
            {
                float a = time * 3.4f + i * Mathf.PI * 2f / Stars;
                var s = stars.GetChild(i);
                s.localPosition = new Vector3(Mathf.Cos(a), 0.18f * Mathf.Sin(a * 2f + i), Mathf.Sin(a)) * (0.5f * Size);
                s.localRotation = Quaternion.Euler(45f + time * 200f, time * 260f + i * 40f, 45f);
                s.localScale = Vector3.one * 0.24f;
            }
        }

        bool Every(float seconds)
        {
            if ((fxIn -= Time.deltaTime) > 0f) return false;
            fxIn = seconds;
            return true;
        }

        // ---------- the lump under the sand ----------

        void Tunnel(float dt, float time)
        {
            var move = sim.Move;
            bool under = move is ThiefMove.Under or ThiefMove.Rising or ThiefMove.Lining or ThiefMove.Swallowing;
            if (lead.gameObject.activeSelf != under) lead.gameObject.SetActive(under);
            if (under)
            {
                float swell = move switch { ThiefMove.Under => 1f, ThiefMove.Lining => 1.1f + 0.3f * sim.T, ThiefMove.Swallowing => 0.7f + 0.7f * sim.T, _ => 0.75f + 0.35f * sim.T };
                float shiver = move == ThiefMove.Under ? 0.05f : 0.05f + 0.12f * sim.T;
                lead.SetPositionAndRotation(sim.Position + Vector3.down * 0.12f, Quaternion.LookRotation(sim.Facing) * Quaternion.Euler(0f, Mathf.Sin(time * 31f) * 9f, 0f));
                lead.localScale = new Vector3(2.7f, 2.5f * (1f + shiver * Mathf.Sin(time * 47f)), 2.7f) * swell;
                // Right under somebody, a cloud would hide the one thing they need to see.
                if (Every(0.05f))
                {
                    if (move != ThiefMove.Rising) Sand(sim.Position + Vector3.up * 0.5f, 1, 4f);
                    else run.Fx.SpawnShard(sim.Position + Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Vector3.forward * cfg.riseRadius * 0.6f, Vector3.up * 3f, 15f, 0.2f, 0.6f, sand);
                }
            }
            if (!under && move != ThiefMove.Ploughing) { lastLump = sim.Position; return; }
            Vector3 gone = Vector3.ProjectOnPlane(sim.Position - lastLump, Vector3.up);
            if (gone.magnitude > 12f) lastLump = sim.Position;   // he was put somewhere
            for (gone = Vector3.ProjectOnPlane(sim.Position - lastLump, Vector3.up); gone.magnitude > 0.85f; gone = Vector3.ProjectOnPlane(sim.Position - lastLump, Vector3.up))
            {
                lastLump += gone.normalized * 0.85f;
                Vector3 at = lastLump + UnityEngine.Random.insideUnitSphere * 0.25f;
                if (run.Horde.Ground != null && !run.Horde.Ground.Walkable(at)) continue;   // under a rock
                var lump = lumps[nextLump];
                lump.gameObject.SetActive(true);
                lump.SetPositionAndRotation(OnGround(at) + Vector3.down * 0.1f, Quaternion.Euler(UnityEngine.Random.Range(-9f, 9f), UnityEngine.Random.value * 360f, UnityEngine.Random.Range(-9f, 9f)));
                lump.localScale = Vector3.zero;
                lumpAge[nextLump] = 0f;
                lumpSize[nextLump] = UnityEngine.Random.Range(1.35f, 1.9f);
                nextLump = (nextLump + 1) % Lumps;
            }
        }

        void TickLumps(float dt)
        {
            const float stays = 1.6f, sinks = 1.7f;
            for (int i = 0; i < Lumps; i++)
            {
                if (lumpAge[i] > stays + sinks) continue;
                float age = lumpAge[i] += dt;
                float up = Mathf.Clamp01(age / 0.1f) * (1f + 0.25f * Mathf.Exp(-age * 8f)), left = 1f - Mathf.Clamp01((age - stays) / sinks);
                lumps[i].localScale = new Vector3(1f, up * left, 1f) * lumpSize[i];
                if (age > stays + sinks) lumps[i].gameObject.SetActive(false);
            }
        }

        // ---------- things ----------

        // A model drawn many times over.
        sealed class Thing
        {
            readonly InstancedBatch[] parts;
            readonly Matrix4x4 own;

            public Thing(PrefabModel model, MaterialFactory mats)
            {
                own = Matrix4x4.TRS(model.offset, Quaternion.Euler(model.rotation), Vector3.one * (model.scale > 0f ? model.scale : 1f));
                var mesh = model.prefab != null ? model.prefab.GetComponent<MeshFilter>().sharedMesh : null;
                var materials = model.prefab != null ? model.prefab.GetComponent<MeshRenderer>().sharedMaterials : Array.Empty<Material>();
                parts = new InstancedBatch[mesh != null ? Mathf.Min(mesh.subMeshCount, materials.Length) : 0];
                for (int i = 0; i < parts.Length; i++) parts[i] = new InstancedBatch(mesh, mats.Convert(materials[i]), 64, castShadows: true, submesh: i);
            }

            public void Clear() { foreach (var p in parts) p.Clear(); }
            public void Add(in Matrix4x4 at) { foreach (var p in parts) p.Add(at * own); }
            public void Draw() { foreach (var p in parts) p.Draw(); }
        }
        readonly List<Thing> things = new();

        struct Fallen { public int thing; public Vector3 at, going; public Quaternion turn; public bool rests; }
        readonly List<Fallen> litter = new();

        void Litter(Vector3 from, float speed)
        {
            if (things.Count == 0 || litter.Count > 40) return;
            Vector3 way = UnityEngine.Random.insideUnitSphere;
            way.y = 0.9f + 0.6f * UnityEngine.Random.value;
            litter.Add(new Fallen { thing = UnityEngine.Random.Range(0, things.Count), at = from, going = way * speed, turn = UnityEngine.Random.rotation });
        }

        void TickLitter(float dt)
        {
            for (int i = 0; i < litter.Count; i++)
            {
                var f = litter[i];
                if (f.rests) continue;
                f.going.y -= 15f * dt;
                f.at += f.going * dt;
                f.turn = Quaternion.Euler(new Vector3(300f, 160f, 220f) * dt) * f.turn;
                float floor = OnGround(f.at).y + 0.16f;
                if (f.at.y < floor && f.going.y < 0f)
                {
                    f.at.y = floor;
                    f.going = new Vector3(f.going.x * 0.5f, -f.going.y * 0.35f, f.going.z * 0.5f);
                    f.rests = f.going.y < 1.2f;
                }
                litter[i] = f;
            }
        }

        void DrawThings(float time)
        {
            if (things.Count == 0) return;
            foreach (var t in things) t.Clear();
            foreach (var f in litter) things[f.thing].Add(Matrix4x4.TRS(f.at, f.turn, Vector3.one * 1.2f));
            if (run.Sim.Shots != null)
                foreach (var s in run.Sim.Shots.Live)
                {
                    if (s.thing <= 0 || s.thing > things.Count) continue;
                    float own = s.target.x * 7f + s.target.z * 13f;
                    things[s.thing - 1].Add(Matrix4x4.TRS(s.position, Quaternion.Euler(own * 40f + time * 420f, own * 90f + time * 300f, 0f), Vector3.one * 1.7f));
                }
            foreach (var t in things) t.Draw();
        }

        // ---------- the end of him ----------

        /// <summary>What's left of the pack where he died, with everybody's things round it.</summary>
        public static Transform LeavePack(PackThiefConfig cfg, MaterialFactory mats, Transform parent, Vector3 at, Func<Vector3, Vector3> ground, bool thingsToo = true)
        {
            var root = new GameObject("Everybody's Things").transform;
            root.SetParent(parent, false);
            root.position = at;
            void Lay(PrefabModel model, Vector3 off, Quaternion turn, float size, float lift)
            {
                var one = new GameObject("Thing").transform;
                one.SetParent(root, false);
                one.SetPositionAndRotation(ground(at + off) + Vector3.up * lift, turn);
                one.localScale = Vector3.one * size;
                mats.Convert(model.Spawn(one, "Model"));
            }
            Lay(cfg.splitPack, Vector3.zero, Quaternion.Euler(-14f, 200f, 9f), 2.2f, 0f);
            for (int i = 0; thingsToo && i < 11 && cfg.junk.Count > 0; i++)
            {
                float a = i * 2.39996f, r = 1.5f + 0.42f * i;
                Lay(cfg.junk[i % cfg.junk.Count], new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, Quaternion.Euler(70f * Mathf.Sin(i * 3f), i * 77f, 80f * Mathf.Cos(i * 2f)), 1.2f, 0.14f);
            }
            return root;
        }

        void Burst()
        {
            dying = -1f;
            Vector3 middle = sim.Position + Vector3.up * (0.9f * Size);
            run.BurstOpen(middle, sim.Radius);
            Scraps(middle, 46, 11f);
            for (int i = 0; i < 22; i++) Litter(middle, 5f + 5f * UnityEngine.Random.value);
            hole.gameObject.SetActive(false);
            LeavePack(cfg, mats, transform, sim.Position, OnGround, thingsToo: false);   // they're still in the air
            burst?.Invoke();
        }
    }
}
