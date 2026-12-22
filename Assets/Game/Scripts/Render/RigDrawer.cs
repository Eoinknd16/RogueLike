using UnityEngine;
using UnityEngine.Rendering;

namespace Roguelike
{
    /// <summary>What a creature is doing this frame, for posing its limbs.</summary>
    public struct RigPose
    {
        public float time, seed;
        /// <summary>Walk cycle phase (radians, half a turn per step) and how fast it's going, 0..1.</summary>
        public float gait, run;
        /// <summary>Hoppers: 0..1 through the current hop, or below 0 on the ground.</summary>
        public float hop;
        /// <summary>Hoppers: 0..1 crouched ready to jump, and 0..1 just landed.</summary>
        public float crouch, land;
        /// <summary>0..1 open mid-bite.</summary>
        public float bite;
        /// <summary>1 at the moment of a hit, falling to 0.</summary>
        public float hit;
        /// <summary>0..1 eyes wide, just after spotting the player.</summary>
        public float startle;
        public bool awake, fuse;
    }

    /// <summary>
    /// Draws one family's rigged model, cut into rigid pieces (CreatureRig), with GPU instancing.
    /// Each creature's pieces are turned about their joints in code: legs walk or kick, eyes blink and
    /// glance, jaws chomp, pincers snap, tentacles wave, tongues flick. Bones are recognised by name.
    /// </summary>
    public sealed class RigDrawer
    {
        enum Role
        {
            None, LegUpper, LegLower, Eye, EyeStalk, Jaw, JawUpper, Tongue, PincerInner, PincerOuter,
            ClawArm, ClawFore, UpperArm, Forearm, Sway, Tentacle, Wing, Tail, Spark, Segment, Lid, Pulse, Drill, Mouth,
        }

        const int MaxPerCall = 1023;

        readonly CreatureRig rig;
        readonly CreatureAnim a;
        readonly bool hopper;
        readonly int n;
        readonly Role[] role;
        readonly int[] parent, number;
        readonly Vector3[] pivot, stroke, liftAxis;
        readonly float[] side;
        readonly bool[] back;
        readonly Matrix4x4[] local;
        readonly Matrix4x4[][] matrices;
        readonly RenderParams[][] renderParams;
        int count;
        readonly int capacity;

        public RigDrawer(CreatureRig rig, CreatureAnim anim, bool hopper, MaterialFactory mats, int capacity)
        {
            this.rig = rig;
            a = anim;
            this.hopper = hopper;
            this.capacity = Mathf.Max(1, capacity);
            n = rig.parts.Count;
            role = new Role[n];
            parent = new int[n];
            number = new int[n];
            pivot = new Vector3[n];
            stroke = new Vector3[n];
            liftAxis = new Vector3[n];
            side = new float[n];
            back = new bool[n];
            local = new Matrix4x4[n];
            matrices = new Matrix4x4[n][];
            renderParams = new RenderParams[n][];

            float bodyZ = 0f;
            foreach (var p in rig.parts) if (p.bone == "Body") bodyZ = p.pivot.z;

            for (int i = 0; i < n; i++)
            {
                var p = rig.parts[i];
                role[i] = RoleOf(p.bone);
                parent[i] = p.parent;
                pivot[i] = p.pivot;
                side[i] = p.pivot.x >= 0f ? 1f : -1f;
                back[i] = p.pivot.z < bodyZ;
                number[i] = TrailingNumber(p.bone);

                // Positive stroke swings the tip forward; positive lift raises it (see the notes in Pose).
                Vector3 d = p.reach.sqrMagnitude > 1e-8f ? p.reach.normalized : Vector3.down;
                Vector3 s = Vector3.Cross(d, Vector3.forward);
                stroke[i] = s.sqrMagnitude > 0.04f ? s.normalized : Vector3.left * side[i];
                // Hoppers kick straight back however their thighs point.
                if (hopper && (role[i] == Role.LegUpper || role[i] == Role.LegLower)) stroke[i] = Vector3.left;
                Vector3 dh = new Vector3(d.x, 0f, d.z);
                Vector3 l = Vector3.Cross(dh, Vector3.up);
                liftAxis[i] = dh.sqrMagnitude > 0.04f && l.sqrMagnitude > 1e-6f ? l.normalized : Vector3.forward * side[i];

                if (p.mesh == null) continue;
                matrices[i] = new Matrix4x4[Mathf.Max(1, capacity)];
                int subs = Mathf.Min(p.mesh.subMeshCount, p.materials.Length);
                renderParams[i] = new RenderParams[subs];
                for (int sm = 0; sm < subs; sm++)
                    renderParams[i][sm] = new RenderParams(mats.Convert(p.materials[sm]))
                    {
                        shadowCastingMode = ShadowCastingMode.On,
                        receiveShadows = true,
                        worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f),
                    };
            }
        }

        static Role RoleOf(string bone)
        {
            if (bone.StartsWith("LegUpper")) return Role.LegUpper;
            if (bone.StartsWith("LegLower")) return Role.LegLower;
            if (bone.StartsWith("EyeStalk")) return Role.EyeStalk;
            if (bone.StartsWith("Eye")) return Role.Eye;
            if (bone == "JawUpper") return Role.JawUpper;
            if (bone.StartsWith("Jaw") || bone == "Muzzle") return Role.Jaw;
            if (bone == "Tongue") return Role.Tongue;
            if (bone == "Mouth") return Role.Mouth;
            if (bone.StartsWith("PincerInner")) return Role.PincerInner;
            if (bone.StartsWith("PincerOuter")) return Role.PincerOuter;
            if (bone.StartsWith("ClawArm")) return Role.ClawArm;
            if (bone.StartsWith("ClawFore")) return Role.ClawFore;
            if (bone.StartsWith("UpperArm")) return Role.UpperArm;
            if (bone.StartsWith("Forearm")) return Role.Forearm;
            if (bone.StartsWith("Antenna") || bone == "Fuse" || bone == "Flower" || bone == "Cap" || bone == "Head" || bone == "Neck" || bone.StartsWith("Leaves")) return Role.Sway;
            if (bone.StartsWith("Tentacle")) return Role.Tentacle;
            if (bone.StartsWith("Wing")) return Role.Wing;
            if (bone == "Tail") return Role.Tail;
            if (bone == "Spark") return Role.Spark;
            if (bone.StartsWith("WormSegment")) return Role.Segment;
            if (bone == "Lid") return Role.Lid;
            if (bone == "Cells") return Role.Pulse;
            if (bone == "Drill") return Role.Drill;
            return Role.None;
        }

        static int TrailingNumber(string s)
        {
            int end = s.Length, start = end;
            while (start > 0 && char.IsDigit(s[start - 1])) start--;
            return start < end ? int.Parse(s.Substring(start)) : 0;
        }

        public void Clear() => count = 0;

        /// <summary>Adds one creature. <paramref name="model"/> places the model's origin in the world.</summary>
        public void Add(in Matrix4x4 model, in RigPose p)
        {
            if (count >= capacity) return;
            for (int i = 0; i < n; i++)
            {
                Matrix4x4 own = Pose(i, p);
                local[i] = parent[i] >= 0 ? local[parent[i]] * own : own;
                if (matrices[i] != null) matrices[i][count] = model * local[i];
            }
            count++;
        }

        /// <param name="camera">Only this camera draws them (null: every camera). For preview renders.</param>
        public void Draw(Camera camera = null)
        {
            if (count == 0) return;
            for (int i = 0; i < n; i++)
            {
                if (matrices[i] == null) continue;
                var mesh = rig.parts[i].mesh;
                var rps = renderParams[i];
                if (camera != null) for (int sm = 0; sm < rps.Length; sm++) rps[sm].camera = camera;
                for (int sm = 0; sm < rps.Length; sm++)
                    for (int start = 0; start < count; start += MaxPerCall)
                        Graphics.RenderMeshInstanced(rps[sm], mesh, sm, matrices[i], Mathf.Min(MaxPerCall, count - start), start);
            }
        }

        // Turn (and stretch) about the joint: T(pivot) * R * S * T(-pivot).
        Matrix4x4 About(int i, Quaternion r, Vector3 s)
        {
            Vector3 pv = pivot[i];
            return Matrix4x4.TRS(pv, r, s) * Matrix4x4.Translate(-pv);
        }

        Matrix4x4 About(int i, Quaternion r) => About(i, r, Vector3.one);

        // Smooth 0..1 pulse lasting `length` seconds, repeating every `every` seconds (staggered per creature).
        static float Every(float time, float every, float length, float offset)
        {
            float u = Mathf.Repeat(time + offset, every);
            return u < length ? Mathf.Sin(Mathf.PI * u / length) : 0f;
        }

        // Hops between random values in -1..1, `rate` times a second, easing between them.
        static float Glance(float time, float rate, float offset)
        {
            float t = time * rate + offset;
            float k = Mathf.Floor(t);
            float from = Hash(k), to = Hash(k + 1f);
            float u = Mathf.Clamp01((t - k) * 4f);   // a quick dart, then hold
            return Mathf.Lerp(from, to, u * u * (3f - 2f * u));
        }

        static float Hash(float k) => Mathf.Repeat(Mathf.Sin(k * 12.9898f) * 43758.5453f, 1f) * 2f - 1f;

        Matrix4x4 Pose(int i, in RigPose p)
        {
            float t = p.time, sd = p.seed + number[i] * 0.7f;
            float hunting = p.awake ? 1f : 0.35f;
            switch (role[i])
            {
                case Role.LegUpper:
                {
                    if (hopper)
                    {
                        // Back legs kick out behind in the air; front legs reach for the landing.
                        // Everything folds up in the crouch and again on landing.
                        float air = p.hop >= 0f ? Mathf.Sin(Mathf.PI * Mathf.Min(1f, p.hop * 1.4f)) : 0f;
                        float fold = Mathf.Max(p.crouch, p.land) * a.hopFold;
                        float swing = back[i] ? -air * a.hopKick * 0.8f + fold : air * a.hopReach - fold * 0.5f;
                        float idle = Mathf.Sin(t * 1.3f + sd) * 2f;
                        return About(i, Quaternion.AngleAxis(swing + idle, stroke[i]));
                    }
                    // Alternate legs: neighbours and opposite sides are half a step apart.
                    float off = ((number[i] + (side[i] < 0f ? 1 : 0)) & 1) * Mathf.PI;
                    float ph = p.gait + off;
                    float sw = Mathf.Sin(ph) * a.legSwing * p.run;
                    float lift = Mathf.Max(0f, Mathf.Cos(ph)) * a.legLift * p.run;
                    float fidget = Mathf.Sin(t * 0.9f + sd) * 3f * (1f - p.run);
                    return About(i, Quaternion.AngleAxis(sw + fidget, stroke[i]) * Quaternion.AngleAxis(lift, liftAxis[i]));
                }
                case Role.LegLower:
                {
                    if (hopper)
                    {
                        float air = p.hop >= 0f ? Mathf.Sin(Mathf.PI * Mathf.Min(1f, p.hop * 1.4f)) : 0f;
                        float bend = back[i] ? -air * a.hopKick + Mathf.Max(p.crouch, p.land) * a.kneeBend * 0.5f : -air * a.kneeBend * 0.5f;
                        return About(i, Quaternion.AngleAxis(bend, stroke[i]));
                    }
                    float off = ((number[i] + (side[i] < 0f ? 1 : 0)) & 1) * Mathf.PI;
                    float knee = Mathf.Max(0f, Mathf.Cos(p.gait + off)) * a.kneeBend * p.run;
                    return About(i, Quaternion.AngleAxis(knee, liftAxis[i]));
                }
                case Role.Eye:
                {
                    // Blink, squint when hurt, widen on spotting the player, glance about.
                    float blink = Every(t, a.blinkEvery * (0.75f + 0.5f * Mathf.Repeat(sd * 0.37f, 1f)), a.blinkTime, sd * 2.1f);
                    float open = (1f - blink * 0.92f) * (1f - p.hit * 0.6f);
                    float wide = 1f + p.startle * a.eyeWiden;
                    float yaw = Glance(t, a.eyeDartRate, sd * 3f) * a.eyeDart * (p.awake ? 0.6f : 1f);
                    float pitch = Glance(t, a.eyeDartRate * 0.7f, sd * 5f + 9f) * a.eyeDart * 0.4f;
                    return About(i, Quaternion.Euler(pitch, yaw, 0f), new Vector3(wide, open * wide, wide));
                }
                case Role.EyeStalk:
                {
                    float w = Mathf.Sin(t * a.partSwayRate * 2.3f * Mathf.PI * 2f + sd);
                    return About(i, Quaternion.Euler(w * a.partSway, 0f, Mathf.Cos(t * 1.7f + sd) * a.partSway * side[i]),
                        new Vector3(1f, 1f + p.startle * a.eyeWiden, 1f));
                }
                case Role.Jaw:
                {
                    float chat = (0.5f + 0.5f * Mathf.Sin(t * a.jawChatterRate * Mathf.PI * 2f + sd)) * a.jawChatter * hunting;
                    return About(i, Quaternion.AngleAxis(chat + p.bite * a.biteOpen, Vector3.right));
                }
                case Role.JawUpper:
                {
                    float chat = (0.5f + 0.5f * Mathf.Sin(t * a.jawChatterRate * Mathf.PI * 2f + sd)) * a.jawChatter * hunting;
                    return About(i, Quaternion.AngleAxis(-(chat + p.bite * a.biteOpen) * 0.4f, Vector3.right));
                }
                case Role.Mouth:
                {
                    // A mouth modelled into the body: it gapes and gulps instead of hinging.
                    float chat = (0.5f + 0.5f * Mathf.Sin(t * a.jawChatterRate * Mathf.PI * 2f + sd)) * hunting;
                    float open = chat * a.jawChatter / 60f + p.bite * a.biteOpen / 60f;
                    return About(i, Quaternion.identity, new Vector3(1f + open * 0.35f, 0.82f + open, 1f));
                }
                case Role.Tongue:
                {
                    // Flicks out now and then, and lashes out on every bite.
                    float flick = Mathf.Max(Every(t, a.tongueEvery * (0.7f + 0.6f * Mathf.Repeat(sd * 0.53f, 1f)), a.tongueTime, sd * 4f), p.bite);
                    float stretch = 1f + flick * a.tongueFlick;
                    return About(i, Quaternion.AngleAxis(flick * 12f, Vector3.right), new Vector3(1f, 1f + flick * 0.3f, stretch));
                }
                case Role.PincerInner:
                case Role.PincerOuter:
                {
                    float snap = Mathf.Max(p.bite, Every(t, 1.6f, 0.25f, sd) * hunting);
                    float dir = role[i] == Role.PincerOuter ? 1f : -1f;
                    return About(i, Quaternion.AngleAxis(snap * a.clawSnap * dir * side[i], Vector3.up));
                }
                case Role.ClawArm:
                {
                    float sw = Mathf.Sin(p.gait + Mathf.PI) * a.armSwing * 0.5f * p.run;
                    float raise = a.clawRaise * (p.awake ? 1f : 0.2f) + p.bite * a.clawRaise;
                    return About(i, Quaternion.AngleAxis(sw, Vector3.up * side[i]) * Quaternion.AngleAxis(raise, liftAxis[i]));
                }
                case Role.ClawFore:
                {
                    float pinch = p.bite * a.clawRaise + Mathf.Sin(t * 1.1f + sd) * 4f;
                    return About(i, Quaternion.AngleAxis(-pinch, Vector3.up * side[i]));
                }
                case Role.UpperArm:
                {
                    float sw = Mathf.Sin(p.gait + Mathf.PI * (side[i] > 0f ? 1f : 0f)) * a.armSwing * p.run;
                    float idle = Mathf.Sin(t * 1.2f + sd) * a.armSwing * 0.25f;
                    float flail = p.bite * a.armSwing * 1.5f;
                    return About(i, Quaternion.AngleAxis(sw + idle, Vector3.right) * Quaternion.AngleAxis(flail, liftAxis[i]));
                }
                case Role.Forearm:
                {
                    float bend = (0.5f + 0.5f * Mathf.Sin(p.gait)) * a.armSwing * 0.6f * p.run + p.bite * a.armSwing;
                    return About(i, Quaternion.AngleAxis(-bend, Vector3.right));
                }
                case Role.Sway:
                {
                    float rate = a.partSwayRate * (p.fuse ? 4f : 1f);
                    float amt = a.partSway * (p.fuse ? 2f : 1f);
                    float x = Mathf.Sin(t * rate * Mathf.PI * 2f + sd) * amt - p.run * amt * 0.5f;
                    float z = Mathf.Sin(t * rate * 1.37f * Mathf.PI * 2f + sd * 1.9f) * amt;
                    return About(i, Quaternion.Euler(x, 0f, z));
                }
                case Role.Tentacle:
                {
                    float ph = t * a.tentacleRate * Mathf.PI * 2f + number[i] * 1.1f + p.seed;
                    float x = Mathf.Sin(ph) * a.tentacleSway - p.run * a.tentacleDrag;
                    float z = Mathf.Cos(ph * 0.8f) * a.tentacleSway * 0.7f;
                    return About(i, Quaternion.Euler(x, 0f, z));
                }
                case Role.Wing:
                {
                    float flap = Mathf.Sin(t * a.wingRate * Mathf.PI * 2f + p.seed) * a.wingFlap * (0.3f + 0.7f * Mathf.Max(p.run, p.awake ? 0.5f : 0f));
                    return About(i, Quaternion.AngleAxis(flap, liftAxis[i]));
                }
                case Role.Tail:
                    return About(i, Quaternion.AngleAxis(Mathf.Sin(t * a.tailRate * Mathf.PI * 2f * (1f + p.run) + sd) * a.tailWag, Vector3.up));
                case Role.Spark:
                {
                    float f = 1f + (0.25f + Mathf.Abs(Mathf.Sin(t * 23f + sd)) * 0.35f) * (p.fuse ? 1.6f : 0.6f);
                    return About(i, Quaternion.AngleAxis(t * 400f, Vector3.up), new Vector3(f, f, f));
                }
                case Role.Segment:
                {
                    float w = Mathf.Sin(t * 2.2f * (0.4f + p.run) - number[i] * 0.9f + p.seed) * a.segmentWave;
                    return About(i, Quaternion.AngleAxis(w, Vector3.up));
                }
                case Role.Lid:
                {
                    float peek = Every(t, 3.2f, 1.1f, sd) * a.lidOpen * (p.awake ? 1f : 0.5f) + p.bite * a.lidOpen * 1.5f;
                    return About(i, Quaternion.AngleAxis(-peek, Vector3.right));
                }
                case Role.Pulse:
                {
                    float f = 1f + Mathf.Sin(t * 2.4f + sd) * 0.08f;
                    return About(i, Quaternion.identity, new Vector3(f, f, f));
                }
                case Role.Drill:
                    return About(i, Quaternion.AngleAxis(t * a.drillSpin * (p.awake ? 1f : 0.2f), Vector3.forward));
                default:
                    return Matrix4x4.identity;
            }
        }
    }
}
