using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Top-level config. The Bootstrap reads everything through this asset.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        public PlayerConfig player;
        public CameraConfig camera;
        public ArenaConfig arena;
        public GunConfig gun;
        public HordeConfig horde;
        public SpawnerConfig spawner;
        [Tooltip("Optional. Main mode: families live in dens across the map and wake when they see or hear the player. Empty = everything spawns around the player and hunts them.")]
        public TerritoryConfig territory;
        [Tooltip("Optional. Kills drop morsels the gun must slurp up to eat. Empty = every kill counts as eaten straight away.")]
        public EatingConfig eating;
        [Tooltip("Optional. Leave empty for no sparks, shake, flashes or kicks.")]
        public FeelConfig feel;
        [Tooltip("Optional. Blood and chunks. Empty = a clean game.")]
        public GoreConfig gore;
        [Tooltip("Optional. The look: toon shading, sky, ground, scenery, post-processing. Empty = plain stage 1 look.")]
        public VisualConfig visual;
        [Tooltip("Versions of the look to flip between while playing (F2, or Look in Settings). The first is what a new player gets; the map's own look is always there too.")]
        public List<LookStyle> looks = new();
        [Tooltip("Optional. A hand-built map to play on instead of the flat square arena.")]
        public MapConfig map;
        [Tooltip("The campaign mode. Optional: without it the menu only offers survival.")]
        public CampaignConfig campaign;
        [Tooltip("Optional. The party games (Multiplayer on the main menu). They need the campaign's config too, for its parts and characters.")]
        public PartyConfig party;
        [Tooltip("Optional. Settings for the pacing bot and the F11 debug autopilot.")]
        public BotConfig bot;
        [Tooltip("Optional. Main menu, pause menu, settings and run-over screen. Empty = straight into the run, R restarts.")]
        public MenuConfig menu;
        [Tooltip("Optional. The scene behind the main menu. Empty: the camera circles the player instead.")]
        public MenuStageConfig menuStage;
        [Tooltip("Every sound in the game. Optional: without it the game is silent.")]
        public SoundConfig sound;
        [Tooltip("Every enemy family in the game. Order sets the HUD order.")]
        public List<EnemyFamilyConfig> families = new();

        [Header("Mutations")]
        public TongueMutationConfig tongue;
        public BombSacsMutationConfig bombSacs;
        public CrabPlatesMutationConfig crabPlates;
        public TongueBombComboConfig tongueBombCombo;
        [Tooltip("Optional. Leave empty to play without it.")]
        public PufferSpikesMutationConfig pufferSpikes;
        [Tooltip("Optional. Leave empty to play without it.")]
        public ShockTentacleMutationConfig shockTentacle;
        [Tooltip("Optional. Leave empty to play without it.")]
        public SporeCapMutationConfig sporeCap;
        [Tooltip("Optional. Leave empty to play without it.")]
        public VenomSacsMutationConfig venomSacs;
        public SnailShellMutationConfig snailShell;
        public RazorWingsMutationConfig razorWings;
        public CactusThornsMutationConfig cactusThorns;
        public SandwormJawsMutationConfig sandwormJaws;
        public StonePlatesMutationConfig stonePlates;

        [Tooltip("Pip's hunger stages. Leave empty for a gun that always obeys.")]
        public HungerConfig hunger;
    }
}
