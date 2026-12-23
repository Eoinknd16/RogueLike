using UnityEngine;

namespace Roguelike
{
    /// <summary>The creatures in the dens that have learned something.</summary>
    public partial class CampaignSite
    {
        /// <summary>A word about the elite nearby, the first time there's one of its kind: an ID and the words. Null: nothing new.</summary>
        public (string id, string text)? EliteHint { get; private set; }

        void InitElites()
        {
            var c = cfg.elites;
            if (c == null || run.Sim.Territory == null) return;
            run.Sim.Shots ??= new HostileShots(run.Horde);
            var elites = new EliteSim(c, run.Horde, run.Sim.Territory, run.Sim.Shots, run.Bullets, run.Config.families);
            run.Sim.Elites = elites;
            EliteView.Build(elites, c, run, mats, transform);
            elites.Sounded += (set, at, pitch) => PlaySound?.Invoke(set, at, pitch);
            elites.Died += e =>
            {
                string name = e.kind == EliteKind.Catcher ? c.catcherName : c.bracerName;
                session.LearnFromElite(e.family, c.research);
                session.Award("elite/" + e.kind.ToString().ToLowerInvariant(), c.firstXp, name);
            };
        }

        void LookForElites(Vector3 feet)
        {
            EliteHint = null;
            if (run.Sim.Elites is not { } elites) return;
            foreach (var e in elites.All)
                if (e.doing != EliteSim.Doing.Nothing && (e.at - feet).sqrMagnitude < 24f * 24f)
                {
                    EliteHint = e.kind == EliteKind.Catcher ? ("elite/catcher", cfg.elites.catcherHint) : ("elite/bracer", cfg.elites.bracerHint);
                    return;
                }
        }
    }
}
