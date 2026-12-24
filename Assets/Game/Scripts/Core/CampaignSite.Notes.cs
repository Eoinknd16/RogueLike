using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What they know about one species, for the field notes.</summary>
    public struct FieldNote
    {
        public EnemyFamilyConfig species;
        public string note, where;
        /// <summary>What they wrote before they had a gun, if they'd made friends with one. Null: they hadn't.</summary>
        public string fond;
        /// <summary>They've killed one since, so that's crossed out.</summary>
        public bool crossedOut;
        /// <summary>Its dens are on the map, and whether they could be.</summary>
        public bool tracked, canTrack;
        /// <summary>It's Pip's page: he isn't a species.</summary>
        public bool pip;
        public string Name => pip ? "Pip" : species.displayName;
        /// <summary>They've learned something about it, and they've had the big one.</summary>
        public bool met, elder;
        public int research, rank;
        /// <summary>What it teaches: a part, and the rank they can fit it at (0: not yet).</summary>
        public List<(string part, int rank)> parts;
        public string trialTitle, trial;
        /// <summary>Where the big one is, for somebody who hasn't had it. Null: they have, or nobody knows.</summary>
        public string elderNear;
        public bool trialOpen, trialPassed;
        public int counted, of;
    }

    /// <summary>The field notes: everything there is, and what they've found out about it.</summary>
    public partial class CampaignSite
    {
        readonly Dictionary<(EnemyFamilyConfig, bool), Texture2D> pictures = new();

        public List<FieldNote> Notes()
        {
            var notes = new List<FieldNote>();
            if (cfg.hunts == null) return notes;
            if (cfg.before != null && step >= OpeningStep.FoundPip && !string.IsNullOrEmpty(cfg.before.pipNote) && cfg.opening.pipLook.IsSet)
                notes.Add(new FieldNote { pip = true, met = true, fond = cfg.before.pipNote, crossedOut = step == OpeningStep.Joined, note = cfg.before.pipAfter, parts = new List<(string, int)>() });
            foreach (var h in cfg.hunts.species)
            {
                if (h.species == null) continue;
                string id = CampaignSession.SpeciesOf(h.species);
                int have = session.Character.Research(id);
                var n = new FieldNote
                {
                    species = h.species, note = h.note, research = have, met = have > 0, rank = Surgery.RankFor(have, cfg.researchForRank),
                    elder = session.HasReceipt("xp/elder/" + id), where = have > 0 ? Haunts(h.species) : null, parts = new List<(string, int)>(),
                    trialTitle = h.title, trial = TrialText(h), trialOpen = session.TrialOpen(id), trialPassed = session.HasReceipt(CampaignSession.TrialKey(id)),
                    counted = TrialNews.hunt == h ? TrialNews.now : session.TrialCount(id), of = h.count,
                    fond = cfg.before != null && WasFriendly(h.species) ? cfg.before.Find(h.species)?.note : null,
                };
                // It's another sort of notebook until there's a gun.
                (n.met, n.crossedOut) = (n.met || n.fond != null, n.fond != null && session.HasKilled(id));
                if (InOpening) (n.met, n.where) = (n.fond != null, null);
                if (n.met && !n.elder && !InOpening && ElderAt(h.species) is { } lair) n.elderNear = PlaceNear(lair);
                (n.canTrack, n.tracked) = (HasPin && n.met && !InOpening, session.Character.tracking == id);
                foreach (var g in cfg.grafts) if (g != null && g.species == h.species) n.parts.Add((g.displayName, Mathf.Min(n.rank, g.MaxRank)));
                notes.Add(n);
            }
            return notes;
        }

        // The nearest place with a name, in the middle of a sentence.
        string PlaceNear(Vector3 to)
        {
            string best = null;
            float least = float.MaxValue;
            foreach (var p in cfg.places)
            {
                if (!run.Map.TryMarker(p.marker, out var at)) continue;
                float far = new Vector2(at.x - to.x, at.z - to.z).sqrMagnitude;
                if (far < least) (least, best) = (far, p.marker);
            }
            return best == null ? null : best.StartsWith("The ") ? "the " + best[4..] : best;
        }

        // The places most of its dens are near.
        string Haunts(EnemyFamilyConfig species)
        {
            int family = run.Config.families.IndexOf(species);
            if (run.Sim.Territory == null || run.Map == null || family < 0) return null;
            var near = new Dictionary<string, int>();
            foreach (var d in run.Sim.Territory.Dens)
            {
                if (d.family != family) continue;
                string best = null;
                float least = float.MaxValue;
                foreach (var p in cfg.places)
                {
                    if (!run.Map.TryMarker(p.marker, out var at)) continue;
                    float far = new Vector2(at.x - d.center.x, at.z - d.center.z).sqrMagnitude;
                    if (far < least) (least, best) = (far, p.marker);
                }
                if (best != null) near[best] = near.TryGetValue(best, out int k) ? k + 1 : 1;
            }
            var names = new List<string>(near.Keys);
            names.Sort((a, b) => near[b].CompareTo(near[a]));
            static string The(string place) => place.StartsWith("The ") ? "the " + place[4..] : place;
            return names.Count == 0 ? null : names.Count == 1 ? The(names[0]) : $"{The(names[0])} and {The(names[1])}";
        }

        /// <summary>A drawing of it, or of its outline if they've never met. Printed the first time it's asked for; null: this one isn't yet, and Print will do it.</summary>
        public Texture2D Picture(EnemyFamilyConfig species, bool met, bool print)
        {
            if (pictures.TryGetValue((species, met), out var made)) return made;
            if (!print || cfg.hunts == null) return null;
            made = species == null ? new PosterPrinter(cfg.hunts, cfg.opening.pipLook, mats).Print() : new PosterPrinter(cfg.hunts, species, !met, mats).Print();
            pictures[(species, met)] = made;
            printed.Add(made);
            return made;
        }
    }
}
