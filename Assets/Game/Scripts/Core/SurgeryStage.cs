using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Roguelike
{
    /// <summary>What the operating room wants heard.</summary>
    public enum SurgeryCue { Pick, Slam, Staple, Stretch, Rip, Scream, Whimper, Refuse }

    /// <summary>
    /// The operating room behind the surgery screen: Pip clamped to a bench under a lamp, or the scavenger
    /// standing beside it. Parts are carried in by hand, slammed in and stapled, and torn out by pulling until
    /// they give. It only shows things: the menu decides what's allowed, and makes the change through
    /// <see cref="Fit"/> and <see cref="Remove"/> at the moment the blow lands. Runs on real time, since the
    /// game is frozen behind it. This file holds the room and the hands; SurgeryStage.Parts makes the objects.
    /// </summary>
    public sealed partial class SurgeryStage : MonoBehaviour
    {
        public enum Patient { Gun, Body }

        /// <summary>Why a part can't go on, or null when it can.</summary>
        public Func<GraftConfig, string> Refusal;
        /// <summary>The rank a part would go on at.</summary>
        public Func<GraftConfig, int> RankFor;
        /// <summary>Makes the change for real.</summary>
        public Action<GraftConfig> Fit;
        public Action<GraftConfig> Remove;
        /// <summary>The first operation: Pip himself has just been forced into the chassis.</summary>
        public Action Joined;
        /// <summary>Something to tell the player.</summary>
        public Action<string> Told;
        public static event Action<SurgeryCue> Sounded;

        SurgeryConfig cfg;
        CampaignConfig campaign;
        RunController run;
        MaterialFactory mats;
        GoreSim gore;
        GoreRenderer goreRenderer;
        GunController pip;
        Transform turntable, gunRoot, hero, lamp;
        readonly Dictionary<string, Transform> heroBones = new();

        Loose held, loosePip;

        // Going on: drawn back, slammed in, then stapled.
        Loose incoming;
        Vector3 incomingFrom;
        GraftConfig stapling;
        float operationT;
        int staplesIn;
        float joinedIn = -1f;
        // Moving house: Pip has been torn out of one gun and is about to go into the next.
        float rehouseIn = -1f;

        // Coming off.
        GraftConfig pulled;
        Loose pulledCopy;
        Transform[] strands;
        Vector3[] strandFrom, strandTo;
        Vector3 pullPoint, pull, autoDirection;
        float pullSound, autoPull = -1f;
        bool pullByHand;
        // Waiting for the old part on the same mount to come off, then for a breath.
        GraftConfig next;
        float nextIn = -1f;

        float yaw, tip, shake, heroPain, whimperIn;
        bool joining;
        Vector2 cursor;

        // What the room changed about the world's light, to put back.
        AmbientMode oldMode;
        Color oldSky, oldEquator, oldGround;
        bool oldFog;
        Light sun;

        public Patient Mode { get; private set; }
        public bool Shown => gameObject.activeSelf;
        /// <summary>Mid-operation: nothing else can start.</summary>
        public bool Busy => incoming != null || stapling != null || autoPull >= 0f || next != null || joinedIn > 0f || rehouseIn > 0f;
        /// <summary>Something is in the player's hand, or being pulled by it.</summary>
        public bool Holding => held != null || pulled != null;
        public GraftConfig Held => held?.graft;

        // ---------- building ----------

        public static SurgeryStage Build(CampaignConfig campaignConfig, RunController runController, MaterialFactory materials, HeroDef heroDef, Transform parent)
        {
            var stage = new GameObject("Operating Room").AddComponent<SurgeryStage>();
            stage.transform.SetParent(parent, false);
            stage.cfg = campaignConfig.surgery;
            stage.campaign = campaignConfig;
            stage.run = runController;
            stage.mats = materials;
            stage.transform.position = stage.cfg.roomAt;
            stage.Furnish(heroDef);
            stage.gameObject.SetActive(false);
            return stage;
        }

        void Furnish(HeroDef heroDef)
        {
            foreach (var part in cfg.room)
            {
                var go = Shape(part, transform);
                if (part.name == cfg.clampPost) clampPost = go.transform;
                if (part.name == cfg.clampArm) clampArm = go.transform;
            }
            for (int i = 0; i < cfg.driedStains.Count; i++) Dried(cfg.driedStains[i], i);
            lamp = Lamp("Lamp", cfg.lampAt, cfg.lampColor, cfg.lampIntensity, true);
            Lamp("Fill", cfg.fillAt, cfg.fillColor, cfg.fillIntensity, false);

            if (run.Config.gore != null)
            {
                gore = new GoreSim(run.Config.gore, Surface) { StainRoom = StainRoom };
                goreRenderer = new GoreRenderer(gore, mats);
            }

            // Its own copy of the living gun, on a turntable instead of in a hand.
            turntable = new GameObject("Turntable").transform;
            turntable.SetParent(transform, false);
            turntable.localPosition = cfg.gunAt;
            gunRoot = new GameObject("Gun Scale").transform;
            gunRoot.SetParent(transform, false);
            pip = new GameObject("Patient").AddComponent<GunController>();
            pip.transform.SetParent(gunRoot, false);
            pip.Init(run.GunInUse, run.Horde, run.Sim.Gun, turntable, mats);
            // It turns about the middle of the body, not the grip.
            seat = new GameObject("Seat").transform;
            seat.SetParent(turntable, false);
            Seat();
            pip.PosedAt = seat;
            pip.TongueFloor = transform.position.y + cfg.benchTop;

            hero = new GameObject("Scavenger").transform;
            hero.SetParent(transform, false);
            hero.localPosition = cfg.heroAt;
            var pc = campaign.player != null ? campaign.player : run.Config.player;
            heroModel = heroDef != null && heroDef.model.IsSet ? heroDef.model : pc.model;
            var model = heroModel.Spawn(hero, "Hero Model");
            mats.Convert(model);
            if (model == null) return;
            worn = WornParts.On(model, heroModel, mats, run.Config.gore, run.Config.gun.pipBody, staples: false);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) heroBones.TryAdd(t.name, t);
            if (pc.animatorController == null) return;
            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = pc.animatorController;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.enabled = true;
        }

        Transform seat;
        PrefabModel heroModel;
        WornParts worn;
        Transform clampPost, clampArm;
        /// <summary>How much bigger than life the gun is. A long one is held back so it fits the bench.</summary>
        float GunScale { get; set; } = 1f;

        void Seat()
        {
            float length = pip.Length;
            GunScale = length > 0.01f ? Mathf.Min(cfg.gunScale, cfg.longestGun / length) : cfg.gunScale;
            gunRoot.localScale = Vector3.one * GunScale;
            seat.localPosition = -pip.BodyCenter * GunScale;
            // The clamp comes up to meet whatever is on it.
            if (clampPost == null || clampArm == null) return;
            float under = pip.Reach(new Vector3(pip.BodyCenter.x, pip.BodyCenter.y - 1f, pip.BodyCenter.z), Vector3.up) - 1f;
            if (float.IsInfinity(under)) under = -pip.BodyExtents.y;
            float top = cfg.gunAt.y + under * GunScale, half = clampArm.localScale.y * 0.5f;
            clampArm.localPosition = new Vector3(clampArm.localPosition.x, top - half, clampArm.localPosition.z);
            float tall = Mathf.Max(0.02f, top - half - cfg.benchTop);
            clampPost.localPosition = new Vector3(clampPost.localPosition.x, cfg.benchTop + tall * 0.5f, clampPost.localPosition.z);
            clampPost.localScale = new Vector3(clampPost.localScale.x, tall * 0.5f, clampPost.localScale.z);
        }

        // The gun on the bench follows the one in the build.
        void MatchGun()
        {
            pip.Use(run.GunInUse);
            pip.Dress(run.FrameInUse);
            Seat();
        }

        Transform Lamp(string lampName, Vector3 at, Color color, float intensity, bool shadows)
        {
            var light = new GameObject(lampName).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = at;
            light.transform.localRotation = Quaternion.LookRotation(cfg.gunAt - at);
            light.type = LightType.Spot;
            light.spotAngle = 110f;
            light.innerSpotAngle = 60f;
            light.color = color;
            light.intensity = intensity;
            light.range = cfg.lampRange;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return light.transform;
        }

        // How far blood can spread from here before it would hang over the edge of the bench.
        float StainRoom(Vector3 at)
        {
            Vector3 local = at - transform.position;
            return local.y < cfg.benchTop - 0.15f ? float.PositiveInfinity : Mathf.Min(cfg.benchHalf.x - Mathf.Abs(local.x), cfg.benchHalf.y - Mathf.Abs(local.z));
        }

        // The bench, or the floor beside it.
        bool Surface(Vector3 at, out Vector3 point, out Vector3 normal)
        {
            normal = Vector3.up;
            Vector3 local = at - transform.position;
            bool bench = Mode == Patient.Gun && Mathf.Abs(local.x) < cfg.benchHalf.x && Mathf.Abs(local.z) < cfg.benchHalf.y && local.y > cfg.benchTop - 0.15f;
            point = new Vector3(at.x, transform.position.y + (bench ? cfg.benchTop : 0f), at.z);
            return true;
        }

        // ---------- opening and closing ----------

        /// <param name="join">The first operation: an empty chassis, and Pip loose on the bench.</param>
        public void Open(bool join)
        {
            gameObject.SetActive(true);
            joining = join;
            Mode = Patient.Gun;
            yaw = tip = shake = heroPain = 0f; yawWanted = null;
            whimperIn = 1.5f;
            joinedIn = nextIn = autoPull = rehouseIn = -1f;
            gore?.Clear();

            oldMode = RenderSettings.ambientMode;
            (oldSky, oldEquator, oldGround) = (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);
            oldFog = RenderSettings.fog;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = cfg.ambient;
            RenderSettings.fog = false;
            sun = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional && l.enabled) { sun = l; l.enabled = false; break; }

            MatchGun();
            pip.SetAssembly(join ? GunController.Assembly.Chassis : GunController.Assembly.Complete);
            pip.ApplyMutations(run.Mutations, settled: true);
            MarkFitted();
            if (!join) return;
            loosePip = MakePip();
            loosePip.root.position = PipSits;
        }

        Vector3 PipSits => transform.position + new Vector3(-0.62f, cfg.benchTop + 0.17f, -0.2f);

        /// <summary>Clears the bench and gives the world its light back.</summary>
        public void Close()
        {
            if (!Shown) return;
            Discard(ref held);
            Discard(ref incoming);
            Discard(ref loosePip);
            Discard(ref pulledCopy);
            ClearPull();
            stapling = next = null;
            foreach (var d in dropped) if (d.root != null) Destroy(d.root.gameObject);
            dropped.Clear();
            foreach (var w in wounds) if (w.at != null) Destroy(w.at.gameObject);
            wounds.Clear();
            ClearMarks();
            RenderSettings.ambientMode = oldMode;
            (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (oldSky, oldEquator, oldGround);
            RenderSettings.fog = oldFog;
            if (sun != null) sun.enabled = true;
            gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            foreach (var rt in icons.Values) if (rt != null) { rt.Release(); Destroy(rt); }
        }

        /// <summary>Changes who is being operated on.</summary>
        public void Show(Patient patient)
        {
            if (Busy || Holding || joining) return;
            Mode = patient;
            yaw = tip = 0f; yawWanted = null;
        }

        void Discard(ref Loose loose)
        {
            if (loose != null && loose.root != null) Destroy(loose.root.gameObject);
            loose = null;
        }

        /// <summary>Shows whatever the build is now, e.g. after an undo or a new frame.</summary>
        public void Refresh()
        {
            MatchGun();
            pip.ApplyMutations(run.Mutations);
            MarkFitted();
        }

        // ---------- the hands ----------

        /// <summary>Picks a part off its card.</summary>
        public void PickUp(GraftConfig graft)
        {
            if (Busy || Holding || joining) return;
            held = MakePart(graft, Mathf.Max(1, RankFor(graft)));
            held.root.position = transform.position + (Mode == Patient.Gun ? cfg.cameraAt : cfg.heroCameraAt) + new Vector3(-0.6f, 0f, 1.2f);
            Sounded?.Invoke(SurgeryCue.Pick);
        }

        /// <summary>The mouse went down over the room. True when it took hold of something.</summary>
        public bool Grab(Camera cam, Vector2 screen)
        {
            if (Busy || Holding) return false;
            if (loosePip != null && Near(cam, loosePip.root.position, screen, 0.3f))
            {
                held = loosePip;
                loosePip = null;
                Sounded?.Invoke(SurgeryCue.Whimper);
                return true;
            }
            var graft = Under(cam, screen);
            if (graft == null) return false;
            StartPull(graft, byHand: true);
            return true;
        }

        /// <summary>The fitted part under the cursor, or null.</summary>
        public GraftConfig Under(Camera cam, Vector2 screen)
        {
            GraftConfig best = null;
            float bestDistance = float.MaxValue;
            foreach (var graft in Fitted())
            {
                if (IsWeapon(graft) != (Mode == Patient.Gun)) continue;
                Vector3 at = SitePoint(graft, Vector3.zero);
                if (!Near(cam, at, screen, IsWeapon(graft) ? 0.12f * GunScale : 0.17f)) continue;
                float d = ((Vector2)cam.WorldToScreenPoint(at) - screen).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = graft; }
            }
            return best;
        }

        static bool Near(Camera cam, Vector3 at, Vector2 screen, float reach)
        {
            Vector3 s = cam.WorldToScreenPoint(at);
            if (s.z <= 0f) return false;
            float pixels = reach * cam.pixelHeight / (2f * s.z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            return ((Vector2)s - screen).sqrMagnitude <= pixels * pixels;
        }

        /// <summary>The mouse was let go: whatever is in hand goes in, is refused, or falls.</summary>
        public void Release()
        {
            if (pulled != null && pullByHand) { SnapBack(); return; }
            if (held == null) return;
            var part = held;
            held = null;
            Vector3 gap = part.root.position - Middle;
            gap.z = 0f;
            if (gap.magnitude > cfg.dropReach * (Mode == Patient.Gun ? 1f : 1.2f)) Drop(part, Vector3.zero);
            else Offer(part);
        }

        Vector3 Middle => transform.position + (Mode == Patient.Gun ? cfg.gunAt : cfg.heroAt + Vector3.up * 0.95f);

        // Tries to put a part in: it may be refused, or the old one on that mount may have to come out first.
        void Offer(Loose part)
        {
            string no = part.graft != null ? Refusal?.Invoke(part.graft) : null;
            if (!string.IsNullOrEmpty(no))
            {
                Told?.Invoke(no);
                Sounded?.Invoke(SurgeryCue.Refuse);
                pip.Hurt(0.35f);
                Drop(part, new Vector3(-1.6f, 1.8f, -0.4f));
                return;
            }
            GraftConfig old = null;
            if (part.graft != null)
                foreach (var g in Fitted()) if (g.mount == part.graft.mount) { old = g; break; }
            if (old == null) { Begin(part); return; }
            next = part.graft;
            nextIn = -1f;
            Discard(ref part);
            StartPull(old, byHand: false);
        }

        void Drop(Loose part, Vector3 push)
        {
            if (part.graft == null)
            {
                // Pip isn't thrown on the floor. He scrambles back to where he was sitting.
                part.root.position = PipSits;
                loosePip = part;
                return;
            }
            part.falling = true;
            part.velocity = push;
            part.spin = Random.insideUnitSphere * 260f;
            dropped.Add(part);
        }

        /// <summary>Does the whole thing without a mouse: brings the part in and forces it on.</summary>
        public void AutoFit(GraftConfig graft)
        {
            if (Busy || Holding || joining) return;
            BringIn(graft);
        }

        void BringIn(GraftConfig graft)
        {
            var part = MakePart(graft, Mathf.Max(1, RankFor(graft)));
            part.root.position = Middle + new Vector3(-0.85f, 0.45f, -0.5f);
            Offer(part);
        }

        public void AutoRip(GraftConfig graft)
        {
            if (Busy || Holding || joining) return;
            StartPull(graft, byHand: false);
        }

        public void AutoJoin()
        {
            if (Busy || Holding || loosePip == null) return;
            var part = loosePip;
            loosePip = null;
            Begin(part);
        }

        /// <summary>Drops whatever was just picked up, as if it never left its tray.</summary>
        public void PutBack()
        {
            if (held != null && held.graft != null) Discard(ref held);
        }

        /// <summary>Something happened to the whole patient at once: a frame swapped, an operation undone.</summary>
        public void Jolt(bool bloody)
        {
            Ache(bloody ? 1f : 0.5f);
            shake = Mathf.Max(shake, cfg.shakeSlam);
            if (bloody) gore?.Burst(Middle, 1f, cfg.slamDrops, 1, 3f, 0f);
            Sounded?.Invoke(SurgeryCue.Slam);
            Sounded?.Invoke(bloody ? SurgeryCue.Scream : SurgeryCue.Whimper);
        }

        /// <summary>
        /// Puts Pip in another gun: he's torn out of this one, the empty chassis is swapped, and he's forced
        /// into it.
        /// </summary>
        /// <param name="swap">Changes the build, once he's out.</param>
        public void Rehouse(System.Action swap)
        {
            if (Busy || Holding || joining) return;
            yaw = tip = 0f; yawWanted = null;
            Vector3 at = Middle, side = CameraSide(at);
            gore?.Burst(at, 1.2f, cfg.ripDrops / 2, cfg.ripChunks, 3.8f, 0f);
            gore?.Spray(at, side + Vector3.up * 0.6f, cfg.ripDrops, 4f, 0.45f);
            shake = cfg.shakeRip;
            Ache(1.5f);
            Sounded?.Invoke(SurgeryCue.Rip);
            Sounded?.Invoke(SurgeryCue.Scream);
            foreach (var w in wounds) if (w.at != null) Destroy(w.at.gameObject);
            wounds.Clear();
            ClearMarks();

            swap();
            pip.SetAssembly(GunController.Assembly.Chassis);
            MatchGun();
            pip.ApplyMutations(run.Mutations, settled: true);
            loosePip = MakePip();
            loosePip.root.position = at + side * 0.55f + new Vector3(-0.5f, 0.35f, 0f);
            // He comes out wet.
            for (int i = 0; i < 5; i++) Flesh(loosePip.root, Random.onUnitSphere * 0.26f, Vector3.one * Random.Range(0.08f, 0.17f), i % 2 == 0 ? Blood : Meat);
            rehouseIn = 0.9f;
        }

        // ---------- putting one on ----------

        void Begin(Loose part)
        {
            incoming = part;
            FaceSite(part.graft);
            incomingFrom = part.root.position;
            operationT = 0f;
            Sounded?.Invoke(SurgeryCue.Whimper);
        }

        void TickIncoming(float dt)
        {
            if (incoming == null) return;
            operationT += dt;
            Vector3 at = SitePoint(incoming.graft, incoming.home);
            if (incoming.graft != null && !IsWeapon(incoming.graft) && incoming.graft.worn.Count > 0) incoming.root.rotation = hero.rotation;
            Vector3 side = Vector3.Slerp(CameraSide(at), Vector3.up, 0.35f);
            Vector3 back = at + side * cfg.drawBack;
            float t = operationT / cfg.windUp;
            if (t < 1f)
            {
                // Drawn back, shaking.
                incoming.root.position = Vector3.Lerp(incomingFrom, back, 1f - Mathf.Pow(1f - t, 3f)) + Random.insideUnitSphere * (0.006f * t);
                pip.Watching = incoming.root.position;
                pip.Tug = -side * (0.05f * t);   // shrinks away from it
                return;
            }
            float slam = (operationT - cfg.windUp) / cfg.slam;
            incoming.root.position = Vector3.Lerp(back, at, slam * slam);
            if (slam < 1f) return;

            var graft = incoming.graft;
            Discard(ref incoming);
            pip.Tug = Vector3.zero;
            gore?.Burst(at, 1f, cfg.slamDrops, cfg.slamChunks, 3.4f, 0f);
            gore?.Spray(at, side, cfg.slamDrops / 2, 3f, 0.4f);
            shake = cfg.shakeSlam;
            Sounded?.Invoke(SurgeryCue.Slam);
            Sounded?.Invoke(SurgeryCue.Scream);
            if (graft == null)
            {
                pip.SetAssembly(GunController.Assembly.Complete);
                pip.ApplyMutations(run.Mutations, settled: true);
                pip.Hurt(1.4f);
                if (joining) joinedIn = 1.4f;
                else MarkFitted();   // the old parts come across with him
                joining = false;
                return;
            }
            Fit?.Invoke(graft);
            pip.ApplyMutations(run.Mutations);
            CloseWound(graft);
            if (!IsWeapon(graft)) Patch(graft);
            Ache(1.2f);
            stapling = graft;
            staplesIn = 0;
            operationT = 0f;
        }

        void TickStaples(float dt)
        {
            if (stapling == null) return;
            operationT += dt;
            if (operationT < cfg.stapleGap * (staplesIn == 0 ? 2.2f : 1f)) return;
            if (staplesIn >= StaplesFor(stapling))
            {
                stapling = null;
                Sounded?.Invoke(SurgeryCue.Whimper);
                return;
            }
            operationT = 0f;
            Vector3 at = Staple(stapling, staplesIn++), side = CameraSide(at);
            gore?.Spray(at + side * 0.1f, side + Vector3.up * 0.4f, cfg.stapleDrops, 2.2f, 0.5f);
            shake = Mathf.Max(shake, cfg.shakeStaple);
            Ache(0.55f);
            Sounded?.Invoke(SurgeryCue.Staple);
        }

        // ---------- ripping one off ----------

        void StartPull(GraftConfig graft, bool byHand)
        {
            int m = MutationIndex(graft);
            pulled = graft;
            pullByHand = byHand;
            pull = Vector3.zero;
            pullPoint = SitePoint(graft, Vector3.zero);
            pulledCopy = MakePart(graft, m >= 0 ? run.Mutations.Level(m) : Mathf.Max(1, run.Sim.Body?.Rank(graft.trait) ?? 1));
            if (m >= 0)
            {
                // Exactly where and how big it is on the gun, so nothing jumps when the copy takes over.
                pulledCopy.root.rotation = pip.transform.rotation;
                pulledCopy.root.localScale = pip.transform.lossyScale;
                pullPoint = pip.transform.TransformPoint(pulledCopy.home);
                pip.ShowParts(m, false);
            }
            else
            {
                pulledCopy.root.rotation = hero.rotation;
                FaceSite(graft);
            }
            pulledCopy.root.position = pullPoint;
            Unmark(graft);

            strands = new Transform[cfg.strands];
            strandFrom = new Vector3[cfg.strands];
            strandTo = new Vector3[cfg.strands];
            for (int i = 0; i < strands.Length; i++)
            {
                strands[i] = mats.Primitive(PrimitiveType.Cylinder, Meat, transform, "Strand", keepCollider: false).transform;
                strands[i].GetComponent<Renderer>().sharedMaterial = GoreRenderer.Wet(mats, Meat, 0.7f);
                strandFrom[i] = Random.insideUnitSphere * 0.07f;
                strandTo[i] = Random.insideUnitSphere * 0.06f;
            }
            autoPull = byHand ? -1f : 0f;
            autoDirection = (CameraSide(pullPoint) * 0.35f + new Vector3(Random.Range(-0.7f, 0.7f), 0.75f, 0f)).normalized;
            Ache(0.35f);
            Sounded?.Invoke(SurgeryCue.Whimper);
        }

        void ClearPull()
        {
            if (strands != null) foreach (var s in strands) if (s != null) Destroy(s.gameObject);
            strands = null;
            pulled = null;
            autoPull = -1f;
            pip.Tug = Vector3.zero;
            hero.localPosition = cfg.heroAt;
        }

        // Let go too soon: it slaps back in. That hurts too.
        void SnapBack()
        {
            var graft = pulled;
            float strain = Mathf.Clamp01(pull.magnitude / cfg.ripDistance);
            ClearPull();
            Discard(ref pulledCopy);
            int m = MutationIndex(graft);
            if (m >= 0) pip.ShowParts(m, true);
            Vector3 at = SitePoint(graft, Vector3.zero);
            if (!IsWeapon(graft)) Patch(graft);
            StapleAll(graft);
            Ache(0.3f + strain * 0.4f);
            gore?.Spray(at, CameraSide(at), Mathf.RoundToInt(20 * strain), 2.5f, 0.6f);
            if (strain > 0.2f) Sounded?.Invoke(SurgeryCue.Slam);
        }

        void TickPull(float dt, Camera cam)
        {
            if (pulled == null) return;
            if (autoPull >= 0f)
            {
                // Tugs, tugs again, then gives.
                autoPull += dt / cfg.autoPull;
                float heave = autoPull >= 1f ? 1.05f : autoPull * (0.75f + 0.25f * Mathf.Sin(autoPull * 22f));
                pull = autoDirection * (cfg.ripDistance * heave);
            }
            else
            {
                // Towards the player as well as across, so it comes out of the patient and not through them.
                pull = OnPlane(cam, cursor, pullPoint) - pullPoint;
                pull += CameraSide(pullPoint) * (pull.magnitude * cfg.pullOut);
            }

            float strain = pull.magnitude / cfg.ripDistance;
            if (strain >= 1f) { Rip(); return; }

            Vector3 dragged = pull * cfg.drag;
            if (Mode == Patient.Gun) pip.Tug = dragged;
            else hero.localPosition = cfg.heroAt + new Vector3(dragged.x, 0f, dragged.z);
            Vector3 rootAt = pullPoint + dragged + CameraSide(pullPoint) * (SurfaceDepth(pulled) * 0.7f);
            Vector3 partAt = pullPoint + pull * cfg.stretch + Random.insideUnitSphere * (0.012f * strain);
            pulledCopy.root.position = partAt;
            pip.Watching = partAt;

            for (int i = 0; i < strands.Length; i++)
            {
                // The strands go one by one as it nears tearing.
                bool whole = strain < 0.55f + 0.42f * (i + 1f) / strands.Length;
                Vector3 a = rootAt + strandFrom[i], b = partAt + strandTo[i], along = b - a;
                float length = along.magnitude;
                if (strands[i].gameObject.activeSelf && !whole)
                {
                    gore?.Spray((a + b) * 0.5f, Vector3.up, 6, 2f, 1f);
                    Sounded?.Invoke(SurgeryCue.Stretch);
                }
                bool show = whole && length > 0.02f;
                strands[i].gameObject.SetActive(show);
                if (!show) continue;
                float width = cfg.strandWidth * Mathf.Lerp(1f, 0.35f, strain);
                strands[i].SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, along / length));
                strands[i].localScale = new Vector3(width, length * 0.5f, width);
            }

            if (Random.value < cfg.stretchDrops * strain * dt) gore?.Spray(rootAt, pull + Vector3.up * 0.2f, 1 + (int)(3 * strain), 1.4f, 0.6f);
            pullSound -= dt * (0.4f + strain * 2f);
            if (pullSound > 0f || strain < 0.12f) return;
            pullSound = 0.35f;
            Ache(0.25f + 0.55f * strain);
            Sounded?.Invoke(SurgeryCue.Stretch);
        }

        void Rip()
        {
            var graft = pulled;
            var part = pulledCopy;
            Vector3 at = pullPoint, way = pull.normalized;
            bool byHand = pullByHand;
            pulledCopy = null;
            ClearPull();

            Remove?.Invoke(graft);
            pip.ApplyMutations(run.Mutations);
            Wound(graft, at);
            gore?.Burst(at, 1f, cfg.ripDrops / 2, cfg.ripChunks, 3.8f, 0f);
            gore?.Spray(at, way + Vector3.up * 0.3f, cfg.ripDrops, 4.2f, 0.4f);
            shake = cfg.shakeRip;
            Ache(1.5f);
            Sounded?.Invoke(SurgeryCue.Rip);
            Sounded?.Invoke(SurgeryCue.Scream);

            if (byHand) held = part;   // still in the fist, until it's let go
            else Drop(part, way * 2.6f + Vector3.up);
            if (next != null) nextIn = 0.5f;
        }

        // It hurts whoever is on the table. Pip has a good view of the other one.
        void Ache(float amount)
        {
            if (Mode == Patient.Gun) { pip.Hurt(amount); return; }
            heroPain = Mathf.Max(heroPain, amount);
        }

        // ---------- every frame ----------

        static Vector3 OnPlane(Camera cam, Vector2 screen, Vector3 through)
        {
            var ray = cam.ScreenPointToRay(screen);
            return new Plane(-cam.transform.forward, through).Raycast(ray, out float d) ? ray.GetPoint(d) : through;
        }

        /// <summary>Turns the patient: across, and up or down, in pixels of dragging.</summary>
        public void Drag(Vector2 pixels) => Turn(pixels * cfg.turnPerPixel);

        /// <summary>Turns the patient with a stick, held this far.</summary>
        public void Spin(Vector2 stick, float dt) => Turn(stick * (cfg.turnPerSecond * dt));

        void Turn(Vector2 degrees)
        {
            if (Busy) return;
            yaw += degrees.x;
            yawWanted = null;
            tip = Mathf.Clamp(tip + degrees.y, -cfg.maxTip, cfg.maxTip);
        }

        public void Tick(float dt, Camera cam, Vector2 cursorAt)
        {
            if (!Shown) return;
            cursor = cursorAt;
            MakeIcons();
            bool gun = Mode == Patient.Gun;
            gunRoot.gameObject.SetActive(gun);
            hero.gameObject.SetActive(!gun);
            if (yawWanted is float round)
            {
                yaw = Mathf.MoveTowards(yaw, round, cfg.turnToSite * dt);
                if (Mathf.Approximately(yaw, round)) yawWanted = null;
            }
            // Side on, so the eye is on the camera's side.
            turntable.localRotation = Quaternion.AngleAxis(tip, Vector3.right) * Quaternion.Euler(0f, 90f - yaw, 0f);
            lamp.localPosition = gun ? cfg.lampAt : cfg.heroLampAt;
            lamp.localRotation = Quaternion.LookRotation((gun ? cfg.gunAt : cfg.heroAt + Vector3.up * 0.9f) - lamp.localPosition)
                * Quaternion.Euler(0f, Mathf.Sin(Time.unscaledTime * cfg.lampSwingRate * Mathf.PI * 2f) * cfg.lampSwing, 0f);

            heroPain = Mathf.MoveTowards(heroPain, 0f, dt * 1.2f);
            float t = Time.unscaledTime;
            hero.localRotation = Quaternion.Euler(heroPain * 9f * Mathf.Sin(t * 31f), cfg.heroYaw - yaw, heroPain * 5f * Mathf.Sin(t * 23f));

            pip.Fear = joining ? 0f : Holding || Busy ? 1f : cfg.idleFear;
            pip.Watching = OnPlane(cam, cursor, transform.position + cfg.gunAt + Vector3.back * 0.7f);

            if (held != null)
            {
                Vector3 want = OnPlane(cam, cursor, Middle + Vector3.back * 0.55f);
                held.root.position = Vector3.Lerp(held.root.position, want, 1f - Mathf.Exp(-22f * dt));
                if (held.graft == null) held.root.position += Random.insideUnitSphere * 0.004f;   // he's shaking
                else held.root.Rotate(0f, 40f * dt, 0f, Space.World);
                Bleed(held, dt, 0.16f);
            }
            if (loosePip != null && rehouseIn > 0f)
            {
                loosePip.root.position += Random.insideUnitSphere * 0.006f;
                if (Random.value < 14f * dt) gore?.Spray(loosePip.root.position, Vector3.down, 2, 0.5f, 0.5f);
                if ((rehouseIn -= dt) <= 0f)
                {
                    rehouseIn = -1f;
                    var part = loosePip;
                    loosePip = null;
                    Begin(part);
                }
            }
            if (loosePip != null)
            {
                float breath = Mathf.Sin(t * 9f) * 0.02f;
                loosePip.root.localScale = new Vector3(1f - breath, 1f + breath, 1f - breath) * loosePip.size;
                Vector3 look = cam.transform.position - loosePip.root.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) loosePip.root.rotation = Quaternion.LookRotation(look);
            }

            TickPull(dt, cam);
            TickIncoming(dt);
            TickStaples(dt);
            TickDropped(dt);
            TickWounds(dt);

            if (next != null && nextIn > 0f && (nextIn -= dt) <= 0f)
            {
                var graft = next;
                next = null;
                BringIn(graft);
            }
            if (joinedIn > 0f && (joinedIn -= dt) <= 0f) { joinedIn = -1f; Joined?.Invoke(); return; }

            whimperIn -= dt;
            if (whimperIn <= 0f && !joining)
            {
                whimperIn = Random.Range(2.5f, 6f);
                if (!Busy) Sounded?.Invoke(SurgeryCue.Whimper);
            }
            gore?.Tick(dt);
            shake = Mathf.Lerp(shake, 0f, 1f - Mathf.Exp(-cfg.shakeFade * dt));
        }

        /// <summary>Sets the shot, and draws the blood.</summary>
        public void Draw(Camera cam)
        {
            bool gun = Mode == Patient.Gun;
            Vector3 from = transform.position + (gun ? cfg.cameraAt : cfg.heroCameraAt);
            Vector3 look = transform.position + (gun ? cfg.cameraLook : cfg.heroCameraLook);
            Vector3 jolt = Random.insideUnitSphere * shake;
            cam.transform.SetPositionAndRotation(from + jolt, Quaternion.LookRotation(look - from) * Quaternion.Euler(jolt * 40f));
            cam.fieldOfView = cfg.fieldOfView;
            Dread(cam);
            if (GameSettings.Gore) goreRenderer?.Render();
        }
    }
}
