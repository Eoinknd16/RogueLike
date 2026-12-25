using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The land outside the Basin: what it's like to cross, and what makes it easier. Sails go up over the salt and stay
    /// up, and flowers that listen can be picked before they hear anything.
    /// </summary>
    public partial class CampaignSite
    {
        const string HelpPrefix = "help/";

        sealed class Sail
        {
            public HelpPlace place;
            public RegionDef region;
            public Vector3 at;
            public Transform cloth;
            public bool up;
            public float raised;
        }

        sealed class Listener
        {
            public RegionSim.Ear ear;
            public Transform root, horn, stump;
            public Renderer[] glow;
            public Light light;
            public float turn, swell;
        }

        readonly List<Sail> sails = new();
        readonly List<Listener> listeners = new();
        RegionDef saidOf;
        float awayFrom;
        MaterialPropertyBlock paint;

        /// <summary>The rules of wherever they are. Null in the range.</summary>
        public RegionSim Regions => run != null && run.Sim != null ? run.Sim.Regions : null;

        // Before the first tick, with the starter dens.
        static void SettleRegions(CampaignConfig cfg, RunSim sim)
        {
            if (cfg.regions == null) return;
            foreach (var r in cfg.regions.regions)
                foreach (var d in r.dens)
                    if (d.family != null) sim.Territory.FixedDens.Add(new StarterDen { family = d.family, position = new Vector3(d.at.x, 0f, d.at.y), radius = d.radius, residents = d.residents });
        }

        void InitRegions()
        {
            var c = cfg.regions;
            if (c == null || run.Map == null) return;
            var sim = run.Sim.Regions = new RegionSim(c, run.Horde);
            foreach (var (at, _, _) in tables) sim.Shade.Add((at, c.tableShade));
            foreach (var r in c.regions)
            {
                foreach (var pool in r.pools) sim.Shade.Add((OnGround(new Vector3(pool.x, 0f, pool.y)), pool.z));
                foreach (var h in r.helps)
                    if (r.rule == TravelRule.Dry) Rig(r, h);
                    else if (r.rule == TravelRule.Hush) Plant(r, h, sim);
            }
            sim.Entered += Arrived;
            sim.Turned += e => PlaySound?.Invoke(c.flowerTurns, e.at + Vector3.up * c.flowerHigh, 1f);
            sim.Screamed += Shriek;
        }

        bool HelpDone(RegionDef r, HelpPlace h) => session.GetFlag(r.id, HelpPrefix + h.id) != 0;

        void Arrived(RegionDef r)
        {
            if (r == saidOf && awayFrom < cfg.regions.saysAgainAfter) return;
            (saidOf, awayFrom) = (r, 0f);
            Announced?.Invoke(r.displayName, string.Format(r.line, $"{r.levels.x} to {r.levels.y}"));
        }

        void TickRegions(Vector3 feet, float dt)
        {
            if (Regions is not { } sim) return;
            sim.Night = session.Sky != null ? session.Sky.Night01 : 1f;
            sim.Busy = run.Sim.BossFight != null;
            if (HornsHere is { } horns) horns.Locked = shepherd is { Fighting: true };
            if (sim.Here != saidOf) awayFrom += dt;
            if (run.Player.Motor is { } motor) motor.Breath = sim.Breath;
            TickSails(feet, dt);
            TickEars(feet, dt);
        }

        // ---------- sails ----------

        void Rig(RegionDef r, HelpPlace h)
        {
            var c = cfg.regions;
            Vector3 at = OnGround(new Vector3(h.at.x, 0f, h.at.y));
            var root = new GameObject("Sail " + h.id).transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, h.yaw, 0f));
            mats.Convert(c.sailPosts.Spawn(root, "Posts"));
            var cloth = new GameObject("Cloth").transform;
            cloth.SetParent(root, false);
            mats.Convert(c.sailCloth.Spawn(cloth, "Model"));
            var solid = root.gameObject.AddComponent<CapsuleCollider>();
            (solid.radius, solid.height, solid.center) = (0.2f, 5f, new Vector3(0f, 2.5f, -SailMast));
            bool up = HelpDone(r, h);
            var sail = new Sail { place = h, region = r, at = at, cloth = cloth, up = up, raised = up ? 1f : 0f };
            sails.Add(sail);
            Billow(sail);
            if (up) Regions.Shade.Add((at, c.sailShade));
        }

        /// <summary>How far behind its middle a sail's mast stands, metres. The model's made to it.</summary>
        public const float SailMast = 3f;

        void TickSails(Vector3 feet, float dt)
        {
            foreach (var s in sails)
            {
                if ((s.at - feet).sqrMagnitude > 190f * 190f) continue;
                s.raised = Mathf.MoveTowards(s.raised, s.up ? 1f : 0f, dt / Mathf.Max(0.05f, cfg.regions.sailSeconds));
                Billow(s);
            }
        }

        // Rolled up against the mast until it's let go of. Then it's out with a crack, and breathes.
        static void Billow(Sail s)
        {
            float t = Time.time, u = s.raised, open = u <= 0f ? 0f : 1f - Mathf.Exp(-6f * u) * Mathf.Cos(u * 11f), seed = s.at.x * 0.31f;
            float wind = u * (0.03f * Mathf.Sin(t * 1.7f + seed) + 0.015f * Mathf.Sin(t * 4.3f + seed));
            s.cloth.localPosition = new Vector3(0f, Mathf.Lerp(0.9f, 0f, u), -SailMast);
            s.cloth.localScale = new Vector3(Mathf.LerpUnclamped(0.12f, 1f, open), Mathf.LerpUnclamped(0.8f, 1f, open) * (1f + wind), Mathf.LerpUnclamped(0.075f, 1f, open));
        }

        void Raise(Sail s, bool quiet)
        {
            if (s.up) return;
            s.up = true;
            Regions.Shade.Add((s.at, cfg.regions.sailShade));
            if (!quiet) PlaySound?.Invoke(cfg.regions.sailUp, s.at + Vector3.up * 3f, 1f);
        }

        // ---------- flowers ----------

        void Plant(RegionDef r, HelpPlace h, RegionSim sim)
        {
            var c = cfg.regions;
            Vector3 at = OnGround(new Vector3(h.at.x, 0f, h.at.y));
            var ear = new RegionSim.Ear { place = h, region = r, at = at, picked = HelpDone(r, h), toward = Quaternion.Euler(0f, h.yaw, 0f) * Vector3.forward };
            sim.Ears.Add(ear);
            var root = new GameObject("Flower " + h.id).transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(at, Quaternion.identity);
            var stalk = new GameObject("Stalk").transform;
            stalk.SetParent(root, false);
            mats.Convert(c.flowerStalk.Spawn(stalk, "Model"));
            var horn = new GameObject("Horn").transform;
            horn.SetParent(root, false);
            horn.localPosition = Vector3.up * c.flowerHigh;
            mats.Convert(c.flowerHorn.Spawn(horn, "Model"));
            var stump = new GameObject("Stump").transform;
            stump.SetParent(root, false);
            mats.Convert(c.flowerStump.Spawn(stump, "Model"));
            // How it's feeling, down its throat.
            var throat = mats.Primitive(PrimitiveType.Sphere, c.flowerCalm, horn, "Throat", keepCollider: false);
            throat.transform.localPosition = new Vector3(0f, 0f, 0.22f);
            throat.transform.localScale = Vector3.one * 0.26f;
            throat.GetComponent<Renderer>().sharedMaterial = mats.Glow(c.flowerCalm);
            var angry = mats.Primitive(PrimitiveType.Sphere, c.flowerAngry, horn, "Anger", keepCollider: false);
            angry.transform.localPosition = throat.transform.localPosition;
            angry.GetComponent<Renderer>().sharedMaterial = mats.Glow(c.flowerAngry);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(horn, false);
            light.transform.localPosition = new Vector3(0f, 0f, 0.7f);
            (light.type, light.color, light.range, light.intensity) = (LightType.Point, c.flowerCalm, 4f, 0.5f);
            var f = new Listener { ear = ear, root = root, horn = horn, stump = stump, light = light, turn = h.yaw, glow = new[] { throat.GetComponent<Renderer>(), angry.GetComponent<Renderer>() } };
            listeners.Add(f);
            stalk.gameObject.SetActive(!ear.picked);
            horn.gameObject.SetActive(!ear.picked);
            stump.gameObject.SetActive(ear.picked);
        }

        void TickEars(Vector3 feet, float dt)
        {
            var c = cfg.regions;
            float t = Time.time;
            foreach (var f in listeners)
            {
                var e = f.ear;
                bool near = !e.picked && (e.at - feet).sqrMagnitude < 90f * 90f;
                if (f.light.enabled != near) f.light.enabled = near;
                if (!near) continue;
                float minds = Mathf.Clamp01(e.heard / c.flowerMinds), scream = Mathf.Clamp01(1f - e.screamed / 1.4f), seed = e.at.x * 0.7f;
                float want = Mathf.Atan2(e.toward.x, e.toward.z) * Mathf.Rad2Deg;
                f.turn = Mathf.MoveTowardsAngle(f.turn, want, dt * 220f);
                f.swell = Mathf.Lerp(f.swell, minds, 1f - Mathf.Exp(-12f * dt));
                float shake = scream * Mathf.Sin(t * 70f);
                f.horn.localRotation = Quaternion.Euler(-8f + 5f * Mathf.Sin(t * 0.9f + seed) - 24f * scream + 4f * shake, f.turn + 9f * (1f - minds) * Mathf.Sin(t * 0.55f + seed), 5f * Mathf.Sin(t * 0.7f + seed) + 6f * shake);
                f.horn.localScale = new Vector3(1f + 0.28f * f.swell + 0.5f * scream, 1f + 0.28f * f.swell + 0.5f * scream, 1f + 0.12f * f.swell + 0.35f * scream);
                float hot = Mathf.Max(minds, scream);
                f.glow[0].transform.localScale = Vector3.one * (0.26f * (1f - hot));
                f.glow[1].transform.localScale = Vector3.one * (0.42f * hot * (1f + 0.15f * Mathf.Sin(t * 20f)));
                f.light.color = Color.Lerp(c.flowerCalm, c.flowerAngry, hot);
                f.light.intensity = 0.5f + 4f * hot;
            }
        }

        void Shriek(RegionSim.Ear e)
        {
            var c = cfg.regions;
            Vector3 at = e.at + Vector3.up * c.flowerHigh;
            PlaySound?.Invoke(c.flowerScreams, at, 1f);
            int red = run.FxColor(c.flowerAngry);
            run.Fx.Spawn(at, 1f, 9f, 0.45f, red, 0.3f);
            run.Fx.Spawn(at, 0.6f, 16f, 0.8f, red, 0.18f);
            for (int i = 0; i < 18; i++) run.Fx.SpawnShard(at, Quaternion.Euler(Random.Range(-35f, 20f), Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(4f, 9f), 6f, 0.12f, 0.9f, red);
            if (Flat(e.at - run.Player.transform.position) < c.flowerCalls) Announced?.Invoke(c.screamTitle, c.screamLine);
        }

        void Pick(Listener f, bool quiet)
        {
            var e = f.ear;
            if (e.picked) return;
            e.picked = true;
            foreach (Transform part in f.root) part.gameObject.SetActive(part == f.stump);
            if (quiet) return;
            PlaySound?.Invoke(cfg.regions.flowerPicked, e.at + Vector3.up, 1f);
            int green = run.FxColor(cfg.regions.flowerCalm);
            for (int i = 0; i < 14; i++) run.Fx.SpawnShard(e.at + Vector3.up * cfg.regions.flowerHigh, Random.onUnitSphere * 2.5f + Vector3.up * 2f, 7f, 0.1f, 0.8f, green);
        }

        // ---------- using them ----------

        // True when a sail or a flower has the prompt.
        bool UseRegions(Vector3 feet)
        {
            var c = cfg.regions;
            if (Regions is not { Here: { } here }) return false;
            foreach (var s in sails)
            {
                if (s.up || s.region != here || !Near(new Vector3(feet.x, s.at.y, feet.z), s.at, c.sailReach) || Mathf.Abs(feet.y - s.at.y) > 3f) continue;
                Prompt = c.sailPrompt;
                if (!input.InteractPressed) return true;
                Raise(s, quiet: false);
                Helped(s.region, s.place, c.sailXp, c.sailTitle, c.sailLine);
                return true;
            }
            foreach (var f in listeners)
            {
                var e = f.ear;
                if (e.picked || e.region != here || !Near(new Vector3(feet.x, e.at.y, feet.z), e.at, c.flowerReach) || Mathf.Abs(feet.y - e.at.y) > 3f) continue;
                Prompt = c.flowerPrompt;
                if (!input.InteractPressed) return true;
                Pick(f, quiet: false);
                Helped(e.region, e.place, c.flowerXp, c.flowerTitle, c.flowerLine);
                return true;
            }
            return false;
        }

        void Helped(RegionDef r, HelpPlace h, int xp, string title, string line)
        {
            session.SetFlag(r.id, HelpPrefix + h.id, 1);
            session.Save();
            int done = HelpsDone(r);
            Announced?.Invoke(title, done >= r.helps.Count ? r.helpsDone : string.Format(line, done, r.helps.Count));
            session.Award($"help/{r.id}/{h.id}", xp, title);
        }

        int HelpsDone(RegionDef r)
        {
            int n = 0;
            foreach (var h in r.helps) if (HelpDone(r, h)) n++;
            return n;
        }

        // A friend's put a sail up, or picked something.
        bool HearRegion(string region, string what)
        {
            if (cfg.regions == null || cfg.regions.Find(region) == null || !what.StartsWith(HelpPrefix)) return false;
            string id = what.Substring(HelpPrefix.Length);
            foreach (var s in sails) if (s.region.id == region && s.place.id == id) Raise(s, quiet: false);
            foreach (var f in listeners) if (f.ear.region.id == region && f.ear.place.id == id) Pick(f, quiet: false);
            return true;
        }

        // ---------- their stories ----------

        static bool StoryRoad(RegionConfig c, string id)
        {
            if (c == null) return false;
            foreach (var r in c.regions) if (r.story.Exists(s => s.id == id)) return true;
            return false;
        }

        /// <summary>A step of a region's story, how far through it is, and where.</summary>
        public struct Chapter
        {
            public RegionDef region;
            public StoryStep step;
            public int nth;
            public bool boss;
            public Vector3 at;
        }

        // Its boss is dead, so there's nothing that has to be done there first any more.
        bool Over(RegionDef r) => r.story.Exists(s => session.WardenBeaten(s.id));
        /// <summary>The same for whichever region a step's in.</summary>
        bool Over(string step) => cfg.regions != null && cfg.regions.regions.Exists(r => r.story.Exists(s => s.id == step) && Over(r));

        // Where there's something to do about it, which isn't always the middle of it.
        Vector3 Meets(RoadSim r, Vector3 feet)
        {
            switch (r)
            {
                case CapsRoad caps: return Nearest(caps, feet);
                case PlumeRoad plume: return (plume.Grate(0) - feet).sqrMagnitude < (plume.Grate(1) - feet).sqrMagnitude ? plume.Grate(0) : plume.Grate(1);
                case EscortRoad escort: return escort.Beetle;
                case HornsRoad horns:
                {
                    Vector3? near = null;
                    foreach (var h in horns.Horns) if (!h.shut && (near is not { } best || (h.at - feet).sqrMagnitude < (best - feet).sqrMagnitude)) near = h.at;
                    return near ?? r.At;
                }
                default: return r.At;
            }
        }

        /// <summary>What's next in a region. Null: it's all done, or its boss is.</summary>
        public Chapter? StoryOf(RegionDef r)
        {
            if (Over(r)) return null;
            for (int i = 0; i < r.story.Count; i++)
            {
                var s = r.story[i];
                var road = run.Sim.Roads.Find(x => x.Sight.id == s.id);
                if (road != null)
                {
                    if (road.Done) continue;
                    return new Chapter { region = r, step = s, nth = i, at = Meets(road, run.Player.transform.position) };
                }
                if (BossAt(s.id) is { } lair && !session.WardenBeaten(s.id)) return new Chapter { region = r, step = s, nth = i, boss = true, at = lair };
            }
            return null;
        }

        // Where a region's boss is to be found. Null: it isn't one this version knows.
        Vector3? BossAt(string id)
        {
            // He's worth going to where he is. Once he's stopped, that's his court.
            if (cfg.king != null && id == cfg.king.id && king is { Tame: false }) return king.Brake;
            if (cfg.shepherd != null && id == cfg.shepherd.id && shepherd != null) return new Vector3(cfg.shepherd.glade.x, 0f, cfg.shepherd.glade.y) is var at ? OnGround(at) : null;
            return null;
        }

        void RegionLeads(List<Lead> leads)
        {
            var c = cfg.regions;
            if (c == null) return;
            foreach (var r in c.regions)
            {
                if (StoryOf(r) is { } now)
                    leads.Add(new Lead { id = "story/" + r.id, kind = LeadKind.Story, title = now.step.title, line = $"{r.displayName}, levels {r.levels.x} to {r.levels.y}. {now.step.line}", at = now.at, color = r.color });
                else if (r.story.Count > 0) leads.Add(new Lead { id = "story/" + r.id, kind = LeadKind.Story, title = r.displayName, line = "The boss is dead", done = true, color = r.color });
                if (r.helps.Count == 0) continue;
                int done = HelpsDone(r);
                Vector3 feet = run.Player.transform.position;
                Vector3? next = null;
                foreach (var h in r.helps)
                    if (!HelpDone(r, h) && OnGround(new Vector3(h.at.x, 0f, h.at.y)) is var at && (next == null || (at - feet).sqrMagnitude < (next.Value - feet).sqrMagnitude)) next = at;
                leads.Add(new Lead { id = "helps/" + r.id, kind = LeadKind.Story, title = $"{r.helpsTitle}   {done} / {r.helps.Count}", line = next != null ? r.helpsLine : r.helpsDone, done = next == null, at = next, color = r.color });
            }
        }

        // Once the Basin's seen to: whichever they're in, or the easiest that isn't done. They can be done in any order.
        Goal? RegionGoal()
        {
            if (cfg.regions == null) return null;
            Chapter? first = StoryIn(cfg.regions.At(run.Player.transform.position));
            foreach (var r in cfg.regions.regions) first ??= StoryIn(r);
            return first is { } now ? new Goal { title = now.step.title, line = now.step.line, label = now.step.label, at = now.at + Vector3.up * 3f, color = now.region.color } : null;

            Chapter? StoryIn(RegionDef r) => r == null ? null : StoryOf(r);
        }

        void RegionMarks(List<MapMark> marks)
        {
            var c = cfg.regions;
            if (c == null) return;
            foreach (var r in c.regions)
            {
                marks.Add(new MapMark { at = new Vector3(r.nameAt.x, 0f, r.nameAt.y), label = $"{r.displayName}\nLevels {r.levels.x} to {r.levels.y}", kind = MapMarkKind.Region, color = r.color });
                foreach (var h in r.helps)
                {
                    var at = new Vector3(h.at.x, 0f, h.at.y);
                    if (Explored(at)) marks.Add(new MapMark { at = at, label = "", kind = r.rule == TravelRule.Dry ? MapMarkKind.Sail : MapMarkKind.Flower, done = HelpDone(r, h), color = r.color });
                }
            }
        }
    }
}
