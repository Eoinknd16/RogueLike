using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The living gun. A shared body with named sockets that mutation parts snap onto.
    /// Visuals only: it aims at whatever GunSim targets. Firing lives in GunSim.
    /// </summary>
    public class GunController : MonoBehaviour
    {
        GunConfig cfg;
        HordeSim horde;
        Transform holder;
        readonly Dictionary<string, Transform> sockets = new();
        float baseScale = 1f;
        float gulpAmount, gulpDuration, gulpLeft;
        Transform muzzle;
        Vector3 aimDirection = Vector3.forward;
        MaterialFactory materials;
        readonly List<GameObject> mutationParts = new();
        GameObject bodyModel;
        readonly Dictionary<string, GameObject> modules = new();

        GunSim sim;

        public void Init(GunConfig config, HordeSim hordeSim, GunSim gunSim, Transform player, MaterialFactory mats)
        {
            cfg = config;
            horde = hordeSim;
            sim = gunSim;
            holder = player;
            materials = mats;

            var model = cfg.model.Spawn(transform, "Body Model");
            mats.Convert(model);
            bodyModel = model;
            if (model != null)
            {
                // Put the model's grip on the gun's origin, so the hold offset is where the hand is.
                var grip = FindChild(model.transform, "Socket_Grip");
                if (grip != null) model.transform.position += transform.position - grip.position;
            }
            else
            {
                foreach (var part in cfg.parts)
                {
                    var t = mats.Primitive(part.shape, part.color, transform, part.name, keepCollider: false).transform;
                    t.localPosition = part.offset;
                    t.localScale = part.scale;
                }
            }

            foreach (var socket in cfg.sockets)
            {
                var t = new GameObject($"Socket {socket.name}").transform;
                t.SetParent(transform, false);
                t.localPosition = socket.localPosition;
                // A "Socket_<name>" empty in the model overrides the position from data.
                var marker = model != null ? FindChild(model.transform, "Socket_" + socket.name) : null;
                if (marker != null) t.localPosition = transform.InverseTransformPoint(marker.position);
                sockets[socket.name] = t;
            }

            if (!sockets.TryGetValue(cfg.muzzleSocket, out muzzle))
            {
                Debug.LogError($"Gun has no socket named '{cfg.muzzleSocket}' for the muzzle. Firing from the gun's centre.");
                muzzle = transform;
            }

            if (model != null) InitRig(model.transform);

            aimDirection = holder.forward;
            UpdatePose(0f);
        }

        // ---------- rig: idle clip, tongue and jaw ----------

        Transform tongue, jawUpper, jawLower;
        Quaternion jawUpperRestRot, jawLowerRestRot;
        // The tongue bone is re-parented under this pivot, placed at the base of the tongue mesh
        // with +Z along it, so stretching only ever pushes the tongue forward out of the mouth.
        Transform tonguePivot;
        Quaternion tonguePivotRestRot;
        float tongueRestLength;      // world length at rest, at the scale when measured
        float tongueRestLossy;       // pivot parent's lossy scale when measured
        float tongueWobbleTime;
        bool tongueOut;
        Vector3 tongueTip;
        float jawOpen;               // 0 closed .. 1 open

        /// <summary>True when the gun model has a tongue bone, so the model draws the tongue itself.</summary>
        public bool HasTongueRig => tongue != null && tongueRestLength > 0f;

        /// <summary>Tells the rig where the tongue is this frame. Applied in LateUpdate.</summary>
        public void SetTongue(bool isOut, Vector3 tip)
        {
            tongueOut = isOut;
            tongueTip = tip;
        }

        void InitRig(Transform root)
        {
            tongue = string.IsNullOrEmpty(cfg.tongueBone) ? null : FindChild(root, cfg.tongueBone);
            jawUpper = string.IsNullOrEmpty(cfg.jawUpperBone) ? null : FindChild(root, cfg.jawUpperBone);
            jawLower = string.IsNullOrEmpty(cfg.jawLowerBone) ? null : FindChild(root, cfg.jawLowerBone);
            if (jawUpper != null) jawUpperRestRot = jawUpper.localRotation;
            if (jawLower != null) jawLowerRestRot = jawLower.localRotation;
            if (tongue == null) return;

            if (!MeasureTongue(root, tongue, out Vector3 basePoint, out Vector3 dir, out float length))
            {
                Debug.LogWarning($"Gun model: no vertices are weighted to the '{cfg.tongueBone}' bone, so the tongue can't stretch.");
                return;
            }
            tonguePivot = new GameObject("Tongue Pivot").transform;
            tonguePivot.SetParent(tongue.parent, false);
            tonguePivot.SetPositionAndRotation(basePoint, Quaternion.LookRotation(dir, transform.up));
            tongue.SetParent(tonguePivot, true);
            tonguePivotRestRot = tonguePivot.localRotation;
            tongueRestLength = length;
            tongueRestLossy = tonguePivot.parent.lossyScale.x;
        }

        // Finds which way the tongue mesh actually points: from the bone to its farthest vertex.
        // The base is the rearmost vertex along that line, the length is the span to the tip.
        // Doesn't trust the bone's axes; Blender rigs point them anywhere.
        static bool MeasureTongue(Transform root, Transform bone, out Vector3 basePoint, out Vector3 dir, out float length)
        {
            basePoint = bone.position; dir = Vector3.forward; length = 0f;
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                int boneIndex = System.Array.IndexOf(smr.bones, bone);
                if (boneIndex < 0) continue;
                var weights = smr.sharedMesh.boneWeights;
                var posed = new Mesh();
                smr.BakeMesh(posed, true);
                var verts = posed.vertices;
                var toWorld = smr.transform.localToWorldMatrix;
                for (int v = 0; v < verts.Length && v < weights.Length; v++)
                    if (weights[v].boneIndex0 == boneIndex && weights[v].weight0 >= 0.5f)
                        points.Add(toWorld.MultiplyPoint3x4(verts[v]));
                Destroy(posed);
            }
            if (points.Count == 0) return false;

            Vector3 far = bone.position; float farDist = 0f;
            foreach (var p in points)
            {
                float d = (p - bone.position).sqrMagnitude;
                if (d > farDist) { farDist = d; far = p; }
            }
            if (farDist < 1e-8f) return false;
            dir = (far - bone.position).normalized;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in points)
            {
                float t = Vector3.Dot(p - bone.position, dir);
                lo = Mathf.Min(lo, t); hi = Mathf.Max(hi, t);
            }
            basePoint = bone.position + dir * lo;
            length = hi - lo;
            return length > 1e-4f;
        }

        void AnimateRig(float dt)
        {
            if (bodyModel == null) return;

            // Back to rest, then the idle clip, then gameplay overrides on top.
            if (tonguePivot != null) { tonguePivot.localRotation = tonguePivotRestRot; tonguePivot.localScale = Vector3.one; }
            if (jawUpper != null) jawUpper.localRotation = jawUpperRestRot;
            if (jawLower != null) jawLower.localRotation = jawLowerRestRot;
            if (cfg.idleClip != null && cfg.idleClip.length > 0f)
                cfg.idleClip.SampleAnimation(bodyModel, Time.time % cfg.idleClip.length);

            jawOpen = Mathf.MoveTowards(jawOpen, tongueOut ? 1f : 0f, cfg.jawOpenSpeed * dt);
            if (jawOpen > 0f)
            {
                // Pitch about the gun's right axis: negative tips the upper jaw up, positive the lower jaw down.
                float a = cfg.jawOpenDegrees * jawOpen;
                if (jawUpper != null) jawUpper.rotation = Quaternion.AngleAxis(-a, transform.right) * jawUpper.rotation;
                if (jawLower != null) jawLower.rotation = Quaternion.AngleAxis(a, transform.right) * jawLower.rotation;
            }

            if (tongueOut && HasTongueRig)
            {
                Vector3 d = tongueTip - tonguePivot.position;
                float dist = d.magnitude;
                if (dist > 1e-3f)
                {
                    // A little whip-like wiggle while it's out, so it reads as alive, not a stick.
                    tongueWobbleTime += dt;
                    float wobble = Mathf.Sin(tongueWobbleTime * 28f) * 6f;
                    tonguePivot.rotation = Quaternion.LookRotation(d / dist, transform.up) * Quaternion.Euler(0f, wobble, wobble * 0.5f);
                    // The pivot's parent is scaled (rig units, gun growth), so undo that for the length.
                    float restNow = tongueRestLength * (tonguePivot.parent.lossyScale.x / tongueRestLossy);
                    float stretch = Mathf.Max(1f, dist / restNow);
                    float thick = cfg.tongueThickness;
                    tonguePivot.localScale = new Vector3(thick, thick, stretch);
                }
            }
            else tongueWobbleTime = 0f;
        }

        GameObject FindModule(string moduleName)
        {
            if (bodyModel == null || string.IsNullOrEmpty(moduleName)) return null;
            if (!modules.TryGetValue(moduleName, out var go))
            {
                go = FindChild(bodyModel.transform, moduleName)?.gameObject;
                modules[moduleName] = go;  // Caches misses too.
            }
            return go;
        }

        static Transform FindChild(Transform root, string childName)
        {
            Transform suffixed = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == childName) return t;
                // Blender exports can add a ".001"-style suffix (e.g. Jaw_Mesh.005). Exact names win.
                if (suffixed == null && t.name.StartsWith(childName + ".")) suffixed = t;
            }
            return suffixed;
        }

        /// <summary>Attachment point for mutation parts. Null if the socket doesn't exist.</summary>
        public Transform GetSocket(string socketName) => sockets.TryGetValue(socketName, out var t) ? t : null;

        public Vector3 MuzzlePosition => muzzle.position;
        /// <summary>Where the grip sits relative to the player, before any torso twist or bob.</summary>
        public Vector3 HoldOffset => cfg.holdOffset;

        /// <summary>
        /// Rebuilds the mutation parts on the sockets and resizes the gun for the current levels.
        /// Called whenever any mutation level changes.
        /// </summary>
        public void ApplyMutations(MutationSystem mutations)
        {
            foreach (var go in mutationParts) Destroy(go);
            mutationParts.Clear();

            // Module meshes built into the gun model: hide every one a mutation owns, then show
            // the unlocked ones below.
            for (int m = 0; m < mutations.Count; m++)
                foreach (var mp in mutations.Config(m).parts)
                    if (FindModule(mp.bodyModule) is { } hidden) hidden.SetActive(false);

            for (int m = 0; m < mutations.Count; m++)
            {
                int level = mutations.Level(m);
                if (level <= 0) continue;
                foreach (var mp in mutations.Config(m).parts)
                {
                    if (mp.level > level || (mp.lastLevel > 0 && level > mp.lastLevel)) continue;
                    if (!string.IsNullOrEmpty(mp.bodyModule))
                    {
                        var module = FindModule(mp.bodyModule);
                        if (module != null) { module.SetActive(true); continue; }
                        Debug.LogWarning($"{mutations.Config(m).displayName}: gun model has no part named '{mp.bodyModule}'. Using the socket part instead.");
                    }
                    var socket = GetSocket(mp.socket);
                    if (socket == null)
                    {
                        Debug.LogWarning($"{mutations.Config(m).displayName}: no gun socket named '{mp.socket}'.");
                        continue;
                    }
                    var go = mp.model.Spawn(socket, mp.part.name);
                    materials.Convert(go);
                    if (go == null)
                    {
                        go = materials.Primitive(mp.part.shape, mp.part.color, socket, mp.part.name, keepCollider: false);
                        go.transform.localPosition = mp.part.offset;
                        go.transform.localScale = mp.part.scale;
                    }
                    mutationParts.Add(go);
                }
            }

            baseScale = Mathf.Min(1f + cfg.growthPerLevel * mutations.TotalLevels, cfg.maxScale);
            transform.localScale = Vector3.one * baseScale;
        }

        /// <summary>Swings the gun toward GunSim's target, or back to facing forward when it has none.</summary>
        public void UpdateAim(float dt)
        {
            int target = sim.Target;
            if (target >= 0 && horde.IsAlive(target))
            {
                Vector3 to = horde.Center(target) - transform.position;
                if (to.sqrMagnitude > 1e-4f) aimDirection = to.normalized;
            }
            else
            {
                aimDirection = Vector3.RotateTowards(aimDirection, holder.forward, cfg.aimTurnSpeed * Mathf.Deg2Rad * dt, 0f);
            }
        }

        /// <summary>Swells the gun for a moment, as if swallowing.</summary>
        public void Gulp(float extraScale, float duration)
        {
            // Mid-gulp, ignore new ones so a stream of kills reads as gulps, not a jitter.
            if (gulpLeft > duration * 0.5f) return;
            gulpAmount = Mathf.Max(gulpAmount, extraScale);
            gulpDuration = duration;
            gulpLeft = duration;
        }

        void LateUpdate()
        {
            if (cfg == null) return;
            if (gulpLeft > 0f)
            {
                gulpLeft = Mathf.Max(0f, gulpLeft - Time.deltaTime);
                float k = gulpLeft / gulpDuration;   // 1 at the gulp, falling to 0
                transform.localScale = Vector3.one * (baseScale * (1f + gulpAmount * Mathf.Sin(k * Mathf.PI)));
                if (gulpLeft <= 0f) gulpAmount = 0f;
            }
            UpdatePose(Time.deltaTime);
            AnimateRig(Time.deltaTime);
        }

        // Follows the player in LateUpdate, after movement, so it doesn't lag a frame behind.
        void UpdatePose(float dt)
        {
            transform.position = holder.TransformPoint(cfg.holdOffset);
            Quaternion want = Quaternion.LookRotation(aimDirection, Vector3.up);
            transform.rotation = dt <= 0f ? want : Quaternion.RotateTowards(transform.rotation, want, cfg.aimTurnSpeed * dt);
        }
    }
}

