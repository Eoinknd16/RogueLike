using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Pip's tongue: a rope with weight, held at the back of the mouth. Swing the gun and it follows, late; run and
    /// it streams out flapping; stop and it slaps back. Left alone it hangs, and now and then does something daft.
    /// </summary>
    public sealed class LivingTongue
    {
        const int Nodes = 11, Rings = 30, Sides = 10, Solves = 10;
        const float Step = 1f / 120f;

        enum Gag { None, Raspberry, Lick, Slurp }

        readonly PipBodyConfig cfg;
        readonly GameObject go;
        readonly Mesh mesh;
        readonly Vector3[] at = new Vector3[Nodes], was = new Vector3[Nodes], speeds = new Vector3[Nodes];
        readonly Vector3[] verts = new Vector3[Rings * Sides + 2], normals = new Vector3[Rings * Sides + 2];
        readonly Vector3[] line = new Vector3[Rings];
        bool live;
        float length, time, spare, calmFor, gagT, wide;
        Gag gag;
        float gagSide = 1f;
        Vector3 lastMouth, air;   // air: how it's moving through it, smoothed, so its own wriggling doesn't count

        /// <summary>Something it can't go through from above, such as the bench: a height in the world.</summary>
        public float Floor { get; set; } = float.NegativeInfinity;
        public bool Shown { set { if (go.activeSelf != value) { go.SetActive(value); if (value) live = false; } } get => go.activeSelf; }

        public LivingTongue(PipBodyConfig config, Transform gun, Material skin)
        {
            cfg = config;
            go = new GameObject("Living Tongue");
            go.transform.SetParent(gun, false);
            mesh = new Mesh { name = "Living Tongue" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = skin;
            var tris = new int[(Rings - 1) * Sides * 6 + Sides * 6];
            int k = 0;
            for (int r = 0; r + 1 < Rings; r++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * Sides + s, b = r * Sides + (s + 1) % Sides;
                    tris[k++] = a; tris[k++] = b; tris[k++] = a + Sides;
                    tris[k++] = b; tris[k++] = b + Sides; tris[k++] = a + Sides;
                }
            for (int s = 0; s < Sides; s++)
            {
                tris[k++] = Rings * Sides; tris[k++] = (s + 1) % Sides; tris[k++] = s;
                tris[k++] = Rings * Sides + 1; tris[k++] = (Rings - 1) * Sides + s; tris[k++] = (Rings - 1) * Sides + (s + 1) % Sides;
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.triangles = tris;
            nextGag = Random.Range(cfg.gagEvery.x, cfg.gagEvery.y);
        }
        float nextGag;

        public void Dispose()
        {
            Object.Destroy(mesh);
            if (go != null) Object.Destroy(go);
        }

        /// <summary>One frame of it.</summary>
        /// <param name="mouth">The back of the mouth.</param>
        /// <param name="way">Out of the mouth, and the gun's up.</param>
        /// <param name="lip">The edge of the lower lip. It lies along the jaw as far as that, then drops over it.</param>
        /// <param name="want">How long it should hang, metres.</param>
        /// <param name="size">The gun's size.</param>
        /// <param name="strike">Where the tip is while it's lashing out, or null.</param>
        /// <param name="nerves">0 calm to 1 terrified.</param>
        public void Tick(Vector3 mouth, Vector3 way, Vector3 up, Vector3 lip, float want, float size, Vector3? strike, float nerves, float dt)
        {
            if (!live || (mouth - lastMouth).sqrMagnitude > 9f)
            {
                live = true;
                length = want;
                for (int i = 0; i < Nodes; i++) at[i] = was[i] = mouth + way * (want * i / (Nodes - 1f));
                lastMouth = mouth;
            }
            time += dt;
            if (dt > 0f)
            {
                Vector3 carried = (mouth - lastMouth) / dt;
                if (strike is { } tip) Lash(mouth, tip, dt);
                else
                {
                    Silly(carried.magnitude, nerves, dt);
                    length = length > want + 0.02f ? Mathf.MoveTowards(length, want, cfg.tongueReel * dt) : Mathf.Lerp(length, want * GagLength(), 1f - Mathf.Exp(-16f * dt));
                    Hang(mouth, way, up, lip, size, dt);
                }
                lastMouth = mouth;
            }
            wide = cfg.tongueWidth * size;
            Draw(up, want);
        }

        // Straight out at something, with a whip running down it.
        void Lash(Vector3 mouth, Vector3 tip, float dt)
        {
            gag = Gag.None;
            calmFor = 0f;
            Vector3 along = tip - mouth;
            length = Mathf.Max(0.02f, along.magnitude);
            Vector3 dir = along / length, side = Vector3.Cross(Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.forward, dir).normalized;
            float whip = Mathf.Min(0.12f, length * 0.03f);
            for (int i = 0; i < Nodes; i++)
            {
                float u = i / (Nodes - 1f), loose = Mathf.Sin(u * Mathf.PI) * whip;
                Vector3 p = mouth + along * u + side * (loose * Mathf.Sin(u * 8f - time * 30f)) + Vector3.down * (loose * 0.5f);
                // It keeps this speed when it lets go, so it comes back with a slap.
                was[i] = Vector3.Lerp(p, at[i], Mathf.Clamp01(Step / dt));
                at[i] = p;
            }
        }

        // ---------- being silly ----------

        void Silly(float speed, float nerves, float dt)
        {
            if (gag != Gag.None)
            {
                gagT += dt / (gag == Gag.Raspberry ? cfg.raspberrySeconds : gag == Gag.Lick ? cfg.lickSeconds : cfg.slurpSeconds);
                if (gagT >= 1f || speed > 4f || nerves > 0.6f) { gag = Gag.None; nextGag = Random.Range(cfg.gagEvery.x, cfg.gagEvery.y); }
                return;
            }
            calmFor = speed < 1.2f && nerves < 0.5f ? calmFor + dt : 0f;
            if (calmFor < 1.5f) return;
            nextGag -= dt;
            if (nextGag > 0f) return;
            float roll = Random.value * (cfg.gagOdds.x + cfg.gagOdds.y + cfg.gagOdds.z);
            Do(roll < cfg.gagOdds.x ? Gag.Raspberry : roll < cfg.gagOdds.x + cfg.gagOdds.y ? Gag.Lick : Gag.Slurp);
        }

        void Do(Gag what)
        {
            gag = what;
            gagT = 0f;
            gagSide = Random.value < 0.5f ? -1f : 1f;
        }

        /// <summary>0 when it isn't, up to 1 at the height of something daft: the jaw and eye can play along.</summary>
        public float Fooling => gag == Gag.None ? 0f : Mathf.Sin(Mathf.Clamp01(gagT) * Mathf.PI);
        /// <summary>For trying them out: 1 raspberry, 2 lick, 3 slurp.</summary>
        public void Play(int which) => Do((Gag)Mathf.Clamp(which, 0, 3));

        // Slurped right in, a beat, then it drops out a little too long.
        float GagLength() => gag != Gag.Slurp ? gag == Gag.Lick ? 1.12f : 1f : gagT < 0.6f ? 0.22f : 1.25f;

        // What a gag does to one point of it, as an acceleration.
        Vector3 GagForce(int i, Vector3 mouth, Vector3 way, Vector3 up, float reach, float size)
        {
            float u = i / (Nodes - 1f), swell = Fooling;
            switch (gag)
            {
                case Gag.Raspberry:
                    // Stuck straight out, the end a blur.
                    Vector3 flat = mouth + way * (length * u) - up * (0.03f * size * u);
                    return (flat - at[i]) * (260f * swell) + up * (Mathf.Sin(time * Mathf.PI * 2f * 16f - u * 4f) * u * u * 260f * swell * size);
                case Gag.Lick:
                {
                    // Curls up over the lip and wipes across his face.
                    Vector3 side = Vector3.Cross(up, way), face = mouth + way * (reach * 0.8f) + up * (0.21f * size) + side * (gagSide * Mathf.Cos(gagT * Mathf.PI) * 0.12f * size);
                    return u < 0.45f ? up * (22f * swell * size) : (face - at[i]) * (150f * swell * Mathf.InverseLerp(0.4f, 1f, u));
                }
                default: return Vector3.zero;
            }
        }

        // ---------- hanging ----------

        void Hang(Vector3 mouth, Vector3 way, Vector3 up, Vector3 lip, float size, float dt)
        {
            // The jaw as the tongue feels it: a line from the back of the mouth to the lip.
            float reach = Mathf.Max(0.02f * size, Vector3.Dot(lip - mouth, way)), drop = Vector3.Dot(lip - mouth, up);
            // Always the same small step, whatever the frame rate, so it moves the same everywhere.
            const float h = Step;
            spare = Mathf.Min(spare + dt, 0.08f);
            int steps = Mathf.FloorToInt(spare / h);
            if (steps == 0) return;
            spare -= steps * h;
            Vector3 from = at[0];
            float seg = length / (Nodes - 1f), slow = Mathf.Exp(-cfg.tongueDrag * h), side = 0f;
            Vector3 across = Vector3.Cross(up, way);
            for (int s = 1; s <= steps; s++)
            {
                Vector3 root = Vector3.Lerp(from, mouth, s / (float)steps);
                float clock = time + s * h;
                for (int i = 0; i < Nodes; i++) speeds[i] = (at[i] - was[i]) / h;
                air = Vector3.Lerp(air, speeds[Nodes / 2], 1f - Mathf.Exp(-9f * h));
                was[0] = at[0];
                for (int i = 1; i < Nodes; i++)
                {
                    float u = i / (Nodes - 1f);
                    Vector3 v = Vector3.Lerp(speeds[i], (speeds[i - 1] + speeds[Mathf.Min(i + 1, Nodes - 1)]) * 0.5f, cfg.tongueFlesh), force = Vector3.down * (cfg.tongueWeight * size) + GagForce(i, root, way, up, reach, size);
                    // In a rush of air the end of it flaps, a wave running out to the tip.
                    float rush = Mathf.InverseLerp(cfg.flapSpeed.x, cfg.flapSpeed.y, air.magnitude);
                    if (rush > 0f)
                    {
                        Vector3 stream = air.normalized, lift = Vector3.ProjectOnPlane(up, stream);
                        side = Mathf.Sin((clock * cfg.flapRate - u * 1.1f) * Mathf.PI * 2f) * rush * u;
                        force += lift.normalized * (side * cfg.flapStrength * size) + Vector3.Cross(stream, up) * (side * cfg.flapStrength * 0.35f * size);
                    }
                    Vector3 next = at[i] + v * (slow * h) + force * (h * h);
                    was[i] = at[i];
                    at[i] = next;
                }
                for (int pass = 0; pass < Solves; pass++)
                {
                    at[0] = root;
                    // The root of it is muscle, and points out of the mouth.
                    at[1] = Vector3.Lerp(at[1], root + (way * reach + up * drop).normalized * seg, 0.8f);
                    Rest(root, way, up, across, reach, drop, size);
                    for (int i = 1; i < Nodes; i++)
                    {
                        Vector3 d = at[i] - at[i - 1];
                        float len = d.magnitude;
                        if (len < 1e-6f) continue;
                        Vector3 fix = d * ((len - seg) / len);
                        if (i == 1) at[i] -= fix;
                        else { at[i - 1] += fix * 0.45f; at[i] -= fix * 0.55f; }
                    }
                    // Flesh doesn't fold: a bend is eased out by moving all three points, so it can't push itself along.
                    for (int i = 1; i + 1 < Nodes; i++)
                    {
                        Vector3 bend = ((at[i - 1] + at[i + 1]) * 0.5f - at[i]) * (cfg.tongueStiffness * (1f - 0.75f * i / (Nodes - 1f)));
                        at[i] += bend * 0.5f;
                        at[i + 1] -= bend * 0.25f;
                        if (i > 1) at[i - 1] -= bend * 0.25f;
                    }
                    Keep(root, way, size);
                }
            }
        }

        // Lies on the lower jaw while it's over it, and hangs outside the lip rather than through the teeth.
        void Rest(Vector3 mouth, Vector3 way, Vector3 up, Vector3 across, float reach, float drop, float size)
        {
            float thick = cfg.tongueWidth * size * 0.2f, half = 0.1f * size;
            for (int i = 1; i < Nodes; i++)
            {
                Vector3 d = at[i] - mouth;
                float z = Vector3.Dot(d, way), y = Vector3.Dot(d, up), x = Vector3.Dot(d, across);
                if (z <= 0f || z >= reach + thick || Mathf.Abs(x) > half) continue;
                float jaw = drop * Mathf.Clamp01(z / reach) + thick;
                if (y >= jaw || y < jaw - 0.3f * size) continue;
                // Whichever way out is nearer: up onto the jaw, or forward past the lip.
                float lift = jaw - y, ahead = reach + thick - z;
                Touch(i, lift <= ahead ? up * lift : way * ahead);
            }
        }

        // Moves a point out of something. It stops dead against it, and drags a little along it, being wet.
        void Touch(int i, Vector3 outward)
        {
            Vector3 n = outward.normalized, v = at[i] - was[i];
            float into = Vector3.Dot(v, n);
            if (into < 0f) v -= n * into;
            at[i] += outward;
            was[i] = at[i] - v * 0.97f;
        }

        // Off the bench, and round the gun rather than through it.
        void Keep(Vector3 mouth, Vector3 way, float size)
        {
            float thick = cfg.tongueWidth * size * 0.35f, girth = 0.085f * size + thick;
            for (int i = 3; i < Nodes; i++)
            {
                if (at[i].y < Floor + thick) Touch(i, Vector3.up * (Floor + thick - at[i].y));
                float back = -Vector3.Dot(at[i] - mouth, way);
                if (back < 0.02f * size || back > 0.6f * size) continue;
                Vector3 axis = mouth - way * back, off = at[i] - axis;
                float d = off.magnitude;
                if (d < girth && d > 1e-5f) Touch(i, off * (girth / d - 1f));
            }
        }

        // ---------- the shape ----------

        void Draw(Vector3 up, float want)
        {
            // Between steps the root still has to be in the mouth.
            Vector3 late = lastMouth - at[0];
            // Smooth through the points.
            for (int r = 0; r < Rings; r++)
            {
                float f = r / (Rings - 1f) * (Nodes - 1);
                int i = Mathf.Min((int)f, Nodes - 2);
                float t = f - i;
                Vector3 a = at[Mathf.Max(i - 1, 0)], b = at[i], c = at[i + 1], d = at[Mathf.Min(i + 2, Nodes - 1)];
                line[r] = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)) + late * (1f - r / (Rings - 1f));
            }
            // Stretched, it thins like taffy.
            float thin = 1f / Mathf.Sqrt(Mathf.Clamp(length / Mathf.Max(0.01f, want), 0.6f, 9f));
            var toLocal = go.transform.worldToLocalMatrix;
            Vector3 normal = up;
            for (int r = 0; r < Rings; r++)
            {
                Vector3 along = (line[Mathf.Min(r + 1, Rings - 1)] - line[Mathf.Max(r - 1, 0)]).normalized;
                if (along.sqrMagnitude < 0.5f) along = Vector3.forward;
                normal = Vector3.ProjectOnPlane(normal, along);
                normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.Cross(along, Vector3.right).normalized;
                Vector3 side = Vector3.Cross(normal, along);
                float u = r / (Rings - 1f), end = Mathf.InverseLerp(0.8f, 1f, u);
                // Narrows behind the lip, spreads into a fat spoon of a tip and rounds off.
                float w = wide * thin * (Mathf.Lerp(0.58f, 0.47f, Mathf.Sin(u * Mathf.PI)) + 0.17f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.82f, u))) * Mathf.Sqrt(Mathf.Max(0.0004f, 1f - end * end * end));
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * Mathf.PI * 2f / Sides, x = Mathf.Cos(a), y = Mathf.Sin(a);
                    float high = y * (0.42f - 0.08f * u) - (y > 0f ? 0.17f * Mathf.Max(0f, 1f - Mathf.Abs(x) * 2.4f) : 0f);
                    int v = r * Sides + s;
                    verts[v] = toLocal.MultiplyPoint3x4(line[r] + side * (x * w) + normal * (high * w));
                    normals[v] = toLocal.MultiplyVector(side * (x * 0.55f) + normal * y + along * (end * end)).normalized;
                }
            }
            verts[Rings * Sides] = toLocal.MultiplyPoint3x4(line[0]);
            verts[Rings * Sides + 1] = toLocal.MultiplyPoint3x4(line[Rings - 1]);
            normals[Rings * Sides] = Vector3.back;
            normals[Rings * Sides + 1] = toLocal.MultiplyVector(line[Rings - 1] - line[Rings - 2]).normalized;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
        }
    }
}
