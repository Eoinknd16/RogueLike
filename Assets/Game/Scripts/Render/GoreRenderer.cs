using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws a GoreSim with instancing: stretched drops, ragged stains and lumps of meat and bone.</summary>
    public sealed class GoreRenderer
    {
        static readonly int SpecStrengthId = Shader.PropertyToID("_SpecStrength"), SpecSizeId = Shader.PropertyToID("_SpecSize");
        static Mesh[] stainMeshes;
        static Mesh meatMesh;

        readonly GoreSim gore;
        readonly InstancedBatch drops, meat, bone;
        readonly InstancedBatch[] stains;

        public GoreRenderer(GoreSim sim, MaterialFactory mats)
        {
            gore = sim;
            var cfg = sim.Config;
            if (meatMesh == null) meatMesh = BuildLump();
            drops = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), Wet(mats, cfg.blood, cfg.shine), cfg.maxDrops, castShadows: false);
            meat = new InstancedBatch(meatMesh, Wet(mats, cfg.meat, cfg.shine), cfg.maxChunks);
            bone = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Capsule), mats.Get(cfg.bone), cfg.maxChunks);
            stains = new InstancedBatch[GoreSim.Shapes];
            for (int i = 0; i < stains.Length; i++)
                stains[i] = new InstancedBatch(Stain(i), Wet(mats, i % 2 == 0 ? cfg.blood : cfg.darkBlood, cfg.shine), cfg.maxStains, castShadows: false);
        }

        /// <summary>The factory's colour with a wet highlight.</summary>
        public static Material Wet(MaterialFactory mats, Color color, float shine)
        {
            var m = mats.Get(color);
            if (m.HasProperty(SpecStrengthId)) { m.SetFloat(SpecStrengthId, shine); m.SetFloat(SpecSizeId, 0.05f); }
            return m;
        }

        /// <summary>One of the ragged flat blots, a metre across.</summary>
        public static Mesh Stain(int i)
        {
            // Built meshes die with the play session, but this array can outlive it.
            if (stainMeshes == null || stainMeshes[0] == null) stainMeshes = BuildStains();
            return stainMeshes[i % GoreSim.Shapes];
        }
        public static Mesh Lump => meatMesh != null ? meatMesh : meatMesh = BuildLump();

        public void Render()
        {
            drops.Clear(); meat.Clear(); bone.Clear();
            foreach (var b in stains) b.Clear();

            for (int i = 0; i < gore.DropCount; i++)
            {
                ref var d = ref gore.Drops[i];
                float speed = d.velocity.magnitude;
                var turn = speed > 0.1f ? Quaternion.LookRotation(d.velocity / speed) : Quaternion.identity;
                float stretch = 1f + Mathf.Min(2.5f, speed * 0.22f);
                float thin = 1f / Mathf.Sqrt(stretch);
                drops.Add(Matrix4x4.TRS(d.at, turn, new Vector3(d.size * thin, d.size * thin, d.size * stretch)));
            }
            for (int i = 0; i < gore.Stains.Length; i++)
            {
                ref var s = ref gore.Stains[i];
                if (!s.live) continue;
                float w = gore.StainWidth(s);
                if (w <= 0.001f) continue;
                stains[s.shape].Add(Matrix4x4.TRS(s.at, Quaternion.FromToRotation(Vector3.up, s.normal) * Quaternion.Euler(0f, s.turn, 0f), new Vector3(w, 1f, w)));
            }
            for (int i = 0; i < gore.Chunks.Length; i++)
            {
                ref var c = ref gore.Chunks[i];
                if (!c.live) continue;
                float w = gore.ChunkSize(c);
                if (c.bone) bone.Add(Matrix4x4.TRS(c.at, c.turn, new Vector3(w * 0.4f, w * 0.75f, w * 0.4f)));
                else meat.Add(Matrix4x4.TRS(c.at, c.turn, new Vector3(w, w * 0.8f, w * 1.15f)));
            }

            foreach (var b in stains) b.Draw();
            drops.Draw(); meat.Draw(); bone.Draw();
        }

        // Flat blots one metre across: a wobbly round middle with a few long fingers, and loose spots around it.
        static Mesh[] BuildStains()
        {
            var meshes = new Mesh[GoreSim.Shapes];
            for (int m = 0; m < meshes.Length; m++)
            {
                var rng = new System.Random(m * 77 + 5);
                float Next() => (float)rng.NextDouble();
                var verts = new List<Vector3>();
                var tris = new List<int>();
                void Blot(Vector2 at, float radius, float rough, int sides)
                {
                    int centre = verts.Count;
                    verts.Add(new Vector3(at.x, 0f, at.y));
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        float r = radius * (1f - rough * 0.5f * Next()) * (Next() < 0.22f ? 1f + rough : 1f);
                        verts.Add(new Vector3(at.x + Mathf.Cos(a) * r, 0f, at.y + Mathf.Sin(a) * r));
                        tris.Add(centre); tris.Add(centre + 1 + (i + 1) % sides); tris.Add(centre + 1 + i);
                    }
                }
                Blot(Vector2.zero, 0.31f, 0.55f, 22);
                for (int i = 0; i < 6; i++)
                {
                    float a = Next() * Mathf.PI * 2f, d = 0.36f + 0.14f * Next();
                    Blot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, 0.02f + 0.045f * Next(), 0.2f, 8);
                }
                var normals = new Vector3[verts.Count];
                for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                meshes[m] = new Mesh { name = "Blood Stain " + m };
                meshes[m].SetVertices(verts);
                meshes[m].SetNormals(normals);
                meshes[m].SetTriangles(tris, 0);
                meshes[m].RecalculateBounds();
            }
            return meshes;
        }

        // A knobbly ball, about one metre across.
        static Mesh BuildLump()
        {
            var source = MeshLibrary.Get(PrimitiveType.Sphere);
            var verts = source.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 n = verts[i].normalized;
                float bump = Mathf.Sin(n.x * 5.1f + 1f) * Mathf.Sin(n.y * 6.3f) * Mathf.Sin(n.z * 4.7f + 2f);
                verts[i] = n * (0.5f * (0.85f + 0.4f * bump));
            }
            var mesh = new Mesh { name = "Meat", vertices = verts, triangles = source.triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
