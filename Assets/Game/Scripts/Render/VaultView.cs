using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws a vault room's puzzle from what its rules say is happening. One class for all of them: each only sets up its own things.</summary>
    public sealed class VaultView : MonoBehaviour
    {
        VaultSim sim;
        VaultConfig cfg;
        RunController run;
        MaterialFactory mats;
        int calmColor, goldColor;
        float fxIn;
        System.Action draw;

        public static VaultView Build(VaultSim sim, VaultConfig cfg, RunController run, MaterialFactory mats, CampaignConfig campaign, Transform parent)
        {
            var view = new GameObject("Vault: " + sim.Room.id).AddComponent<VaultView>();
            view.transform.SetParent(parent, false);
            view.transform.position = sim.Middle;
            (view.sim, view.cfg, view.run, view.mats) = (sim, cfg, run, mats);
            view.calmColor = run.FxColor(cfg.calm);
            view.goldColor = run.FxColor(new Color(1f, 0.8f, 0.3f));
            switch (sim)
            {
                case LungVault lung: view.Lung(lung); break;
                case NurseryVault nursery: view.Nursery(nursery, campaign.toad); break;
                case ShadeVault shade: view.Shade(shade); break;
                case SpillVault spill: view.Spill(spill); break;
                case RingsVault rings: view.Rings(rings); break;
                case ChoirVault choir: view.Choir(choir); break;
                case MailVault mail: view.Mail(mail); break;
            }
            return view;
        }

        void LateUpdate()
        {
            // Nobody sees a room they aren't in: they're a kilometre away.
            if (sim == null || draw == null || (run.Player.transform.position - sim.Middle).sqrMagnitude > 60f * 60f) return;
            draw();
        }

        // ---------- pieces ----------

        Transform Model(in PrefabModel model, Vector3 at, Quaternion turn, float scale = 1f)
        {
            var root = new GameObject("Piece").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(at, turn);
            root.localScale = Vector3.one * scale;
            mats.Convert(model.Spawn(root, "Model"));
            return root;
        }

        Transform Solid(PrimitiveType shape, Material material, Vector3 at, Vector3 scale, Transform under = null)
        {
            var go = mats.Primitive(shape, Color.white, under != null ? under : transform, shape.ToString(), keepCollider: false);
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.transform.position = at;
            go.transform.localScale = scale;
            return go.transform;
        }

        // A flat patch on the floor.
        Transform Patch(Color color, Vector3 at, float radius, float up = 0.03f)
        {
            var t = Solid(PrimitiveType.Cylinder, Shine(color, 1f), at + Vector3.up * up, new Vector3(radius * 2f, 0.012f, radius * 2f));
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        Light Glow(Vector3 at, Color color, float range, float strength)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.position = at;
            (light.type, light.color, light.range, light.intensity) = (LightType.Point, color, range, strength);
            return light;
        }

        bool Every(float seconds)
        {
            if ((fxIn -= Time.deltaTime) > 0f) return false;
            fxIn = seconds;
            return true;
        }

        static Color Clear(Color c, float a) => new(c.r, c.g, c.b, a);

        // See-through and giving off its own light.
        Material Shine(Color c, float strength)
        {
            if (cfg.lightSheet == null) return mats.GetTransparent(c);
            var mat = new Material(cfg.lightSheet) { name = "Light Sheet" };
            mat.SetColor("_BaseColor", new Color(c.r * strength, c.g * strength, c.b * strength, c.a));
            made.Add(mat);
            return mat;
        }
        readonly List<Material> made = new();

        void OnDestroy() { foreach (var m in made) Destroy(m); }

        // ---------- the rooms ----------

        void Lung(LungVault lung)
        {
            var blades = new List<Transform>();
            var glows = new List<Transform>();
            var lit = mats.Glow(sim.Room.light);
            foreach (var t in lung.Targets)
            {
                Vector3 face = lung.Middle + new Vector3(0f, 1.5f, -2f) - t.at;
                var turn = Quaternion.LookRotation(face.normalized);
                Model(cfg.fan, t.at, turn, 1.05f);
                blades.Add(Model(new PrefabModel { prefab = cfg.fanBlades, scale = 1f }, t.at, turn, 1.05f));
                glows.Add(Solid(PrimitiveType.Sphere, lit, t.at - turn * Vector3.forward * 0.12f, Vector3.one * 0.6f));
            }
            foreach (var p in lung.Pockets)
            {
                Patch(Clear(cfg.calm, 0.55f), p, cfg.pocketRadius);
                Patch(Clear(Color.white, 0.5f), p, cfg.pocketRadius * 0.82f, 0.045f);
            }
            var lamp = Glow(lung.Middle + new Vector3(0f, 4.5f, -4f), cfg.spores, 17f, 0f);
            var spin = new float[blades.Count];
            draw = () =>
            {
                float dt = Time.deltaTime;
                for (int i = 0; i < blades.Count; i++)
                {
                    var t = lung.Targets[i];
                    spin[i] = Mathf.Lerp(spin[i], t.done || lung.Solved ? 0f : lung.Inward ? -90f : 620f, 1f - Mathf.Exp(-3f * dt));
                    blades[i].Rotate(0f, 0f, spin[i] * dt, Space.Self);
                    if (t.done) blades[i].localPosition = Vector3.Lerp(blades[i].localPosition, transform.InverseTransformPoint(t.at) + Vector3.down * 0.18f, 6f * dt);
                    glows[i].localScale = Vector3.one * (0.62f * t.glow * (1f + 0.25f * Mathf.Max(0f, 1f - t.struck * 6f)));
                }
                lamp.intensity = Mathf.Lerp(lamp.intensity, lung.Active && lung.Inward && !lung.Solved ? 3.2f : 0f, 1f - Mathf.Exp(-4f * dt));
                if (!lung.Active || lung.Solved || !Every(lung.Inward ? 0.022f : 0.06f)) return;
                // Which way the air's going is what the player reads.
                var at = lung.Middle + new Vector3(Random.Range(-9f, 9f), Random.Range(0.3f, 3.6f), lung.Inward ? Random.Range(-3f, 6f) : Random.Range(-12f, -4f));
                foreach (var p in lung.Pockets) if (lung.Inward && (at - p).magnitude < cfg.pocketRadius + 0.8f) return;
                if (lung.Inward) run.Fx.SpawnShard(at, new Vector3(0f, 0.2f, -5.5f), 0f, Random.Range(0.5f, 1.1f), 1.3f, run.SoftFx(cfg.spores));
                else run.Fx.SpawnShard(at, new Vector3(0f, 0.15f, 6.5f), 0f, Random.Range(0.05f, 0.12f), 1.4f, calmColor);
            };
        }


        void Nursery(NurseryVault nursery, ToadConfig toad)
        {
            var eggs = new List<(Transform t, Vector3 at)>();
            if (toad != null)
                for (int i = 0; i < 10; i++)
                {
                    float side = i % 2 == 0 ? -1f : 1f;
                    var at = nursery.Middle + new Vector3(side * (7.6f + 0.5f * Mathf.Sin(i * 2.1f)), 0f, -9.5f + i * 1.15f);
                    Model(toad.nest, at, Quaternion.Euler(0f, i * 70f, 0f), 0.85f);
                    eggs.Add((Model(toad.eggModels[i % toad.eggModels.Count], at, Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f), 0.85f), at));
                }
            int shell = toad != null ? run.FxColor(toad.shell) : calmColor;
            nursery.Hatched += at =>
            {
                for (int i = 0; i < 9; i++) run.Fx.SpawnShard(at + Vector3.up * 0.5f, Random.onUnitSphere * 3f + Vector3.up * 3f, 13f, Random.Range(0.08f, 0.2f), 0.8f, shell);
            };
            draw = () =>
            {
                // Fewer are left whole with every wave.
                int gone = nursery.Solved ? eggs.Count : Mathf.Clamp((nursery.Wave + 1) * eggs.Count / Mathf.Max(1, nursery.Waves), 0, eggs.Count);
                for (int i = 0; i < eggs.Count; i++)
                {
                    bool whole = i >= gone;
                    if (eggs[i].t.gameObject.activeSelf != whole) eggs[i].t.gameObject.SetActive(whole);
                    float shake = nursery.Wave >= 0 ? 9f : 3f * Mathf.Max(0f, Mathf.Sin(Time.time * 0.8f + i) - 0.8f) * 5f;
                    eggs[i].t.rotation = Quaternion.Euler(0f, eggs[i].t.eulerAngles.y, Mathf.Sin(Time.time * 26f + i * 1.7f) * shake);
                }
            };
        }

        void Shade(ShadeVault shade)
        {
            Model(cfg.lamp, shade.Lamp, Quaternion.identity);
            var bulb = Solid(PrimitiveType.Sphere, mats.Glow(cfg.beam), shade.Lamp + Vector3.up * 1.85f, Vector3.one * 0.62f);
            var solid = new GameObject("Post").AddComponent<CapsuleCollider>();
            solid.transform.SetParent(transform, false);
            solid.transform.position = shade.Lamp + Vector3.up;
            (solid.height, solid.radius) = (2.6f, 0.55f);
            var turn = new GameObject("Beams").transform;
            turn.SetParent(transform, false);
            turn.position = shade.Lamp;
            var floor = Fan(cfg.beamHalf, cfg.beamReach, 0f);
            var air = Fan(cfg.beamHalf * 0.92f, cfg.beamReach, 1.85f);
            for (int i = 0; i < cfg.beams; i++)
                foreach (var (mesh, alpha) in new[] { (floor, 0.62f), (air, 0.17f) })
                {
                    var go = new GameObject("Beam");
                    go.transform.SetParent(turn, false);
                    go.transform.localRotation = Quaternion.Euler(0f, i * 360f / cfg.beams, 0f);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = Shine(Clear(cfg.beam, alpha), 1.6f);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            var light = Glow(shade.Lamp + Vector3.up * 1.9f, cfg.beam, 14f, 2.4f);
            draw = () =>
            {
                bool on = !shade.Solved;
                if (turn.gameObject.activeSelf != on) turn.gameObject.SetActive(on);
                turn.rotation = Quaternion.Euler(0f, shade.Angle, 0f);
                light.intensity = Mathf.Lerp(light.intensity, on ? 2.4f + 0.2f * Mathf.Sin(Time.time * 17f) : 0.5f, 1f - Mathf.Exp(-5f * Time.deltaTime));
                bulb.localScale = Vector3.one * (on ? 0.62f : 0.3f);
                if (shade.Burning && Every(0.05f))
                    run.Fx.SpawnShard(run.Player.transform.position + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.3f, 1.5f), Random.Range(-0.4f, 0.4f)), Vector3.up * 2f, 0f, 0.35f, 0.5f, run.SoftFx(new Color(0.35f, 0.3f, 0.3f, 0.6f)));
            };
        }

        // A wedge of light pointing along +Z: flat on the floor, or falling to its far edge from a height.
        static Mesh Fan(float half, float reach, float from)
        {
            const int steps = 10;
            var v = new List<Vector3> { new(0f, from + 0.05f, 0f) };
            var t = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(-half, half, i / (float)steps) * Mathf.Deg2Rad;
                v.Add(new Vector3(Mathf.Sin(a) * reach, 0.05f, Mathf.Cos(a) * reach));
                if (i == 0) continue;
                t.AddRange(new[] { 0, i, i + 1 });
                if (from > 0f) t.AddRange(new[] { 0, i + 1, i });
            }
            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            var up = new Vector3[v.Count];
            for (int i = 0; i < up.Length; i++) up[i] = Vector3.up;   // light, not a surface: nothing should shade it
            mesh.SetNormals(up);
            mesh.RecalculateBounds();
            return mesh;
        }

        void Spill(SpillVault spill)
        {
            Patch(Clear(cfg.charge, 0.3f), spill.Source, 8.6f);
            Patch(Clear(cfg.charge, 0.55f), spill.Source, 1.1f, 0.05f);
            var crown = Model(cfg.ring, spill.Source + Vector3.up * 6.6f, Quaternion.Euler(90f, 0f, 0f), 3.1f);
            var iron = mats.Get(new Color(0.36f, 0.33f, 0.44f));
            var lit = mats.Glow(cfg.charge);
            var links = new List<(Transform ball, Transform rope)>();
            foreach (var t in spill.Targets) links.Add((Solid(PrimitiveType.Sphere, lit, t.at, Vector3.one * 0.8f), Solid(PrimitiveType.Cylinder, iron, t.at, Vector3.one * 0.12f)));
            var light = Glow(spill.Source + Vector3.up * 1.2f, cfg.charge, 13f, 2f);
            float fall = spill.Solved ? 1f : 0f;
            draw = () =>
            {
                for (int i = 0; i < links.Count; i++)
                {
                    var t = spill.Targets[i];
                    bool up = !t.done && !spill.Solved;
                    links[i].ball.gameObject.SetActive(up);
                    links[i].rope.gameObject.SetActive(up);
                    if (!up) continue;
                    links[i].ball.position = t.at;
                    links[i].ball.localScale = Vector3.one * (0.8f + 0.35f * Mathf.Max(0f, 1f - t.struck * 6f) - 0.13f * t.hits);
                    Vector3 top = t.at + Vector3.up * 3.4f;
                    links[i].rope.position = (top + t.at) * 0.5f;
                    links[i].rope.localScale = new Vector3(0.12f, 1.7f, 0.12f);
                }
                // Down it comes, with a crash.
                float was = fall;
                fall = Mathf.MoveTowards(fall, spill.Solved ? 1f : 0f, Time.deltaTime / 0.55f);
                crown.position = spill.Source + Vector3.up * Mathf.Lerp(6.6f, 0.35f, fall * fall);
                crown.rotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, Time.time * (spill.Solved ? 0f : 9f)) * Quaternion.Euler(8f * fall, 0f, 0f);
                if (was < 1f && fall >= 1f && spill.Active) run.Rubble(spill.Source, 4f);
                light.intensity = spill.Solved ? 0.4f : 1.6f + 1.4f * Mathf.PerlinNoise(Time.time * 9f, 0f);
            };
        }

        void Rings(RingsVault rings)
        {
            var turned = new List<Transform>();
            var lamps = new List<Transform>();
            var paint = mats.Get(new Color(0.98f, 0.88f, 0.7f));
            for (int i = 0; i < 3; i++)
            {
                var stand = rings.Stands[i];
                Solid(PrimitiveType.Cylinder, mats.Get(new Color(0.4f, 0.24f, 0.42f)), stand + Vector3.up * 0.45f, new Vector3(0.7f, 0.45f, 0.7f));
                var solid = new GameObject("Stand").AddComponent<CapsuleCollider>();
                solid.transform.SetParent(transform, false);
                solid.transform.position = stand + Vector3.up * 0.8f;
                (solid.height, solid.radius) = (2.4f, 0.5f);
                turned.Add(Model(cfg.ring, stand + Vector3.up * 2f, Quaternion.identity, 0.95f));
                lamps.Add(Solid(PrimitiveType.Sphere, mats.Glow(sim.Room.light), stand + Vector3.up * 2f, Vector3.one * 0.4f));
                // How it should be, painted behind it, high enough to see over the ring.
                var mark = new GameObject("Mark").transform;
                mark.SetParent(transform, false);
                mark.position = stand + new Vector3(0f, 5f, -6.6f);
                mark.rotation = Quaternion.Euler(0f, 0f, -90f * rings.Wanted[i]);
                var model = cfg.ring.Spawn(mark, "Paint");
                foreach (var r in model.GetComponentsInChildren<Renderer>()) { var flat = new Material[r.sharedMaterials.Length]; for (int m = 0; m < flat.Length; m++) flat[m] = paint; r.sharedMaterials = flat; }
                mark.localScale = new Vector3(1.05f, 1.05f, 0.25f);
            }
            var shown = new float[3];
            for (int i = 0; i < 3; i++) shown[i] = rings.Turned[i] * 90f;
            draw = () =>
            {
                for (int i = 0; i < 3; i++)
                {
                    int to = rings.Solved ? rings.Wanted[i] : rings.Turned[i];
                    shown[i] = Mathf.MoveTowardsAngle(shown[i], to * 90f, 420f * Time.deltaTime);
                    turned[i].rotation = Quaternion.Euler(0f, 0f, -shown[i]);
                    bool right = rings.Solved || rings.Right(i);
                    lamps[i].localScale = Vector3.one * Mathf.MoveTowards(lamps[i].localScale.x, right ? 0.42f + 0.04f * Mathf.Sin(Time.time * 4f) : 0.1f, Time.deltaTime * 2f);
                }
            };
        }

        void Choir(ChoirVault choir)
        {
            var teeth = new List<(Transform t, Transform glow, Light light)>();
            foreach (var t in choir.Targets)
            {
                Vector3 foot = t.at - Vector3.up * 1.9f, face = choir.Middle + Vector3.back * 2f - foot;
                face.y = 0f;
                var tooth = Model(cfg.tooth, foot, Quaternion.LookRotation(face.normalized), 1.35f);
                var solid = tooth.gameObject.AddComponent<CapsuleCollider>();
                (solid.center, solid.height, solid.radius) = (Vector3.up * 0.8f, 1.9f, 0.4f);
                teeth.Add((tooth, Solid(PrimitiveType.Sphere, mats.Glow(sim.Room.light), t.at + face.normalized * 0.75f, Vector3.zero), Glow(t.at + face.normalized * 1.2f, sim.Room.light, 6f, 0f)));
            }
            draw = () =>
            {
                for (int i = 0; i < teeth.Count; i++)
                {
                    float g = choir.Solved ? 0.35f + 0.25f * Mathf.Sin(Time.time * 2f + i) : choir.Targets[i].glow;
                    var (t, glow, light) = teeth[i];
                    // It shivers as it sings.
                    t.localScale = new Vector3(1.35f - 0.1f * g, 1.35f + 0.22f * g, 1.35f - 0.1f * g);
                    glow.localScale = Vector3.one * (0.55f * g);
                    light.intensity = 4.5f * g;
                    if (!choir.Solved && g > 0.95f && Every(0.05f)) run.Fx.Spawn(choir.Targets[i].at, 0.5f, 3.4f, 0.4f, goldColor, 0.06f);
                }
            };
        }

        void Mail(MailVault mail)
        {
            foreach (var p in mail.Pools)
            {
                Patch(Clear(cfg.charge, 0.7f), p, cfg.poolRadius);
                Patch(Clear(Color.white, 0.4f), p, cfg.poolRadius * 0.7f, 0.045f);
            }
            var can = Model(cfg.canister, mail.Canister, Quaternion.identity, 1.15f);
            var warm = Solid(PrimitiveType.Sphere, mats.Glow(cfg.hot), mail.Canister, Vector3.zero);
            var light = Glow(mail.Canister, cfg.hot, 6f, 0f);
            mail.Burst += at =>
            {
                run.Fx.Spawn(at + Vector3.up * 0.6f, 0.8f, 4.5f, 0.35f, run.SoftFx(new Color(1f, 0.55f, 0.15f, 0.9f)));
                run.Rubble(at, 1.6f);
            };
            draw = () =>
            {
                var player = run.Player.transform;
                Vector3 want = mail.Solved ? sim.Middle + new Vector3(1.8f, 0f, -10.4f) : mail.Mine ? player.position + player.forward * 0.55f + Vector3.up * 0.75f : mail.Carried ? mail.Canister + Vector3.up * 0.75f : mail.Canister;
                can.position = Vector3.Lerp(can.position, want, mail.Mine ? 1f : 1f - Mathf.Exp(-12f * Time.deltaTime));
                float h = mail.Heat, shake = h * h * 6f;
                can.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 43f) * shake, mail.Mine ? player.eulerAngles.y : 0f, Mathf.Sin(Time.time * 37f) * shake);
                can.localScale = Vector3.one * (1.15f + 0.22f * h * h);
                warm.position = can.position + Vector3.up * 0.5f;
                warm.localScale = Vector3.one * (mail.Solved ? 0f : 0.78f * Mathf.Clamp01((h - 0.25f) * 1.5f));
                light.transform.position = can.position + Vector3.up * 0.8f;
                light.intensity = 4f * h;
                if (mail.Cooling && h > 0.05f && Every(0.04f)) run.Fx.SpawnShard(can.position + Random.insideUnitSphere * 0.3f, Vector3.up * 1.8f, 0f, 0.5f, 0.9f, run.SoftFx(new Color(1f, 1f, 1f, 0.45f)));
                else if (h > 0.6f && Every(0.05f)) run.Fx.SpawnShard(can.position + Vector3.up * 0.9f, Random.onUnitSphere + Vector3.up * 2.5f, 6f, 0.06f, 0.5f, run.FxColor(cfg.hot));
            };
        }
    }
}
