using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws the Brassback from what his fight says he's doing: a crab under a bathtub that he's very attached to.</summary>
    public sealed class BrassbackView : MonoBehaviour
    {
        const int Stars = 5;

        BrassbackSim sim;
        BrassbackConfig cfg;
        RunController run;
        MaterialFactory mats;
        RigDrawer rig;
        Transform on, whole, cracked, stars;
        SphereCollider bulk;
        float gait, flip, spin, spinRate, dying = -1f, bit = 10f, fxIn;
        Vector3 squash = Vector3.one, lean, last;
        int brass, dust;
        Action burst;
        Transform tub;
        Vector3 tubFall;
        bool tubRests;

        /// <param name="onBurst">Called when he's finally gone.</param>
        public static BrassbackView Build(BrassbackSim sim, RunController run, MaterialFactory mats, Transform parent, Action onBurst)
        {
            var view = new GameObject(sim.Config.displayName).AddComponent<BrassbackView>();
            view.transform.SetParent(parent, false);
            view.Init(sim, run, mats, onBurst);
            return view;
        }

        void Init(BrassbackSim brassback, RunController controller, MaterialFactory materials, Action onBurst)
        {
            (sim, cfg, run, mats, burst) = (brassback, brassback.Config, controller, materials, onBurst);
            rig = new RigDrawer(cfg.rig != null ? cfg.rig : cfg.family.rig, cfg.family.anim, hopper: false, mats, 1);
            brass = run.FxColor(new Color(1f, 0.72f, 0.25f));
            dust = run.SoftFx(run.Config.horde.slamDust);
            on = new GameObject("Body").transform;
            on.SetParent(transform, false);
            whole = Put(cfg.tubModel, on);
            cracked = Put(cfg.crackedModel, on);
            stars = new GameObject("Stars").transform;
            stars.SetParent(transform, false);
            var gold = mats.Glow(new Color(1f, 0.85f, 0.3f));
            for (int i = 0; i < Stars; i++) mats.Primitive(PrimitiveType.Cube, Color.yellow, stars, "Star", keepCollider: false).GetComponent<Renderer>().sharedMaterial = gold;
            bulk = new GameObject("Bulk").AddComponent<SphereCollider>();
            bulk.transform.SetParent(transform, false);
            bulk.radius = sim.Radius * 0.78f;
            last = sim.Position;
            sim.Began += OnBegan;
            sim.Crashed += OnCrashed;
            sim.TubCracked += OnCracked;
            sim.Died += OnDied;
        }

        Transform Put(in PrefabModel model, Transform parent)
        {
            var go = model.Spawn(parent, "Tub");
            mats.Convert(go);
            return go != null ? go.transform : new GameObject("Tub").transform;
        }

        void OnDestroy()
        {
            if (sim == null) return;
            sim.Began -= OnBegan;
            sim.Crashed -= OnCrashed;
            sim.TubCracked -= OnCracked;
            sim.Died -= OnDied;
        }

        void OnBegan(BrassMove move) { if (move == BrassMove.Stuck) bit = 0f; }

        void OnCrashed(Vector3 at)
        {
            run.Rubble(at, 3.5f);
            Sparks(at + Vector3.up * 1.6f, 26, 7f);
        }

        void OnCracked()
        {
            Sparks(sim.Position + Vector3.up * sim.Radius * 1.4f, 40, 9f);
            run.Fx.Spawn(sim.Position + Vector3.up * sim.Radius, sim.Radius, sim.Radius * 4f, 0.3f, brass, 0.4f);
            run.SlowTime(0.3f);
        }

        void OnDied()
        {
            dying = 0f;
            run.SlowTime(0.6f);
        }

        void Sparks(Vector3 at, int many, float speed)
        {
            for (int i = 0; i < many; i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.2f;
                run.Fx.SpawnShard(at, way * (speed * (0.4f + UnityEngine.Random.value)), 16f, 0.08f + 0.16f * UnityEngine.Random.value, 0.9f, brass);
            }
        }

        void LateUpdate()
        {
            if (sim == null) return;
            float dt = Time.deltaTime, time = Time.time;
            stars.gameObject.SetActive(false);
            if (sim.Move == BrassMove.Dead)
            {
                bulk.enabled = false;
                DropTub(dt);
                if (dying < 0f) return;
                dying += dt;
                if (dying >= cfg.burstSeconds) { Burst(); return; }
            }
            Pose(dt, time);
        }

        void Pose(float dt, float time)
        {
            var move = sim.Move;
            float t = sim.T, quick = 9f, r = sim.Radius;
            var want = Vector3.one;
            var tip = Vector3.zero;
            float up = 0f, over = 0f, rate = 0f;
            var pose = new RigPose { time = time, seed = 0.4f, hop = -1f, awake = move != BrassMove.Sitting, hit = sim.HitFlash };
            bit += dt;
            pose.bite = bit < 0.25f ? Mathf.Sin(bit / 0.25f * Mathf.PI) : 0f;
            float moved = Vector3.ProjectOnPlane(sim.Position - last, Vector3.up).magnitude, speed = dt > 0f ? moved / dt : 0f;
            last = sim.Position;
            gait += moved / Mathf.Max(0.05f, rig.Stride * cfg.family.model.scale * cfg.scale) * Mathf.PI;
            pose.run = Mathf.Clamp01(speed / 6f);
            switch (move)
            {
                case BrassMove.Sitting:
                    // From a distance, somebody's left a bath out.
                    up = -0.34f;
                    want.y = 0.94f + 0.02f * Mathf.Sin(time * 1.2f);
                    pose.asleep = 1f;
                    quick = 4f;
                    break;
                case BrassMove.Waking:
                {
                    float s = Mathf.Sin(Mathf.Clamp01(t * 1.3f) * Mathf.PI);
                    up = Mathf.Lerp(-0.34f, 0.1f, Mathf.Clamp01(t * 3f));
                    tip = new Vector3(-16f * s, 0f, Mathf.Sin(time * 38f) * 3f * s);
                    pose.windup = s;
                    pose.startle = 1f - t;
                    break;
                }
                case BrassMove.Sidling:
                    // Claws up in front of his face.
                    pose.windup = 0.42f + 0.05f * Mathf.Sin(time * 3f);
                    tip.z = Mathf.Sin(gait) * 3f;
                    tip.x = 5f;
                    break;
                case BrassMove.Raising:
                    pose.windup = Mathf.SmoothStep(0f, 1f, t);
                    tip.x = -20f * Mathf.SmoothStep(0f, 1f, t);
                    up = 0.08f * t;
                    break;
                case BrassMove.Stuck:
                    tip.x = 13f - 5f * Mathf.Max(0f, Mathf.Sin(time * 13f));
                    quick = 26f;
                    break;
                case BrassMove.Pawing:
                    gait += dt * 13f;
                    pose.run = 0.75f;
                    tip = new Vector3(14f * t, 0f, Mathf.Sin(time * 44f) * 2f * t);
                    want = new Vector3(1f + 0.05f * t, 1f - 0.1f * t, 1f);
                    if (Every(0.05f)) run.Fx.SpawnShard(sim.Position - sim.ChargeWay * r + Vector3.up * 0.3f, -sim.ChargeWay * 4f + Vector3.up * 2f + UnityEngine.Random.insideUnitSphere * 2f, 3f, 0.9f, 0.6f, dust);
                    break;
                case BrassMove.Charging:
                    pose.run = 1f;
                    tip.x = 11f;
                    want.z = 1.06f;
                    if (Every(0.03f)) run.Fx.SpawnShard(sim.Position + UnityEngine.Random.insideUnitSphere * r * 0.6f + Vector3.up * 0.3f, Vector3.up * 1.5f, 1f, 1.4f, 0.7f, dust);
                    break;
                case BrassMove.Flipped:
                {
                    // On his back in his own bath, all legs.
                    float still = Mathf.Clamp01((1f - t) * 6f);
                    over = 180f * still;
                    gait += dt * 17f;
                    pose.run = 1f;
                    tip.x = Mathf.Sin(time * 5f) * 9f * still;
                    tip.y = Mathf.Sin(time * 2.1f) * 14f * still;
                    pose.windup = 0.5f + 0.5f * Mathf.Sin(time * 12f);
                    pose.startle = 1f;
                    quick = 13f;
                    Dizzy(time);
                    break;
                }
                case BrassMove.Skidding:
                    tip.x = -13f * (1f - t);
                    break;
                case BrassMove.Bubbling:
                    tip.x = -9f + 5f * Mathf.Sin(time * 26f);
                    pose.windup = 0.8f;
                    want.y = 1f + 0.05f * Mathf.Sin(time * 26f);
                    break;
                case BrassMove.Tucking:
                    up = -0.3f * t;
                    want = new Vector3(1f, 1f - 0.12f * t, 1f);
                    rate = 500f * t;
                    pose.asleep = t;
                    break;
                case BrassMove.Spinning:
                    up = -0.26f;
                    rate = 900f;
                    tip.x = 4f;
                    pose.asleep = 1f;
                    if (Every(0.04f)) run.Fx.SpawnShard(sim.Position + Quaternion.Euler(0f, time * 900f, 0f) * Vector3.forward * r, Vector3.up * 2f + UnityEngine.Random.insideUnitSphere * 3f, 8f, 0.12f, 0.6f, brass);
                    break;
                case BrassMove.Dizzy:
                {
                    float still = Mathf.Clamp01((1f - t) * 4f);
                    tip = new Vector3(-6f, Mathf.Sin(time * 2.2f) * 13f, Mathf.Sin(time * 3.1f) * 14f) * still;
                    pose.windup = 0.1f;
                    pose.asleep = 0.45f * still;
                    Dizzy(time);
                    break;
                }
                case BrassMove.Dead:
                {
                    float u = dying / cfg.burstSeconds;
                    gait += dt * 26f;
                    pose.run = 1f;
                    want = Vector3.one * (1f + 0.22f * u * u + 0.04f * u * Mathf.Sin(time * 55f));
                    tip.z = Mathf.Sin(time * 58f) * 8f * u;
                    pose.startle = pose.windup = 1f;
                    quick = 30f;
                    if (Every(Mathf.Lerp(0.12f, 0.03f, u))) Sparks(sim.Position + Vector3.up * r, 2, 6f);
                    break;
                }
            }
            pose.gait = gait;
            float ease = 1f - Mathf.Exp(-quick * dt);
            squash = Vector3.Lerp(squash, want, ease);
            lean = Vector3.Lerp(lean, tip, ease);
            lift = Mathf.Lerp(lift, up, ease);
            flip = Mathf.Lerp(flip, over, 1f - Mathf.Exp(-11f * dt));
            spinRate = Mathf.Lerp(spinRate, rate, 1f - Mathf.Exp(-5f * dt));
            spin = spinRate > 5f ? spin + spinRate * dt : Mathf.MoveTowardsAngle(Mathf.Repeat(spin, 360f), 0f, 500f * dt);

            var model = cfg.family.model;
            float size = cfg.scale * model.scale;
            Vector3 hub = Vector3.up * (0.62f * size);
            var turn = Quaternion.LookRotation(sim.Facing, Vector3.up) * Quaternion.Euler(0f, spin, 0f) * Quaternion.Euler(lean) * Quaternion.Euler(0f, 0f, flip);
            // Upside down he lies on the tub, which is taller than his legs are long.
            Vector3 at = sim.Position + Vector3.up * (lift * r + Mathf.Sin(Mathf.Clamp01(flip / 180f) * Mathf.PI) * r * 0.7f + Mathf.Clamp01(flip / 180f) * 0.42f * size) + hub - turn * hub;
            var scale = squash * size;
            on.SetPositionAndRotation(at, turn);
            on.localScale = scale;
            if (whole.gameObject.activeSelf == sim.Cracked) { whole.gameObject.SetActive(!sim.Cracked); cracked.gameObject.SetActive(sim.Cracked); }
            rig.Clear();
            rig.Add(Matrix4x4.TRS(at, turn, scale), pose);
            rig.Draw();

            bulk.transform.position = sim.Position + Vector3.up * (r * 0.75f);
            bulk.enabled = move is not (BrassMove.Dead or BrassMove.Charging or BrassMove.Spinning) && !SqueezeOut(dt);
        }
        float lift;

        // As with the Mother Toad: he isn't solid while someone's inside him.
        bool SqueezeOut(float dt)
        {
            var body = run.Player != null ? run.Player.GetComponent<CharacterController>() : null;
            if (body == null || !body.enabled) return false;
            Vector3 off = run.Player.transform.position - sim.Position;
            if (Mathf.Abs(off.y) > sim.Radius * 1.7f) return false;
            off.y = 0f;
            float clear = bulk.radius + body.radius + body.skinWidth + 0.05f, far = off.magnitude;
            if (far >= clear) return false;
            body.Move((far > 0.05f ? off / far : sim.Facing) * Mathf.Min(clear - far, 16f * dt));
            return true;
        }

        void Dizzy(float time)
        {
            stars.gameObject.SetActive(true);
            stars.position = sim.Position + Vector3.up * (sim.Radius * 2.1f);
            for (int i = 0; i < stars.childCount; i++)
            {
                float a = time * 3.4f + i * Mathf.PI * 2f / Stars;
                var s = stars.GetChild(i);
                s.localPosition = new Vector3(Mathf.Cos(a), 0.18f * Mathf.Sin(a * 2f + i), Mathf.Sin(a)) * (sim.Radius * 0.7f);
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

        // ---------- the end of him ----------

        /// <summary>The tub, where it came to rest. Somebody might want it.</summary>
        public static Transform LeaveTub(BrassbackConfig cfg, MaterialFactory mats, Transform parent, Vector3 at)
        {
            var root = new GameObject("His Bath").transform;
            root.SetParent(parent, false);
            var model = cfg.crackedModel.Spawn(root, "Tub");
            if (model != null) model.transform.localPosition = Vector3.zero;
            mats.Convert(model);
            root.localScale = Vector3.one * (cfg.scale * cfg.family.model.scale);
            root.SetPositionAndRotation(at + Vector3.up * TubRest(cfg), Settled);
            return root;
        }

        // The right way up at last.
        static readonly Quaternion Settled = Quaternion.Euler(0f, 35f, 180f) * Quaternion.Euler(4f, 0f, 3f);
        static float TubRest(BrassbackConfig cfg) => 1.02f * cfg.scale * cfg.family.model.scale;

        void Burst()
        {
            dying = -1f;
            on.gameObject.SetActive(false);
            Vector3 middle = sim.Position + Vector3.up * sim.Radius;
            run.BurstOpen(middle, sim.Radius);
            Sparks(middle, 40, 11f);
            tub = LeaveTub(cfg, mats, transform, sim.Position);
            tub.SetPositionAndRotation(on.position, on.rotation);
            tubFall = new Vector3(1.6f, 12f, -1.2f);
            burst?.Invoke();
        }

        void DropTub(float dt)
        {
            if (tub == null) return;
            if (tubRests) { tub.rotation = Quaternion.Slerp(tub.rotation, Settled, 1f - Mathf.Exp(-8f * dt)); return; }
            tubFall.y -= 17f * dt;
            tub.position += tubFall * dt;
            tub.Rotate(new Vector3(40f, 90f, 230f) * dt, Space.World);
            float floor = (run.Horde.Ground != null ? run.Horde.Ground.Height(tub.position) : 0f) + TubRest(cfg);
            if (tub.position.y > floor || tubFall.y > 0f) return;
            tub.position = new Vector3(tub.position.x, floor, tub.position.z);
            run.Rubble(tub.position + Vector3.down * TubRest(cfg), 2f);
            tubFall = new Vector3(tubFall.x * 0.5f, -tubFall.y * 0.36f, tubFall.z * 0.5f);
            tubRests = tubFall.y < 1.3f;
        }
    }
}
