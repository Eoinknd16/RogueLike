using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The Basin's warden: the Mother Toad asleep in the Crown until she's beaten, and what beating her pays.</summary>
    public partial class CampaignSite
    {
        ToadSim toad;

        /// <summary>True once the Basin's warden is dead in this world.</summary>
        public bool WardenBeaten => cfg.toad == null || session.WardenBeaten(cfg.toad.id);

        readonly List<Transform> flames = new();

        void InitWarden()
        {
            BuildSockets();
            var t = cfg.toad;
            if (t == null || t.family == null || run.Map == null || !run.Map.TryMarker(t.marker, out var at)) return;
            if (session.WardenBeaten(t.id))
            {
                ToadView.LeaveCrown(t, mats, transform, OnGround(at));
                return;
            }
            int family = run.Config.families.IndexOf(t.family);
            if (family < 0) return;
            toad = new ToadSim(t, run.Horde, run.Sim.Strikes, family, at);
            run.Sim.Toad = toad;
            // If they've got her children, she says so.
            toad.Woke += () => Announced?.Invoke(t.displayName, cfg.before != null && cfg.before.mumLine.Length > 0 && session.GetFlag(CampRegion, ToadletsFlag) > 0 ? cfg.before.mumLine : t.line);
            toad.GaveUp += () => Announced?.Invoke(t.displayName, "THAT'S RIGHT, RUN! Some of us have eggs to sit on!");
            toad.Turned += TurnWater;
            ToadView.Build(toad, run, mats, transform, () =>
            {
                if (run.Config.families[family] is { } frog) session.BeatWarden(t.id, t.displayName, CampaignSession.SpeciesOf(frog), t.research);
                Announced?.Invoke(t.deadTitle, t.deadLine);
                LightSockets();
                EggsLeft();
                StartCoroutine(GiveReel());
            });
        }

        BrassbackSim brassback;

        void InitBrassback()
        {
            var b = cfg.brassback;
            if (b == null || b.family == null || run.Map == null || !run.Map.TryMarker(b.marker, out var at)) return;
            if (session.HuntDone(b.id))
            {
                BrassbackView.LeaveTub(b, mats, transform, OnGround(at));
                return;
            }
            int family = run.Config.families.IndexOf(b.family);
            if (family < 0) return;
            run.Sim.Shots ??= new HostileShots(run.Horde);
            brassback = new BrassbackSim(b, run.Horde, run.Sim.Shots, family, at);
            run.Sim.Brassback = brassback;
            brassback.Woke += () => Announced?.Invoke(b.displayName, b.line);
            brassback.GaveUp += () => Announced?.Invoke(b.displayName, "He has sat back down");
            BrassbackView.Build(brassback, run, mats, transform, () =>
            {
                session.FinishHunt(b.id, b.displayName, CampaignSession.SpeciesOf(b.family), b.research, b.xp, b.frame, b.keepsake);
                Announced?.Invoke(b.deadTitle, b.deadLine);
            });
        }

        // Five plinths in front of the wheel, each with an empty claw until a warden is dead.
        void BuildSockets()
        {
            if (cfg.sockets <= 0 || !cfg.socket.IsSet || run.Map == null || !run.Map.TryMarker(cfg.socketMarker, out var gate)) return;
            for (int i = 0; i < cfg.sockets; i++)
            {
                float a = cfg.socketYaw + (cfg.sockets > 1 ? (i / (cfg.sockets - 1f) - 0.5f) * cfg.socketSpread : 0f);
                Vector3 at = gate + Quaternion.Euler(0f, a, 0f) * Vector3.forward * cfg.socketRing;
                if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
                var root = new GameObject($"Socket {i + 1}").transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(at, Quaternion.Euler(0f, a, 0f));
                mats.Convert(cfg.socket.Spawn(root, "Plinth"));
                var solid = root.gameObject.AddComponent<CapsuleCollider>();
                (solid.center, solid.height, solid.radius) = (Vector3.up * 0.7f, 1.8f, 0.5f);
                Block(at, 0.4f, 0.4f, at.y + 1f);

                var color = cfg.socketColors.Count > 0 ? cfg.socketColors[i % cfg.socketColors.Count] : Color.white;
                var flame = mats.Primitive(PrimitiveType.Sphere, color, root, "Imprint", keepCollider: false).transform;
                flame.GetComponent<Renderer>().sharedMaterial = mats.Glow(color);
                flame.localPosition = Vector3.up * 1.32f;
                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(flame, false);
                (light.type, light.color, light.range, light.intensity) = (LightType.Point, color, 7f, 3f);
                flame.gameObject.SetActive(false);
                flames.Add(flame);
            }
            LightSockets();
        }

        void LightSockets()
        {
            int lit = session.Imprints;
            for (int i = 0; i < flames.Count; i++) flames[i].gameObject.SetActive(i < lit);
        }

        void LateUpdate()
        {
            DrawReel();
            WearHat(Time.deltaTime);
            TickFlowers();
            // Each beats like something that's still alive.
            for (int i = 0; i < flames.Count; i++)
                if (flames[i].gameObject.activeSelf) flames[i].localScale = Vector3.one * (0.42f + 0.06f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * 1.9f + i)), 6f));
        }
    }
}
