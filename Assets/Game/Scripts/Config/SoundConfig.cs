using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>One sound: a set of variations, one picked at random (never the same one twice in a row).</summary>
    [Serializable]
    public class SoundSet
    {
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.8f;
        [Tooltip("Random pitch, plus or minus this much (0.05 = 5%).")]
        public float pitchJitter = 0.04f;
        [Tooltip("Pitch before the jitter.")]
        public float pitch = 1f;
        [Tooltip("Played in the world (quieter with distance) rather than flat, like UI and the player's own sounds.")]
        public bool spatial;
        [Tooltip("Seconds before this sound can start again. Stops a horde from turning it into noise.")]
        public float minGap = 0.05f;
        [Tooltip("How many of this sound can play at once.")]
        public int maxVoices = 3;

        public bool IsEmpty => clips == null || clips.Length == 0;
    }

    /// <summary>Footsteps for one kind of ground, and which colliders count as it.</summary>
    [Serializable]
    public class SurfaceSounds
    {
        public string name;
        [Tooltip("A collider whose name (or a parent's) contains one of these, ignoring case, is this surface.")]
        public string[] keywords;
        public SoundSet walk = new(), run = new(), land = new(), scuff = new();
    }

    /// <summary>What a family sounds like.</summary>
    [Serializable]
    public class FamilySounds
    {
        public EnemyFamilyConfig family;
        [Tooltip("As it winds up to bite.")]
        public SoundSet attack = new();
        [Tooltip("As a hop starts (hoppers only).")]
        public SoundSet hop = new();
    }

    [CreateAssetMenu(menuName = "Roguelike/Sound Config")]
    public class SoundConfig : ScriptableObject
    {
        [Header("Mixing")]
        [Tooltip("Sound effect voices at once. The oldest is cut when they run out.")]
        public int voices = 32;
        [Tooltip("World sounds are full volume inside this distance, metres.")]
        public float minDistance = 4f;
        [Tooltip("World sounds fade to silence at this distance, and aren't started past it.")]
        public float maxDistance = 45f;
        [Tooltip("Enemy wind-ups and hops are only listened for this close to the player.")]
        public float creatureHearing = 22f;

        [Header("Ambience")]
        public AudioClip menuAmbience;
        public AudioClip runAmbience;
        [Range(0f, 1f)] public float ambienceVolume = 0.6f;
        [Tooltip("Seconds to cross-fade between beds.")]
        public float ambienceFade = 2f;

        [Header("Footsteps")]
        public List<SurfaceSounds> surfaces = new();
        [Tooltip("Surface used when the ground matches no keywords.")]
        public int defaultSurface;
        [Tooltip("At or above this speed (m/s) footsteps use the run set.")]
        public float runSpeed = 5f;
        [Tooltip("Landings faster than this (m/s) play the land set.")]
        public float landMinFallSpeed = 4f;
        [Tooltip("Dashes and slides scuff the ground.")]
        public bool scuffOnDash = true;

        [Header("Scavenger")]
        public SoundSet jump = new();
        public SoundSet airJump = new();
        public SoundSet dash = new();
        public SoundSet slide = new();
        public SoundSet hurt = new();
        [Tooltip("Gear rattle mixed in now and then while running.")]
        public SoundSet gear = new();
        [Tooltip("Chance per footstep of a gear rattle.")]
        [Range(0f, 1f)] public float gearChance = 0.15f;

        [Header("Pip")]
        public SoundSet shot = new();
        public SoundSet swallow = new();
        public SoundSet bite = new();
        public SoundSet tongueOut = new();
        public SoundSet tongueLatch = new();
        public SoundSet tongueRetract = new();
        public SoundSet hungry = new();
        public SoundSet angry = new();
        public SoundSet chirp = new();
        [Tooltip("Seconds between Pip's idle noises (random in range).")]
        public Vector2 chatterInterval = new(9f, 18f);
        [Tooltip("From this hunger stage on, Pip's idle noises are angry instead of chirps.")]
        public int angryFromStage = 3;

        [Header("Hits and deaths")]
        public SoundSet fleshHit = new();
        [Tooltip("Hits on armoured creatures (damage taken below 1).")]
        public SoundSet armourHit = new();
        public SoundSet wallHit = new();
        public SoundSet enemyDeath = new();
        public SoundSet ricochet = new();

        [Header("Creatures")]
        public List<FamilySounds> families = new();
        public SoundSet fuseLit = new();
        public SoundSet explosion = new();
        public SoundSet elderSlam = new();

        [Header("Mutations")]
        public SoundSet mutationGain = new();
        public SoundSet crabSnap = new();
        public SoundSet spineBurst = new();
        public SoundSet venomPuddle = new();
        public SoundSet sporeDrop = new();
        public SoundSet shockBolt = new();
        public SoundSet shieldHit = new();
        public SoundSet shieldBreak = new();
        public SoundSet needleVolley = new();
        public SoundSet groundSlam = new();

        [Header("Surgery")]
        public SoundSet surgeryPick = new();
        public SoundSet surgerySlam = new();
        public SoundSet surgeryStaple = new();
        public SoundSet surgeryStretch = new();
        public SoundSet surgeryRip = new();
        [Tooltip("Pip (or the scavenger) screaming, and whimpering in between.")]
        public SoundSet surgeryScream = new();
        public SoundSet surgeryWhimper = new();
        public SoundSet surgeryRefuse = new();

        [Header("Interface")]
        public SoundSet uiNavigate = new();
        public SoundSet uiConfirm = new();
        public SoundSet uiBack = new();
        public SoundSet uiPause = new();
        public SoundSet runStart = new();
        public SoundSet runEnd = new();
    }
}
