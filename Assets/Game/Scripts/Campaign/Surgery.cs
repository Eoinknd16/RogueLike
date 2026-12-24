using System;
using System.Collections.Generic;

namespace Roguelike.Campaign
{
    /// <summary>Why a build can or can't be fitted.</summary>
    public enum SurgeryResult
    {
        Ok,
        /// <summary>Nothing would change.</summary>
        NoChange,
        /// <summary>The build was changed elsewhere since the draft was started.</summary>
        Stale,
        UnknownGraft,
        WrongMount,
        NeedsResearch,
        OverBiomass,
        OverStability,
        /// <summary>The save could not be written, so the change was rolled back.</summary>
        SaveFailed,
        /// <summary>The frame isn't owned yet, or this version doesn't know it.</summary>
        FrameLocked,
        /// <summary>The gun hasn't been found yet, or this version doesn't know it.</summary>
        PatternLocked,
        /// <summary>Pip is out there wearing it.</summary>
        OnTheHusk,
    }

    /// <summary>The rules of the surgery table, as plain functions over the records and the catalogue.</summary>
    public static class Surgery
    {
        public static string FrameKey(string id) => "frame/" + id;

        /// <summary>Earned with research, or won from something that had it.</summary>
        public static bool FrameOwned(CharacterRecord c, GunFrame f) => f != null && (f.unlockResearch >= 0 && c.TotalResearch >= f.unlockResearch || c.unlocks.Contains(FrameKey(f.id)));

        /// <summary>How much of other creatures somebody's wearing: every part's rank, and one more for a gun that was found.</summary>
        public static int Worn(BuildRecord build, CampaignConfig cfg)
        {
            if (build == null) return 0;
            int worn = cfg.patterns.Count > 0 && !string.IsNullOrEmpty(build.pattern) && build.pattern != cfg.patterns[0].id ? 1 : 0;
            foreach (var f in build.fitted) if (cfg.Graft(f.graftId) != null) worn += f.rank;
            return worn;
        }

        /// <summary>
        /// A build that doesn't fit is still allowed if it's no heavier than what's being worn: somebody who's overloaded
        /// (the parts got bigger) has to be able to take things off one at a time.
        /// </summary>
        public static bool Lightens(CharacterRecord c, BuildRecord build, CampaignConfig cfg)
        {
            foreach (bool body in new[] { false, true })
            {
                int load = Load(build, cfg, body);
                if (load <= Room(c, build.frame, cfg, body)) continue;
                if (load > Load(c.build, cfg, body) || !body && (build.frame ?? "") != (c.build.frame ?? "")) return false;
            }
            return true;
        }

        /// <summary>The first gun is always owned; the others are found.</summary>
        public static bool PatternOwned(CharacterRecord c, GunPattern p, CampaignConfig cfg) =>
            p != null && (cfg.patterns.Count > 0 && cfg.patterns[0] == p || c.unlocks.Contains(PatternKey(p.id)));

        public static string PatternKey(string id) => "pattern/" + id;

        /// <summary>The part is on the body Pip walked off in.</summary>
        public static bool OnHusk(CharacterRecord c, string graftId)
        {
            if (c.husk == null || !c.husk.active) return false;
            foreach (var f in c.husk.build.fitted) if (f.graftId == graftId) return true;
            return false;
        }

        /// <summary>The gun is in that body's hands. There's always another of the first one.</summary>
        public static bool OnHusk(CharacterRecord c, GunPattern p, CampaignConfig cfg) =>
            p != null && c.husk != null && c.husk.active && c.husk.build.pattern == p.id && !(cfg.patterns.Count > 0 && cfg.patterns[0] == p);

        /// <summary>The highest rank this much research has unlocked.</summary>
        public static int RankFor(int research, int[] thresholds)
        {
            int rank = 0;
            while (thresholds != null && rank < thresholds.Length && research >= thresholds[rank]) rank++;
            return rank;
        }

        public static int OwnedRank(CharacterRecord c, GraftConfig g, CampaignConfig cfg) =>
            Math.Min(g.MaxRank, RankFor(c.Research(CampaignSession.SpeciesOf(g.species)), cfg.researchForRank));

        /// <summary>Points still needed for a rank, 0 if it's unlocked.</summary>
        public static int ResearchNeeded(CharacterRecord c, GraftConfig g, int rank, CampaignConfig cfg)
        {
            if (rank <= 0 || cfg.researchForRank.Length == 0) return 0;
            int need = cfg.researchForRank[Math.Min(rank, cfg.researchForRank.Length) - 1];
            return Math.Max(0, need - c.Research(CampaignSession.SpeciesOf(g.species)));
        }

        /// <summary>Room used on the weapon (body false) or the body (body true).</summary>
        public static int Load(BuildRecord build, CampaignConfig cfg, bool body)
        {
            int total = 0;
            foreach (var f in build.fitted)
            {
                var mount = cfg.Mount(f.mount);
                var graft = cfg.Graft(f.graftId);
                if (mount != null && graft != null && mount.body == body) total += graft.Cost(f.rank);
            }
            return total;
        }

        /// <summary>How much fits: Pip's biomass on this frame, or the body's stability, with what the character's points add.</summary>
        public static int Room(CharacterRecord c, string frameId, CampaignConfig cfg, bool body) =>
            (body ? cfg.stability : cfg.Frame(frameId)?.biomass ?? 0)
            + (c != null ? (int)Levels.Total(c, body ? AttributeEffect.Stability : AttributeEffect.Biomass, cfg.levels) : 0);

        /// <summary>Checks a whole build at once.</summary>
        /// <param name="problem">The mount at fault, or null.</param>
        public static SurgeryResult Validate(CharacterRecord c, BuildRecord build, CampaignConfig cfg, out string problem)
        {
            problem = null;
            var frame = cfg.Frame(build.frame);
            // Whatever is already fitted may stay, even if the rules moved on.
            if ((build.frame ?? "") != (c.build.frame ?? "") && !FrameOwned(c, frame)) return SurgeryResult.FrameLocked;
            if ((build.pattern ?? "") != (c.build.pattern ?? "") && !PatternOwned(c, cfg.Pattern(build.pattern), cfg)) return SurgeryResult.PatternLocked;
            if ((build.pattern ?? "") != (c.build.pattern ?? "") && OnHusk(c, cfg.Pattern(build.pattern), cfg)) return SurgeryResult.OnTheHusk;
            foreach (var f in build.fitted)
            {
                problem = f.mount;
                var graft = cfg.Graft(f.graftId);
                if (OnHusk(c, f.graftId)) return SurgeryResult.OnTheHusk;
                // A part from another version that's already fitted may stay; it just can't be newly fitted.
                var fitted = c.build.Get(f.mount);
                if (graft == null && fitted != null && fitted.graftId == f.graftId && fitted.rank == f.rank) continue;
                if (graft == null || f.rank < 1 || f.rank > graft.MaxRank) return SurgeryResult.UnknownGraft;
                if (!cfg.HasMount(build.frame, cfg.Mount(f.mount)) || graft.mount != f.mount) return SurgeryResult.WrongMount;
                if (f.rank > OwnedRank(c, graft, cfg)) return SurgeryResult.NeedsResearch;
            }
            problem = null;
            if (Load(build, cfg, body: false) > (frame == null ? 0 : Room(c, build.frame, cfg, body: false))) return SurgeryResult.OverBiomass;
            if (Load(build, cfg, body: true) > Room(c, build.frame, cfg, body: true)) return SurgeryResult.OverStability;
            return SurgeryResult.Ok;
        }

        /// <summary>
        /// Puts a build on a run: Pip's mutations and the scavenger's graft. A part this version of the
        /// game doesn't know stays in the save and is reported, never dropped.
        /// </summary>
        public static List<string> Apply(BuildRecord build, RunSim sim, CampaignConfig cfg)
        {
            var missing = new List<string>();
            var levels = new int[sim.Mutations.Count];
            var body = new List<(GraftConfig, int)>();
            foreach (var f in build.fitted)
            {
                var graft = cfg.Graft(f.graftId);
                if (graft == null) { missing.Add(f.graftId); continue; }
                if (graft.mutation != null)
                {
                    int m = sim.Mutations.IndexOf(graft.mutation);
                    if (m >= 0) levels[m] = f.rank;
                }
                else body.Add((graft, f.rank));
            }
            for (int m = 0; m < levels.Length; m++) sim.Mutations.SetLevel(m, levels[m]);
            sim.Body?.Set(body);
            return missing;
        }
    }
}
