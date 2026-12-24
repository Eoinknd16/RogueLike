using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Roguelike
{
    /// <summary>
    /// The surgery table screen (campaign): cards for every part on the left, the patient under the lamp on the
    /// right (<see cref="SurgeryStage"/>). Parts are dragged on and torn off by hand, or with a button. Every
    /// change is checked and saved the moment it happens. In the practice range the same screen changes the
    /// test build, where nothing is saved until it's confirmed.
    /// </summary>
    public partial class GameMenu
    {
        CampaignConfig campaignCfg;
        CampaignSession Session => GameSession.Campaign;
        SurgeryStage surgery;
        /// <summary>Builds the operating room for the current world, the first time it's needed.</summary>
        public Func<SurgeryStage> MakeSurgery { get; set; }

        BuildRecord draft;   // the build being checked or explained
        string surgeryNote;
        bool surgeryNoteBad;

        // The mouse: turning the patient, or a press on a card that might become a drag.
        bool turning, fromCard;
        Vector2 pressedAt;
        float pressedTime;
        readonly List<Rect> itemRects = new();
        float surgeryScale = 1f;

        const float ListWidth = 600f, ListLeft = 60f;

        public void SetCampaign(CampaignConfig config, Action<string> showHero)
        {
            campaignCfg = config;
            previewHero = showHero;
        }

        static bool Testing => GameSession.Practice != null;
        BuildRecord NowFitted => Testing ? GameSession.Practice.draft : Session.Character.build;
        // The first operation: Pip on the table and an empty chassis beside him.
        bool Joining => Session != null && Session.Character.opening == OpeningStep.FoundPip;

        public void OpenSurgery()
        {
            if (Session == null || campaignCfg == null || campaignCfg.surgery == null || screen != Screen.Playing) return;
            if (surgery == null) surgery = MakeSurgery?.Invoke();
            if (surgery == null) return;
            surgery.Refusal = WhyNot;
            surgery.RankFor = BestRank;
            surgery.Fit = FitPart;
            surgery.Remove = RemovePart;
            surgery.Joined = JoinPip;
            surgery.Told = text => Note(text, true);
            draft = NowFitted.Clone();
            surgeryNote = null;
            turning = fromCard = false;
            surgery.Open(Joining);
            Show(Screen.Surgery);
        }

        void CloseSurgery()
        {
            if (surgery != null) surgery.Close();
            if (cam != null) cam.fieldOfView = baseFov;
        }

        void BuildSurgeryItems()
        {
            if (Joining)
            {
                Button("Join Pip to the chassis", () => surgery.AutoJoin());
                Button("Not yet", CancelSurgery);
                return;
            }
            bool body = surgery != null && surgery.Mode == SurgeryStage.Patient.Body;
            if (!Testing && Session.CanCallHusk) Button("Call your body back", CallHome);
            if (!body) items.Add(new Item { label = "Frame", value = FrameName, press = () => CycleFrame(1), cycle = CycleFrame });
            if (!body && campaignCfg.patterns.Count > 1) items.Add(new Item { label = "Gun", value = PatternName, press = () => CyclePattern(1), cycle = CyclePattern });
            foreach (var mount in campaignCfg.mounts)
            {
                if (mount.body != body || !campaignCfg.HasMount(NowFitted.frame, mount)) continue;
                foreach (var g in campaignCfg.grafts)
                {
                    if (g == null || g.mount != mount.id) continue;
                    var graft = g;
                    items.Add(new Item { label = graft.displayName, graft = graft, mount = mount, press = () => UseCard(graft) });
                }
            }
            if (!Testing)
            {
                Button("Test any part (nothing is saved)", EnterRange);
                if (Session.Character.hasPreviousBuild) Button("Undo the last change", UndoSurgery);
                Button("Leave", CancelSurgery);
            }
            else
            {
                Button("Keep testing", CancelSurgery);
                Button("Keep these parts and leave", KeepTest);
                Button("Leave without changes", LeaveRange);
            }
        }

        // He's beaten them often enough. He comes when he's called, looking sorry, and the world is built again without him in it.
        void CallHome()
        {
            if (surgery.Busy || surgery.Holding || !Session.RecoverHusk()) return;
            screen = Screen.Playing;
            restart();
        }

        void SwitchPatient()
        {
            if (surgery.Busy || surgery.Holding || Joining) return;
            surgery.Show(surgery.Mode == SurgeryStage.Patient.Gun ? SurgeryStage.Patient.Body : SurgeryStage.Patient.Gun);
            surgeryNote = null;
            Show(Screen.Surgery);
        }

        // A card pressed with a button (or clicked without dragging): on if it's off, off if it's on.
        void UseCard(GraftConfig graft)
        {
            if (surgery.Busy || surgery.Holding) return;
            surgeryNote = null;
            if (IsFitted(graft)) surgery.AutoRip(graft);
            else surgery.AutoFit(graft);
        }

        bool IsFitted(GraftConfig graft) => NowFitted.Get(graft.mount) is { } f && f.graftId == graft.id;

        // ---------- the rules ----------

        /// <summary>The best rank that's unlocked and still fits. In the range everything is unlocked.</summary>
        int BestRank(GraftConfig graft)
        {
            int owned = Testing ? graft.MaxRank : Surgery.OwnedRank(Session.Character, graft, campaignCfg);
            for (int r = owned; r > 0; r--)
                if (RoomLeft(With(graft, r))) return r;
            return owned;
        }

        BuildRecord With(GraftConfig graft, int rank)
        {
            var b = NowFitted.Clone();
            b.Set(graft.mount, graft.id, rank);
            return b;
        }

        bool RoomLeft(BuildRecord b) =>
            Surgery.Load(b, campaignCfg, false) <= Room(b, false) && Surgery.Load(b, campaignCfg, true) <= Room(b, true);

        int Room(BuildRecord b, bool body) => Surgery.Room(Session?.Character, b.frame, campaignCfg, body);

        // Why a part can't go on now, or null.
        string WhyNot(GraftConfig graft)
        {
            int rank = Mathf.Max(1, BestRank(graft));
            draft = With(graft, rank);
            if (Testing) return RoomLeft(draft) ? null : Explain(Surgery.Load(draft, campaignCfg, true) > Room(draft, true) ? SurgeryResult.OverStability : SurgeryResult.OverBiomass);
            var result = Surgery.Validate(Session.Character, draft, campaignCfg, out _);
            return result == SurgeryResult.Ok ? null : Explain(result);
        }

        void FitPart(GraftConfig graft) => Commit(With(graft, BestRank(graft)));

        void RemovePart(GraftConfig graft)
        {
            var b = NowFitted.Clone();
            b.Set(graft.mount, null, 0);
            Commit(b);
        }

        // Saves a build and puts it on. If it can't be saved, what was fitted stays.
        void Commit(BuildRecord next)
        {
            surgeryNote = null;
            if (Testing) GameSession.Practice.draft = next;
            else
            {
                draft = next;
                var result = Session.CommitBuild(next, Session.Character.buildRevision);
                if (result != SurgeryResult.Ok && result != SurgeryResult.NoChange) Note(Explain(result), true);
            }
            run.ApplyBuild(NowFitted, campaignCfg);
            int row = selected;
            BuildItems();   // undo may have appeared, or a frame changed the mounts
            selected = Mathf.Clamp(row, 0, items.Count - 1);
        }

        void CycleFrame(int sign)
        {
            if (surgery.Busy || surgery.Holding) return;
            var frames = campaignCfg.frames;
            int at = Mathf.Max(0, frames.IndexOf(campaignCfg.Frame(NowFitted.frame)));
            GunFrame locked = null;
            for (int i = 1; i < frames.Count; i++)
            {
                var f = frames[((at + sign * i) % frames.Count + frames.Count) % frames.Count];
                if (!Testing && !Surgery.FrameOwned(Session.Character, f)) { locked ??= f; continue; }
                var next = NowFitted.Clone();
                next.frame = f.id;
                next.fitted.RemoveAll(p => campaignCfg.Mount(p.mount) is { } m && !campaignCfg.HasMount(f.id, m));
                if (!RoomLeft(next))
                {
                    Note($"{f.displayName} can't carry all that. Take something off first.", true);
                    return;
                }
                bool lost = next.fitted.Count < NowFitted.fitted.Count;
                Commit(next);
                surgery.Refresh();
                surgery.Jolt(lost);
                if (lost) Note("Parts that don't fit this frame came off. You still own them.", false);
                return;
            }
            if (locked == null) return;
            if (locked.unlockResearch < 0 || !string.IsNullOrEmpty(locked.wonFrom)) { Note(locked.wonFrom, true); return; }
            string other = campaignCfg.brassback != null && campaignCfg.brassback.frame == locked.id ? ", or it can be won from something at Springwell"
                : campaignCfg.thief != null && campaignCfg.thief.frame == locked.id ? ", or it can be won from something under the plaza" : "";
            Note($"{locked.displayName} unlocks at {locked.unlockResearch} research over all species{other}. You have {Session.Character.TotalResearch}.", true);
        }

        void CyclePattern(int sign)
        {
            if (surgery.Busy || surgery.Holding) return;
            surgeryNote = null;
            var all = campaignCfg.patterns;
            int at = Mathf.Max(0, all.IndexOf(campaignCfg.Pattern(NowFitted.pattern)));
            for (int i = 1; i < all.Count; i++)
            {
                var p = all[((at + sign * i) % all.Count + all.Count) % all.Count];
                if (!Testing && !Surgery.PatternOwned(Session.Character, p, campaignCfg))
                {
                    if (string.IsNullOrEmpty(surgeryNote)) Note(p.hint, true);
                    continue;
                }
                if (!Testing && Surgery.OnHusk(Session.Character, p, campaignCfg))
                {
                    if (string.IsNullOrEmpty(surgeryNote)) Note(Explain(SurgeryResult.OnTheHusk), true);
                    continue;
                }
                var next = NowFitted.Clone();
                next.pattern = p.id;
                surgery.Rehouse(() => Commit(next));
                return;
            }
        }

        string PatternName() => campaignCfg.Pattern(NowFitted.pattern)?.displayName ?? "Unknown gun (kept safe)";

        string FrameName()
        {
            var f = campaignCfg.Frame(NowFitted.frame);
            return f != null ? f.displayName : "Unknown frame (kept safe)";
        }

        void UndoSurgery()
        {
            if (surgery.Busy || surgery.Holding) return;
            var result = Session.UndoBuild();
            if (result != SurgeryResult.Ok) { Note(Explain(result), true); return; }
            run.ApplyBuild(Session.Character.build, campaignCfg);
            surgery.Refresh();
            surgery.Jolt(true);
            BuildItems();
            Note("Put back the way it was before.", false);
        }

        void CancelSurgery()
        {
            if (surgery != null && surgery.Busy) return;
            Show(Screen.Playing);
        }

        void EnterRange()
        {
            if (surgery.Busy || surgery.Holding) return;
            GameSession.Practice = new PracticeState
            {
                draft = Session.Character.build.Clone(),
                revision = Session.Character.buildRevision,
                position = player.position,
                yaw = player.eulerAngles.y,
                health = health.Current,
            };
            CloseSurgery();
            screen = Screen.Playing;
            restart();
        }

        void KeepTest()
        {
            draft = GameSession.Practice.draft;
            var result = Session.CommitBuild(draft, GameSession.Practice.revision);
            if (result != SurgeryResult.Ok && result != SurgeryResult.NoChange) { Note(Explain(result), true); return; }
            LeaveRange();
        }

        void LeaveRange()
        {
            CloseSurgery();
            GameSession.EndPractice(resume: true);
            screen = Screen.Playing;
            restart();
        }

        void JoinPip()
        {
            if (!Session.AdvanceOpening(OpeningStep.Joined)) { Note("The save couldn't be written, so nothing was changed.", true); return; }
            // It's saved already, so quitting or skipping the cutscene can't lose it. Afterwards CampaignSite
            // notices and shows the living gun.
            afterCutscene = () => Show(Screen.Playing);
            if (mapSite != null) mapSite.HideToadlets();
            Show(Screen.Intro);
        }

        // ---------- words ----------

        void Note(string text, bool bad)
        {
            surgeryNote = text;
            surgeryNoteBad = bad;
        }

        static string Roman(int rank) => rank switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", _ => rank.ToString() };

        string Explain(SurgeryResult r) => r switch
        {
            SurgeryResult.NoChange => "That's what is already fitted.",
            SurgeryResult.Stale => "The fitted build changed since you started. Leave and open the table again.",
            SurgeryResult.NeedsResearch => "Not enough research yet. " + FirstResearchGap(),
            SurgeryResult.OverBiomass => $"Too much for Pip to carry: {Surgery.Load(draft, campaignCfg, false)} of {Room(draft, false)} biomass. Rip something out first.",
            SurgeryResult.OverStability => $"Too much for your body: {Surgery.Load(draft, campaignCfg, true)} of {Room(draft, true)} stability. Rip something out first.",
            SurgeryResult.UnknownGraft => "One of these parts isn't in this version of the game.",
            SurgeryResult.FrameLocked => "That frame isn't unlocked yet.",
            SurgeryResult.PatternLocked => "You haven't found that gun yet.",
            SurgeryResult.WrongMount => "A part doesn't fit its mount.",
            SurgeryResult.SaveFailed => "The save couldn't be written, so nothing was changed.",
            SurgeryResult.OnTheHusk => "That's on your lost body. Get your body back first.",
            _ => "",
        };

        string FirstResearchGap()
        {
            foreach (var f in draft.fitted)
            {
                var g = campaignCfg.Graft(f.graftId);
                int need = g != null ? Surgery.ResearchNeeded(Session.Character, g, f.rank, campaignCfg) : 0;
                if (need > 0) return $"{g.displayName} needs {need} more {g.species.displayName} research. Try it in the range.";
            }
            return "";
        }

        // ---------- input ----------

        void UpdateSurgery()
        {
            if (surgery == null) return;
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            var mouse = Mouse.current;
            Vector2 at = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            LayOutSurgery();

            if (mouse != null)
            {
                var ui = new Vector2(at.x, UnityEngine.Screen.height - at.y) / surgeryScale;
                int over = itemRects.FindIndex(r => r.Contains(ui));
                if (over >= 0 && mouse.delta.ReadValue().sqrMagnitude > 0.2f && !surgery.Holding) selected = over;

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    pressedAt = at;
                    pressedTime = Time.unscaledTime;
                    fromCard = turning = false;
                    if (over >= 0)
                    {
                        selected = over;
                        var it = items[over];
                        if (it.graft != null && !IsFitted(it.graft) && !surgery.Busy)
                        {
                            surgeryNote = null;
                            surgery.PickUp(it.graft);
                            fromCard = surgery.Holding;
                        }
                        else if (it.cycle != null) { if (ui.x > itemRects[over].x + 92f) it.cycle(ui.x < itemRects[over].x + 140f ? -1 : 1); }
                        else { Press(over); return; }
                    }
                    else if (ui.x > ListLeft + ListWidth && !surgery.Grab(cam, at)) turning = true;
                }
                if (turning && mouse.leftButton.isPressed) surgery.Drag(new Vector2(mouse.delta.ReadValue().x, mouse.delta.ReadValue().y));
                if (mouse.rightButton.isPressed) surgery.Drag(mouse.delta.ReadValue());
                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    turning = false;
                    // A click on a card, without carrying it anywhere, does the whole thing.
                    if (fromCard && Time.unscaledTime - pressedTime < 0.3f && (at - pressedAt).sqrMagnitude < 400f)
                    {
                        var graft = surgery.Held;
                        surgery.PutBack();
                        if (graft != null) surgery.AutoFit(graft);
                    }
                    else surgery.Release();
                    fromCard = false;
                }
            }

            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.rightStick.ReadValue();
                if (stick.sqrMagnitude > 0.04f) surgery.Spin(stick, dt);
                if (pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame) { SwitchPatient(); return; }
            }
            // Not with the E that opened the table.
            if (shownFor > 0.2f && Keyboard.current is { } k && (k.tabKey.wasPressedThisFrame || k.qKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame)) { SwitchPatient(); return; }

            int move = NavigatePress();
            if (move != 0) MoveSelection(move);
            if (screen == Screen.Surgery && input.SubmitPressed) Press(selected);
            if (screen == Screen.Surgery) surgery.Tick(dt, cam, at);
        }

        // 1 up, 2 down, 3 left, 4 right, with the same repeat as the other menus. 0: nothing.
        int NavigatePress()
        {
            Vector2 nav = input.Navigate;
            int dir = 0;
            if (Mathf.Abs(nav.y) >= cfg.stickThreshold && Mathf.Abs(nav.y) >= Mathf.Abs(nav.x)) dir = nav.y > 0 ? 1 : 2;
            else if (Mathf.Abs(nav.x) >= cfg.stickThreshold) dir = nav.x > 0 ? 4 : 3;
            if (dir != heldDir) { heldDir = dir; repeatIn = cfg.repeatDelay; return dir; }
            if (dir == 0 || (repeatIn -= Time.unscaledDeltaTime) > 0f) return 0;
            repeatIn = cfg.repeatInterval;
            return dir;
        }

        // To the nearest card or button that way. Left and right on the frame row change the frame.
        void MoveSelection(int dir)
        {
            if (selected < 0 || selected >= itemRects.Count) { selected = 0; return; }
            if (dir >= 3 && items[selected].cycle != null) { items[selected].cycle(dir == 4 ? 1 : -1); return; }
            Vector2 from = itemRects[selected].center, way = dir switch { 1 => Vector2.down, 2 => Vector2.up, 3 => Vector2.left, _ => Vector2.right };
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < itemRects.Count; i++)
            {
                if (i == selected) continue;
                Vector2 to = itemRects[i].center - from;
                float along = Vector2.Dot(to, way);
                if (along < 8f) continue;
                float cost = along + 2.2f * Mathf.Abs(Vector2.Dot(to, new Vector2(way.y, -way.x)));
                if (cost < bestCost) { bestCost = cost; best = i; }
            }
            if (best < 0) return;
            selected = best;
            Cue?.Invoke(GameAudio.UiCue.Navigate);
        }

        // ---------- drawing ----------

        const float CardWide = 104f, CardTall = 104f, CardGap = 8f, MountName = 118f;

        // Where every item goes, in the menu's own units. Shared by drawing and the mouse.
        void LayOutSurgery()
        {
            surgeryScale = UnityEngine.Screen.height / ReferenceHeight;
            itemRects.Clear();
            float y = Joining ? 190f : 208f, x = ListLeft;
            string mount = null;
            float buttonsY = ReferenceHeight - 72f;
            int tail = 0;
            for (int i = items.Count - 1; i >= 0 && items[i].graft == null && items[i].cycle == null; i--) tail++;
            if (Joining) tail = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.graft != null)
                {
                    if (it.mount.id != mount)
                    {
                        if (mount != null) y += CardTall + CardGap;
                        mount = it.mount.id;
                        x = ListLeft + MountName;
                    }
                    itemRects.Add(new Rect(x, y, CardWide, CardTall));
                    x += CardWide + CardGap;
                }
                else if (i >= items.Count - tail) itemRects.Add(new Rect(ListLeft, buttonsY - (items.Count - i) * 44f, 420f, 40f));
                else if (it.cycle != null && i > 0 && items[i - 1].cycle != null) itemRects.Add(new Rect(ListLeft + 410f, y - 48f, 420f, 40f));   // the gun, beside the frame
                else { itemRects.Add(new Rect(ListLeft, y, it.cycle != null ? 392f : 420f, 40f)); y += 48f; }
            }
        }

        void DrawSurgery(float w, float appear)
        {
            if (surgery == null) return;
            rowStyle ??= new GUIStyle(itemStyle) { fontSize = cfg.itemSize - 8, wordWrap = false };
            lineStyle ??= new GUIStyle(smallStyle) { wordWrap = false };
            noteStyle ??= new GUIStyle(smallStyle) { wordWrap = true };
            cardStyle ??= new GUIStyle(smallStyle) { fontSize = cfg.cardNameSize, alignment = TextAnchor.LowerCenter, wordWrap = true };
            LayOutSurgery();
            var old = GUI.color;
            GUI.color = new Color(cfg.backdrop.r, cfg.backdrop.g, cfg.backdrop.b, 0.92f * appear);
            GUI.DrawTexture(new Rect(0, 0, ListLeft + ListWidth + 160f, ReferenceHeight), FadeTexture(false));
            GUI.color = old;

            float x = ListLeft;
            bool body = surgery.Mode == SurgeryStage.Patient.Body;
            if (Joining) Shadowed(new Rect(x, 36f, 900, 70), "Surgery table", statStyle, WithAlpha(cfg.accent, appear));
            else
            {
                // Two patients, and the same tabs as the book.
                MakePanelArt();
                void Turn_() { if (surgery != null) SwitchPatient(); }
                DrawTabs(new (string, string, bool, Action)[] { ("Pip", null, !body, Turn_), ("You", null, body, Turn_) }, ListLeft - 20f, ListWidth + 40f, appear);
                Shadowed(new Rect(ListLeft + ListWidth + 60f, 22f, 700f, 50f), Testing ? "Practice range" : "Surgery table", rowStyle, WithAlpha(cfg.accent, appear));
            }
            string sub = Joining ? "Be brave, Pip! Drag him onto the chassis. Try not to look him in the eye."
                : Testing ? "Try any part. Nothing is saved until you choose to keep it."
                : body ? "Drag a part onto yourself. Grab one and pull to rip it out."
                : "Drag a part onto Pip. Grab one and pull to rip it off.";
            Shadowed(new Rect(x, Joining ? 110f : 92f, 1000, 40), sub, lineStyle, WithAlpha(cfg.dimText, appear));
            if (!Joining)
            {
                int load = Surgery.Load(NowFitted, campaignCfg, body), room = Room(NowFitted, body);
                Shadowed(new Rect(x, 134f, 900, 40), $"Room used: {load} of {room} {(body ? "stability" : "biomass")}", lineStyle, WithAlpha(load > room ? BadColour : cfg.text, appear));
                var bar = new Rect(x + 4f, 176f, 420f, 8f);
                Fill(bar, new Color(1f, 1f, 1f, 0.15f * appear));
                Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(load / Mathf.Max(1f, room)), bar.height), WithAlpha(load > room ? BadColour : cfg.gold, appear));
            }

            string mount = null;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var r = itemRects[i];
                bool sel = i == selected && !surgery.Holding;
                if (it.graft != null)
                {
                    if (it.mount.id != mount)
                    {
                        mount = it.mount.id;
                        Shadowed(new Rect(ListLeft, r.y + 32f, MountName, 40f), MountTitle(it.mount), lineStyle, WithAlpha(cfg.text, appear));
                    }
                    DrawCard(r, it.graft, sel, appear);
                    continue;
                }
                if (sel)
                {
                    Tinted(new Rect(r.x - 14f, r.y, r.width, r.height), FadeTexture(false), new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, 0.32f * appear));
                    Fill(new Rect(r.x - 14f, r.y, 5f, r.height), WithAlpha(cfg.gold, appear));
                }
                string label = it.cycle != null ? $"{it.label}   <  {it.value()}  >" : it.label;
                Shadowed(new Rect(r.x, r.y - 2f, 640f, 52f), label, rowStyle, WithAlpha(sel ? cfg.text : cfg.dimText, appear));
            }

            if (!string.IsNullOrEmpty(surgeryNote))
            {
                const float noteW = 760f;
                float noteH = noteStyle.CalcHeight(new GUIContent(surgeryNote), noteW), noteX = ListLeft + ListWidth + 60f;
                Fill(new Rect(noteX - 16f, ReferenceHeight - 150f, noteW + 32f, noteH + 20f), new Color(cfg.backdrop.r, cfg.backdrop.g, cfg.backdrop.b, 0.8f * appear));
                Plain(new Rect(noteX, ReferenceHeight - 140f, noteW, noteH), surgeryNote, noteStyle, WithAlpha(surgeryNoteBad ? BadColour : cfg.accent, appear));
            }

            if (!surgery.Holding && !surgery.Busy && !Joining && selected >= 0 && selected < items.Count)
            {
                if (items[selected].graft != null) DrawGraftDetails(items[selected].graft, w - DetailsWide - 50f, 60f, appear);
                else if (items[selected].label == "Gun") DrawPatternDetails(w - DetailsWide - 50f, 60f, appear);
                else if (items[selected].cycle != null) DrawFrameDetails(w - DetailsWide - 50f, 60f, appear);
            }

            Fill(new Rect(0f, ReferenceHeight - 58f, w, 58f), new Color(0.03f, 0.01f, 0.03f, 0.7f * appear));
            var hints = Buttons.Pad ? new List<(string, string)> { (Buttons.Name(Act.Submit), Joining ? "Join them" : "Fit or remove"), ("Right stick", "Turn") }
                : Joining ? new List<(string, string)> { ("Drag", "Pip onto the chassis") }
                : new List<(string, string)> { ("Drag", "Attach, rip or turn"), ("Click", "Fit or remove") };
            hints.Add((Buttons.Name(Act.Back), "Leave"));
            MakePanelArt();
            Hints(ListLeft, ReferenceHeight - 44f, appear, hints);
        }

        // "Your legs" is just "Legs" on this screen.
        static string MountTitle(GraftMount m)
        {
            string s = m.displayName.StartsWith("Your ") ? m.displayName[5..] : m.displayName;
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;
        }

        // A picture of the part, its name, and whether it's on, off or still out of reach.
        void DrawCard(Rect r, GraftConfig graft, bool sel, float appear)
        {
            bool fitted = IsFitted(graft);
            int owned = Testing ? graft.MaxRank : Surgery.OwnedRank(Session.Character, graft, campaignCfg);
            bool gone = fitted || surgery.Held == graft;   // it's on the patient or in your hand, so the tray is empty
            var edge = sel ? cfg.accent : fitted ? new Color(0.75f, 0.12f, 0.16f) : new Color(1f, 1f, 1f, 0.18f);
            Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), WithAlpha(edge, edge.a * appear));
            Fill(r, new Color(0.1f, 0.06f, 0.09f, appear));
            var old = GUI.color;
            float dim = gone ? 0.22f : !Testing && Surgery.OnHusk(Session.Character, graft.id) ? 0.3f : owned > 0 ? 1f : 0.35f;
            GUI.color = new Color(dim, dim, dim, appear);
            if (surgery.Icon(graft) is { } picture) GUI.DrawTexture(r, picture, ScaleMode.ScaleAndCrop);
            GUI.color = old;
            float nameTall = cardStyle.CalcHeight(new GUIContent(graft.displayName), r.width - 2f);
            Fill(new Rect(r.x, r.yMax - nameTall - 2f, r.width, nameTall + 2f), new Color(0.05f, 0.02f, 0.04f, 0.72f * appear));
            Plain(new Rect(r.x + 1f, r.yMax - nameTall - 1f, r.width - 2f, nameTall), graft.displayName, cardStyle, WithAlpha(owned > 0 ? cfg.text : cfg.dimText, appear));
            bool onHim = !Testing && Surgery.OnHusk(Session.Character, graft.id);
            string corner = onHim ? "LOST" : fitted ? "FITTED " + Roman(NowFitted.Get(graft.mount).rank)
                : owned > 0 ? Roman(owned)
                : $"{Session.Character.Research(CampaignSession.SpeciesOf(graft.species))}/{campaignCfg.researchForRank[0]}";
            Plain(new Rect(r.x + 5f, r.y + 2f, r.width - 8f, 24f), corner, new GUIStyle(cardStyle) { alignment = TextAnchor.UpperLeft }, WithAlpha(fitted || onHim ? BadColour : cfg.accent, appear));
        }

        GUIStyle rowStyle, lineStyle, noteStyle, cardStyle;
        static readonly Color BadColour = new(1f, 0.5f, 0.42f);

        // What the selected card or frame is about, in its own panel on the right.
        const float DetailsWide = 400f;

        float DetailsPanel(float x, float y, float tall, string title, float appear)
        {
            Fill(new Rect(x - 24f, y - 20f, DetailsWide + 48f, tall), new Color(cfg.backdrop.r, cfg.backdrop.g, cfg.backdrop.b, 0.72f * appear));
            Shadowed(new Rect(x, y, DetailsWide, 50f), title, rowStyle, WithAlpha(cfg.accent, appear));
            return y + 56f;
        }

        void DrawFrameDetails(float x, float y, float appear)
        {
            var f = campaignCfg.Frame(NowFitted.frame);
            if (f == null) return;
            string text = $"{f.summary}\n\n{(string.IsNullOrEmpty(f.ruleText) ? "" : f.ruleText + "\n\n")}Carries {Surgery.Room(Session?.Character, f.id, campaignCfg, false)} biomass.";
            float tall = noteStyle.CalcHeight(new GUIContent(text), DetailsWide);
            y = DetailsPanel(x, y, tall + 100f, f.displayName, appear);
            Plain(new Rect(x, y, DetailsWide, tall), text, noteStyle, WithAlpha(cfg.text, appear));
        }

        void DrawPatternDetails(float x, float y, float appear)
        {
            var p = campaignCfg.Pattern(NowFitted.pattern);
            if (p == null) return;
            string text = p.summary;
            foreach (var other in campaignCfg.patterns)
                if (other != p) text += Surgery.PatternOwned(Session.Character, other, campaignCfg) ? $"\n\nYou also have the {other.displayName}." : $"\n\n{other.hint}";
            float tall = noteStyle.CalcHeight(new GUIContent(text), DetailsWide);
            y = DetailsPanel(x, y, tall + 100f, p.displayName, appear);
            Plain(new Rect(x, y, DetailsWide, tall), text, noteStyle, WithAlpha(cfg.text, appear));
        }

        // What the part does at every rank, what it costs and how to earn it.
        readonly List<(string text, Color colour)> detailLines = new();

        void DrawGraftDetails(GraftConfig g, float x, float y, float appear)
        {
            detailLines.Clear();
            detailLines.Add((g.summary, cfg.text));
            int have = Session.Character.Research(CampaignSession.SpeciesOf(g.species));
            bool body = campaignCfg.Mount(g.mount)?.body ?? false;
            var fitted = NowFitted.Get(g.mount);
            int now = fitted != null && fitted.graftId == g.id ? fitted.rank : BestRank(g);
            for (int r = 1; r <= g.MaxRank; r++)
            {
                int need = Surgery.ResearchNeeded(Session.Character, g, r, campaignCfg);
                string state = need > 0 ? $"needs {have + need} {g.species.displayName} research, you have {have}" : "unlocked";
                detailLines.Add(($"{Roman(r)}  {g.RankText(r)}   ({g.Cost(r)} {(body ? "stability" : "biomass")}, {state})", r == now ? cfg.accent : cfg.dimText));
            }
            string species = CampaignSession.SpeciesOf(g.species), name = g.species.displayName;
            if (!Session.KnowsOrdinary(species))
                detailLines.Add(($"Killing a {name} gives {campaignCfg.researchPerKill}, and eating it {campaignCfg.researchPerEat} more.{(campaignCfg.researchOrdinaryUntil > 0 ? $" Ordinary ones stop teaching you at {campaignCfg.researchOrdinaryUntil}." : "")}", cfg.dimText));
            if (campaignCfg.hunts != null && have < campaignCfg.researchForRank[^1])
            {
                // What's left to do about it, the next thing first.
                var trial = campaignCfg.hunts.species.Find(h => h.species == g.species);
                if (trial != null && !Session.HasReceipt(CampaignSession.TrialKey(species)))
                    detailLines.Add((Session.TrialOpen(species) ? $"Trial: {CampaignSite.TrialText(trial)}. Worth {campaignCfg.hunts.pays}." : $"Its trial opens at {campaignCfg.hunts.opensAt}, and is worth {campaignCfg.hunts.pays}.", cfg.accent));
                if (campaignCfg.hunts.elderPays > 0 && !Session.HadElder(species)) detailLines.Add(($"Its elder is worth {campaignCfg.hunts.elderPays}, once.", cfg.accent));
                detailLines.Add(($"A job from the wanted board is worth {campaignCfg.hunts.wantedPays}, as often as you like.", cfg.dimText));
            }
            // What everybody out there will make of it.
            if (mapSite != null && mapSite.FearOf(With(g, now)) > mapSite.FearOf(NowFitted) && campaignCfg.threat.fears[mapSite.FearOf(With(g, now))] is { } more)
                detailLines.Add(($"Wear this and they'll fear you more: {more.atOnce} will attack at a time{(more.party > 0 ? ", and hunting parties will come for you" : "")}.", BadColour));

            float tall = 90f;
            foreach (var (text, _) in detailLines) tall += noteStyle.CalcHeight(new GUIContent(text), DetailsWide) + 8f;
            y = DetailsPanel(x, y, tall, g.displayName, appear);
            foreach (var (text, colour) in detailLines)
            {
                float h = noteStyle.CalcHeight(new GUIContent(text), DetailsWide);
                Plain(new Rect(x, y, DetailsWide, h), text, noteStyle, WithAlpha(colour, appear));
                y += h + 8f;
            }
        }
    }
}
