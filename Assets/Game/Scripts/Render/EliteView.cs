using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What the elites have on them: a horn to catch shots in, a door to stand behind. The creatures themselves are drawn with all the others.</summary>
    public sealed class EliteView : MonoBehaviour
    {
        const int Guards = 3;

        EliteSim sim;
        EliteConfig cfg;
        RunController run;
        MaterialFactory mats;
        int bright;
        readonly Dictionary<EliteSim.Elite, Transform> props = new();
        readonly Dictionary<EliteSim.Elite, Transform[]> guards = new();
        readonly List<EliteSim.Elite> gone = new();

        public static EliteView Build(EliteSim elites, EliteConfig config, RunController controller, MaterialFactory materials, Transform parent)
        {
            var view = new GameObject("Elites").AddComponent<EliteView>();
            view.transform.SetParent(parent, false);
            (view.sim, view.cfg, view.run, view.mats) = (elites, config, controller, materials);
            view.bright = controller.FxColor(config.spit);
            elites.Popped += at =>
            {
                for (int i = 0; i < 26; i++)
                {
                    Vector3 way = Random.onUnitSphere;
                    way.y = Mathf.Abs(way.y) + 0.2f;
                    controller.Fx.SpawnShard(at + Vector3.up, way * (5f + 7f * Random.value), 12f, 0.12f + 0.12f * Random.value, 0.9f, view.bright);
                }
            };
            elites.Caught += e => { if (view.props.TryGetValue(e, out var horn)) controller.Fx.Spawn(horn.position, 0.5f, 0.15f, 0.15f, view.bright, 0.6f); };
            return view;
        }

        Transform Make(in PrefabModel model)
        {
            var root = new GameObject("Prop").transform;
            root.SetParent(transform, false);
            mats.Convert(model.Spawn(root, "Model"));
            return root;
        }

        void LateUpdate()
        {
            if (sim == null) return;
            float dt = Time.deltaTime, time = Time.time;
            Vector3 eye = run.Player.transform.position;
            foreach (var e in sim.All)
            {
                bool near = sim.Alive(e) && (e.at - eye).sqrMagnitude < 90f * 90f;
                if (!props.TryGetValue(e, out var prop))
                {
                    if (!near) continue;
                    props[e] = prop = Make(e.kind == EliteKind.Catcher ? cfg.funnel : cfg.shield);
                }
                if (prop.gameObject.activeSelf != near) prop.gameObject.SetActive(near);
                if (!near) { Hide(e); continue; }
                var horde = run.Horde;
                Vector3 at = horde.Position[e.id], facing = horde.Facing[e.id];
                facing.y = 0f;
                if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
                float r = horde.Radius(e.id);
                var look = Quaternion.LookRotation(facing);
                if (e.kind == EliteKind.Catcher)
                {
                    // Up and forward when it's catching, back on its head when it isn't. Shaking when it's full.
                    float up = e.doing == EliteSim.Doing.Nothing ? 0f : 1f, shake = e.doing == EliteSim.Doing.Aiming ? e.T : 0f;
                    var want = look * Quaternion.Euler(Mathf.Lerp(-58f, 0f, up), 0f, 0f) * Quaternion.Euler(Mathf.Sin(time * 60f) * 6f * shake, Mathf.Sin(time * 53f) * 6f * shake, 0f);
                    Vector3 to = at + Vector3.up * (r * cfg.funnelAt.x * (1f + 0.35f * (1f - up))) + facing.normalized * (r * cfg.funnelAt.y * up);
                    prop.rotation = Quaternion.Slerp(prop.rotation, want, 1f - Mathf.Exp(-16f * dt));
                    prop.position = Vector3.Lerp(prop.position, to, (prop.position - to).sqrMagnitude > 9f ? 1f : 1f - Mathf.Exp(-22f * dt));
                    prop.localScale = Vector3.one * (r * (1f + 0.05f * e.held + 0.05f * shake * Mathf.Sin(time * 40f)));
                    continue;
                }
                prop.SetPositionAndRotation(at + Vector3.up * (r * cfg.shieldAt.x) + facing.normalized * (r * cfg.shieldAt.y), look * Quaternion.Euler(-6f, 0f, 3f * Mathf.Sin(time * 2.1f)));
                prop.localScale = Vector3.one * (r * 1.05f);
                Cover(e, dt, time);
            }
            gone.Clear();
            foreach (var e in props.Keys) if (!sim.All.Contains(e)) gone.Add(e);
            foreach (var e in gone)
            {
                Destroy(props[e].gameObject);
                props.Remove(e);
                Hide(e);
                guards.Remove(e);
            }
        }

        void Hide(EliteSim.Elite e)
        {
            if (guards.TryGetValue(e, out var three)) foreach (var g in three) g.gameObject.SetActive(false);
        }

        // Little covers going round whoever he's looking after, so it's plain who that is.
        void Cover(EliteSim.Elite e, float dt, float time)
        {
            bool covering = e.doing == EliteSim.Doing.Bracing && sim.HasWard(e) && run.Horde.Softness[e.ward] < 1f;
            if (!guards.TryGetValue(e, out var three))
            {
                if (!covering) return;
                guards[e] = three = new Transform[Guards];
                for (int i = 0; i < Guards; i++) three[i] = Make(cfg.shield);
            }
            for (int i = 0; i < Guards; i++)
            {
                if (three[i].gameObject.activeSelf != covering) three[i].gameObject.SetActive(covering);
                if (!covering) continue;
                float a = time * 2.4f + i * Mathf.PI * 2f / Guards, r = run.Horde.Radius(e.ward);
                Vector3 out_ = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                three[i].SetPositionAndRotation(run.Horde.Position[e.ward] + Vector3.up * (r * 1.1f) + out_ * (r * 1.5f), Quaternion.LookRotation(out_));
                three[i].localScale = Vector3.one * (r * 0.42f);
            }
        }
    }
}
