using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The base gun. Mutations add to this later; they never replace it.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Gun Config", fileName = "GunConfig")]
    public class GunConfig : ScriptableObject
    {
        [Header("Firing")]
        [Tooltip("Only enemies within this distance of the player are targeted, metres.")]
        [Min(0)] public float range;
        [Tooltip("Seconds between shots.")]
        [Min(0.01f)] public float fireInterval;
        [Min(0)] public float bulletSpeed;
        [Min(0)] public float bulletDamage;
        [Min(0.01f)] public float bulletRadius;
        [Tooltip("Seconds before a bullet that hits nothing disappears.")]
        [Min(0.01f)] public float bulletLifetime;
        [Tooltip("Maximum bullets in flight. Slots are preallocated.")]
        [Min(1)] public int bulletCapacity;
        public Color bulletColor;

        [Header("Holding")]
        [Tooltip("Where the gun sits relative to the player's feet, in the player's local space.")]
        public Vector3 holdOffset;
        [Tooltip("How fast the gun swings to aim, degrees per second.")]
        [Min(0)] public float aimTurnSpeed;

        [Header("Body")]
        [Tooltip("The shared gun body. The barrel points along +Z.")]
        public List<PartDef> parts = new();
        [Tooltip("Optional real model, barrel along +Z. Replaces the placeholder parts. Child objects named " +
                 "\"Socket_<name>\" (e.g. Socket_Mouth) move the matching socket to their position.")]
        public PrefabModel model;
        [Tooltip("Named attachment points. Mutation parts snap onto these.")]
        public List<SocketDef> sockets = new();
        [Tooltip("Name of the socket bullets fire from.")]
        public string muzzleSocket;

        [Header("Rig (optional, for an animated model)")]
        [Tooltip("Looping clip from the gun model played while nothing else is happening.")]
        public AnimationClip idleClip;
        [Tooltip("Bone that the tongue mesh is weighted to. Its local Y axis runs along the tongue.")]
        public string tongueBone;
        [Tooltip("How thick the tongue gets while it's out, as a multiple of its rest thickness.")]
        [Min(0.1f)] public float tongueThickness = 1f;
        [Tooltip("Jaw bones that swing open while the tongue is out.")]
        public string jawUpperBone;
        public string jawLowerBone;
        [Tooltip("How far each jaw swings open, degrees.")]
        public float jawOpenDegrees;
        [Tooltip("How fast the jaw opens and closes. 10 = fully open in 0.1 s.")]
        [Min(0.1f)] public float jawOpenSpeed = 10f;

        [Header("Growth")]
        [Tooltip("Extra gun scale per mutation level, summed over all mutations. 0.1 = 10% bigger per level.")]
        [Min(0)] public float growthPerLevel;
        [Tooltip("Largest the gun gets, as a multiple of its base size, however many levels it has.")]
        [Min(1)] public float maxScale = 2f;
    }
}
