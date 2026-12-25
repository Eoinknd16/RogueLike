using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Places on the map worth finding. Each is announced and pays once per character.</summary>
    public partial class CampaignSite
    {
        readonly List<(Place place, Vector3 at)> unfound = new();

        void InitPlaces()
        {
            session.StatsChanged += ApplyStats;
            ApplyStats();
            run.Sim.Perks.Held += () => Announced?.Invoke("Stubborn", "Not dead yet! You take much less damage for a moment");
            run.Horde.Killed += (family, at, byPlayer) =>
            {
                bool scarecrow = run.Horde.KillDriven && shepherd != null && shepherd.Puppets.Exists(p => p.id == run.Horde.LastDeath.id);   // there's always another one of those
                if (byPlayer && !scarecrow && (run.Horde.KillElder >= 0 || run.Horde.KillDriven) && run.Sim.Perks.Get(Perk.Pickings) != null) run.Flask?.Regain();
            };
            if (InRange || run.Map == null || cfg.levels == null) return;
            // Anywhere they'd found before there was a map to draw it on.
            foreach (var p in cfg.places)
                if (session.HasReceipt("xp/place/" + p.marker) && run.Map.TryMarker(p.marker, out var seen) && !session.Explored(seen)) session.Explore(seen, cfg.mapReveal);
            foreach (var p in cfg.places)
                if (!session.HasReceipt("xp/place/" + p.marker) && run.Map.TryMarker(p.marker, out var at)) unfound.Add((p, at));
        }

        void ApplyStats()
        {
            var stats = CharacterStats.Of(session.Character, cfg.levels);
            run.ApplyStats(stats);
            run.Flask?.Hold(cfg.flaskSwigs + stats.flaskSwigs);
            run.Flask?.Ease(stats.flaskEase);
            run.FlaskPace = Mathf.Lerp(cfg.flaskPace, 1f, stats.flaskEase);
        }

        void LookAround(Vector3 feet)
        {
            for (int i = 0; i < unfound.Count; i++)
            {
                var (p, at) = unfound[i];
                Vector3 d = at - feet;
                if (new Vector2(d.x, d.z).sqrMagnitude > p.radius * p.radius || Mathf.Abs(d.y) > p.radius) continue;
                unfound.RemoveAt(i);
                Announced?.Invoke(p.marker, p.line);
                session.Award("place/" + p.marker, cfg.levels.place, p.marker);
                return;
            }
        }
    }
}
