using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum EnemyMovement
    {
        Walk,
        Hop,
        /// <summary>Walks through the air at a hover height, bobbing.</summary>
        Float,
    }

    /// <summary>One enemy family. Kills are counted per family, and each family feeds one gun mutation.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Enemy Family", fileName = "EnemyFamily")]
    public class EnemyFamilyConfig : ScriptableObject
    {
        [Tooltip("Stable ID for saves and research. Never change it once players have saves.")]
        public string speciesId;
        public string displayName;
        [Tooltip("Colour used for this family's name and count in the HUD.")]
        public Color uiColor;

        [Header("Body")]
        [Tooltip("Collision and spacing radius, metres.")]
        [Min(0.05f)] public float radius;
        [Tooltip("Placeholder shapes. Offsets are relative to the enemy's feet, facing +Z.")]
        public List<PartDef> parts = new();
        [Tooltip("Optional real model. When set, it's drawn instead of the placeholder parts.")]
        public ModelDef model;
        [Tooltip("The model cut into moving pieces (legs, eyes, jaws). Made by Assets > Roguelike > Bake Enemy Rigs. Uses the model's scale and offset. Empty: the model is drawn as one stiff piece.")]
        public CreatureRig rig;

        [Header("Stats")]
        [Min(1)] public float maxHealth;
        [Tooltip("Multiplier on all incoming damage. Below 1 means armoured.")]
        [Min(0)] public float damageTakenMultiplier;
        [Tooltip("Damage dealt on touching the player. 0 means it doesn't hurt on contact.")]
        [Min(0)] public float contactDamage;
        [Tooltip("Seconds between contact hits from the same enemy.")]
        [Min(0)] public float contactCooldown;
        [Tooltip("Seconds an attack winds up (it stops, rears back) before the bite lands. The bite only lands if the player is still in reach. 0 = it bites the instant it touches.")]
        [Min(0)] public float attackWindup;

        [Header("Movement")]
        public EnemyMovement movement;
        [Tooltip("Walking speed in m/s. Hoppers use the hop settings instead.")]
        [Min(0)] public float moveSpeed;
        [Tooltip("Walkers and floaters speed up by this much once the player is inside chargeRange. 1 = no charge.")]
        [Min(0)] public float chargeSpeedMultiplier = 1f;
        [Tooltip("Distance to the player at which the charge starts, metres. 0 = never.")]
        [Min(0)] public float chargeRange;
        [Tooltip("Seconds resting between hops.")]
        [Min(0)] public float hopInterval;
        [Tooltip("Seconds a hop lasts.")]
        [Min(0.01f)] public float hopDuration;
        [Min(0)] public float hopHeight;
        [Tooltip("Ground speed during a hop, m/s.")]
        [Min(0)] public float hopSpeed;

        [Header("Floating")]
        [Tooltip("Hover height of the feet above the ground, metres.")]
        [Min(0)] public float floatHeight;
        [Tooltip("Up and down bob, metres.")]
        [Min(0)] public float bobHeight;
        [Tooltip("Bobs per second.")]
        [Min(0)] public float bobSpeed;

        [Tooltip("Floaters that charge also dive: they sink to this hover height while charging, at Dive Speed m/s. Dive Speed 0 = no dive.")]
        [Min(0)] public float diveHeight;
        [Min(0)] public float diveSpeed;

        [Header("Burrowing")]
        [Tooltip("Travels underground (can't be shot, can't bite) and comes up near the player.")]
        public bool burrows;
        [Tooltip("Surfaces when the player is this close, metres.")]
        [Min(0)] public float surfaceRange;
        [Tooltip("Seconds to dig in or come up.")]
        [Min(0.05f)] public float burrowTime = 0.5f;
        [Tooltip("Speed multiplier while underground.")]
        [Min(0)] public float burrowSpeedMultiplier = 1f;
        [Tooltip("How far it sinks when fully underground, metres. Leave a little showing, like a fin in the sand.")]
        [Min(0)] public float burrowDepth = 1f;

        [Header("Ambush")]
        [Tooltip("Holds perfectly still, passing for a rock, until the player is this close or it gets hurt. 0 = never.")]
        [Min(0)] public float ambushRange;

        [Tooltip("Cartoon body animation: waddles, bounces, leans, squash and stretch.")]
        public CreatureAnim anim = new();

        [Header("Exploding")]
        public bool explodes;
        [Tooltip("The fuse lights when the player is this close, metres.")]
        [Min(0)] public float fuseRange;
        [Tooltip("Seconds from lighting the fuse to exploding.")]
        [Min(0)] public float fuseTime;
        [Tooltip("Speed multiplier while the fuse burns.")]
        [Min(0)] public float fuseMoveMultiplier;
        [Min(0)] public float explosionRadius;
        [Min(0)] public float explosionPlayerDamage;
        [Tooltip("Damage to other enemies caught in the blast. These kills aren't eaten.")]
        [Min(0)] public float explosionEnemyDamage;
    }
}
