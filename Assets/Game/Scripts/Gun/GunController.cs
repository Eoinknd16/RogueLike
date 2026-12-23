using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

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

            Assemble();
            aimDirection = holder.forward;
            UpdatePose(0f);
        }

        /// <summary>Puts Pip in a different gun. Call ApplyMutations afterwards to put his parts back on.</summary>
        public void Use(GunConfig config)
        {
            if (config == null || config == cfg) return;
            Dismantle();
            cfg = config;
            Assemble();
        }

        void Dismantle()
        {
            if (idleGraph.IsValid()) idleGraph.Destroy();
            growth.gameObject.SetActive(false);
            Destroy(growth.gameObject);   // the body, the sockets and every part on them
            foreach (var g in gripParts) Destroy(g);
            foreach (var m in spikeMeshes.Values) Destroy(m);
            gripParts.Clear(); spikeMeshes.Clear(); sockets.Clear(); modules.Clear(); optionalModules.Clear();
            liveParts.Clear(); mutationParts.Clear(); boneRest.Clear();
            framePieces.Clear(); bareMetal.Clear();   // they went with the body
            shownLevels = null;
            sac = null;
            rotor = null;
            shownHeat = 0f;
            Pressure = 0f;
            tongue = jawUpper = jawLower = tonguePivot = eyeL = eyeR = null;
            tongueRestLength = 0f;
            tongueOut = false;
            livingTongue?.Dispose();
            livingTongue = null;
            tongueSkin = null;
            eyeRenderer = null;
            bodyVerts = null;
            bodyTris = null;
            jaw = jawVel = punch = punchVel = tilt = tiltVel = 0f;
        }

        readonly List<GameObject> gripParts = new();

        // ---------- the frame ----------

        // The middle of the barrel from the hand, which is the same on every gun.
        static readonly Vector3 Barrel = new(0f, 0.145f, 0.157f);
        GunFrame frame;
        readonly List<GameObject> framePieces = new();
        readonly Dictionary<Renderer, Material[]> bareMetal = new();

        /// <summary>Puts the gun in a frame: its paint, and whatever's bolted on. Null: as it was made.</summary>
        public void Dress(GunFrame now)
        {
            frame = now;
            foreach (var piece in framePieces) if (piece != null) Destroy(piece);
            framePieces.Clear();
            if (bodyModel == null) return;
            Paint(bodyModel, cfg, frame, materials, bareMetal);
            if (frame != null) Bolt(frame, growth, materials, framePieces);
        }

        /// <summary>Paints a gun's metal for a frame. Gives back what it was first, so painting again starts from that.</summary>
        public static void Paint(GameObject model, GunConfig gun, GunFrame frame, MaterialFactory mats, Dictionary<Renderer, Material[]> bare)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (ShortName(gun, r.name) is not { } part || !gun.chassisModules.Contains(part)) continue;
                if (!bare.TryGetValue(r, out var was)) bare[r] = was = r.sharedMaterials;
                var now = (Material[])was.Clone();
                if (frame != null)
                    for (int i = 0; i < now.Length; i++)
                    {
                        if (now[i] == null) continue;
                        string metal = now[i].name;
                        int cut = metal.IndexOf(" (", System.StringComparison.Ordinal);
                        if (cut > 0) metal = metal[..cut];
                        if (gun.unpainted.Contains(metal)) continue;
                        foreach (var p in frame.paint) if (p.material == metal) { now[i] = mats.Painted(was[i], p.color); break; }
                    }
                r.sharedMaterials = now;
            }
        }

        /// <summary>Bolts a frame's pieces onto a gun whose hand is at this transform's origin.</summary>
        public static void Bolt(GunFrame frame, Transform gun, MaterialFactory mats, List<GameObject> made)
        {
            foreach (var piece in frame.pieces)
                for (int side = 1; side >= (piece.bothSides ? -1 : 1); side -= 2)
                {
                    var root = new GameObject("Frame Piece").transform;
                    root.SetParent(gun, false);
                    root.localPosition = Barrel + new Vector3(piece.at.x * side, piece.at.y, piece.at.z);
                    root.localScale = new Vector3(side, 1f, 1f);
                    mats.Convert(piece.model.Spawn(root, "Model"));
                    made?.Add(root.gameObject);
                }
        }

        void Assemble()
        {
            var mats = materials;
            Pressure = cfg.payload != null || cfg.jet != null ? 1f : 0f;   // a gun with a tank rests full
            // Everything but the grip hangs off this node, which shifts as the gun grows so the body
            // grows away from the player (see SetScale). The grip stays in the hand.
            growth = new GameObject("Growth").transform;
            growth.SetParent(transform, false);

            var model = cfg.model.Spawn(growth, "Body Model");
            AddSpares(cfg, model);
            mats.Convert(model);
            bodyModel = model;
            if (model != null)
            {
                // Put the model's grip on the gun's origin, so the hold offset is where the hand is.
                var grip = FindChild(model.transform, "Socket_Grip");
                if (grip != null) model.transform.position += transform.position - grip.position;
                // Then slide the body off to the side of the hand. The gun scales about the hand,
                // so a body that sits clear of the player grows outwards, never into them.
                model.transform.localPosition += cfg.bodyOffsetFromHand;
                MeasureBody(model.transform);
                MeasureSkin(model.transform);
                FindOptionalModules(model.transform);
            }
            else
            {
                foreach (var part in cfg.parts)
                {
                    var t = mats.Primitive(part.shape, part.color, growth, part.name, keepCollider: false).transform;
                    t.localPosition = part.offset;
                    t.localScale = part.scale;
                }
            }

            foreach (var socket in cfg.sockets)
            {
                var t = new GameObject($"Socket {socket.name}").transform;
                t.SetParent(growth, false);
                t.localPosition = bodyCenter + socket.localPosition;
                // A "Socket_<name>" empty in the model overrides the position from data.
                var marker = model != null ? FindChild(model.transform, "Socket_" + socket.name) : null;
                if (marker != null) t.localPosition = transform.InverseTransformPoint(marker.position);
                foreach (var shift in cfg.socketShifts) if (shift.name == socket.name) t.localPosition += shift.localPosition;
                sockets[socket.name] = t;
            }

            if (!sockets.TryGetValue(cfg.muzzleSocket, out muzzle))
            {
                Debug.LogError($"Gun has no socket named '{cfg.muzzleSocket}' for the muzzle. Firing from the gun's centre.");
                muzzle = transform;
            }

            if (model != null) InitRig(model.transform);

            // The grip the hand closes around. It sits in gun space from the hand, so it scales with the gun.
            foreach (var part in cfg.grip)
            {
                var t = mats.Primitive(part.shape, part.color, transform, part.name, keepCollider: false).transform;
                t.localPosition = part.offset;
                t.localRotation = Quaternion.Euler(part.rotation);
                t.localScale = part.scale;
                gripParts.Add(t.gameObject);
            }
            growth.gameObject.SetActive(assembly != Assembly.None);
        }

        // Centre and half size of the model's main body mesh, in the gun's local space (before growth).
        /// <summary>Middle of the gun's body, in the gun's own space.</summary>
        public Vector3 BodyCenter => bodyCenter;
        public Vector3 BodyExtents => bodyExtents;
        Vector3 bodyCenter, bodyExtents = new(0.2f, 0.2f, 0.25f);
        // The body mesh's surface in gun space, relative to bodyCenter, for planting spikes on it.
        Vector3[] bodyVerts;
        int[] bodyTris;
        Transform growth;

        /// <summary>
        /// Scales the gun about the hand, and shifts the body so its growth anchor (by default the
        /// corner nearest the player: left, back, bottom) stays put. The gun grows outwards, never into the player.
        /// </summary>
        void SetScale(float s)
        {
            transform.localScale = Vector3.one * s;
            if (growth == null || cfg.gripInModel) return;
            Vector3 anchor = bodyCenter + Vector3.Scale(bodyExtents, cfg.growthAnchor);
            growth.localPosition = anchor * (1f / Mathf.Max(0.01f, s) - 1f);
        }

        void MeasureBody(Transform model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (string.IsNullOrEmpty(cfg.bodyMesh) || !r.name.StartsWith(cfg.bodyMesh)) continue;
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                var b = mesh.bounds;
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                bodyCenter = (min + max) * 0.5f;
                bodyExtents = (max - min) * 0.5f;
                if (mesh.isReadable)
                {
                    var verts = mesh.vertices;
                    bodyVerts = new Vector3[verts.Length];
                    for (int i = 0; i < verts.Length; i++)
                        bodyVerts[i] = transform.InverseTransformPoint(r.transform.TransformPoint(verts[i])) - bodyCenter;
                    bodyTris = mesh.triangles;
                }
                return;
            }
            Debug.LogWarning($"Gun model has no mesh named '{cfg.bodyMesh}*'. Sockets are placed from the hand.");
        }

        // The surface of every part that always shows, in gun space, for resting things on.
        Vector3[] skinVerts = System.Array.Empty<Vector3>();
        int[] skinTris = System.Array.Empty<int>();
        float rotorWide;   // half the width of the barrels that turn, 0 for a gun without

        void MeasureSkin(Transform model)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            rotorWide = 0f;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (cfg.spin != null && ShortName(cfg, r.name) == cfg.spin.hotModule)
                {
                    var barrels = r is SkinnedMeshRenderer turning ? turning.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (barrels != null && barrels.isReadable)
                    {
                        Vector3 axis = transform.InverseTransformPoint(r.transform.TransformPoint(barrels.bounds.center));
                        foreach (var v in barrels.vertices) rotorWide = Mathf.Max(rotorWide, ((Vector2)(transform.InverseTransformPoint(r.transform.TransformPoint(v)) - axis)).magnitude);
                    }
                }
                bool body = !string.IsNullOrEmpty(cfg.bodyMesh) && r.name.StartsWith(cfg.bodyMesh);
                if (!body && !(ShortName(cfg, r.name) is { } part && cfg.baseModules.Contains(part) && !(cfg.spin != null && part == cfg.spin.hotModule))) continue;   // nothing rests on a rotor
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                int first = verts.Count;
                foreach (var v in mesh.vertices) verts.Add(transform.InverseTransformPoint(r.transform.TransformPoint(v)));
                foreach (int t in mesh.triangles) tris.Add(first + t);
            }
            float far = 0f;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (ShortName(cfg, r.name) is { } shown && cfg.baseModules.Contains(shown))
                    for (int i = 0; i < 8; i++)
                    {
                        // Corners in the gun's space, so its turn in the hand doesn't matter.
                        var b = r.localBounds;
                        var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        far = Mathf.Max(far, Mathf.Abs(transform.InverseTransformPoint((r is SkinnedMeshRenderer s && s.rootBone != null ? s.rootBone : r.transform).TransformPoint(corner)).z - bodyCenter.z));
                    }
            Length = Mathf.Max(bodyExtents.z, far) * 2f;
            skinVerts = verts.ToArray();
            skinTris = tris.ToArray();
        }

        /// <summary>Twice as far as anything on it reaches from the middle of its body, along the barrel.</summary>
        public float Length { get; private set; }

        /// <summary>How far from a point (in gun space) to the gun's surface that way, or infinity.</summary>
        public float Reach(Vector3 from, Vector3 direction)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i + 2 < skinTris.Length; i += 3)
            {
                Vector3 a = skinVerts[skinTris[i]], e1 = skinVerts[skinTris[i + 1]] - a, e2 = skinVerts[skinTris[i + 2]] - a;
                Vector3 h = Vector3.Cross(direction, e2);
                float det = Vector3.Dot(e1, h);
                if (Mathf.Abs(det) < 1e-9f) continue;
                Vector3 s = from - a;
                float u = Vector3.Dot(s, h) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(direction, q) / det;
                if (v < 0f || u + v > 1f) continue;
                float t = Vector3.Dot(e2, q) / det;
                if (t > 0f && t < best) best = t;
            }
            return best;
        }

        /// <summary>A place where a part meets the gun, in gun space: on the skin, the way the skin faces, and towards the part.</summary>
        public struct Seam { public Vector3 at, normal, across; }

        /// <summary>
        /// Places round the edge of where a mutation's parts meet the gun, well apart. Empty for something that
        /// only touches it out of sight (a tongue, deep in the mouth) or grows straight out of the skin (spines).
        /// </summary>
        /// <param name="within">Only where the two are this close, metres.</param>
        public List<Seam> Seams(int mutation, int most, float within)
        {
            var seams = new List<Seam>();
            var part = new List<Vector3>();
            foreach (var p in liveParts) if (p.mutation == mutation && p.shown != null) AtRest(p, part);
            int count = skinTris.Length / 3;
            if (part.Count == 0 || count == 0) return seams;

            // A ball round each triangle, to pass over the far ones quickly.
            var middle = new Vector3[count];
            var radius = new float[count];
            for (int t = 0; t < count; t++)
            {
                Vector3 a = skinVerts[skinTris[t * 3]], b = skinVerts[skinTris[t * 3 + 1]], c = skinVerts[skinTris[t * 3 + 2]];
                middle[t] = (a + b + c) / 3f;
                radius[t] = Mathf.Sqrt(Mathf.Max((a - middle[t]).sqrMagnitude, Mathf.Max((b - middle[t]).sqrMagnitude, (c - middle[t]).sqrMagnitude)));
            }
            var near = new List<Seam>();
            int step = Mathf.Max(1, part.Count / 260);
            for (int i = 0; i < part.Count; i += step)
            {
                float best = within;
                var seam = default(Seam);
                for (int t = 0; t < count; t++)
                {
                    float reach = best + radius[t];
                    if ((middle[t] - part[i]).sqrMagnitude > reach * reach) continue;
                    Vector3 a = skinVerts[skinTris[t * 3]], b = skinVerts[skinTris[t * 3 + 1]], c = skinVerts[skinTris[t * 3 + 2]];
                    Vector3 on = ClosestOnTriangle(part[i], a, b, c);
                    float d = Vector3.Distance(on, part[i]);
                    if (d >= best) continue;
                    best = d;
                    seam = new Seam { at = on, normal = Vector3.Cross(b - a, c - a).normalized, across = part[i] - on };
                }
                // Facing out of the gun, not into its mouth.
                Vector3 outward = seam.at - bodyCenter;
                outward.z = 0f;
                if (best < within && Vector3.Dot(seam.normal, outward) > 0f) near.Add(seam);
            }
            if (near.Count == 0) return seams;

            // The furthest out first, then each as far as possible from those already picked: that's the rim.
            Vector3 centre = Vector3.zero;
            foreach (var s in near) centre += s.at / near.Count;
            while (seams.Count < most)
            {
                int pick = -1;
                float furthest = 0.03f;
                for (int i = 0; i < near.Count; i++)
                {
                    float gap = seams.Count == 0 ? 0.031f + Vector3.Distance(near[i].at, centre) : float.PositiveInfinity;
                    foreach (var s in seams) gap = Mathf.Min(gap, Vector3.Distance(near[i].at, s.at));
                    if (gap > furthest) { furthest = gap; pick = i; }
                }
                if (pick < 0) break;
                var seam = near[pick];
                Vector3 towards = Vector3.ProjectOnPlane(centre - seam.at, seam.normal);
                seam.across = towards.sqrMagnitude > 1e-6f ? towards.normalized : Vector3.ProjectOnPlane(Vector3.forward, seam.normal).normalized;
                seams.Add(seam);
            }
            return seams;
        }

        // A part's points in gun space, at its full size and not mid-wobble. Spines have no seam, so they add none.
        void AtRest(LivePart p, List<Vector3> into)
        {
            if (p.spines) return;
            bool own = p.targets.Length == 1 && p.targets[0] == p.shown.transform;
            var t = p.shown.transform;
            (Vector3 scale, Quaternion rot) now = (t.localScale, t.localRotation);
            if (own) { t.localScale = p.restScale[0] * p.size; t.localRotation = p.restRot[0]; }
            foreach (var r in p.shown.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                foreach (var v in mesh.vertices) into.Add(transform.InverseTransformPoint(r.transform.TransformPoint(v)));
            }
            if (own) { t.localScale = now.scale; t.localRotation = now.rot; }
        }

        static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6));
            float sum = va + vb + vc;
            return sum > 1e-12f ? a + ab * (vb / sum) + ac * (vc / sum) : a;
        }

        /// <summary>How far a socket part moves from its socket to rest on this gun.</summary>
        public Vector3 Settle(in MutationPart part)
        {
            float most = part.settle.magnitude;
            var socket = GetSocket(part.socket);
            if (most < 1e-4f || socket == null || skinTris.Length == 0) return Vector3.zero;
            const float back = 0.25f;   // starts outside the gun, for a socket that's already inside it
            Vector3 way = part.settle / most, start = socket.localPosition - way * back;
            float nearest = float.PositiveInfinity;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z++)
                    nearest = Mathf.Min(nearest, Reach(start + new Vector3(x * part.feet.x * 0.5f, 0f, z * part.feet.y * 0.5f), way));
            return float.IsInfinity(nearest) ? Vector3.zero : way * Mathf.Min(nearest - back, most);
        }

        /// <summary>How many times bigger a part that wraps round the gun has to be here. 1 for any other part.</summary>
        public float Hug(in MutationPart part)
        {
            var socket = GetSocket(part.socket);
            if (part.hug <= 0f || socket == null || skinTris.Length == 0) return 1f;
            // The sides and underneath only: eyes and scopes stand on top.
            const float far = 0.5f;
            Vector3 at = socket.localPosition + part.model.offset;
            float widest = Mathf.Max(0.03f, rotorWide);
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(-195f, 15f, i / 8f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float reach = Reach(at + dir * far, -dir);
                if (reach < far) widest = Mathf.Max(widest, far - reach);
            }
            return widest * part.hug;
        }

        // Cone spikes over an ellipsoid around the body, all in one mesh, relative to the body centre.
        // Directions come from a Fibonacci sphere, so they're spread evenly and look the same every run.
        public Mesh BuildSpikes(in SpikeDef def, int seed)
        {
            const int sides = 5;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            var rng = new System.Random(seed);
            Vector3 shell = bodyExtents * def.shell;
            // Count how much of the sphere is allowed, then sample it so that the allowed part gets about Count spikes.
            const int probe = 400;
            int allowed = 0;
            for (int i = 0; i < probe; i++) if (Allowed(SphereDir(i, probe), def)) allowed++;
            int tries = allowed == 0 ? 0 : Mathf.CeilToInt(def.count * (float)probe / allowed);
            for (int i = 0; i < tries; i++)
            {
                var dir = SphereDir(i, tries);
                if (!Allowed(dir, def)) continue;
                Vector3 basePos = Vector3.Scale(dir, shell);   // from the body centre: the spike object sits there
                // Point along the ellipsoid's surface normal, so spikes stand straight out of a long body.
                Vector3 n = new Vector3(dir.x / Mathf.Max(shell.x, 1e-4f), dir.y / Mathf.Max(shell.y, 1e-4f), dir.z / Mathf.Max(shell.z, 1e-4f)).normalized;
                float len = def.length * (1f - def.lengthJitter * (float)rng.NextDouble());
                // On the real body: plant the spike where a ray out from the centre leaves the mesh,
                // sunk in a little so its base never shows a gap, leaning toward the surface normal.
                if (SurfaceHit(Vector3.Scale(dir, bodyExtents).normalized, out Vector3 hitPos, out Vector3 hitNormal))
                {
                    n = (hitNormal + dir).normalized;
                    basePos = hitPos - n * (len * def.sink);
                }
                Vector3 tip = basePos + n * len;
                Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 v = Vector3.Cross(n, u);
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
                    Vector3 p0 = basePos + (u * Mathf.Cos(a0) + v * Mathf.Sin(a0)) * def.radius;
                    Vector3 p1 = basePos + (u * Mathf.Cos(a1) + v * Mathf.Sin(a1)) * def.radius;
                    Vector3 face = Vector3.Cross(p1 - p0, tip - p0).normalized;
                    int k = verts.Count;
                    verts.Add(p0); verts.Add(p1); verts.Add(tip);
                    normals.Add(face); normals.Add(face); normals.Add(face);
                    tris.Add(k); tris.Add(k + 2); tris.Add(k + 1);
                }
            }
            var mesh = new Mesh { name = "Gun Spikes" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Where a ray from the body centre along dir last leaves the body mesh (its outer skin), in the
        // same space as bodyVerts, with that triangle's outward normal. False without a readable body mesh.
        bool SurfaceHit(Vector3 dir, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            if (bodyVerts == null || bodyTris == null) return false;
            float best = -1f;
            for (int t = 0; t + 2 < bodyTris.Length; t += 3)
            {
                Vector3 a = bodyVerts[bodyTris[t]], b = bodyVerts[bodyTris[t + 1]], c = bodyVerts[bodyTris[t + 2]];
                // Möller–Trumbore, from the origin, both faces.
                Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f) continue;
                float inv = 1f / det;
                Vector3 s = -a;
                float u = Vector3.Dot(s, p) * inv;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(dir, q) * inv;
                if (v < 0f || u + v > 1f) continue;
                float dist = Vector3.Dot(e2, q) * inv;
                if (dist <= best) continue;
                best = dist;
                point = dir * dist;
                normal = Vector3.Cross(e1, e2).normalized;
                if (Vector3.Dot(normal, dir) < 0f) normal = -normal;
            }
            return best > 0f;
        }

        // Point i of n spread evenly over a unit sphere (a Fibonacci sphere), top to bottom.
        static Vector3 SphereDir(int i, int n)
        {
            float y = 1f - 2f * (i + 0.5f) / n;
            float ring = Mathf.Sqrt(1f - y * y);
            float a = i * Mathf.PI * (3f - Mathf.Sqrt(5f));
            return new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring);
        }

        static bool Allowed(Vector3 dir, in SpikeDef def) => dir.z <= def.maxForward && dir.y >= def.minUp;

        readonly Dictionary<(int, int), Mesh> spikeMeshes = new();

        void OnDestroy()
        {
            livingTongue?.Dispose();
            foreach (var m in spikeMeshes.Values) Destroy(m);
            if (idleGraph.IsValid()) idleGraph.Destroy();
        }

        // The idle clip runs through a hand-driven playable graph. AnimationClip.SampleAnimation only
        // works in the editor for these clips; in a build it does nothing and logs a warning every frame.
        UnityEngine.Playables.PlayableGraph idleGraph;
        UnityEngine.Animations.AnimationClipPlayable idlePlayable;

        void InitIdle(Transform root)
        {
            if (cfg.idleClip == null || cfg.idleClip.length <= 0f) return;
            var animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.enabled = true;
            idleGraph = UnityEngine.Playables.PlayableGraph.Create("Gun Idle");
            idleGraph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
            idlePlayable = UnityEngine.Animations.AnimationClipPlayable.Create(idleGraph, cfg.idleClip);
            idlePlayable.SetApplyFootIK(false);
            var output = UnityEngine.Animations.AnimationPlayableOutput.Create(idleGraph, "Idle", animator);
            output.SetSourcePlayable(idlePlayable);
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
        bool tongueOut, tongueReaching, wasPulling;
        Vector3 tongueTip;
        // The tongue that shows: a rope with weight (LivingTongue). The model's own is only measured for where it grows.
        LivingTongue livingTongue;
        Renderer tongueSkin;
        int tongueLevel;
        bool ShowsWaitingTongue => (tongueLevel > 0 || cfg.tongueAlwaysOut) && HasTongueRig;

        // Mouth springs. Kicks add velocity scaled by sqrt(stiffness), so each kick peaks near its value.
        float jaw, jawVel;           // 0 closed, 1 open
        float punch, punchVel;       // metres: + jolts back (spit recoil), - lurches forward (tongue sticks)
        float tilt, tiltVel;         // degrees the gun tips its head back to gulp
        int chompsLeft;
        float chompTimer;
        float squint;                // 1 while swallowing, easing back to 0
        float eyeGrow = 1f, breathT;
        Transform eyeL, eyeR;
        Vector3 eyeLRest, eyeRRest;
        Vector3 modelRestPos, modelRestScale;
        Quaternion modelRestRot;

        /// <summary>True when the gun model has a tongue bone, so the model draws the tongue itself.</summary>
        public bool HasTongueRig => tongue != null && tongueRestLength > 0f;

        /// <summary>Tells the rig where the tongue is this frame. Applied in LateUpdate.</summary>
        /// <param name="reaching">Flying out towards a target, not yet stuck to it.</param>
        public void SetTongue(bool isOut, Vector3 tip, bool reaching = false)
        {
            tongueOut = isOut;
            tongueTip = tip;
            tongueReaching = isOut && reaching;
            bool pulling = isOut && !reaching;
            // The moment it sticks, the weight on the end yanks the gun forward.
            if (pulling && !wasPulling) punchVel -= cfg.stickLurch * Mathf.Sqrt(cfg.recoilStiffness);
            wasPulling = pulling;
        }

        /// <summary>A shot: the jaw flicks open and the gun jolts back, so it spits the ball out.</summary>
        public void OnFired() => Kick(1f);

        /// <summary>A shot's kick, or a share of one (each glob of a spray).</summary>
        public void Kick(float share)
        {
            if (cfg == null) return;
            jawVel += cfg.spitJaw * share * Mathf.Sqrt(cfg.jawStiffness);
            punchVel += cfg.spitRecoil * share * Mathf.Sqrt(cfg.recoilStiffness);
            if (share >= 0.5f) KickParts(-1, true);
        }

        void Swallow()
        {
            if (chompsLeft > 0) return;
            chompsLeft = cfg.swallowChomps;
            chompTimer = 0f;
            tiltVel += cfg.swallowTilt * Mathf.Sqrt(cfg.tiltStiffness);
            squint = 1f;
        }

        void InitRig(Transform root)
        {
            tongue = string.IsNullOrEmpty(cfg.tongueBone) ? null : FindChild(root, cfg.tongueBone);
            jawUpper = string.IsNullOrEmpty(cfg.jawUpperBone) ? null : FindChild(root, cfg.jawUpperBone);
            jawLower = string.IsNullOrEmpty(cfg.jawLowerBone) ? null : FindChild(root, cfg.jawLowerBone);
            if (jawUpper != null) jawUpperRestRot = jawUpper.localRotation;
            if (jawLower != null) jawLowerRestRot = jawLower.localRotation;
            eyeL = string.IsNullOrEmpty(cfg.eyeBoneL) ? null : FindChild(root, cfg.eyeBoneL);
            eyeR = string.IsNullOrEmpty(cfg.eyeBoneR) ? null : FindChild(root, cfg.eyeBoneR);
            if (eyeL != null) { eyeLRest = eyeL.localScale; eyeLRestRot = eyeL.localRotation; eyeLAxes = new EyeAxes(eyeL, transform, cfg.eyeSideways); }
            if (eyeR != null) { eyeRRest = eyeR.localScale; eyeRRestRot = eyeR.localRotation; eyeRAxes = new EyeAxes(eyeR, transform, cfg.eyeSideways); }
            FindEyeColor(root);
            modelRestPos = root.localPosition;
            modelRestRot = root.localRotation;
            modelRestScale = root.localScale;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) boneRest[t] = (t.localScale, t.localRotation);
            InitIdle(root);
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
            GrowTongue(root);
        }

        // Hides the model's stiff tongue and puts a living one in its place, in the same skin.
        void GrowTongue(Transform root)
        {
            if (cfg.pipBody == null) return;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (System.Array.IndexOf(smr.bones, tongue) >= 0 && ShortName(cfg, smr.name) == cfg.tongueModule) { tongueSkin = smr; break; }
            if (tongueSkin == null) return;
            var color = tongueSkin.sharedMaterial != null && tongueSkin.sharedMaterial.HasProperty(BaseColorId) ? tongueSkin.sharedMaterial.GetColor(BaseColorId) : new Color(0.93f, 0.28f, 0.46f);
            livingTongue = new LivingTongue(cfg.pipBody, transform, MaterialFactory.Vital(materials.Shiny(color, cfg.pipBody.tongueShine, 0.06f)));
            tongueSkin.enabled = false;
            if (jawLower == null) return;
            // The front edge of the lower jaw, on the jaw, so it goes down when the mouth opens.
            float ahead = 0.05f;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int bone = System.Array.IndexOf(smr.bones, jawLower);
                if (bone < 0 || smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                var weights = smr.sharedMesh.boneWeights;
                var posed = new Mesh();
                smr.BakeMesh(posed, true);
                var verts = posed.vertices;
                for (int v = 0; v < verts.Length && v < weights.Length; v++)
                    if (weights[v].boneIndex0 == bone && weights[v].weight0 >= 0.5f)
                        ahead = Mathf.Max(ahead, Vector3.Dot(smr.transform.TransformPoint(verts[v]) - tonguePivot.position, transform.forward));
                Destroy(posed);
            }
            lipOnJaw = jawLower.InverseTransformPoint(tonguePivot.position + transform.forward * ahead);
        }
        Vector3 lipOnJaw;

        /// <summary>A height in the world the tongue can't hang below, such as a bench top.</summary>
        public float TongueFloor { get; set; } = float.NegativeInfinity;
        /// <summary>For trying them out: 1 raspberry, 2 lick, 3 slurp.</summary>
        public void Fool(int which) => livingTongue?.Play(which);

        void MoveTongue(float dt)
        {
            if (livingTongue == null || tonguePivot == null) return;
            // It goes wherever the model's own would: hidden with it at the table, gone from an empty chassis.
            bool shown = tongueSkin != null && tongueSkin.gameObject.activeInHierarchy && assembly == Assembly.Complete;
            livingTongue.Shown = shown;
            if (!shown) return;
            var body = cfg.pipBody;
            float size = transform.lossyScale.x, want = (body.tongueLength + body.tonguePerRank * Mathf.Max(0, tongueLevel - 1)) * (tongueLevel > 0 ? 1f : 0.82f);
            want *= 1f - cfg.fearTongueIn * Mathf.Clamp01(Fear);
            if (cfg.breath != null) want *= 1f - 0.9f * Pressure;            // out of the way of the shot
            if (cfg.spin != null) want *= 1f - 0.85f * Turning;              // not while it's all going round
            Vector3 mouth = tonguePivot.position, way = transform.forward;
            Vector3 lip = jawLower != null ? jawLower.TransformPoint(lipOnJaw) : mouth + way * Mathf.Clamp(Vector3.Dot(muzzle.position - mouth, way), 0.02f * size, 0.22f * size);
            livingTongue.Floor = TongueFloor;
            livingTongue.Tick(mouth, way, transform.up, lip, want * size, size, tongueOut ? tongueTip : null, Mathf.Clamp01(Fear + pain), dt);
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
            if (idleGraph.IsValid())
            {
                idlePlayable.SetTime(Time.time % cfg.idleClip.length);
                idleGraph.Evaluate();
            }

            AnimateMouth(dt);

        }

        // The gun as a creature: a springy jaw that gapes for the tongue, flicks open to spit each
        // shot and chomps when it swallows; a body that jolts and squashes with each spit, lurches
        // when the tongue sticks and tips its head back to gulp; eyes that widen and squint.
        void AnimateMouth(float dt)
        {
            if (dt <= 0f) return;

            if (chompsLeft > 0)
            {
                chompTimer -= dt;
                if (chompTimer <= 0f)
                {
                    chompsLeft--;
                    chompTimer = cfg.chompInterval;
                    jawVel += cfg.chompJaw * Mathf.Sqrt(cfg.jawStiffness);
                }
            }

            float jawTarget = tongueReaching ? cfg.reachJaw : tongueOut ? cfg.pullJaw : ShowsWaitingTongue ? cfg.lollJaw : 0f;
            if (livingTongue != null) jawTarget += 0.35f * livingTongue.Fooling;
            pain = Mathf.MoveTowards(pain, 0f, dt / cfg.painSeconds);
            if (Fear > 0f) jawTarget += cfg.fearChatter * Fear * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 38f));
            jawTarget = Mathf.Max(jawTarget, pain * 1.3f);
            jawVel += ((jawTarget - jaw) * cfg.jawStiffness - jawVel * cfg.jawDamping) * dt;
            jaw += jawVel * dt;
            // The jaws bite shut and bounce, rather than passing through each other.
            if (jaw < 0f) { jaw = 0f; jawVel = -jawVel * 0.3f; }
            else if (jaw > cfg.maxJaw) { jaw = cfg.maxJaw; jawVel = Mathf.Min(jawVel, 0f); }

            punchVel += (-punch * cfg.recoilStiffness - punchVel * cfg.recoilDamping) * dt;
            punch += punchVel * dt;
            tiltVel += (-tilt * cfg.tiltStiffness - tiltVel * cfg.tiltDamping) * dt;
            tilt += tiltVel * dt;
            squint = Mathf.MoveTowards(squint, 0f, dt / Mathf.Max(0.05f, cfg.swallowChomps * cfg.chompInterval + 0.15f));
            eyeGrow = Mathf.MoveTowards(eyeGrow, tongueOut ? cfg.eyeWide : 1f, dt * 6f);

            if (jaw > 0f)
            {
                // Pitch about the gun's right axis: negative tips the upper jaw up, positive the lower jaw down.
                float a = cfg.jawOpenDegrees * jaw;
                if (jawUpper != null) jawUpper.rotation = Quaternion.AngleAxis(-a, transform.right) * jawUpper.rotation;
                if (jawLower != null) jawLower.rotation = Quaternion.AngleAxis(a, transform.right) * jawLower.rotation;
            }

            var root = bodyModel.transform;
            // One breath for all of him: everything he's made of rises and falls together.
            if (cfg.pipBody != null && growth != null)
            {
                breathT += dt;
                growth.localScale = Vector3.one * (assembly == Assembly.Complete ? 1f + cfg.pipBody.breath * Mathf.Sin(breathT * cfg.pipBody.breathsPerSecond * Mathf.PI * 2f) : 1f);
            }
            float lengthScale = transform.lossyScale.z > 1e-4f ? 1f / transform.lossyScale.z : 1f;
            float sq = cfg.spitRecoil > 1e-4f ? punch / cfg.spitRecoil * cfg.spitSquash : 0f;
            root.localPosition = modelRestPos + Vector3.back * (punch * lengthScale);
            root.localRotation = Quaternion.Euler(-tilt, 0f, 0f) * modelRestRot;
            root.localScale = Vector3.Scale(modelRestScale, new Vector3(1f + sq * 0.5f, 1f + sq * 0.5f, 1f - sq));

            float squash = Mathf.Lerp(1f, cfg.eyeSquint, Mathf.Sin(Mathf.Clamp01(squint) * Mathf.PI));
            AnimateEyes(dt, squash);
        }

        // ---- Eye moods ----
        // Which of an eye bone's own axes point up and across: rigs differ, and the eyelid must close downwards.
        struct EyeAxes
        {
            Vector3 up, across;

            public EyeAxes(Transform eye, Transform gun, bool sideways)
            {
                up = Nearest(eye.InverseTransformDirection(gun.up));
                across = Nearest(eye.InverseTransformDirection(sideways ? gun.forward : gun.right));
            }

            static Vector3 Nearest(Vector3 v)
            {
                Vector3 a = new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
                if (a.x >= a.y && a.x >= a.z) return Vector3.right * Mathf.Sign(v.x);
                return a.y >= a.z ? Vector3.up * Mathf.Sign(v.y) : Vector3.forward * Mathf.Sign(v.z);
            }

            public Vector3 Lid(float size, float lid) => new(
                up.x != 0f ? size * lid : size, up.y != 0f ? size * lid : size, up.z != 0f ? size * lid : size);

            public Quaternion Glance(float pitch, float yaw) => Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, across);
        }
        EyeAxes eyeLAxes, eyeRAxes;

        /// <summary>0 calm to 1 crazed. Set every frame from Pip's hunger.</summary>
        public float Crazed { get; set; }
        Quaternion eyeLRestRot = Quaternion.identity, eyeRRestRot = Quaternion.identity;
        float blinkT = -1f, nextBlink = 2f, hurtLeft, startleLeft, nextDartL, nextDartR;
        int flutterLeft;
        Vector2 dartL, dartR, dartTargetL, dartTargetR;
        Renderer eyeRenderer;
        int eyeColorIndex = -1;
        Color eyeBaseColor;
        MaterialPropertyBlock eyeBlock;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>The scavenger got hurt: Pip winces.</summary>
        public void Flinch() => hurtLeft = cfg != null ? cfg.hurtTime : 0f;

        /// <summary>A mutation grew: Pip's eyes pop wide.</summary>
        public void Startle() => startleLeft = cfg != null ? cfg.startleTime : 0f;

        void FindEyeColor(Transform root)
        {
            if (string.IsNullOrEmpty(cfg.eyeColorMaterial)) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith(cfg.eyeColorMaterial, System.StringComparison.OrdinalIgnoreCase)) continue;
                    eyeRenderer = r;
                    eyeColorIndex = i;
                    eyeBaseColor = mats[i].HasProperty(BaseColorId) ? mats[i].GetColor(BaseColorId) : Color.white;
                    eyeBlock = new MaterialPropertyBlock();
                    return;
                }
            }
        }

        // Blinks, glances, winces and pops, plus the crazed look that grows with hunger: bigger and
        // mismatched eyes, twitching, darting that gets wild and splits between the eyes, nervous
        // fluttering blinks and an amber that flushes red and glows.
        void AnimateEyes(float dt, float swallowSquash)
        {
            if (eyeL == null && eyeR == null) return;
            float c = Mathf.Clamp01(Crazed), t = Time.time;

            nextBlink -= dt;
            if (nextBlink <= 0f)
            {
                blinkT = 0f;
                flutterLeft = Random.value < cfg.crazedFlutter * c ? 2 : 0;
                nextBlink = Random.Range(cfg.blinkEvery.x, cfg.blinkEvery.y) * Mathf.Lerp(1f, 0.6f, c);
            }
            float blink = 0f;
            if (blinkT >= 0f)
            {
                blinkT += dt;
                float u = blinkT / (cfg.blinkTime * (flutterLeft > 0 ? 0.6f : 1f));
                if (u >= 1f) { if (flutterLeft > 0) { flutterLeft--; blinkT = 0f; } else blinkT = -1f; }
                else blink = Mathf.Sin(u * Mathf.PI);
            }

            float dartAngle = Mathf.Lerp(cfg.dartAngle, cfg.crazedDartAngle, c);
            float dartScale = Mathf.Lerp(1f, cfg.crazedDartEvery, c);
            nextDartL -= dt;
            nextDartR -= dt;
            if (nextDartL <= 0f)
            {
                dartTargetL = Random.insideUnitCircle * dartAngle;
                nextDartL = Random.Range(cfg.dartEvery.x, cfg.dartEvery.y) * dartScale;
                // Calm eyes look together; crazed ones wander apart.
                if (Random.value > c * 0.8f) { dartTargetR = dartTargetL; nextDartR = nextDartL; }
            }
            if (nextDartR <= 0f)
            {
                dartTargetR = Random.insideUnitCircle * dartAngle;
                nextDartR = Random.Range(cfg.dartEvery.x, cfg.dartEvery.y) * dartScale;
            }
            float snap = 1f - Mathf.Exp(-cfg.dartSpeed * dt);
            dartL = Vector2.Lerp(dartL, dartTargetL, snap);
            dartR = Vector2.Lerp(dartR, dartTargetR, snap);

            hurtLeft = Mathf.Max(0f, hurtLeft - dt);
            startleLeft = Mathf.Max(0f, startleLeft - dt);
            float hurt = cfg.hurtTime > 0f ? Mathf.Sin(Mathf.PI * hurtLeft / cfg.hurtTime * 0.5f) : 0f;
            float startle = cfg.startleTime > 0f ? Mathf.Sin(Mathf.PI * Mathf.Sqrt(startleLeft / cfg.startleTime)) : 0f;

            float tw = c * c;
            float jitL = (Mathf.PerlinNoise(t * 19f, 0.3f) - 0.5f) * 2f * cfg.crazedTwitch * tw;
            float jitR = (Mathf.PerlinNoise(t * 21f, 7.1f) - 0.5f) * 2f * cfg.crazedTwitch * tw;
            float angJ = cfg.crazedTwitchAngle * tw;
            float size = eyeGrow * (1f + cfg.crazedWiden * c + cfg.startleWiden * startle + cfg.fearWiden * Fear);
            float lid = swallowSquash * (1f - 0.95f * blink) * (1f - cfg.hurtSquint * hurt);
            // Startled eyes don't blink or squint.
            lid = Mathf.Lerp(lid, 1f, startle);

            if (eyeL != null)
            {
                float s = size * (1f + cfg.crazedMismatch * c + jitL);
                eyeL.localScale = Vector3.Scale(eyeLRest, eyeLAxes.Lid(s, lid));
                eyeL.localRotation = eyeLRestRot * eyeLAxes.Glance(
                    dartL.y + (Mathf.PerlinNoise(t * 17f, 2f) - 0.5f) * angJ,
                    dartL.x + (Mathf.PerlinNoise(t * 15f, 4f) - 0.5f) * angJ);
            }
            if (eyeR != null)
            {
                float s = size * (1f - cfg.crazedMismatch * 0.6f * c + jitR);
                eyeR.localScale = Vector3.Scale(eyeRRest, eyeRAxes.Lid(s, lid));
                eyeR.localRotation = eyeRRestRot * eyeRAxes.Glance(
                    dartR.y + (Mathf.PerlinNoise(t * 16f, 9f) - 0.5f) * angJ,
                    -dartR.x + (Mathf.PerlinNoise(t * 18f, 11f) - 0.5f) * angJ);
            }

            WatchWith(eyeL);
            WatchWith(eyeR);

            if (eyeRenderer != null)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(t * Mathf.Lerp(2f, 9f, c));
                eyeRenderer.GetPropertyBlock(eyeBlock, eyeColorIndex);
                eyeBlock.SetColor(BaseColorId, Color.Lerp(eyeBaseColor, cfg.crazedTint, cfg.crazedTintAmount * c));
                eyeBlock.SetColor(EmissionColorId, cfg.crazedTint * (cfg.crazedGlow * c * c * pulse));
                eyeRenderer.SetPropertyBlock(eyeBlock, eyeColorIndex);
            }
        }

        /// <summary>What there is of the gun: nothing, a bare chassis, or Pip in it.</summary>
        public enum Assembly { Complete, Chassis, None }
        Assembly assembly;
        /// <summary>False when the hand is empty.</summary>
        public bool Held => assembly != Assembly.None;

        /// <summary>Call ApplyMutations afterwards to show the change.</summary>
        public void SetAssembly(Assembly now)
        {
            assembly = now;
            if (growth != null) growth.gameObject.SetActive(now != Assembly.None);
        }

        readonly List<GameObject> optionalModules = new();

        // Built-in parts nobody asked for yet, so they start hidden.
        void FindOptionalModules(Transform root)
        {
            if (string.IsNullOrEmpty(cfg.modulePrefix)) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (ShortName(cfg, r.name) is { } part && !cfg.baseModules.Contains(part)) optionalModules.Add(r.gameObject);
        }

        // A part's name without its gun's prefix, or null for something that isn't a part.
        static string ShortName(GunConfig gun, string rendererName)
        {
            if (!string.IsNullOrEmpty(gun.modulePrefix) && rendererName.StartsWith(gun.modulePrefix)) return rendererName.Substring(gun.modulePrefix.Length);
            return !string.IsNullOrEmpty(gun.sparePrefix) && rendererName.StartsWith(gun.sparePrefix) ? rendererName.Substring(gun.sparePrefix.Length) : null;
        }

        // Lays the spare model over the gun's own and throws away the parts the gun already has.
        static void AddSpares(GunConfig gun, GameObject model)
        {
            if (model == null || gun.spareModel == null) return;
            var own = new HashSet<string>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) if (ShortName(gun, r.name) is { } part) own.Add(part);
            var spare = new PrefabModel { prefab = gun.spareModel, scale = 1f }.Spawn(model.transform, "Spares");
            foreach (var r in spare.GetComponentsInChildren<Renderer>(true))
                if (ShortName(gun, r.name) is not { } part || own.Contains(part)) DestroyImmediate(r.gameObject);
            // What's left moves with this gun's skeleton: a bone it doesn't have hangs from the same place it did.
            foreach (var r in spare.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var bone in r.bones)
                {
                    if (bone == null || !bone.IsChildOf(spare.transform) || bone.parent == null) continue;
                    var had = FindChild(model.transform, bone.name);
                    var from = FindChild(model.transform, bone.parent.name);
                    if (had == bone && from != null && !from.IsChildOf(spare.transform)) bone.SetParent(from, true);
                }
        }

        // Every mesh with its gaps cut, by the whole one, and the other way round.
        static readonly Dictionary<Mesh, Mesh> cut = new(), whole = new();

        // Swaps a part for the same part without what only shows when there's nobody in the gun, or back.
        static void Bare(GunConfig gun, Renderer r, bool empty)
        {
            if (r == null || gun.bareGaps.Count == 0) return;
            var skin = r as SkinnedMeshRenderer;
            var filter = skin != null ? null : r.GetComponent<MeshFilter>();
            var mesh = skin != null ? skin.sharedMesh : filter != null ? filter.sharedMesh : null;
            if (mesh == null || whole.ContainsKey(mesh) == empty) return;
            Mesh now;
            if (!empty) now = whole[mesh];
            else if (!cut.TryGetValue(mesh, out now) || now == null)
            {
                now = Cut(mesh, gun.bareGaps);
                cut[mesh] = now;
                whole[now] = mesh;
            }
            if (skin != null) skin.sharedMesh = now; else filter.sharedMesh = now;
        }

        static Mesh Cut(Mesh from, List<BareGap> gaps)
        {
            var mesh = Instantiate(from);
            mesh.name = from.name + " (empty)";
            var at = from.vertices;
            var inside = new bool[at.Length];
            for (int i = 0; i < at.Length; i++)
                foreach (var g in gaps) inside[i] |= (at[i] - g.center).sqrMagnitude < g.radius * g.radius;
            var kept = new List<int>();
            for (int s = 0; s < from.subMeshCount; s++)
            {
                var tris = from.GetTriangles(s);
                kept.Clear();
                for (int i = 0; i < tris.Length; i += 3)
                {
                    if (inside[tris[i]] && inside[tris[i + 1]] && inside[tris[i + 2]]) continue;
                    kept.Add(tris[i]); kept.Add(tris[i + 1]); kept.Add(tris[i + 2]);
                }
                mesh.SetTriangles(kept, s);
            }
            return mesh;
        }

        /// <summary>The metal of a gun with nothing living in it.</summary>
        public static GameObject SpawnChassis(GunConfig gun, Transform parent, MaterialFactory mats)
        {
            var model = SpawnParts(gun, parent, mats, gun.chassisModules.Contains);
            if (model != null) foreach (var r in model.GetComponentsInChildren<Renderer>(false)) Bare(gun, r, true);
            return model;
        }

        /// <summary>A gun's model on its own, with only the parts asked for (by short name), for things that aren't a working gun.</summary>
        public static GameObject SpawnParts(GunConfig gun, Transform parent, MaterialFactory mats, System.Predicate<string> shown)
        {
            var model = gun.model.Spawn(parent, "Model");
            if (model == null) return null;
            AddSpares(gun, model);
            mats.Convert(model);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.gameObject.SetActive(shown(ShortName(gun, r.name) ?? r.name));
            return model;
        }

        GameObject FindModule(string moduleName)
        {
            if (bodyModel == null || string.IsNullOrEmpty(moduleName)) return null;
            if (!modules.TryGetValue(moduleName, out var go))
            {
                go = (string.IsNullOrEmpty(cfg.modulePrefix) ? null : FindChild(bodyModel.transform, cfg.modulePrefix + moduleName)?.gameObject)
                     ?? (string.IsNullOrEmpty(cfg.sparePrefix) ? null : FindChild(bodyModel.transform, cfg.sparePrefix + moduleName)?.gameObject)
                     ?? FindChild(bodyModel.transform, moduleName)?.gameObject;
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

        // ---------- living mutation parts ----------

        // A part on the gun: the transforms that carry it (a socket part's root, or a module's bones),
        // their rest pose, and a size spring it grows in on, swells on level-ups and bristles on.
        sealed class LivePart
        {
            public int mutation, index;
            public Transform[] targets;
            public Vector3[] restScale, restPos;
            public Jiggle[] jiggle;
            public Quaternion[] restRot;
            public float size = 1f, pop = 1f, popVel;
            public GameObject shown;
            public bool spines;
            public PartMotion motion;
        }
        readonly List<LivePart> liveParts = new();
        // Rest pose of every bone in the gun model, taken before anything moves them.
        readonly Dictionary<Transform, (Vector3 scale, Quaternion rot)> boneRest = new();
        int[] shownLevels;

        void ResetParts()
        {
            foreach (var p in liveParts)
                for (int i = 0; i < p.targets.Length; i++)
                {
                    if (p.targets[i] == null) continue;
                    p.targets[i].localScale = p.restScale[i];
                    p.targets[i].localRotation = p.restRot[i];
                    if (p.restPos != null) p.targets[i].localPosition = p.restPos[i];
                }
        }

        // On top of the rest pose (and the idle clip): a part that just grew springs to its size, and loose ones hang on
        // springs of their own, so they swing with the gun. Nothing here moves by itself.
        void AnimateParts(float dt)
        {
            float k = cfg.partStiffness, d = cfg.partDamping, size = transform.lossyScale.x;
            Vector3 middle = transform.TransformPoint(bodyCenter + (growth != null ? growth.localPosition : Vector3.zero));
            foreach (var p in liveParts)
            {
                if (dt > 0f)
                {
                    p.popVel += ((1f - p.pop) * k - p.popVel * d) * dt;
                    p.pop += p.popVel * dt;
                }
                float s = Mathf.Max(0.001f, p.size * p.pop);
                if (p.jiggle == null || p.jiggle.Length != p.targets.Length)
                {
                    p.jiggle = new Jiggle[p.targets.Length];
                    p.restPos = new Vector3[p.targets.Length];
                    for (int i = 0; i < p.targets.Length; i++) if (p.targets[i] != null) p.restPos[i] = p.targets[i].localPosition;
                }
                for (int i = 0; i < p.targets.Length; i++)
                {
                    var t = p.targets[i];
                    if (t == null) continue;
                    t.localScale *= s;
                    if (p.motion.loose <= 0f || p.spines) continue;
                    // It grows out of the gun's side, so that's where it hinges.
                    Vector3 off = t.position - middle, way = Vector3.ProjectOnPlane(off, transform.forward);
                    if (way.magnitude < 0.02f * size) way = -transform.up;
                    way.Normalize();
                    Vector3 root = t.position - way * (cfg.pipBody != null ? cfg.pipBody.partArm * 0.5f * size : 0f);
                    var swing = p.jiggle[i].Swing(root, way, p.motion.loose, size, cfg.pipBody, dt);
                    t.position = root + swing * (t.position - root);
                    t.rotation = swing * t.rotation;
                }
            }
        }

        /// <summary>How full a living feed's sac is, or how deep the breath, 0 to 1. The gun swells with it, and shivers when it's full.</summary>
        public float Pressure { get; set; }

        /// <summary>How fast a heavy gun's rotor turns, and how hot it is, both 0 to 1.</summary>
        public float Turning { get; set; }
        public float Heat { get; set; }
        Transform rotor;
        readonly List<Renderer> hot = new();
        float rotorAngle, shownHeat;
        MaterialPropertyBlock hotBlock;

        void TurnRotor(float dt)
        {
            if (cfg.spin == null || bodyModel == null) return;
            if (rotor == null)
            {
                rotor = FindChild(bodyModel.transform, cfg.spin.rotorBone);
                hot.Clear();
                foreach (var r in bodyModel.GetComponentsInChildren<Renderer>(true)) if (ShortName(cfg, r.name) == cfg.spin.hotModule) hot.Add(r);
            }
            if (rotor == null) return;
            rotorAngle = Mathf.Repeat(rotorAngle + Turning * cfg.spin.turns * 360f * dt, 360f);
            rotor.rotation = Quaternion.AngleAxis(rotorAngle, transform.forward) * rotor.rotation;
            if (Mathf.Approximately(Heat, shownHeat)) return;
            shownHeat = Heat;
            hotBlock ??= new MaterialPropertyBlock();
            hotBlock.SetColor(EmissionColorId, cfg.spin.hotGlow * (Heat * Heat));
            foreach (var r in hot) if (r != null) r.SetPropertyBlock(hotBlock);
        }

        void SwellSac()
        {
            var (bone, swell) = cfg.spores != null ? (cfg.spores.sacBone, cfg.spores.swell) : cfg.breath != null ? (cfg.breath.swellBone, cfg.breath.swell)
                : cfg.burst != null ? (cfg.burst.flareBone, cfg.burst.flare) : cfg.payload != null ? (cfg.payload.fillBone, cfg.payload.fill)
                : cfg.jet != null ? (cfg.jet.fillBone, cfg.jet.fill) : (null, 0f);
            if (bodyModel == null || string.IsNullOrEmpty(bone)) return;
            if (sac == null && (sac = FindChild(bodyModel.transform, bone)) == null) return;
            // A tank that empties shrinks and fills up again; the others swell past their size.
            float full = cfg.payload != null || cfg.jet != null ? 1f - swell * (1f - Pressure) : 1f + swell * Pressure;
            float shiver = Pressure >= 1f && (cfg.spores != null || cfg.breath != null) ? 0.05f * Mathf.Sin(Time.time * 45f) : 0f;
            sac.localScale = boneRest.TryGetValue(sac, out var rest) ? rest.scale * (full + shiver) : sac.localScale;
        }
        Transform sac;

        void KickParts(int mutation, bool onFire)
        {
            float v = Mathf.Sqrt(cfg.partStiffness);
            foreach (var p in liveParts)
                if (mutation < 0 || p.mutation == mutation)
                {
                    // A shot throws them back on their springs. Doing their own thing, they swell for a moment.
                    if (!onFire) p.popVel += p.motion.actionKick * v;
                    else if (p.jiggle != null && cfg.pipBody != null)
                        for (int i = 0; i < p.jiggle.Length; i++) p.jiggle[i].Push(transform.forward * (-p.motion.fireKick * cfg.pipBody.shotThrow));
                }
        }

        /// <summary>A mutation just did its thing (claw snap, bolt, spore drop): its parts flinch.</summary>
        public void OnMutationActed(int mutation) { if (cfg != null) KickParts(mutation, false); }

        /// <summary>Middle of a mutation's parts on the gun, or the muzzle if it shows none.</summary>
        /// <summary>A still copy of everything a mutation has on the gun, hung by its middle. Null if it shows nothing.</summary>
        public Transform CopyParts(int mutation, Transform parent)
        {
            var found = new List<Renderer>();
            foreach (var p in liveParts)
                if (p.mutation == mutation && p.shown != null) found.AddRange(p.shown.GetComponentsInChildren<Renderer>(false));
            if (found.Count == 0) return null;
            var box = found[0].bounds;
            foreach (var r in found) box.Encapsulate(r.bounds);
            var root = new GameObject("Copy").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(box.center, transform.rotation);
            foreach (var r in found)
            {
                Mesh mesh;
                if (r is SkinnedMeshRenderer skin)
                {
                    mesh = new Mesh();
                    skin.BakeMesh(mesh, true);
                }
                else if (r.TryGetComponent<MeshFilter>(out var filter)) mesh = filter.sharedMesh;
                else continue;
                var piece = new GameObject(r.name).transform;
                piece.SetParent(root, false);
                piece.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                piece.localScale = r.transform.lossyScale;
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                piece.gameObject.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }
            return root;
        }

        public Vector3 PartCenter(int mutation)
        {
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var p in liveParts)
                if (p.mutation == mutation)
                    foreach (var t in p.targets)
                        if (t != null) { sum += t.position; n++; }
            return n > 0 ? sum / n : muzzle.position;
        }

        /// <summary>
        /// Rebuilds the mutation parts on the sockets and resizes the gun for the current levels.
        /// Called whenever any mutation level changes. Parts of a mutation that just went up grow in
        /// (new) or swell (bigger). Returns true if any mutation went up since the last call.
        /// </summary>
        public bool ApplyMutations(MutationSystem mutations, bool settled = false)
        {
            if (settled) shownLevels = null;   // parts appear full size instead of growing in
            // Bones are shared with the model, so put them back to rest before the parts are rebuilt.
            ResetParts();
            var previous = new Dictionary<(int, int), LivePart>();
            foreach (var p in liveParts) previous[(p.mutation, p.index)] = p;
            liveParts.Clear();
            bool first = shownLevels == null || shownLevels.Length != mutations.Count;
            if (first) shownLevels = new int[mutations.Count];
            bool grewAny = false;

            foreach (var go in mutationParts) Destroy(go);
            mutationParts.Clear();

            // Module meshes built into the gun model: hide every one a mutation owns, then show
            // the unlocked ones below.
            for (int m = 0; m < mutations.Count; m++)
                foreach (var mp in mutations.Config(m).parts)
                    if (FindModule(mp.bodyModule) is { } hidden) hidden.SetActive(false);
            foreach (var part in optionalModules) part.SetActive(false);
            foreach (var part in cfg.baseModules)
                if (FindModule(part) is { } own)
                {
                    bool kept = cfg.chassisModules.Contains(part);
                    own.SetActive(assembly == Assembly.Complete || kept);
                    if (kept) Bare(cfg, own.GetComponent<Renderer>(), assembly != Assembly.Complete);
                }
            int total = 0;
            for (int m = 0; m < mutations.Count; m++) total += mutations.Level(m);
            foreach (var g in cfg.growthModules)
                if (total >= g.totalLevels && FindModule(g.module) is { } grown) grown.SetActive(true);
            // The tongue belongs to the creature, so it stays even while its mutation is locked.
            if (cfg.tongueAlwaysOut && assembly == Assembly.Complete && FindModule(cfg.tongueModule) is { } ownTongue) ownTongue.SetActive(true);

            tongueLevel = 0;
            for (int m = 0; m < mutations.Count; m++)
            {
                int level = assembly == Assembly.Complete ? mutations.Level(m) : 0;   // an empty chassis has nothing growing on it
                int before = first ? level : shownLevels[m];
                shownLevels[m] = level;
                bool grew = level > before;
                grewAny |= grew;
                if (level <= 0) continue;
                foreach (var mp in mutations.Config(m).parts)
                    if (!string.IsNullOrEmpty(cfg.tongueModule) && mp.bodyModule == cfg.tongueModule) tongueLevel = Mathf.Max(tongueLevel, level);
                var parts = mutations.Config(m).parts;
                for (int i = 0; i < parts.Count; i++)
                {
                    var mp = parts[i];
                    if (mp.level > level || (mp.lastLevel > 0 && level > mp.lastLevel)) continue;
                    var live = new LivePart
                    {
                        mutation = m, index = i, motion = mp.motion,
                        size = 1f + mp.growthPerLevel * (level - mp.level),
                    };
                    if (!settled && previous.TryGetValue((m, i), out var old)) { live.pop = old.pop; live.popVel = old.popVel; }
                    if (grew) { live.pop = before < mp.level ? 0f : cfg.partLevelUpDip; live.popVel = 0f; }

                    if (!string.IsNullOrEmpty(mp.bodyModule))
                    {
                        var module = FindModule(mp.bodyModule);
                        if (module != null)
                        {
                            module.SetActive(true);
                            live.shown = module;
                            AddBones(live, mp.bones);
                            liveParts.Add(live);
                            continue;
                        }
                        Debug.LogWarning($"{mutations.Config(m).displayName}: gun model has no part named '{mp.bodyModule}'. Using the socket part instead.");
                    }
                    if (mp.spikes.count > 0)
                    {
                        // Built once per part and kept, since the mutation parts are rebuilt on every level change.
                        if (!spikeMeshes.TryGetValue((m, i), out var spikeMesh))
                            spikeMeshes[(m, i)] = spikeMesh = BuildSpikes(mp.spikes, m * 31 + i);
                        var spikeGo = new GameObject(string.IsNullOrEmpty(mp.part.name) ? "Spikes" : mp.part.name);
                        spikeGo.transform.SetParent(growth != null ? growth : transform, false);
                        spikeGo.transform.localPosition = bodyCenter;
                        spikeGo.AddComponent<MeshFilter>().sharedMesh = spikeMesh;
                        var spikeRenderer = spikeGo.AddComponent<MeshRenderer>();
                        spikeRenderer.sharedMaterial = materials.Get(mp.spikes.color);
                        spikeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mutationParts.Add(spikeGo);
                        live.shown = spikeGo;
                        live.spines = true;
                        live.targets = new[] { spikeGo.transform };
                        live.restScale = new[] { Vector3.one };
                        live.restRot = new[] { Quaternion.identity };
                        liveParts.Add(live);
                        continue;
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
                        go.transform.localRotation = Quaternion.Euler(mp.part.rotation);
                        go.transform.localScale = mp.part.scale;
                    }
                    go.transform.localPosition += Settle(mp);
                    go.transform.localScale *= Hug(mp);
                    mutationParts.Add(go);
                    live.shown = go;
                    live.targets = new[] { go.transform };
                    live.restScale = new[] { go.transform.localScale };
                    live.restRot = new[] { go.transform.localRotation };
                    liveParts.Add(live);
                }
            }

            baseScale = Mathf.Min(1f + cfg.growthPerLevel * mutations.TotalLevels, cfg.maxScale);
            SetScale(baseScale);
            return grewAny && !first;
        }

        void AddBones(LivePart live, string[] boneNames)
        {
            var found = new List<Transform>();
            if (boneNames != null && bodyModel != null)
                foreach (var name in boneNames)
                {
                    var b = FindChild(bodyModel.transform, name);
                    if (b != null) found.Add(b);
                    else Debug.LogWarning($"Gun model has no bone named '{name}' for a mutation part.");
                }
            live.targets = found.ToArray();
            live.restScale = new Vector3[found.Count];
            live.restRot = new Quaternion[found.Count];
            for (int i = 0; i < found.Count; i++)
            {
                if (!boneRest.TryGetValue(found[i], out var rest)) rest = (found[i].localScale, found[i].localRotation);
                live.restScale[i] = rest.scale;
                live.restRot[i] = rest.rot;
            }
        }

        /// <summary>While set, the gun points at the crosshair's aim point (the player is aiming by hand).</summary>
        public bool AimAtCrosshair { get; set; }

        /// <summary>
        /// Swings the gun toward GunSim's own target (auto-aim), or the crosshair while the player
        /// aims, or back to facing forward.
        /// </summary>
        public void UpdateAim(float dt)
        {
            int target = sim.Target;
            if (target >= 0 && horde.IsAlive(target))
            {
                Vector3 to = horde.Center(target) - transform.position;
                if (to.sqrMagnitude > 1e-4f) aimDirection = to.normalized;
            }
            else if (AimAtCrosshair)
            {
                Vector3 to = sim.AimPoint - transform.position;
                if (to.sqrMagnitude > 1e-4f) aimDirection = to.normalized;
            }
            else
            {
                aimDirection = Vector3.RotateTowards(aimDirection, holder.forward, cfg.aimTurnSpeed * Mathf.Deg2Rad * dt, 0f);
            }
        }

        /// <summary>Points the gun straight ahead at once, for a posed character.</summary>
        public void AimAhead() => aimDirection = holder.forward;

        /// <summary>Swells the gun for a moment, as if swallowing.</summary>
        /// <param name="force">Restart even mid-gulp (a mutation unlock outranks a kill).</param>
        public void Gulp(float extraScale, float duration, bool force = false)
        {
            if (force) chompsLeft = 0;
            Swallow();
            // Mid-gulp, ignore new ones so a stream of kills reads as gulps, not a jitter.
            if (!force && gulpLeft > duration * 0.5f) return;
            if (force) gulpAmount = 0f;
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
                SetScale(baseScale * (1f + gulpAmount * Mathf.Sin(k * Mathf.PI)));
                if (gulpLeft <= 0f) gulpAmount = 0f;
            }
            // Behind a menu the run is frozen, but Pip still blinks and looks about.
            float animDt = GameMenu.Frozen ? Time.unscaledDeltaTime : Time.deltaTime;
            UpdatePose(animDt);
            ResetParts();   // before the idle clip, so bones it doesn't key don't stack up
            AnimateRig(animDt);
            AnimateParts(animDt);
            TurnRotor(animDt);
            SwellSac();
            MoveTongue(animDt);
        }

        // ---------- on the surgery table ----------

        /// <summary>When set, the gun sits here instead of in the scavenger's hand.</summary>
        public Transform PosedAt { get; set; }
        /// <summary>Something has hold of a part: how far the whole gun is dragged, world space.</summary>
        public Vector3 Tug { get; set; }
        /// <summary>0 calm to 1 terrified: shakes, stares, chatters, pulls its tongue in.</summary>
        public float Fear { get; set; }
        /// <summary>What it can't stop looking at.</summary>
        public Vector3? Watching { get; set; }
        float pain;

        /// <summary>It hurts, 0 to 1 and beyond: the jaw flies open, the head jerks, the eye screws shut.</summary>
        public void Hurt(float amount)
        {
            if (cfg == null || amount <= 0f) return;
            pain = Mathf.Min(1.5f, Mathf.Max(pain, amount));
            jawVel += cfg.painJaw * amount * Mathf.Sqrt(cfg.jawStiffness);
            tiltVel += (Random.value < 0.5f ? -1f : 1f) * cfg.painTilt * amount * Mathf.Sqrt(cfg.tiltStiffness);
            hurtLeft = cfg.hurtTime;
        }

        /// <summary>Hides or shows everything a mutation put on the gun, e.g. while a copy of it is being pulled off.</summary>
        public void ShowParts(int mutation, bool on)
        {
            foreach (var p in liveParts)
                if (p.mutation == mutation && p.shown != null) p.shown.SetActive(on);
        }

        // Smooth shaking from noise, so it reads as trembling and not as static.
        Vector3 Shake(float seed)
        {
            float t = Time.unscaledTime * cfg.fearShakeRate;
            return new Vector3(Mathf.PerlinNoise(t, seed) - 0.5f, Mathf.PerlinNoise(t, seed + 7f) - 0.5f, Mathf.PerlinNoise(t, seed + 13f) - 0.5f) * 2f;
        }

        // The eye rolls to follow, as far as it can.
        void WatchWith(Transform eye)
        {
            if (eye == null || Watching is not { } at) return;
            Vector3 middle = growth != null ? growth.TransformPoint(bodyCenter) : transform.position;
            Vector3 gaze = cfg.eyeSideways ? transform.right * Mathf.Sign(Vector3.Dot(eye.position - middle, transform.right)) : transform.forward;
            Vector3 to = Vector3.RotateTowards(gaze, (at - eye.position).normalized, cfg.watchAngle * Mathf.Deg2Rad, 0f);
            eye.rotation = Quaternion.FromToRotation(gaze, to) * eye.rotation;
        }

        // Follows the player in LateUpdate, after movement, so it doesn't lag a frame behind.
        void UpdatePose(float dt)
        {
            if (PosedAt != null)
            {
                float nerves = Fear + pain * 2.5f;
                transform.SetPositionAndRotation(PosedAt.position + Tug + PosedAt.rotation * Shake(1f) * (cfg.fearShake * nerves),
                    PosedAt.rotation * Quaternion.Euler(Shake(31f) * (cfg.fearShakeAngle * nerves)));
                return;
            }
            transform.position = holder.TransformPoint(cfg.holdOffset);
            Quaternion want = Quaternion.LookRotation(aimDirection, Vector3.up);
            transform.rotation = dt <= 0f ? want : Quaternion.RotateTowards(transform.rotation, want, cfg.aimTurnSpeed * dt);
        }
    }
}

