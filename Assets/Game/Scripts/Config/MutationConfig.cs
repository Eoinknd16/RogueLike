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
        [Tooltip("Slides this way (in the gun's space, no further than this) until it rests on the gun, for a part that would hang in the air on some of them. 0: stays at its socket.")]
        public Vector3 settle;
        [Tooltip("How far apart the part's feet are, across and along the gun, metres. The gun is felt for under each.")]
        public Vector2 feet;
        [Tooltip("For a model that wraps round the gun, made for one a metre in half-width: scaled to fit this gun where it sits, times this. 0: not that kind of part.")]
        [Min(0)] public float hug;
        [Tooltip("Spikes bristling out of the gun body, made in code. When Count is above 0 they replace the shape and model, and the socket is ignored.")]
        public SpikeDef spikes;
        [Tooltip("Bones in the gun model that carry this part (e.g. BombSacs). Built-in module meshes are skinned, " +
                 "so their growth and motion go on these bones. Leave empty for socket parts, which move as a whole.")]
        public string[] bones;
        [Tooltip("Extra size for each mutation level above the one the part appears at. 0.25 = a quarter bigger per level.")]
        [Min(0)] public float growthPerLevel;
        [Tooltip("How the part moves on its own, so it reads as alive.")]
        public PartMotion motion;
    }

    /// <summary>
    /// How something attached moves. Mostly it doesn't, by itself: it hangs on what carries it, and swings when that does.
    /// </summary>
    [Serializable]
    public struct PartMotion
    {
        [Tooltip("How loosely it hangs: 0 is bolted on (stone, shell), 0.5 a full sac, 1 a tentacle.")]
        [Range(0, 1)] public float loose;
        [Tooltip("Only for a heart: share of its size it beats by, and beats per second. Everything else shares one breath.")]
        [Min(0)] public float beat;
        [Min(0)] public float beatRate;
        [Tooltip("How hard a shot throws it back.")]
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
        [Tooltip("Share of its damage this does in the campaign, by level: there the creatures don't come in waves of hundreds. Survival and the party games get all of it. Empty: all of it.")]
        public float[] campaignShare = Array.Empty<float>();
        /// <summary>How much of its damage it does here.</summary>
        public float Share(bool campaign, int level) => campaign && campaignShare.Length > 0 ? PerLevel(campaignShare, level) : 1f;

        public int MaxLevel => thresholds.Length;

        /// <summary>Picks the value for a 1-based level from a per-level array, clamped to its ends.</summary>
        public static float PerLevel(float[] values, int level)
        {
            if (values == null || values.Length == 0 || level <= 0) return 0f;
            return values[Mathf.Min(level, values.Length) - 1];
        }
    }
}


namespace Roguelike
{
    /// <summary>A coat of cone spikes over the gun's body, made in code (no art needed).</summary>
    [System.Serializable]
    public struct SpikeDef
    {
        [Tooltip("How many spikes. 0 = no spikes.")]
        [Min(0)] public int count;
        [Tooltip("Spike length and base radius, metres, at gun scale 1.")]
        [Min(0)] public float length;
        [Min(0)] public float radius;
        public Color color;
        [Tooltip("Spikes sit on an ellipsoid this many times the body's half size, so their bases tuck into it.")]
        [Min(0)] public float shell;
        [Tooltip("Keep spikes off the front (the mouth): skips any whose direction points further forward than this (-1..1, +1 = straight ahead).")]
        [Range(-1, 1)] public float maxForward;
        [Tooltip("Keep spikes off the underside (the grip and hand): skips any pointing further down than this (-1..1, -1 = straight down).")]
        [Range(-1, 1)] public float minUp;
        [Tooltip("Random spread in length, as a share of it.")]
        [Range(0, 1)] public float lengthJitter;
        [Tooltip("How much of each spike sinks into the gun's surface, as a share of its length, so the base never floats.")]
        [Range(0, 0.6f)] public float sink;
    }
}
