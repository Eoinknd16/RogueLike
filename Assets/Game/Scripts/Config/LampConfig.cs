using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Jars of fireflies on bent posts, along the campaign's roads. By day they're only there. By night they're the way.
    /// The places are worked out from the ground by Roguelike > Place Road Lamps, while the campaign's running.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Lamps")]
    public class LampConfig : ScriptableObject
    {
        [Serializable]
        public struct Spot
        {
            public Vector3 at;
            public float yaw;
        }

        public PrefabModel model;
        [Tooltip("Where the jar hangs, on the model.")]
        public Vector3 jar = new(0.92f, 1.98f, 0f);
        public Color light = new(1f, 0.72f, 0.36f);
        [Min(0)] public float range = 11f, intensity = 5f;
        [Tooltip("How much the light wavers, and how fast.")]
        [Range(0, 1)] public float waver = 0.18f;
        [Min(0)] public float waverSpeed = 1.7f;
        [Tooltip("Drawn, and lit, this close to the camera. Metres.")]
        [Min(1)] public float seenWithin = 190f, litWithin = 80f;
        [Tooltip("Flies about each jar, how far out they go, and how big they are. Metres.")]
        [Range(0, 12)] public int flies = 5;
        [Min(0)] public float flyReach = 0.42f, flySize = 0.035f;

        [Header("Placing them")]
        [Tooltip("Metres along a road from one to the next, how far off the middle of it, and how near two may be.")]
        [Min(4)] public float every = 30f;
        [Min(0)] public float beside = 3.4f, apart = 17f;
        [Tooltip("The roads to light, as pairs of the map's markers. Each follows the easiest way over the ground.")]
        public List<string> roads = new();

        [Tooltip("No lamps within so many metres of these: a marker's name or \"x,z\", then a colon and the distance. Bosses need the floor.")]
        public List<string> clear = new();

        public List<Spot> spots = new();
    }
}
