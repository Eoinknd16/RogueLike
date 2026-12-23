using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Draws the Mother Toad and what's around her: her body posed from what the fight says she's doing, her throat
    /// and tongue, the eggs in their nests and the bells. When she dies she swells up, and then there's a lot less of her.
    /// </summary>
    public sealed class ToadView : MonoBehaviour
    {
        sealed class EggView { public ToadSim.Egg egg; public Transform shell; public bool gone; public float yaw; }
        sealed class BellView { public ToadSim.Bell bell; public Transform hang; }

        const int Stars = 5;

        ToadSim sim;
        ToadConfig cfg;
        RunController run;
        RigDrawer rig;
        TongueRenderer tongue;
        Transform on, sac, stars;
        Renderer sacLook;
        Material calm, lit;
        SphereCollider bulk;
        readonly List<EggView> eggs = new();
        readonly List<BellView> bells = new();
        int shellColor, goldColor, gooColor;
        float throat, dying = -1f, bit = 10f, puffIn;
        Vector3 squash = Vector3.one;
        Vector3 lean;
        Action burst;
        System.Random rng = new();

        /// <param name="onBurst">Called when she's finally gone.</param>
        public static ToadView Build(ToadSim sim, RunController run, MaterialFactory mats, Transform parent, Action onBurst)
        {
            var view = new GameObject(sim.Config.displayName).AddComponent<ToadView>();
            view.transform.SetParent(parent, false);
            view.Init(sim, run, mats, onBurst);
            return view;
        }

        void Init(ToadSim toad, RunController controller, MaterialFactory mats, Action onBurst)
        {
            sim = toad;
            materials = mats;
            cfg = toad.Config;
            run = controller;
            burst = onBurst;
            var fam = cfg.family;
            rig = new RigDrawer(cfg.rig != null ? cfg.rig : fam.rig, fam.anim, hopper: true, mats, 1);
            tongue = new TongueRenderer(cfg.tongueWidth, cfg.tongue, 0.7f, mats, 1);
            shellColor = run.FxColor(cfg.shell);
            goldColor = run.FxColor(new Color(1f, 0.8f, 0.35f));
            gooColor = run.FxColor(cfg.throatOpen);

            on = new GameObject("Body").transform;
            on.SetParent(transform, false);
            Dress(cfg.crown, "Crown", mats);
            Dress(cfg.warts, "Warts", mats);
            calm = mats.Shiny(cfg.throat, 0.5f, 0.08f);
            lit = mats.Glow(cfg.throatOpen);
            var ball = mats.Primitive(PrimitiveType.Sphere, cfg.throat, on, "Throat", keepCollider: false);
            sac = ball.transform;
            sacLook = ball.GetComponent<Renderer>();
            sacLook.sharedMaterial = calm;

            stars = new GameObject("Stars").transform;
            stars.SetParent(transform, false);
            var gold = mats.Glow(new Color(1f, 0.85f, 0.3f));
            for (int i = 0; i < Stars; i++)
            {
                var s = mats.Primitive(PrimitiveType.Cube, Color.yellow, stars, "Star", keepCollider: false);
                s.GetComponent<Renderer>().sharedMaterial = gold;
            }

            // So nobody walks through her, and the camera stays outside.
            bulk = new GameObject("Bulk").AddComponent<SphereCollider>();
            bulk.transform.SetParent(transform, false);
            bulk.radius = sim.Radius * 0.82f;

            for (int i = 0; i < sim.Eggs.Count; i++)
            {
                var e = sim.Eggs[i];
                var nest = new GameObject($"Nest {i + 1}").transform;
                nest.SetParent(transform, false);
                nest.SetPositionAndRotation(e.at, Quaternion.LookRotation(Flat(sim.Position - e.at), Vector3.up));
                mats.Convert(cfg.nest.Spawn(nest, "Straw"));
                var shell = new GameObject("Egg").transform;
                shell.SetParent(nest, false);
                if (cfg.eggModels.Count > 0) mats.Convert(cfg.eggModels[i % cfg.eggModels.Count].Spawn(shell, "Shell"));
                var solid = shell.gameObject.AddComponent<SphereCollider>();
                solid.center = Vector3.up * 0.6f;
                solid.radius = 0.5f;
                eggs.Add(new EggView { egg = e, shell = shell, yaw = (i * 47 % 50) - 25 });
            }
            foreach (var b in sim.Bells)
            {
                var post = new GameObject("Bell").transform;
                post.SetParent(transform, false);
                post.SetPositionAndRotation(b.foot, Quaternion.LookRotation(Flat(sim.Position - b.foot), Vector3.up));
                mats.Convert(cfg.bellPost.Spawn(post, "Post"));
                foreach (float x in new[] { -1.2f, 1.2f })
                {
                    var leg = new GameObject("Leg").AddComponent<BoxCollider>();
                    leg.transform.SetParent(post, false);
                    leg.center = new Vector3(x, 1.7f, 0f);
                    leg.size = new Vector3(0.35f, 3.4f, 0.35f);
                }
                var hang = new GameObject("Hang").transform;
                hang.SetParent(post, false);
                hang.position = b.middle + Vector3.up * 0.68f;
                mats.Convert(cfg.bell.Spawn(hang, "Bronze"));
                var round = hang.gameObject.AddComponent<SphereCollider>();
                round.center = Vector3.down * 0.68f;
                round.radius = 0.6f;
                bells.Add(new BellView { bell = b, hang = hang });
            }
            sim.Began += OnBegan;
            sim.Hatched += OnHatched;
            sim.Rang += OnRang;
            sim.Died += OnDied;
        }

        void Dress(in PrefabModel model, string part, MaterialFactory mats) => mats.Convert(model.Spawn(on, part));

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        void OnDestroy()
        {
            tongue?.Dispose();
            if (sim == null) return;
            sim.Began -= OnBegan;
            sim.Hatched -= OnHatched;
            sim.Rang -= OnRang;
            sim.Died -= OnDied;
        }

        static Quaternion Settled => Quaternion.Euler(CrownLean);

        void Update()
        {
            if (crownRests && crown != null) crown.rotation = Quaternion.Slerp(crown.rotation, Settled, 1f - Mathf.Exp(-9f * Time.deltaTime));
        }

        void OnBegan(ToadMove move)
        {
            if (move == ToadMove.LashStuck) bit = 0f;
            if (move == ToadMove.Leaping) run.Rubble(sim.Position, sim.Radius * 1.1f);
        }

        void OnHatched(ToadSim.Egg egg)
        {
            for (int i = 0; i < 16; i++)
            {
                var way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.4f;
                run.Fx.SpawnShard(egg.at + Vector3.up * 0.6f, way * (3f + 3f * UnityEngine.Random.value), 14f, 0.12f + 0.14f * UnityEngine.Random.value, 0.9f, shellColor);
            }
            run.Fx.Spawn(egg.at + Vector3.up * 0.6f, 0.4f, 2.4f, 0.25f, shellColor);
        }

        void OnRang(ToadSim.Bell bell)
        {
            run.Fx.Spawn(bell.middle, 0.8f, 5f, 0.35f, goldColor, 0.12f);
            run.Fx.Spawn(bell.middle, 0.4f, 9f, 0.6f, goldColor, 0.05f);
        }

        void OnDied()
        {
            dying = 0f;
            run.SlowTime(0.7f);
        }

        void LateUpdate()
        {
            if (sim == null) return;
            float dt = Time.deltaTime, time = Time.time;
            foreach (var e in eggs) Rock(e, time);
            foreach (var b in bells) Swing(b);
            tongue.Clear();
            stars.gameObject.SetActive(false);
            if (sim.Move == ToadMove.Dead)
            {
                bulk.enabled = false;
                DropCrown(dt);
                if (dying < 0f) return;
                dying += dt;
                if (dying >= cfg.burstSeconds) { Burst(); return; }
            }
            Pose(dt, time);
            tongue.Draw();
        }

        // What her body does in each move. Everything eases, so moves run into each other.
        void Pose(float dt, float time)
        {
            var move = sim.Move;
            float t = sim.T, full = 0f, quick = 9f;
            var want = Vector3.one;
            var tip = Vector3.zero;   // pitch, yaw, roll
            var pose = new RigPose { time = time, seed = 1.7f, hop = -1f, awake = move != ToadMove.Asleep, hit = sim.HitFlash };
            bit += dt;
            pose.bite = bit < 0.22f ? Mathf.Sin(bit / 0.22f * Mathf.PI) : 0f;
            switch (move)
            {
                case ToadMove.Asleep:
                {
                    // Long slow breaths, with a croak rolling round in her throat at the top of each.
                    float breath = Mathf.Sin(time * 1.1f);
                    want = new Vector3(1f + 0.02f * breath, 0.86f + 0.035f * breath, 1f + 0.02f * breath);
                    full = Mathf.Clamp01(breath * 0.5f + 0.1f) * (0.75f + 0.25f * Mathf.Sin(time * 21f));
                    pose.asleep = 1f;
                    pose.crouch = 0.5f;
                    quick = 4f;
                    break;
                }
                case ToadMove.Waking:
                {
                    float up = Mathf.Sin(Mathf.Clamp01(t * 1.25f) * Mathf.PI);
                    want = new Vector3(1f - 0.06f * up, 1f + 0.16f * up, 1f - 0.06f * up);
                    tip.x = -22f * up;
                    full = up;
                    pose.windup = up;
                    pose.startle = 1f - t;
                    tip.z = Mathf.Sin(time * 34f) * 2.2f * up;
                    break;
                }
                case ToadMove.Watching:
                {
                    float breath = Mathf.Sin(time * 2.4f);
                    want.y = 1f + 0.03f * breath;
                    full = 0.15f + 0.1f * breath;
                    break;
                }
                case ToadMove.LashWindup:
                case ToadMove.SweepWindup:
                    full = Mathf.SmoothStep(0f, 1f, t * 1.5f);
                    want = new Vector3(1f + 0.05f * t, 1f - 0.04f * t, 1f - 0.06f * t);
                    tip.x = -16f * Mathf.SmoothStep(0f, 1f, t);
                    tip.z = Mathf.Sin(time * 40f) * 1.6f * t;
                    pose.windup = t;
                    if (move == ToadMove.SweepWindup) tip.y = Vector3.SignedAngle(sim.Facing, sim.TongueWay, Vector3.up) * 0.3f * t;
                    break;
                case ToadMove.LashStuck:
                {
                    // Head down, hauling at a tongue that won't come.
                    float haul = Mathf.Max(0f, Mathf.Sin(sim.MoveTime * 11f)) * Mathf.Clamp01(sim.MoveTime * 3f);
                    tip.x = 15f - 13f * haul;
                    want = new Vector3(1f - 0.03f * haul, 1f - 0.05f * haul, 1f + 0.07f * haul);
                    full = 0.85f + 0.15f * Mathf.Sin(time * 16f);
                    pose.windup = 0.75f;
                    Vector3 from = Mouth;
                    float reach = Mathf.Clamp01(sim.MoveTime / 0.08f) * Mathf.Clamp01(sim.Left / 0.25f);
                    Vector3 end = sim.Position + sim.TongueWay * sim.TongueReach;
                    end.y = Floor(end) + (sim.Held != null ? cfg.raftHeight * 0.75f : 0.2f);
                    if (reach > 0.02f) tongue.Add(from, Vector3.Lerp(from, end, reach), time);
                    break;
                }
                case ToadMove.Sweeping:
                {
                    float angle = Vector3.SignedAngle(sim.Facing, sim.TongueWay, Vector3.up);
                    tip = new Vector3(8f, angle * 0.35f, -angle * 0.06f);
                    full = 0.5f;
                    pose.windup = 0.8f;
                    Vector3 end = sim.Position + sim.TongueWay * cfg.sweepRange;
                    end.y = Floor(end) + 0.45f;
                    tongue.Add(Mouth, end, time);
                    quick = 16f;
                    break;
                }
                case ToadMove.Crouching:
                    want = new Vector3(1f + 0.13f * t, 1f - 0.26f * t, 1f + 0.13f * t);
                    pose.crouch = t;
                    full = 0.2f;
                    break;
                case ToadMove.Leaping:
                    pose.hop = t;
                    want = Vector3.Lerp(new Vector3(0.88f, 1.2f, 0.92f), new Vector3(1.04f, 0.95f, 1.04f), t);
                    tip.x = Mathf.Lerp(-26f, 20f, t);
                    quick = 14f;
                    break;
                case ToadMove.Landed:
                    pose.land = 1f - t;
                    want = new Vector3(1f + 0.24f * (1f - t), 1f - 0.34f * (1f - t), 1f + 0.24f * (1f - t));
                    quick = 24f;
                    break;
                case ToadMove.Winded:
                case ToadMove.Stunned:
                {
                    // Flat out, or seeing stars.
                    float flop = Mathf.Clamp01((1f - t) * 5f);
                    want = move == ToadMove.Winded ? new Vector3(1f + 0.16f * flop, 1f - 0.24f * flop, 1f + 0.16f * flop) : Vector3.one;
                    tip = new Vector3(-10f * flop, Mathf.Sin(time * 2.1f) * 9f * flop, Mathf.Sin(time * 3.3f) * 9f * flop);
                    full = 0.8f + 0.2f * Mathf.Sin(time * 7f);
                    pose.land = move == ToadMove.Winded ? flop : 0f;
                    pose.windup = 0.5f * flop;
                    pose.asleep = 0.45f * flop;
                    Dizzy(time);
                    break;
                }
                case ToadMove.Croaking:
                {
                    float beat = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f));
                    full = beat;
                    tip.x = -14f * beat;
                    want.y = 1f + 0.05f * beat;
                    pose.windup = 1f - beat;
                    break;
                }
                case ToadMove.Dead:
                {
                    // She holds it in for as long as she can.
                    float u = dying / cfg.burstSeconds, swell = Mathf.Lerp(1f, cfg.burstSwell, u * u);
                    float tremble = u * u * 0.05f;
                    want = new Vector3(swell + tremble * Mathf.Sin(time * 51f), Mathf.Lerp(0.8f, swell, u) + tremble * Mathf.Sin(time * 47f), swell + tremble * Mathf.Sin(time * 57f));
                    tip = new Vector3(-20f * u, 0f, Mathf.Sin(time * 60f) * 5f * u);
                    full = 1f + 0.6f * u;
                    pose.startle = 1f;
                    pose.windup = u;
                    quick = 30f;
                    if ((puffIn -= dt) <= 0f)
                    {
                        puffIn = Mathf.Lerp(0.16f, 0.03f, u);
                        Vector3 leak = UnityEngine.Random.onUnitSphere;
                        leak.y = Mathf.Abs(leak.y);
                        run.Fx.SpawnShard(Middle + leak * sim.Radius, leak * 6f, 12f, 0.12f + 0.12f * UnityEngine.Random.value, 0.6f, gooColor);
                    }
                    break;
                }
            }
            float ease = 1f - Mathf.Exp(-quick * dt);
            squash = Vector3.Lerp(squash, want, ease);
            lean = Vector3.Lerp(lean, tip, ease);
            throat = Mathf.Lerp(throat, full, 1f - Mathf.Exp(-14f * dt));

            var model = cfg.family.model;
            float size = cfg.scale * model.scale, flash = 1f + 0.03f * pose.hit;
            var turn = Quaternion.LookRotation(sim.Facing, Vector3.up) * Quaternion.Euler(lean);
            var scale = squash * (size * flash);
            on.SetPositionAndRotation(sim.Position, turn);
            on.localScale = scale;
            rig.Clear();
            rig.Add(Matrix4x4.TRS(sim.Position, turn, scale) * Matrix4x4.TRS(model.offset / Mathf.Max(0.01f, model.scale), Quaternion.Euler(model.rotation), Vector3.one), pose);
            rig.Draw();

            float wide = Mathf.LerpUnclamped(cfg.throatSize.x, cfg.throatSize.y, throat);
            sac.localPosition = cfg.throatAt + new Vector3(0f, -0.12f * throat * cfg.throatSize.x, 0.22f * throat * cfg.throatSize.y);
            sac.localScale = new Vector3(wide, wide * 0.86f, wide * 0.9f);
            sacLook.sharedMaterial = sim.Open || (move == ToadMove.Dead && Mathf.Repeat(time * 9f, 1f) < 0.5f) ? lit : calm;

            bulk.transform.position = sim.Position + Vector3.up * (sim.Radius * 0.75f);
            bulk.enabled = move != ToadMove.Leaping && move != ToadMove.Dead && !SqueezeOut(dt);
        }

        // Whoever she lands on is squeezed out sideways. Until they're clear she isn't solid: a solid ball dropped on
        // someone pushes them down through the floor.
        bool SqueezeOut(float dt)
        {
            var body = run.Player != null ? run.Player.GetComponent<CharacterController>() : null;
            if (body == null || !body.enabled) return false;
            Vector3 off = run.Player.transform.position - sim.Position;
            if (Mathf.Abs(off.y) > sim.Radius * 1.7f) return false;
            off.y = 0f;
            float clear = bulk.radius + body.radius + body.skinWidth + 0.05f, far = off.magnitude;
            if (far >= clear) return false;
            Vector3 way = far > 0.05f ? off / far : sim.Facing;
            body.Move(way * Mathf.Min(clear - far, 16f * dt));
            return true;
        }

        Vector3 Mouth => on.TransformPoint(cfg.mouthAt);
        Vector3 Middle => sim.Position + Vector3.up * sim.Radius;

        float Floor(Vector3 p) => run.Horde.Ground != null ? run.Horde.Ground.Height(p) : 0f;

        void Dizzy(float time)
        {
            stars.gameObject.SetActive(true);
            stars.position = sim.Position + Vector3.up * (sim.Radius * 2.15f);
            for (int i = 0; i < stars.childCount; i++)
            {
                float a = time * 3.4f + i * Mathf.PI * 2f / Stars;
                var s = stars.GetChild(i);
                s.localPosition = new Vector3(Mathf.Cos(a), 0.18f * Mathf.Sin(a * 2f + i), Mathf.Sin(a)) * (sim.Radius * 0.75f);
                s.localRotation = Quaternion.Euler(45f + time * 200f, time * 260f + i * 40f, 45f);
                s.localScale = Vector3.one * 0.26f;
            }
        }

        void Rock(EggView e, float time)
        {
            bool gone = e.egg.hatched || e.egg.gone;
            if (e.gone != gone) { e.gone = gone; e.shell.gameObject.SetActive(!gone); }
            if (e.gone) return;
            // Quiet ones shift now and then. A called one can't sit still.
            float wild = e.egg.shaking ? 1f : 0f, own = e.yaw * 0.37f;
            float stir = Mathf.Max(0f, Mathf.Sin(time * 0.7f + own) - 0.93f) * 14f;
            float shake = Mathf.Sin(time * 31f + own) * (11f * wild + 3f * stir);
            e.shell.localRotation = Quaternion.Euler(Mathf.Cos(time * 27f + own) * 8f * wild, e.yaw, shake);
            e.shell.localPosition = Vector3.up * (0.06f + 0.1f * wild * Mathf.Abs(Mathf.Sin(time * 17f)));
        }

        static void Swing(BellView b)
        {
            float t = b.bell.struck, angle = 38f * Mathf.Exp(-0.9f * t) * Mathf.Sin(t * 5.2f);
            var idle = Quaternion.Euler(Mathf.Sin(Time.time * 0.9f) * 1.5f, 0f, 0f);
            b.hang.rotation = Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, b.bell.swing.sqrMagnitude > 0.1f ? b.bell.swing : Vector3.forward)) * b.hang.parent.rotation * idle;
        }

        /// <summary>Her crown, where it came to rest. All that's left of her in a world where she's dead.</summary>
        public static Transform LeaveCrown(ToadConfig cfg, MaterialFactory mats, Transform parent, Vector3 at)
        {
            var root = new GameObject("Her Crown").transform;
            root.SetParent(parent, false);
            var model = cfg.crown.Spawn(root, "Crown");
            if (model != null) model.transform.localPosition = Vector3.zero;
            mats.Convert(model);
            root.localScale = Vector3.one * (cfg.scale * cfg.family.model.scale);
            root.SetPositionAndRotation(at + Vector3.up * CrownRest, Quaternion.Euler(CrownLean));
            return root;
        }

        const float CrownRest = 0.62f;
        static readonly Vector3 CrownLean = new(64f, 40f, 12f);

        // Thrown up by the burst, it comes down, bounces and rolls onto its side.
        void DropCrown(float dt)
        {
            if (crown == null || crownRests) return;
            crownFall.y -= 17f * dt;
            crown.position += crownFall * dt;
            crown.Rotate(new Vector3(260f, 140f, 60f) * dt * Mathf.Min(1f, crownFall.magnitude * 0.12f), Space.World);
            float floor = Floor(crown.position) + CrownRest;
            if (crown.position.y > floor || crownFall.y > 0f) return;
            crown.position = new Vector3(crown.position.x, floor, crown.position.z);
            run.Fx.Spawn(crown.position, 0.3f, 1.8f, 0.2f, goldColor, 0.2f);
            crownFall = new Vector3(crownFall.x * 0.55f, -crownFall.y * 0.42f, crownFall.z * 0.55f);
            if (crownFall.y > 1.2f) return;
            crownRests = true;
        }
        Transform crown;
        Vector3 crownFall;
        bool crownRests;
        MaterialFactory materials;

        void Burst()
        {
            dying = -1f;
            on.gameObject.SetActive(false);
            crown = LeaveCrown(cfg, materials, transform, sim.Position);
            crown.position = on.TransformPoint(cfg.crown.offset);
            crownFall = new Vector3(2.4f, 13f, 1.6f);
            Vector3 middle = Middle;
            float r = sim.Radius;
            run.BurstOpen(middle, r);
            run.Rubble(sim.Position, r * 2f);
            for (int i = 0; i < 60; i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.3f;
                run.Fx.SpawnShard(middle + way * (r * 0.4f), way * (6f + 9f * UnityEngine.Random.value), 13f, 0.18f + 0.35f * UnityEngine.Random.value, 1.6f, i % 3 == 0 ? shellColor : i % 3 == 1 ? gooColor : goldColor);
            }
            burst?.Invoke();
        }
    }
}
