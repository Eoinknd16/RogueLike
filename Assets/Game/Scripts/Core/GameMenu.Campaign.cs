using System;
using Roguelike.Campaign;

namespace Roguelike
{
    /// <summary>The campaign's part of the main menu: continue, or start again with a chosen character.</summary>
    public partial class GameMenu
    {
        Action<string> previewHero;
        string shownHero;

        CharacterRecord savedCharacter;

        // The campaign in use, or the latest on disk without opening it.
        CharacterRecord FindSaved() =>
            GameSession.Campaign != null ? GameSession.Campaign.Character
            : campaignCfg != null ? CampaignSession.Latest(SaveStore.Default(campaignCfg.saveFolder)) : null;

        void OpenCampaign()
        {
            shownHero = null;
            if (campaignCfg.heroes.Count == 0) { StartMode(GameMode.Campaign); return; }
            savedCharacter = FindSaved();
            Show(savedCharacter != null ? Screen.Campaign : Screen.Heroes);
        }

        // The highlighted character stands in the menu scene; the saved one, when choosing what to do.
        void PreviewSelectedHero()
        {
            string id = shownHero;
            if (screen == Screen.Campaign) id = campaignCfg.Hero(savedCharacter?.heroId)?.id;
            else if (selected >= 0 && selected < campaignCfg.heroes.Count) id = campaignCfg.heroes[selected].id;
            if (id == null || id == shownHero) return;
            shownHero = id;
            previewHero?.Invoke(id);
        }

        void LeaveHeroes()
        {
            previewHero?.Invoke(null);
            screen = Screen.Main;
            restart();   // the menu's own character comes back
        }

        void StartNewCampaign(string heroId)
        {
            GameSession.Campaign?.Save();
            GameSession.EndPractice(resume: false);
            GameSession.Testing = false;
            GameSession.Campaign = CampaignSession.Create(SaveStore.Default(campaignCfg.saveFolder), campaignCfg, heroId);
            EnterCampaign();
        }

        /// <summary>For testing: the world again, with whatever campaign is in use now.</summary>
        public void Reenter() => EnterCampaign();

        // Always a fresh world: the character on show may not be the one it was built with.
        void EnterCampaign()
        {
            previewHero?.Invoke(null);
            GameSession.Mode = GameMode.Campaign;
            Cue?.Invoke(GameAudio.UiCue.RunStart);
            screen = Screen.Playing;
            restart();
        }
    }
}
