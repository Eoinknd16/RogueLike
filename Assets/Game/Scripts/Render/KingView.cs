using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws the Thousand-Legged King from what his fight says he's doing: a windmill on a string of carts, on fourteen legs.</summary>
    public sealed class KingView : MonoBehaviour
    {
        sealed class Leg { public Transform thigh, shin; public KingSim.Foot foot; public float lift; }

        KingSim sim;
        KingConfig cfg;
        RunController run;
        MaterialFactory mats;
        Action dead;
        Transform head, mill, sails, tail, brake, driver;
        readonly List<Transform> carts = new(), joints = new();
        readonly List<float> jolt = new();
        readonly List<Leg> legs = new();
        readonly List<Light> glows = new();
        readonly List<GameObject> hots = new();
        readonly List<Transform> neck = new();
        float turning, fallen = -1f, hop, stampIn;
        int dust, salt, gold;
        Vector3 lastFeet;
        bool pulledNow, wasNear = true;

        /// <param name="onDead">Called when it's all over, one way or the other.</param>
        public static KingView Build(KingSim sim, RunController run, MaterialFactory mats, Transform parent, Action onDead)
        {
            var view = new GameObject(sim.Config.displayName).AddComponent<KingView>();
            view.transform.SetParent(parent, false);
            view.Init(sim, run, mats, onDead);
            return view;
        }

        Transform Model(in PrefabModel model, Transform parent, string what)
        {
            var root = new GameObject(what).transform;
            root.SetParent(parent, false);
            mats.Convert(model.Spawn(root, "Model"));
            return root;
        }

        void Init(KingSim king, RunController controller, MaterialFactory materials, Action onDead)
        {
            (sim, cfg, run, mats, dead) = (king, king.Config, controller, materials, onDead);
            dust = run.SoftFx(run.Config.horde.slamDust);
            salt = run.FxColor(cfg.sackColor);
            gold = run.FxColor(new Color(1f, 0.8f, 0.3f));
            head = Model(cfg.headModel, transform, "Head");
            for (int i = 0; i < sim.Segments.Count; i++)
            {
                var cart = Model(cfg.segmentModel, transform, "Cart");
                carts.Add(cart);
                jolt.Add(0f);
                var joint = Model(cfg.jointModel, cart, "Joint");
                joint.localPosition = new Vector3(0f, KingSim.JointAbove, KingSim.JointAhead);
                joints.Add(joint);
                var hot = mats.Primitive(PrimitiveType.Sphere, Color.yellow, joint, "Hot", keepCollider: false);
                hot.GetComponent<Renderer>().sharedMaterial = mats.Glow(new Color(1f, 0.55f, 0.15f));
                hot.transform.localScale = Vector3.one * 1.12f;
                hot.SetActive(false);
                hots.Add(hot);
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(joint, false);
                (glow.type, glow.color, glow.range, glow.intensity, glow.enabled) = (LightType.Point, new Color(1f, 0.62f, 0.2f), 7f, 4f, false);
                glows.Add(glow);
            }
            for (int i = 0; i < 4; i++) neck.Add(Model(cfg.jointModel, transform, "Neck"));
            mill = Model(cfg.millModel, carts[Mathf.Min(1, carts.Count - 1)], "Mill");
            sails = Model(cfg.sailsModel, mill, "Sails");
            sails.localPosition = new Vector3(0f, SailsHigh, SailsAhead);
            tail = Model(cfg.tailModel, carts[^1], "Tail");
            brake = Model(cfg.brakeModel, carts[Mathf.Min(cfg.brakeOn, carts.Count - 1)], "Brake");
            foreach (var f in sim.Feet) legs.Add(new Leg { foot = f, thigh = Model(cfg.thighModel, transform, "Thigh"), shin = Model(cfg.shinModel, transform, "Shin") });
            sim.Stamped += OnStamp;
            sim.Toppled += OnTopple;
            sim.Began += OnBegan;
            sim.Died += OnDied;
            sim.Pulled += OnPulled;
            LateUpdate();
        }

        /// <summary>Where the sails turn, up the mill: its model's made to it.</summary>
        public const float SailsHigh = 5.2f, SailsAhead = 1.35f;

        void OnDestroy()
        {
            if (sim == null) return;
            sim.Stamped -= OnStamp;
            sim.Toppled -= OnTopple;
            sim.Began -= OnBegan;
            sim.Died -= OnDied;
            sim.Pulled -= OnPulled;
        }

        void OnPulled() => pulledNow = true;

        void OnBegan(KingMove move)
        {
            if (move is not (KingMove.Winded or KingMove.Dizzy)) return;
            for (int i = 0; i < carts.Count; i++) if (sim.Segments[i].open) Spray(carts[i].position, 14, 5f, gold, 0.14f);
        }

        void OnStamp(Vector3 at)
        {
            float far = (at - run.Player.transform.position).magnitude;
            if (far > 60f) return;
            for (int i = 0; i < 5; i++)
            {
                float a = (i + UnityEngine.Random.value) * Mathf.PI * 0.4f;
                run.Fx.SpawnShard(at + Vector3.up * 0.2f, new Vector3(Mathf.Cos(a) * 2.2f, 0.8f, Mathf.Sin(a) * 2.2f), 0f, 0.7f, 0.5f, dust);
            }
            // One in every few, or it's a drum roll.
            if (far > 42f || Time.time < stampIn) return;
            stampIn = Time.time + 0.16f;
            StampHeard?.Invoke(at);
        }

        /// <summary>A foot near enough to hear.</summary>
        public event Action<Vector3> StampHeard;

        void OnTopple()
        {
            fallen = 0f;
            run.SlowTime(0.7f);
        }

        void OnDied()
        {
            Vector3 at = sim.Position;
            if (!sim.Escaped) run.BurstOpen(at + Vector3.up * 0.5f, 0.8f);
            else for (int i = 0; i < 16; i++) run.Fx.SpawnShard(at + Vector3.up * 0.4f, UnityEngine.Random.onUnitSphere * 2f + Vector3.up, 0f, 0.8f, 0.9f, dust);
            if (driver != null) driver.gameObject.SetActive(false);
            dead?.Invoke();
        }

        void Spray(Vector3 at, int many, float speed, int color, float size)
        {
            for (int i = 0; i < many; i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.8f;
                run.Fx.SpawnShard(at, way * (speed * (0.4f + UnityEngine.Random.value)), 14f, size * (0.6f + UnityEngine.Random.value), 0.9f, color);
            }
        }

        void LateUpdate()
        {
            if (sim == null) return;
            float dt = Time.deltaTime, t = Time.time;
            bool over = sim.Move >= KingMove.Toppling && !sim.Tame;
            // Nobody can see him from right across the map.
            bool near = (sim.Position - run.Player.transform.position).sqrMagnitude < 420f * 420f;
            if (near != wasNear) foreach (Transform child in transform) if (child != driver) child.gameObject.SetActive(near);
            wasNear = near;
            if (!near) return;

            float high = sim.High, busy = sim.Move switch { KingMove.Waiting => 0.15f, KingMove.Marching or KingMove.Coming => 1.6f, KingMove.Spinning or KingMove.Reversing => 2.6f, KingMove.Winded or KingMove.Dizzy => 0.1f, _ => 0.7f };
            turning += (over ? 0f : 70f * busy) * dt;
            sails.localRotation = Quaternion.Euler(0f, 0f, turning);
            if (fallen >= 0f) fallen += dt;

            for (int i = 0; i < carts.Count; i++)
            {
                var s = sim.Segments[i];
                float bob = over ? 0f : 0.16f * Mathf.Sin(t * 5.5f * Mathf.Max(0.3f, busy) + i * 1.1f) * Mathf.Min(1f, busy), h = high + bob, roll = over ? 0f : 3f * Mathf.Sin(t * 3f + i * 0.9f) * Mathf.Min(1f, busy);
                // Down one after another, from the back.
                float down = fallen < 0f ? 0f : Mathf.Clamp01((fallen - (carts.Count - 1 - i) * 0.24f) / 0.35f), was = jolt[i];
                h = Mathf.Lerp(h, 0.95f, down * down);
                roll = Mathf.Lerp(roll, i % 2 == 0 ? 14f : -11f, down);
                if (down >= 1f && was < 1f && fallen >= 0f)
                {
                    run.Rubble(s.at, 3.2f);
                    Spray(s.at + Vector3.up, 12, 5f, salt, 0.18f);
                }
                jolt[i] = down;
                Vector3 facing = s.facing.sqrMagnitude > 0.01f ? s.facing : Vector3.forward;
                carts[i].SetPositionAndRotation(s.at + Vector3.up * h, Quaternion.LookRotation(facing) * Quaternion.Euler(0f, 0f, roll));
                carts[i].localScale = Vector3.one * (1f + 0.05f * s.flash);
                bool open = s.open && !over;
                float beat = 0.5f + 0.5f * Mathf.Sin(t * 14f);
                joints[i].localScale = Vector3.one * (open ? 1.5f + 0.25f * beat : 0.9f);
                if (glows[i].enabled != open) { glows[i].enabled = open; hots[i].SetActive(open); }
            }

            Vector3 way = sim.Facing.sqrMagnitude > 0.01f ? sim.Facing : Vector3.forward;
            float sink = fallen < 0f ? 0f : Mathf.Clamp01((fallen - carts.Count * 0.24f) / 0.4f);
            if (sim.Move != KingMove.Fleeing && sim.Move != KingMove.Dead) lastFeet = sim.Position;
            // Waking, he rears up and has a look at them.
            float rear = sim.Move == KingMove.Waking ? Mathf.Sin(Mathf.Clamp01(sim.T * 1.1f) * Mathf.PI) : 0f;
            head.SetPositionAndRotation(lastFeet + Vector3.up * Mathf.Lerp(high + 0.2f + 2.2f * rear + 0.2f * Mathf.Sin(t * 2.2f), 1f, sink), Quaternion.LookRotation(sim.Move == KingMove.Fleeing || sim.Move == KingMove.Dead ? sim.Segments[0].facing : way) * Quaternion.Euler(-26f * rear + 24f * sink, 7f * Mathf.Sin(t * 1.3f), 5f * Mathf.Sin(t * 0.9f) + 20f * sink));

            // A bit of neck, sagging, from the first cart to the back of his head.
            Vector3 nape = head.position - head.forward * 0.9f, collar = carts[0].position + carts[0].forward * 2f + carts[0].up * 0.55f;
            for (int i = 0; i < neck.Count; i++)
            {
                float k = (i + 0.5f) / neck.Count;
                neck[i].SetPositionAndRotation(Vector3.Lerp(collar, nape, k) + Vector3.down * (0.5f * Mathf.Sin(k * Mathf.PI)), Quaternion.LookRotation((nape - collar).sqrMagnitude > 0.01f ? nape - collar : way));
            }

            brake.gameObject.SetActive(near && sim.Move is KingMove.Walking or KingMove.Waiting or KingMove.Coming);
            float yank = pulledNow ? 1f : 0f;
            pulledNow = false;
            brake.localRotation = Quaternion.Euler(8f * Mathf.Sin(t * 1.9f) + 30f * yank, 0f, 6f * Mathf.Sin(t * 1.4f));

            foreach (var l in legs) Bend(l, dt, over);
            Run(dt, t);
        }

        // Hip to foot by way of a knee that sticks up and out.
        void Bend(Leg l, float dt, bool over)
        {
            var cart = carts[l.foot.segment];
            Vector3 out_ = cart.right * l.foot.side, hip = cart.position + out_ * 0.9f + Vector3.down * 0.1f;
            l.lift = l.foot.down ? 0f : Mathf.Sin(l.foot.step * Mathf.PI) * 2.1f;
            // Once he's down they stick out any old way.
            Vector3 foot = over ? sim.Segments[l.foot.segment].at + out_ * (4.6f + 0.4f * l.foot.segment % 1.3f) + cart.forward * (l.foot.side * 1.1f) : l.foot.at + Vector3.up * l.lift;
            Vector3 to = foot - hip;
            float far = Mathf.Clamp(to.magnitude, Mathf.Abs(cfg.thigh - cfg.shin) + 0.05f, cfg.thigh + cfg.shin - 0.02f);
            to = to.sqrMagnitude > 1e-4f ? to.normalized : Vector3.down;
            float along = (cfg.thigh * cfg.thigh - cfg.shin * cfg.shin + far * far) / (2f * far), off = Mathf.Sqrt(Mathf.Max(0f, cfg.thigh * cfg.thigh - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(Vector3.up * 1.1f + out_, to).normalized, knee = hip + to * along + bend * off, end = hip + to * far;
            l.thigh.SetPositionAndRotation(hip, Quaternion.LookRotation(knee - hip, out_));
            l.shin.SetPositionAndRotation(knee, Quaternion.LookRotation(end - knee, out_));
        }

        // A very small king, running.
        void Run(float dt, float t)
        {
            if (sim.Move != KingMove.Fleeing) return;
            if (driver == null)
            {
                driver = Model(cfg.driverModel, transform, "Driver");
                Spray(sim.Position + Vector3.up, 20, 6f, gold, 0.12f);
            }
            hop += dt * 5.2f;
            float up = Mathf.Abs(Mathf.Sin(hop * Mathf.PI));
            driver.SetPositionAndRotation(sim.Position + Vector3.up * (0.5f * up), Quaternion.LookRotation(sim.Facing.sqrMagnitude > 0.01f ? sim.Facing : Vector3.forward) * Quaternion.Euler(-14f + 26f * up, 0f, 9f * Mathf.Sin(t * 21f)));
            float squash = 1f - up;
            driver.localScale = new Vector3(1f + 0.25f * squash, 1f - 0.3f * squash, 1f + 0.25f * squash) * (1f + 0.3f * sim.HitFlash);
        }
    }
}
