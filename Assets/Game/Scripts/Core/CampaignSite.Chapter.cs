using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>One line of what the chapter came to.</summary>
    public struct TallyLine
    {
        public string what, amount;
        /// <summary>There's nothing left of it to do.</summary>
        public bool all;
    }

    /// <summary>The end of a chapter: the first lit socket is worth putting a hand on, and says how it went and where the road goes next.</summary>
    public partial class CampaignSite
    {
        const string ChapterRegion = "chapter";

        /// <summary>They've put a hand on it: show the page.</summary>
        public event Action ChapterEnded;

        bool ChapterOver => cfg.chapter != null && !string.IsNullOrEmpty(cfg.chapter.id) && cfg.toad != null && WardenBeaten;
        bool ChapterRead => session.GetFlag(ChapterRegion, cfg.chapter.id) != 0;

        // True when a lit socket has the prompt.
        bool UseSocket(Vector3 feet)
        {
            if (!ChapterOver) return false;
            foreach (var f in flames)
            {
                if (!f.gameObject.activeSelf || !Near(feet, f.parent.position, cfg.chapter.reach)) continue;
                Prompt = cfg.chapter.prompt;
                if (!input.InteractPressed) return true;
                PlaySound?.Invoke(cfg.chapter.touched, f.position, 1f);
                if (!ChapterRead)
                {
                    session.SetFlag(ChapterRegion, cfg.chapter.id, 1);
                    session.Save();
                }
                ChapterEnded?.Invoke();
                return true;
            }
            return false;
        }

        void ChapterLead(List<Lead> leads)
        {
            if (!ChapterOver || flames.Count == 0) return;
            var c = cfg.chapter;
            var gold = new Color(1f, 0.78f, 0.35f);
            if (!ChapterRead) leads.Add(new Lead { id = "chapter", title = c.leadTitle, line = c.leadLine, at = flames[0].parent.position, color = gold });
            else if (cfg.regions == null || !cfg.regions.regions.Exists(r => r.story.Count > 0)) leads.Add(new Lead { id = "chapter/next", kind = LeadKind.Explore, title = c.nextTitle, line = c.nextLine, at = run.Map != null && run.Map.TryMarker(c.nextMarker, out var road) ? road : null, color = gold });
        }

        /// <summary>Everything the page adds up.</summary>
        public List<TallyLine> Tally()
        {
            var c = session.Character;
            var lines = new List<TallyLine>();
            void Of(string what, int have, int all) { if (all > 0) lines.Add(new TallyLine { what = what, amount = $"{have} of {all}", all = have >= all }); }
            int minutes = (int)(c.playSeconds / 60.0);
            lines.Add(new TallyLine { what = "Time", amount = minutes >= 60 ? $"{minutes / 60} h {minutes % 60} min" : $"{minutes} min" });
            lines.Add(new TallyLine { what = "Level", amount = c.level.ToString() });
            lines.Add(new TallyLine { what = "Killed", amount = c.kills.ToString() });
            lines.Add(new TallyLine { what = "Meals", amount = c.meals.ToString() });
            lines.Add(new TallyLine { what = "Died", amount = c.deaths == 0 ? "Never" : c.deaths == 1 ? "Once" : c.deaths == 2 ? "Twice" : $"{c.deaths} times" });
            if (c.contractsDone > 0) lines.Add(new TallyLine { what = "Wanted jobs", amount = c.contractsDone.ToString() });

            int big = 0, bigs = 1;
            if (WardenBeaten) big++;
            if (cfg.brassback != null) { bigs++; if (session.HuntDone(cfg.brassback.id)) big++; }
            if (cfg.thief != null) { bigs++; if (session.HuntDone(cfg.thief.id)) big++; }
            if (cfg.regions != null)
                foreach (var r in cfg.regions.regions)
                {
                    if (r.story.Count == 0) continue;
                    bigs++;
                    if (session.WardenBeaten(r.story[^1].id)) big++;
                }
            Of("Bosses", big, bigs);
            int rooms = 0, open = 0;
            foreach (var d in doors) if (!d.def.locked) { rooms++; if (RoomDone(d)) open++; }
            Of("Puzzle rooms", open, rooms);
            int roads = 0, some = 0;
            foreach (var r in run.Sim.Roads) if (!StoryRoad(cfg.regions, r.Sight.id)) { some++; if (r.Done) roads++; }
            Of("Road events", roads, some);
            int up = 0;
            foreach (var l in ledges) if (!l.closed.gameObject.activeSelf) up++;
            Of("Climbs", up, ledges.Count);
            if (cfg.hunts != null)
            {
                int passed = 0;
                foreach (var s in cfg.hunts.species) if (session.HasReceipt(CampaignSession.TrialKey(CampaignSession.SpeciesOf(s.species)))) passed++;
                Of("Trials", passed, cfg.hunts.species.Count);
            }
            int gunsHad = 0;
            foreach (var p in cfg.patterns) if (Surgery.PatternOwned(c, p, cfg)) gunsHad++;
            Of("Guns", gunsHad, cfg.patterns.Count);
            int places = 0;
            foreach (var p in cfg.places) if (session.HasReceipt("xp/place/" + p.marker)) places++;
            Of("Places", places, cfg.places.Count);
            return lines;
        }
    }
}
