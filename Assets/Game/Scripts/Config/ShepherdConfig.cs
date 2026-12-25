using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The Hollow Shepherd: the Hollowroot's warden. She hides in one mound of several and works three puppets on roots,
    /// and they throw back whatever noise they hear.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Hollow Shepherd")]
    public class ShepherdConfig : ScriptableObject
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id = "hollow_shepherd";
        public string displayName = "The Hollow Shepherd";
        public string line, wildLine, gaveUp = "She has gone back to sleep";
        [Tooltip("Whose body hers is made of, as far as anything hitting it knows, and whose research she pays.")]
        public EnemyFamilyConfig family;
        [Min(1)] public float health = 5200f;
        [Min(0.1f)] public float radius = 1.1f;

        [Header("Her glade")]
        [Tooltip("The middle of it (x and z).")]
        public Vector2 glade;
        [Min(1)] public float roam = 21f, wakeRange = 15f, leaveRange = 56f;
        [Min(0)] public float wakeSeconds = 2.2f, forgetSeconds = 5f;
        [Range(3, 10)] public int mounds = 6;
        [Min(1)] public float moundRing = 14.5f;

        [Header("What gets through (shares of damage)")]
        [Tooltip("In her mound, pulled out of it, and up her vine.")]
        [Min(0)] public float hidden = 0.5f;
        [Min(0)] public float found = 1.9f, swaying = 0.7f;
        [Range(0, 1)] public float blasts = 0.45f;
        [Tooltip("What it takes to pull her out of a mound.")]
        [Min(1)] public float tether = 70f;
        [Tooltip("Seconds she's out for, and to get into another.")]
        [Min(0)] public float foundSeconds = 4.8f, burrowSeconds = 1.3f;
        [Tooltip("Seconds between one beat going down the roots and the next, and how long it takes to get there.")]
        [Min(0.1f)] public float beats = 1.25f;
        [Min(0.1f)] public float beatTakes = 0.85f;
        [Tooltip("Seconds between giving herself away out loud.")]
        [Min(1)] public float humsEvery = 5.5f;

        [Header("The puppets")]
        [Range(1, 6)] public int puppets = 3;
        [Min(1)] public float puppetHealth = 420f;
        [Min(0.1f)] public float puppetRadius = 0.8f, puppetPace = 3.4f;
        [Min(0)] public float puppetSoft = 0.55f;
        [Tooltip("Seconds before one that's been cut down is stood up again.")]
        [Min(0)] public float puppetBack = 9f;
        [Tooltip("Seconds between one doing something and the next, before and after she's wild.")]
        public Vector2 turns = new(1.7f, 1.15f);
        [Min(0.1f)] public float rears = 0.8f;
        [Min(0)] public float slamReach = 4.4f, slamRadius = 2.7f, slamDamage = 17f;
        [Tooltip("Seeds each throws: one, and one more for every so many shots heard lately, up to the most.")]
        [Min(1)] public int shotsForASeed = 2, mostSeeds = 7;
        [Min(0.1f)] public float remembers = 2.4f;
        [Min(0)] public float seedSpeed = 12f, seedDamage = 8f, seedFan = 9f, seedSize = 0.24f;
        public Color seedColor = new(1f, 0.55f, 0.75f);

        [Header("Up her vine (once she's wild)")]
        [Range(0, 1)] public float wildAt = 0.5f;
        [Min(1)] public float vineHigh = 6.2f;
        [Min(0)] public float climbs = 1.6f, swaysFor = 15f, fallenSeconds = 5.6f;
        [Tooltip("The share of all her health it takes to bring her down.")]
        [Range(0.01f, 1)] public float fallsFor = 0.09f;
        [Min(0.2f)] public float ringEvery = 2.1f;
        [Range(4, 30)] public int ringSeeds = 12;

        [Header("What the horns lend her")]
        [Min(0.5f)] public float thornsEvery = 5.5f;
        [Min(0)] public float thornWarns = 1.05f, thornRadius = 2.1f, thornDamage = 14f;
        [Range(1, 8)] public int thorns = 3;
        [Min(0.5f)] public float poisonEvery = 6.5f;
        [Min(0)] public float poisonBurst = 2.5f, poisonDamage = 7f, poisonLasts = 6f, poisonStings = 4f, poisonEach = 0.6f;
        public Color poisonColor = new(0.6f, 1f, 0.3f);

        [Header("What she pays (once)")]
        [Min(0)] public int research = 50;
        public string keepsake = "seedling_whistle";
        public string deadTitle, deadLine, giftTitle, giftLine;

        [Header("How she looks")]
        public PrefabModel bodyModel;
        public PrefabModel armModel, moundModel, sproutModel, puppetModel, puppetArmModel, thornModel, vineModel;

        [Header("Sounds")]
        public SoundSet roar = new();
        public SoundSet hum = new(), rear = new(), slam = new(), throws = new(), pulled = new(), burrow = new(), fall = new(), crumble = new(), thornSound = new();
    }
}
