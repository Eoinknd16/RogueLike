using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// What the campaign's own places are built from: the brick vault with its blocked archway, creatures in
    /// jars, the crates found guns lie on, and the blood and clutter round a surgery table.
    /// </summary>
    public partial class CampaignSite
    {
        /// <summary>A model standing in the world. Null if it isn't set.</summary>
        /// <param name="solid">The player and shots stop at it.</param>
        GameObject Prop(in PrefabModel model, Transform parent, string propName, bool solid)
        {
            if (!model.IsSet) return null;
            // Inside a holder, whose own axes are plain ones: right, up and forward. An imported model's aren't.
            var go = new GameObject(propName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = model.offset;
            go.transform.localRotation = Quaternion.Euler(model.rotation);
            go.transform.localScale = Vector3.one * model.scale;
            var plain = model;
            plain.scale = 1f;
            plain.offset = plain.rotation = Vector3.zero;
            plain.Spawn(go.transform, "Model");
            // Only big things fade when they come between you and the camera.
            mats.Convert(go, scenery: true, nearFade: !solid);
            if (!solid) return go;
            var box = new GameObject("Solid").AddComponent<BoxCollider>();
            box.transform.SetParent(go.transform, false);
            bool any = false;
            var bounds = new Bounds();
            foreach (var f in go.GetComponentsInChildren<MeshFilter>())
            {
                // In the prop's own space, so turning it turns its box too.
                var to = go.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { bounds = new Bounds(corner, Vector3.zero); any = true; } else bounds.Encapsulate(corner);
                }
            }
            box.center = bounds.center;
            box.size = bounds.size;
            return go;
        }

        // A crate on the ground. Returns the middle of its lid.
        Vector3 Crate(Vector3 at, float yaw, float scale, Transform parent)
        {
            var model = cfg.crate;
            model.scale *= scale;
            var crate = Prop(model, parent, "Crate", solid: true);
            if (crate == null) return at;
            crate.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Block(at, 0.4f * model.scale, 0.4f * model.scale, at.y + cfg.crateHeight * model.scale);
            return at + Vector3.up * (cfg.crateHeight * model.scale);
        }

        // ---------- round a surgery table ----------

        // The bench has been used before: blood on the sheet and the ground, bones, things to carry it all in.
        void DressTable(Transform root)
        {
            foreach (var p in cfg.tableProps)
            {
                var go = Prop(p, root, "Prop", solid: true);
                if (go != null) go.transform.position = OnGround(go.transform.position) + Vector3.up * p.offset.y;
            }
            for (int i = 0; i < cfg.tableStains.Count; i++)
            {
                var stain = cfg.tableStains[i];
                var go = new GameObject("Dried Stain");
                go.transform.SetParent(root, false);
                go.transform.localPosition = stain.at;
                Vector3 up = stain.facing.sqrMagnitude > 0f ? stain.facing.normalized : Vector3.up;
                if (stain.at.y < 0.1f && up.y > 0.9f)
                {
                    // On the ground, lying the way it slopes.
                    Vector3 at = OnGround(go.transform.position);
                    const float d = 0.4f;
                    Vector3 lean = new(OnGround(at + Vector3.left * d).y - OnGround(at + Vector3.right * d).y, 2f * d, OnGround(at + Vector3.back * d).y - OnGround(at + Vector3.forward * d).y);
                    go.transform.position = at + Vector3.up * (0.02f + 0.004f * i);
                    go.transform.rotation = Quaternion.FromToRotation(Vector3.up, lean.normalized) * Quaternion.Euler(0f, stain.turn, 0f);
                }
                else go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, stain.turn, 0f);
                go.transform.localScale = new Vector3(stain.size.x, 1f, stain.size.y);
                go.AddComponent<MeshFilter>().sharedMesh = GoreRenderer.Stain(i);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = GoreRenderer.Wet(mats, stain.color, 0f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var b in cfg.tableBones)
            {
                var go = new GameObject("Bone");
                go.transform.SetParent(root, false);
                go.transform.localPosition = b.at;
                if (b.at.y < 0.3f) go.transform.position = OnGround(go.transform.position) + Vector3.up * b.at.y;
                go.transform.localRotation = Quaternion.Euler(b.rotation);
                go.transform.localScale = new Vector3(b.length * 0.55f, b.length * 0.5f, b.length * 0.55f);
                go.AddComponent<MeshFilter>().sharedMesh = GoreRenderer.BoneShape;
                go.AddComponent<MeshRenderer>().sharedMaterial = mats.Get(cfg.boneColor);
            }
        }

        // ---------- the vault ----------

        const float BrickHeight = 1.12f, BrickWidth = 2.02f;

        // Courses of brick from one corner to the next, their top level with the wall's.
        void Bricks(Transform root, Vector3 from, Vector3 to, float bottom, float top)
        {
            Vector3 along = to - from;
            float length = along.magnitude;
            int across = Mathf.Max(1, Mathf.RoundToInt(length / BrickWidth)), courses = Mathf.CeilToInt((top - bottom) / BrickHeight);
            var turn = Quaternion.LookRotation(Vector3.Cross(along / length, Vector3.up));
            // Mortar behind them, so no light comes through the joints.
            var core = mats.Primitive(PrimitiveType.Cube, cfg.vaultMortar, root, "Mortar", keepCollider: false).transform;
            core.SetPositionAndRotation((from + to) * 0.5f + Vector3.up * ((top + bottom) * 0.5f - (from.y + to.y) * 0.5f), turn);
            core.localScale = new Vector3(length, top - bottom - 0.1f, cfg.vaultWallThickness * 0.4f);
            for (int y = 0; y < courses; y++)
                for (int x = 0; x < across; x++)
                {
                    var go = Prop(cfg.vaultWall, root, "Bricks", solid: false);
                    if (go == null) return;
                    Vector3 at = Vector3.Lerp(from, to, (x + 0.5f) / across);
                    at.y = top - (courses - y) * BrickHeight;
                    // Every other one the other way round, so the plants and chips don't line up.
                    go.transform.SetPositionAndRotation(at, turn * Quaternion.Euler(0f, (x + y) % 2 == 0 ? 0f : 180f, 0f));
                    var s = go.transform.localScale;
                    go.transform.localScale = new Vector3(s.x * length / (across * BrickWidth), s.y, s.z * cfg.vaultWallThickness / 0.52f);
                }
        }

        // A step or ledge in the practice range: brick sides and a tiled top round a plain box you can stand on.
        void RangeBlock(PartDef part)
        {
            const float tile = 2f, tileThick = 0.17f;
            Vector3 size = part.scale, at = part.offset;
            if (!cfg.vaultWall.IsSet || !cfg.vaultFloor.IsSet) { Spawn(part, transform); return; }
            if (size.y < 0.3f) return;   // the painted edges of the plain boxes: the tiles have edges of their own
            var root = new GameObject(part.name).transform;
            root.SetParent(transform, false);
            var box = root.gameObject.AddComponent<BoxCollider>();
            root.position = at;
            box.size = size;
            float top = at.y + size.y * 0.5f, inX = size.x * 0.5f - cfg.vaultWallThickness * 0.5f, inZ = size.z * 0.5f - cfg.vaultWallThickness * 0.5f;
            Vector3 Corner(float x, float z) => new(at.x + x * inX, 0f, at.z + z * inZ);
            Bricks(root, Corner(-1f, -1f), Corner(1f, -1f), 0f, top - tileThick * 0.5f);
            Bricks(root, Corner(1f, -1f), Corner(1f, 1f), 0f, top - tileThick * 0.5f);
            Bricks(root, Corner(1f, 1f), Corner(-1f, 1f), 0f, top - tileThick * 0.5f);
            Bricks(root, Corner(-1f, 1f), Corner(-1f, -1f), 0f, top - tileThick * 0.5f);
            int nx = Mathf.Max(1, Mathf.RoundToInt(size.x / tile)), nz = Mathf.Max(1, Mathf.RoundToInt(size.z / tile));
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                    Stretch(cfg.vaultFloor, root, "Tile", new Vector3(at.x + ((x + 0.5f) / nx - 0.5f) * size.x, top - tileThick, at.z + ((z + 0.5f) / nz - 0.5f) * size.z), 0f,
                        new Vector3(size.x / nx / tile, 1f, size.z / nz / tile));
        }

        // A map's door slabs stop short of the sand in places. A course of brick across the bottom closes the gap.
        void Doorstep(Vector3 front, Vector3 back)
        {
            Vector3 way = back - front;
            way.y = 0f;
            way.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, way);
            const float step = 0.1f, off = 3f;
            // Distance from the front to the slab, or infinity.
            float Slab(float across, float up) =>
                Physics.Raycast(front + side * across + way * off + Vector3.up * up, -way, out var hit, off + 4.5f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance - off : float.PositiveInfinity;
            float face = Slab(0f, 2.5f);
            if (float.IsInfinity(face) || face < 0.5f) return;
            float top = float.NegativeInfinity;
            for (float across = -3f; across <= 3.01f; across += 0.6f)
            {
                float up = 2.5f;
                while (up > -2f && Mathf.Abs(Slab(across, up) - face) < 0.5f) up -= step;
                if (up > -2f) top = Mathf.Max(top, front.y + up + step);
            }
            if (float.IsInfinity(top)) return;
            const float each = 2.45f;   // three across a slab seven metres wide
            for (int course = 1; course <= 2; course++)
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 at = front - way * (face - 0.12f) + side * (i * each);
                    at.y = top + 0.14f - BrickHeight * course;
                    Stretch(cfg.vaultWall, transform, "Doorstep", at, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg + (i == 0 ? 180f : 0f), new Vector3(each / BrickWidth, 1f, 1f));
                }
        }

        void Stretch(in PrefabModel model, Transform root, string propName, Vector3 at, float yaw, Vector3 scale)
        {
            var go = Prop(model, root, propName, solid: false);
            if (go == null) return;
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
        }

        // Rocks piled into the archway, filling a panel this wide and high.
        void RockPlug(Transform panel, Vector3 middle, float wide, float high)
        {
            var rng = new System.Random(7);
            float Next() => (float)rng.NextDouble();
            int across = 3, up = Mathf.Max(2, Mathf.RoundToInt(high / 0.62f));
            for (int y = 0; y < up; y++)
                for (int x = 0; x < across + (y % 2); x++)
                {
                    var go = Prop(cfg.vaultRock, transform, "Rock", solid: false);
                    if (go == null) return;
                    float z = (x + 0.5f - (across + y % 2) * 0.5f) / across * wide, size = wide / across * (0.72f + 0.25f * Next());
                    go.transform.position = middle + new Vector3((Next() - 0.5f) * 0.25f, (y + 0.5f) / up * high - high * 0.5f, z);
                    go.transform.rotation = Quaternion.Euler(Next() * 360f, Next() * 360f, Next() * 360f);
                    go.transform.localScale *= size;
                    go.transform.SetParent(panel, true);
                }
        }

        // ---------- creatures in jars ----------

        // A creature floating in a jar. Its middle is where it's picked up.
        Transform Jar(EnemyFamilyConfig species, Vector3 on, Transform root, out Transform floating)
        {
            float high = cfg.jarSize.y, wide = cfg.jarSize.x;
            var jar = new GameObject("Specimen " + species.displayName).transform;
            jar.SetParent(root, false);
            jar.position = on + Vector3.up * (high * 0.5f);
            void Disc(string partName, Color color, float y, float thick, float width)
            {
                var t = mats.Primitive(PrimitiveType.Cylinder, color, jar, partName, keepCollider: false).transform;
                t.localPosition = new Vector3(0f, y, 0f);
                t.localScale = new Vector3(width, thick * 0.5f, width);
            }
            Disc("Foot", cfg.jarMetal, -high * 0.5f + 0.03f, 0.06f, wide * 1.12f);
            Disc("Lid", cfg.jarMetal, high * 0.5f - 0.03f, 0.08f, wide * 1.12f);
            Disc("Knob", cfg.jarMetal, high * 0.5f + 0.04f, 0.08f, wide * 0.35f);

            floating = new GameObject("Creature").transform;
            floating.SetParent(jar, false);
            if (species.model.IsSet)
            {
                var body = new GameObject("Body");
                body.transform.SetParent(floating, false);
                var mesh = species.model.mesh;
                body.AddComponent<MeshFilter>().sharedMesh = mesh;
                var materials = new Material[species.model.materials.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = mats.Convert(species.model.materials[i]);
                body.AddComponent<MeshRenderer>().sharedMaterials = materials;
                float round = Mathf.Max(new Vector2(mesh.bounds.size.x, mesh.bounds.size.z).magnitude, 0.01f);
                float fit = Mathf.Min(wide * 0.86f / round, high * 0.66f / Mathf.Max(0.01f, mesh.bounds.size.y));
                body.transform.localRotation = Quaternion.Euler(species.model.rotation);
                body.transform.localScale = Vector3.one * fit;
                body.transform.localPosition = -(body.transform.localRotation * mesh.bounds.center * fit);
            }

            var glass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glass.name = "Glass";
            DestroyImmediate(glass.GetComponent<Collider>());
            glass.transform.SetParent(jar, false);
            glass.transform.localScale = new Vector3(wide, high * 0.5f - 0.05f, wide);
            var r = glass.GetComponent<Renderer>();
            r.sharedMaterial = mats.GetTransparent(cfg.jarFluid);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return jar;
        }
    }
}
