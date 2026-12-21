using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    [Serializable]
    public struct TerritoryEntry
    {
        public EnemyFamilyConfig family;
        [Tooltip("Dens in each of this family's territories.")]
        [Min(0)] public int dens;
        [Tooltip("Creatures living in each den, picked between these.")]
        [Min(0)] public int residentsMin;
        [Min(0)] public int residentsMax;
        [Tooltip("How far from its den a creature wanders while it's calm, metres.")]
        [Min(1)] public float denRadius;
    }

    /// <summary>
    /// Main mode: each family lives in its own part of the map, in dens. Creatures stay home until
    /// they see the player, hear a fight or get hurt, then the whole area swarms. Dens regrow.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Territory Config", fileName = "TerritoryConfig")]
    public class TerritoryConfig : ScriptableObject
    {
        [Header("Placement")]
        [Tooltip("A family's dens are spread within this distance of its territory's centre, metres. " +
                 "Territory centres are spread as far apart as the map allows.")]
        [Min(1)] public float territoryRadius = 45f;
        [Tooltip("Territories each family has. They're spread evenly over the whole map, so exploring keeps turning up more.")]
        [Min(1)] public int territoriesPerFamily = 3;
        [Tooltip("Dens are at least this far apart, metres.")]
        [Min(0)] public float minDenSpacing = 14f;
        [Tooltip("No den within this distance of where the player starts, metres.")]
        [Min(0)] public float safeRadius = 30f;
        [Tooltip("Random tries per den before it's skipped.")]
        [Min(1)] public int placementAttempts = 80;

        [Header("Waking up")]
        [Tooltip("A calm creature sees the player within this distance, if no rock or cliff is in the way, metres.")]
        [Min(0)] public float sightRange = 22f;
        [Tooltip("Eye height used for the line of sight, metres above the feet.")]
        [Min(0)] public float eyeHeight = 1.2f;
        [Tooltip("A creature that wakes up wakes every calm creature within this distance, and so on, so a whole den swarms, metres.")]
        [Min(0)] public float alertRadius = 12f;
        [Tooltip("Every shot wakes calm creatures within this distance of the player, metres.")]
        [Min(0)] public float shotNoiseRadius = 18f;

        [Header("Losing the player")]
        [Tooltip("An awake creature further than this from the player, metres, for Lose Seconds calms down and walks home.")]
        [Min(0)] public float loseRange = 70f;
        [Min(0)] public float loseSeconds = 8f;

        [Header("Calm")]
        [Tooltip("Wandering speed as a share of the family's normal speed.")]
        [Range(0, 1)] public float wanderSpeed = 0.35f;
        [Tooltip("Seconds a calm creature waits between wanders, picked between these.")]
        [Min(0)] public float wanderPauseMin = 1f;
        [Min(0)] public float wanderPauseMax = 4f;

        [Header("Regrowth")]
        [Tooltip("Each creature a den has lost comes back after this many seconds, metres.")]
        [Min(0.1f)] public float refillSeconds = 30f;
        [Tooltip("Dens only regrow while the player is further away than this, metres.")]
        [Min(0)] public float refillMinDistance = 40f;

        [Header("Hunters")]
        [Tooltip("The normal spawner still sends hunters that come for the player from out of view, at this share of its rate. 0 = only dens.")]
        [Min(0)] public float hunterRateScale = 0.3f;

        [Header("Elders")]
        [Tooltip("One elder per entry, in the heart of the furthest of its family's territories from the start. Elders don't regrow.")]
        public System.Collections.Generic.List<ElderDef> elders = new();
        [Tooltip("The boss health bar shows for an awake elder within this distance of the player, metres.")]
        [Min(0)] public float elderBarRange = 45f;
        [Tooltip("The ring that shows where an elder's slam will land.")]
        public Color slamWarningColor = new(1f, 0.25f, 0.15f);

        [Header("Feedback")]
        [Tooltip("Flash over a creature's head the moment it wakes up.")]
        public Color alertColor = new(1f, 0.85f, 0.2f);
        [Min(0)] public float alertFxSize = 0.6f;
        [Min(0.01f)] public float alertFxDuration = 0.3f;

        public List<TerritoryEntry> entries = new();
    }
}
