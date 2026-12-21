using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>A visible part a mutation adds to the gun once it reaches a level.</summary>
    [Serializable]
    public struct MutationPart
    {
        [Tooltip("The part appears from this mutation level on (1-based).")]
        [Min(1)] public int level;
        [Tooltip("The part is removed above this level, e.g. to swap in a bigger version. 0 = stays forever.")]
        [Min(0)] public int lastLevel;
        [Tooltip("Name of a mesh object inside the gun model (e.g. Jaw_Mesh) that's hidden until this level. " +
                 "When set and found, it's used instead of the socket, model and shape below.")]
        public string bodyModule;
        [Tooltip("Gun socket the part snaps onto. Must match a socket name in GunConfig.")]
        public string socket;
        [Tooltip("Placeholder shape. Offset is relative to the socket.")]
        public PartDef part;
        [Tooltip("Optional real model, placed relative to the socket. Replaces the placeholder shape.")]
        public PrefabModel model;
        [Tooltip("Bones in the gun model that carry this part (e.g. BombSacs). Built-in module meshes are skinned, " +
                 "so their growth and motion go on these bones. Leave empty for socket parts, which move as a whole.")]
        public string[] bones;
        [Tooltip("Extra size for each mutation level above the one the part appears at. 0.25 = a quarter bigger per level.")]
        [Min(0)] public float growthPerLevel;
        [Tooltip("How the part moves on its own, so it reads as alive.")]
        public PartMotion motion;
    }

    /// <summary>Procedural life on a mutation part: breathing, swaying and flinching when it acts.</summary>
    [Serializable]
    public struct PartMotion
    {
        [Tooltip("Breathing: share of its size it swells by, and breaths per second.")]
        [Min(0)] public float pulse;
        [Min(0)] public float pulseRate;
        [Tooltip("Sway: degrees it rocks either way about Sway Axis (its own local axis), and swings per second.")]
        [Min(0)] public float sway;
        [Min(0)] public float swayRate;
        public Vector3 swayAxis;
        [Tooltip("How hard it bristles on each shot, as a share of its size. Springs back on the gun's part spring.")]
        [Min(0)] public float fireKick;
        [Tooltip("How hard it flinches when its mutation acts (a claw snap, a bolt, a spore drop).")]
        [Min(0)] public float actionKick;
    }

    /// <summary>
    /// Shared settings for every mutation: which family feeds it, the eaten counts that
    /// unlock each level, and the parts it adds to the gun. Behaviour lives in the subclasses.
    /// </summary>
    public abstract class MutationConfig : ScriptableObject
    {
        public string displayName;
        [Tooltip("Eating this family grows this mutation.")]
        public EnemyFamilyConfig family;
        [Tooltip("Eaten count needed for level 1, 2, 3... Must be increasing.")]
        public int[] thresholds = Array.Empty<int>();
        public List<MutationPart> parts = new();

        public int MaxLevel => thresholds.Length;

        /// <summary>Picks the value for a 1-based level from a per-level array, clamped to its ends.</summary>
        public static float PerLevel(float[] values, int level)
        {
            if (values == null || values.Length == 0 || level <= 0) return 0f;
            return values[Mathf.Min(level, values.Length) - 1];
        }
    }
}

