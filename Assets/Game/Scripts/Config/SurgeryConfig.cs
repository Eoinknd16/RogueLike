using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Where a kind of body graft goes on the scavenger.</summary>
    [Serializable]
    public struct BodySite
    {
        [Tooltip("The mount ID in the campaign config.")]
        public string mount;
        public string bone;
        [Tooltip("From the bone, in the character's own directions, metres.")]
        public Vector3 offset;
    }

    /// <summary>The operating room: the set, the light, the camera and how brutal the work is. All looks and feel; the rules are in Surgery.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Surgery Config", fileName = "Surgery")]
    public class SurgeryConfig : ScriptableObject
    {
        [Header("The room (built far below the map)")]
        public Vector3 roomAt = new(0f, -300f, 0f);
        public List<PartDef> room = new();
        public Color ambient = new(0.16f, 0.13f, 0.2f);
        [Tooltip("The lamp over the bench.")]
        public Vector3 lampAt = new(0.3f, 2.9f, -0.9f);
        public Color lampColor = new(1f, 0.86f, 0.62f);
        [Min(0)] public float lampIntensity = 9f;
        [Min(0)] public float lampRange = 7f;
        [Tooltip("The lamp swings: degrees, and swings a second.")]
        public float lampSwing = 7f;
        public float lampSwingRate = 0.23f;
        [Tooltip("A dim cold light from the other side.")]
        public Vector3 fillAt = new(-2f, 1.6f, -1.8f);
        public Color fillColor = new(0.35f, 0.5f, 0.9f);
        [Min(0)] public float fillIntensity = 1.4f;

        [Serializable]
        public struct DriedStain
        {
            public Vector3 at;
            [Tooltip("The way it faces: up on a floor, towards the room on a wall.")]
            public Vector3 facing;
            public Vector2 size;
            public float turn;
            public Color color;
        }
        [Tooltip("Old blood, drawn with the same ragged shapes as the fresh kind.")]
        public List<DriedStain> driedStains = new();
        [Tooltip("The two pieces of the room that hold the gun up, by name. They move to touch its underside.")]
        public string clampPost = "Clamp Post", clampArm = "Clamp Arm";

        [Header("Pip on the bench")]
        public Vector3 gunAt = new(0f, 1.2f, 0f);
        [Min(0.1f)] public float gunScale = 1.5f;
        [Tooltip("A gun longer than this on the bench is shown smaller, metres.")]
        [Min(0.1f)] public float longestGun = 1.4f;
        [Tooltip("Turned by dragging: degrees per pixel, and how far it tips up and down.")]
        public float turnPerPixel = 0.35f;
        public float maxTip = 35f;
        [Tooltip("Turned with a stick, degrees a second.")]
        public float turnPerSecond = 150f;
        [Tooltip("How fast the patient turns to bring a part on their back round to you, degrees a second.")]
        [Min(1)] public float turnToSite = 420f;
        [Tooltip("Fear while nothing is happening. It's 1 while a part is held or pulled.")]
        [Range(0, 1)] public float idleFear = 0.45f;

        [Header("Camera")]
        public Vector3 cameraAt = new(-0.5f, 1.5f, -2.1f);
        public Vector3 cameraLook = new(-0.5f, 1.2f, 0f);
        [Range(10, 90)] public float fieldOfView = 40f;

        [Header("The scavenger's turn")]
        public Vector3 heroAt = new(0f, 0f, -0.1f);
        public float heroYaw = 165f;
        public Vector3 heroLampAt = new(0.5f, 3f, -2.6f);
        public Vector3 heroCameraAt = new(-0.75f, 1.35f, -3.6f);
        public Vector3 heroCameraLook = new(-0.75f, 0.95f, 0f);
        public List<BodySite> bodySites = new();

        [Header("Bench surface, for blood")]
        public float benchTop = 0.86f;
        public Vector2 benchHalf = new(1.3f, 0.55f);

        [Header("Putting a part on")]
        [Tooltip("Let go this close to the patient's middle to start, metres.")]
        [Min(0)] public float dropReach = 0.75f;
        [Tooltip("Seconds: lining up and drawing back, the slam, and between staples.")]
        [Min(0.01f)] public float windUp = 0.55f;
        [Min(0.01f)] public float slam = 0.07f;
        [Min(0.01f)] public float stapleGap = 0.2f;
        [Min(0)] public int staples = 4;
        [Tooltip("How far it's drawn back before the slam, metres.")]
        public float drawBack = 0.45f;
        [Min(0)] public int slamDrops = 60;
        [Min(0)] public int slamChunks = 3;
        [Min(0)] public int stapleDrops = 12;
        [Tooltip("How long one is, metres, and how close a part must be to the gun to be stapled to it.")]
        [Min(0.005f)] public float stapleSize = 0.055f;
        [Min(0.001f)] public float seamWithin = 0.03f;
        public Color stapleColor = new(0.7f, 0.72f, 0.78f);

        [Header("Ripping one off")]
        [Tooltip("Pull this far and it comes away, metres.")]
        [Min(0.05f)] public float ripDistance = 0.62f;
        [Tooltip("Share of the pull the part gives before it tears.")]
        [Range(0, 1)] public float stretch = 0.6f;
        [Tooltip("How much of the pull comes towards the player.")]
        [Range(0, 2)] public float pullOut = 0.7f;
        [Tooltip("Share of the pull that drags the patient along.")]
        [Range(0, 1)] public float drag = 0.14f;
        [Min(0)] public int strands = 7;
        [Min(0)] public float strandWidth = 0.035f;
        [Tooltip("Sprays a second at full stretch.")]
        [Min(0)] public float stretchDrops = 45f;
        [Min(0)] public int ripDrops = 110;
        [Min(0)] public int ripChunks = 7;
        [Tooltip("Seconds a wound keeps dripping.")]
        [Min(0)] public float woundDrips = 10f;
        [Tooltip("Seconds the pull takes when it's done with a button.")]
        [Min(0.1f)] public float autoPull = 1f;

        [Header("Camera shake")]
        public float shakeSlam = 0.05f;
        public float shakeStaple = 0.016f;
        public float shakeRip = 0.075f;
        public float shakeFade = 5f;
    }
}
