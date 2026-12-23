using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The operating room's objects: parts cut loose, the marks they leave on the patient, and card pictures.</summary>
    public sealed partial class SurgeryStage
    {
        // A part off the patient: carried, falling or on its way in.
        sealed class Loose
        {
            public GraftConfig graft;   // null: Pip himself, before the first operation
            public Transform root;
            public Vector3 home;        // where its middle belongs, in the gun's own space (weapon parts)
            public Vector3 velocity, spin;
            public float size = 1f, age, drip;
            public bool falling;
        }

        const float LooseSeconds = 6f;

        readonly Dictionary<string, List<GameObject>> marks = new();   // staples and patches, by graft
        readonly List<(Transform at, string mount, float left, float next)> wounds = new();
        readonly List<Loose> dropped = new();
        readonly Dictionary<string, RenderTexture> icons = new();

        Color Meat => run.Config.gore != null ? run.Config.gore.meat : new Color(0.75f, 0.16f, 0.2f);
        Color Blood => run.Config.gore != null ? run.Config.gore.blood : new Color(0.62f, 0.02f, 0.05f);
        Color Bone => run.Config.gore != null ? run.Config.gore.bone : new Color(0.95f, 0.88f, 0.72f);

        static bool IsWeapon(GraftConfig g) => g.mutation != null;
        static Color SkinOf(GraftConfig g) => g.species != null ? g.species.uiColor : g.graftColor;
        int MutationIndex(GraftConfig g) => g.mutation != null ? run.Mutations.IndexOf(g.mutation) : -1;

        GameObject Shape(PartDef part, Transform parent)
        {
            var go = mats.Primitive(part.shape, part.color, parent, part.name, keepCollider: false);
            go.transform.localPosition = part.offset;
            go.transform.localRotation = Quaternion.Euler(part.rotation);
            go.transform.localScale = part.scale;
            return go;
        }

        // A lump of flesh, sized in the parent's own units.
        Transform Flesh(Transform parent, Vector3 localAt, Vector3 localSize, Color color)
        {
            var go = new GameObject("Flesh");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localAt;
            go.transform.localScale = localSize;
            go.AddComponent<MeshFilter>().sharedMesh = GoreRenderer.Lump;
            go.AddComponent<MeshRenderer>().sharedMaterial = GoreRenderer.Wet(mats, color, 0.7f);
            return go.transform;
        }

        Transform BoneStick(Transform parent)
        {
            var go = new GameObject("Bone");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = GoreRenderer.BoneShape;
            go.AddComponent<MeshRenderer>().sharedMaterial = mats.Get(Bone);
            return go.transform;
        }

        // Dried blood that was here before: ragged, on the sheet, the wall and the floor.
        void Dried(SurgeryConfig.DriedStain stain, int i)
        {
            var go = new GameObject("Dried Stain");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = stain.at;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, stain.facing.sqrMagnitude > 0f ? stain.facing : Vector3.up) * Quaternion.Euler(0f, stain.turn, 0f);
            go.transform.localScale = new Vector3(stain.size.x, 1f, stain.size.y);
            go.AddComponent<MeshFilter>().sharedMesh = GoreRenderer.Stain(i);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GoreRenderer.Wet(mats, stain.color, 0f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- making a part ----------

        // A copy of a part to hold: the pieces it would put on the gun, or a lump of the creature for a body
        // part, with raw meat where it was cut.
        Loose MakePart(GraftConfig graft, int rank)
        {
            var root = new GameObject("Part " + graft.id).transform;
            root.SetParent(transform, false);
            var pieces = new GameObject("Pieces").transform;
            pieces.SetParent(root, false);
            bool weapon = IsWeapon(graft);
            bool shaped = !weapon && graft.worn.Count > 0;   // a body part with a look of its own
            Vector3 middle = Vector3.zero;
            if (weapon) BuildPieces(graft.mutation, rank, pieces);
            else if (shaped) middle = BuildWorn(graft, rank, pieces);
            else
            {
                Color skin = SkinOf(graft);
                Flesh(pieces, Vector3.zero, new Vector3(0.2f, 0.15f, 0.17f), Color.Lerp(skin, Meat, 0.2f));
                Flesh(pieces, new Vector3(0.07f, 0.04f, -0.03f), Vector3.one * 0.12f, Color.Lerp(skin, Meat, 0.6f));
                var stick = BoneStick(pieces);
                stick.localPosition = new Vector3(-0.11f, 0.02f, 0f);
                stick.localRotation = Quaternion.Euler(0f, 0f, 70f);
                stick.localScale = new Vector3(0.035f, 0.07f, 0.035f);
            }

            var loose = new Loose { graft = graft, root = root };
            if (TryBounds(pieces, out var box))
            {
                loose.home = pieces.InverseTransformPoint(box.center);
                // A body part hangs by the middle of its pieces, so it comes off exactly where it was.
                pieces.localPosition -= shaped ? middle : box.center - root.position;
                float widest = Mathf.Max(box.size.x, box.size.y, box.size.z);
                // Small things are held bigger, so they can be seen and grabbed.
                loose.size = (weapon ? GunScale : 1f) * Mathf.Max(1f, 0.2f / Mathf.Max(0.01f, widest));
                if (weapon || shaped)
                {
                    Vector3 cut = Vector3.down * (box.extents.y * 0.75f);
                    float wide = Mathf.Clamp(widest * 0.4f, 0.04f, 0.12f);
                    Flesh(root, cut, Vector3.one * wide, Meat);
                    var nub = BoneStick(root);
                    nub.localPosition = cut + Vector3.down * (wide * 0.35f);
                    nub.localScale = new Vector3(wide * 0.25f, wide * 0.3f, wide * 0.25f);
                }
            }
            root.localScale = Vector3.one * loose.size;
            return loose;
        }

        // The main lump of what a body part puts on the hero, laid out as it is on them. Returns the middle of it.
        Vector3 BuildWorn(GraftConfig graft, int rank, Transform parent)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var at in HeroFit.Of(heroModel, graft))
            {
                if (!at.main) continue;
                var p = graft.worn[at.piece];
                var holder = new GameObject("Piece").transform;
                holder.SetParent(parent, false);
                holder.SetLocalPositionAndRotation(at.restAt, at.restTurn);
                holder.localScale = at.restScale * (1f + p.growthPerRank * (rank - 1));
                mats.Convert(new PrefabModel { prefab = p.model.prefab, scale = 1f }.Spawn(holder, p.model.prefab.name));
                sum += at.restAt;
                n++;
            }
            return n > 0 ? sum / n : Vector3.zero;
        }

        // Turns the hero so the place a part goes is on the camera's side.
        void FaceSite(GraftConfig graft)
        {
            if (graft == null || IsWeapon(graft) || worn == null || !worn.Site(graft, out _, out var faces, out _)) return;
            Vector3 flat = Vector3.ProjectOnPlane(faces, Vector3.up), to = Vector3.ProjectOnPlane(transform.position + cfg.heroCameraAt - hero.position, Vector3.up);
            if (flat.sqrMagnitude < 0.05f || Vector3.Angle(flat, to) < 70f) return;
            // Turning left takes yaw up, the way dragging does.
            yawWanted = yaw - Mathf.Clamp(Vector3.SignedAngle(flat, to, Vector3.up), -180f, 180f) * 0.85f;
        }
        float? yawWanted;

        // Everything a mutation shows on the gun at this rank, laid out as it sits there.
        void BuildPieces(MutationConfig mutation, int rank, Transform parent)
        {
            var gun = run.GunInUse;
            var modules = new HashSet<string>();
            for (int i = 0; i < mutation.parts.Count; i++)
            {
                var p = mutation.parts[i];
                if (p.level > rank || (p.lastLevel > 0 && rank > p.lastLevel)) continue;
                if (!string.IsNullOrEmpty(p.bodyModule)) { modules.Add(p.bodyModule); continue; }
                if (p.spikes.count > 0)
                {
                    var coat = new GameObject("Spines").transform;
                    coat.SetParent(parent, false);
                    coat.localPosition = pip.BodyCenter;
                    coat.gameObject.AddComponent<MeshFilter>().sharedMesh = pip.BuildSpikes(p.spikes, i);
                    coat.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mats.Get(p.spikes.color);
                    Flesh(coat, Vector3.zero, pip.BodyExtents * 1.5f, Color.Lerp(p.spikes.color, Meat, 0.4f));
                    continue;
                }
                var socket = pip.GetSocket(p.socket);
                var at = new GameObject("Socket").transform;
                at.SetParent(parent, false);
                if (socket != null) at.localPosition = socket.localPosition + pip.Settle(p);
                var piece = p.model.Spawn(at, p.part.name);
                if (piece != null) { mats.Convert(piece); piece.transform.localScale *= pip.Hug(p); }
                else Shape(p.part, at);
            }
            if (modules.Count > 0) GunController.SpawnParts(gun, parent, mats, modules.Contains);
        }

        /// <summary>Pip before the first operation. Null after it, or with stand-in shapes.</summary>
        LoosePip whole;

        // He watches whoever's holding the knife, and the closer it gets the less he likes it.
        void Dread(Camera cam)
        {
            if (whole == null) return;
            whole.LookAt = cam.transform.position;
            whole.Fear = Mathf.MoveTowards(whole.Fear, held == loosePip && held != null ? 1f : 0.45f, Time.unscaledDeltaTime * 1.4f);
        }

        // Pip before the first operation, whole and looking at you.
        Loose MakePip()
        {
            const float size = 0.62f;
            var root = new GameObject("Pip").transform;
            root.SetParent(transform, false);
            var pieces = new GameObject("Pieces").transform;
            pieces.SetParent(root, false);
            if (campaign.opening.pipLook.IsSet)
            {
                whole = LoosePip.Build(campaign.opening.pipLook, mats, pieces);
                whole.HasSeed = false;   // it's what he's lost first
                pieces.localScale = Vector3.one * campaign.opening.pipLookScale;
            }
            else foreach (var part in campaign.opening.pipParts) Shape(part, pieces);
            pieces.localPosition = Vector3.down * 0.3f;
            root.localScale = Vector3.one * size;
            return new Loose { root = root, size = size, home = pip.BodyCenter };
        }

        static bool TryBounds(Transform root, out Bounds box)
        {
            box = default;
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!any) { box = r.bounds; any = true; }
                else box.Encapsulate(r.bounds);
            }
            return any;
        }

        /// <summary>A picture of a part for its card, or null until it's been made.</summary>
        public Texture Icon(GraftConfig graft) => icons.TryGetValue(graft.id, out var done) ? done : null;

        // Two a frame, so opening the table doesn't stall. Never from OnGUI: a camera can't render there.
        void MakeIcons()
        {
            int made = 0;
            foreach (var g in campaign.grafts)
                if (g != null && !icons.ContainsKey(g.id))
                {
                    icons[g.id] = Photograph(g);
                    if (++made >= 2) return;
                }
        }

        RenderTexture Photograph(GraftConfig graft)
        {
            var rt = new RenderTexture(160, 160, 16) { name = "Icon " + graft.id, antiAliasing = 4 };
            var part = MakePart(graft, 1);
            part.root.SetPositionAndRotation(transform.position + Vector3.down * 40f, Quaternion.Euler(-12f, 35f, 0f));
            TryBounds(part.root, out var box);
            var light = new GameObject("Icon Light").AddComponent<Light>();
            light.transform.position = box.center + new Vector3(-0.8f, 1.1f, -1.2f);
            light.type = LightType.Point;
            light.range = 6f;
            light.intensity = 5f;
            var cam = new GameObject("Icon Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.06f, 0.09f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(box.extents.x, box.extents.y, 0.02f) * 1.2f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 6f;
            cam.transform.position = box.center + Vector3.back * 3f;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            DestroyImmediate(cam.gameObject);
            DestroyImmediate(light.gameObject);
            DestroyImmediate(part.root.gameObject);
            return rt;
        }

        // ---------- where things go ----------

        IEnumerable<GraftConfig> Fitted()
        {
            foreach (var g in campaign.grafts)
            {
                if (g == null) continue;
                int m = MutationIndex(g);
                if (IsWeapon(g) ? m >= 0 && run.Mutations.Level(m) > 0 : run.Sim.Body != null && run.Sim.Body.Graft(g.trait) == g) yield return g;
            }
        }

        // The world point a part goes in at.
        Vector3 SitePoint(GraftConfig graft, Vector3 home)
        {
            if (graft == null) return pip.transform.TransformPoint(home);
            if (IsWeapon(graft))
            {
                int m = MutationIndex(graft);
                return run.Mutations.Level(m) > 0 ? pip.PartCenter(m) : pip.transform.TransformPoint(home);
            }
            if (worn != null && worn.Site(graft, out var site, out _, out _)) return site;
            foreach (var s in cfg.bodySites)
                if (s.mount == graft.mount && heroBones.TryGetValue(s.bone, out var bone)) return bone.position + hero.rotation * s.offset;
            return hero.position + Vector3.up;
        }

        Transform Anchor(GraftConfig graft)
        {
            if (IsWeapon(graft)) return pip.transform;
            foreach (var s in cfg.bodySites)
                if (s.mount == graft.mount && heroBones.TryGetValue(s.bone, out var bone)) return bone;
            return hero;
        }

        // From a point on the patient towards the camera: the side marks go on.
        Vector3 CameraSide(Vector3 at)
        {
            Vector3 to = transform.position + (Mode == Patient.Gun ? cfg.cameraAt : cfg.heroCameraAt) - at;
            return to.sqrMagnitude > 1e-4f ? to.normalized : Vector3.back;
        }

        // How far out from a part's middle its near surface is.
        float SurfaceDepth(GraftConfig graft) => IsWeapon(graft) ? pip.BodyExtents.x * GunScale * 1.2f : 0.06f;

        // The gun's skin, looked for from the camera's side: at the point itself, then ever nearer the middle of
        // the body, so something stuck out in front (a tongue) is still fastened to the gun and not the air.
        bool OnSkin(Vector3 at, Vector3 off, out Vector3 point)
        {
            var gun = pip.transform;
            Vector3 body = gun.TransformPoint(pip.BodyCenter);
            for (float k = 0f; k < 0.95f; k += 0.15f)
            {
                Vector3 around = Vector3.Lerp(at, body, k), side = CameraSide(around);
                Vector3 from = around + off + side;
                float d = pip.Reach(gun.InverseTransformPoint(from), gun.InverseTransformDirection(-side)) * gun.lossyScale.x;
                if (float.IsInfinity(d)) continue;
                point = from - side * d;
                return true;
            }
            point = at;
            return false;
        }

        // ---------- marks that stay ----------

        void ClearMarks()
        {
            foreach (var list in marks.Values) foreach (var go in list) if (go != null) Destroy(go);
            marks.Clear();
            worn?.Show(System.Array.Empty<(GraftConfig, int)>());
        }

        void MarkFitted()
        {
            ClearMarks();
            foreach (var graft in Fitted())
            {
                if (!IsWeapon(graft)) Patch(graft);
                StapleAll(graft);
            }
        }

        void Mark(GraftConfig graft, Transform thing)
        {
            thing.SetParent(Anchor(graft), true);
            if (!marks.TryGetValue(graft.id, out var list)) marks[graft.id] = list = new List<GameObject>();
            list.Add(thing.gameObject);
        }

        void Unmark(GraftConfig graft)
        {
            if (!IsWeapon(graft)) worn?.Take(graft);
            if (!marks.TryGetValue(graft.id, out var list)) return;
            foreach (var go in list) if (go != null) Destroy(go);
            marks.Remove(graft.id);
        }

        // What stays sewn into the scavenger: the part itself, or a lump of the creature if it has no look yet.
        void Patch(GraftConfig graft)
        {
            if (worn != null && worn.Put(graft, Mathf.Max(1, run.Sim.Body?.Rank(graft.trait) ?? 1))) return;
            Vector3 at = SitePoint(graft, Vector3.zero);
            var patch = Flesh(transform, transform.InverseTransformPoint(at), new Vector3(0.17f, 0.15f, 0.12f), Color.Lerp(SkinOf(graft), Meat, 0.15f));
            patch.rotation = hero.rotation;
            Mark(graft, patch);
        }

        readonly Dictionary<string, List<GunController.Seam>> seams = new();

        // Where a part on the gun can be stapled. Worked out once for each gun, part and rank.
        List<GunController.Seam> SeamsOf(GraftConfig graft)
        {
            int m = MutationIndex(graft);
            string key = run.GunInUse.name + "/" + graft.id + "/" + run.Mutations.Level(m);
            if (!seams.TryGetValue(key, out var found)) seams[key] = found = pip.Seams(m, cfg.staples, cfg.seamWithin);
            return found;
        }

        int StaplesFor(GraftConfig graft) => IsWeapon(graft) ? SeamsOf(graft).Count : cfg.staples;

        void StapleAll(GraftConfig graft)
        {
            for (int i = 0; i < StaplesFor(graft); i++) Staple(graft, i);
        }

        // One staple, and where it is. On the gun it bites across the edge of the part; on the body it goes
        // round the lump that was sewn on.
        Vector3 Staple(GraftConfig graft, int i)
        {
            Vector3 at, normal, across;
            if (IsWeapon(graft))
            {
                var seam = SeamsOf(graft)[i];
                var gun = pip.transform;
                at = gun.TransformPoint(seam.at);
                normal = gun.TransformDirection(seam.normal);
                across = gun.TransformDirection(seam.across);
            }
            else
            {
                Vector3 middle = SitePoint(graft, Vector3.zero);
                float a = (i + 0.5f) * Mathf.PI * 2f / Mathf.Max(1, cfg.staples) + 0.4f, out01 = 0.085f, lift = 0.045f;
                var facing = Quaternion.LookRotation(CameraSide(middle));
                if (worn != null && worn.Rim(graft, i, out var edge, out var faces, out float wide))
                {
                    middle = edge;
                    facing = Quaternion.LookRotation(faces);
                    (out01, lift) = (wide * 0.46f, wide * 0.05f);
                }
                across = facing * new Vector3(-Mathf.Cos(a), -Mathf.Sin(a), 0f);
                normal = facing * Vector3.forward;
                at = middle - across * out01 + normal * lift;
            }
            var staple = new GameObject("Staple");
            staple.transform.SetParent(transform, false);
            staple.transform.SetPositionAndRotation(at, Quaternion.LookRotation(across, normal));
            staple.transform.localScale = Vector3.one * cfg.stapleSize;
            staple.AddComponent<MeshFilter>().sharedMesh = GoreRenderer.StapleShape;
            staple.AddComponent<MeshRenderer>().sharedMaterial = mats.Get(cfg.stapleColor);
            var bruise = Flesh(staple.transform, Vector3.zero, new Vector3(0.9f, 0.16f, 1.25f), Meat);
            bruise.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Mark(graft, staple.transform);
            return at;
        }

        void Wound(GraftConfig graft, Vector3 at)
        {
            float wide = IsWeapon(graft) ? 0.1f * GunScale : 0.13f;
            Vector3 where = IsWeapon(graft) && OnSkin(at, Vector3.zero, out var skin) ? skin : at + CameraSide(at) * (SurfaceDepth(graft) * 0.8f);
            var hole = Flesh(transform, transform.InverseTransformPoint(where), Vector3.one * wide, Meat);
            Flesh(hole, hole.InverseTransformDirection(CameraSide(at)) * 0.3f, Vector3.one * 0.6f, Blood);
            hole.SetParent(Anchor(graft), true);
            wounds.Add((hole, graft.mount, cfg.woundDrips, 0f));
        }

        // A new part covers the hole the last one left.
        void CloseWound(GraftConfig graft)
        {
            for (int i = wounds.Count - 1; i >= 0; i--)
            {
                if (wounds[i].mount != graft.mount) continue;
                if (wounds[i].at != null) Destroy(wounds[i].at.gameObject);
                wounds.RemoveAt(i);
            }
        }

        void TickWounds(float dt)
        {
            for (int i = 0; i < wounds.Count; i++)
            {
                var (at, mount, left, nextDrop) = wounds[i];
                if (at == null || left <= 0f) continue;   // dry, but still a hole
                left -= dt;
                nextDrop -= dt;
                if (nextDrop <= 0f)
                {
                    nextDrop = Mathf.Lerp(0.45f, 0.07f, left / Mathf.Max(0.1f, cfg.woundDrips));
                    if (at.gameObject.activeInHierarchy) gore?.Spray(at.position, Vector3.down, 1, 0.3f, 0.5f, 1.2f);
                }
                wounds[i] = (at, mount, left, nextDrop);
            }
        }

        // ---------- loose on the bench ----------

        void Bleed(Loose part, float dt, float every)
        {
            if (part.graft == null || gore == null) return;
            part.drip -= dt;
            if (part.drip > 0f) return;
            part.drip = every;
            gore.Spray(part.root.position + Vector3.down * 0.06f, Vector3.down, 1, 0.3f, 0.4f);
        }

        void TickDropped(float dt)
        {
            for (int i = dropped.Count - 1; i >= 0; i--)
            {
                var d = dropped[i];
                d.age += dt;
                if (d.age > LooseSeconds) { Destroy(d.root.gameObject); dropped.RemoveAt(i); continue; }
                if (d.age > LooseSeconds - 0.6f) d.root.localScale *= Mathf.Exp(-6f * dt);
                if (!d.falling) continue;
                d.velocity += Vector3.down * (9f * dt);
                d.root.position += d.velocity * dt;
                d.root.Rotate(d.spin * dt, Space.World);
                Bleed(d, dt, 0.05f);
                Surface(d.root.position, out var floor, out _);
                if (d.velocity.y > 0f || d.root.position.y > floor.y + 0.06f) continue;
                d.falling = false;
                gore?.AddStain(floor, Vector3.up, 0.45f);
                gore?.Spray(floor + Vector3.up * 0.03f, Vector3.up, 14, 1.6f, 0.8f);
                Sounded?.Invoke(SurgeryCue.Stretch);
            }
        }
    }
}
