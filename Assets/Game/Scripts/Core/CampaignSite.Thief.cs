using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The Pack Thief under the plaza: his bait, what he takes off Pip, and getting it back.</summary>
    public partial class CampaignSite
    {
        const string Swig = "flask";
        PackThiefSim thief;
        PackThiefView thiefView;
        string taking, holding;   // a graft's id or Swig: about to go, and gone

        static Vector3? ThiefAt(CampaignConfig cfg, MapInstance map) =>
            cfg.thief != null && map != null && map.TryMarker(cfg.thief.marker, out var at) ? at + cfg.thief.offset : null;

        bool ThiefMet => session.HasReceipt("once/met/" + cfg.thief.id);

        void InitThief()
        {
            if (ThiefAt(cfg, run.Map) is not { } at || cfg.thief.family == null) return;
            var t = cfg.thief;
            if (session.HuntDone(t.id))
            {
                PackThiefView.LeavePack(t, mats, transform, OnGround(at), OnGround);
                return;
            }
            int family = run.Config.families.IndexOf(t.family);
            if (family < 0) return;
            run.Sim.Shots ??= new HostileShots(run.Horde);
            thief = new PackThiefSim(t, run.Horde, run.Sim.Shots, run.Sim.Strikes, family, at)
            {
                Take = PickSomething,
                Slipped = () => run.Sim.PlayerEvading != null && run.Sim.PlayerEvading(),
            };
            run.Sim.Thief = thief;
            thief.Woke += () =>
            {
                session.Once("met/" + t.id);
                Announced?.Invoke(t.displayName, t.line);
            };
            thief.GaveUp += () => Announced?.Invoke(t.displayName, "He's gone back under, and the pack is back where it was");
            thiefView = PackThiefView.Build(thief, run, mats, transform, () =>
            {
                session.FinishHunt(t.id, t.displayName, CampaignSession.SpeciesOf(t.family), t.research, t.xp, t.frame, t.keepsake);
                Announced?.Invoke(t.deadTitle, t.deadLine);
            });
        }

        // One of the parts on the gun, or failing that a swig from the flask. Only chosen here: the fight's in the
        // middle of its step, and taking a part off changes half of what's in it.
        string PickSomething()
        {
            var parts = new List<GraftConfig>();
            foreach (var f in session.Character.build.fitted)
                if (cfg.Graft(f.graftId) is { } g && g.mutation != null) parts.Add(g);
            if (parts.Count > 0)
            {
                var g = parts[Random.Range(0, parts.Count)];
                taking = g.id;
                return "your " + g.displayName;
            }
            if (run.Flask is not { Left: > 0 }) return null;
            taking = Swig;
            return "a swig of your flask";
        }

        // Does what the fight decided. True while the prompt's his.
        bool LookInPack(Vector3 feet)
        {
            if (thief == null) return false;
            if (taking != null) TakeIt();
            if (thief.Move != ThiefMove.Waiting || step != OpeningStep.Joined || run.Horde.Peaceful || !Near(feet, thief.Bait, cfg.thief.baitReach)) return false;
            Prompt = cfg.thief.prompt;
            if (input.InteractPressed) thief.Reach();
            return true;
        }

        void TakeIt()
        {
            if (holding != null) GiveBack();   // the last one's still on its way back
            holding = taking;
            taking = null;
            Transform copy = null;
            string what = "a swig of your flask";
            if (holding == Swig) run.Flask.Lose();
            else
            {
                var g = cfg.Graft(holding);
                what = "your " + g.displayName;
                copy = run.Gun.CopyParts(run.Mutations.IndexOf(g.mutation), transform);
                var without = session.Character.build.Clone();
                without.fitted.RemoveAll(f => f.graftId == holding);
                run.ApplyBuild(without, cfg);
                run.Gun.Startle();
            }
            thiefView.Hold(copy, GiveBack);
            Announced?.Invoke($"He's got {what}", "Hurt him and he'll cough it up");
        }

        /// <summary>The part he's got, by its graft's id. Null: none of them.</summary>
        public string Stolen => holding == Swig ? null : holding;

        void GiveBack()
        {
            if (holding == Swig) run.Flask.Regain();
            else if (holding != null)
            {
                run.ApplyBuild(session.Character.build, cfg);
                run.Gun.Gulp(1.35f, 0.5f, true);
            }
            holding = null;
        }
    }
}
