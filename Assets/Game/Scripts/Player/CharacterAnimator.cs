using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Procedural, cartoony animation for the player, driven by <see cref="PlayerMotor"/>.
    /// Runs after the gun has aimed: poses the rig from its rest pose every frame (bouncy run,
    /// squash and stretch, air, dash and slide poses, head and scarf), twists the torso
    /// towards the aim, carries the gun with a springy bob and lag, and puts both hands on it
    /// with two-bone IK. Every number is in <see cref="CharacterAnimConfig"/>.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CharacterAnimator : MonoBehaviour
    {
        CharacterAnimConfig cfg;
        IMover player;
        PlayerConfig playerCfg;
        Transform model;          // the spawned body model; origin at the feet
        Transform gun;
        Vector3 holdOffset;

        Vector3 modelBasePos;
        Quaternion modelBaseRot;
        Vector3 modelBaseScale;

        Bone body, head, scarf, thighL, shinL, thighR, shinR;
        Bone gripUpper, gripFore, gripHand, supUpper, supFore, supHand;

        /// <summary>A foot touched down, at this ground speed (m/s).</summary>
        public event System.Action<float> Footstep;

        float phase;              // 0..1 over one stride
        float lastStep;
        float squash, squashVel;  // + stretches tall, - squashes flat
        float airBlend, slideBlend, dashBlend;
        float twist;              // torso yaw relative to the hips, degrees
        float hipYaw;             // world yaw of the hips; leaves the facing only when the aim is past the twist limit
        float hipRel;             // hip yaw relative to the facing, degrees
        float aimYawWorld;
        bool hipInit;
        float freeArmRun;         // run weight, for the free arm's swing
        Vector3 leanDir;          // world, level: the way the body is tipping
        bool wasDashing, backing;
        Vector3 scarfTip, scarfDir;   // the tail's direction in its bone's space, and where it points now
        readonly System.Collections.Generic.List<Bone> loose = new();
        float time;
        bool wasGrounded = true;
        float lastVertical;
        Vector3 lastPlanar;
        Vector3 smoothAccel;
        Vector3 gunLag, gunLagVel;

        System.Func<bool> gunHeld = () => true;

        struct Bone
        {
            public Transform t;
            public Quaternion rest;
            public bool Valid => t != null;
        }

        /// <param name="controller">Who's being moved: the player, or a friend's puppet.</param>
        public void Init(CharacterAnimConfig config, IMover controller, PlayerConfig pc, Transform bodyModel, GunController gunController)
        {
            cfg = config;
            player = controller;
            playerCfg = pc;
            model = bodyModel;
            gun = gunController != null ? gunController.transform : null;
            gunHeld = () => gunController != null && gunController.Held;
            holdOffset = gunController != null ? gunController.HoldOffset : Vector3.zero;

            modelBasePos = model.localPosition;
            modelBaseRot = model.localRotation;
            modelBaseScale = model.localScale;

            body = Find(cfg.body); head = Find(cfg.head); scarf = Find(cfg.scarf, some: true);
            thighL = Find(cfg.thighL); shinL = Find(cfg.shinL);
            thighR = Find(cfg.thighR); shinR = Find(cfg.shinR);
            footBoneL = Find(cfg.footL); footBoneR = Find(cfg.footR);
            soleL = Sole(shinL); soleR = Sole(shinR);
            if (thighL.Valid) hipAtL = thighL.t.localPosition;
            if (thighR.Valid) hipAtR = thighR.t.localPosition;
            gripUpper = Find(cfg.gripUpperArm); gripFore = Find(cfg.gripForearm); gripHand = Find(cfg.gripHand);
            supUpper = Find(cfg.supportUpperArm); supFore = Find(cfg.supportForearm); supHand = Find(cfg.supportHand);

            if (scarf.Valid) scarfTip = Quaternion.Inverse(scarf.t.rotation) * (transform.rotation * cfg.scarfPoints.normalized);
            loose.Clear();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                foreach (var start in cfg.looseBones)
                    if (!string.IsNullOrEmpty(start) && t.name.StartsWith(start)) loose.Add(new Bone { t = t, rest = t.localRotation });

            // The clips are replaced entirely.
            foreach (var a in model.GetComponentsInChildren<Animator>()) a.enabled = false;
            player.Motor.Jumped += () => squashVel += cfg.jumpStretch;
            lastPlanar = Vector3.zero;
        }

        // Marks where a boot meets the ground, under the ankle.
        Transform Sole(Bone shin)
        {
            if (!shin.Valid) return null;
            var t = new GameObject("Sole").transform;
            t.SetParent(shin.t, false);
            Vector3 knee = shin.t.position;
            t.position = new Vector3(knee.x, transform.position.y, knee.z) + transform.forward * cfg.soleAhead;
            return t;
        }
        Transform soleL, soleR;
        Bone footBoneL, footBoneR;
        Vector3 groundL = Vector3.up, groundR = Vector3.up;
        float footL, footR, hipDrop;

        Vector3 hipAtL, hipAtR;

        // On a slope or a step each foot stands on what's under it: the hips come down until the lower one
        // reaches, and the other leg slides up under the coat, which on legs this short looks better than a bent knee.
        // Off the ground, or sliding, they're left alone.
        void PlantFeet(float dt)
        {
            if (soleL == null || soleR == null || !thighL.Valid || !thighR.Valid) return;
            thighL.t.localPosition = hipAtL;
            thighR.t.localPosition = hipAtR;
            float w = cfg.footPlant * (1f - airBlend) * (1f - slideBlend) * (1f - dashBlend) * (1f - fall) * (1f - tend), follow = 1f - Mathf.Exp(-cfg.footFollow * dt);
            footL = Mathf.Lerp(footL, Under(soleL.position, out var underL) * w, follow);
            footR = Mathf.Lerp(footR, Under(soleR.position, out var underR) * w, follow);
            groundL = Vector3.Slerp(groundL, Vector3.Slerp(Vector3.up, underL, w), follow);
            groundR = Vector3.Slerp(groundR, Vector3.Slerp(Vector3.up, underR, w), follow);
            Tread(footBoneL, groundL);
            Tread(footBoneR, groundR);
            hipDrop = Mathf.Min(0f, Mathf.Min(footL, footR));
            if (Mathf.Abs(footL) < 0.01f && Mathf.Abs(footR) < 0.01f) { hipDrop = 0f; return; }
            model.position += Vector3.up * hipDrop;
            thighL.t.position += Vector3.up * (footL - hipDrop);
            thighR.t.position += Vector3.up * (footR - hipDrop);
        }

        // Tilts a boot to lie along the ground.
        void Tread(Bone foot, Vector3 ground)
        {
            if (!foot.Valid) return;
            foot.t.localRotation = foot.rest;
            var tilt = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, ground), cfg.footTilt);
            foot.t.rotation = tilt * foot.t.rotation;
        }

        // How far the ground under a point is above (or below) the ground the body stands on.
        float Under(Vector3 at, out Vector3 normal)
        {
            normal = Vector3.up;
            float feet = transform.position.y;
            at.y = feet + cfg.footReach + 0.35f;
            if (!Physics.Raycast(at, Vector3.down, out var hit, cfg.footReach * 2f + 0.35f, ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(transform)) return 0f;
            normal = hit.normal;
            return Mathf.Clamp(hit.point.y - feet, -cfg.footReach, cfg.footReach);
        }

        /// <param name="some">Only some of them have one.</param>
        Bone Find(string boneName, bool some = false)
        {
            var t = string.IsNullOrEmpty(boneName) ? null : FindDeep(model, boneName);
            if (t == null && !some && !string.IsNullOrEmpty(boneName)) Debug.LogWarning($"Character animation: no bone named '{boneName}'.");
            return new Bone { t = t, rest = t != null ? t.localRotation : Quaternion.identity };
        }

        static Transform FindDeep(Transform root, string childName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == childName || t.name.StartsWith(childName + ".")) return t;
            return null;
        }

        void LateUpdate()
        {
            if (cfg == null || player.Motor == null) return;
            // A menu freezes the run, but the scavenger keeps breathing and looking about behind it.
            float dt = Mathf.Max(GameMenu.Frozen ? Time.unscaledDeltaTime : Time.deltaTime, 1e-5f);
            time += dt;
            var motor = player.Motor;

            Vector3 planar = motor.Planar;
            float speed = planar.magnitude;
            float runSpeed = Mathf.Max(0.1f, playerCfg.moveSpeed);
            float speed01 = Mathf.Clamp01(speed / runSpeed);
            bool grounded = !motor.Airborne;
            bool sliding = motor.State == MoveState.Slide;
            bool dashing = motor.State == MoveState.Dash;

            Vector3 accel = (planar - lastPlanar) / dt;
            lastPlanar = planar;
            smoothAccel = Vector3.Lerp(smoothAccel, accel, 1f - Mathf.Exp(-12f * dt));

            // Landing: squash by how hard you came down.
            if (grounded && !wasGrounded && lastVertical < -2f)
                squashVel -= cfg.landSquashPerSpeed * -lastVertical;
            wasGrounded = grounded;
            lastVertical = motor.Vertical;

            float blend = cfg.poseBlendSpeed * dt;
            airBlend = Mathf.MoveTowards(airBlend, grounded || sliding ? 0f : 1f, blend);
            slideBlend = Mathf.MoveTowards(slideBlend, sliding ? 1f : 0f, blend);
            dashBlend = Mathf.MoveTowards(dashBlend, dashing ? 1f : 0f, blend * 1.5f);

            TurnHips(dt);

            // Which way the body tips: into the movement, whatever way it's facing.
            Vector3 going = speed > 0.2f ? planar / speed : Forward;
            leanDir = Vector3.Slerp(leanDir.sqrMagnitude > 0.5f ? leanDir : going, going, 1f - Mathf.Exp(-14f * dt));
            if (dashing && !wasDashing) leanDir = going;
            wasDashing = dashing;

            // Stride phase and footfalls. Moving backwards relative to the hips runs the cycle backwards: a backpedal.
            float runWeight = speed01 * (1f - airBlend) * (1f - slideBlend);
            freeArmRun = runWeight;
            float along = Vector3.Dot(planar, HipRot * Forward);
            float stepDir = along < -0.25f * speed ? -1f : 1f;
            if (grounded && !sliding) phase = Mathf.Repeat(phase + stepDir * Mathf.Min(speed / cfg.strideLength, cfg.maxStrideRate) * dt, 1f);
            float step = Mathf.Repeat(phase * 2f, 1f);
            if (Mathf.Abs(step - lastStep) > 0.5f && runWeight > 0.3f) squashVel -= cfg.stepSquash * runWeight;
            // A foot touches down twice a stride.
            if (Mathf.Abs(step - lastStep) > 0.5f && grounded && !sliding && !dashing && speed > 0.5f && !GameMenu.Frozen) Footstep?.Invoke(speed);
            lastStep = step;

            // Squash and stretch spring, with dash stretch and breathing as its rest target.
            float target = cfg.dashStretch * dashBlend + Mathf.Sin(time * cfg.breathRate * Mathf.PI * 2f) * cfg.breathSquash * (1f - speed01);
            Spring.Step(ref squash, ref squashVel, target, cfg.springStiffness, cfg.springDamping, dt);
            if (Mathf.Abs(squash) > cfg.maxSquash) (squash, squashVel) = (Mathf.Sign(squash) * cfg.maxSquash, squashVel * 0.5f);

            Topple(dt);
            Spring.Step(ref jolt, ref joltVel, 0f, cfg.joltStiffness, cfg.joltDamping, dt);
            jolt = Mathf.Clamp(jolt, -cfg.joltMost, cfg.joltMost);
            PoseModel(runWeight, step, speed);
            PoseLegs(runWeight, speed01);
            PlantFeet(dt);
            PoseTorso(speed01, step, runWeight, dt);
            PoseScarf(speed, dt);
            PoseLoose(speed);
            if (fall > 0f && gunHeld()) DropGun(dt, runWeight, step);
            else
            {
                dropped = false;
                PlaceGun(dt, runWeight, step);
                SolveArms();
            }
            Busy(dt);
        }

        // ---------- being hit, drinking, reaching for things ----------

        Vector3 joltAxis = Vector3.right;
        float jolt, joltVel, drink, drinkFor, reach = 1f;
        Vector3 reachAt;

        /// <summary>The flask, for when it's in their hand.</summary>
        public Transform Flask { get; set; }
        /// <summary>Which side that hand's on: 1 their right, -1 their left.</summary>
        public float FreeSide => supUpper.Valid ? Mathf.Sign(Vector3.Dot(supUpper.t.position - transform.position, transform.right)) : 0f;
        /// <summary>Something held in that hand, upright, whenever there's nothing else for it to do.</summary>
        public Transform Carried { get; set; }

        /// <summary>Something's hit them.</summary>
        /// <param name="from">Where it came from.</param>
        /// <param name="hard">0 to 1.</param>
        public void Jolt(Vector3 from, float hard)
        {
            hard = Mathf.Clamp01(hard);
            Vector3 away = Vector3.ProjectOnPlane(transform.position - from, Vector3.up);
            away = away.sqrMagnitude > 0.01f ? away.normalized : -Forward;
            joltAxis = Vector3.Cross(Vector3.up, away).normalized;
            joltVel += Mathf.Lerp(cfg.joltKick.x, cfg.joltKick.y, hard);
            squashVel -= Mathf.Lerp(0.8f, 2.6f, hard);
        }

        /// <summary>A hand goes out to something: a wheel, a door, a jar.</summary>
        public void Reach(Vector3 at) => (reach, reachAt) = (0f, at);

        /// <summary>They start on the ground, and get up.</summary>
        public void Wake()
        {
            (fall, down, dropped, rising) = (1f, 0f, true, cfg.wakeSeconds);
            var flat = Quaternion.LookRotation(Forward, Vector3.up);
            dropAt = transform.position + flat * new Vector3(0.75f, cfg.dropLies, 0.75f);
            (dropGoes, dropSpin, dropLies) = (Vector3.zero, 0f, flat * Quaternion.Euler(cfg.dropTurn));
        }
        float rising;

        // The hand that isn't on the gun, up to the mouth, or out to whatever it is.
        void Busy(float dt)
        {
            bool drinking = player.Drinking && !player.Fallen;
            drink = Mathf.MoveTowards(drink, drinking ? 1f : 0f, dt * 5.5f);
            drinkFor = drinking ? drinkFor + dt : 0f;
            if (reach < 1f) reach += dt / cfg.reachSeconds;
            bool shown = drink > 0.35f && fall <= 0f && supHand.Valid;
            if (Flask != null && Flask.gameObject.activeSelf != shown) Flask.gameObject.SetActive(shown);
            if (!supUpper.Valid || !supFore.Valid || !supHand.Valid || fall > 0f) return;
            if (reach < 1f && drink <= 0f)
            {
                float out_ = Mathf.Sin(Mathf.Clamp01(reach) * Mathf.PI);
                Vector3 shoulder = supUpper.t.position, far = shoulder + Vector3.ClampMagnitude(reachAt - shoulder, ArmLength);
                TwoBoneIK(supUpper.t, supFore.t, supHand.t, Vector3.Lerp(supHand.t.position, far, Mathf.SmoothStep(0f, 1f, out_ * 1.3f)), Hint(supUpper.t, -1f));
            }
            float side = Mathf.Sign(Vector3.Dot(supUpper.t.position - (body.Valid ? body.t.position : transform.position), BodyRight) + 1e-4f), up = Mathf.SmoothStep(0f, 1f, drink);
            Quaternion torso = Quaternion.AngleAxis(hipRel + twist, Vector3.up) * Quaternion.LookRotation(Forward, Vector3.up);
            if (Carried != null)
            {
                if (reach >= 1f && drink <= 0f)
                    TwoBoneIK(supUpper.t, supFore.t, supHand.t, supUpper.t.position + torso * new Vector3(cfg.carryAt.x * side, cfg.carryAt.y, cfg.carryAt.z), Hint(supUpper.t, -1f));
                Carried.SetPositionAndRotation(supHand.t.position, torso * Quaternion.Euler(cfg.carryLean + 5f * Mathf.Sin(time * 2.1f), 0f, -6f * side));
            }
            if (drink <= 0f || !head.Valid) return;
            Vector3 mouth = head.t.position + torso * new Vector3(cfg.drinkAt.x * side, cfg.drinkAt.y, cfg.drinkAt.z);
            TwoBoneIK(supUpper.t, supFore.t, supHand.t, Vector3.Lerp(supHand.t.position, mouth, up), Hint(supUpper.t, -1f));
            if (Flask == null) return;
            // Tipped up further as it goes down.
            float tip = Mathf.Lerp(30f, cfg.drinkTip, Mathf.Clamp01(drinkFor * 1.8f)) * up + 5f * Mathf.Sin(time * 16f) * up;
            Flask.SetPositionAndRotation(supHand.t.position + torso * new Vector3(0f, 0.05f, 0f), torso * Quaternion.Euler(-tip, 0f, 0f));
        }

        float ArmLength => ((supFore.t.position - supUpper.t.position).magnitude + (supHand.t.position - supFore.t.position).magnitude) * 0.97f;

        // ---------- falling down dead ----------

        float fall, over, kneel, down;   // 0 to 1: how far down, how far over, how much on the knees. Seconds since.
        float tend;                      // 0 to 1: down on the knees over somebody else
        bool dropped;
        Vector3 dropAt, dropGoes;
        Quaternion dropLies = Quaternion.identity;
        float dropSpin;

        /// <summary>Something's picked the gun up off the ground and has it here. Null: it lies where it fell.</summary>
        public (Vector3 at, Quaternion turn)? GunTaken { get; set; }
        /// <summary>On their feet: not down, and not on the way up or down either.</summary>
        public bool Standing => fall <= 0f && tend <= 0f;
        /// <summary>For something to be worn on it. Null: this body hasn't got one.</summary>
        public Transform Head => head.Valid ? head.t : null;
        /// <summary>Where the neck is now.</summary>
        public Vector3 Neck => head.Valid ? head.t.position : transform.position + Vector3.up;

        void Topple(float dt)
        {
            bool fallen = player.Fallen;
            down = fallen ? down + dt : 0f;
            // Off already? Then they're quick about it.
            float hurry = !fallen && rising > 0f && player.Motor.Planar.magnitude > 1f ? 4f : 1f;
            fall = Mathf.MoveTowards(fall, fallen ? 1f : 0f, hurry * dt / (fallen ? cfg.fallSeconds : rising > 0f ? rising : cfg.riseSeconds));
            if (fall <= 0f) rising = 0f;
            float knees = Mathf.Clamp01(fall / cfg.fallKnees);
            over = Mathf.Clamp01((fall - cfg.fallKnees * 0.8f) / (1f - cfg.fallKnees * 0.8f));
            over *= over;   // slowly, and then all at once
            tend = Mathf.MoveTowards(tend, player.Kneeling && !fallen ? 1f : 0f, dt * 5f);
            kneel = Mathf.Max(Mathf.SmoothStep(0f, 1f, knees) * (1f - over), Mathf.SmoothStep(0f, 1f, tend));
            if (fallen && down >= cfg.fallSeconds && down - dt < cfg.fallSeconds) squashVel -= cfg.landSquashPerSpeed * 5f;
        }

        // How far past the landing: a bounce, and a bit after it, a kick.
        float Settling(float after, float rate) => down > cfg.fallSeconds + after ? Mathf.Abs(Mathf.Sin((down - cfg.fallSeconds - after) * rate)) * Mathf.Exp(-(down - cfg.fallSeconds - after) * rate * 0.45f) : 0f;

        // Out of the hand, along the ground, and lying there. Both arms go wherever they like.
        void DropGun(float dt, float runWeight, float step)
        {
            PlaceGun(dt, runWeight, step);
            Vector3 held = gun.position;
            Quaternion aimed = gun.rotation;
            var flat = Quaternion.LookRotation(Vector3.ProjectOnPlane(BodyForward, Vector3.up), Vector3.up);
            if (!dropped)
            {
                if (!player.Fallen) { SolveArms(); return; }
                (dropped, dropAt, dropGoes, dropLies, dropSpin) = (true, held, flat * cfg.dropThrow + player.Motor.Planar * 0.4f, flat * Quaternion.Euler(cfg.dropTurn), 1f);
            }
            if (player.Fallen)
            {
                dropGoes.y -= playerCfg.gravity * 0.55f * dt;
                dropAt += dropGoes * dt;
                float floor = (Physics.Raycast(dropAt + Vector3.up * 0.9f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform)
                    ? hit.point.y : transform.position.y) + cfg.dropLies;
                if (dropAt.y <= floor)
                {
                    dropAt.y = floor;
                    dropGoes = new Vector3(dropGoes.x * 0.45f, dropGoes.y < -1.2f ? -dropGoes.y * 0.34f : 0f, dropGoes.z * 0.45f);
                    dropSpin *= 0.4f;
                }
                dropSpin = Mathf.MoveTowards(dropSpin, 0f, dt * 0.5f);
            }
            // They've woken somewhere else altogether.
            if (!player.Fallen && (dropAt - held).sqrMagnitude > 36f) (dropAt, dropLies) = (held + Vector3.down * 0.5f, aimed);
            // Helped up, it's back in the hand by the time they're standing.
            float back = player.Fallen ? 0f : 1f - fall;
            Quaternion lies = Quaternion.AngleAxis(dropSpin * down * 700f, dropLies * Vector3.right) * dropLies;
            gun.SetPositionAndRotation(Vector3.Lerp(dropAt, held, back), Quaternion.Slerp(lies, aimed, back));
            if (GunTaken is { } taken) gun.SetPositionAndRotation(taken.at, taken.turn);

            Fling(gripUpper, gripFore, gripHand, 0.55f);
            Fling(supUpper, supFore, supHand, 0.15f);
        }

        void Fling(Bone upper, Bone fore, Bone hand, float elbow)
        {
            if (!upper.Valid || !fore.Valid || !hand.Valid) return;
            float side = Mathf.Sign(Vector3.Dot(upper.t.position - (body.Valid ? body.t.position : transform.position), BodyRight) + 1e-4f);
            Vector3 hang = Vector3.down * 0.9f + BodyRight * (side * 0.35f), flung = BodyForward * 0.62f + BodyRight * (side * 0.8f) + Vector3.down * 0.16f;
            // After the gun, to begin with, and up in the air as they go over.
            hang = Vector3.Slerp(BodyForward + Vector3.down * 0.45f, hang, Mathf.Clamp01(fall * 4f));
            Vector3 dir = Vector3.Slerp(hang, flung, Mathf.Clamp01(over * 1.6f)).normalized + Vector3.up * (0.9f * Mathf.Sin(Mathf.Clamp01(fall * 1.15f) * Mathf.PI));
            fore.t.localRotation = fore.rest;
            upper.t.rotation = Quaternion.FromToRotation(fore.t.position - upper.t.position, dir) * upper.t.rotation;
            fore.t.rotation = Quaternion.FromToRotation(hand.t.position - fore.t.position, dir.normalized + BodyForward * elbow * over) * fore.t.rotation;
        }

        Vector3 Right => transform.right;
        Vector3 Forward => transform.forward;
        Quaternion HipRot => Quaternion.AngleAxis(hipRel, Vector3.up);
        Vector3 BodyRight => HipRot * Right;
        Vector3 BodyForward => HipRot * Forward;

        static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        // The torso twists toward the aim up to maxTwist; past that the hips turn as well, so the
        // gun always sits in front of the body. The hips prefer the facing and leave it only as far
        // as they must. An aim straight behind flips them through the aim, never through the body.
        void TurnHips(float dt)
        {
            if (dropped) return;   // it isn't in their hand to be followed
            float facing = Yaw(Forward);
            aimYawWorld = facing;
            if (gun != null && gunHeld())
            {
                Vector3 aim = Vector3.ProjectOnPlane(gun.forward, Vector3.up);
                if (aim.sqrMagnitude > 1e-4f) aimYawWorld = Yaw(aim);
            }
            // Feet follow the way they're going: sideways steps turn the hips, and going back runs them in reverse.
            float want = facing;
            Vector3 planar = player.Motor.Planar;
            if (planar.magnitude > 0.8f)
            {
                float travel = Mathf.DeltaAngle(facing, Yaw(planar));
                // A little give past a right angle, so strafing doesn't flip them back and forth.
                backing = Mathf.Abs(travel) > (backing ? 96f : 112f);
                if (backing) travel -= Mathf.Sign(travel) * 180f;
                want += Mathf.Clamp(travel, -cfg.travelTwist, cfg.travelTwist) * Mathf.Clamp01(planar.magnitude / Mathf.Max(0.1f, playerCfg.moveSpeed));
            }
            float target = aimYawWorld + Mathf.Clamp(Mathf.DeltaAngle(aimYawWorld, want), -cfg.maxTwist, cfg.maxTwist);
            if (!hipInit) { hipYaw = target; hipInit = true; }
            hipYaw = Mathf.MoveTowardsAngle(hipYaw, target, cfg.twistSpeed * dt);
            // Hard limit: the aim can swing faster than the hips turn, but never past the twist
            // limit, so the torso always faces the gun's aim and the gun can't sweep through the body.
            float over = Mathf.DeltaAngle(hipYaw, aimYawWorld);
            if (Mathf.Abs(over) > cfg.maxTwist) hipYaw = aimYawWorld - Mathf.Sign(over) * cfg.maxTwist;
            hipRel = Mathf.DeltaAngle(facing, hipYaw);
            twist = Mathf.Clamp(Mathf.DeltaAngle(hipYaw, aimYawWorld), -cfg.maxTwist, cfg.maxTwist);
        }

        void PoseModel(float runWeight, float step, float speed)
        {
            // Whole-body: hop, lean into speed and turns, lean back in a slide, squash about the feet.
            float hop = Mathf.Pow(Mathf.Sin(step * Mathf.PI), 0.7f) * cfg.bobHeight * runWeight;
            float lean = Mathf.Min(cfg.maxLean, speed * cfg.leanPerSpeed) * (1f - slideBlend) * (1f - airBlend * 0.5f);
            // Backing off, the body stays more upright than it does charging in.
            lean *= Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(-0.2f, 0.4f, Vector3.Dot(leanDir, Forward)));
            lean += cfg.dashLean * dashBlend;
            lean -= cfg.slideLean * slideBlend;
            leaning = Tip(lean);
            float side = Vector3.Dot(smoothAccel, Right);
            float roll = Mathf.Clamp(-side * cfg.turnRollPerAccel, -cfg.maxTurnRoll, cfg.maxTurnRoll) * (1f - slideBlend);
            roll += Mathf.Sin(step * Mathf.PI * 2f) * cfg.stepSway * runWeight * 0.5f;
            roll += Mathf.Sin(time * 1.3f) * cfg.idleSway * (1f - runWeight) * (1f - slideBlend);

            model.localPosition = modelBasePos + Vector3.up * (hop - cfg.slideDrop * slideBlend);
            // Lean and roll stay in the movement frame; the hips turn inside it.
            model.localRotation = Quaternion.Inverse(transform.rotation) * leaning * transform.rotation * Quaternion.Euler(0f, 0f, roll) * HipRot * modelBaseRot;
            float lunge = jolt, most = Mathf.Sin(Mathf.Clamp01(reach) * Mathf.PI) * cfg.reachLean;
            if (Mathf.Abs(lunge) > 0.05f || most > 0.05f)
            {
                var knock = Quaternion.AngleAxis(lunge, joltAxis) * Quaternion.AngleAxis(most, BodyRight);
                model.rotation = knock * model.rotation;
                model.position = transform.position + knock * (model.position - transform.position);
            }
            if (fall > 0f || tend > 0f)
            {
                float busy = tend * (1f + 0.35f * Mathf.Sin(time * 9f));
                var tip = Quaternion.AngleAxis(cfg.fallTilt * over - cfg.fallBounce * Settling(0f, 13f) - 10f * kneel * (1f - tend) + cfg.tendLean * busy, BodyRight);
                model.rotation = tip * model.rotation;
                model.position = transform.position + tip * (model.position - transform.position) + Vector3.up * (cfg.fallRaise * over - cfg.fallKneel * kneel);
            }
            float tall = 1f + squash;
            float wide = 1f / Mathf.Sqrt(Mathf.Max(0.2f, tall));
            model.localScale = Vector3.Scale(modelBaseScale, new Vector3(wide, tall, wide));
        }

        // Tipped this many degrees into the movement, as a turn in the world.
        Quaternion Tip(float degrees) => Quaternion.AngleAxis(degrees, Vector3.Cross(Vector3.up, leanDir.sqrMagnitude > 0.5f ? leanDir : Forward).normalized);
        Quaternion leaning = Quaternion.identity;

        void PoseLegs(float runWeight, float speed01)
        {
            float a = phase * Mathf.PI * 2f;
            float swingL = Mathf.Sin(a) * cfg.legSwing * runWeight;
            float swingR = -swingL;
            float kneeL = Mathf.Max(0f, Mathf.Cos(a)) * cfg.kneeBend * runWeight + 8f * runWeight;
            float kneeR = Mathf.Max(0f, -Mathf.Cos(a)) * cfg.kneeBend * runWeight + 8f * runWeight;

            // Air: straight up, both legs tuck, one a little more. On the run it's a leap: one knee up and the other
            // leg trailing, and then both reach for the ground on the way down.
            float leap = Mathf.Clamp01(speed01 * 1.6f - 0.3f), up = Mathf.Clamp01(0.5f + player.Motor.Vertical / Mathf.Max(1f, cfg.leapFullAt * 2f));
            swingL = Mathf.Lerp(swingL, Mathf.Lerp(cfg.airThigh, Mathf.Lerp(cfg.reachThigh, cfg.leapThigh, up), leap), airBlend);
            swingR = Mathf.Lerp(swingR, Mathf.Lerp(cfg.airThigh * 0.55f, Mathf.Lerp(cfg.reachThigh * -0.4f, -cfg.leapTrail, up), leap), airBlend);
            kneeL = Mathf.Lerp(kneeL, Mathf.Lerp(cfg.airShin, Mathf.Lerp(cfg.reachShin, cfg.leapShin, up), leap), airBlend);
            kneeR = Mathf.Lerp(kneeR, Mathf.Lerp(cfg.airShin * 0.7f, Mathf.Lerp(cfg.reachShin * 1.5f, cfg.leapTrailShin, up), leap), airBlend);

            // Dash: legs scissor apart. Slide: the leg away from the gun goes straight out, the other is tucked.
            swingL = Mathf.Lerp(swingL, cfg.dashLegSpread, dashBlend);
            swingR = Mathf.Lerp(swingR, -cfg.dashLegSpread * 0.8f, dashBlend);
            kneeR = Mathf.Lerp(kneeR, 50f, dashBlend);
            swingR = Mathf.Lerp(swingR, cfg.slideLeadThigh, slideBlend);
            kneeR = Mathf.Lerp(kneeR, 5f, slideBlend);
            swingL = Mathf.Lerp(swingL, cfg.slideTuckThigh, slideBlend);
            kneeL = Mathf.Lerp(kneeL, cfg.slideTuckShin, slideBlend);

            if (fall > 0f || tend > 0f)
            {
                float kick = cfg.fallKick * Settling(0.25f, 9f), much = Mathf.Max(fall, tend);
                (swingL, swingR) = (Mathf.Lerp(swingL, 14f * kneel, much), Mathf.Lerp(swingR, -6f * kneel - 10f * over, much));
                (kneeL, kneeR) = (Mathf.Lerp(kneeL, 96f * kneel + 8f * over, much), Mathf.Lerp(kneeR, 96f * kneel + 22f * over + kick, much));
            }
            Swing(thighL, swingL); Bend(shinL, kneeL);
            Swing(thighR, swingR); Bend(shinR, kneeR);
        }

        // Thigh forward is a negative turn about the character's right axis; knees fold the other way.
        void Swing(Bone b, float forwardDegrees)
        {
            if (!b.Valid) return;
            b.t.localRotation = b.rest;
            b.t.rotation = Quaternion.AngleAxis(-forwardDegrees, BodyRight) * b.t.rotation;
        }

        void Bend(Bone b, float degrees)
        {
            if (!b.Valid) return;
            b.t.localRotation = b.rest;
            b.t.rotation = Quaternion.AngleAxis(degrees, BodyRight) * b.t.rotation;
        }

        void PoseTorso(float speed01, float step, float runWeight, float dt)
        {
            // The twist itself comes from TurnHips; this is the aim relative to the hips.
            float aimYaw = Mathf.DeltaAngle(hipYaw, aimYawWorld);

            if (body.Valid)
            {
                body.t.localRotation = body.rest;
                float bounce = Mathf.Sin(step * Mathf.PI * 2f) * 4f * runWeight;
                body.t.rotation = Quaternion.AngleAxis(twist * (1f - fall), Vector3.up) * Quaternion.AngleAxis(bounce, BodyForward) * body.t.rotation;
            }
            if (head.Valid)
            {
                head.t.localRotation = head.rest;
                // The head stays nearly level however the body tips.
                Quaternion level = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(leaning), cfg.headCounterLean);
                float nod = -squash * 40f;   // nods on landings and footfalls
                float look = (Mathf.Clamp(aimYaw, -110f, 110f) - twist) * cfg.headAimFollow;
                head.t.rotation = Quaternion.AngleAxis(look * (1f - fall), Vector3.up) * level * Quaternion.AngleAxis(nod, BodyRight) * head.t.rotation;
                // Whipped the other way by a hit, and back for a drink.
                if (Mathf.Abs(jolt) > 0.05f) head.t.rotation = Quaternion.AngleAxis(-jolt * 0.9f, joltAxis) * head.t.rotation;
                if (drink > 0f) head.t.rotation = Quaternion.AngleAxis(-cfg.drinkHead * Mathf.SmoothStep(0f, 1f, drink), BodyRight) * head.t.rotation;
                // Thrown back by it, and then lolling to one side.
                if (fall > 0f) head.t.rotation = Quaternion.AngleAxis(-26f * kneel, BodyRight) * Quaternion.AngleAxis(34f * over, head.t.rotation * Quaternion.Inverse(head.rest) * Vector3.up) * head.t.rotation;
            }
        }

        // The tail hangs behind the shoulder and streams out behind the movement, always a little to its own
        // side so it never crosses the body.
        void PoseScarf(float speed, float dt)
        {
            if (!scarf.Valid) return;
            scarf.t.localRotation = scarf.rest;
            Quaternion torso = Quaternion.AngleAxis(hipRel + twist, Vector3.up) * Quaternion.LookRotation(Forward, Vector3.up);
            float stream = Mathf.Clamp01(speed * cfg.scarfLiftPerSpeed / Mathf.Max(1f, cfg.scarfMaxLift));
            Vector3 behind = speed > 0.2f ? -player.Motor.Planar / speed : torso * Vector3.back;
            Vector3 streaming = behind + torso * new Vector3(Mathf.Sign(cfg.scarfPoints.x) * 0.4f, 0f, -0.35f) + Vector3.up * Mathf.Clamp(-player.Motor.Vertical * 0.08f * airBlend, -0.6f, 1.2f);
            // Round its own side of the body and behind, never through the pack or the neck.
            Vector3 outward = torso * Vector3.right * Mathf.Sign(cfg.scarfPoints.x);
            float clear = Vector3.Dot(streaming, outward);
            if (clear < 0.55f) streaming += outward * (0.55f - clear);
            Vector3 want = Vector3.Slerp(torso * cfg.scarfHangs.normalized, streaming.normalized, Mathf.Max(stream, airBlend * 0.6f));
            scarfDir = Vector3.Slerp(scarfDir.sqrMagnitude > 0.5f ? scarfDir : want, want, 1f - Mathf.Exp(-cfg.scarfFollow * dt));
            float flap = Mathf.Sin(time * Mathf.Lerp(cfg.scarfFlapRate * 0.2f, cfg.scarfFlapRate, stream)) * cfg.scarfFlap * (0.25f + 0.75f * stream);
            Vector3 to = Quaternion.AngleAxis(flap, Vector3.Cross(scarfDir, Right).sqrMagnitude > 0.01f ? Vector3.Cross(scarfDir, Right) : Vector3.up) * Quaternion.AngleAxis(flap * 0.7f, Vector3.up) * scarfDir;
            scarf.t.rotation = Quaternion.FromToRotation(scarf.t.rotation * scarfTip, to) * scarf.t.rotation;
        }

        // Antennae and wings: a slow sway, thrown back by speed and flicked by every change of it.
        void PoseLoose(float speed)
        {
            float back = Mathf.Min(cfg.looseMost, speed * cfg.loosePerSpeed + squashVel * -4f);
            for (int i = 0; i < loose.Count; i++)
            {
                var b = loose[i];
                b.t.localRotation = b.rest;
                float sway = Mathf.Sin(time * cfg.looseRate * Mathf.PI * 2f + i * 1.7f) * cfg.looseSway * (1f + speed * 0.1f);
                b.t.rotation = Quaternion.AngleAxis(-back + sway, BodyRight) * Quaternion.AngleAxis(sway * 0.6f, BodyForward) * b.t.rotation;
            }
        }

        void PlaceGun(float dt, float runWeight, float step)
        {
            if (gun == null) return;
            if (!gunHeld())
            {
                // Empty hands: both arms just swing.
                if (gripUpper.Valid && gripFore.Valid && gripHand.Valid) PoseFreeArm(gripUpper, gripFore, gripHand);
                if (supUpper.Valid && supFore.Valid && supHand.Valid) PoseFreeArm(supUpper, supFore, supHand);
                return;
            }
            // Carried in front of the twisted torso, riding the body's bob and squash, swinging back on a spring.
            Quaternion torso = Quaternion.AngleAxis(hipRel + twist, Vector3.up) * Quaternion.LookRotation(Forward, Vector3.up);
            Vector3 lagTarget = Vector3.ClampMagnitude(-smoothAccel * cfg.gunLagPerAccel, cfg.maxGunLag);
            Spring.Step(ref gunLag, ref gunLagVel, lagTarget, cfg.gunSpringStiffness, cfg.gunSpringDamping, dt);

            float hop = Mathf.Pow(Mathf.Sin(step * Mathf.PI), 0.7f) * cfg.bobHeight * runWeight;
            Vector3 hold = Vector3.Scale(holdOffset, model.localScale.y > 0f ? new Vector3(1f, 1f + squash, 1f) : Vector3.one);
            hold.x += Mathf.Max(0f, gun.localScale.x - 1f) * cfg.gunGrowthOut;   // a big gun sits further out, clear of the hood
            // Diving into a dodge, the gun goes with the shoulder.
            Vector3 pos = transform.position + Quaternion.Slerp(Quaternion.identity, leaning, dashBlend * cfg.gunDashFollow) * (torso * hold);
            pos += Vector3.up * ((hop - cfg.slideDrop * slideBlend) * cfg.gunBobFollow + hipDrop);
            pos += gunLag;
            gun.position = pos;
        }

        void SolveArms()
        {
            if (gun == null || !gunHeld()) return;   // empty hands stay where PlaceGun left them
            // The gun's origin is the hand point (the model's grip is lined up there, then the body slides off it).
            Vector3 grip = gun.position;
            if (gripUpper.Valid && gripFore.Valid && gripHand.Valid)
            {
                // The hand never lets go: when the hold point is out of the arm's reach (the aim swung
                // faster than the hips turned, or a dash pose pulled the shoulder away), the gun comes
                // to the hand instead of floating off it.
                Vector3 shoulder = gripUpper.t.position;
                float reach = ((gripFore.t.position - shoulder).magnitude + (gripHand.t.position - gripFore.t.position).magnitude) * 0.98f;
                Vector3 toGrip = grip - shoulder;
                if (toGrip.sqrMagnitude > reach * reach)
                {
                    Vector3 held = shoulder + toGrip.normalized * reach;
                    gun.position += held - grip;
                    grip = held;
                }
                TwoBoneIK(gripUpper.t, gripFore.t, gripHand.t, grip, Hint(gripUpper.t, 1f));
            }
            Vector3 support = gun.TransformPoint(cfg.supportGrip);
            if (!supUpper.Valid || !supFore.Valid || !supHand.Valid) return;
            if (cfg.supportHandOnGun) TwoBoneIK(supUpper.t, supFore.t, supHand.t, support, Hint(supUpper.t, -1f));
            else PoseFreeArm(supUpper, supFore, supHand);
        }

        // The hand that isn't on the gun hangs at its side and swings against the legs as you run.
        // Aimed by direction, so it doesn't depend on how the rig's bone axes point.
        void PoseFreeArm(Bone upper, Bone fore, Bone hand)
        {
            float runWeight = freeArmRun;
            Vector3 bodyPos = body.Valid ? body.t.position : transform.position;
            Vector3 right = body.Valid ? body.t.right : BodyRight;
            Vector3 fwd = body.Valid ? body.t.forward : BodyForward;
            float side = Mathf.Sign(Vector3.Dot(upper.t.position - bodyPos, right) + 1e-4f);

            // With nothing to hold they hang clear of the coat, a little in front, and never quite still.
            float idle = (1f - runWeight) * (1f - airBlend) * (1f - slideBlend) * (1f - dashBlend);
            float spread = gunHeld() ? cfg.freeArmSpread : Mathf.Lerp(cfg.emptyArmRunSpread, cfg.emptyArmSpread + 2.5f * Mathf.Sin(time * 1.7f), idle);
            Vector3 down = Quaternion.AngleAxis(side * spread, fwd) * Vector3.down;   // out, away from the body
            float swing = Mathf.Sin(phase * Mathf.PI * 2f) * cfg.freeArmSwing * runWeight * side;
            if (!gunHeld()) swing += (cfg.emptyArmForward + 3f * Mathf.Sin(time * 1.1f + side)) * idle;
            swing += airBlend * -60f + dashBlend * 50f;   // flung up in the air, back on a dash
            Vector3 dir = Quaternion.AngleAxis(-swing, right) * down;

            fore.t.localRotation = fore.rest;
            upper.t.rotation = Quaternion.FromToRotation(fore.t.position - upper.t.position, dir) * upper.t.rotation;
            // Elbow bends forward, more while running.
            Vector3 elbowAxis = Vector3.Cross(dir, fwd).sqrMagnitude > 1e-6f ? Vector3.Cross(dir, fwd).normalized : right;
            float bend = Mathf.Lerp(cfg.freeArmElbow, cfg.freeArmRunElbow, runWeight);
            Vector3 foreDir = Quaternion.AngleAxis(-bend, elbowAxis) * dir;
            if (Vector3.Dot(foreDir, fwd) < Vector3.Dot(dir, fwd)) foreDir = Quaternion.AngleAxis(bend, elbowAxis) * dir;
            fore.t.rotation = Quaternion.FromToRotation(hand.t.position - fore.t.position, foreDir) * fore.t.rotation;
        }

        // Elbows out to their own side, down and back, in the twisted torso's frame.
        Vector3 Hint(Transform shoulder, float side)
        {
            Vector3 outward = (body.Valid ? body.t.right : BodyRight) * Mathf.Sign(Vector3.Dot(shoulder.position - (body.Valid ? body.t.position : transform.position), BodyRight) + 1e-4f);
            Vector3 h = outward * Mathf.Abs(cfg.elbowHint.x) + Vector3.up * cfg.elbowHint.y + (body.Valid ? body.t.forward : Forward) * cfg.elbowHint.z;
            return shoulder.position + h;
        }

        /// <summary>
        /// Analytic two-bone IK: bends the chain to the right length, swings it at the target,
        /// then turns it about the shoulder-target line so the elbow points at the hint.
        /// </summary>
        static void TwoBoneIK(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            Vector3 ap = a.position, bp = b.position, cp = c.position;
            float lab = (bp - ap).magnitude, lcb = (cp - bp).magnitude;
            if (lab < 1e-5f || lcb < 1e-5f) return;
            float lat = Mathf.Clamp((target - ap).magnitude, 1e-3f, lab + lcb - 1e-3f);

            // 1. Elbow angle.
            float elbowNow = Vector3.Angle(ap - bp, cp - bp);
            float elbowWant = Mathf.Acos(Mathf.Clamp((lab * lab + lcb * lcb - lat * lat) / (2f * lab * lcb), -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 axis = Vector3.Cross(ap - bp, cp - bp);
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(ap - bp, hint - bp);
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.up;
            axis.Normalize();
            b.rotation = Quaternion.AngleAxis(elbowWant - elbowNow, axis) * b.rotation;

            // 2. Point the chain at the target.
            a.rotation = Quaternion.FromToRotation(c.position - ap, target - ap) * a.rotation;

            // 3. Swing the elbow round to face the hint.
            Vector3 line = (target - ap).normalized;
            Vector3 elbowDir = Vector3.ProjectOnPlane(b.position - ap, line);
            Vector3 hintDir = Vector3.ProjectOnPlane(hint - ap, line);
            if (elbowDir.sqrMagnitude > 1e-8f && hintDir.sqrMagnitude > 1e-8f)
                a.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbowDir, hintDir, line), line) * a.rotation;
        }
    }
}
