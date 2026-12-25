using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    public enum MapMarkKind { Place, Unknown, Table, Door, Boss, Husk, Waypoint, Den, Flag, Sail, Flower, Region }

    /// <summary>Something drawn on the map.</summary>
    public struct MapMark
    {
        public Vector3 at;
        public string label;
        public MapMarkKind kind;
        /// <summary>Dealt with: a solved room, a dead boss.</summary>
        public bool done;
        /// <summary>For a den: whose.</summary>
        public Color color;
    }

    /// <summary>What sort of thing a lead is: the list's in groups.</summary>
    public enum LeadKind { Boss, Story, People, Explore }

    /// <summary>Something worth doing, for the list beside the map.</summary>
    public struct Lead
    {
        /// <summary>What it's remembered by: its title can change (it has counts in it).</summary>
        public string id;
        public LeadKind kind;
        public string title, line;
        public bool done;
        /// <summary>Where, if that's known. Choosing the lead marks it in the world.</summary>
        public Vector3? at;
        public Color color;
    }

    /// <summary>What the map screen shows: where the player's been, what they've found there, and what there's still to do.</summary>
    public partial class CampaignSite
    {
        float exploreIn;

        /// <summary>Where the player asked to be pointed to, and what it's called.</summary>
        public Lead? Waypoint { get; private set; }

        /// <summary>Points the way to a lead, or stops if it's the one already chosen.</summary>
        public void Follow(Lead lead)
        {
            Waypoint = lead.at == null || (Waypoint is { } w && w.id == lead.id) ? null : lead;
            session.Follow(Waypoint?.id);
        }

        readonly List<Lead> found = new();
        float lookedIn = 0.5f;

        // What they were following before they died, and whatever's moved since they picked it.
        void KeepFollowing(float dt)
        {
            if (string.IsNullOrEmpty(session.Character.following) || (lookedIn -= dt) > 0f) return;
            lookedIn = 1f;
            Leads(found);
            foreach (var l in found)
                if (l.id == session.Character.following && !l.done && l.at != null) { Waypoint = l; return; }
            Waypoint = null;
            if (!session.Visiting) session.Follow(null);   // it isn't in a friend's world, and it'll still be there at home
        }

        Guide toObjective, toLead, toHusk;

        /// <summary>Where to point the player for something this way off, and how far it is on foot.</summary>
        Vector3 Toward(ref Guide guide, Vector3 goal, out float far)
        {
            guide ??= new Guide(ground, cfg.guideAhead, cfg.guideWithin);
            Vector3 at = guide.Next(run.Player.transform.position, goal, Time.deltaTime);
            far = guide.Far;
            return at;
        }

        /// <summary>The next place to head for, for each thing there's a marker to, and the walk that's left.</summary>
        public (Vector3 at, float far) ObjectiveWay { get; private set; }
        public (Vector3 at, float far) LeadWay { get; private set; }
        public (Vector3 at, float far) HuskWay { get; private set; }

        void FindWays()
        {
            float far;
            KeepFollowing(Time.deltaTime);
            if (InOpening) ObjectiveWay = (Toward(ref toObjective, ObjectiveAt, out far), far);
            if (Waypoint is { at: { } goal }) LeadWay = (Toward(ref toLead, goal, out far), far);
            if (HuskAbout) HuskWay = (Toward(ref toHusk, HuskAt, out far), far);
        }

        void Explore(Vector3 feet)
        {
            if (Waypoint is { at: { } goal } && Near(new Vector3(feet.x, goal.y, feet.z), goal, 7f)) { Waypoint = null; session.Follow(null); }   // there
            exploreIn -= Time.deltaTime;
            if (exploreIn > 0f) return;
            exploreIn = 0.5f;
            if (cfg.mapArea.Contains(new Vector2(feet.x, feet.z))) session.Explore(feet, cfg.mapReveal);
        }

        public bool Explored(Vector3 at) => session.Explored(at);

        public void Marks(List<MapMark> marks)
        {
            marks.Clear();
            if (run.Map == null) return;
            RegionMarks(marks);
            bool nose = run.Sim.Perks.Get(Perk.Nose) != null;   // smells what hasn't been seen
            if (nose) foreach (var g in guns) marks.Add(new MapMark { at = g.at, label = "", kind = MapMarkKind.Unknown });
            foreach (var p in cfg.places)
            {
                if (!run.Map.TryMarker(p.marker, out var at)) continue;
                bool found = session.HasReceipt("xp/place/" + p.marker);
                if (found || Explored(at)) marks.Add(new MapMark { at = at, label = found ? p.marker : "", kind = found ? MapMarkKind.Place : MapMarkKind.Unknown });
            }
            foreach (var r in run.Sim.Roads) if (!r.Done && (nose || Explored(r.At))) marks.Add(new MapMark { at = r.At, label = "", kind = MapMarkKind.Unknown });
            foreach (var r in run.Sim.Roads) if (r is PumpRoad { Running: true } p) marks.Add(new MapMark { at = p.Pump, label = "Water", kind = MapMarkKind.Place });
            if (Tracked is { } prey) foreach (var d in TrackedDens()) marks.Add(new MapMark { at = d.center, label = "", kind = MapMarkKind.Den, color = prey.uiColor });
            foreach (var pole in poles) if (Explored(pole.at)) marks.Add(new MapMark { at = pole.at, label = "", kind = MapMarkKind.Flag, done = pole.up });
            foreach (var view in people) if (!view.Stuck && Explored(view.transform.position)) marks.Add(new MapMark { at = view.transform.position, label = view.Who.displayName, kind = MapMarkKind.Place });
            foreach (var (at, _, _) in tables) if (Explored(at)) marks.Add(new MapMark { at = at, kind = MapMarkKind.Table });
            foreach (var d in doors)
            {
                if (d.def.locked || !nose && !Explored(d.front)) continue;
                bool done = RoomDone(d);
                marks.Add(new MapMark { at = d.front, label = done ? "" : Title(d.def.displayName), kind = MapMarkKind.Door, done = done });
            }
            foreach (var open in openWays) if (Explored(open.hatch)) marks.Add(new MapMark { at = open.hatch, label = "", kind = MapMarkKind.Door, done = true });
            if (toad != null && toad.Alive && Explored(toad.Position)) marks.Add(new MapMark { at = toad.Position, label = cfg.toad.displayName, kind = MapMarkKind.Boss });
            if (brassback != null && brassback.Alive && Explored(brassback.Position)) marks.Add(new MapMark { at = brassback.Position, label = cfg.brassback.displayName, kind = MapMarkKind.Boss });
            if (thief != null && thief.Alive && ThiefMet) marks.Add(new MapMark { at = thief.Bait, label = cfg.thief.displayName, kind = MapMarkKind.Boss });
            if (cfg.hunts != null && Contract.Active && WantedAt is { } hatted) marks.Add(new MapMark { at = hatted, label = Contract.who, kind = MapMarkKind.Boss });
            if (HuskAbout) marks.Add(new MapMark { at = HuskAt, label = cfg.husk.displayName, kind = MapMarkKind.Husk });
            if (Waypoint is { at: { } goal } w) marks.Add(new MapMark { at = goal, label = w.title, kind = MapMarkKind.Waypoint });
        }

        static string Title(string room)
        {
            if (room.StartsWith("the ")) room = room[4..];
            return char.ToUpperInvariant(room[0]) + room[1..];
        }

        // A room's done when its puzzle is, or, in the one with a gun, when that's been taken.
        bool RoomDone(Door d)
        {
            foreach (var v in vaults) if ((v.sim.Middle - d.inside).sqrMagnitude < 30f * 30f) return v.sim.Solved && v.parcel == null;
            foreach (var g in guns) if ((g.at - d.inside).sqrMagnitude < 40f * 40f) return false;
            return true;
        }

        public void Leads(List<Lead> leads)
        {
            leads.Clear();
            var gold = new Color(1f, 0.78f, 0.35f);
            if (InOpening)
            {
                leads.Add(new Lead { id = "opening", title = Objective, line = ObjectiveLabel, at = ObjectiveAt, color = gold });
                return;
            }
            if (HuskAbout) leads.Add(new Lead { id = "husk", title = "Get your body back", line = "Pip's walking about in it, with every part you'd fitted. Beat him to get them back", at = HuskAt, color = cfg.husk.shot });

            ChapterLead(leads);
            foreach (var b in Bigs())
                leads.Add(new Lead { id = b.def.id, title = b.dead || b.met ? "Boss: " + b.name : b.def.unmetTitle, line = b.dead ? b.def.deadLine : !b.met ? b.def.unmetLine : b.def.id == cfg.toad?.id && pool != null && !pool.Full && PumpRuns ? b.def.metLine + ". Turn the wheel at the way in to flood it" : b.def.metLine, done = b.dead, at = b.at, color = new Color(1f, 0.42f, 0.36f) });
            ElderLeads(leads);
            HuntLeads(leads);
            RegionLeads(leads);

            foreach (var (who, road) in stuckOn) leads.Add(new Lead { id = "road/" + road.Sight.id, kind = LeadKind.People, title = "Somebody needs rescuing", line = road.Sight.lead, at = road.At, color = new Color(0.4f, 0.8f, 1f) });
            FlagLead(leads);

            if (HasReel && ledges.Count > 0)
            {
                int opened = 0;
                Ledge up = null;
                Vector3 me = run.Player.transform.position;
                foreach (var l in ledges)
                {
                    if (!l.closed.gameObject.activeSelf) opened++;
                    else if (up == null || (l.ring - me).sqrMagnitude < (up.ring - me).sqrMagnitude) up = l;
                }
                leads.Add(new Lead { id = "ledges", kind = LeadKind.Explore, title = $"Climbs   {opened} / {ledges.Count}", line = up != null ? "Grapple up to a brass ring. There's a chest next to it" : "All done", done = up == null, at = up?.ring, color = new Color(0.72f, 0.45f, 1f) });
            }

            // Rooms: the nearest one that isn't finished.
            int open = 0, all = 0;
            Door next = null;
            Vector3 feet = run.Player.transform.position;
            foreach (var d in doors)
            {
                if (d.def.locked) continue;
                all++;
                if (RoomDone(d)) { open++; continue; }
                if (next == null || (d.front - feet).sqrMagnitude < (next.front - feet).sqrMagnitude) next = d;
            }
            if (all > 0) leads.Add(new Lead { id = "rooms", kind = LeadKind.Explore, title = $"Puzzle rooms   {open} / {all}", line = next != null ? $"Nearest: {next.def.displayName}" : "All done", done = next == null, at = next?.front, color = new Color(1f, 0.55f, 0.75f) });

            // The roads: the nearest thing on one that nobody's had the better of.
            if (run.Sim.Roads.Count > 0)
            {
                int met = 0, some = 0;
                RoadSim ahead = null;
                foreach (var r in run.Sim.Roads)
                {
                    if (StoryRoad(cfg.regions, r.Sight.id)) continue;
                    some++;
                    if (r.Done) met++;
                    else if (ahead == null || (r.At - feet).sqrMagnitude < (ahead.At - feet).sqrMagnitude) ahead = r;
                }
                leads.Add(new Lead { id = "roads", kind = LeadKind.Explore, title = $"Road events   {met} / {some}", line = ahead != null ? "Beat one for XP and a drink for your flask" : "All done", done = ahead == null, at = ahead?.At, color = new Color(1f, 0.6f, 0.3f) });
            }

            // Guns: what's said about the next one.
            int have = 0;
            GunPattern gun = null;
            foreach (var p in cfg.patterns)
                if (Surgery.PatternOwned(session.Character, p, cfg)) have++; else gun ??= p;
            leads.Add(new Lead { id = "guns", kind = LeadKind.Explore, title = $"Guns   {have} / {cfg.patterns.Count}", line = gun != null ? gun.hint : "You have them all", done = gun == null, color = gold });

            int found = 0;
            Place? unseen = null;
            Vector3 where = default;
            foreach (var p in cfg.places)
            {
                if (session.HasReceipt("xp/place/" + p.marker)) { found++; continue; }
                if (run.Map == null || !run.Map.TryMarker(p.marker, out var at)) continue;
                if (unseen == null || (at - feet).sqrMagnitude < (where - feet).sqrMagnitude) { unseen = p; where = at; }
            }
            leads.Add(new Lead { id = "places", kind = LeadKind.Explore, title = $"Places   {found} / {cfg.places.Count}", line = unseen != null ? "Go to the nearest one you haven't seen" : "All done", done = unseen == null, at = unseen != null ? where : null, color = gold });
        }
    }
}
