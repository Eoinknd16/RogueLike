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
        PlayerController player;
        PlayerConfig playerCfg;
        Transform model;          // the spawned body model; origin at the feet
        Transform gun;
        Vector3 holdOffset;
        Transform gunGrip;

        Vector3 modelBasePos;
        Quaternion modelBaseRot;
        Vector3 modelBaseScale;

        Bone body, head, scarf, thighL, shinL, thighR, shinR;
        Bone gripUpper, gripFore, gripHand, supUpper, supFore, supHand;

        float phase;              // 0..1 over one stride
        float lastStep;
        float squash, squashVel;  // + stretches tall, - squashes flat
        float airBlend, slideBlend, dashBlend;
        float twist;              // torso yaw relative to the hips, degrees
        float hipYaw;             // world yaw of the hips; leaves the facing only when the aim is past the twist limit
        float hipRel;             // hip yaw relative to the facing, degrees
        float aimYawWorld;
        bool hipInit;
        float time;
        bool wasGrounded = true;
        float lastVertical;
        Vector3 lastPlanar;
        Vector3 smoothAccel;
        Vector3 gunLag, gunLagVel;

        struct Bone
        {
            public Transform t;
            public Quaternion rest;
            public bool Valid => t != null;
        }

        public void Init(CharacterAnimConfig config, PlayerController controller, PlayerConfig pc, Transform bodyModel, GunController gunController)
        {
            cfg = config;
            player = controller;
            playerCfg = pc;
            model = bodyModel;
            gun = gunController != null ? gunController.transform : null;
            holdOffset = gunController != null ? gunController.HoldOffset : Vector3.zero;
            if (gun != null) gunGrip = FindDeep(gun, "Socket_Grip");

            modelBasePos = model.localPosition;
            modelBaseRot = model.localRotation;
            modelBaseScale = model.localScale;

            body = Find(cfg.body); head = Find(cfg.head); scarf = Find(cfg.scarf);
            thighL = Find(cfg.thighL); shinL = Find(cfg.shinL);
            thighR = Find(cfg.thighR); shinR = Find(cfg.shinR);
            gripUpper = Find(cfg.gripUpperArm); gripFore = Find(cfg.gripForearm); gripHand = Find(cfg.gripHand);
            supUpper = Find(cfg.supportUpperArm); supFore = Find(cfg.supportForearm); supHand = Find(cfg.supportHand);

            // The clips are replaced entirely.
            foreach (var a in model.GetComponentsInChildren<Animator>()) a.enabled = false;
            player.Motor.Jumped += () => squashVel += cfg.jumpStretch;
            lastPlanar = Vector3.zero;
        }

        Bone Find(string boneName)
        {
            var t = string.IsNullOrEmpty(boneName) ? null : FindDeep(model, boneName);
            if (t == null && !string.IsNullOrEmpty(boneName)) Debug.LogWarning($"Character animation: no bone named '{boneName}'.");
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
            float dt = Mathf.Max(Time.deltaTime, 1e-5f);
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

            // Stride phase and footfalls. Moving backwards relative to the hips runs the cycle backwards: a backpedal.
            float runWeight = speed01 * (1f - airBlend) * (1f - slideBlend);
            float along = Vector3.Dot(planar, HipRot * Forward);
            float stepDir = along < -0.25f * speed ? -1f : 1f;
            if (grounded && !sliding) phase = Mathf.Repeat(phase + stepDir * Mathf.Min(speed / cfg.strideLength, cfg.maxStrideRate) * dt, 1f);
            float step = Mathf.Repeat(phase * 2f, 1f);
            if (step < lastStep && runWeight > 0.3f) squashVel -= cfg.stepSquash * runWeight;
            lastStep = step;

            // Squash and stretch spring, with dash stretch and breathing as its rest target.
            float target = cfg.dashStretch * dashBlend + Mathf.Sin(time * cfg.breathRate * Mathf.PI * 2f) * cfg.breathSquash * (1f - speed01);
            squashVel += (-(squash - target) * cfg.springStiffness - squashVel * cfg.springDamping) * dt;
            squash = Mathf.Clamp(squash + squashVel * dt, -cfg.maxSquash, cfg.maxSquash);

            PoseModel(runWeight, step, speed);
            PoseLegs(runWeight);
            PoseTorso(speed01, step, runWeight, dt);
            PoseScarf(speed);
            PlaceGun(dt, runWeight, step);
            SolveArms();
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
            float facing = Yaw(Forward);
            aimYawWorld = facing;
            if (gun != null)
            {
                Vector3 aim = Vector3.ProjectOnPlane(gun.forward, Vector3.up);
                if (aim.sqrMagnitude > 1e-4f) aimYawWorld = Yaw(aim);
            }
            float target = aimYawWorld + Mathf.Clamp(Mathf.DeltaAngle(aimYawWorld, facing), -cfg.maxTwist, cfg.maxTwist);
            if (!hipInit) { hipYaw = target; hipInit = true; }
            hipYaw = Mathf.MoveTowardsAngle(hipYaw, target, cfg.twistSpeed * dt);
            hipRel = Mathf.DeltaAngle(facing, hipYaw);
            twist = Mathf.Clamp(Mathf.DeltaAngle(hipYaw, aimYawWorld), -cfg.maxTwist, cfg.maxTwist);
        }

        void PoseModel(float runWeight, float step, float speed)
        {
            // Whole-body: hop, lean into speed and turns, lean back in a slide, squash about the feet.
            float hop = Mathf.Pow(Mathf.Sin(step * Mathf.PI), 0.7f) * cfg.bobHeight * runWeight;
            float lean = Mathf.Min(cfg.maxLean, speed * cfg.leanPerSpeed) * (1f - slideBlend) * (1f - airBlend * 0.5f);
            lean += cfg.dashLean * dashBlend;
            lean -= cfg.slideLean * slideBlend;
            float side = Vector3.Dot(smoothAccel, Right);
            float roll = Mathf.Clamp(-side * cfg.turnRollPerAccel, -cfg.maxTurnRoll, cfg.maxTurnRoll) * (1f - slideBlend);
            roll += Mathf.Sin(step * Mathf.PI * 2f) * cfg.stepSway * runWeight * 0.5f;
            roll += Mathf.Sin(time * 1.3f) * cfg.idleSway * (1f - runWeight) * (1f - slideBlend);

            model.localPosition = modelBasePos + Vector3.up * (hop - cfg.slideDrop * slideBlend);
            // Lean and roll stay in the movement frame; the hips turn inside it.
            model.localRotation = Quaternion.Euler(lean, 0f, roll) * HipRot * modelBaseRot;
            float tall = 1f + squash;
            float wide = 1f / Mathf.Sqrt(Mathf.Max(0.2f, tall));
            model.localScale = Vector3.Scale(modelBaseScale, new Vector3(wide, tall, wide));
        }

        void PoseLegs(float runWeight)
        {
            float a = phase * Mathf.PI * 2f;
            float swingL = Mathf.Sin(a) * cfg.legSwing * runWeight;
            float swingR = -swingL;
            float kneeL = Mathf.Max(0f, Mathf.Cos(a)) * cfg.kneeBend * runWeight + 8f * runWeight;
            float kneeR = Mathf.Max(0f, -Mathf.Cos(a)) * cfg.kneeBend * runWeight + 8f * runWeight;

            // Air: tuck both legs up, one a little more, rising or falling.
            swingL = Mathf.Lerp(swingL, cfg.airThigh, airBlend);
            swingR = Mathf.Lerp(swingR, cfg.airThigh * 0.55f, airBlend);
            kneeL = Mathf.Lerp(kneeL, cfg.airShin, airBlend);
            kneeR = Mathf.Lerp(kneeR, cfg.airShin * 0.7f, airBlend);

            // Dash: legs scissor apart. Slide: lead leg straight out, the other tucked.
            swingL = Mathf.Lerp(swingL, cfg.dashLegSpread, dashBlend);
            swingR = Mathf.Lerp(swingR, -cfg.dashLegSpread * 0.8f, dashBlend);
            kneeR = Mathf.Lerp(kneeR, 50f, dashBlend);
            swingL = Mathf.Lerp(swingL, cfg.slideLeadThigh, slideBlend);
            kneeL = Mathf.Lerp(kneeL, 5f, slideBlend);
            swingR = Mathf.Lerp(swingR, cfg.slideTuckThigh, slideBlend);
            kneeR = Mathf.Lerp(kneeR, cfg.slideTuckShin, slideBlend);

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
                body.t.rotation = Quaternion.AngleAxis(twist, Vector3.up) * Quaternion.AngleAxis(bounce, BodyForward) * body.t.rotation;
            }
            if (head.Valid)
            {
                head.t.localRotation = head.rest;
                float counter = -(Mathf.Min(cfg.maxLean, player.Motor.Speed * cfg.leanPerSpeed) - cfg.slideLean * slideBlend) * cfg.headCounterLean;
                float nod = -squash * 40f;   // nods on landings and footfalls
                float look = (Mathf.Clamp(aimYaw, -110f, 110f) - twist) * cfg.headAimFollow;
                head.t.rotation = Quaternion.AngleAxis(look, Vector3.up) * Quaternion.AngleAxis(counter + nod, BodyRight) * head.t.rotation;
            }
        }

        void PoseScarf(float speed)
        {
            if (!scarf.Valid) return;
            scarf.t.localRotation = scarf.rest;
            float lift = Mathf.Min(cfg.scarfMaxLift, speed * cfg.scarfLiftPerSpeed + airBlend * 25f);
            float flap = Mathf.Sin(time * cfg.scarfFlapRate) * cfg.scarfFlap * (0.3f + Mathf.Clamp01(speed / 6f));
            scarf.t.rotation = Quaternion.AngleAxis(flap, Vector3.up) * Quaternion.AngleAxis(lift, Right) * scarf.t.rotation;
        }

        void PlaceGun(float dt, float runWeight, float step)
        {
            if (gun == null) return;
            // Carried in front of the twisted torso, riding the body's bob and squash, swinging back on a spring.
            Quaternion torso = Quaternion.AngleAxis(hipRel + twist, Vector3.up) * Quaternion.LookRotation(Forward, Vector3.up);
            Vector3 lagTarget = Vector3.ClampMagnitude(-smoothAccel * cfg.gunLagPerAccel, cfg.maxGunLag);
            gunLagVel += ((lagTarget - gunLag) * cfg.gunSpringStiffness - gunLagVel * cfg.gunSpringDamping) * dt;
            gunLag += gunLagVel * dt;

            float hop = Mathf.Pow(Mathf.Sin(step * Mathf.PI), 0.7f) * cfg.bobHeight * runWeight;
            Vector3 hold = Vector3.Scale(holdOffset, model.localScale.y > 0f ? new Vector3(1f, 1f + squash, 1f) : Vector3.one);
            Vector3 pos = transform.position + torso * hold;
            pos += Vector3.up * ((hop - cfg.slideDrop * slideBlend) * cfg.gunBobFollow);
            pos += gunLag;
            gun.position = pos;
        }

        void SolveArms()
        {
            if (gun == null) return;
            Vector3 grip = gunGrip != null ? gunGrip.position : gun.position;
            Vector3 support = gun.TransformPoint(cfg.supportGrip);
            if (gripUpper.Valid && gripFore.Valid && gripHand.Valid) TwoBoneIK(gripUpper.t, gripFore.t, gripHand.t, grip, Hint(gripUpper.t, 1f));
            if (supUpper.Valid && supFore.Valid && supHand.Valid) TwoBoneIK(supUpper.t, supFore.t, supHand.t, support, Hint(supUpper.t, -1f));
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
