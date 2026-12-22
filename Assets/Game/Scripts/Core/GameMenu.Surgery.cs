using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The surgery table screen (campaign). The player edits a draft: Pip shows it live, and nothing is
    /// saved until they confirm. In the practice range the same screen changes or ends the test.
    /// </summary>
    public partial class GameMenu
    {
        CampaignConfig campaignCfg;
        CampaignSession Session => GameSession.Campaign;
        BuildRecord draft;
        int draftRevision;
        string surgeryNote;
        bool surgeryNoteBad;
        bool pendingBack;   // a click on the left arrow

        public void SetCampaign(CampaignConfig config, Action<string> showHero)
        {
            campaignCfg = config;
            previewHero = showHero;
        }

        /// <summary>Opens the table, starting from the fitted build (or the draft under test in the range).</summary>
        public void OpenSurgery()
        {
            if (Session == null || campaignCfg == null || screen != Screen.Playing) return;
            var practice = GameSession.Practice;
            draft = (practice != null ? practice.draft : Session.Character.build).Clone();
            draftRevision = practice != null ? practice.revision : Session.Character.buildRevision;
            surgeryNote = null;
            shelf.Clear();
            Show(Screen.Surgery);
            Preview();
        }

        // The first operation: Pip on the table and an empty chassis beside him.
        bool Joining => Session != null && Session.Character.opening == OpeningStep.FoundPip;

        void JoinPip()
        {
            if (!Session.AdvanceOpening(OpeningStep.Joined)) { Note("The save couldn't be written, so nothing was changed.", true); return; }
            // It's saved already, so quitting or skipping the cutscene can't lose it. Afterwards CampaignSite
            // notices and shows the living gun.
            afterCutscene = () => Show(Screen.Playing);
            Show(Screen.Intro);
        }

        void BuildSurgeryItems()
        {
            if (Joining)
            {
                Button("Join Pip to the chassis", JoinPip);
                Button("Not yet", CancelSurgery);
                return;
            }
            items.Add(new Item { label = "Frame", value = FrameName, press = () => CycleFrame(1), cycle = CycleFrame });
            foreach (var mount in campaignCfg.mounts)
            {
                if (!campaignCfg.HasMount(draft.frame, mount)) continue;
                var m = mount;
                items.Add(new Item { label = m.displayName, value = () => FittedName(m), press = () => CycleMount(m, 1), cycle = sign => CycleMount(m, sign), mount = m });
            }
            if (GameSession.Practice == null)
            {
                Button("Confirm surgery", ConfirmSurgery);
                Button("Try it in the range", EnterRange);
                Button("Remove every part", () => { draft.fitted.Clear(); shelf.Clear(); Changed(); });
                if (Session.Character.hasPreviousBuild) Button("Undo the last surgery", UndoSurgery);
                Button("Leave without changes", CancelSurgery);
            }
            else
            {
                Button("Keep testing", CancelSurgery);
                Button("Confirm surgery and leave", ConfirmSurgery);
                Button("Leave without changes", () => LeaveRange());
            }
        }

        // Parts that came off because the draft's frame has no mount for them. They go back on with the frame.
        readonly List<FittedGraft> shelf = new();

        void CycleFrame(int sign)
        {
            int at = campaignCfg.frames.IndexOf(campaignCfg.Frame(draft.frame));
            draft.frame = campaignCfg.frames[(Mathf.Max(0, at) + sign + campaignCfg.frames.Count) % campaignCfg.frames.Count].id;
            foreach (var f in draft.fitted.ToArray())
                if (campaignCfg.Mount(f.mount) is { } mount && !campaignCfg.HasMount(draft.frame, mount))
                {
                    shelf.Add(f);
                    draft.fitted.Remove(f);
                }
            foreach (var f in shelf.ToArray())
                if (campaignCfg.HasMount(draft.frame, campaignCfg.Mount(f.mount)) && draft.Get(f.mount) == null)
                {
                    shelf.Remove(f);
                    draft.fitted.Add(f);
                }
            Changed();
            int row = selected;
            BuildItems();   // the mounts on offer changed
            selected = row;
        }

        string FrameName()
        {
            var f = campaignCfg.Frame(draft.frame);
            return f != null ? $"{f.displayName}  ({f.biomass} biomass)" : "Unknown frame (kept safe)";
        }

        int FrameRoom => campaignCfg.Frame(draft.frame)?.biomass ?? 0;

        // Every choice for a mount, in order: empty, then each graft at each rank. Locked ranks are
        // included, so they can be previewed and tried before they're earned.
        void CycleMount(GraftMount mount, int sign)
        {
            var options = new List<(GraftConfig graft, int rank)> { (null, 0) };
            foreach (var g in campaignCfg.grafts)
                if (g != null && g.mount == mount.id)
                    for (int r = 1; r <= g.MaxRank; r++) options.Add((g, r));
            var now = draft.Get(mount.id);
            int at = now == null ? 0 : options.FindIndex(o => o.graft != null && o.graft.id == now.graftId && o.rank == now.rank);
            var pick = options[((at < 0 ? 0 : at) + sign + options.Count) % options.Count];
            draft.Set(mount.id, pick.graft != null ? pick.graft.id : null, pick.rank);
            Changed();
        }

        void Changed()
        {
            surgeryNote = null;
            Preview();
        }

        void Preview() => run.ApplyBuild(draft, campaignCfg);

        void Note(string text, bool bad)
        {
            surgeryNote = text;
            surgeryNoteBad = bad;
        }

        void ConfirmSurgery()
        {
            var result = Session.CommitBuild(draft, draftRevision);
            if (result != SurgeryResult.Ok && !(result == SurgeryResult.NoChange && GameSession.Practice != null))
            {
                Note(Explain(result), true);
                return;
            }
            if (GameSession.Practice != null) { LeaveRange(); return; }
            draftRevision = Session.Character.buildRevision;
            int row = selected;
            Show(Screen.Surgery);   // the undo row may have appeared
            selected = Mathf.Min(row, items.Count - 1);
            Note("Done. It's saved. You can undo it here for free.", false);
        }

        void UndoSurgery()
        {
            var result = Session.UndoBuild();
            if (result != SurgeryResult.Ok) { Note(Explain(result), true); return; }
            draft = Session.Character.build.Clone();
            draftRevision = Session.Character.buildRevision;
            shelf.Clear();
            Preview();
            int row = selected;
            BuildItems();   // the old build may have been on another frame
            selected = Mathf.Min(row, items.Count - 1);
            Note("Put back the way it was before.", false);
        }

        /// <summary>Closes the table. At the table the fitted build comes back; in the range the test goes on.</summary>
        void CancelSurgery()
        {
            if (GameSession.Practice != null) GameSession.Practice.draft = draft.Clone();
            else run.ApplyBuild(Session.Character.build, campaignCfg);
            Show(Screen.Playing);
        }

        void EnterRange()
        {
            GameSession.Practice = new PracticeState
            {
                draft = draft.Clone(),
                revision = draftRevision,
                position = player.position,
                yaw = player.eulerAngles.y,
                health = health.Current,
            };
            screen = Screen.Playing;
            restart();
        }

        void LeaveRange()
        {
            GameSession.EndPractice(resume: true);
            screen = Screen.Playing;
            restart();
        }

        string FittedName(GraftMount mount)
        {
            var f = draft.Get(mount.id);
            if (f == null) return "Empty";
            var g = campaignCfg.Graft(f.graftId);
            return g != null ? $"{g.displayName} {Roman(f.rank)}" : "Unknown part (kept safe)";
        }

        static string Roman(int rank) => rank switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", _ => rank.ToString() };

        string Explain(SurgeryResult r) => r switch
        {
            SurgeryResult.NoChange => "That's what is already fitted.",
            SurgeryResult.Stale => "The fitted build changed since you started. Leave and open the table again.",
            SurgeryResult.NeedsResearch => "Not enough research yet. " + FirstResearchGap(),
            SurgeryResult.OverBiomass => $"Too much for Pip to carry: {Surgery.Load(draft, campaignCfg, false)} of {FrameRoom} biomass.",
            SurgeryResult.OverStability => $"Too much for your body: {Surgery.Load(draft, campaignCfg, true)} of {campaignCfg.stability} stability.",
            SurgeryResult.UnknownGraft => "One of these parts isn't in this version of the game. Swap it or leave it as it was.",
            SurgeryResult.FrameLocked => FrameGap(),
            SurgeryResult.WrongMount => "A part doesn't fit its mount.",
            SurgeryResult.SaveFailed => "The save couldn't be written, so nothing was changed.",
            _ => "",
        };

        string FrameGap()
        {
            var f = campaignCfg.Frame(draft.frame);
            return f == null ? "This frame isn't in this version of the game."
                : $"{f.displayName} unlocks at {f.unlockResearch} research over all species. You have {Session.Character.TotalResearch}.";
        }

        string FirstResearchGap()
        {
            foreach (var f in draft.fitted)
            {
                var g = campaignCfg.Graft(f.graftId);
                int need = g != null ? Surgery.ResearchNeeded(Session.Character, g, f.rank, campaignCfg) : 0;
                if (need > 0) return $"{g.displayName} {Roman(f.rank)} needs {need} more {g.species.displayName} research.";
            }
            return "";
        }

        // Looks at the scavenger and Pip from the front, with the text on the left.
        void PlaceSurgeryCamera()
        {
            if (player == null || cam == null || campaignCfg == null) return;
            Vector3 look = run.Gun.transform.position;
            Vector3 from = look + player.rotation * campaignCfg.surgeryCamera;
            var rot = Quaternion.LookRotation(look - from);
            // Shifts the picture so Pip sits right of the text.
            cam.transform.SetPositionAndRotation(from - rot * Vector3.right * campaignCfg.surgeryCameraShift, rot);
        }

        void DrawSurgery(float w, float appear)
        {
            rowStyle ??= new GUIStyle(itemStyle) { fontSize = cfg.itemSize - 8, wordWrap = false };
            lineStyle ??= new GUIStyle(smallStyle) { wordWrap = false };
            noteStyle ??= new GUIStyle(smallStyle) { wordWrap = true };
            var old = GUI.color;
            GUI.color = new Color(cfg.backdrop.r, cfg.backdrop.g, cfg.backdrop.b, 0.92f * appear);
            GUI.DrawTexture(new Rect(0, 0, w * 0.62f, ReferenceHeight), FadeTexture(false));
            GUI.color = old;

            float x = Mathf.Max(60f, w * 0.045f), y = 60f;
            bool range = GameSession.Practice != null;
            Shadowed(new Rect(x, y, 900, 70), range ? "Practice range" : "Surgery table", statStyle, WithAlpha(cfg.accent, appear));
            y += 56f;
            Shadowed(new Rect(x, y, 900, 40), range ? "Nothing here is saved until you confirm." : Joining ? "The clamps are the right size. Pip hasn't stopped looking at you." : "Fitting and removing parts is free. Nothing changes until you confirm.", lineStyle, WithAlpha(cfg.dimText, appear));
            y += 44f;
            int bio = Surgery.Load(draft, campaignCfg, false), stab = Surgery.Load(draft, campaignCfg, true);
            if (!Joining)
                Shadowed(new Rect(x, y, 900, 40), $"Pip's biomass {bio} / {FrameRoom}      Body stability {stab} / {campaignCfg.stability}", lineStyle,
                WithAlpha(bio > FrameRoom || stab > campaignCfg.stability ? BadColour : cfg.text, appear));
            y += 56f;

            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool mouseMoved = (mouse - lastMouse).sqrMagnitude > 0.5f;
            if (e.type == EventType.Repaint) lastMouse = mouse;
            const float rowW = 780f;
            // The bigger frames and five body sites make a long list; it closes up to leave room for the details.
            float rowH = items.Count > 14 ? 36f : 42f;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var row = new Rect(x - 16f, y, rowW, rowH - 6f);
                bool over = row.Contains(mouse);
                if (over && mouseMoved && e.type == EventType.Repaint) selected = i;
                bool sel = i == selected;
                if (sel) Fill(row, new Color(cfg.accent.r, cfg.accent.g, cfg.accent.b, 0.28f * appear));
                Shadowed(new Rect(x, y, 740f, rowH + 12f), it.label, rowStyle, WithAlpha(sel ? cfg.text : cfg.dimText, appear));
                if (it.cycle != null)
                {
                    var f = it.mount != null ? draft.Get(it.mount.id) : null;
                    var g = f != null ? campaignCfg.Graft(f.graftId) : null;
                    bool locked = it.mount == null ? !Surgery.FrameOwned(Session.Character, campaignCfg.Frame(draft.frame)) : g != null && Surgery.ResearchNeeded(Session.Character, g, f.rank, campaignCfg) > 0;
                    Shadowed(new Rect(x + 250f, y, 30f, rowH + 12f), "<", rowStyle, WithAlpha(sel ? cfg.accent : cfg.dimText, appear));
                    Shadowed(new Rect(x + 284f, y, 440f, rowH + 12f), it.value() + (locked ? "  (locked)" : ""), rowStyle, WithAlpha(locked ? BadColour : cfg.text, appear));
                    Shadowed(new Rect(x + 730f, y, 30f, rowH + 12f), ">", rowStyle, WithAlpha(sel ? cfg.accent : cfg.dimText, appear));
                }
                if (e.type == EventType.MouseDown && e.button == 0 && over)
                {
                    selected = i;
                    if (it.cycle != null && mouse.x < x + 284f) pendingBack = true;
                    pendingPress = i;
                    e.Use();
                }
                y += rowH;
                if (it.cycle != null && i + 1 < items.Count && items[i + 1].cycle == null) y += 14f;
            }

            y += 14f;
            if (!string.IsNullOrEmpty(surgeryNote))
            {
                float noteH = noteStyle.CalcHeight(new GUIContent(surgeryNote), 780f);
                Plain(new Rect(x, y, 780f, noteH), surgeryNote, noteStyle, WithAlpha(surgeryNoteBad ? BadColour : cfg.accent, appear));
                y += noteH + 14f;
            }
            if (selected >= 0 && selected < items.Count && items[selected].mount != null) DrawGraftDetails(items[selected].mount, w - DetailsWide - 60f, 150f, appear);
            else if (selected == 0 && !Joining) DrawFrameDetails(w - DetailsWide - 60f, 150f, appear);

            string hint = (Joining ? "" : "Left / right: change part     ") + "Enter / A: select     Esc / B: leave";
            Shadowed(new Rect(x, ReferenceHeight - 56f, 900, 40), hint, lineStyle, WithAlpha(cfg.dimText, appear));
        }

        GUIStyle rowStyle, lineStyle, noteStyle;
        static readonly Color BadColour = new(1f, 0.5f, 0.42f);

        // What the selected row is about, in its own panel on the right.
        const float DetailsWide = 440f;

        float DetailsPanel(float x, float y, string title, float appear)
        {
            Fill(new Rect(x - 24f, y - 20f, DetailsWide + 48f, 700f), new Color(cfg.backdrop.r, cfg.backdrop.g, cfg.backdrop.b, 0.72f * appear));
            Shadowed(new Rect(x, y, DetailsWide, 50f), title, rowStyle, WithAlpha(cfg.accent, appear));
            return y + 56f;
        }

        void DrawFrameDetails(float x, float y, float appear)
        {
            var f = campaignCfg.Frame(draft.frame);
            if (f == null) return;
            y = DetailsPanel(x, y, f.displayName, appear);
            string text = f.summary + (Surgery.FrameOwned(Session.Character, f) ? "" : "\n" + FrameGap() + " You can try it in the range now.");
            if (shelf.Count > 0)
            {
                text += "\nNo mount here for: ";
                for (int i = 0; i < shelf.Count; i++) text += (i > 0 ? ", " : "") + (campaignCfg.Graft(shelf[i].graftId)?.displayName ?? "unknown part");
            }
            Plain(new Rect(x, y, DetailsWide, noteStyle.CalcHeight(new GUIContent(text), DetailsWide)), text, noteStyle, WithAlpha(cfg.text, appear));
        }

        // What the shown part does at every rank, what it costs and how to earn it.
        void DrawGraftDetails(GraftMount mount, float x, float y, float appear)
        {
            var f = draft.Get(mount.id);
            var g = f != null ? campaignCfg.Graft(f.graftId) : null;
            const float wide = DetailsWide;
            y = DetailsPanel(x, y, g != null ? g.displayName : mount.displayName, appear);
            if (g == null)
            {
                string fits = "";
                foreach (var o in campaignCfg.grafts)
                    if (o != null && o.mount == mount.id) fits += (fits.Length > 0 ? ", " : "") + $"{o.displayName} ({o.species.displayName})";
                Plain(new Rect(x, y, wide, 400f), f != null ? "This part isn't in this version of the game. It stays in your save." : "Fits: " + fits, noteStyle, WithAlpha(cfg.dimText, appear));
                return;
            }
            Plain(new Rect(x, y, wide, noteStyle.CalcHeight(new GUIContent(g.summary), wide)), g.summary, noteStyle, WithAlpha(cfg.text, appear));
            y += noteStyle.CalcHeight(new GUIContent(g.summary), wide) + 8f;
            int have = Session.Character.Research(CampaignSession.SpeciesOf(g.species));
            for (int r = 1; r <= g.MaxRank; r++)
            {
                int need = Surgery.ResearchNeeded(Session.Character, g, r, campaignCfg);
                string state = need > 0 ? $"needs {have + need} {g.species.displayName} research, you have {have}" : "unlocked";
                string text = $"{Roman(r)}  {g.RankText(r)}   ({g.Cost(r)} {(mount.body ? "stability" : "biomass")}, {state})";
                float h = noteStyle.CalcHeight(new GUIContent(text), wide);
                Plain(new Rect(x, y, wide, h), text, noteStyle, WithAlpha(r == f.rank ? cfg.accent : cfg.dimText, appear));
                y += h + 6f;
            }
            if (Surgery.ResearchNeeded(Session.Character, g, f.rank, campaignCfg) > 0)
                Plain(new Rect(x, y + 4f, wide, 160f), $"Killing a {g.species.displayName} gives {campaignCfg.researchPerKill}, eating it {campaignCfg.researchPerEat} more. You can try this part in the range now.", noteStyle, WithAlpha(cfg.dimText, appear));
        }
    }
}
