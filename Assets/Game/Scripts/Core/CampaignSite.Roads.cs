using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What there is on the roads between districts, and what it pays.</summary>
    public partial class CampaignSite
    {
        /// <summary>A word about whatever's on the road ahead: its ID and the words. Null: nothing new.</summary>
        public (string id, string text)? RoadHint { get; private set; }

        bool RoadDone(RoadDef sight) => session.HasReceipt("xp/road/" + sight.id);

        void InitRoads()
        {
            var roads = cfg.roads;
            if (roads == null || run.Map == null) return;
            run.Sim.Shots ??= new HostileShots(run.Horde);
            foreach (var sight in roads.sights)
            {
                var sim = RoadSim.Make(roads, sight, run.Horde, run.Sim.Shots, run.Config.families, RoadDone(sight), session.GetFlag("road", sight.id) == 2);
                run.Sim.Roads.Add(sim);
                RoadView.Build(sim, roads, run, mats, transform);
                sim.Sounded += (set, at, pitch) => PlaySound?.Invoke(set, at, pitch);
                sim.WasDone += () =>
                {
                    session.SetFlag("road", sight.id, sim.Otherwise ? 2 : 1);
                    run.Flask?.Regain();
                    session.Award("road/" + sight.id, sight.kind == RoadKind.Pump ? roads.plugXp : roads.xp, sight.doneTitle);
                    string kit = sight.kind == RoadKind.Pump ? session.UseKit(sight.id) : null;
                    var knows = kit == null ? null : run.Config.families.Find(f => CampaignSession.SpeciesOf(f) == kit);
                    if (sim.Otherwise && !string.IsNullOrEmpty(sight.otherTitle)) Announced?.Invoke(sight.otherTitle, sight.otherLine);
                    else Announced?.Invoke(sight.doneTitle, knows != null ? $"{sight.doneLine}. {knows.displayName} parts can go up to rank II" : sight.doneLine);
                };
                if (sim is CapsRoad caps)
                {
                    caps.Gravity = run.Player.Gravity;
                    caps.Flung += (speed, seconds) => { if (run.Player.ControlEnabled) run.Player.Motor?.Fling(speed, seconds); };
                }
                if (sight.kind is RoadKind.Puffer) StandWheels(roads, sim);
                if (sim is PumpRoad pump) Block(pump.Pump, 0.9f, 0.9f, pump.Pump.y + 2.4f);
            }
        }

        // Millstones off somebody's cart, to stand behind.
        void StandWheels(RoadConfig roads, RoadSim sim)
        {
            for (int i = 0; i < roads.wheels.Count; i++)
            {
                Vector3 at = OnGround(sim.At + sim.Side * roads.wheels[i].x + sim.Forward * roads.wheels[i].y), to = sim.At - at;
                to.y = 0f;
                var wheel = new GameObject("Wheel").transform;
                wheel.SetParent(transform, false);
                wheel.SetPositionAndRotation(at, Quaternion.LookRotation(to) * Quaternion.Euler(i % 2 == 0 ? 9f : -7f, 0f, i * 31f % 9f));
                mats.Convert(roads.wheel.Spawn(wheel, "Model"));
                var solid = wheel.gameObject.AddComponent<BoxCollider>();
                (solid.center, solid.size) = (Vector3.up * roads.wheelHeight * 0.45f, new Vector3(roads.wheelHeight * 0.85f, roads.wheelHeight * 0.95f, 0.5f));
                // Its shadow from the puffer, for anything that flies.
                Vector3 across = wheel.right;
                Block(at, Mathf.Max(0.35f, Mathf.Abs(across.x) * roads.wheelHeight * 0.45f), Mathf.Max(0.35f, Mathf.Abs(across.z) * roads.wheelHeight * 0.45f), at.y + roads.wheelHeight);
            }
        }

        void LookAhead(Vector3 feet)
        {
            RoadHint = null;
            if (cfg.roads == null || step != OpeningStep.Joined) return;
            foreach (var r in run.Sim.Roads)
            {
                if (r.Done || string.IsNullOrEmpty(r.Sight.hint)) continue;
                float reach = cfg.roads.hintRange;
                Vector3 at = r is CapsRoad caps ? Nearest(caps, feet) : r.At;
                if ((at - feet).sqrMagnitude < reach * reach) RoadHint = (r.Sight.id, r.Sight.hint);
            }
        }

        // True when something on a road has the prompt.
        bool UseRoads(Vector3 feet)
        {
            foreach (var r in run.Sim.Roads)
            {
                if (r is not PumpRoad pump || !pump.Active) continue;
                if (pump.Running)
                {
                    if (!Near(feet, pump.Pump, cfg.roads.fillReach) || run.Flask is not { } flask || flask.Left >= flask.Most) continue;
                    Prompt = cfg.roads.fillPrompt;
                    if (input.InteractPressed) { flask.Fill(); PlaySound?.Invoke(cfg.roads.gush, pump.Pump, 1.4f); }
                    return true;
                }
                if (!pump.CanPull(feet)) continue;
                bool can = false;
                foreach (var m in cfg.roads.plugPullers) can |= run.Mutations.Level(run.Mutations.IndexOf(m)) > 0;
                if (!can) continue;
                Prompt = cfg.roads.pullPrompt;
                if (input.InteractPressed) { pump.Pull(feet); run.Gun.Gulp(1.4f, 0.4f, true); }
                return true;
            }
            return false;
        }

        static Vector3 Nearest(CapsRoad caps, Vector3 feet)
        {
            Vector3 best = caps.At;
            for (int i = 0; i < caps.Count; i++) if ((caps.Cap(i) - feet).sqrMagnitude < (best - feet).sqrMagnitude) best = caps.Cap(i);
            return best;
        }

        // Dens stay off the ones with a fight of their own.
        static void ClearRoads(CampaignConfig cfg, RunSim sim)
        {
            if (cfg.roads == null) return;
            foreach (var s in cfg.roads.sights)
                if (s.kind is RoadKind.Twins or RoadKind.Puffer or RoadKind.Convoy or RoadKind.Pump or RoadKind.Choir) sim.Territory.KeepClear.Add((new Vector3(s.at.x, 0f, s.at.y), s.kind == RoadKind.Convoy ? 26f : 18f));
        }
    }
}
