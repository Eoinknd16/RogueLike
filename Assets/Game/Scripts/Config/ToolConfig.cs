using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum ToolKind
    {
        [Tooltip("Stands Pip somewhere to shoot by himself.")] Legs,
        [Tooltip("Brings something to fight on their side.")] Whistle,
    }

    /// <summary>Something with a button of its own, won from a warden.</summary>
    [Serializable]
    public class ToolDef
    {
        [Tooltip("The keepsake it comes as (its ID in Levels).")]
        public string keepsake;
        public string displayName;
        public ToolKind kind;
        public PrefabModel model;
        [Tooltip("How long it lasts, and how long before it can be used again, seconds.")]
        [Min(0.1f)] public float seconds = 8f;
        [Min(0.1f)] public float rests = 18f;
        [Tooltip("Legs: how high he sits, metres.")]
        [Min(0)] public float high = 1.05f;
        [Tooltip("Legs: how far back his grip is from the middle of them, so it's his belly that's in the seat, metres.")]
        public float back = 0.34f;
        [Tooltip("Legs: how far in front of them he's stood, if there's nothing in the way, metres.")]
        [Min(0.6f)] public float ahead = 1.5f;
        [Tooltip("Whistle: what comes, how many, how big, and what each bite does.")]
        public EnemyFamilyConfig ally;
        [Range(1, 6)] public int many = 2;
        [Min(0.1f)] public float allyScale = 0.8f;
        [Min(0)] public float bite = 14f;
        [Tooltip("In a friend's world it can't bring anything, so it stuns what's this near instead, metres.")]
        [Min(0)] public float scatter = 8f;
        public Color color = Color.white;
        public SoundSet used = new();
    }

    /// <summary>The wardens' prizes that get used over and over.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Tools")]
    public class ToolConfig : ScriptableObject
    {
        public List<ToolDef> tools = new();
        [Tooltip("Pip comes back if they get this far from him, metres.")]
        [Min(1)] public float leash = 45f;

        public ToolDef Find(ToolKind kind) => tools.Find(t => t.kind == kind);
    }
}
