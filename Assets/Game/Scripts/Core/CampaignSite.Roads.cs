using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What there is on the roads between districts, and what it pays.</summary>
    public partial class CampaignSite
    {
        /// <summary>A word about whatever's on the road ahead: its ID and the words. Null: nothing new.</summary>
        public (string id, string text)? RoadHint { get; private set; }

        const string PlumeFlag = "plume_open";

        // In a friend's world it's what's been done there that counts.
        bool RoadDone(RoadDef sight) => session.GetFlag("road", sight.id) != 0 || !session.Visiting && session.HasReceipt("xp/road/" + sight.id);

        void InitRoads()
        {
            var roads = cfg.roads;
            if (roads == null || run.Map == null) return;
            run.Sim.Shots ??= new HostileShots(run.Horde);
            foreach (var sight in roads.sights) if (string.IsNullOrEmpty(sight.needs) || RoadDone(roads.sights.Find(s => s.id == sight.needs) ?? sight)) AddRoad(roads, sight);
        }

        // One thing on a road. Some aren't there until another's been seen to.
        void AddRoad(RoadConfig roads, RoadDef sight)
        {
            // Done in a friend's world: that counts here, and whoever visits has to be told.
            if (!session.Visiting && session.GetFlag("road", sight.id) == 0 && RoadDone(sight)) session.SetFlag("road", sight.id, 1);
            var sim = RoadSim.Make(roads, sight, run.Horde, run.Sim.Shots, run.Config.families, RoadDone(sight), session.GetFlag("road", sight.id) == 2);
            run.Sim.Roads.Add(sim);
            if (sim.Together) run.Sim.Share(16 + roads.sights.IndexOf(sight), sim);
            var view = RoadView.Build(sim, roads, run, mats, transform);
            sim.Sounded += (set, at, pitch) => PlaySound?.Invoke(set, at, pitch);
            view.Heard += (set, at) => PlaySound?.Invoke(set, at, 1f);
            sim.WasDone += () =>
            {
                session.SetFlag("road", sight.id, sim.Otherwise ? 2 : 1);
                run.Flask?.Regain();
                foreach (var later in roads.sights) if (later.needs == sight.id && !run.Sim.Roads.Exists(r => r.Sight == later)) soon.Add(later);
                session.Award("road/" + sight.id, sight.xp > 0 ? sight.xp : sight.kind == RoadKind.Pump ? roads.plugXp : roads.xp, sim.Otherwise && !string.IsNullOrEmpty(sight.otherTitle) ? sight.otherTitle : sight.doneTitle);
                string kit = sight.kind == RoadKind.Pump ? session.UseKit(sight.id) : null;
                var knows = kit == null ? null : run.Config.families.Find(f => CampaignSession.SpeciesOf(f) == kit);
                if (sim.Otherwise && !string.IsNullOrEmpty(sight.otherTitle)) Announced?.Invoke(sight.otherTitle, sight.otherLine);
                else Announced?.Invoke(sight.doneTitle, knows != null ? $"{sight.doneLine}. {knows.displayName} parts can go up to rank II" : sight.doneLine);
            };
            BindOuterRoad(sim, sight);
            if (sim is CapsRoad caps)
            {
                caps.Gravity = run.Player.Gravity;
                caps.Flung += (speed, seconds) => { if (run.Player.ControlEnabled) run.Player.Motor?.Fling(speed, seconds); };
            }
            if (sight.kind is RoadKind.Puffer) StandWheels(roads, sim);
            if (sim is WormRoad worm) LaySlabs(roads, worm);
            if (sim is PumpRoad pump) Block(pump.Pump, 0.9f, 0.9f, pump.Pump.y + 2.4f);
            if (sim is MirrorRoad mirrors) foreach (var m in mirrors.Mirrors) Block(m.at, 0.7f, 0.7f, m.at.y + 1f);
            if (sim is PlumeRoad plume)
            {
                plume.Gravity = run.Player.Gravity;
                plume.Flung += (speed, seconds) => { if (run.Player.ControlEnabled) run.Player.Motor?.Fling(speed, seconds); };
                int left = session.GetFlag("road", PlumeFlag);
                if (left != 0) plume.Set(left == 1);
                plume.Turned += () => { session.SetFlag("road", PlumeFlag, plume.Open ? 1 : 2); session.Save(); };
            }
            if (sim is BeltRoad belt)
            {
                bool along = Mathf.Abs(belt.Side.x) > Mathf.Abs(belt.Side.z);
                float wide = roads.beltLength * 0.5f + 0.8f;
                Block(belt.At, along ? wide : 0.6f, along ? 0.6f : wide, belt.At.y + roads.beltHeight);
                belt.Emptied = session.GetFlag(CampRegion, BasketFlag) != 0;
                if (belt.Done) toad?.TakeEggs(roads.beltTakes);
                belt.WasDone += () => toad?.TakeEggs(roads.beltTakes);
                view.EggLanded += (at, k) => PlaySound?.Invoke(roads.eggLands, at, 1f + 0.12f * k);
            }
        }

        readonly System.Collections.Generic.List<RoadDef> soon = new();

        // Whatever's just been made possible. Not while the list of them's being gone through.
        void OpenRoads()
        {
            if (soon.Count == 0) return;
            foreach (var sight in soon) AddRoad(cfg.roads, sight);
            soon.Clear();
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

        // What's left of the paving. It can be stood on.
        void LaySlabs(RoadConfig roads, WormRoad worm)
        {
            for (int i = 0; i < worm.Slabs.Count; i++)
            {
                var slab = new GameObject("Slab").transform;
                slab.SetParent(transform, false);
                Vector3 at = worm.Slabs[i], n = Vector3.up;
                if (ground != null)
                {
                    // Lies the way the sand does.
                    Vector3 a = OnGround(at + worm.Side) - OnGround(at - worm.Side), b = OnGround(at + worm.Forward) - OnGround(at - worm.Forward);
                    n = Vector3.Cross(b, a).normalized;
                }
                slab.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, n) * Quaternion.LookRotation(worm.Forward) * Quaternion.Euler(0f, i % 2 * 180f, 0f));
                slab.localScale = new Vector3(roads.slabSize / 3f, 1f, roads.slabSize / 3f);
                mats.Convert(roads.slab.Spawn(slab, "Model"));
                var solid = slab.gameObject.AddComponent<BoxCollider>();
                (solid.center, solid.size) = (Vector3.up * 0.02f, new Vector3(3f, 0.36f, 3f));
            }
        }

        void LookAhead(Vector3 feet)
        {
            OpenRoads();
            RoadHint = null;
            if (cfg.roads == null || step != OpeningStep.Joined) return;
            foreach (var r in run.Sim.Roads)
            {
                if (r.Done || string.IsNullOrEmpty(r.Sight.hint)) continue;
                float reach = cfg.roads.hintRange;
                Vector3 at = r is CapsRoad caps ? Nearest(caps, feet) : r is PlumeRoad plume ? (plume.Grate(0) - feet).sqrMagnitude < (plume.Grate(1) - feet).sqrMagnitude ? plume.Grate(0) : plume.Grate(1) : r.At;
                if ((at - feet).sqrMagnitude < reach * reach) RoadHint = (r.Sight.id, r.Sight.hint);
            }
        }

        // True when something on a road has the prompt.
        bool UseRoads(Vector3 feet)
        {
            foreach (var r in run.Sim.Roads)
            {
                if (r is BeltRoad { Done: true, Emptied: false } belt && belt.SinceBroken > 2f && Near(feet, belt.Basket, cfg.roads.basketReach))
                {
                    Prompt = cfg.roads.basketPrompt;
                    if (!input.InteractPressed) return true;
                    belt.Emptied = true;
                    session.SetFlag(CampRegion, BasketFlag, cfg.roads.beltTakes);
                    session.Save();
                    run.Gun.Gulp(1.2f, 0.4f, true);
                    Announced?.Invoke(cfg.roads.basketTitle, cfg.roads.basketLine);
                    return true;
                }
                if (r is PlumeRoad { Active: true } plume && Near(feet, plume.Lever, cfg.roads.leverReach))
                {
                    Prompt = plume.Open ? cfg.roads.plumeShut : cfg.roads.plumeOpen;
                    if (input.InteractPressed) plume.Pull();
                    return true;
                }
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
                if (s.kind is RoadKind.Rescue or RoadKind.Twins or RoadKind.Puffer or RoadKind.Convoy or RoadKind.Pump or RoadKind.Choir or RoadKind.Worm or RoadKind.Belt or RoadKind.Mirrors or RoadKind.Plume) sim.Territory.KeepClear.Add((new Vector3(s.at.x, 0f, s.at.y), s.kind is RoadKind.Convoy or RoadKind.Worm or RoadKind.Plume ? 28f : 18f));
        }
    }
}
