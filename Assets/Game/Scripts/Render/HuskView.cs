using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The husk: the hero's own model walking badly, with Pip where its head was, still wearing what was sewn on.
    /// Posed from its bones, since the player's animator needs a player.
    /// </summary>
    public sealed class HuskView : MonoBehaviour
    {
        struct Bone
        {
            public Transform t;
            public Quaternion rest;   // against the body's own space
        }

        HuskSim sim;
        HuskConfig cfg;
        RunController run;
        TongueRenderer tongue;
        Transform model, pip, jaw;
        Quaternion jawRest;
        Bone torso, thighL, thighR, shinL, shinR, armL, armR, foreL, foreR;
        Vector3 pipRest;
        CharacterAnimConfig names;
        float phase, gape, lurch, kneel, roll, recoil, stagger, dripIn;
        System.Action gone;

        /// <param name="hero">The body's model.</param>
        /// <param name="gun">The gun he took.</param>
        /// <param name="onGone">Called when he's beaten, after the mess.</param>
        public static HuskView Build(HuskSim sim, RunController run, MaterialFactory mats, in PrefabModel hero, GunConfig gun, CampaignConfig campaign, Transform parent, System.Action onGone)
        {
            var view = new GameObject("Husk").AddComponent<HuskView>();
            view.transform.SetParent(parent, false);
            view.Init(sim, run, mats, hero, gun, campaign, onGone);
            return view;
        }

        void Init(HuskSim husk, RunController controller, MaterialFactory mats, in PrefabModel hero, GunConfig gun, CampaignConfig campaign, System.Action onGone)
        {
            sim = husk;
            cfg = husk.Config;
            run = controller;
            gone = onGone;
            transform.SetPositionAndRotation(sim.Position, Quaternion.identity);
            var body = hero.Spawn(transform, "Body");
            if (body == null) return;
            mats.Convert(body);
            model = body.transform;
            foreach (var a in body.GetComponentsInChildren<Animator>()) a.enabled = false;

            // What was sewn onto the body is still on it.
            var worn = WornParts.On(body, hero, mats, run.Config.gore, run.Config.gun.pipBody);
            var parts = new List<(GraftConfig, int)>();
            var shown = new HashSet<string>(gun.baseModules);
            shown.UnionWith(gun.chassisModules);
            foreach (var f in sim.Build.fitted)
            {
                var graft = campaign.Graft(f.graftId);
                if (graft == null) continue;
                if (graft.mutation == null) { parts.Add((graft, f.rank)); continue; }
                foreach (var p in graft.mutation.parts)
                    if (!string.IsNullOrEmpty(p.bodyModule) && f.rank >= p.level && (p.lastLevel == 0 || f.rank <= p.lastLevel)) shown.Add(p.bodyModule);
            }
            worn?.Show(parts);

            names = run.Config.player.animation;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) bones.TryAdd(t.name, t);
            Bone Find(string bone) => bones.TryGetValue(bone, out var t) ? new Bone { t = t, rest = Quaternion.Inverse(transform.rotation) * t.rotation } : default;
            torso = Find(names.body);
            thighL = Find(names.thighL); thighR = Find(names.thighR);
            shinL = Find(names.shinL); shinR = Find(names.shinR);
            armL = Find(names.gripUpperArm); armR = Find(names.supportUpperArm);
            foreL = Find(names.gripForearm); foreR = Find(names.supportForearm);

            // Off with the head, on with Pip.
            Vector3 neck = transform.position + Vector3.up * 1.25f;
            if (bones.TryGetValue(names.head, out var head))
            {
                neck = head.position;
                head.localScale = Vector3.one * 0.001f;
            }
            pip = new GameObject("Pip").transform;
            pip.SetParent(torso.t != null ? torso.t : transform, false);
            pip.position = neck;
            pip.rotation = transform.rotation;
            var gunModel = GunController.SpawnParts(gun, pip, mats, shown.Contains);
            // The same size whatever the bone it hangs from is scaled by.
            Vector3 lossy = pip.parent.lossyScale;
            pip.localScale = new Vector3(cfg.pipScale / Mathf.Max(1e-4f, lossy.x), cfg.pipScale / Mathf.Max(1e-4f, lossy.y), cfg.pipScale / Mathf.Max(1e-4f, lossy.z));
            if (gunModel != null)
            {
                if (campaign.Frame(sim.Build.frame) is { } frame)
                {
                    GunController.Paint(gunModel, gun, frame, mats, new Dictionary<Renderer, Material[]>());
                    var hand = new GameObject("Frame").transform;
                    hand.SetParent(pip, false);
                    foreach (var t in gunModel.GetComponentsInChildren<Transform>(true)) if (t.name == "Socket_Grip") { hand.position = t.position; break; }
                    GunController.Bolt(frame, hand, mats, null);
                }
                // A gun's origin is where it's held, so its grip goes down the neck.
                pip.position = neck + transform.rotation * cfg.pipAt;
                Stump(neck, mats);
                foreach (var t in gunModel.GetComponentsInChildren<Transform>(true))
                    if (!string.IsNullOrEmpty(gun.jawLowerBone) && t.name == gun.jawLowerBone) { jaw = t; jawRest = t.localRotation; }
            }
            pipRest = pip.localPosition;

            var tc = run.Config.tongue;
            tongue = new TongueRenderer(tc.tongueWidth * 1.4f, tc.tongueColor, tc.tongueShine, mats, 1);
            sim.Shot += OnShot;
            sim.Died += OnDied;
            Mouthed();
        }

        // Raw meat where the head was, packed in round the grip.
        void Stump(Vector3 neck, MaterialFactory mats)
        {
            if (run.Config.gore == null) return;
            var hold = torso.t != null ? torso.t : transform;
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                var lump = new GameObject("Stump").AddComponent<MeshFilter>();
                lump.sharedMesh = GoreRenderer.Lump;
                lump.gameObject.AddComponent<MeshRenderer>().sharedMaterial = GoreRenderer.Wet(mats, i % 2 == 0 ? run.Config.gore.meat : run.Config.gore.blood, 0.8f);
                lump.transform.position = neck + transform.rotation * (i == 6 ? new Vector3(0f, 0.02f, 0.02f) : new Vector3(Mathf.Cos(a) * 0.1f, 0.03f * Mathf.Sin(i * 2.3f), Mathf.Sin(a) * 0.1f + 0.02f));
                lump.transform.rotation = Quaternion.Euler(i * 71f, i * 133f, i * 37f);
                lump.transform.localScale = Vector3.one * (i == 6 ? 0.3f : 0.17f);
                lump.transform.SetParent(hold, true);
            }
        }

        void OnDestroy()
        {
            tongue?.Dispose();
            if (sim == null) return;
            sim.Shot -= OnShot;
            sim.Died -= OnDied;
        }

        void OnShot() => recoil = 1f;

        void OnDied()
        {
            Vector3 chest = sim.Position + Vector3.up * 0.9f;
            run.BurstOpen(chest, 0.9f);
            run.SlowTime(0.35f);
            if (model != null) model.gameObject.SetActive(false);
            gone?.Invoke();
        }

        void Mouthed() => sim.Mouth = pip != null ? pip.position + transform.forward * 0.55f + Vector3.up * 0.18f : transform.position + Vector3.up * 1.5f;

        void LateUpdate()
        {
            if (sim == null || model == null || sim.Move == HuskMove.Gone) return;
            float dt = Time.deltaTime, time = Time.time;
            float speed = new Vector2(sim.Velocity.x, sim.Velocity.z).magnitude;
            var facing = Quaternion.LookRotation(sim.Facing, Vector3.up);
            transform.SetPositionAndRotation(sim.Position, facing);

            // He walks like someone who has only watched it done: one leg drags, and the body falls after it.
            phase += dt * Mathf.Lerp(1.6f, 7.5f, Mathf.Clamp01(speed / cfg.fightSpeed)) * Mathf.Clamp01(speed * 2f + 0.05f);
            float stride = Mathf.Clamp01(speed / 1.2f), step = Mathf.Sin(phase);
            float want = sim.Move switch { HuskMove.Kneeling => 1f, _ => 0f };
            // Getting up for the first time: on his face, then his knees, then his feet, none of it smoothly.
            bool rising = sim.Move == HuskMove.Rising;
            float t = sim.T, lying = rising ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.5f, t)) : 0f;
            float jerk = rising ? Mathf.Sin(time * 37f) * Mathf.Exp(-14f * Mathf.Repeat(t * 5f, 1f)) : 0f;
            if (rising) want = Mathf.InverseLerp(0.2f, 0.42f, t) * (1f - Mathf.InverseLerp(0.6f, 0.82f, t));
            kneel = Mathf.Lerp(kneel, want, 1f - Mathf.Exp(-8f * dt));
            recoil = Mathf.Max(0f, recoil - dt * 6f);
            stagger = Mathf.Max(stagger - dt * 3f, sim.HitFlash);
            roll = sim.Move == HuskMove.Rolling ? sim.T : 0f;

            float open = sim.Move switch
            {
                HuskMove.Screaming => 1f,
                HuskMove.Aiming => sim.T,
                HuskMove.Firing => 0.55f + 0.45f * recoil,
                HuskMove.Rearing => sim.T,
                HuskMove.Reaching => 0.9f,
                HuskMove.Kneeling => 0.25f + 0.2f * Mathf.Sin(time * 9f),
                HuskMove.Rising => t > 0.8f ? 1f : 0.35f + 0.3f * Mathf.Sin(time * 13f),
                _ => 0.12f + 0.08f * Mathf.Sin(time * 1.7f),
            };
            gape = Mathf.Lerp(gape, open, 1f - Mathf.Exp(-16f * dt));
            lurch = Mathf.Lerp(lurch, sim.Move == HuskMove.Rearing ? (sim.T < 0.7f ? -22f : 34f) : sim.Move == HuskMove.Screaming ? -20f : 0f, 1f - Mathf.Exp(-14f * dt));

            // The whole body: a roll tucks it over, kneeling drops it.
            var spin = Quaternion.Euler(roll * 360f, 0f, 0f);
            var toRoll = roll > 0f ? Quaternion.FromToRotation(sim.Facing, Flat(sim.Velocity, sim.Facing)) : Quaternion.identity;
            Vector3 hub = Vector3.up * 0.7f;
            var whole = toRoll * facing * spin * Quaternion.Inverse(facing);
            transform.rotation = whole * facing;
            transform.position = sim.Position + hub - whole * hub + Vector3.down * (0.42f * kneel) + Vector3.up * (0.05f * stride * Mathf.Abs(step));

            if (rising)
            {
                // About the feet, as thick as he is off the ground.
                var tip = Quaternion.AngleAxis(names.fallTilt * lying - 16f * Mathf.Sin(Mathf.InverseLerp(0.5f, 0.95f, t) * Mathf.PI) + 5f * jerk, transform.right);
                transform.SetPositionAndRotation(sim.Position + tip * (transform.position - sim.Position) + Vector3.up * (names.fallRaise * lying), tip * transform.rotation);
            }

            float sway = Mathf.Sin(time * 1.3f) * 4f * (1f - stride);
            Turn(torso, 8f + lurch + 22f * kneel + 6f * stride + stagger * -14f, step * 5f * stride, sway + step * 9f * stride);
            float drag = 0.62f;   // the left leg does less of the work
            Turn(thighL, -26f * stride * step * drag - 74f * kneel - 60f * Tuck(roll), 0f, 0f);
            Turn(thighR, 34f * stride * step - 20f * kneel - 60f * Tuck(roll), 0f, 0f);
            Turn(shinL, -26f * stride * step * drag + 20f * stride * drag + 24f * kneel + 40f * Tuck(roll), 0f, 0f);
            Turn(shinR, 34f * stride * step + 34f * stride * Mathf.Max(0f, step) + 70f * kneel + 40f * Tuck(roll), 0f, 0f);
            float grab = sim.Fighting ? 1f : 0.45f, flail = Mathf.Sin(time * 5.2f) * 7f;
            float raise = sim.Move == HuskMove.Kneeling ? 0.1f : sim.Move == HuskMove.Screaming ? 1.5f : rising ? Mathf.Lerp(2.4f, t > 0.8f ? 1.5f : 0.5f, 1f - lying) + 0.3f * jerk : grab;
            Turn(armL, -cfg.armsOut * raise + flail + step * 16f * stride, 0f, -6f);
            Turn(armR, -cfg.armsOut * raise * 0.86f - flail - step * 16f * stride, 0f, 6f);
            Turn(foreL, -cfg.armsOut * raise - 24f + flail * 1.4f, 0f, 0f);
            Turn(foreR, -cfg.armsOut * raise * 0.86f - 14f - flail * 1.4f, 0f, 0f);

            // Pip rides on top, looking where he's going to shoot, and never quite sitting straight.
            if (pip != null)
            {
                float wobble = Mathf.Sin(time * 2.3f) * 5f;
                pip.rotation = transform.rotation * Quaternion.Euler(cfg.pipTurn) * Quaternion.Euler(-14f * recoil - 10f * gape + 26f * kneel, wobble, wobble * 1.4f + step * 6f * stride);
                // He's looking where he's going even when what he's on is face down.
                if (rising) pip.rotation = Quaternion.AngleAxis(-names.fallTilt * 0.8f * lying, transform.right) * pip.rotation * Quaternion.Euler(0f, 26f * Mathf.Sin(time * 5f) * (1f - lying), 9f * jerk);
                pip.localPosition = pipRest;
                if (jaw != null) jaw.localRotation = jawRest * Quaternion.Euler(Opening * gape, 0f, 0f);
            }
            Mouthed();

            tongue.Clear();
            if (sim.Move == HuskMove.Reaching && sim.MoveTime > cfg.pullWindup) { tongue.Add(sim.Mouth, sim.TongueTip, time); tongue.Draw(); }

            if (GameSettings.Gore && (dripIn -= dt) <= 0f)
            {
                dripIn = Random.Range(0.35f, 0.9f) * (sim.Health01 < 0.5f ? 0.5f : 1f);
                run.Drip(transform.position + Vector3.up * 1.15f, 2);
            }
        }

        // The lower jaw drops about this far, degrees.
        float Opening => run.Config.gun.jawOpenDegrees != 0f ? run.Config.gun.jawOpenDegrees : 30f;

        static float Tuck(float t) => t > 0f ? Mathf.Sin(t * Mathf.PI) : 0f;

        static Vector3 Flat(Vector3 v, Vector3 otherwise)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.01f ? v.normalized : otherwise;
        }

        // Turns a bone from how it rests, about the body's own axes. Parents first.
        void Turn(in Bone b, float pitch, float yaw, float tip)
        {
            if (b.t != null) b.t.rotation = transform.rotation * Quaternion.Euler(pitch, yaw, tip) * b.rest;
        }
    }

    /// <summary>Draws the shots fired at the player: bright, outlined in dark, with a tail, and never to be mistaken for the player's own.</summary>
    public sealed class HostileShotRenderer
    {
        readonly HostileShots shots;
        readonly MaterialFactory mats;
        readonly Dictionary<Color, InstancedBatch> cores = new();
        readonly InstancedBatch rims;

        public HostileShotRenderer(HostileShots hostile, MaterialFactory materials)
        {
            shots = hostile;
            mats = materials;
            rims = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), MaterialFactory.Vital(mats.Shiny(new Color(0.16f, 0.02f, 0.08f), 0f, 0.05f)), HostileShots.Most, castShadows: false);
        }

        public void Render(float time)
        {
            if (shots.Live.Count == 0) return;
            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            foreach (var b in cores.Values) b.Clear();
            rims.Clear();
            for (int i = 0; i < shots.Live.Count; i++)
            {
                var s = shots.Live[i];
                if (s.thing > 0) continue;   // whoever threw it draws it
                if (!cores.TryGetValue(s.color, out var batch))
                    cores[s.color] = batch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Glow(s.color), HostileShots.Most * 3, castShadows: false);
                float d = s.radius * 2f, speed = s.velocity.magnitude, beat = 1f + 0.12f * Mathf.Sin(time * 30f + i);
                var way = speed > 0.1f ? Quaternion.LookRotation(s.velocity / speed) : Quaternion.identity;
                float stretch = s.gravity > 0f ? 1f : 1f + speed * 0.055f;
                batch.Add(Matrix4x4.TRS(s.position, way, new Vector3(d * beat, d * beat, d * stretch)));
                // Just behind it as the camera sees it, and a bit bigger: an outline, from every side.
                Vector3 behind = (s.position - eye).normalized * (d * 0.62f);
                rims.Add(Matrix4x4.TRS(s.position + behind, way, new Vector3(d * 1.34f, d * 1.34f, d * (stretch + 0.34f))));
                if (speed < 0.1f) continue;
                Vector3 back = -s.velocity / speed * d;
                batch.Add(Matrix4x4.TRS(s.position + back * (0.5f * stretch + 0.3f), way, new Vector3(d * 0.62f, d * 0.62f, d * 0.7f)));
                batch.Add(Matrix4x4.TRS(s.position + back * (0.5f * stretch + 0.95f), way, Vector3.one * (d * 0.36f)));
            }
            rims.Draw();
            foreach (var b in cores.Values) b.Draw();
        }
    }
}
