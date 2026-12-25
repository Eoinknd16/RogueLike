using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>When somebody would say a thing. Saved nowhere, so the order can change by adding to the end.</summary>
    public enum SaidWhen
    {
        Always,
        [Tooltip("They haven't found the chassis.")] EmptyHanded,
        [Tooltip("They've a chassis and nobody to put in it.")] EmptyChassis,
        [Tooltip("Pip's with them, loose.")] PipLoose,
        [Tooltip("Pip's in the gun.")] Armed,
        [Tooltip("There's a creature's part fitted.")] Fitted,
        [Tooltip("The lost toadlets are in the pen.")] Toadlets,
        [Tooltip("Their old body's walking about.")] HuskAbout,
        [Tooltip("The Pack Thief's dead.")] ThiefDead,
        [Tooltip("The Brassback's dead.")] BrassbackDead,
        [Tooltip("The Mother Toad's dead.")] ToadDead,
        ByDay, ByNight,
        [Tooltip("They've been got out of whatever they were in.")] Rescued,
        [Tooltip("They haven't.")] Stuck,
        [Tooltip("They made friends with something before there was a gun, and have killed one since.")] KilledAFriend,
        [Tooltip("The Pack Thief's still about.")] ThiefAbout,
        [Tooltip("There are flags still to put up.")] FlagsLeft,
        [Tooltip("They're all up.")] FlagsUp,
        [Tooltip("There's a gun, and the Brassback's still alive.")] BrassbackAbout,
        [Tooltip("The Mother Toad's the only big one left.")] ToadLast,
    }

    public enum PersonGift
    {
        None,
        [Tooltip("Enough research to fit the first rank of a species' parts.")] FirstParts,
        [Tooltip("Something to keep, by its ID in Levels.")] Keepsake,
        [Tooltip("What a specimen's worth of research.")] Research,
    }

    [Serializable]
    public class PersonLine
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public SaidWhen when;
        [TextArea] public string text;
        [Tooltip("Only once this has been done, and only until this has: a road event's ID, or a boss's. Empty: whenever.")]
        public string after, until;
        [Tooltip("Said again and again, when there's nothing new. The rest are said once, in order.")]
        public bool chatter;
        [Tooltip("Goes with the words.")]
        public PersonGift gift;
        [Tooltip("Whose parts, or whose research.")]
        public EnemyFamilyConfig giftSpecies;
        public string giftKeepsake;
        [Tooltip("In big letters, with the gift.")]
        public string giftTitle, giftLine;
    }

    /// <summary>Somebody to meet: what they look like, where they are, and what they say.</summary>
    [Serializable]
    public class PersonDef
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public string displayName;
        [Tooltip("Which hero's body they have, and the colours it's in instead, by its materials' names.")]
        public string hero;
        public List<FramePaint> paint = new();
        [Tooltip("Pieces of it they haven't got, by the start of their names.")]
        public List<string> without = new();
        [Min(0.3f)] public float size = 1f;
        [Tooltip("Where they work: x and z on the map, and which way they face, degrees.")]
        public Vector2 at;
        public float yaw;
        [Tooltip("Metres from there, their way round, to where their hands are busy. 0: they stand about.")]
        public Vector3 worksAt;
        [Tooltip("What's there with them, and where from them.")]
        public PrefabModel stall;
        public Vector3 stallAt;
        public float stallYaw;
        [Tooltip("How much of the ground it stops anybody walking on, metres each way. 0: none.")]
        public Vector2 stallSolid;
        [Tooltip("Held up in one hand.")]
        public PrefabModel holds;
        [Tooltip("They aren't there at all until this has been done: a road event's ID, or a boss's. Empty: from the start.")]
        public string after;
        [Tooltip("A road they're stuck on until somebody helps, by its ID. Empty: they're where they work from the start.")]
        public string stuckOn;
        [Tooltip("How high their voice is.")]
        [Min(0.1f)] public float voice = 1f;
        [Tooltip("Said when the gun goes off right by them.")]
        public string startled = "Do you mind?";
        public List<PersonLine> lines = new();
    }

    /// <summary>A pole with a flag at the bottom of it.</summary>
    [Serializable]
    public struct FlagPlace
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public string place;
        public Vector2 at;
        public float yaw;
    }

    /// <summary>The people in the Basin, and the fires they keep.</summary>
    [CreateAssetMenu(menuName = "Roguelike/People")]
    public class PeopleConfig : ScriptableObject
    {
        public List<PersonDef> people = new();
        [Tooltip("How near to talk to somebody, and how near before they look round, metres.")]
        [Min(0.5f)] public float reach = 2.3f;
        [Min(1f)] public float notices = 7f;
        [Tooltip("How near their names show, metres.")]
        [Min(1f)] public float named = 15f;
        [Tooltip("Degrees a second they turn.")]
        [Min(10f)] public float turns = 260f;
        [Tooltip("Seconds between one job and the next, for anybody with their hands busy.")]
        public Vector2 busyEvery = new(1.1f, 2.6f);
        [Tooltip("Seconds words stay up: this, and this much more for each letter.")]
        [Min(0.5f)] public float staysFor = 1.6f;
        [Min(0)] public float perLetter = 0.05f;
        public SoundSet mumble = new();
        [Tooltip("Seconds between syllables, and the most they'll mumble for.")]
        public Vector2 syllable = new(0.1f, 0.17f);
        [Min(0)] public float mumblesFor = 1.5f;
        [Tooltip("How near the gun has to go off to make somebody jump, metres.")]
        [Min(0)] public float jumpy = 6f;
        [Tooltip("Whoever has something to say when the creatures turn on the player at the table, and what.")]
        public string turnSaidBy = "mara";
        public string turnSays = "Oh no. They all saw that. They're coming for you. RUN!";

        [Header("Flags to put up")]
        public List<FlagPlace> flags = new();
        public PrefabModel flagPole, flag;
        [Tooltip("How far up the pole it goes, metres, and how long that takes, seconds.")]
        [Min(0)] public float flagHigh = 2.75f, flagSeconds = 1.1f;
        public string putUp = "Put the flag up";
        [Tooltip("{0} is how many are up, {1} how many there are, {2} where this one is.")]
        public string flagTitle = "{2}", flagLine = "{0} of {1} flags are up", flagsDone = "All the flags are up! Go and tell Tern to get your reward";
        public SoundSet flagUp = new();

        [Header("The pin")]
        [Tooltip("What lets them mark a species, by its ID in Levels, and how many of its dens show on the map.")]
        public string pin = "map_pin";
        [Min(1)] public int pinShows = 6;
        public string track = "Track it on the map", untrack = "Stop tracking it";

        [Header("Fires to sit by")]
        [Tooltip("x and z on the map.")]
        public List<Vector2> fires = new();
        [Min(0.5f)] public float fireReach = 2.4f;
        public string tillMorning = "Sit by the fire until morning", tillDark = "Sit by the fire until it's dark";
        public string hunted = "Not while something's after you";
        public string sleptTitle = "Morning", sleptLine = "You're fully healed, and your flask is full";
        public string darkTitle = "Night", darkLine = "Healed up, flask full. Now everything out there has glowing eyes";
        [Min(0.2f)] public float sleepSeconds = 1.6f;
        public Color flame = new(1f, 0.6f, 0.28f);
        [Min(0)] public float fireLight = 15f, fireBright = 4f;

        public PersonDef Find(string id) => people.Find(p => p.id == id);
    }
}
