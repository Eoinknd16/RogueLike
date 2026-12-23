using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum VaultKind { Lung, Nursery, Shade, Spill, Rings, Choir, Mail }

    /// <summary>One room behind a door: which puzzle it holds and what it gives.</summary>
    [Serializable]
    public class VaultDef
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        [Tooltip("The empty in the middle of the room.")]
        public string marker;
        [Tooltip("The empty over the plinth.")]
        public string rewardMarker;
        public VaultKind kind;
        [Tooltip("Shown on the way in.")]
        public string hint;
        [Tooltip("The keepsake on the plinth (its ID in Levels), if there is one.")]
        public string keepsake;
        [Tooltip("A specimen as well.")]
        public EnemyFamilyConfig specimen;
        public Color light = new(1f, 0.8f, 0.4f);
    }

    /// <summary>The numbers behind the vault rooms' puzzles.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Vault Config")]
    public class VaultConfig : ScriptableObject
    {
        public List<VaultDef> rooms = new();
        [Tooltip("The part of a room the puzzle is in: half its width, and how far it runs behind and before the middle marker, metres. +Z is the door.")]
        [Min(1)] public float halfWidth = 9.5f, behind = 13f, before = 4f;
        [Tooltip("Seconds after the player leaves before it all starts over.")]
        [Min(0)] public float resetSeconds = 3f;
        [Min(0)] public float takeReach = 2.6f;

        [Header("Lung Room: breathe out, breathe in")]
        [Min(0.5f)] public float breathSeconds = 4.4f;
        [Min(0)] public float sporeDamage = 5f, sporeEvery = 0.5f;
        [Min(0.5f)] public float pocketRadius = 1.9f;
        [Min(1)] public int fanHits = 3;

        [Header("Nursery: the brood")]
        public EnemyFamilyConfig broodFamily;
        public int[] broodWaves = { 4, 6, 8 };
        [Min(0)] public float waveRest = 1.6f;

        [Header("The Cask: turning light")]
        [Min(1)] public int beams = 3;
        [Tooltip("Half a beam's width, and how fast they turn, degrees.")]
        [Range(1, 60)] public float beamHalf = 15f;
        [Min(0)] public float beamTurn = 34f, beamFlip = 7.5f, beamReach = 10.5f;
        [Min(0)] public float beamDamage = 9f, beamEvery = 0.35f;
        public EnemyFamilyConfig shadeAmbush;

        [Header("Spill Room: charged water")]
        [Min(0.2f)] public float pulseEvery = 2.7f;
        [Min(0.5f)] public float pulseSpeed = 8.5f, pulseReach = 15f;
        [Tooltip("Feet higher than this are over it, metres.")]
        [Min(0)] public float pulseHeight = 0.3f;
        [Min(0)] public float pulseDamage = 14f;
        [Min(1)] public int chains = 4, chainHits = 3;

        [Header("Bone Choir: the tune")]
        public int[] tune = { 3, 4, 5 };
        [Min(0.1f)] public float noteSeconds = 0.6f;
        [Tooltip("Pitch of each tooth, left to right.")]
        public float[] pitches = { 0.67f, 0.75f, 0.84f, 1f, 1.12f };

        [Header("Furnace Mail: the canister")]
        [Tooltip("Seconds it takes to overheat, and to cool in a pool.")]
        [Min(0.5f)] public float heatSeconds = 6.5f, coolSeconds = 1.6f;
        [Range(0.1f, 1)] public float carryPace = 0.52f;
        [Min(0)] public float burnDamage = 18f;
        [Min(0.5f)] public float poolRadius = 1.9f;
        public EnemyFamilyConfig mailThieves;
        [Min(0)] public int thieves = 3;

        [Header("Looks")]
        [Tooltip("Beams, pools and marks on the floor.")]
        public Shader lightSheet;
        public PrefabModel fan;
        public GameObject fanBlades;
        public PrefabModel tooth, ring, canister, parcel, lamp;
        public Color spores = new(0.55f, 0.9f, 0.4f, 0.5f), calm = new(0.7f, 0.95f, 1f), beam = new(1f, 0.85f, 0.45f, 0.4f), charge = new(0.4f, 0.9f, 1f), hot = new(1f, 0.35f, 0.1f);

        [Header("Sounds")]
        public SoundSet note;
        public SoundSet wrong, right, solved, hit, breath, burn, zap, turn, lift;
    }
}
