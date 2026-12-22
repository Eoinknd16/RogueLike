using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A lobbed payload: a small pufferfish that swells until it bursts. Hitting a creature on the way there
    /// sets it off at once and hurts that creature more; otherwise it bounces on and bursts wider in its own time.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Payload Config", fileName = "Payload")]
    public class PayloadConfig : ScriptableObject
    {
        [Header("Flight")]
        [Tooltip("Metres a second as it leaves. It's thrown at whatever angle reaches the crosshair, or as far as it can.")]
        [Min(1)] public float speed = 20f;
        [Min(0)] public float gravity = 17f;
        [Tooltip("Speed kept into and along what it bounces off.")]
        [Range(0, 1)] public float bounce = 0.55f;
        [Range(0, 1)] public float slide = 0.8f;
        [Min(0.02f)] public float radius = 0.2f;
        [Tooltip("Seconds until it bursts by itself.")]
        [Min(0.1f)] public float fuse = 1.7f;

        [Header("Burst")]
        [Tooltip("How wide it bursts fresh out of the gun, and fully swollen, metres.")]
        public Vector2 blastRadius = new(2.4f, 4.2f);
        [Min(0)] public float damage = 40f;
        [Tooltip("What a creature it hits before bouncing takes on top, as a share of the damage.")]
        [Min(0)] public float directBonus = 0.9f;
        [Tooltip("Spines thrown out all round.")]
        [Min(0)] public int spines = 12;
        [Min(0)] public float spineDamage = 4f;
        [Min(1)] public float spineSpeed = 20f;
        [Min(0.02f)] public float spineLife = 0.35f;
        [Tooltip("The oldest bursts early when there are more than this.")]
        [Min(1)] public int most = 6;

        [Header("Handling")]
        [Tooltip("Walking speed while aiming, as a share of normal. No sprinting.")]
        [Range(0.05f, 1)] public float pace = 0.65f;

        [Header("Look and sound")]
        public Color skin = new(1f, 0.62f, 0.2f);
        public Color belly = new(1f, 0.93f, 0.75f);
        public Color spine = new(1f, 0.9f, 0.72f);
        [Tooltip("How many times bigger it is just before it bursts.")]
        [Min(1)] public float swells = 2.1f;
        [Tooltip("Part of the gun that fills up again as it reloads, and by how much (share of its size).")]
        public string fillBone = "Puffer";
        [Min(0)] public float fill = 0.3f;
        public SoundSet bounceSound = new();
    }
}
