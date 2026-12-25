using System.Collections;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The wardens outside the Basin, what leads up to them, and what's different once they're dead.</summary>
    public partial class CampaignSite
    {
        const int KingKey = 4, ShepherdKey = 5;
        const string MillFlag = "mill", HornsFlag = "horns_shut";
        /// <summary>What the mill's been told to do: walk its rounds, or stay at the court.</summary>
        const int MillWalks = 1, MillStays = 2;

        KingSim king;
        KingView kingView;
        ShepherdSim shepherd;
        Vector3? wheelhouse;

        void InitOuter()
        {
            run.Sim.Shots ??= new HostileShots(run.Horde);
            InitKing();
            InitShepherd();
            if (Regions is { } sim) sim.ShotHeard += at => shepherd?.Hear(at);
        }

        // ---------- the King ----------

        BeamRoad Beam => run.Sim.Roads.Find(r => r is BeamRoad) as BeamRoad;

        void InitKing()
        {
            var k = cfg.king;
            if (k == null || k.family == null || run.Map == null || Regions == null) return;
            int family = run.Config.families.IndexOf(k.family);
            if (family < 0) return;
            if (session.WardenBeaten(k.id))
            {
                // Built again, there's no wreck: it's stood back up. Friends who saw him fall need telling.
                if (!session.Visiting && session.GetFlag(SaltRegion, MillFlag) == 0) session.SetFlag(SaltRegion, MillFlag, MillStays);
                if (!session.Visiting) session.TakeKeepsake(k.keepsake);   // if the game stopped before he'd paid
                StandMill(session.GetFlag(SaltRegion, MillFlag, MillStays) == MillWalks);
                return;
            }
            king = new KingSim(k, run.Horde, run.Sim.Shots, family, called: Beam is { Done: true });
            run.Sim.AddBoss(KingKey, king);
            Regions.Moving.Add(king.Shades);
            if (Beam is { Done: false } beam) beam.WasDone += king.Call;
            king.Woke += () => Announced?.Invoke(k.displayName, k.line);
            king.GaveUp += () => Announced?.Invoke(k.displayName, k.gaveUp);
            king.Pulled += () => { if (Flat(king.Position - king.Court) > k.roam * 1.6f) Announced?.Invoke(k.comingTitle, k.comingLine); };
            king.Toppled += () => Announced?.Invoke(k.driverTitle, k.driverLine);
            king.Sounded += (set, at) => PlaySound?.Invoke(set, at, 1f);
            var his = king;
            kingView = KingView.Build(king, run, mats, transform, () =>
            {
                session.BeatWarden(k.id, k.displayName, CampaignSession.SpeciesOf(k.family), k.research);
                Announced?.Invoke(k.deadTitle, his.Escaped ? k.escapedLine : k.deadLine);
                LightSockets();
                wheelhouse = his.Segments[0].at;
                Regions.Moving.Remove(his.Shades);
                foreach (var s in his.Segments) Regions.Shade.Add((s.at, k.gap));
                run.Flask?.Fill();
                StartCoroutine(GiveTool(k.keepsake, k.giftTitle, k.giftLine));
            });
            kingView.StampHeard += at => PlaySound?.Invoke(k.stamp, at, 1f);
        }

        const string SaltRegion = "salt", RootRegion = "hollowroot";

        // Nobody's in it now: it does as it's told.
        void StandMill(bool walking)
        {
            var k = cfg.king;
            if (kingView != null) Destroy(kingView.gameObject);
            if (king != null) Regions.Moving.Remove(king.Shades);
            king = new KingSim(k, run.Horde, run.Sim.Shots, run.Config.families.IndexOf(k.family), called: true, tame: true);
            run.Sim.AddBoss(KingKey, king);
            Regions.Moving.Add(king.Shades);
            kingView = KingView.Build(king, run, mats, transform, null);
            kingView.StampHeard += at => PlaySound?.Invoke(k.stamp, at, 1f);
            wheelhouse = null;
            if (walking) king.Send(true);
        }

        // A friend whose mill it is has told it something. It's got nobody in it any more, here either.
        void HearMill(bool walking)
        {
            if (king == null || king.Tame && !king.Fallen || !session.WardenBeaten(cfg.king.id)) return;
            StandMill(walking);
        }

        // True when the King's brake or the mill's wheelhouse has the prompt.
        bool UseKing(Vector3 feet)
        {
            if (king == null) return false;
            var k = cfg.king;
            if (!king.Tame && king.CanPull(feet))
            {
                Prompt = k.pullPrompt;
                if (input.InteractPressed) king.Pull();
                return true;
            }
            if (session.Visiting || !session.WardenBeaten(k.id)) return false;
            // Where he fell at first, and after that under his middle, wherever that's got to.
            if (wheelhouse is { } wreck ? !Near(new Vector3(feet.x, wreck.y, feet.z), wreck, k.wheelReach + 1f) : !king.Tame || Flat(king.Brake - feet) > k.wheelReach) return false;
            bool walks = wheelhouse == null && !king.Called;
            Prompt = walks ? k.anchorPrompt : k.freePrompt;
            if (!input.InteractPressed) return true;
            session.SetFlag(SaltRegion, MillFlag, walks ? MillStays : MillWalks);
            session.Save();
            PlaySound?.Invoke(k.pull, feet + Vector3.up * 2f, 1f);
            if (wheelhouse != null) StandMill(walking: true);
            else king.Send(!walks);
            Announced?.Invoke(walks ? k.anchorTitle : k.freeTitle, walks ? k.anchorLine : k.freeLine);
            return true;
        }

        // ---------- the Shepherd ----------

        HornsRoad HornsHere => run.Sim.Roads.Find(r => r is HornsRoad) as HornsRoad;

        void InitShepherd()
        {
            var s = cfg.shepherd;
            if (s == null || s.family == null || run.Map == null || Regions == null) return;
            int family = run.Config.families.IndexOf(s.family);
            if (family < 0) return;
            shepherd = new ShepherdSim(s, run.Horde, run.Sim.Shots, run.Sim.Strikes, family);
            if (session.WardenBeaten(s.id))
            {
                if (!session.Visiting) session.TakeKeepsake(s.keepsake);
                ShepherdView.LeaveMounds(s, mats, transform, shepherd.Mounds);
                shepherd.Leave();
                foreach (var p in shepherd.Puppets) run.Horde.Release(p.id);
                shepherd = null;
                return;
            }
            run.Sim.AddBoss(ShepherdKey, shepherd);
            LendHorns();
            shepherd.Woke += () => { LendHorns(); Announced?.Invoke(s.displayName, s.line); };
            shepherd.Wilded += () => Announced?.Invoke(s.displayName, s.wildLine);
            shepherd.GaveUp += () => { LendHorns(); Announced?.Invoke(s.displayName, s.gaveUp); };
            shepherd.Sounded += (set, at) => PlaySound?.Invoke(set, at, 1f);
            ShepherdView.Build(shepherd, run, mats, transform, () =>
            {
                session.BeatWarden(s.id, s.displayName, CampaignSession.SpeciesOf(s.family), s.research);
                Announced?.Invoke(s.deadTitle, s.deadLine);
                LightSockets();
                run.Flask?.Fill();
                StartCoroutine(GiveTool(s.keepsake, s.giftTitle, s.giftLine));
            });
        }

        // Whichever horns are open are hers. With nobody having touched them, that's the lot.
        void LendHorns()
        {
            if (shepherd == null || HornsHere is not { } horns) return;
            int gifts = 0;
            for (int i = 0; i < horns.Horns.Count; i++) if (horns.Open(i)) gifts |= 1 << i;
            shepherd.Lend(gifts);
        }

        IEnumerator GiveTool(string keepsake, string title, string line)
        {
            if (!session.TakeKeepsake(keepsake)) yield break;
            FindTools();
            if (tools.Find(t => t.keepsake == keepsake) is { } won) inHand = won;   // it's the one they're about to be told to try
            yield return new WaitForSeconds(6f);
            Announced?.Invoke(title, line);
        }

        // ---------- on the way to them ----------

        void BindOuterRoad(RoadSim sim, RoadDef sight)
        {
            var roads = cfg.roads;
            switch (sim)
            {
                case CaravanRoad caravans:
                    caravans.Popped += c => { if (Flat(c.at - run.Player.transform.position) < 25f) Announced?.Invoke(roads.caravanFakeTitle, roads.caravanFakeLine); };
                    break;
                case BeamRoad beam:
                    foreach (var spot in sight.spots) if (spot.kind != 3) { var at = OnGround(new Vector3(spot.at.x, 0f, spot.at.y)); Block(at, 0.5f, 0.5f, at.y + 1f); }
                    break;
                case SongRoad song:
                    song.Snapped += x => { if (Flat(x.at - run.Player.transform.position) < 25f) Announced?.Invoke(roads.songWrongTitle, roads.songWrongLine); };
                    break;
                case HornsRoad horns:
                    horns.Mask = session.GetFlag("road", HornsFlag);
                    horns.Turned += h =>
                    {
                        if (!session.Visiting) { session.SetFlag("road", HornsFlag, horns.Mask); session.Save(); }
                        LendHorns();
                    };
                    break;
            }
        }

        // True when something in a region's story has the prompt.
        bool UseStory(Vector3 feet)
        {
            var roads = cfg.roads;
            if (roads == null) return false;
            foreach (var r in run.Sim.Roads)
            {
                if (!r.Active) continue;
                switch (r)
                {
                    case CaravanRoad caravans when caravans.Near(feet) is { } c:
                        Prompt = roads.caravanPrompt;
                        if (input.InteractPressed) caravans.Hail(c);
                        return true;
                    case BeamRoad beam when beam.Near(feet) is { } m:
                        Prompt = roads.beamPrompt;
                        if (input.InteractPressed) beam.Turn(m);
                        return true;
                    case SongRoad song when song.Near(feet) is { } x:
                        Prompt = roads.songPick;
                        if (input.InteractPressed) song.Pick(x);
                        return true;
                    case SongRoad { Done: false } song when Near(new Vector3(feet.x, song.Bird.y, feet.z), song.Bird, roads.songReach):
                        Prompt = roads.songCall;
                        if (input.InteractPressed) song.Again();
                        return true;
                    case EscortRoad { Done: false } e when e.Now is EscortRoad.Mood.Scared or EscortRoad.Mood.Alone && Flat(e.Beetle - feet) < 9f:
                        Prompt = e.Now == EscortRoad.Mood.Scared ? roads.escortWaits : roads.escortAlone;
                        PromptBlocked = true;
                        return true;
                    case HornsRoad horns when horns.Near(feet) is { } h:
                    {
                        int i = horns.Horns.IndexOf(h);
                        string what = i < roads.hornNames.Count ? roads.hornNames[i].ToLowerInvariant() : "";
                        PromptBlocked = !horns.Can(h);
                        Prompt = horns.Locked ? roads.hornBusy : PromptBlocked ? roads.hornLast : string.Format(h.shut ? roads.hornOpen : roads.hornShut, what);
                        if (!PromptBlocked && input.InteractPressed) horns.Turn(h);
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
