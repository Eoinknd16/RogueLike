using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws the Hollow Shepherd, her mounds, her puppets, and the beat that goes down the roots between them.</summary>
    public sealed class ShepherdView : MonoBehaviour
    {
        const int Links = 16;

        sealed class Doll
        {
            public Transform root, left, right, bead;
            public Transform[] links;
            public float raise, slump = 1f, lost;
            public Light glow;
        }

        ShepherdSim sim;
        ShepherdConfig cfg;
        RunController run;
        MaterialFactory mats;
        Action dead;
        Transform body, leftArm, rightArm, vine;
        readonly List<Transform> mounds = new(), sprouts = new();
        readonly List<Doll> dolls = new();
        Doll falseRoot;
        readonly List<Transform> thorns = new(), pools = new();
        float out01, dying = -1f, fxIn;
        bool wasNear = true;
        int petals, earth, slime, leaves;

        /// <param name="onDead">Called once she's come apart.</param>
        public static ShepherdView Build(ShepherdSim sim, RunController run, MaterialFactory mats, Transform parent, Action onDead)
        {
            var view = new GameObject(sim.Config.displayName).AddComponent<ShepherdView>();
            view.transform.SetParent(parent, false);
            view.Init(sim, run, mats, onDead);
            return view;
        }

        /// <summary>What's left in the glade once she's dead: the mounds, with flowers on.</summary>
        public static void LeaveMounds(ShepherdConfig cfg, MaterialFactory mats, Transform parent, IReadOnlyList<Vector3> at)
        {
            foreach (var p in at)
            {
                var root = new GameObject("Mound").transform;
                root.SetParent(parent, false);
                root.SetPositionAndRotation(p, Quaternion.Euler(0f, p.x * 31f % 360f, 0f));
                mats.Convert(cfg.moundModel.Spawn(root, "Model"));
                mats.Convert(cfg.sproutModel.Spawn(root, "Sprout"));
            }
        }

        Transform Model(in PrefabModel model, Transform parent, string what)
        {
            var root = new GameObject(what).transform;
            root.SetParent(parent, false);
            mats.Convert(model.Spawn(root, "Model"));
            return root;
        }

        float Floor(Vector3 p) => run.Horde.Ground != null ? run.Horde.Ground.Height(p) : 0f;

        void Init(ShepherdSim shepherd, RunController controller, MaterialFactory materials, Action onDead)
        {
            (sim, cfg, run, mats, dead) = (shepherd, shepherd.Config, controller, materials, onDead);
            petals = run.FxColor(cfg.seedColor);
            slime = run.FxColor(cfg.poisonColor);
            leaves = run.FxColor(new Color(0.4f, 0.8f, 0.35f));
            earth = run.SoftFx(new Color(0.42f, 0.3f, 0.22f, 0.8f));
            body = Model(cfg.bodyModel, transform, "Shepherd");
            leftArm = Model(cfg.armModel, body, "Left Arm");
            rightArm = Model(cfg.armModel, body, "Right Arm");
            leftArm.localPosition = new Vector3(-0.42f, 1.55f, 0f);
            rightArm.localPosition = new Vector3(0.42f, 1.55f, 0f);
            vine = Model(cfg.vineModel, transform, "Vine");
            foreach (var at in sim.Mounds)
            {
                var m = Model(cfg.moundModel, transform, "Mound");
                m.SetPositionAndRotation(at, Quaternion.Euler(0f, at.x * 31f % 360f, 0f));
                mounds.Add(m);
                sprouts.Add(Model(cfg.sproutModel, m, "Sprout"));
            }
            for (int i = 0; i < sim.Puppets.Count; i++)
            {
                var d = Root("Puppet");
                d.root = Model(cfg.puppetModel, transform, "Puppet");
                d.left = Model(cfg.puppetArmModel, d.root, "Left Arm");
                d.right = Model(cfg.puppetArmModel, d.root, "Right Arm");
                d.left.localPosition = new Vector3(-0.4f, 1.75f, 0f);
                d.right.localPosition = new Vector3(0.4f, 1.75f, 0f);
                dolls.Add(d);
            }
            falseRoot = Root("False Root");
            sim.Died += OnDied;
            sim.Began += OnBegan;
            sim.Slammed += OnSlam;
            sim.Threw += OnThrow;
            sim.Fell += OnFell;
            sim.Sprouted += OnSprout;
            sim.DecoyBurst += OnDecoy;
        }

        // A root along the ground, and the beat that goes down it.
        Doll Root(string what)
        {
            var d = new Doll { links = new Transform[Links] };
            for (int k = 0; k < Links; k++) d.links[k] = Model(cfg.vineModel, transform, what + " Root");
            d.bead = new GameObject(what + " Beat").transform;
            d.bead.SetParent(transform, false);
            var ball = mats.Primitive(PrimitiveType.Sphere, Color.magenta, d.bead, "Ball", keepCollider: false);
            ball.transform.localScale = Vector3.one * 0.5f;
            ball.GetComponent<Renderer>().sharedMaterial = mats.Glow(new Color(1f, 0.22f, 0.55f));
            d.glow = new GameObject("Glow").AddComponent<Light>();
            d.glow.transform.SetParent(d.bead, false);
            (d.glow.type, d.glow.color, d.glow.range, d.glow.intensity) = (LightType.Point, new Color(1f, 0.6f, 0.75f), 5f, 3f);
            return d;
        }

        void OnDestroy()
        {
            if (sim == null) return;
            sim.Died -= OnDied;
            sim.Began -= OnBegan;
            sim.Slammed -= OnSlam;
            sim.Threw -= OnThrow;
            sim.Fell -= OnFell;
            sim.Sprouted -= OnSprout;
            sim.DecoyBurst -= OnDecoy;
        }

        void OnDied()
        {
            dying = 0f;
            run.SlowTime(0.7f);
        }

        void OnBegan(ShepherdMove move)
        {
            if (move is ShepherdMove.Found or ShepherdMove.Burrowing or ShepherdMove.Climbing) Dirt(sim.Position, 16);
            if (move == ShepherdMove.Fallen) run.Rubble(sim.Position, 3f);
            if (move == ShepherdMove.Found) Spray(sim.Position + Vector3.up, 22, 6f, petals, 0.14f);
        }

        void OnSlam(ShepherdSim.Puppet p) => Spray(p.at + p.facing * 2.2f + Vector3.up * 0.2f, 10, 5f, leaves, 0.14f);
        void OnThrow(ShepherdSim.Puppet p) => Spray(p.at + p.facing * 0.8f + Vector3.up * 1.8f, 8, 3.5f, petals, 0.1f);

        void OnFell(ShepherdSim.Puppet p)
        {
            Spray(p.at + Vector3.up * 1.2f, 30, 6f, leaves, 0.2f);
            Dirt(p.at, 8);
        }

        void OnSprout(Vector3 at)
        {
            Dirt(at, 7);
            Spray(at + Vector3.up * 0.4f, 8, 5f, leaves, 0.12f);
        }

        void OnDecoy(Vector3 at)
        {
            Dirt(at, 14);
            Spray(at + Vector3.up, 16, 6f, petals, 0.14f);
        }

        void Dirt(Vector3 at, int many)
        {
            for (int i = 0; i < many; i++)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2f;
                run.Fx.SpawnShard(at + Vector3.up * 0.3f, new Vector3(Mathf.Cos(a) * 2.4f, 1.6f + 1.6f * UnityEngine.Random.value, Mathf.Sin(a) * 2.4f), 3f, 0.6f + 0.5f * UnityEngine.Random.value, 0.8f, earth);
            }
        }

        void Spray(Vector3 at, int many, float speed, int color, float size)
        {
            for (int i = 0; i < many; i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.2f;
                run.Fx.SpawnShard(at, way * (speed * (0.4f + 0.7f * UnityEngine.Random.value)), 12f, size * (0.6f + UnityEngine.Random.value), 0.9f, color);
            }
        }

        void LateUpdate()
        {
            if (sim == null) return;
            float dt = Time.deltaTime, t = Time.time;
            bool near = (sim.Mounds[0] - run.Player.transform.position).sqrMagnitude < 170f * 170f, over = sim.Move == ShepherdMove.Dead;
            // She pays wherever they are: a friend may have done it from the other side of the map.
            if (over && dying >= 0f && (dying += dt) > 1.6f)
            {
                dying = -1f;
                if (near)
                {
                    Vector3 at = body.position + Vector3.up;
                    run.BurstOpen(at, 1.6f);
                    Spray(at, 60, 9f, petals, 0.2f);
                    Spray(at, 40, 8f, leaves, 0.22f);
                }
                body.gameObject.SetActive(false);
                dead?.Invoke();
                dead = null;
            }
            if (near != wasNear) foreach (Transform child in transform) child.gameObject.SetActive(near);
            wasNear = near;
            if (!near) { body.gameObject.SetActive(false); vine.gameObject.SetActive(false); return; }
            Herself(dt, t, over);
            for (int i = 0; i < dolls.Count; i++) Pose(dolls[i], sim.Puppets[i], i, dt, t, over);
            // The one that isn't her goes to nobody in particular.
            bool lying = sim.Decoy >= 0 && sim.Move == ShepherdMove.Herding && sim.Puppets.Count > 0;
            Lay(falseRoot, lying ? sim.Mounds[sim.Decoy] : default, lying ? sim.Puppets[0].at : default, lying ? sim.Beat : -1f, lying);
            for (int i = 0; i < mounds.Count; i++)
            {
                // A breath lifts whichever one she's in, if they look for it.
                bool hers = sim.Move == ShepherdMove.Herding && (i == sim.Where || i == sim.Decoy);
                float breath = hers ? 0.07f * Mathf.Sin(t * 3.2f) : 0f, thump = hers && sim.Beat is >= 0f and < 0.18f ? 0.16f : 0f;
                mounds[i].localScale = Vector3.Lerp(mounds[i].localScale, new Vector3(1f - breath * 0.5f, 1f + breath + thump, 1f - breath * 0.5f), 1f - Mathf.Exp(-14f * dt));
                sprouts[i].localRotation = Quaternion.Euler(8f * Mathf.Sin(t * 1.4f + i), 0f, 8f * Mathf.Sin(t * 1.1f + i * 2f));
            }
            Extras(t);
        }

        void Herself(float dt, float t, bool over)
        {
            var move = sim.Move;
            bool shown = move is ShepherdMove.Waking or ShepherdMove.Found or ShepherdMove.Burrowing or ShepherdMove.Climbing or ShepherdMove.Swaying or ShepherdMove.Fallen || over && dying >= 0f;
            float want = move is ShepherdMove.Found or ShepherdMove.Climbing or ShepherdMove.Swaying or ShepherdMove.Fallen || over ? 1f : move == ShepherdMove.Waking ? Mathf.Sin(Mathf.Clamp01(sim.T) * Mathf.PI) : move == ShepherdMove.Burrowing ? 1f - Mathf.Clamp01(sim.T * 1.3f) : 0f;
            out01 = Mathf.MoveTowards(out01, want, dt * (move == ShepherdMove.Found ? 6f : 3.5f));
            if (body.gameObject.activeSelf != shown) body.gameObject.SetActive(shown);
            bool up = shown && sim.Up > 0.3f;
            if (vine.gameObject.activeSelf != up) vine.gameObject.SetActive(up);
            if (!shown) return;
            Vector3 at = sim.Position;
            bool flat = move is ShepherdMove.Found or ShepherdMove.Fallen || over;
            float sway = move == ShepherdMove.Swaying ? 1f : 0f, shake = over ? 7f * Mathf.Sin(t * 60f) * Mathf.Clamp01(dying) : 0f;
            Vector3 facing = sim.Facing.sqrMagnitude > 0.01f ? sim.Facing : Vector3.forward;
            Vector3 off = new Vector3(Mathf.Sin(t * 1.7f), 0f, Mathf.Cos(t * 1.3f)) * (0.5f * sway);
            body.SetPositionAndRotation(at + off + Vector3.up * (sim.Up - 2.2f * (1f - out01)), Quaternion.LookRotation(facing) * Quaternion.Euler(flat ? 26f + 6f * Mathf.Sin(t * 9f) : -6f, 0f, 7f * Mathf.Sin(t * 1.9f) * (1f - 0.5f * sway) + shake));
            body.localScale = Vector3.one * (1f + 0.09f * sim.HitFlash + (over ? 0.25f * Mathf.Clamp01(dying / 1.6f) : 0f));
            float droop = flat ? 1f : 0f, reach = move is ShepherdMove.Waking or ShepherdMove.Swaying ? 1f : 0f;
            leftArm.localRotation = Quaternion.Euler(-70f * reach + 20f * droop + 9f * Mathf.Sin(t * 4f), 0f, -22f - 34f * reach);
            rightArm.localRotation = Quaternion.Euler(-70f * reach + 20f * droop + 9f * Mathf.Sin(t * 4f + 1f), 0f, 22f + 34f * reach);
            if (up) Between(vine, at, body.position + Vector3.up * 0.4f, 2.4f);
            if (flat && !over && (fxIn -= dt) <= 0f)
            {
                fxIn = 0.12f;
                run.Fx.SpawnShard(body.position + Vector3.up * 1.6f + UnityEngine.Random.insideUnitSphere * 0.7f, Vector3.up * 1.2f, 2f, 0.1f, 0.8f, petals);
            }
        }

        void Pose(Doll d, ShepherdSim.Puppet p, int i, float dt, float t, bool over)
        {
            bool down = p.mood == ShepherdSim.Mood.Down || over;
            d.lost = Mathf.MoveTowards(d.lost, down ? 1f : 0f, dt * (over ? 1.2f : 3f));
            bool limp = p.mood == ShepherdSim.Mood.Limp;
            d.slump = Mathf.MoveTowards(d.slump, limp ? 1f : 0f, dt * 4f);
            d.raise = Mathf.Lerp(d.raise, p.mood == ShepherdSim.Mood.Rearing ? 1f : p.mood == ShepherdSim.Mood.Struck ? -0.7f : 0f, 1f - Mathf.Exp(-(p.mood == ShepherdSim.Mood.Struck ? 26f : 9f) * dt));
            Vector3 facing = p.facing.sqrMagnitude > 0.01f ? p.facing : Vector3.forward;
            // Held up by something else: they dangle, and jerk along.
            float jerk = p.mood == ShepherdSim.Mood.Walking ? Mathf.Abs(Mathf.Sin(t * 5.2f + i * 1.7f)) : 0f;
            d.root.SetPositionAndRotation(p.at + Vector3.up * (0.22f * jerk - 1.9f * d.lost - 0.25f * d.slump),
                Quaternion.LookRotation(facing) * Quaternion.Euler(-14f * d.raise + 24f * d.slump, 6f * Mathf.Sin(t * 2.1f + i), 9f * Mathf.Sin(t * 2.6f + i * 2f) * (1f - d.slump)));
            float hit = p.id >= 0 && run.Horde.IsAlive(p.id) ? run.Horde.HitFlash[p.id] : 0f;
            d.root.localScale = Vector3.one * (1f + 0.1f * hit);
            float lift = -150f * Mathf.Max(0f, d.raise) + 30f * Mathf.Min(0f, d.raise);
            d.left.localRotation = Quaternion.Euler(lift + 14f * Mathf.Sin(t * 3.1f + i), 0f, -14f + 10f * d.slump);
            d.right.localRotation = Quaternion.Euler(lift + 14f * Mathf.Sin(t * 3.1f + i + 1.4f), 0f, 14f - 10f * d.slump);
            bool tied = !down && sim.Move is ShepherdMove.Herding;
            Lay(d, tied ? sim.Mounds[sim.Where] : default, p.at, tied ? sim.Beat : -1f, tied);
        }

        // From one place on the ground to another, by way of a bit of a wander, with a beat this far along it.
        void Lay(Doll d, Vector3 from, Vector3 to, float beat, bool shown)
        {
            foreach (var l in d.links) if (l.gameObject.activeSelf != shown) l.gameObject.SetActive(shown);
            bool lit = shown && beat >= 0f;
            if (d.bead.gameObject.activeSelf != lit) d.bead.gameObject.SetActive(lit);
            if (!shown) return;
            Vector3 On(float k)
            {
                Vector3 p = Vector3.Lerp(from, to, k), side = Vector3.Cross(Vector3.up, to - from).normalized;
                p += side * (Mathf.Sin(k * Mathf.PI) * 1.1f * Mathf.Sin(k * 9f + from.x));
                p.y = Floor(p) + 0.08f;
                return p;
            }
            for (int k = 0; k < Links; k++)
            {
                // Fatter where the beat is.
                float mid = (k + 0.5f) / Links, fat = lit ? Mathf.Exp(-Mathf.Pow((mid - beat) * 9f, 2f)) : 0f;
                Between(d.links[k], On(k / (float)Links), On((k + 1f) / Links), 0.75f + 1.3f * fat);
            }
            if (!lit) return;
            d.bead.position = On(beat) + Vector3.up * 0.25f;
            d.bead.localScale = Vector3.one * (0.8f + 0.5f * Mathf.Sin(beat * Mathf.PI));
        }

        // The vine's model is a metre long, up its own Y.
        static void Between(Transform piece, Vector3 a, Vector3 b, float thick)
        {
            Vector3 way = b - a;
            float far = way.magnitude;
            if (far < 1e-3f) return;
            piece.SetPositionAndRotation(a, Quaternion.FromToRotation(Vector3.up, way / far));
            piece.localScale = new Vector3(thick, far * 1.06f, thick);
        }

        void Extras(float t)
        {
            while (thorns.Count < sim.Thornbushes.Count) thorns.Add(Model(cfg.thornModel, transform, "Thorns"));
            for (int i = 0; i < thorns.Count; i++)
            {
                var b = i < sim.Thornbushes.Count ? sim.Thornbushes[i] : null;
                bool shown = b is { up: true };
                if (thorns[i].gameObject.activeSelf != shown) thorns[i].gameObject.SetActive(shown);
                if (!shown) continue;
                float since = b.time - cfg.thornWarns, k = Mathf.Clamp01(since / 0.1f) * (1f - Mathf.Clamp01((since - 0.9f) / 0.5f));
                thorns[i].SetPositionAndRotation(b.at + Vector3.down * (1.4f * (1f - k)), Quaternion.Euler(0f, b.at.x * 57f % 360f, 0f));
                thorns[i].localScale = Vector3.one * (cfg.thornRadius * 0.55f);
            }
            while (pools.Count < sim.Pools.Count)
            {
                var go = mats.Primitive(PrimitiveType.Cylinder, Color.green, transform, "Poison", keepCollider: false);
                var look = go.GetComponent<Renderer>();
                (look.sharedMaterial, look.shadowCastingMode) = (mats.GetTransparent(new Color(cfg.poisonColor.r, cfg.poisonColor.g, cfg.poisonColor.b, 0.5f)), UnityEngine.Rendering.ShadowCastingMode.Off);
                pools.Add(go.transform);
            }
            for (int i = 0; i < pools.Count; i++)
            {
                var p = i < sim.Pools.Count ? sim.Pools[i] : null;
                if (pools[i].gameObject.activeSelf != (p != null)) pools[i].gameObject.SetActive(p != null);
                if (p == null) continue;
                float size = cfg.poisonBurst * 2f * Mathf.Clamp01(p.left / 0.7f) * Mathf.Clamp01((cfg.poisonLasts - p.left) / 0.2f + 0.2f);
                Vector3 n = Vector3.Cross(new Vector3(0f, Floor(p.at + Vector3.forward) - Floor(p.at + Vector3.back), 2f), new Vector3(2f, Floor(p.at + Vector3.right) - Floor(p.at + Vector3.left), 0f)).normalized;
                pools[i].SetPositionAndRotation(p.at + Vector3.up * 0.06f, Quaternion.FromToRotation(Vector3.up, n));
                pools[i].localScale = new Vector3(size * (1f + 0.03f * Mathf.Sin(t * 4f + i)), 0.02f, size);
                if (UnityEngine.Random.value < Time.deltaTime * 5f) run.Fx.SpawnShard(p.at + UnityEngine.Random.insideUnitSphere * cfg.poisonBurst * 0.6f + Vector3.up * 0.2f, Vector3.up, 0f, 0.09f, 0.7f, slime);
            }
        }
    }
}
