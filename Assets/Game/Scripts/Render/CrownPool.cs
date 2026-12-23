using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The water in the Mother Toad's arena: the kerb round it, the surface coming up and going down, the rafts, the waves
    /// her landings make, and the wheel that lets it in. It outlives her.
    /// </summary>
    public sealed class CrownPool : MonoBehaviour
    {
        const int Lumps = 56, Most = 6;

        sealed class RaftView { public Vector3 at; public ToadSim.Raft raft; public Transform root, model; public Collider solid; public float up, seed; }

        ToadConfig cfg;
        RunController run;
        ToadSim toad;
        Vector3 middle;
        Transform water, wheel, spout;
        readonly List<RaftView> rafts = new();
        readonly Matrix4x4[] foam = new Matrix4x4[Lumps];
        Mesh ball, disc;
        Material foamLook;
        int drops, white;
        float splashIn, gushIn;

        /// <summary>How full it is, 0 to 1, and whether it's on its way up.</summary>
        public float Level { get; private set; }
        public bool Full { get; set; }
        /// <summary>Where the wheel is.</summary>
        public Vector3 Wheel => wheel != null ? wheel.position : middle;
        /// <summary>The water's pouring in: here.</summary>
        public event Action<Vector3> Gushed;

        public static CrownPool Build(ToadConfig config, ToadSim sim, RunController controller, MaterialFactory mats, Transform parent, Vector3 at, Vector3 sluice, bool full)
        {
            var pool = new GameObject("Crown Pool").AddComponent<CrownPool>();
            pool.transform.SetParent(parent, false);
            (pool.cfg, pool.toad, pool.run, pool.middle) = (config, sim, controller, at);
            (pool.Full, pool.Level) = (full, full ? 1f : 0f);
            pool.drops = controller.FxColor(new Color(0.35f, 0.9f, 0.92f));
            pool.white = controller.FxColor(new Color(0.94f, 1f, 1f));
            pool.Fill(mats, sluice);
            return pool;
        }

        Transform Stand(in PrefabModel model, Vector3 at, Quaternion turn, MaterialFactory mats, string what)
        {
            var root = new GameObject(what).transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(at, turn);
            mats.Convert(model.Spawn(root, "Model"));
            return root;
        }

        void Fill(MaterialFactory mats, Vector3 sluice)
        {
            var kerb = Stand(cfg.kerb, middle, Quaternion.identity, mats, "Kerb");
            foreach (var f in kerb.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;

            disc = Disc(cfg.poolRadius - 0.2f);
            var surface = new GameObject("Water");
            surface.transform.SetParent(transform, false);
            surface.AddComponent<MeshFilter>().sharedMesh = disc;
            var look = surface.AddComponent<MeshRenderer>();
            look.sharedMaterial = mats.Water(cfg.water);
            if (look.sharedMaterial.HasProperty("_FoamWidth")) look.sharedMaterial.SetFloat("_FoamWidth", cfg.foam);
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            water = surface.transform;

            var turn = Quaternion.Euler(0f, cfg.sluiceYaw, 0f);
            var body = Stand(cfg.sluice, sluice, turn, mats, "Sluice");
            var solid = body.gameObject.AddComponent<BoxCollider>();
            (solid.center, solid.size) = (new Vector3(0f, 1.1f, 0f), new Vector3(1.7f, 2.2f, 0.9f));
            wheel = Stand(cfg.sluiceWheel, sluice + turn * cfg.wheelAt, turn, mats, "Wheel");
            // Out of the kerb, straight across from the wheel.
            spout = new GameObject("Spout").transform;
            spout.SetParent(transform, false);
            Vector3 way = sluice - middle;
            way.y = 0f;
            spout.position = middle + way.normalized * (cfg.poolRadius - 0.6f) + Vector3.up * 0.5f;

            for (int i = 0; i < cfg.rafts; i++)
            {
                var r = toad != null && i < toad.Rafts.Count ? toad.Rafts[i] : null;
                float a = (i + 0.75f) * Mathf.PI * 2f / cfg.rafts;
                Vector3 at = r != null ? r.at : middle + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * cfg.raftRing;
                var root = new GameObject($"Raft {i + 1}").transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(at, Quaternion.Euler(0f, i * 57f + 20f, 0f));
                var model = new GameObject("Bob").transform;
                model.SetParent(root, false);
                mats.Convert(cfg.raft.Spawn(model, "Model"));
                var top = root.gameObject.AddComponent<BoxCollider>();
                (top.center, top.size) = (Vector3.up * (cfg.raftHeight * 0.5f), new Vector3(cfg.raftRadius * 1.7f, cfg.raftHeight, cfg.raftRadius * 1.7f));
                rafts.Add(new RaftView { at = at, raft = r, root = root, model = model, solid = top, up = Full ? 1f : 0f, seed = i * 2.1f });
            }

            var lump = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball = lump.GetComponent<MeshFilter>().sharedMesh;
            Destroy(lump);
            foamLook = mats.Puff(new Color(0.93f, 1f, 1f), new Color(0.5f, 0.86f, 0.92f));
            if (toad != null)
            {
                toad.Smashed += OnSmashed;
                toad.Splashed += OnSplashed;
            }
        }

        void OnDestroy()
        {
            if (disc != null) Destroy(disc);
            if (toad == null) return;
            toad.Smashed -= OnSmashed;
            toad.Splashed -= OnSplashed;
        }

        // It runs in from the spout and spreads, at nearly its full depth: any shallower and it'd be all foam.
        float Top => middle.y + cfg.waterDepth * Mathf.Lerp(0.72f, 1f, Level);

        void Spread()
        {
            float share = Mathf.Sin(Mathf.Clamp01(Level * 1.15f) * Mathf.PI * 0.5f), whole = cfg.poolRadius - 0.2f;
            Vector3 from = spout.position - middle;
            from.y = 0f;
            Vector3 at = middle + from.normalized * (whole * (1f - share));
            water.position = new Vector3(at.x, Top, at.z);
            water.localScale = new Vector3(share, 1f, share);
        }

        /// <summary>Is somebody standing here up to their knees in it?</summary>
        public bool Wet(Vector3 feet) =>
            Level > 0.5f && feet.y < Top + 0.02f && new Vector2(feet.x - middle.x, feet.z - middle.z).magnitude < cfg.poolRadius - 0.4f;

        void Splash(Vector3 at, int many, float speed, float size)
        {
            for (int i = 0; i < many; i++)
            {
                Vector3 way = UnityEngine.Random.insideUnitSphere;
                way.y = 0.5f + UnityEngine.Random.value;
                run.Fx.SpawnShard(at, way * (speed * (0.4f + 0.7f * UnityEngine.Random.value)), 14f, size * (0.6f + UnityEngine.Random.value), 0.7f, i % 3 == 0 ? white : drops);
            }
        }

        void OnSmashed(ToadSim.Raft raft)
        {
            int wood = run.FxColor(new Color(0.68f, 0.4f, 0.2f));
            for (int i = 0; i < 26; i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.4f;
                run.Fx.SpawnShard(raft.at + Vector3.up * 0.6f, way * (4f + 6f * UnityEngine.Random.value), 15f, 0.2f + 0.3f * UnityEngine.Random.value, 1.4f, wood);
            }
            Splash(raft.at + Vector3.up * cfg.waterDepth, 24, 8f, 0.2f);
        }

        void OnSplashed(ToadSim.Wave wave) => Splash(wave.at + Vector3.up * cfg.waterDepth, 46, 11f, 0.28f);

        void LateUpdate()
        {
            float dt = Time.deltaTime, time = Time.time;
            float was = Level;
            Level = Mathf.MoveTowards(Level, Full ? 1f : 0f, dt / Mathf.Max(0.1f, cfg.fillSeconds));
            bool any = Level > 0.02f, moving = Mathf.Abs(Level - was) > 1e-6f;
            if (water.gameObject.activeSelf != any) water.gameObject.SetActive(any);
            Spread();
            if (moving)
            {
                wheel.Rotate(0f, 0f, (Full ? 260f : -260f) * dt, Space.Self);
                if (Full && (gushIn -= dt) <= 0f)
                {
                    gushIn = 0.03f;
                    Vector3 into = middle - spout.position;
                    into.y = 0f;
                    run.Fx.SpawnShard(spout.position + UnityEngine.Random.insideUnitSphere * 0.3f, into.normalized * (5f + 3f * UnityEngine.Random.value) + Vector3.up * 1.5f, 11f, 0.26f, 0.9f, UnityEngine.Random.value < 0.4f ? white : drops);
                    if (was <= 0.001f) Gushed?.Invoke(spout.position);
                }
            }
            foreach (var r in rafts) Float(r, dt, time);
            if (toad != null) for (int i = 0; i < toad.Waves.Count && i < Most; i++) Roll(toad.Waves[i], time);

            // Anybody running through it.
            var player = run.Player;
            if (player == null || player.Motor == null || !Wet(player.transform.position) || player.Motor.Speed < 1.5f || (splashIn -= dt) > 0f) return;
            splashIn = Mathf.Lerp(0.16f, 0.06f, player.Motor.Speed / 9f);
            Vector3 foot = player.transform.position;
            foot.y = Top;
            Splash(foot, 3, 2.6f, 0.11f);
        }

        // Up with the water, rocking on it. Broken ones come back up from underneath.
        void Float(RaftView r, float dt, float time)
        {
            bool afloat = r.raft == null || r.raft.Afloat;
            r.up = afloat ? Mathf.MoveTowards(r.up, Level > 0.6f ? 1f : 0f, dt * 0.9f) : 0f;
            bool shown = r.up > 0.01f;
            if (r.root.gameObject.activeSelf != shown) r.root.gameObject.SetActive(shown);
            if (!shown) return;
            float ease = r.up * r.up * (3f - 2f * r.up);
            r.root.position = new Vector3(r.at.x, r.at.y - (1f - ease) * (cfg.raftHeight + 0.5f), r.at.z);
            r.solid.enabled = r.up > 0.98f;
            bool held = toad != null && toad.Held == r.raft && r.raft != null;
            float tug = held ? Mathf.Max(0f, Mathf.Sin(toad.MoveTime * 11f)) : 0f;
            r.model.localPosition = new Vector3(0f, 0.035f * Mathf.Sin(time * 1.4f + r.seed) + 0.1f * tug, 0f);
            r.model.localRotation = Quaternion.Euler(1.6f * Mathf.Sin(time * 1.1f + r.seed) + 9f * tug, 0f, 1.6f * Mathf.Cos(time * 1.3f + r.seed));
        }

        // A ring of suds, tallest while it can still knock anybody over.
        void Roll(ToadSim.Wave wave, float time)
        {
            float left = Mathf.Clamp01((cfg.waveReach - wave.radius) / 6f), born = Mathf.Clamp01((wave.radius - cfg.landRadius * 0.7f) / 2f);
            float high = Mathf.Max(0.02f, 0.62f * left * Mathf.Lerp(0.4f, 1f, born));
            float long_ = Mathf.PI * 2f * wave.radius / Lumps;
            for (int i = 0; i < Lumps; i++)
            {
                float a = i * Mathf.PI * 2f / Lumps, n = Mathf.Sin(i * 12.9f) * 0.5f + 0.5f, h = high * (0.75f + 0.5f * n + 0.12f * Mathf.Sin(time * 16f + i * 2f));
                Vector3 p = new(wave.at.x + Mathf.Cos(a) * wave.radius, Top + h * 0.2f, wave.at.z + Mathf.Sin(a) * wave.radius);
                foam[i] = Matrix4x4.TRS(p, Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f), new Vector3(long_ * 1.5f, h * 2f, 0.7f + 0.5f * n));
            }
            Graphics.RenderMeshInstanced(new RenderParams(foamLook) { worldBounds = new Bounds(wave.at, Vector3.one * (cfg.waveReach * 2.2f)) }, ball, 0, foam);
        }

        static Mesh Disc(float radius)
        {
            const int sides = 72;
            var at = new Vector3[sides + 1];
            var up = new Vector3[sides + 1];
            var tris = new int[sides * 3];
            up[0] = Vector3.up;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                at[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                up[i + 1] = Vector3.up;
                (tris[i * 3], tris[i * 3 + 1], tris[i * 3 + 2]) = (0, (i + 1) % sides + 1, i + 1);
            }
            var mesh = new Mesh { name = "Pool", vertices = at, normals = up, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
