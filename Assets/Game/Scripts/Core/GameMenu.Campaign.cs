using System;
using System.Collections.Generic;
using Roguelike.Campaign;

namespace Roguelike
{
    /// <summary>The campaign's part of the main menu: carry on with one of your characters, or start another.</summary>
    public partial class GameMenu
    {
        Action<string> previewHero;
        string shownHero;

        CharacterRecord savedCharacter;
        List<CharacterRecord> saved = new();
        bool retiring;   // picking one to delete

        SaveStore Saves => SaveStore.Default(campaignCfg.saveFolder);

        // The campaign in use, or the latest on disk without opening it.
        CharacterRecord FindSaved() =>
            GameSession.Campaign != null && !GameSession.Testing ? GameSession.Campaign.Character
            : campaignCfg != null ? CampaignSession.Latest(Saves) : null;

        void OpenCampaign()
        {
            shownHero = null;
            retiring = false;
            if (campaignCfg.heroes.Count == 0) { StartMode(GameMode.Campaign); return; }
            if (!GameSession.Testing) GameSession.Campaign?.Save();
            saved = CampaignSession.All(Saves);
            Show(saved.Count > 0 ? Screen.Campaign : Screen.Heroes);
        }

        string HeroName(CharacterRecord c) => campaignCfg.Hero(c.heroId)?.displayName ?? c.displayName;

        // Who they are and how far they've got, in a couple of lines.
        string About(CharacterRecord c)
        {
            int minutes = (int)(c.playSeconds / 60.0);
            string time = minutes >= 60 ? $"{minutes / 60} h {minutes % 60} min" : $"{minutes} min";
            string who = $"{HeroName(c)}, level {c.level}. {time} played.";
            if (c.opening < OpeningStep.Joined) return who + (c.opening == OpeningStep.FoundPip ? "\nOn the way to the table with Pip." : "\nHasn't found Pip yet.");
            int dead = 0, all = campaignCfg.goals.bosses.Count;
            foreach (var b in campaignCfg.goals.bosses) if (c.receipts.Contains("warden/" + b.id) || c.receipts.Contains("hunt/" + b.id)) dead++;
            return $"{who}\nBosses beaten: {dead} of {all}. {c.kills} {(c.kills == 1 ? "kill" : "kills")}, {c.deaths} {(c.deaths == 1 ? "death" : "deaths")}.";
        }

        void BuildSavedItems()
        {
            foreach (var one in saved)
            {
                var c = one;
                Button($"{HeroName(c)}, level {c.level}", () => { if (retiring) AskToRetire(c); else CarryOn(c); }, About(c));
            }
            if (retiring) { Button("Cancel", () => { retiring = false; Refresh(); }); return; }
            Button("New character", () => Show(Screen.Heroes), "Starts the campaign from the beginning. The others stay as they are.");
            Button("Delete a character", () => { retiring = true; Refresh(); selected = 0; });
            Button("Back", LeaveSaved);
        }

        void CarryOn(CharacterRecord c)
        {
            if (GameSession.Campaign == null || GameSession.Testing || GameSession.Campaign.Character.characterId != c.characterId)
            {
                if (!GameSession.Testing) GameSession.Campaign?.Save();
                GameSession.EndPractice(resume: false);
                GameSession.Testing = false;
                GameSession.Campaign = CampaignSession.Load(Saves, campaignCfg, c.characterId);
                if (GameSession.Campaign == null) { OpenCampaign(); return; }
            }
            EnterCampaign();
        }

        void AskToRetire(CharacterRecord c) => Ask("Delete this character?", About(c), ("Delete", () =>
        {
            if (GameSession.Campaign != null && GameSession.Campaign.Character.characterId == c.characterId) GameSession.Campaign = null;
            Saves.Retire(c.characterId);
            OpenCampaign();
        }));

        // The highlighted character stands in the menu scene; the one that'd carry on, on the first page.
        void PreviewSelectedHero()
        {
            string id = screen switch
            {
                Screen.Campaign => selected >= 0 && selected < saved.Count ? campaignCfg.Hero(saved[selected].heroId)?.id : shownHero,
                Screen.Main => hasCampaign && savedCharacter != null ? campaignCfg.Hero(savedCharacter.heroId)?.id : null,
                _ => selected >= 0 && selected < campaignCfg.heroes.Count ? campaignCfg.heroes[selected].id : shownHero,
            };
            if (id == null || id == shownHero) return;
            shownHero = id;
            previewHero?.Invoke(id);
        }

        void LeaveSaved()
        {
            if (retiring) { retiring = false; Refresh(); return; }
            Return(Screen.Main);
        }
        void LeaveHeroes() => Return(saved.Count > 0 ? Screen.Campaign : Screen.Main);

        void StartNewCampaign(string heroId)
        {
            GameSession.Campaign?.Save();
            GameSession.EndPractice(resume: false);
            GameSession.Testing = false;
            GameSession.Campaign = CampaignSession.Create(Saves, campaignCfg, heroId);
            EnterCampaign();
        }

        /// <summary>For testing: the world again, with whatever campaign is in use now.</summary>
        public void Reenter() => EnterCampaign();

        // Always a fresh world: the character on show may not be the one it was built with.
        void EnterCampaign()
        {
            previewHero?.Invoke(null);
            shownHero = null;
            GameSession.Mode = GameMode.Campaign;
            Cue?.Invoke(GameAudio.UiCue.RunStart);
            screen = Screen.Playing;
            restart();
        }
    }
}
