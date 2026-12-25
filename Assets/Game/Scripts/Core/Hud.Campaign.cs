using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The campaign's part of the HUD: research, what's fitted, the interact prompt and the way to the table.</summary>
    public partial class Hud
    {
        CampaignSite site;
        CampaignConfig campaign;
        CampaignSession session;
        readonly List<EnemyFamilyConfig> researched = new();
        GUIStyle promptStyle, markerStyle;


        void InitCampaign(CampaignSite campaignSite, CampaignConfig config)
        {
            if (campaignSite == null || config == null) return;
            site = campaignSite;
            campaign = config;
            session = GameSession.Campaign;
            foreach (var g in campaign.grafts)
                if (g != null && g.species != null && !researched.Contains(g.species) && session.Character.Research(CampaignSession.SpeciesOf(g.species)) > 0) researched.Add(g.species);
            session.ResearchGained += OnResearch;
            session.XpGained += OnXp;
            session.LevelledUp += OnLevelUp;
            site.Announced += ShowBanner;
            site.EnteredRoom += (room, hint) => ShowBanner(char.ToUpperInvariant(room[0]) + room[1..], hint);
            if (site.InRange) ShowBanner("Practice range", $"Test anything. Nothing here is saved. Press {Buttons.Name(Act.Interact)} to finish.");
        }

        void EndCampaign()
        {
            if (session == null) return;
            session.ResearchGained -= OnResearch;
            session.XpGained -= OnXp;
            session.LevelledUp -= OnLevelUp;
        }

        // ---------- tips: once each, when they matter ----------

        const float TipSeconds = 8f;
        string tipKey, tipText;
        float tipUntil, armedFor;

        void Tip(string once, string key, string text)
        {
            if (Time.time < tipUntil || !session.Once(once)) return;
            (tipKey, tipText, tipUntil) = (key, text, Time.time + TipSeconds);
        }

        void LookForTips()
        {
            if (site.InOpening && site.WroteItDown && !GameMenu.Frozen) Tip("friends", Buttons.Name(Act.Notes), "You wrote about that in your notebook");
            if (site.InRange || !run.Armed || health.IsDead) return;
            armedFor += Time.deltaTime;
            var sim = run.Sim;
            if (site.Regions is { Dry: > 0.45f }) Tip("dry", "!", "The salt dries you out. Get under some shade, or let Pip eat something");
            if (site.Regions is { Listening: { } ear } && Vector3.Distance(ear.at, player.transform.position) < 20f) Tip("ears", "!", "That flower's listening. Fire a lot near it and it'll scream for help. Sneak up and pick it");
            if (site.Regions is { Here: { rule: TravelRule.Hush } }) Tip("hush", "!", "Things don't see well in here, but they hear every shot. Pick your fights");
            if (site.Tool is { } won) Tip("tool/" + won.keepsake, Buttons.Name(Act.Tool), won.kind == ToolKind.Legs ? "Stand Pip up on his legs and he'll shoot by himself" : "Whistle for something to fight on your side");
            if (site.ToolCount > 1) Tip("tools", Buttons.Name(Act.NextTool), "Swap between the things you've won");
            bool boss = sim.BossFight != null || sim.Toad is { Joined: true } || sim.Brassback is { Joined: true } || sim.Thief is { Joined: true } || sim.Husk is { Fighting: true };
            if (health.Current < health.Max * 0.55f && !health.IsDead && run.Flask is { Left: > 0 }) Tip("flask", Buttons.Name(Act.Flask), "Drink from your flask to heal. Surgery tables refill it");
            if (site.RingOutOfReach) Tip("ring", "!", "See that brass ring? Beat the Mother Toad and Pip's tongue can swing you up there");
            if (site.EliteHint is { } elite) Tip(elite.id, "!", elite.text);
            if (site.RoadHint is { } road) Tip("road/" + road.id, "!", road.text);
            if (researched.Count > 0 && site.OpenTrial(researched[0]) is { } open) Tip("trial/" + CampaignSession.SpeciesOf(researched[0]), "!", $"{researched[0].displayName} trial: {CampaignSite.TrialText(open.hunt)}. Worth {campaign.hunts.pays} research");
            if (boss) Tip("dodge", Buttons.Name(Act.Dodge), "Dodge! Nothing can hurt you as it starts");
            if (armedFor > 6f) Tip("map", Buttons.Name(Act.Map), "Open the map to see where to go");
            if (armedFor > 20f && researched.Count > 2 && campaign.hunts != null) Tip("notes", Buttons.Name(Act.Notes), "Read about the creatures you've met in your notebook");
            if (armedFor > 40f && player.Motor.Speed > 2f) Tip("sprint", Buttons.Name(Act.Sprint), "Sprint. It costs stamina, and so does dodging");
        }

        void DrawTip(float w)
        {
            // Not while somebody's talking. It waits.
            if (site.Speech != null)
            {
                if (Event.current.type == EventType.Repaint && tipUntil > Time.time) tipUntil += Time.deltaTime;
                return;
            }
            if (Event.current.type == EventType.Repaint) LookForTips();
            float left = tipUntil - Time.time;
            if (left <= 0f || string.IsNullOrEmpty(tipText)) return;
            float a = Mathf.Clamp01(left / 0.6f) * Mathf.Clamp01((TipSeconds - left) / 0.25f);
            float keyWide = Mathf.Max(36f, keyCap.CalcSize(new GUIContent(tipKey)).x + 20f), text = promptStyle.CalcSize(new GUIContent(tipText)).x;
            float wide = keyWide + 14f + text, x = (w - wide) * 0.5f, y = ReferenceHeight - 128f;
            Pointed(new Rect(x - 44f, y - 9f, wide + 88f, 54f), Faded(look.goldDark, 0.9f * a));
            Pointed(new Rect(x - 40f, y - 6f, wide + 80f, 48f), Faded(look.panelBottom, 0.94f * a));
            Key(x, y, tipKey, a, keyWide);
            Write(new Rect(x + keyWide + 14f, y, text + 20f, 36f), tipText, promptStyle, Faded(look.cream, a));
        }

        readonly System.Collections.Generic.List<(Vector3 at, string name, bool news)> names = new();
        GUIStyle speechStyle, speakerStyle;

        // Whoever's about, over their heads, with a gold diamond if they've something to say.
        void DrawNames(Camera cam, float w)
        {
            if (Event.current.type != EventType.Repaint) return;
            site.Names(names);
            foreach (var (at, name, news) in names)
            {
                Vector3 v = cam.WorldToViewportPoint(at);
                if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) continue;
                var box = new Rect(v.x * w - 200f, (1f - v.y) * ReferenceHeight - 34f, 400f, 32f);
                WriteOutlined(box, name, markerStyle, look.cream);
                if (!news) continue;
                float y = box.y - 12f + 3f * Mathf.Sin(Time.time * 3f);
                Diamond(box.center.x, y, 24f, look.goldDark);
                Diamond(box.center.x, y, 16f, look.gold);
            }
        }

        // What somebody's saying, across the bottom.
        void DrawSpeech(float w)
        {
            if (site.Speech is not { } said) return;
            speechStyle ??= new GUIStyle(promptStyle) { alignment = TextAnchor.UpperCenter, wordWrap = true, fontSize = 27 };
            speakerStyle ??= new GUIStyle(kicker) { alignment = TextAnchor.MiddleCenter };
            const float widest = 1000f;
            // Lines about as long as each other, so there's never one word left over.
            float whole = speechStyle.CalcSize(new GUIContent(said.text)).x, rows = Mathf.Ceil(whole / widest);
            float text = rows <= 1f ? whole + 8f : Mathf.Min(widest, whole / rows * 1.13f + 8f), tall = speechStyle.CalcHeight(new GUIContent(said.text), text);
            float wide = Mathf.Max(text, 260f), x = (w - wide) * 0.5f, y = ReferenceHeight - 58f - tall;
            Fill(new Rect(x - 36f, y - 46f, wide + 72f, tall + 62f), Faded(look.panelBottom, 0.88f));
            Fill(new Rect(x - 36f, y - 46f, wide + 72f, 3f), look.gold);
            Write(new Rect(x, y - 38f, wide, 34f), said.who, speakerStyle, look.gold);
            Write(new Rect((w - text) * 0.5f, y, text, tall + 6f), said.text, speechStyle, look.cream);
        }

        const float XpSeconds = 4f;
        string xpText;
        int xpSum;
        float xpUntil, shownXp = -1f;

        // What just paid. Several at once add up.
        void OnXp(int xp, string why)
        {
            bool more = Time.time < xpUntil - XpSeconds * 0.5f;
            xpSum = more ? xpSum + xp : xp;
            xpText = $"+{xpSum} XP   {why}";
            xpUntil = Time.time + XpSeconds;
        }

        void OnLevelUp(int level)
        {
            int points = Levels.PointsFree(session.Character, campaign.levels);
            ShowBanner($"Level {level}", points > 0 ? $"{points} point{(points == 1 ? "" : "s")} to spend. Press {Buttons.Name(Act.Character)}" : "");
            Celebrate();
        }

        // A level is felt as well as read.
        void Celebrate()
        {
            Vector3 feet = player.transform.position;
            int color = run.FxColor(look.gold);
            for (int i = 0; i < 26; i++)
            {
                float a = i * Mathf.PI * 2f / 26f;
                run.Fx.SpawnShard(feet + new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * 0.6f, new Vector3(Mathf.Cos(a) * 1.5f, 4f + 3f * Mathf.Repeat(i * 0.618f, 1f), Mathf.Sin(a) * 1.5f), 7f, 0.1f, 1f, color);
            }
        }

        // Under the stamina: the level, how far to the next, and what just paid.
        void DrawLevel(ref float y)
        {
            var levels = campaign.levels;
            if (levels == null || session == null) return;
            var c = session.Character;
            float now = c.level + Levels.Progress01(c.xp, levels);
            if (shownXp < 0f || shownXp > now) shownXp = now;
            if (Event.current.type == EventType.Repaint) shownXp = Mathf.MoveTowards(shownXp, now, Time.deltaTime * Mathf.Max(0.35f, now - shownXp));
            int points = Levels.PointsFree(c, levels);
            Diamond(58f, y + 15f, 38f, look.goldDark);
            Diamond(58f, y + 15f, 32f, look.panelBottom);
            Write(new Rect(38f, y, 40f, 30f), Mathf.FloorToInt(shownXp).ToString(), number, look.gold);
            Bar(new Rect(86f, y + 11f, 220f, 8f), Mathf.Repeat(shownXp, 1f), look.gold, Time.time < xpUntil ? 1f : 0.55f);
            float left = xpUntil - Time.time;
            if (left > 0f) WriteOutlined(new Rect(324f, y + 1f, 420f, 28f), xpText, small, Faded(look.gold, Mathf.Clamp01(left)));
            else if (points > 0) WriteOutlined(new Rect(324f, y + 1f, 420f, 28f), $"{points} to spend ({Buttons.Name(Act.Character)})", small, Faded(look.cream, 0.8f));
            y += 34f;
        }

        // The warden's prize on the button: its key, its name, and how long till it's ready.
        void DrawTool(ref float y)
        {
            if (site.Tool is not { } tool || site.InRange) return;
            float ready = site.ToolReady, stood = tool.kind == ToolKind.Legs ? site.StandLeft01 : -1f;
            string key = Buttons.Name(Act.Tool);
            float wide = Mathf.Max(30f, keyCap.CalcSize(new GUIContent(key)).x + 16f);
            float alpha = ready >= 1f || stood >= 0f ? 1f : 0.55f;
            Key(56f, y - 1f, key, alpha, wide);
            Write(new Rect(56f + wide + 12f, y + 1f, 400f, 28f), stood >= 0f ? "Pick Pip up" : tool.displayName, small, Faded(stood >= 0f ? look.gold : look.cream, alpha));
            if (stood >= 0f) Bar(new Rect(56f, y + 34f, 250f, 7f), stood, look.gold);
            else if (ready < 1f) Bar(new Rect(56f, y + 34f, 250f, 7f), ready, look.cream, 0.6f);
            y += ready < 1f || stood >= 0f ? 50f : 40f;
        }

        // How dry they are, or how much has been heard. Nothing while there's nothing in it.
        void DrawRegion(ref float y)
        {
            if (site.Regions is not { } regions || GameMenu.Frozen && regions.Dry <= 0f) return;
            var c = regions.Config;
            float t = Time.time;
            if (regions.Dry > 0.02f)
            {
                bool parched = regions.Dry >= 1f;
                var hot = Color.Lerp(new Color(0.98f, 0.86f, 0.5f), new Color(1f, 0.36f, 0.2f), Mathf.InverseLerp(0.35f, 0.95f, regions.Dry));
                if (regions.Shaded) hot = new Color(0.45f, 0.85f, 1f);
                else if (parched) hot = Color.Lerp(hot, Color.white, 0.4f + 0.4f * Mathf.Sin(t * 11f));
                Bar(new Rect(56f, y + 9f, 250f, 10f), regions.Dry, hot);
                WriteOutlined(new Rect(324f, y - 1f, 420f, 28f), parched ? c.parchedLabel : c.dryLabel, small, hot);
                y += 32f;
            }
            else if (regions.Listening is { heard: > 0.05f } ear)
            {
                float heard = Mathf.Clamp01(ear.heard / c.flowerMinds);
                var hue = Color.Lerp(c.flowerCalm, c.flowerAngry, heard);
                Bar(new Rect(56f, y + 9f, 250f, 10f), heard, hue);
                WriteOutlined(new Rect(324f, y - 1f, 420f, 28f), c.hushLabel, small, hue);
                y += 32f;
            }
        }

        void ShowBanner(string text, string sub)
        {
            sub = Buttons.Fill(sub);
            bannerText = text;
            bannerSub = sub;
            bannerColor = new Color(1f, 0.82f, 0.29f);
            bannerUntil = Time.time + BannerSeconds * 1.6f;
        }

        // A rank just unlocked: say what it's for and where to use it.
        void OnResearch(string species, int points)
        {
            foreach (var g in campaign.grafts)
                if (g != null && CampaignSession.SpeciesOf(g.species) == species)
                {
                    researched.Remove(g.species);
                    researched.Insert(0, g.species);
                    break;
                }
            int now = session.Character.Research(species);
            int rank = Surgery.RankFor(now, campaign.researchForRank);
            if (rank <= Surgery.RankFor(now - points, campaign.researchForRank)) return;
            string name = null, parts = "";
            foreach (var g in campaign.grafts)
            {
                if (g == null || CampaignSession.SpeciesOf(g.species) != species || rank > g.MaxRank) continue;
                name = g.species.displayName;
                parts += (parts.Length > 0 ? " and " : "") + g.displayName;
            }
            if (name != null) ShowBanner($"{name} parts: rank {rank} unlocked", $"Fit {parts} at a surgery table");
        }

        void DrawCampaignLines(ref float y)
        {
            if (site.InRange) Row(ref y, "Practice range: nothing counts", look.gold);
            if (site.InOpening)
            {
                Kicker(ref y, "Next");
                Row(ref y, site.Objective, look.cream);
                return;
            }
            int ranks = campaign.researchForRank.Length;
            // What they picked on the map, or the next big thing.
            string goal = site.Waypoint is { } way ? way.title.Split("   ")[0] : site.Ahead?.title, why = site.Waypoint is { } on ? on.line : site.Ahead?.line;
            if (!string.IsNullOrEmpty(goal))
            {
                Kicker(ref y, "Next");
                Row(ref y, goal, look.cream);
                if (!string.IsNullOrEmpty(why))
                {
                    goalLine ??= new GUIStyle(small) { wordWrap = true, alignment = TextAnchor.UpperLeft };
                    float tall = goalLine.CalcHeight(new GUIContent(why), 400f);
                    Write(new Rect(44f, y - 4f, 400f, tall + 4f), Buttons.Fill(why), goalLine, Faded(look.cream, 0.75f));
                    y += tall + 4f;
                }
            }
            Kicker(ref y, "Research");
            if (researched.Count == 0) Row(ref y, "Kill something and let Pip eat it", Faded(look.cream, 0.8f));
            int shown = 0;
            for (int i = 0; i < researched.Count && shown < look.hudSpecies; i++)
            {
                var f = researched[i];
                string species = CampaignSession.SpeciesOf(f);
                int have = session.Character.Research(species), rank = Surgery.RankFor(have, campaign.researchForRank);
                if (rank >= ranks && i > 0) continue;   // nothing left to say about it
                shown++;
                Pips(270f, y + 14f, rank, ranks);
                SpeciesRow(ref y, f.uiColor, f.displayName, rank < ranks ? $"{have} / {campaign.researchForRank[rank]}" : "max");
                if (shown > 1) continue;
                // What they're hunting now, and the thing worth trying on it. It lights up when one counts.
                float fresh = 0f;
                string what = null, count = "";
                if (site.OpenTrial(f) is { } trial)
                {
                    fresh = site.TrialNews.hunt == trial.hunt ? Mathf.Clamp01(1f - (Time.time - site.TrialNews.at) / 1.2f) : 0f;
                    (what, count) = (CampaignSite.TrialText(trial.hunt), $"{trial.now} / {trial.hunt.count}");
                }
                else if (rank < ranks && campaign.hunts != null && session.KnowsOrdinary(species))
                    (what, count) = !session.HadElder(species) ? ("Now kill its elder", $"+{campaign.hunts.elderPays}") : ("Take its poster at the camp", $"+{campaign.hunts.wantedPays}");
                if (what == null) continue;
                Write(new Rect(70f, y - 3f, 250f, 24f), what, small, Color.Lerp(Faded(look.cream, 0.7f), look.gold, fresh));
                Write(new Rect(330f, y - 3f, 120f, 24f), count, small, Color.Lerp(Faded(look.cream, 0.7f), look.gold, fresh));
                y += 24f;
            }
            y += 8f;
            var build = GameSession.InPractice ? GameSession.Practice.draft : session.Character.build;
            if (campaign.Frame(build.frame) is { } frame)
            {
                Kicker(ref y, campaign.Pattern(build.pattern) is { } pattern ? pattern.displayName : frame.displayName);
                Write(new Rect(232f, y - 33f, 240f, 32f), frame.displayName, small, Faded(look.cream, 0.7f));
            }
            foreach (var m in campaign.mounts)
            {
                var fitted = build.Get(m.id);
                if (fitted == null) continue;
                var g = campaign.Graft(fitted.graftId);
                bool stolen = g != null && site != null && site.Stolen == g.id;
                Pips(270f, y + 12f, stolen ? 0 : fitted.rank, ranks);
                Write(new Rect(330f, y, 180f, 24f), stolen ? "stolen" : g != null && g.mutation == null ? BodyNote(g.trait).Trim() : "", small, stolen ? new Color(1f, 0.42f, 0.3f) : look.gold);
                Write(new Rect(44f, y, 200f, 24f), g == null ? "Unknown part" : g.displayName, small, stolen ? Faded(look.cream, 0.45f) : look.cream);
                y += 25f;
            }
            // How frightened they are of all that.
            if (site.Fear is { now: > 0, most: > 0 } fear)
            {
                Write(new Rect(44f, y, 200f, 24f), "Fear", small, new Color(1f, 0.5f, 0.42f));
                Pips(270f, y + 12f, fear.now, fear.most);
                if (site.FearNow is { } now) Write(new Rect(270f + 24f * fear.most + 8f, y, 220f, 24f), $"{now.atOnce} at a time", small, Faded(look.cream, 0.7f));
                y += 25f;
            }
        }

        GUIStyle goalLine;

        // What a body part is up to right now, after its name.
        string BodyNote(BodyTrait trait)
        {
            var body = run.Sim.Body;
            if (body == null) return "";
            return trait switch
            {
                BodyTrait.Brace => body.BraceWait01 > 0f ? "  recovering" : "  ready",
                BodyTrait.Mend => body.Mending ? "  mending" : "",
                BodyTrait.Stillness => body.Hidden ? "  hidden" : "",
                _ => "",
            };
        }

        // The sandworm spine: a dot on every creature in reach, walls or not. Hunters are bright.
        void DrawSensed(Camera cam, float w)
        {
            float range = run.Sim.Body != null ? run.Sim.Body.SenseRange : 0f;
            if (range <= 0f) return;
            Vector3 feet = player.transform.position;
            var horde = run.Horde;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = horde.Live[k];
                float distance = Vector3.Distance(feet, horde.Position[id]);
                if (distance > range) continue;
                Vector3 v = cam.WorldToViewportPoint(horde.Center(id));
                if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) continue;
                bool awake = horde.Awake[id];
                var c = run.Config.families[horde.Family[id]].uiColor;
                c.a = (awake ? 1f : 0.7f) * Mathf.Clamp01(1.4f - distance / range);
                float size = awake ? 16f : 11f;
                var at = new Rect(v.x * w - size * 0.5f, (1f - v.y) * ReferenceHeight - size * 0.5f, size, size);
                var old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, c.a * 0.6f);
                GUI.DrawTexture(new Rect(at.x - 3f, at.y - 3f, size + 6f, size + 6f), diamondTex);
                GUI.color = c;
                GUI.DrawTexture(at, diamondTex);
                GUI.color = old;
            }
        }

        // The prompt under the crosshair, and a marker over the table while it's a walk away.
        void DrawCampaignWorld(float w, float scale)
        {
            if (site.Prompt != null)
            {
                // Beside them, never across their back: they stand left of the middle.
                float y = site.InRange ? ReferenceHeight - 90f : ReferenceHeight * 0.735f;
                string take = Buttons.Name(Act.Interact);
                float wide = promptStyle.CalcSize(new GUIContent(site.Prompt)).x + (site.PromptBlocked ? 0f : KeyWide(take) + KeyGap), x = site.InRange ? (w - wide) * 0.5f : Mathf.Max((w - wide) * 0.5f, w * 0.5f - 10f);
                Pointed(new Rect(x - 40f, y - 8f, wide + 80f, 52f), Faded(look.panelBottom, 0.72f));
                if (!site.PromptBlocked) x = Key(x, y, take, 1f);
                Write(new Rect(x, y, wide + 20f, 36f), site.Prompt, promptStyle, site.PromptBlocked ? new Color(1f, 0.55f, 0.46f) : look.cream);
            }

            DrawTip(w);
            DrawSpeech(w);
            var cam = Camera.main;
            if (cam != null) DrawNames(cam, w);
            if (cam != null && Event.current.type == EventType.Repaint) DrawSensed(cam, w);
            if (site.InRange || cam == null) return;
            if (site.RingAt is { } ring && Event.current.type == EventType.Repaint)
            {
                Vector3 v = cam.WorldToViewportPoint(ring);
                string pull = Buttons.Name(Act.Grapple);
                if (v.z > 0f) Key(v.x * w - KeyWide(pull) * 0.5f, (1f - v.y) * ReferenceHeight - 18f, pull, 1f);
            }
            if (site.InOpening) { Guided(cam, w, site.ObjectiveWay, site.ObjectiveAt, 1.6f, site.ObjectiveLabel, 8f, look.gold); return; }
            // The goal may be saying it already.
            if (site.Waypoint != null || site.Ahead?.label != campaign.goals.fitLabel) Marker(cam, w, site.TablePosition + Vector3.up * 3f, "Surgery table", 8f, campaign.tableMarkerRange, look.gold);
            if (site.Tracked is { } prey && site.NearestDen is { } den) Marker(cam, w, den + Vector3.up * 2.4f, prey.displayName, 16f, 900f, prey.uiColor);
            if (site.Waypoint is { at: { } goal } way) Guided(cam, w, site.LeadWay, goal, 4f, way.title.Split("   ")[0], 7f, way.color);
            else if (site.Ahead is { at: { } ahead, label: { Length: > 0 } called } next) Guided(cam, w, site.GoalWay, ahead, 0f, called, called == campaign.goals.fitLabel ? 8f : 14f, next.color);
            if (campaign.hunts != null && site.Contract.Active && site.WantedAt is { } hatted) Marker(cam, w, hatted, site.Contract.who, 3f, 900f, new Color(1f, 0.42f, 0.36f));
            if (site.HuskAbout && !run.Sim.Husk.Fighting && !health.IsDead) Guided(cam, w, site.HuskWay, site.HuskAt, 2.6f, campaign.husk.displayName, 6f, campaign.husk.shot);
        }

        // The same for somewhere there may be rocks in front of: it's over the next place to head for, with how far there is to walk.
        void Guided(Camera cam, float w, (Vector3 at, float far) way, Vector3 goal, float high, string text, float near, Color color)
        {
            if (Vector3.Distance(player.transform.position, goal) < near) return;
            bool there = (way.at - goal).sqrMagnitude < 9f;
            Marker(cam, w, (there ? goal : way.at) + Vector3.up * high, text, 0f, float.MaxValue, color, way.far);
        }

        // Words and a diamond over somewhere to go, with how far it is. Hidden from nearer or further than these.
        void Marker(Camera cam, float w, Vector3 goal, string text, float near, float far, Color color, float walk = -1f)
        {
            float distance = Vector3.Distance(player.transform.position, goal);
            Vector3 v = cam.WorldToViewportPoint(goal);
            if (distance < near || distance > far || v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return;
            var at = new Rect(v.x * w - 200f, (1f - v.y) * ReferenceHeight - 20f, 400f, 40f);
            if (at.center.x < 520f && at.y < listHeight + 170f) return;   // it would sit on the list
            WriteOutlined(at, $"{text}  {Mathf.RoundToInt(walk >= 0f ? walk : distance)} m", markerStyle, look.cream);
            Diamond(at.center.x, at.yMax + 6f, 22f, look.goldDark);
            Diamond(at.center.x, at.yMax + 6f, 14f, color);
        }
    }
}
