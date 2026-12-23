using UnityEngine;

namespace Roguelike
{
    /// <summary>Tongues for guns whose model has none of its own, and the extra ones: a wet strap from the mouth with a fat tip.</summary>
    public sealed class TongueRenderer
    {
        const int Rings = 18, Sides = 10;

        readonly float width;
        readonly Mesh mesh;
        readonly RenderParams look;
        readonly Vector3[] verts, normals;
        readonly int[] tris;
        int count;

        public TongueRenderer(TongueMutationConfig cfg, MaterialFactory mats, int most) : this(cfg.tongueWidth, cfg.tongueColor, cfg.tongueShine, mats, most) { }

        public TongueRenderer(float wide, Color color, float shine, MaterialFactory mats, int most)
        {
            width = wide;
            look = new RenderParams(MaterialFactory.Vital(mats.Shiny(color, shine, 0.06f)))
            {
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f),
            };
            mesh = new Mesh { name = "Tongue" };
            mesh.MarkDynamic();
            verts = new Vector3[most * Rings * Sides];
            normals = new Vector3[verts.Length];
            tris = new int[most * (Rings - 1) * Sides * 6];
            int k = 0;
            for (int m = 0; m < most; m++)
                for (int r = 0; r + 1 < Rings; r++)
                    for (int s = 0; s < Sides; s++)
                    {
                        int row = (m * Rings + r) * Sides, a = row + s, b = row + (s + 1) % Sides;
                        tris[k++] = a; tris[k++] = b; tris[k++] = a + Sides;
                        tris[k++] = b; tris[k++] = b + Sides; tris[k++] = a + Sides;
                    }
        }

        public void Clear() => count = 0;

        public void Add(Vector3 from, Vector3 to, float time)
        {
            Vector3 along = to - from;
            float len = along.magnitude;
            if (len < 0.05f || (count + 1) * Rings * Sides > verts.Length) return;
            Vector3 dir = along / len, side = Vector3.Cross(Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.forward, dir).normalized, up = Vector3.Cross(dir, side);
            int first = count++ * Rings * Sides;
            float tip = Mathf.Min(width * 2.2f, len * 0.5f);
            for (int r = 0; r < Rings; r++)
            {
                // Rings crowd together towards the tip, where the shape is.
                float u = r / (Rings - 1f), d = r < 8 ? (len - tip) * (r / 8f) : len - tip + tip * Mathf.Sin((r - 8) / (Rings - 9f) * Mathf.PI * 0.5f);
                float t = d / len, bulb = Mathf.Clamp01((d - (len - tip)) / tip);
                // Narrow along the middle, fat near the end, then closed.
                float wide = width * (Mathf.Lerp(0.5f, 0.34f, Mathf.Sin(t * Mathf.PI)) + 0.42f * Mathf.Sin(bulb * Mathf.PI * 0.8f)) * Mathf.Sqrt(Mathf.Max(0f, 1f - bulb * bulb * bulb * bulb));
                // It ripples and hangs a little, but both ends stay where they belong.
                float loose = Mathf.Sin(t * Mathf.PI) * Mathf.Min(0.22f, len * 0.03f);
                Vector3 at = from + dir * d + up * (loose * (Mathf.Sin(t * 9f - time * 26f) * 0.5f - 0.6f)) + side * (loose * 0.5f * Mathf.Sin(t * 7f - time * 19f));
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * Mathf.PI * 2f / Sides, x = Mathf.Cos(a), y = Mathf.Sin(a);
                    // Flat, with a groove down the top.
                    float high = 0.45f * y - (y > 0f ? 0.16f * Mathf.Max(0f, 1f - Mathf.Abs(x) * 2.2f) : 0f);
                    int v = first + r * Sides + s;
                    verts[v] = at + side * (x * wide) + up * (high * wide);
                    normals[v] = (side * (x * 0.5f) + up * y + dir * (bulb * bulb)).normalized;
                }
            }
        }

        public void Draw()
        {
            if (count == 0) return;
            mesh.Clear();
            mesh.SetVertices(verts, 0, count * Rings * Sides);
            mesh.SetNormals(normals, 0, count * Rings * Sides);
            mesh.SetTriangles(tris, 0, count * (Rings - 1) * Sides * 6, 0);
            Graphics.RenderMesh(look, mesh, 0, Matrix4x4.identity);
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}
