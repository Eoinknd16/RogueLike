using UnityEngine;

namespace Roguelike
{
    /// <summary>The Brassback: the Basin's other boss, an old crab under an upturned bathtub at Springwell. Optional.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Brassback")]
    public class BrassbackConfig : ScriptableObject
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id = "brassback";
        public string displayName = "The Brassback";
        public string line;
        [Tooltip("Empty in the map he sits at: the middle of his ground.")]
        public string marker = "Springwell";
        public EnemyFamilyConfig family;
        [Tooltip("His family's rig in his own colours.")]
        public CreatureRig rig;
        [Min(1)] public float scale = 4f;
        [Min(1)] public float health = 2400f;

        [Header("What gets through (shares of damage)")]
        [Tooltip("On the tub, whole and cracked.")]
        [Min(0)] public float tub = 0.1f, crackedTub = 0.55f;
        [Tooltip("On his face behind raised claws, and with them down.")]
        [Min(0)] public float guarded = 0.22f, face = 1.1f;
        [Tooltip("On his belly.")]
        [Min(0)] public float belly = 2.1f;
        [Tooltip("How far round to either side his front reaches, degrees.")]
        [Range(10, 170)] public float front = 62f;
        [Range(0, 1)] public float blasts = 0.4f;
        [Range(0, 1)] public float cracksAt = 0.5f;

        [Header("When he fights")]
        [Min(0)] public float wakeRange = 13f, wakeSeconds = 1.8f;
        [Min(1)] public float roam = 19f, leaveRange = 48f;
        [Min(0)] public float forgetSeconds = 4f;
        public Vector2 pause = new(1.3f, 0.8f);
        [Min(0)] public float sidle = 3.4f;
        [Min(1)] public float turnSpeed = 95f;
        [Min(0)] public float bumpDamage = 10f, bumpEvery = 1f;

        [Header("Claw slam")]
        [Min(0)] public float slamReach = 8.5f, slamAhead = 4.4f, slamRadius = 3.9f, slamWindup = 0.8f, slamDamage = 26f;
        [Tooltip("Seconds his claws stay down afterwards.")]
        [Min(0)] public float slamStuck = 1.3f;

        [Header("Charge")]
        [Min(0.1f)] public float chargeWindup = 1.05f;
        [Range(0, 1)] public float chargeFollows = 0.6f;
        [Min(1)] public float chargeSpeed = 20f, chargeLength = 40f, chargeWidth = 4.2f;
        [Min(0)] public float chargeDamage = 30f, chargeEvery = 9f;
        [Tooltip("Seconds on his back after running into something.")]
        [Min(0)] public float flippedSeconds = 4.2f;

        [Header("Bubbles")]
        [Min(0)] public float bubbleEvery = 8f;
        [Min(1)] public int bubbles = 6;
        [Min(0)] public float bubbleGap = 0.22f, bubbleStray = 3.4f, bubbleBurst = 1.8f, bubbleDamage = 13f;
        public Color bubble = new(0.6f, 0.95f, 1f);

        [Header("Spin (once the tub's cracked)")]
        [Min(0)] public float spinWindup = 0.9f, spinSeconds = 3.4f, spinSpeed = 8.2f, spinDamage = 17f, spinEvery = 13f;
        [Min(0)] public float dizzySeconds = 2.8f;

        [Header("What it pays (once)")]
        [Min(0)] public int xp = 240;
        [Min(0)] public int research = 50;
        [Tooltip("A frame of Pip's it unlocks.")]
        public string frame = "ironjaw";
        public string keepsake = "guard_plate";
        public string deadTitle;
        public string deadLine;

        [Header("How he looks (in his model's own units, facing +Z)")]
        public PrefabModel tubModel;
        public PrefabModel crackedModel;
        [Min(0)] public float burstSeconds = 1.4f;

        [Header("Sounds")]
        public SoundSet roar;
        public SoundSet clang, slam, windup, charge, crash, crack, bubbleSound, spin, burst;
    }
}
