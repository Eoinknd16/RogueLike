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

        // The species hunted last, at most this many, so twelve species don't fill the screen.
        const int ShownSpecies = 5;
        int CampaignLines => site.InOpening ? 2 : Mathf.Max(1, Mathf.Min(ShownSpecies, researched.Count)) + session.Character.build.fitted.Count + (site.InRange ? 6 : 2);

        void InitCampaign(CampaignSite campaignSite, CampaignConfig config)
        {
            if (campaignSite == null || config == null) return;
            site = campaignSite;
            campaign = config;
            session = GameSession.Campaign;
            foreach (var g in campaign.grafts)
                if (g != null && g.species != null && !researched.Contains(g.species) && session.Character.Research(CampaignSession.SpeciesOf(g.species)) > 0) researched.Add(g.species);
            session.ResearchGained += OnResearch;
            site.Announced += ShowBanner;
            site.EnteredRoom += room => ShowBanner(char.ToUpperInvariant(room[0]) + room[1..], "");
            if (site.InRange) ShowBanner("Practice range", "Nothing here counts. Press E (Y) to finish.");
        }

        void EndCampaign()
        {
            if (session != null) session.ResearchGained -= OnResearch;
        }

        void ShowBanner(string text, string sub)
        {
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
            if (name != null) ShowBanner($"{name} research: rank {rank}", $"{parts} can be fitted at a surgery table");
        }

        void DrawCampaignLines(Action<string> line)
        {
            if (site.InRange) line("<color=#ffd84a>Practice range: nothing counts</color>");
            if (site.InOpening)
            {
                line("<b>Next</b>");
                line(site.Objective);
                return;
            }
            line("<b>Research</b>");
            if (researched.Count == 0) line("Hunt and eat something");
            for (int i = 0; i < Mathf.Min(ShownSpecies, researched.Count); i++)
            {
                var f = researched[i];
                int have = session.Character.Research(CampaignSession.SpeciesOf(f));
                int rank = Surgery.RankFor(have, campaign.researchForRank);
                string next = rank < campaign.researchForRank.Length ? $" / {campaign.researchForRank[rank]}" : "";
                line($"<color=#{ColorUtility.ToHtmlStringRGB(f.uiColor)}>{f.displayName}</color>  {have}{next}   {(rank > 0 ? $"rank {rank}" : "no rank yet")}");
            }
            var build = GameSession.InPractice ? GameSession.Practice.draft : session.Character.build;
            if (campaign.Frame(build.frame) is { } frame) line($"<b>{(campaign.Pattern(build.pattern) is { } pattern ? pattern.displayName + ", " : "")}{frame.displayName}</b>");
            foreach (var m in campaign.mounts)
            {
                var fitted = build.Get(m.id);
                if (fitted == null) continue;
                var g = fitted != null ? campaign.Graft(fitted.graftId) : null;
                string wait = g != null && g.mutation == null ? BodyNote(g.trait) : "";
                line($"{m.displayName}:  {(g == null ? "unknown part" : $"{g.displayName} {fitted.rank}")}{wait}");
            }
        }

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
                GUI.DrawTexture(new Rect(at.x - 2f, at.y - 2f, size + 4f, size + 4f), Texture2D.whiteTexture);
                GUI.color = c;
                GUI.DrawTexture(at, Texture2D.whiteTexture);
                GUI.color = old;
            }
        }

        // The prompt under the crosshair, and a marker over the table while it's a walk away.
        void DrawCampaignWorld(float w, float scale)
        {
            promptStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            markerStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, richText = true };
            if (site.Prompt != null)
            {
                string text = site.PromptBlocked ? site.Prompt : $"[E]  {site.Prompt}";
                float y = site.InRange ? ReferenceHeight - 90f : ReferenceHeight * 0.66f;
                ShadowLabel(new Rect(0, y, w, 50), text, site.PromptBlocked ? new Color(1f, 0.5f, 0.42f) : new Color(1f, 0.95f, 0.86f), promptStyle, 2f);
            }

            var cam = Camera.main;
            if (cam != null && Event.current.type == EventType.Repaint) DrawSensed(cam, w);
            if (site.InRange || cam == null) return;
            Vector3 goal = site.InOpening ? site.ObjectiveAt : site.TablePosition;
            Vector3 table = goal + Vector3.up * (site.InOpening ? 1.6f : 3f);
            float distance = Vector3.Distance(player.transform.position, goal);
            Vector3 v = cam.WorldToViewportPoint(table);
            if (distance < 8f || (!site.InOpening && distance > campaign.tableMarkerRange) || v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return;
            var at = new Rect(v.x * w - 150f, (1f - v.y) * ReferenceHeight - 20f, 300f, 40f);
            ShadowLabel(at, $"{(site.InOpening ? site.ObjectiveLabel : "Surgery table")}  {Mathf.RoundToInt(distance)} m", new Color(1f, 0.82f, 0.29f), markerStyle, 1.5f);
        }
    }
}
