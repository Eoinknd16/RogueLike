using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Fear: the more of them somebody's wearing, the more of them come at once, the more live in each den, and past a
    /// point they come looking. It goes by what's fitted and never by what's been killed, so taking parts off calms it.
    /// </summary>
    public partial class CampaignSite
    {
        int fear = -1, fearBuild = -1, leader = -1, leaderGeneration;
        string leaderSpecies;
        float partyIn;

        /// <summary>How frightened they are, out of how much they could be.</summary>
        public (int now, int most) Fear => (Mathf.Max(0, fear), cfg.threat != null ? Mathf.Max(0, cfg.threat.fears.Count - 1) : 0);
        public ThreatConfig.Fear FearNow => cfg.threat != null && fear >= 0 && fear < cfg.threat.fears.Count ? cfg.threat.fears[fear] : null;
        /// <summary>What it would be wearing this.</summary>
        public int FearOf(BuildRecord build) => cfg.threat != null ? cfg.threat.FearOf(Surgery.Worn(build, cfg)) : 0;

        // Before the dens are filled, so a rebuilt world's as frightened as the one before it was.
        void InitFear()
        {
            Dread(quiet: true);
            run.Horde.Killed += OnLeaderDied;
            run.Horde.ElderCalled += OnElderCalled;
        }

        void OnElderCalled(int id, int came)
        {
            // Not somebody else's, on the other side of the map.
            if (came <= 0 || run.Horde.Territory == null || Flat(run.Horde.Position[id] - run.Player.transform.position) > run.Horde.Territory.elderBarRange) return;
            var species = run.Horde.FamilyConfig(run.Horde.Family[id]);
            Announced?.Invoke(string.Format(cfg.threat.elderCallTitle, ElderName(species)), string.Format(came == 1 ? cfg.threat.elderCallOne : cfg.threat.elderCallLine, ElderName(species), came));
            PlaySound?.Invoke(cfg.threat.partyHorn, run.Horde.Position[id], 1f);
        }

        void Dread(bool quiet)
        {
            var t = cfg.threat;
            if (t == null || t.fears.Count == 0) return;
            fearBuild = session.Character.buildRevision;
            int was = fear;
            fear = session.Character.opening != OpeningStep.Joined ? 0 : FearOf(session.Character.build);
            var now = t.fears[fear];
            run.Horde.MostAtOnce = now.atOnce;
            run.Horde.Wary = Mathf.Max(0.1f, now.tougher);
            if (run.Sim.Territory is { } dens) dens.Packs = now.packs;
            if (fear == was) return;
            partyIn = now.every * 0.5f;
            if (quiet) return;
            if (fear > was) Announced?.Invoke(now.title, now.line);
            else Announced?.Invoke(t.calmTitle, t.calmLine);
        }

        void TickFear(Vector3 feet, float dt)
        {
            if (cfg.threat == null || cfg.threat.fears.Count == 0) return;
            if (fearBuild != session.Character.buildRevision && GameMenu.Current == GameMenu.Screen.Playing) Dread(quiet: false);
            if (FearNow is not { party: > 0 } now || session.Visiting || InOpening) return;
            if (leader >= 0 && run.Horde.IsAlive(leader) && run.Horde.Generation[leader] == leaderGeneration && run.Horde.Awake[leader]) return;   // the last lot are still about
            partyIn -= dt;
            if (partyIn > 0f || !FairToHunt(feet)) return;
            partyIn = SendParty(feet, now) ? now.every : 5f;
        }

        // Nobody's hunted at the camp, at a table, indoors, or with their hands full.
        bool FairToHunt(Vector3 feet)
        {
            var t = cfg.threat;
            if (!cfg.mapArea.Contains(new Vector2(feet.x, feet.z)) || session.Sky == null && ground == null) return false;
            if (run.Sim.BossFight != null || toad is { Joined: true } || brassback is { Joined: true } || thief is { Joined: true } || run.Sim.Husk is { Fighting: true }) return false;
            if (hasCamp && Flat(campAt - feet) < t.partyQuiet) return false;
            foreach (var (at, _, _) in tables) if (Flat(at - feet) < t.partyQuiet * 0.6f) return false;
            int awake = 0;
            for (int k = 0; k < run.Horde.Count; k++)
            {
                int id = run.Horde.Live[k];
                if (run.Horde.Awake[id] && run.Horde.Hostile(id) && Flat(run.Horde.Position[id] - feet) < 40f && ++awake >= t.partyCrowd) return false;
            }
            return true;
        }

        static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

        // Relatives of something they're wearing, led by a big one.
        bool SendParty(Vector3 feet, ThreatConfig.Fear now)
        {
            var t = cfg.threat;
            var from = new List<GraftConfig>();
            foreach (var f in session.Character.build.fitted)
                if (cfg.Graft(f.graftId) is { species: not null } g) for (int i = 0; i < f.rank; i++) from.Add(g);
            if (from.Count == 0) return false;
            var species = from[Random.Range(0, from.Count)].species;
            int family = run.Config.families.IndexOf(species);
            if (family < 0) return false;
            Vector3 at = default;
            bool found = false;
            var cam = Camera.main;
            for (int i = 0; i < 24 && !found; i++)
            {
                float a = Random.value * Mathf.PI * 2f, far = Random.Range(t.partyFrom.x, t.partyFrom.y);
                at = feet + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * far;
                if (ground != null && !ground.Walkable(at)) continue;
                at = OnGround(at);
                if (cam != null && cam.WorldToViewportPoint(at + Vector3.up) is { z: > 0f, x: > -0.05f and < 1.05f, y: > -0.05f and < 1.05f }) continue;
                found = true;
            }
            if (!found) return false;
            for (int i = 0; i < now.party; i++)
            {
                Vector3 beside = at + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (0.9f * Mathf.Sqrt(i));
                int id = run.Horde.SpawnResident(family, beside, at, 8f, i == 0 ? t.leaderHealth : 1f);
                if (id < 0) break;
                if (i == 0)
                {
                    run.Horde.Grow(id, t.leaderScale);
                    (leader, leaderGeneration, leaderSpecies) = (id, run.Horde.Generation[id], CampaignSession.SpeciesOf(species));
                }
                run.Horde.Rouse(id);
            }
            Announced?.Invoke(t.partyTitle, string.Format(t.partyLine, $"{now.party} {Many(species.displayName)}"));
            PlaySound?.Invoke(t.partyHorn, feet + (at - feet).normalized * 14f, 1f);
            return true;
        }

        /// <summary>More than one of a species, in the middle of a sentence.</summary>
        public static string Many(string name)
        {
            name = name.ToLowerInvariant();
            return name.EndsWith("fish") ? name : name + "s";
        }

        void OnLeaderDied(int family, Vector3 at, bool byPlayer)
        {
            var dead = run.Horde.LastDeath;
            if (leader < 0 || dead.id != leader || dead.generation != leaderGeneration) return;
            leader = -1;
            if (!byPlayer) return;
            session.Teach(leaderSpecies, cfg.threat.partyPays);
            run.Flask?.Regain();
            Announced?.Invoke(cfg.threat.leaderTitle, $"+{cfg.threat.partyPays} {run.Config.families[family].displayName} research, and a drink for your flask");
        }
    }
}
