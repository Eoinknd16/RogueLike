using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Boss nights in Last Camp: the Mother Toad, or the Brassback, come for the camp. Everybody's machine knows what
    /// night it is, so each puts the same one in the same place, and the fight's shared the way it is in the campaign.
    /// </summary>
    public sealed partial class PartySite
    {
        int bossNight = -1;
        Fight boss;
        GameObject bossView;
        ScriptableObject bossMade;   // a copy of the campaign's, with numbers for here
        bool bossDown;
        float lingers;

        /// <summary>The boss, while it's alive. Null: there isn't one.</summary>
        public Fight Boss => boss is { Alive: true } ? boss : null;
        /// <summary>The number its fight goes by, on every machine.</summary>
        public int BossKey { get; private set; }

        void Bosses()
        {
            bool on = Sim.Game == PartyGame.LastCamp && Sim.Phase == PartyPhase.Playing && Sim.BossOn(Sim.Night);
            if (on && bossNight != Sim.Night) { EndBoss(); BringBoss(); }
            // A guest may hear it's dawn a moment before they hear the boss is dead. It's worth waiting to see that.
            else if (!on && bossNight >= 0 && (hosting || Sim.Phase != PartyPhase.Rest || bossDown || (lingers += Time.deltaTime) > 1f)) EndBoss();
            // The fight says when it's dead, once the others have been told. Not the body, which goes a moment before.
            if (hosting && herd != null) herd.Boss = on && boss != null ? !bossDown : null;
        }

        void BringBoss()
        {
            bossNight = Sim.Night;
            (bossDown, lingers) = (false, 0f);
            var c = run.Config.campaign;
            // Not on top of the fire, and the same place for everybody.
            Vector3 at = middle + Quaternion.Euler(0f, Sim.Night * 73f, 0f) * Vector3.forward * cfg.bossFrom;
            if (ground != null && ground.TryNearestWalkable(at, 14, out var near)) at = near;
            if (ground != null) at.y = ground.Height(at);
            float again = 1f + cfg.bossAgain * Mathf.Max(0, (Sim.Night / Mathf.Max(1, cfg.bossEvery) - 1) / 2);
            if (Sim.ToadOn(Sim.Night) && c.toad != null)
            {
                var t = Instantiate(c.toad);
                bossMade = t;
                t.health *= cfg.bossHealth * again;
                (t.wakeRange, t.leaveRange, t.forgetSeconds, t.roam) = (200f, 200f, 999f, 24f);
                (t.eggs, t.eggRing, t.bellRing, t.rafts) = (6, 13f, 15f, 0);
                var toad = new ToadSim(t, run.Horde, run.Sim.Strikes, run.Config.families.IndexOf(t.family), at);
                toad.Sounded += PlayBoss;
                toad.Woke += () => Headline?.Invoke(t.displayName, t.line, Blood);
                toad.Died += () => bossDown = true;
                run.Sim.Toad = toad;
                (boss, BossKey) = (toad, 1);
                bossView = ToadView.Build(toad, run, mats, transform, () => { }).gameObject;
            }
            else if (c.brassback != null)
            {
                var b = Instantiate(c.brassback);
                bossMade = b;
                b.health *= cfg.bossHealth * again;
                (b.wakeRange, b.leaveRange, b.forgetSeconds, b.roam) = (200f, 200f, 999f, 24f);
                run.Sim.Shots ??= new HostileShots(run.Horde);
                var brass = new BrassbackSim(b, run.Horde, run.Sim.Shots, run.Config.families.IndexOf(b.family), at);
                brass.Sounded += PlayBoss;
                brass.Woke += () => Headline?.Invoke(b.displayName, b.line, Blood);
                brass.Died += () => bossDown = true;
                run.Sim.Brassback = brass;
                (boss, BossKey) = (brass, 2);
                bossView = BrassbackView.Build(brass, run, mats, transform, () => { }).gameObject;
            }
        }

        void PlayBoss(SoundSet set, Vector3 at) { if (sound != null) sound.Play(set, at); }

        void EndBoss()
        {
            bossNight = -1;
            if (boss == null) return;
            boss.Leave();
            if (BossKey == 1) run.Sim.Toad = null; else run.Sim.Brassback = null;
            boss = null;
            // If it's dead, what's left of it finishes falling to bits first.
            if (bossView != null) Destroy(bossView, bossDown ? 4f : 0f);
            if (bossMade != null) Destroy(bossMade, bossDown ? 4.5f : 0f);
            (bossView, bossMade) = (null, null);
        }
    }
}
