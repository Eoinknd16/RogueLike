using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What a creature does when somebody's nice to it.</summary>
    public enum PetReaction
    {
        [Tooltip("Shuts its eyes, leans into the hand and purrs.")] Lean,
        [Tooltip("Bobs up and down, snapping politely.")] Shake,
        [Tooltip("Swells up, floats off the ground, and comes down like a balloon that's been let go.")] Puff,
        [Tooltip("Goes in, waits, looks, and comes out.")] Hide,
        [Tooltip("Fizzes harder and harder, and then doesn't.")] Fizz,
        [Tooltip("Twirls.")] Twirl,
        [Tooltip("Pulses, and gives them a small shock.")] Zap,
        [Tooltip("Fluffs up, shakes itself, and bows.")] Preen,
        [Tooltip("Over on its back, wriggling.")] Belly,
        [Tooltip("Jumps for joy. It's prickly.")] Prick,
        [Tooltip("Puts its head up out of the sand to see who it is.")] Peek,
        [Tooltip("Opens one eye. Shuts it.")] Pretend,
    }

    /// <summary>How to be nice to one species, and what they write down about it.</summary>
    [Serializable]
    public class PetSpecies
    {
        public EnemyFamilyConfig species;
        [Tooltip("What the prompt says: Scratch its chin.")]
        public string verb;
        public PetReaction reaction;
        [Min(0.5f)] public float seconds = 2.4f;
        [Tooltip("It comes along afterwards. Not for things that are slow, buried, or pretending to be a rock.")]
        public bool follows = true;
        [Tooltip("In the notebook, before the gun. Crossed out after.")]
        [TextArea] public string note;
        public SoundSet sound = new();
        [Tooltip("When it makes it, as a share of the way through.")]
        [Range(0f, 1f)] public float soundAt = 0.15f;
        [Tooltip("And another, later on, if it has one.")]
        public SoundSet after = new();
        [Range(0f, 1f)] public float afterAt = 0.7f;
    }

    /// <summary>
    /// The campaign before there's a gun, when it's a nice little game about making friends: creatures to pet, who come
    /// along; a flower for a frog; toadlets to take home. Then what happens to all that when Pip's in the gun.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Before The Gun")]
    public class BeforeConfig : ScriptableObject
    {
        [Header("Petting")]
        public List<PetSpecies> species = new();
        [Tooltip("How near its skin they have to be, metres.")]
        [Min(0.2f)] public float reach = 1.7f;
        [Tooltip("Seconds between strokes.")]
        [Min(0.2f)] public float strokeEvery = 0.6f;
        [Tooltip("Seconds before one that's come along can be petted again.")]
        [Min(0)] public float again = 6f;
        [Tooltip("What floats up off it.")]
        public PrefabModel heart;
        [Min(0)] public int hearts = 5;
        [Min(0.1f)] public float heartSeconds = 1.5f;

        [Header("Pip, before he's in anything")]
        [Tooltip("Offered when they stand still beside him for this long, seconds. Then not again for a while.")]
        public string petPip = "Pet Pip";
        [Min(0)] public float pipWaits = 0.9f, pipAgain = 9f;
        [Min(0.5f)] public float pipSeconds = 2.8f;
        public SoundSet pipSound = new();
        [Tooltip("His page in the notebook, and what's under it once he's a gun.")]
        [TextArea] public string pipNote, pipAfter;

        [Header("Coming along")]
        [Tooltip("The most creatures behind them at once. One more, and the first goes home.")]
        [Range(0, 12)] public int mostAlong = 5;
        [Tooltip("How far behind the first walks, and between one and the next, metres.")]
        [Min(0.5f)] public float firstBehind = 3.4f;
        [Min(0.3f)] public float gap = 1.9f;
        [Tooltip("How fast a walker comes when it's where it should be, and when it's been left behind, metres a second.")]
        public Vector2 pace = new(2.5f, 10.5f);
        [Tooltip("Metres in one hop: up to the first when it's keeping up, up to the second when it isn't.")]
        public Vector2 hop = new(1.6f, 4.4f);
        [Tooltip("Further behind than this and it turns up again just out of sight, metres.")]
        [Min(5f)] public float lostAt = 28f;

        [Header("The flower")]
        public PrefabModel flower;
        [Tooltip("Where flowers grow: x and z on the map.")]
        public List<Vector2> flowersAt = new();
        [Min(1)] public int flowersEach = 6;
        [Min(0.2f)] public float flowerPatch = 1.6f;
        [Min(0.1f)] public float flowerReach = 1.9f;
        [Tooltip("Its size on somebody's head, for a head of radius 1, and where: right, up and forward of the top of it, in radii. Degrees it leans.")]
        [Min(0.05f)] public float flowerSize = 1f;
        public Vector3 flowerAt = new(0.3f, -0.05f, 0.05f), flowerLean = new(14f, 0f, -20f);
        public string pick = "Pick a flower", give = "Give it the flower";
        public string givenTitle = "It's never had a flower before", givenLine = "It wants to come with you!";
        public SoundSet picked = new();

        [Header("Lost toadlets")]
        [Tooltip("Where they're sitting: x and z on the map.")]
        public List<Vector2> toadletsAt = new();
        [Min(0.1f)] public float toadletScale = 0.62f;
        [Min(0.3f)] public float toadletGap = 0.95f;
        [Tooltip("How near they have to be to pick one up on the way, metres.")]
        [Min(0.5f)] public float toadletReach = 2.4f;
        [Tooltip("How near the pen they have to be to let them in, metres.")]
        [Min(1f)] public float penReach = 6.5f;
        [Tooltip("Seconds between a lost one's calls, and how far off they're heard.")]
        public Vector2 calls = new(1.6f, 4f);
        [Min(1f)] public float heard = 30f;
        [Tooltip("Somebody's left a light on over each, so they can be seen at night.")]
        public Color lostGlow = new(1f, 0.8f, 0.5f);
        [Min(0)] public float lostGlowRange = 4.5f, lostGlowIntensity = 2.2f;
        public SoundSet peep = new();
        public string lost = "Hold out your hand";
        public string firstTitle = "Lost", firstLine = "A lost baby toad! It'll follow you now. There are 3 more to find";
        [Tooltip("{0} is how many so far, {1} how many there are.")]
        public string nextTitle = "{0} of {1}", nextLine = "They're holding hands. Well, feet";
        public string allTitle = "That's all of them!", allLine = "You found all 4! Walk them back to the pen at your camp";
        public string letIn = "Let them in";
        public string homeTitle = "Safe and sound", homeLine = "They're home! I bet their mum's looking for them";
        [Tooltip("Under the Mother Toad's name when she wakes, if they've got her children. Empty: her usual line.")]
        public string mumLine = "MY BABIES! WHAT HAVE YOU DONE WITH MY BABIES?!";

        [Header("Fireflies")]
        [Range(0, 400)] public int fireflies = 130;
        [Min(1f)] public float firefliesWithin = 26f;
        public Color fireflyColor = new(1f, 0.86f, 0.4f);
        [Min(0.005f)] public float fireflySize = 0.055f;

        [Header("Then there's a gun")]
        [Tooltip("Seconds they back away for, looking at it, and how far they get.")]
        [Min(0)] public float backsAway = 2.6f;
        [Min(0)] public float backsTo = 4.5f;
        [Tooltip("The one with the flower comes first. Seconds until each of the others.")]
        [Min(0)] public float thenEvery = 1.4f;
        [Tooltip("Seconds of quiet: no wind, no crickets, nothing.")]
        [Min(0)] public float quiet = 9f;

        public PetSpecies Find(EnemyFamilyConfig family) => species.Find(s => s.species == family);
    }
}
