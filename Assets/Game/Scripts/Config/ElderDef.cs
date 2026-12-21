using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A family's elder: a huge, old creature guarding the heart of one of its territories. It fights
    /// like its family, bigger and tougher, plus a telegraphed ground slam. Eating it grows that
    /// family's mutation by whole levels.
    /// </summary>
    [Serializable]
    public struct ElderDef
    {
        public EnemyFamilyConfig family;
        [Tooltip("Shown on the boss health bar.")]
        public string displayName;
        [Tooltip("Size as a multiple of a normal member of the family.")]
        [Min(1)] public float scale;
        [Tooltip("Health, contact damage and move speed as multiples of the family's.")]
        [Min(0.1f)] public float healthMultiplier;
        [Min(0)] public float damageMultiplier;
        [Min(0)] public float speedMultiplier;
        [Tooltip("How far from its lair it wanders while calm, metres.")]
        [Min(1)] public float guardRadius;
        [Tooltip("Mutation levels its morsel is worth when the gun eats it.")]
        [Min(0)] public int levelsGranted;

        [Header("Ground slam")]
        [Tooltip("When the player is this close it rears up and slams: a ring shows where it will hit, for Windup seconds.")]
        [Min(0)] public float slamRange;
        [Min(0)] public float slamRadius;
        [Min(0.05f)] public float slamWindup;
        [Min(0)] public float slamDamage;
        [Tooltip("Seconds between slams.")]
        [Min(0)] public float slamCooldown;

        public static ElderDef Default(EnemyFamilyConfig family) => new()
        {
            family = family,
            displayName = family != null ? $"{family.displayName} Elder" : "Elder",
            scale = 3f,
            healthMultiplier = 40f,
            damageMultiplier = 2.5f,
            speedMultiplier = 0.8f,
            guardRadius = 12f,
            levelsGranted = 1,
            slamRange = 5f,
            slamRadius = 6f,
            slamWindup = 0.9f,
            slamDamage = 30f,
            slamCooldown = 4f,
        };
    }
}
