using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The Pack Thief: a worm in a mask who lives under the plaza and wears everything he's stolen. The Basin's second optional boss.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Pack Thief")]
    public class PackThiefConfig : ScriptableObject
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id = "pack_thief";
        public string displayName = "The Pack Thief";
        public string line;
        [Tooltip("His bait lies this far from this marker.")]
        public string marker = "Sun Gate";
        public Vector3 offset = new(-10f, 0f, -50f);
        public EnemyFamilyConfig family;
        [Tooltip("His family's rig in a striped jersey, with a mask and a pack on.")]
        public CreatureRig rig;
        [Tooltip("The same with the pack split open.")]
        public CreatureRig splitRig;
        [Tooltip("What shots hit, times his family's size, and how big he's drawn.")]
        [Min(1)] public float scale = 4f, drawScale = 5.2f;
        [Min(1)] public float health = 2300f;

        [Header("What gets through (shares of damage)")]
        [Tooltip("From the front, while he's up.")]
        [Min(0)] public float hide = 0.75f;
        [Tooltip("While his drill's stuck or his head's spinning: the pack's right there.")]
        [Min(0)] public float pack = 1.9f;
        [Range(0, 1)] public float blasts = 0.35f;
        [Range(0, 1)] public float splitsAt = 0.5f;

        [Header("When he fights")]
        [Tooltip("How close you get to the bait before it can be reached for.")]
        [Min(0)] public float baitReach = 2.4f;
        public string prompt = "Look in the pack";
        [Min(1)] public float roam = 21f, leaveRange = 46f;
        [Min(0)] public float forgetSeconds = 4f;
        [Min(1)] public float turnSpeed = 170f;
        [Tooltip("Seconds between things he does while he's up, whole and split.")]
        public Vector2 pause = new(0.75f, 0.45f);
        [Tooltip("Things he does each time he's up.")]
        [Min(1)] public int turns = 2;

        [Header("Under the sand")]
        [Min(0)] public float tunnelSpeed = 9.5f;
        public Vector2 underSeconds = new(1.1f, 1.9f);
        [Min(0.05f)] public float diveSeconds = 0.45f;
        [Tooltip("Coming up: the ring follows you for this share of the wind-up.")]
        [Min(0.1f)] public float riseWindup = 0.95f;
        [Range(0, 1)] public float riseFollows = 0.55f;
        [Min(0)] public float riseRadius = 3.3f, riseDamage = 24f;
        [Tooltip("The first time, from under the bait.")]
        [Min(0)] public float swallowWindup = 0.9f, swallowDamage = 14f;
        [Tooltip("Seconds of being shot at through the sand that bring him up dazed, how wide the lump is to hit, and how long he's dazed for then.")]
        [Min(0)] public float pokeSeconds = 1.6f, pokeRadius = 1.5f, pokedSeconds = 2f;

        [Header("Snatch")]
        [Min(0)] public float snatchReach = 9.5f, snatchWidth = 2.6f, snatchWindup = 0.8f, snatchDamage = 12f;
        [Range(0, 1)] public float snatchFollows = 0.8f;
        [Tooltip("Seconds ahead of you he aims.")]
        [Min(0)] public float snatchLeads = 0.3f;
        [Tooltip("Seconds his drill is stuck after missing.")]
        [Min(0)] public float stuckSeconds = 2.7f;
        [Tooltip("Share of his health it takes to make him cough up what he's got.")]
        [Range(0, 1)] public float coughAt = 0.07f;

        [Header("Throwing things")]
        [Min(0)] public float throwWindup = 0.6f;
        [Min(1)] public int throws = 6;
        [Min(0)] public float throwGap = 0.17f, throwStray = 3.2f, throwBurst = 1.9f, throwDamage = 13f;

        [Header("Ploughing (once the pack's split)")]
        [Min(0.1f)] public float ploughWindup = 0.85f;
        [Min(1)] public float ploughSpeed = 26f, ploughLength = 27f, ploughWidth = 3f;
        [Min(0)] public float ploughDamage = 22f, ploughEvery = 15f;
        [Min(1)] public int ploughs = 3;
        [Min(0)] public float dazedSeconds = 3.2f;
        [Tooltip("Split, he comes up this many times running.")]
        [Min(1)] public int rises = 3;

        [Header("What it pays (once)")]
        [Min(0)] public int xp = 240;
        [Min(0)] public int research = 50;
        [Tooltip("A frame of Pip's it unlocks.")]
        public string frame = "scout";
        public string keepsake = "second_pocket";
        public string deadTitle;
        public string deadLine;

        [Header("How he looks")]
        public PrefabModel bait;
        public PrefabModel splitPack;
        [Tooltip("The lump he pushes up as he goes along, and the hole he comes out of, a metre across.")]
        public PrefabModel mound;
        public PrefabModel hole;
        [Tooltip("What he throws.")]
        public List<PrefabModel> junk = new();
        public Color sand = new(0.82f, 0.42f, 0.13f);
        public Color shot = new(1f, 0.55f, 0.2f);
        [Min(0)] public float burstSeconds = 1.5f;

        [Header("Sounds")]
        public SoundSet laugh;
        public SoundSet rumble, erupt, windup, lunge, stuck, steal, cough, throwing, plough, split, burst;
    }
}
