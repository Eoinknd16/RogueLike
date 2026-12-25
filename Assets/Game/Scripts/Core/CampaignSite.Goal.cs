using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What to do next, always: a line on the screen and a marker to it, unless they've picked something else on the map.</summary>
    public partial class CampaignSite
    {
        /// <summary>The next big thing. Null in the range, or once there's nothing left.</summary>
        public Goal? Ahead { get; private set; }

        public struct Goal
        {
            public string title, line, label;
            public Vector3? at;
            public Color color;
        }

        float goalIn;
        Guide toGoal;
        public (Vector3 at, float far) GoalWay { get; private set; }

        void TickGoal(float dt)
        {
            if ((goalIn -= dt) <= 0f)
            {
                goalIn = 0.4f;
                Ahead = FindGoal();
            }
            if (Waypoint == null && Ahead is { at: { } to }) GoalWay = (Toward(ref toGoal, to, out float far), far);
        }

        /// <summary>One of the big ones, as the goals tell it.</summary>
        public struct Big
        {
            public BossGoal def;
            public Vector3 at;
            public bool dead, met;
            public string name;
        }

        /// <summary>The big ones in this world, in the order they're best met.</summary>
        public List<Big> Bigs()
        {
            var all = new List<Big>();
            if (run.Map == null) return all;
            foreach (var g in cfg.goals.bosses)
            {
                if (cfg.toad != null && g.id == cfg.toad.id && run.Map.TryMarker(cfg.toad.marker, out var crown))
                    all.Add(new Big { def = g, at = crown, dead = session.WardenBeaten(g.id), met = session.HasReceipt("xp/place/" + cfg.toad.marker), name = cfg.toad.displayName });
                else if (cfg.brassback != null && g.id == cfg.brassback.id && run.Map.TryMarker(cfg.brassback.marker, out var spring))
                    all.Add(new Big { def = g, at = spring, dead = session.HuntDone(g.id), met = session.HasReceipt("xp/place/" + cfg.brassback.marker), name = cfg.brassback.displayName });
                else if (cfg.thief != null && g.id == cfg.thief.id && ThiefAt(cfg, run.Map) is { } bait)
                    all.Add(new Big { def = g, at = bait, dead = session.HuntDone(g.id), met = ThiefMet, name = cfg.thief.displayName });
            }
            return all;
        }

        Goal? FindGoal()
        {
            if (InRange || InOpening) return null;
            var g = cfg.goals;
            var gold = new Color(1f, 0.78f, 0.35f);
            var c = session.Character;
            if (HuskAbout) return new Goal { title = g.huskTitle, line = g.huskLine, color = cfg.husk.shot };   // he has a marker of his own
            if (c.build.fitted.Count == 0 && !AnythingFitted)
            {
                bool any = false;
                foreach (var part in cfg.grafts) any |= part != null && Surgery.OwnedRank(c, part, cfg) > 0;
                if (any) return new Goal { title = g.fitTitle, line = g.fitLine, label = g.fitLabel, at = TablePosition + Vector3.up * 2f, color = gold };
                if (Person(g.firstTalkTo) is { } mara && Next(mara) != null) return new Goal { title = g.talkTitle, line = g.talkLine, label = mara.Who.displayName, at = mara.transform.position + Vector3.up * 2f, color = gold };
                return new Goal { title = g.huntTitle, line = g.huntLine, label = null, at = null, color = gold };
            }
            var bigs = Bigs();
            for (int i = 0; i < bigs.Count; i++)
                if (!bigs[i].dead)
                    return new Goal { title = string.Format(g.bossTitle, i + 1, bigs.Count, bigs[i].name), line = bigs[i].def.line, label = bigs[i].name, at = bigs[i].at + Vector3.up * 4f, color = new Color(1f, 0.42f, 0.36f) };
            if (ChapterOver && !ChapterRead && flames.Count > 0) return new Goal { title = cfg.chapter.leadTitle, line = cfg.chapter.leadLine, label = cfg.chapter.leadTitle, at = flames[0].parent.position + Vector3.up * 3f, color = gold };
            if (RegionGoal() is { } further) return further;
            if (NextElder() is { } elder) return elder;
            return null;
        }

        // They've been under the knife before: they know how it goes.
        bool AnythingFitted => session.Character.hasPreviousBuild || session.Character.husk.active;

        // ---------- the elders ----------

        /// <summary>Where a species' elder is. Null: dead, or it's a friend's world and it isn't known here.</summary>
        public Vector3? ElderAt(EnemyFamilyConfig species)
        {
            var dens = run.Sim.Territory;
            int family = run.Config.families.IndexOf(species);
            if (dens == null || family < 0) return null;
            foreach (int id in dens.ElderIds)
                if (run.Horde.IsAlive(id) && run.Horde.Elder[id] >= 0 && run.Horde.Family[id] == family) return run.Horde.Position[id];
            return null;
        }

        string ElderName(EnemyFamilyConfig species) => species.displayName + " Elder";

        // The ones they've passed the trial of, and haven't had the elder of.
        void ElderLeads(List<Lead> leads)
        {
            if (cfg.hunts == null || cfg.hunts.elderPays <= 0) return;
            foreach (var h in cfg.hunts.species)
            {
                string id = CampaignSession.SpeciesOf(h.species);
                if (h.species == null || session.HadElder(id) || !session.HasReceipt(CampaignSession.TrialKey(id)) || ElderAt(h.species) is not { } at) continue;
                leads.Add(new Lead { id = "elder/" + id, kind = LeadKind.Boss, title = ElderName(h.species), line = $"Mini-boss. Kill it for +{cfg.hunts.elderPays} {h.species.displayName} research", at = at, color = h.species.uiColor });
            }
        }

        Goal? NextElder()
        {
            Goal? best = null;
            float least = float.MaxValue;
            if (cfg.hunts == null) return null;
            foreach (var h in cfg.hunts.species)
            {
                string id = CampaignSession.SpeciesOf(h.species);
                if (h.species == null || session.HadElder(id) || !session.HasReceipt(CampaignSession.TrialKey(id)) || ElderAt(h.species) is not { } at) continue;
                float far = Flat(at - run.Player.transform.position);
                if (far >= least) continue;
                (least, best) = (far, new Goal { title = "Hunt the " + ElderName(h.species), line = $"+{cfg.hunts.elderPays} {h.species.displayName} research", label = ElderName(h.species), at = at + Vector3.up * 5f, color = h.species.uiColor });
            }
            return best;
        }
    }
}
