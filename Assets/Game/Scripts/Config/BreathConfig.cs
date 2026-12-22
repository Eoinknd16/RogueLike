using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A breath, for a gun that has to be steadied. Holding the trigger draws it; the shot leaves on letting
    /// go. For a moment at the top it's held, and a shot let go then passes through whatever it hits.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Breath Config", fileName = "Breath")]
    public class BreathConfig : ScriptableObject
    {
        [Header("Timing")]
        [Tooltip("Seconds to draw a full breath.")]
        [Min(0.05f)] public float drawSeconds = 0.9f;
        [Tooltip("Seconds it's held at the top. Let go now and the shot is a timed one.")]
        [Min(0.02f)] public float heldSeconds = 0.4f;
        [Tooltip("Seconds it takes to run out after that. Then it starts again.")]
        [Min(0.05f)] public float slipSeconds = 0.7f;

        [Header("Shots")]
        [Tooltip("Share of the gun's damage with no breath, and with a full one that wasn't timed.")]
        public Vector2 damage = new(0.35f, 1f);
        [Tooltip("How far off a shot can go with no breath, degrees. A full breath is dead straight.")]
        [Range(0, 30)] public float wobble = 3f;
        [Tooltip("Damage of a timed shot, times the gun's own.")]
        [Min(0)] public float timedDamage = 1.6f;
        [Tooltip("How many creatures a timed shot goes through before it stops in one.")]
        [Min(0)] public int timedPierce = 6;
        [Tooltip("Share of its damage left after each.")]
        [Range(0, 1)] public float pierceKeeps = 0.85f;
        [Tooltip("A timed shot ignores armour (shells and stone).")]
        public bool timedPastArmour = true;

        [Header("Holding still")]
        [Tooltip("Walking speed while drawing, as a share of normal. No sprinting.")]
        [Range(0.05f, 1)] public float pace = 0.4f;
        [Tooltip("The view narrows to this share of its width.")]
        [Range(0.1f, 1)] public float zoom = 0.45f;
        [Tooltip("How quickly it narrows and widens, and how long it stays after the shot so you see it land.")]
        [Min(0.1f)] public float zoomSharpness = 7f;
        [Min(0)] public float zoomStays = 0.45f;
        [Tooltip("How dark the edges of the screen get.")]
        [Range(0, 1)] public float vignette = 0.75f;

        [Header("Look and sound")]
        public Color heldColor = new(1f, 0.82f, 0.25f);
        [Tooltip("Bone that swells with the breath, and by how much (share of its size).")]
        public string swellBone = "Carapace";
        [Min(0)] public float swell = 0.35f;
        [Tooltip("Screen shake of a timed shot, 0 to 1.")]
        [Range(0, 1)] public float timedShake = 0.6f;
        [Tooltip("A timed shot leaves a puff of bone dust this often along its way, metres. 0: none.")]
        [Min(0)] public float trailEvery = 1f;
        [Tooltip("Size of each puff as it appears and as it goes, metres.")]
        public Vector2 trailSize = new(0.06f, 0.3f);
        [Min(0.02f)] public float trailSeconds = 0.5f;
        public Color trailColor = new(1f, 0.94f, 0.75f);
        public SoundSet drawSound = new();
        [Tooltip("The moment to let go. Quiet, but it has to be heard.")]
        public SoundSet heldSound = new();
        public SoundSet lostSound = new();
        [Tooltip("On top of the gun's own shot, when it was timed.")]
        public SoundSet timedSound = new();
    }
}
