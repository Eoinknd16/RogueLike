using System.Collections.Generic;
using Roguelike.Net;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Party games on the HUD: the score, where Pip is, who did what to whom, the choice between nights, and how it ended.</summary>
    public partial class Hud
    {
        PartySite party;
        GUIStyle partyTitle, partyLine, partyBig, partyRight, partyWrap;
        readonly List<PartySeat> ranked = new();
        PartyPhase phaseWas;
        float wentAt = -10f, overAt;

        void InitParty(PartySite site)
        {
            party = site;
            if (party == null) return;
            party.Headline += (text, sub, colour) => (bannerText, bannerSub, bannerColor, bannerUntil) = (text, sub, colour, Time.time + BannerSeconds);
        }

        PartySim Rules => party.Sim;

        void MakePartyLook()
        {
            if (partyTitle != null) return;
            friendStyle ??= new GUIStyle(markerStyle) { alignment = TextAnchor.MiddleCenter };
            partyTitle = new GUIStyle(big) { fontSize = 58 };
            partyBig = new GUIStyle(big) { fontSize = 170 };
            partyLine = new GUIStyle(row) { alignment = TextAnchor.MiddleCenter, fontSize = 25 };
            partyRight = new GUIStyle(row) { alignment = TextAnchor.MiddleRight };
            partyWrap = new GUIStyle(row) { alignment = TextAnchor.UpperCenter, wordWrap = true, fontSize = 22 };
        }

        string PartyName(int slot) => slot == party.Me ? "You" : party.NameOf(slot);

        static string PartyClock(float seconds)
        {
            int t = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{t / 60}:{t % 60:00}";
        }

        void Rank()
        {
            ranked.Clear();
            ranked.AddRange(Rules.Seats);
            float Of(PartySeat s) => Rules.Game switch { PartyGame.HotPip => s.held, PartyGame.OrganGrinder => s.Parts + s.kills * 0.01f, _ => s.fed + s.kills };
            ranked.Sort((a, b) => Of(b) != Of(a) ? Of(b).CompareTo(Of(a)) : a.slot.CompareTo(b.slot));
        }

        // Down the left, whoever's winning first.
        void DrawScores(ref float y)
        {
            MakePartyLook();
            var cfg = party.Config;
            Rank();
            Kicker(ref y, Rules.Game switch { PartyGame.HotPip => $"Hold Pip for {Rules.HoldToWin:0} s", PartyGame.OrganGrinder => $"Wear {cfg.monsterParts} parts, then survive", _ => Rules.Night > 0 ? $"Night {Rules.Night}" : "Last Camp" });
            foreach (var s in ranked)
            {
                var colour = party.ColourOf(s.slot);
                float a = s.alive ? 1f : 0.45f;
                Diamond(52f, y + 15f, 18f, Faded(colour, a));
                Write(new Rect(72f, y, 170f, 30f), PartyName(s.slot), row, Faded(s.slot == party.Me ? look.gold : look.cream, a));
                var bar = new Rect(236f, y + 9f, 150f, 13f);
                switch (Rules.Game)
                {
                    case PartyGame.HotPip:
                        bool has = Rules.Holder == s.slot;
                        Bar(bar, s.held / Rules.HoldToWin, has ? Color.Lerp(colour, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.time * 9f)) : colour, a);
                        Write(new Rect(400f, y, 90f, 30f), has ? $"{s.held:0}  Pip!" : $"{s.held:0}", row, Faded(has ? look.gold : look.cream, a));
                        break;
                    case PartyGame.OrganGrinder:
                        Pips(240f, y + 15f, Mathf.Min(s.Parts, cfg.monsterParts), cfg.monsterParts);
                        if (s.monster > 0f && s.alive) Write(new Rect(385f, y, 110f, 30f), $"{Mathf.CeilToInt(s.monster)} s!", row, new Color(1f, 0.45f, 0.35f));
                        else if (s.slot == party.Me) Write(new Rect(385f, y, 130f, 30f), $"kills {s.toward} / {Rules.Needs(s)}", small, Faded(look.cream, 0.75f * a));
                        else Write(new Rect(385f, y, 110f, 30f), s.kills > 0 ? $"{s.kills} killed" : "", small, Faded(look.cream, 0.6f * a));
                        break;
                    default:
                        Write(new Rect(236f, y, 250f, 30f), $"{s.fed} killed    {s.Parts} parts", small, Faded(look.cream, 0.75f * a));
                        break;
                }
                y += 32f;
            }
        }

        void DrawParty(float w)
        {
            MakePartyLook();
            var phase = Rules.Phase;
            if (phase != phaseWas)
            {
                if (phase == PartyPhase.Playing && phaseWas == PartyPhase.Ready) wentAt = Time.time;
                if (phase == PartyPhase.Over) overAt = Time.time;
                phaseWas = phase;
            }
            var cam = Camera.main;
            if (cam != null && Event.current.type == EventType.Repaint) DrawPeople(cam, w);
            if (Coop.Current != null) DrawDown(w, Coop.Current);
            DrawFeed(w);
            switch (phase)
            {
                case PartyPhase.Lobby: DrawLobby(w); break;
                case PartyPhase.Picking: DrawPicking(w); break;
                case PartyPhase.Ready:
                    WriteOutlined(new Rect(0f, ReferenceHeight * 0.3f, w, 200f), Mathf.CeilToInt(Rules.Left).ToString(), partyBig, look.gold);
                    if (Rules.T is { } twist)
                    {
                        WriteOutlined(new Rect(0f, ReferenceHeight * 0.3f - 60f, w, 60f), twist.title, partyTitle, look.gold);
                        WriteOutlined(new Rect(0f, ReferenceHeight * 0.3f + 190f, w, 40f), twist.line, partyLine, look.cream);
                    }
                    else WriteOutlined(new Rect(0f, ReferenceHeight * 0.3f + 190f, w, 40f), party.Config.About(Rules.Game).pitch, partyLine, look.cream);
                    break;
                case PartyPhase.Over: DrawOver(w); break;
                case PartyPhase.Rest: DrawCards(w); break;
            }
            float since = Time.time - wentAt;
            if (since < 0.9f) WriteOutlined(new Rect(0f, ReferenceHeight * 0.3f, w, 200f), "Go!", partyBig, Faded(look.gold, 1f - since / 0.9f));
            if (phase is PartyPhase.Playing or PartyPhase.Rest) DrawClock(w);

            var me = party.Seat;
            if (me != null && !me.alive && phase != PartyPhase.Over)
            {
                string back = Rules.Game == PartyGame.LastCamp ? "You're back at dawn, if they last that long" : $"Back in {Mathf.CeilToInt(me.backIn)}";
                WriteOutlined(new Rect(0f, ReferenceHeight * 0.62f, w, 60f), back, bossName, look.cream);
            }
            DrawPartyPrompt(w);
        }

        void DrawClock(float w)
        {
            string text = Rules.Game == PartyGame.LastCamp
                ? Rules.Phase == PartyPhase.Rest ? $"Night {Rules.Night + 1} in {Mathf.CeilToInt(Rules.Left)}" : $"Night {Rules.Night}      {Rules.ToKill} left"
                : PartyClock(Rules.Left);
            var c = Rules.LastBit ? Color.Lerp(look.gold, new Color(1f, 0.35f, 0.25f), 0.5f + 0.5f * Mathf.Sin(Time.time * 6f)) : look.cream;
            // Under anything big's name and health.
            float top = Time.frameCount - bossBarAt <= 1 ? 150f : 24f;
            var box = new Rect(w * 0.5f - 150f, top, 300f, 50f);
            Pointed(box, Faded(look.panelBottom, 0.72f));
            Write(box, text, bossName, c);
            top += 54f;
            // What's different, and whatever's about to happen because of it.
            string say = Rules.Phase == PartyPhase.Rest ? null : Rules.BossOn(Rules.Night) ? party.Config.bossNightTitle : Rules.T?.title;
            bool soon = false;
            if (party.Outside) (say, soon) = ("Get back inside the lamps!", true);
            else if (Rules.SwapIn < 5f) (say, soon) = ($"Swapping parts in {Mathf.CeilToInt(Rules.SwapIn)}", true);
            else if (Rules.GunsIn < 4f) (say, soon) = ($"New guns in {Mathf.CeilToInt(Rules.GunsIn)}", true);
            else if (Rules.SpotLit) say = Rules.InSpot ? $"In the light: x{party.Config.spotTimes:0.#}" : say;
            if (!string.IsNullOrEmpty(say))
            {
                WriteOutlined(new Rect(w * 0.5f - 300f, top, 600f, 28f), say, partyLine, soon ? Color.Lerp(new Color(1f, 0.45f, 0.35f), look.cream, 0.5f + 0.5f * Mathf.Sin(Time.time * 9f)) : Faded(look.gold, 0.95f));
                top += 32f;
            }
            if (Rules.Game != PartyGame.HotPip || Rules.Heat <= 0.02f) return;
            // How hot he is, for everybody waiting for whoever has him to give up.
            bool burning = Rules.Heat >= 1f;
            var hot = Color.Lerp(new Color(1f, 0.75f, 0.35f), new Color(1f, 0.2f, 0.1f), Rules.Heat);
            Bar(new Rect(w * 0.5f - 130f, top + 4f, 260f, 12f), Mathf.Min(1f, Rules.Heat), burning ? Color.Lerp(hot, Color.white, 0.4f + 0.4f * Mathf.Sin(Time.time * 14f)) : hot);
            Write(new Rect(w * 0.5f - 150f, top + 18f, 300f, 26f), burning ? "Burning!" : "Pip's getting hot", number, Faded(burning ? hot : look.cream, 0.9f));
        }

        // Names over heads, and the one everybody wants, wherever they are.
        void DrawPeople(Camera cam, float w)
        {
            var ground = run.Horde.Ground;
            Vector3 me = player.transform.position;
            if (Coop.Current != null)
                foreach (var f in Coop.Current.Friends)
                {
                    if (f == null || !f.Here) continue;
                    if (Rules.Game == PartyGame.LastCamp) { DrawFriend(cam, w, f, Coop.Current.Config.nameWithin); continue; }
                    var seat = Rules.Seat(f.Who.Slot);
                    if (seat is not { alive: true }) continue;
                    bool prize = Rules.Game == PartyGame.HotPip && Rules.Holder == f.Who.Slot;
                    // In the dark, whoever everybody's after only shows for a moment now and then.
                    if (party.Dark && (prize || seat.monster > 0f) && Mathf.Repeat(Time.time, 5f) > 1.1f && Vector3.Distance(me, f.transform.position) > 10f) continue;
                    if (Rules.Marked == f.Who.Slot) { PartyMark(cam, w, f.Over, $"{f.Who.Look.name}: worth two", look.gold); HealthOver(cam, w, f); continue; }
                    if (prize || seat.monster > 0f)
                    {
                        PartyMark(cam, w, f.Over, prize ? $"{f.Who.Look.name} has Pip" : $"{f.Who.Look.name}, the monster", prize ? look.gold : new Color(1f, 0.35f, 0.25f));
                        HealthOver(cam, w, f);
                        continue;
                    }
                    // Only somebody you could see anyway.
                    if (Vector3.Distance(me, f.transform.position) > (party.Dark ? 10f : 38f) || ground != null && !ground.LineClear(cam.transform.position, f.Over)) continue;
                    Vector3 v = cam.WorldToViewportPoint(f.Over);
                    if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) continue;
                    WriteOutlined(new Rect(v.x * w - 200f, (1f - v.y) * ReferenceHeight - 40f, 400f, 32f), f.Who.Look.name, friendStyle, f.Colour);
                    HealthOver(cam, w, f);
                }
            if (Rules.Game == PartyGame.HotPip && Rules.Holder < 0 && Rules.Phase != PartyPhase.Over)
                PartyMark(cam, w, Rules.PipAt + Vector3.up * 1.7f, "Pip", new Color(1f, 0.6f, 0.85f));
            if (Rules.Game == PartyGame.HotPip && Rules.Phase == PartyPhase.Playing && (Rules.SpotLeft > 0f || Rules.SpotLeft < 0f && Rules.SpotLeft > -party.Config.spotWarns) && Vector3.Distance(me, Rules.SpotAt) > party.Config.spotWide)
                PartyMark(cam, w, Rules.SpotAt + Vector3.up * 2.6f, Rules.SpotLit ? $"Warm spot x{party.Config.spotTimes:0.#}" : $"Warm spot in {Mathf.CeilToInt(-Rules.SpotLeft)}", new Color(1f, 0.7f, 0.35f));
            // Something big, for whoever wants a piece of it.
            if (Rules.Game == PartyGame.OrganGrinder)
                for (int k = 0; k < run.Horde.Count; k++)
                {
                    int id = run.Horde.Live[k];
                    if (run.Horde.Elder[id] < 0 || Vector3.Distance(me, run.Horde.Position[id]) < 12f) continue;
                    PartyMark(cam, w, run.Horde.Center(id) + Vector3.up * (run.Horde.Radius(id) + 1f), "Something big", new Color(1f, 0.45f, 0.35f));
                }
        }

        void HealthOver(Camera cam, float w, FriendView f)
        {
            Vector3 v = cam.WorldToViewportPoint(f.Over);
            if (v.z <= 0f || f.Pose.Is(PoseFlags.Dead) || f.Pose.health > 0.995f) return;
            Bar(new Rect(v.x * w - 45f, (1f - v.y) * ReferenceHeight - 6f, 90f, 8f), f.Pose.health, f.Colour);
        }

        void PartyMark(Camera cam, float w, Vector3 goal, string text, Color colour)
        {
            float far = Vector3.Distance(player.transform.position, goal);
            if (far > 8f) text = $"{text}  {Mathf.RoundToInt(far)} m";
            Vector3 v = cam.WorldToViewportPoint(goal);
            if (v.z > 0f && v.x is > 0.03f and < 0.97f && v.y is > 0.04f and < 0.96f)
            {
                float x = v.x * w, y = (1f - v.y) * ReferenceHeight + Mathf.Sin(Time.time * 5f) * 4f;
                WriteOutlined(new Rect(x - 200f, y - 74f, 400f, 32f), text, friendStyle, colour);
                Diamond(x, y - 30f, 26f, look.goldDark);
                Diamond(x, y - 30f, 17f, colour);
            }
            else Beyond(cam, w, goal, text, colour);
        }

        void DrawFeed(float w)
        {
            float y = Rules.Phase == PartyPhase.Lobby ? 340f : 96f;   // under the rules, while they are up
            for (int i = 0; i < party.Feed.Count; i++)
            {
                var (text, at, colour) = party.Feed[i];
                float left = 7f - (Time.time - at);
                if (left <= 0f) continue;
                WriteOutlined(new Rect(w - 640f, y, 600f, 28f), text, partyRight, Faded(Color.Lerp(colour, look.cream, 0.35f), Mathf.Clamp01(left)));
                y += 30f;
            }
        }

        void DrawPartyPrompt(float w)
        {
            if (health.IsDead) return;
            if (party.Prompt != null)
            {
                float y = ReferenceHeight * 0.735f, wide = promptStyle.CalcSize(new GUIContent(party.Prompt)).x + (party.PromptBlocked ? 0f : KeyWide(Buttons.Name(Act.Interact)) + KeyGap), x = Mathf.Max((w - wide) * 0.5f, w * 0.5f - 10f);
                Pointed(new Rect(x - 40f, y - 8f, wide + 80f, 52f), Faded(look.panelBottom, 0.72f));
                if (party.Progress > 0f) Bar(new Rect(x, y + 54f, wide, 11f), party.Progress, look.gold);
                if (!party.PromptBlocked) x = Key(x, y, Buttons.Name(Act.Interact), 1f);
                Write(new Rect(x, y, wide + 20f, 36f), party.Prompt, promptStyle, party.PromptBlocked ? new Color(1f, 0.55f, 0.46f) : look.cream);
            }
            // Nothing in their hands: what they can do about it.
            if (run.Armed || !Rules.Live || Rules.Game != PartyGame.HotPip) return;
            float foot = ReferenceHeight - 78f, cx = w * 0.5f, a = party.DiveReady >= 1f ? 0.9f : 0.45f;
            WriteOutlined(new Rect(cx - 400f, foot, 800f, 34f), $"{Buttons.Name(Act.Fire)} to dive. Hit a player to floor them, or a creature to kick it", partyLine, Faded(look.cream, a));
            Bar(new Rect(cx - 90f, foot + 38f, 180f, 8f), party.DiveReady, look.gold, a);
        }

        // ---------- before, between and after ----------

        void DrawLobby(float w)
        {
            var about = party.Config.About(Rules.Game);
            var door = Coop.Current?.Door;
            string[] lines = Buttons.Fill(about.rules ?? "").Split('\n');
            float tall = 178f + lines.Length * 32f + (door != null ? 46f : 0f), x = w * 0.5f, y = 36f, half = 480f;
            foreach (var line in lines) half = Mathf.Max(half, partyLine.CalcSize(new GUIContent(line.Trim())).x * 0.5f + 40f);
            // Clear of the score.
            x = Mathf.Max(x, 520f + half);
            Fill(new Rect(x - half, y - 8f, half * 2f, tall), Faded(look.panelBottom, 0.8f));
            Fill(new Rect(x - half, y - 8f, half * 2f, 3f), look.gold);
            Fill(new Rect(x - half, y - 11f + tall, half * 2f, 3f), look.gold);
            Write(new Rect(x - 460f, y, 920f, 64f), about.title, partyTitle, look.gold, 3f);
            Write(new Rect(x - 460f, y + 66f, 920f, 34f), about.pitch, partyLine, look.cream);
            y += 104f;
            foreach (var line in lines)
            {
                Write(new Rect(x - half, y, half * 2f, 30f), line.Trim(), partyLine, Faded(look.cream, 0.75f));
                y += 32f;
            }
            if (door != null)
            {
                Write(new Rect(x - 460f, y + 2f, 920f, 40f), door.Code != null ? $"Friends join with   {door.Code}" : "Getting your code...", bossName, look.gold);
                y += 46f;
            }
            int players = Rules.Seats.Count;
            string people = players == 1 ? "1 player" : players + " players";
            string start = party.Hosting ? $"{people}.   {Buttons.Name(Act.Begin)}: start.   {Buttons.Name(Act.Pause)}: add robots or change game" : $"{people}.   Waiting for {party.NameOf(0)} to start";
            Write(new Rect(x - 460f, y + 8f, 920f, 34f), start, partyLine, Faded(look.cream, 0.75f + 0.25f * Mathf.Sin(Time.time * 4f)));
        }

        // Three things that might be different about the next one, and who wants which.
        void DrawPicking(float w)
        {
            const float wide = 400f, tall = 190f, gap = 26f;
            float x = (w - wide * 3f - gap * 2f) * 0.5f, y = ReferenceHeight * 0.36f;
            WriteOutlined(new Rect(0f, y - 128f, w, 70f), "Vote!", partyTitle, look.gold);
            WriteOutlined(new Rect(0f, y - 60f, w, 40f), $"What's different about the next {party.Config.About(Rules.Game).title}?   {Mathf.CeilToInt(Rules.Left)}", partyLine, look.cream);
            for (int i = 0; i < 3; i++, x += wide + gap)
            {
                var twist = Rules.At(Rules.Offered[i]);
                bool mine = party.Seat is { } me && me.vote == i;
                var box = new Rect(x, mine ? y - 12f : y, wide, tall);
                Fill(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), mine ? look.gold : look.goldDark);
                Fill(box, Faded(look.panelBottom, 0.96f));
                string pick = Buttons.Name(Act.First + i);
                Key(box.x + 14f, box.y + 12f, pick, 1f);
                float after = KeyWide(pick) + 24f;
                Write(new Rect(box.x + after, box.y + 12f, wide - after - 16f, 36f), twist?.title ?? party.Config.plainTitle, row, look.gold);
                Write(new Rect(box.x + 16f, box.y + 62f, wide - 32f, 80f), twist?.line ?? party.Config.plainLine, partyWrap, Faded(look.cream, 0.9f));
                float dx = box.x + 28f;
                foreach (var s in Rules.Seats) if (s.vote == i) { Diamond(dx, box.yMax - 24f, 22f, party.ColourOf(s.slot)); dx += 30f; }
            }
            if (party.Hosting) WriteOutlined(new Rect(0f, y + tall + 26f, w, 34f), $"{Buttons.Name(Act.Begin)}: start now", partyLine, Faded(look.cream, 0.75f));
        }

        void DrawCards(float w)
        {
            // What's coming, so there's something to choose for.
            string next = Rules.BossOn(Rules.Night + 1) ? party.Config.bossTomorrow : Rules.At(Rules.Tomorrow) is { } night ? $"Tomorrow: {night.title}.  {night.line}" : $"Tomorrow: night {Rules.Night + 1}";
            WriteOutlined(new Rect(0f, 84f, w, 40f), next, partyLine, look.cream);
            if (party.Seat is not { dealt: true } seat) return;
            const float wide = 350f, tall = 208f, gap = 26f;
            float x = (w - wide * 3f - gap * 2f) * 0.5f, y = ReferenceHeight - tall - 70f;
            var parts = run.Config.campaign;
            for (int i = 0; i < seat.cards.Length; i++, x += wide + gap)
            {
                var c = seat.cards[i];
                bool taken = seat.chose == i;
                float a = seat.chose >= 0 && !taken ? 0.25f : 1f;
                var box = new Rect(x, taken ? y - 14f : y, wide, tall);
                Fill(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), Faded(taken ? look.gold : look.goldDark, a));
                Fill(box, Faded(look.panelBottom, 0.96f * a));
                float after = 60f;
                if (seat.chose < 0)
                {
                    string pick = Buttons.Name(Act.First + i);
                    Key(box.x + 14f, box.y + 12f, pick, a);
                    after = KeyWide(pick) + 24f;
                }
                string name, about;
                if (c.gun) (name, about) = (parts.patterns[c.which].displayName, parts.patterns[c.which].summary);
                else
                {
                    var g = parts.grafts[c.which];
                    name = g.displayName;
                    about = c.rank > 0 && c.rank <= g.rankText.Length ? g.rankText[c.rank - 1] : party.About(c.which);
                    if (c.rank > 1) Pips(box.xMax - 58f, box.y + 30f, c.rank, 3);
                }
                Write(new Rect(box.x + after, box.y + 12f, wide - after - 16f, 36f), name, row, Faded(look.gold, a));
                Write(new Rect(box.x + 16f, box.y + 58f, wide - 32f, tall - 66f), about ?? "", partyWrap, Faded(look.cream, 0.85f * a));
                if (c.price > 0 && c.price <= party.Config.prices.Count) Write(new Rect(box.x + 16f, box.yMax - 58f, wide - 32f, 52f), party.Config.prices[c.price - 1], partyWrap, new Color(1f, 0.45f, 0.36f, a));
            }
            if (seat.chose < 0) WriteOutlined(new Rect(0f, y - 50f, w, 40f), "Take one", bossName, look.cream);
        }

        void DrawOver(float w)
        {
            float shown = Mathf.Clamp01((Time.time - overAt - 0.8f) * 2f);
            if (shown <= 0f) return;
            Rank();
            const float each = 66f;
            float x = w * 0.5f, y = ReferenceHeight * 0.42f, tall = 150f + ranked.Count * each;
            Fill(new Rect(x - 470f, y, 940f, tall), Faded(look.panelBottom, 0.86f * shown));
            Fill(new Rect(x - 470f, y, 940f, 3f), Faded(look.gold, shown));
            Fill(new Rect(x - 470f, y + tall - 3f, 940f, 3f), Faded(look.gold, shown));
            y += 22f;
            string[] heads = Rules.Game switch
            {
                PartyGame.HotPip => new[] { "Held Pip", "Killed", "Died", "Wins" },
                PartyGame.OrganGrinder => new[] { "Parts", "Rips", "Killed", "Wins" },
                _ => new[] { "Killed", "Parts", "Died", "" },
            };
            for (int i = 0; i < 4; i++) Write(new Rect(x - 20f + i * 118f, y, 118f, 30f), heads[i], number, Faded(look.gold, shown));
            y += 38f;
            foreach (var s in ranked)
            {
                var ink = Faded(s.slot == party.Me ? look.gold : look.cream, shown);
                Diamond(x - 432f, y + 18f, 22f, Faded(party.ColourOf(s.slot), shown));
                Write(new Rect(x - 405f, y, 380f, 36f), PartyName(s.slot) + (s.slot == Rules.Winner ? s.slot == party.Me ? "   win!" : "   wins!" : ""), promptStyle, ink);
                string[] cells = Rules.Game switch
                {
                    PartyGame.HotPip => new[] { $"{s.held:0} s", s.kills.ToString(), s.deaths.ToString(), s.wins.ToString() },
                    PartyGame.OrganGrinder => new[] { s.Parts.ToString(), s.rips.ToString(), s.kills.ToString(), s.wins.ToString() },
                    _ => new[] { s.fed.ToString(), s.Parts.ToString(), s.deaths.ToString(), "" },
                };
                for (int i = 0; i < 4; i++) Write(new Rect(x - 20f + i * 118f, y, 118f, 36f), cells[i], number, ink);
                Write(new Rect(x - 405f, y + 31f, 420f, 26f), party.TitleOf(s.slot) ?? "", small, Faded(party.ColourOf(s.slot), 0.9f * shown));
                y += each;
            }
            Write(new Rect(x - 460f, y + 14f, 920f, 36f), (party.Config.nextIn > 0f ? $"Next one in {Mathf.CeilToInt(Rules.Left)}.   " : party.Hosting ? "" : $"Waiting for {party.NameOf(0)}.   ") + (party.Hosting ? $"{Buttons.Name(Act.Begin)}: go again.   {Buttons.Name(Act.Pause)}: another game" : $"{Buttons.Name(Act.Pause)}: leave"), partyLine, Faded(look.cream, shown * (0.75f + 0.25f * Mathf.Sin(Time.time * 4f))));
        }
    }
}
