using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    public enum MapMarkKind { Place, Unknown, Table, Door, Boss, Husk, Waypoint, Den, Flag }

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

    /// <summary>Something worth doing, for the list beside the map.</summary>
    public struct Lead
    {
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
        public void Follow(Lead lead) => Waypoint = lead.at == null || (Waypoint is { } w && w.title == lead.title) ? null : lead;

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
            if (InOpening) ObjectiveWay = (Toward(ref toObjective, ObjectiveAt, out far), far);
            if (Waypoint is { at: { } goal }) LeadWay = (Toward(ref toLead, goal, out far), far);
            if (HuskAbout) HuskWay = (Toward(ref toHusk, HuskAt, out far), far);
        }

        void Explore(Vector3 feet)
        {
            if (Waypoint is { at: { } goal } && Near(new Vector3(feet.x, goal.y, feet.z), goal, 7f)) Waypoint = null;   // there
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
                leads.Add(new Lead { title = Objective, line = ObjectiveLabel, at = ObjectiveAt, color = gold });
                return;
            }
            if (HuskAbout) leads.Add(new Lead { title = "Take your body back", line = "Pip has everything you'd fitted", at = HuskAt, color = cfg.husk.shot });

            ChapterLead(leads);

            if (cfg.toad != null && run.Map != null && run.Map.TryMarker(cfg.toad.marker, out var crown))
            {
                bool done = session.WardenBeaten(cfg.toad.id), known = session.HasReceipt("xp/place/" + cfg.toad.marker);
                leads.Add(new Lead { title = done || known ? cfg.toad.displayName : "Croaking, to the north", line = done ? "Dead. Her socket is lit" : known ? pool != null && !pool.Full && PumpRuns ? "Asleep in the Crown. There's water behind the wheel at the way in" : "Asleep in the Crown, with her eggs round her" : "Past the Sun Gate, under the old seats", done = done, at = crown, color = new Color(0.72f, 0.45f, 1f) });
            }
            if (cfg.brassback != null && run.Map != null && run.Map.TryMarker(cfg.brassback.marker, out var spring))
            {
                bool done = session.HuntDone(cfg.brassback.id), known = session.HasReceipt("xp/place/" + cfg.brassback.marker);
                leads.Add(new Lead { title = done || known ? cfg.brassback.displayName : "A bath, to the west", line = done ? "Dead. The bath is free" : known ? "Sitting at Springwell. Nobody makes you fight him" : "Somebody's left one out by the waterfall", done = done, at = spring, color = new Color(0.3f, 0.85f, 0.75f) });
            }

            if (ThiefAt(cfg, run.Map) is { } pack)
            {
                bool done = session.HuntDone(cfg.thief.id);
                if (done || ThiefMet || session.HasReceipt("xp/place/" + cfg.thief.marker))
                    leads.Add(new Lead { title = done || ThiefMet ? cfg.thief.displayName : "Somebody's pack", line = done ? "Dead. Everybody's things are still lying there" : ThiefMet ? "Under the plaza, waiting for you to reach for it again" : "At the foot of the plaza steps, with nobody near it", done = done, at = pack, color = new Color(0.95f, 0.5f, 0.3f) });
            }

            HuntLeads(leads);
            foreach (var (_, road) in stuckOn) leads.Add(new Lead { title = "Somebody's calling", line = road.Sight.lead, at = road.At, color = new Color(0.4f, 0.8f, 1f) });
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
                leads.Add(new Lead { title = $"Up on the rocks   {opened} / {ledges.Count}", line = up != null ? "There's a ring to hold on to, and something by it" : "You've been up all of them", done = up == null, at = up?.ring, color = new Color(0.72f, 0.45f, 1f) });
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
            if (all > 0) leads.Add(new Lead { title = $"Rooms behind doors   {open} / {all}", line = next != null ? $"The nearest is {next.def.displayName}" : "Every one of them is finished", done = next == null, at = next?.front, color = new Color(1f, 0.55f, 0.75f) });

            // The roads: the nearest thing on one that nobody's had the better of.
            if (run.Sim.Roads.Count > 0)
            {
                int met = 0;
                RoadSim ahead = null;
                foreach (var r in run.Sim.Roads)
                {
                    if (r.Done) met++;
                    else if (ahead == null || (r.At - feet).sqrMagnitude < (ahead.At - feet).sqrMagnitude) ahead = r;
                }
                leads.Add(new Lead { title = $"On the roads   {met} / {run.Sim.Roads.Count}", line = ahead != null ? "Something's up between here and there" : "Nothing left in the way", done = ahead == null, at = ahead?.At, color = new Color(1f, 0.6f, 0.3f) });
            }

            // Guns: what's said about the next one.
            int have = 0;
            GunPattern gun = null;
            foreach (var p in cfg.patterns)
                if (Surgery.PatternOwned(session.Character, p, cfg)) have++; else gun ??= p;
            leads.Add(new Lead { title = $"Guns found   {have} / {cfg.patterns.Count}", line = gun != null ? gun.hint : "Pip has tried them all on", done = gun == null, color = gold });

            int found = 0;
            Place? unseen = null;
            Vector3 where = default;
            foreach (var p in cfg.places)
            {
                if (session.HasReceipt("xp/place/" + p.marker)) { found++; continue; }
                if (run.Map == null || !run.Map.TryMarker(p.marker, out var at)) continue;
                if (unseen == null || (at - feet).sqrMagnitude < (where - feet).sqrMagnitude) { unseen = p; where = at; }
            }
            leads.Add(new Lead { title = $"Places found   {found} / {cfg.places.Count}", line = unseen != null ? "There's somewhere nearby you haven't seen" : "You've been everywhere there is", done = unseen == null, at = unseen != null ? where : null, color = gold });
            if (cfg.sockets > 0) leads.Add(new Lead { title = $"Sockets lit   {session.Imprints} / {cfg.sockets}", line = "At the Sun Gate. One for every warden", done = session.Imprints >= cfg.sockets, color = gold });
        }
    }
}
