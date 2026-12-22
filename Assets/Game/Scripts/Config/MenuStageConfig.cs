using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The scene behind the main menu: the scavenger at the spawn point with props and creatures set
    /// around them, and a slowly drifting camera. Positions are in the stage's own frame: the origin is
    /// the player's spawn, +Z is the way the spawn faces (down the canyon), +X is to its right.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Menu Stage Config", fileName = "MenuStage")]
    public class MenuStageConfig : ScriptableObject
    {
        [Header("Camera")]
        [Tooltip("Camera position in the stage frame.")]
        public Vector3 cameraPosition = new(-1.2f, 1.4f, -5.5f);
        [Tooltip("Point the camera looks at, in the stage frame.")]
        public Vector3 lookAt = new(-1.8f, 1.3f, 0f);
        [Range(10f, 100f)] public float fieldOfView = 42f;
        [Tooltip("How far the camera sways on each axis (metres) while the menu is up.")]
        public Vector3 drift = new(0.35f, 0.12f, 0.2f);
        [Tooltip("Sway cycles per second.")]
        [Min(0)] public float driftSpeed = 0.07f;

        [Header("Hero")]
        [Tooltip("The scavenger's facing in the stage frame, degrees. 180 = toward the camera.")]
        public float heroYaw = 160f;
        [Tooltip("The same while choosing a character, so their front shows.")]
        public float heroPickYaw = 165f;

        [Header("Props and creatures")]
        public List<Prop> props = new();

        public enum Look { Creature, Scenery }

        [Serializable]
        public struct Prop
        {
            public string name;
            public GameObject prefab;
            [Min(0)] public float scale;
            [Tooltip("Position in the stage frame. Y is added on top of the ground when Snap To Ground is on.")]
            public Vector3 position;
            [Tooltip("Rotation in degrees, in the stage frame. Yaw 180 faces the camera.")]
            public Vector3 rotation;
            public bool snapToGround;
            [Tooltip("Creature: the toon look the player and gun use. Scenery: the map's weathered stone look.")]
            public Look look;
            [Tooltip("Looping clip to play, e.g. the model's Idle. Empty: stands still.")]
            public AnimationClip clip;
            [Min(0)] public float clipSpeed;
            [Tooltip("Seconds into the clip to start, so creatures don't move in step.")]
            [Min(0)] public float clipOffset;
        }
    }
}
