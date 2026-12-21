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

