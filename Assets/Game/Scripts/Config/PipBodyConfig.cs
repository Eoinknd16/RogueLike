using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// How Pip's flesh moves: one slow breath for the whole gun, parts that hang on springs and swing when the gun
    /// does, and a tongue with weight. Shared by every gun, and by the parts sewn onto the hero.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Pip Body Config", fileName = "PipBody")]
    public class PipBodyConfig : ScriptableObject
    {
        [Header("Breathing (the whole gun, parts and all)")]
        [Tooltip("Share of its size it swells by, and breaths per second.")]
        [Range(0, 0.1f)] public float breath = 0.012f;
        [Min(0)] public float breathsPerSecond = 0.3f;

        [Header("Parts")]
        [Tooltip("Spring a loose part hangs on. Stiffer follows the gun more closely; more damping settles sooner.")]
        [Min(1)] public float partStiffness = 230f;
        [Min(0)] public float partDamping = 11f;
        [Tooltip("How hard its weight pulls it down, m/s².")]
        [Min(0)] public float partWeight = 5f;
        [Tooltip("Length of the pendulum, metres, and the furthest a fully loose part swings, degrees.")]
        [Min(0.02f)] public float partArm = 0.14f;
        [Range(0, 90)] public float partMost = 38f;
        [Tooltip("How hard a shot throws loose parts back, m/s for a part's full Fire Kick.")]
        [Min(0)] public float shotThrow = 5f;

        [Header("Tongue")]
        [Tooltip("Length and width at the gun's own size, metres. The Tongue part makes it longer with each rank.")]
        [Min(0.05f)] public float tongueLength = 0.58f;
        [Min(0)] public float tonguePerRank = 0.09f;
        [Min(0.005f)] public float tongueWidth = 0.085f;
        [Range(0, 1)] public float tongueShine = 0.55f;
        [Tooltip("Its weight, m/s², how much the air holds it back, and how much it keeps its own shape (0 is a wet string, 1 a plank).")]
        [Min(0)] public float tongueWeight = 11f;
        [Min(0)] public float tongueDrag = 1.5f;
        [Range(0, 1)] public float tongueStiffness = 0.07f;
        [Tooltip("How sluggish the flesh is: how much each bit is dragged along by its neighbours. Low rings like a whip.")]
        [Range(0, 1)] public float tongueFlesh = 0.12f;
        [Tooltip("How fast it comes back in after a strike, metres a second.")]
        [Min(0.1f)] public float tongueReel = 9f;

        [Header("Tongue: being silly")]
        [Tooltip("In a rush of air (running, falling, being swung about) the tip flaps: from this speed, m/s, fully by the second one.")]
        public Vector2 flapSpeed = new(5f, 12f);
        [Tooltip("Flaps a second, and how hard, m/s².")]
        [Min(0)] public float flapRate = 11f;
        [Min(0)] public float flapStrength = 130f;
        [Tooltip("When nothing's happening he does something daft every so often: seconds between, at random.")]
        public Vector2 gagEvery = new(6f, 14f);
        [Tooltip("How likely each is: blows a raspberry, licks his own face, slurps it in and lets it fall out again.")]
        public Vector3 gagOdds = new(0.5f, 0.3f, 0.2f);
        [Min(0.05f)] public float raspberrySeconds = 0.7f;
        [Min(0.05f)] public float lickSeconds = 1.1f;
        [Min(0.05f)] public float slurpSeconds = 0.55f;
    }
}
