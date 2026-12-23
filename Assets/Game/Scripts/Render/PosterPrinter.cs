using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Prints a wanted poster: a picture of the creature and the words, in one ink on old paper.</summary>
    public sealed class PosterPrinter
    {
        const int Wide = 384, Tall = 544;
        const float High = 5.44f;           // the sheet's height on the little stage it's photographed on
        const float PictureAt = 0.5f;       // the middle of the picture on it
        static readonly Vector3 Stage = new(0f, -900f, 0f);

        readonly GameObject root;
        readonly Camera camera;
        readonly RigDrawer rig;
        readonly HuntConfig cfg;
        Matrix4x4 at;

        /// <summary>Sets the type. Print it a frame later, once the letters are there.</summary>
        public PosterPrinter(HuntConfig config, EnemyFamilyConfig family, string who, string crime, string reward, Font title, Font body, MaterialFactory mats, int number)
        {
            cfg = config;
            root = new GameObject("Printing");
            Vector3 stage = Stage + Vector3.right * (number * 40f);
            root.transform.position = stage;
            var eye = new GameObject("Camera").transform;
            eye.SetParent(root.transform, false);
            eye.localPosition = Vector3.back * 10f;
            camera = eye.gameObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = High * 0.5f;
            camera.aspect = Wide / (float)Tall;
            (camera.nearClipPlane, camera.farClipPlane) = (0.1f, 20f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.white;

            Words("WANTED", title, new Vector3(0f, 2.1f, 0f), 0.84f, 3.3f);
            Words(who.ToUpperInvariant(), title, new Vector3(0f, -0.98f, 0f), 0.58f, 3.3f);
            Words(Wrapped("for " + crime, 26), body, new Vector3(0f, -1.62f, 0f), 0.29f, 3.35f);
            Words(reward, title, new Vector3(0f, -2.24f, 0f), 0.36f, 3.35f);

            if (family.rig == null) return;
            rig = new RigDrawer(family.rig, family.anim, family.movement == EnemyMovement.Hop, mats, 1);
            // Whatever shape it is, it fills the frame.
            var box = family.model.mesh != null ? family.model.mesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            var turn = Quaternion.Euler(-8f, 180f + 28f, 0f) * Quaternion.Euler(family.model.rotation);
            var shape = new Bounds(turn * box.center, Vector3.zero);
            for (int i = 0; i < 8; i++)
                shape.Encapsulate(turn * (box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
            float fit = Mathf.Min(3.2f / shape.size.x, 2.3f / shape.size.y);
            at = Matrix4x4.TRS(stage + Vector3.up * PictureAt - shape.center * fit, turn, Vector3.one * fit);
        }

        void Words(string text, Font font, Vector3 where, float high, float most)
        {
            var go = new GameObject(text);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = where;
            var words = go.AddComponent<TextMesh>();
            words.font = font;
            words.fontSize = 96;
            words.characterSize = high / 9.6f;
            words.anchor = TextAnchor.MiddleCenter;
            words.alignment = TextAlignment.Center;
            words.lineSpacing = 0.85f;
            words.color = Color.black;
            words.text = text;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            float wide = go.GetComponent<MeshRenderer>().bounds.size.x;
            if (wide > most) go.transform.localScale = Vector3.one * (most / wide);
        }

        static string Wrapped(string text, int most)
        {
            var lines = new List<string> { "" };
            foreach (var word in text.Split(' '))
                if (lines[^1].Length > 0 && lines[^1].Length + word.Length >= most) lines.Add(word);
                else lines[^1] += (lines[^1].Length > 0 ? " " : "") + word;
            return string.Join("\n", lines);
        }

        /// <summary>The finished sheet. This is the last thing it does.</summary>
        public Texture2D Print()
        {
            var rt = RenderTexture.GetTemporary(Wide, Tall, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            rig?.Clear();
            rig?.Add(at, new RigPose { time = 0.4f, awake = true, hop = -1f, crouch = 0f });
            rig?.Draw(camera);
            camera.targetTexture = rt;
            camera.Render();
            RenderSettings.fog = fog;
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var sheet = new Texture2D(Wide, Tall, TextureFormat.RGB24, true) { name = "Poster", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            sheet.ReadPixels(new Rect(0, 0, Wide, Tall), 0, 0);
            RenderTexture.active = was;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);

            // One ink: dark where the picture's dark, in a few flat tones with a line round it, and some years on it.
            var dots = sheet.GetPixels32();
            int from = Mathf.RoundToInt((PictureAt - 1.22f + High * 0.5f) / High * Tall), to = Mathf.RoundToInt((PictureAt + 1.22f + High * 0.5f) / High * Tall);
            var shade = new float[dots.Length];
            float darkest = 1f, lightest = 0f;
            for (int i = 0; i < dots.Length; i++)
            {
                shade[i] = (dots[i].r * 0.35f + dots[i].g * 0.5f + dots[i].b * 0.15f) / 255f;
                if (i / Wide < from || i / Wide > to || shade[i] > 0.985f) continue;
                (darkest, lightest) = (Mathf.Min(darkest, shade[i]), Mathf.Max(lightest, shade[i]));
            }
            bool Blank(int x, int y) => x < 0 || y < 0 || x >= Wide || y >= Tall || shade[y * Wide + x] > 0.985f;
            for (int y = 0; y < Tall; y++)
                for (int x = 0; x < Wide; x++)
                {
                    int i = y * Wide + x;
                    float ink = 1f - shade[i];
                    if (y >= from && y <= to && !Blank(x, y))
                    {
                        float light = Mathf.InverseLerp(darkest, lightest, shade[i]);
                        ink = light > 0.72f ? 0.12f : light > 0.5f ? 0.34f : light > 0.27f ? 0.6f : 0.95f;
                        if (Blank(x - 2, y) || Blank(x + 2, y) || Blank(x, y - 2) || Blank(x, y + 2)) ink = 1f;
                    }
                    int edge = Mathf.Min(Mathf.Min(x, Wide - 1 - x), Mathf.Min(y, Tall - 1 - y));
                    if (edge is > 13 and < 18) ink = 0.85f;
                    float stain = Mathf.PerlinNoise(x * 0.011f, y * 0.011f + 7f) * 0.16f + Mathf.PerlinNoise(x * 0.09f + 3f, y * 0.09f) * 0.07f + Mathf.Clamp01(1f - edge / 26f) * 0.2f;
                    Color c = Color.Lerp(cfg.paper * (1f - stain), cfg.ink, ink * (0.86f + 0.14f * Mathf.PerlinNoise(x * 0.31f, y * 0.31f)));
                    dots[i] = c;
                }
            sheet.SetPixels32(dots);
            sheet.Apply(true, true);
            Object.Destroy(root);
            return sheet;
        }

        /// <summary>A sheet of paper this size, hung by its top edge and curling away at the bottom. Facing +Z.</summary>
        public static Mesh Sheet(Vector2 size, float curl)
        {
            const int down = 6, across = 4;
            var at = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            for (int y = 0; y <= down; y++)
                for (int x = 0; x <= across; x++)
                {
                    float v = y / (float)down, u = x / (float)across, low = Mathf.Max(0f, v - 0.55f) / 0.45f;
                    at.Add(new Vector3((0.5f - u) * size.x, (0.5f - v) * size.y, curl * low * low * (0.5f + u)));
                    uv.Add(new Vector2(u, 1f - v));
                }
            for (int y = 0; y < down; y++)
                for (int x = 0; x < across; x++)
                {
                    int a = y * (across + 1) + x, b = a + 1, c = a + across + 1, d = c + 1;
                    tris.AddRange(new[] { a, b, d, a, d, c, a, d, b, a, c, d });
                }
            var mesh = new Mesh { name = "Poster" };
            mesh.SetVertices(at);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            // Both sides are lit as the front.
            var up = new List<Vector3>();
            for (int i = 0; i < at.Count; i++) up.Add(Vector3.forward);
            mesh.SetNormals(up);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
