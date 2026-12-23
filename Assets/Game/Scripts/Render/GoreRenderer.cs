using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws a GoreSim with instancing: stretched drops, ragged stains and lumps of meat and bone.</summary>
    public sealed class GoreRenderer
    {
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
            bone = new InstancedBatch(BoneShape, mats.Get(cfg.bone), cfg.maxChunks);
            stains = new InstancedBatch[GoreSim.Shapes];
            for (int i = 0; i < stains.Length; i++)
                stains[i] = new InstancedBatch(Stain(i), Wet(mats, i % 2 == 0 ? cfg.blood : cfg.darkBlood, cfg.stainShine), cfg.maxStains, castShadows: false);
        }

        /// <summary>The factory's colour with a wet highlight.</summary>
        public static Material Wet(MaterialFactory mats, Color color, float shine) => MaterialFactory.Vital(mats.Shiny(color, shine, 0.05f));

        /// <summary>One of the ragged flat blots, a metre across.</summary>
        public static Mesh Stain(int i)
        {
            // Built meshes die with the play session, but this array can outlive it.
            if (stainMeshes == null || stainMeshes[0] == null) stainMeshes = BuildStains();
            return stainMeshes[i % GoreSim.Shapes];
        }
        public static Mesh Lump => meatMesh != null ? meatMesh : meatMesh = BuildLump();
        /// <summary>A bone two metres long, along Y, with a knuckle at each end.</summary>
        public static Mesh BoneShape => boneMesh != null ? boneMesh : boneMesh = BuildBone();
        static Mesh boneMesh;
        /// <summary>A staple one metre long, along Z, driven down -Y: a bar and two legs.</summary>
        public static Mesh StapleShape => stapleMesh != null ? stapleMesh : stapleMesh = BuildStaple();
        static Mesh stapleMesh;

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
                    // A wavy edge with a few runs: round-ended fingers, each its own width and length.
                    float w1 = Next() * 6.28f, w2 = Next() * 6.28f;
                    var runs = new Vector3[rough > 0.3f ? 7 : 0];
                    for (int i = 0; i < runs.Length; i++) runs[i] = new Vector3((i + 0.7f * Next()) * Mathf.PI * 2f / runs.Length, 0.1f + 0.13f * Next(), 0.15f + 0.6f * Next());
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        float r = radius * (1f - rough * (0.2f + 0.12f * Mathf.Sin(a * 3f + w1) + 0.08f * Mathf.Sin(a * 5f + w2)));
                        foreach (var run in runs)
                        {
                            float off = Mathf.DeltaAngle(a * Mathf.Rad2Deg, run.x * Mathf.Rad2Deg) * Mathf.Deg2Rad / run.y;
                            r += radius * rough * run.z * 1.5f * Mathf.Exp(-off * off * off * off);
                        }
                        verts.Add(new Vector3(at.x + Mathf.Cos(a) * r, 0f, at.y + Mathf.Sin(a) * r));
                        tris.Add(centre); tris.Add(centre + 1 + (i + 1) % sides); tris.Add(centre + 1 + i);
                    }
                }
                Blot(Vector2.zero, 0.31f, 0.55f, 72);
                for (int i = 0; i < 6; i++)
                {
                    float a = Next() * Mathf.PI * 2f, d = 0.36f + 0.14f * Next();
                    Blot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, 0.02f + 0.045f * Next(), 0.2f, 10);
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

        static Mesh BuildStaple()
        {
            const float thick = 0.13f;
            var cube = MeshLibrary.Get(PrimitiveType.Cube);
            CombineInstance Box(Vector3 at, Vector3 size) => new() { mesh = cube, transform = Matrix4x4.TRS(at, Quaternion.identity, size) };
            var mesh = new Mesh { name = "Staple" };
            mesh.CombineMeshes(new[]
            {
                Box(new Vector3(0f, 0.12f, 0f), new Vector3(thick, thick, 1f)),
                Box(new Vector3(0f, -0.02f, 0.5f - thick * 0.5f), new Vector3(thick, 0.3f, thick)),
                Box(new Vector3(0f, -0.02f, thick * 0.5f - 0.5f), new Vector3(thick, 0.3f, thick)),
            });
            return mesh;
        }

        static Mesh BuildBone()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            // A tube of rings from one height and radius to the next, closed at both ends.
            void Tube(Vector3 at, int sides, params Vector2[] rings)
            {
                int first = verts.Count;
                foreach (var ring in rings)
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides;
                        verts.Add(at + new Vector3(Mathf.Cos(a) * ring.y, ring.x, Mathf.Sin(a) * ring.y));
                    }
                for (int r = 0; r + 1 < rings.Length; r++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = first + r * sides + s, b = first + r * sides + (s + 1) % sides;
                        tris.Add(a); tris.Add(a + sides); tris.Add(b);
                        tris.Add(b); tris.Add(a + sides); tris.Add(b + sides);
                    }
            }
            Tube(Vector3.zero, 7, new Vector2(-0.8f, 0.3f), new Vector2(-0.35f, 0.2f), new Vector2(0.35f, 0.2f), new Vector2(0.8f, 0.3f));
            for (int end = -1; end <= 1; end += 2)
                for (int side = -1; side <= 1; side += 2)
                    Tube(new Vector3(side * 0.24f, end * 0.72f, 0f), 7, new Vector2(-0.28f, 0.02f), new Vector2(-0.18f, 0.24f), new Vector2(0f, 0.32f), new Vector2(0.18f, 0.24f), new Vector2(0.28f, 0.02f));
            var mesh = new Mesh { name = "Bone" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // A knobbly ball, about one metre across.
        static Mesh BuildLump()
        {
            var source = MeshLibrary.Get(PrimitiveType.Sphere);
            var verts = source.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 n = verts[i].normalized;
                // Fat rounded lumps, a few of them. Finer bumps turn into spikes on a mesh this coarse.
                float bump = Mathf.Sin(n.x * 3.1f + 1f) * Mathf.Sin(n.y * 2.7f + 0.6f) + 0.7f * Mathf.Sin(n.z * 3.4f + 2f) * Mathf.Cos(n.x * 2.6f);
                verts[i] = n * (0.5f * (0.84f + 0.17f * bump));
            }
            var mesh = new Mesh { name = "Meat", vertices = verts, triangles = source.triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
