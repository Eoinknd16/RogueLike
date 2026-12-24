using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The party games: short matches with friends (or robots) in one arena. Nothing in them touches the campaign or Survival.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Party")]
    public class PartyConfig : ScriptableObject
    {
        /// <summary>What a game's called and how it's explained, before anything else about it.</summary>
        [Serializable]
        public class Card
        {
            public string title;
            [TextArea] public string pitch;
            [Tooltip("Shown while they wait: one thing to know on each line.")]
            [TextArea] public string rules;
            [Tooltip("The look it's played in. Empty: the player's own choice.")]
            public LookStyle look;
            [Tooltip("And between nights (Last Camp). Empty: the same.")]
            public LookStyle dawnLook;
        }

        /// <summary>One kind of creature that turns up, and how likely it is against the others.</summary>
        [Serializable]
        public struct Guest
        {
            public EnemyFamilyConfig family;
            [Min(0)] public float weight;
            [Tooltip("Not before this night in Last Camp. In the other two, not before this many times Night Worth seconds.")]
            [Min(0)] public float after;
        }

        /// <summary>Something solid to hide behind.</summary>
        [Serializable]
        public struct Cover
        {
            public GameObject prefab;
            [Tooltip("From the middle of the arena, metres.")]
            public Vector2 at;
            public float yaw;
            [Min(0.05f)] public float scale;
        }

        [Serializable]
        public struct GunHurts
        {
            [Tooltip("A gun pattern's id, or empty for the first gun.")]
            public string pattern;
            [Min(0)] public float times;
        }

        [Header("The games")]
        public Card hotPip = new(), organGrinder = new(), lastCamp = new();
        public Card About(PartyGame game) => game switch { PartyGame.HotPip => hotPip, PartyGame.OrganGrinder => organGrinder, _ => lastCamp };

        [Header("The arena")]
        [Tooltip("An empty in Survival's map. Everything's round it.")]
        public string marker = "The Crown";
        [Tooltip("How far out players can go, and where they start, metres.")]
        [Min(5)] public float radius = 54f, startAt = 26f;
        [Tooltip("Creatures come in from this far out.")]
        [Min(5)] public float creaturesFrom = 50f;
        public List<Cover> cover = new();
        [Tooltip("Lamps round the edge: how many, their colour, how far they reach and how bright.")]
        [Min(0)] public int lamps = 12;
        public Color lampColour = new(1f, 0.72f, 0.4f);
        [Min(0)] public float lampRange = 16f, lampBright = 5f;

        [Header("Hurting each other")]
        [Tooltip("Times the damage a gun does to a creature.")]
        [Min(0)] public float gunsHurt = 1.2f;
        [Tooltip("And times this for one gun or another.")]
        public List<GunHurts> perGun = new();
        [Tooltip("Times a second what's been done to somebody is sent to them, and the most it can be at once.")]
        [Range(2, 30)] public int hitsPerSecond = 12;
        [Min(1)] public float mostAtOnce = 60f;
        [Tooltip("How big a target a player is, metres.")]
        [Min(0.1f)] public float bodyRadius = 0.78f;
        [Tooltip("Health back for each thing eaten. Not in Hot Pip: he keeps it all.")]
        [Min(0)] public float mealHeals = 4f;
        [Tooltip("Whoever hurt you last gets the credit if you die within this many seconds.")]
        [Min(0)] public float creditFor = 7f;
        [Tooltip("Seconds nothing hurts you after you're put back.")]
        [Min(0)] public float safeFor = 1.6f;

        [Header("Tackling (with no gun)")]
        [Tooltip("The dive: how fast and how high, m/s, how long it lasts, and how long before the next, seconds.")]
        [Min(0)] public float diveSpeed = 13.5f, diveLift = 3.6f, diveSeconds = 0.42f, diveEvery = 1.1f;
        [Tooltip("It catches whoever's this close, metres.")]
        [Min(0)] public float diveReach = 1.55f;
        [Tooltip("What it does to somebody with a gun: damage. And to anybody: how hard they're thrown, m/s, and seconds on the floor.")]
        [Min(0)] public float diveHurts = 34f, diveThrows = 9f, diveLifts = 5f, floorSeconds = 0.85f;
        [Tooltip("Seconds before they can be floored again.")]
        [Min(0)] public float floorAgain = 1.5f;

        [Header("Every match")]
        [Tooltip("Seconds of counting down before it starts.")]
        [Min(0)] public float readySeconds = 3.5f;

        [Header("Hot Pip")]
        [Tooltip("Seconds of holding him, altogether, that wins, and the longest a match goes on.")]
        [Min(1)] public float holdToWin = 75f, pipMatch = 330f;
        [Tooltip("He gets hotter in the gun. After this many seconds he burns whoever has him: this much a second, and this much more every second after that. Loose, he's cool again in this long.")]
        [Min(1)] public float pipHotAfter = 20f;
        [Min(0)] public float pipBurns = 6f, pipBurnsMore = 3.5f, pipCools = 4f;
        [Tooltip("Somebody who has him and hasn't been heard from for this long loses him, seconds.")]
        [Min(0.3f)] public float quietFor = 1.5f;
        [Tooltip("Whoever let go of him can't pick him up again for this long, seconds.")]
        [Min(0)] public float grabAgain = 5f;
        [Tooltip("For this long at the end, holding him counts this many times over.")]
        [Min(0)] public float lastSeconds = 60f, lastTimes = 2f;
        [Tooltip("Seconds it takes to jam him in the gun, and to come back from the dead.")]
        [Min(0)] public float jamSeconds = 1.1f, pipBack = 4f;
        [Tooltip("He's heavy, and he struggles: whoever has him goes at this share of a run, and can't sprint. Dodging still works.")]
        [Range(0.3f, 1)] public float pipWeighs = 0.98f;
        [Tooltip("How near you have to be to pick him up, and how near is near enough without asking, metres.")]
        [Min(0.1f)] public float grabReach = 2.3f, grabTouch = 1.05f;
        [Tooltip("He runs from anybody this close. Each hop: how far, metres, how long it takes and how long between, seconds, and how high.")]
        [Min(0)] public float pipScared = 9f, pipHop = 2.5f, pipHopSeconds = 0.34f, pipHopRest = 0.13f, pipHopHigh = 0.55f;
        [Tooltip("After this many hops he's worn out, for this long.")]
        [Min(1)] public int pipPuff = 7;
        [Min(0)] public float pipPuffed = 1.25f;
        [Tooltip("Torn out of the gun: how far he's thrown, how high, how long it takes, and how long before anybody can catch him.")]
        [Min(0)] public float tossFar = 7f, tossHigh = 4.5f, tossSeconds = 0.95f, tossSafe = 1.25f;
        [Tooltip("What he has to eat before he grows, and how much more each time after that.")]
        [Min(1)] public int pipGrowsOn = 3;
        [Min(0)] public float pipGrowsMore = 0.5f;
        [Tooltip("Every so many times he grows, it's into a different gun.")]
        [Min(0)] public int pipGunEvery = 3;

        [Header("Organ Grinder")]
        [Tooltip("Parts that make a monster, and how long they have to live to win.")]
        [Min(1)] public int monsterParts = 8;
        [Min(0)] public float monsterSeconds = 20f;
        [Min(1)] public float organMatch = 480f, organBack = 6f;
        [Tooltip("Creatures killed for a part, how many more each time for every part they've got on already, and how long it takes to rip one off somebody, from how near. So it's soon quicker to take somebody else's.")]
        [Min(1)] public int killsForPart = 3;
        [Min(0)] public float killsMore = 0.8f;
        [Min(0)] public float ripSeconds = 0.9f, ripReach = 2.6f;
        [Tooltip("With this many parts on, their gun turns into another.")]
        public List<int> newGunAt = new() { 3, 6 };

        [Header("Last Camp")]
        [Tooltip("Creatures on the first night, how many more each night, and times as many for each player after the first.")]
        [Min(1)] public float firstNight = 12f, eachNight = 6f, perPlayer = 0.6f;
        [Tooltip("Seconds they take to all turn up, the longest a night goes on after that, and seconds of peace between.")]
        [Min(1)] public float nightArrives = 32f, nightLasts = 60f, restSeconds = 18f;
        [Tooltip("By the fire you get this much health back a second, this close, unless you've been hurt in the last few seconds.")]
        [Min(0)] public float fireHeals = 5f, fireReach = 5.5f, fireAfter = 3f;
        [Tooltip("How much tougher they are each night, as a share.")]
        [Min(0)] public float tougherNightly = 0.09f;
        [Tooltip("A big one comes every so many nights, and one more of them every so many after that.")]
        [Min(1)] public int bigEvery = 3, moreBigEvery = 6;
        [Tooltip("How much of an elder's usual health it has.")]
        [Range(0.02f, 2)] public float bigHealth = 0.4f;
        [Tooltip("The most there can be about at once.")]
        [Min(1)] public int mostAtOnceAlive = 70;
        [Tooltip("Every so many nights the choice is between guns.")]
        [Min(1)] public int gunsEvery = 3;

        [Header("Creatures in the other two")]
        [Tooltip("How many there are about at the start and by the end, how many more for each player past two, and seconds between them.")]
        [Min(0)] public float fewAbout = 9f, manyAbout = 24f, morePerPlayer = 4f, comeEvery = 0.55f;
        [Tooltip("Seconds until there are as many as there will be.")]
        [Min(1)] public float busyBy = 200f;
        [Tooltip("In those two, this many seconds stand for a night in the list below.")]
        [Min(1)] public float nightWorth = 22f;
        [Tooltip("Nothing turns up closer to anybody than this, metres.")]
        [Min(0)] public float notWithin = 15f;
        public List<Guest> creatures = new();

        [Header("Afterwards")]
        [Tooltip("What people are called at the end, best first. Each goes to one person, and nobody gets two.")]
        public List<PartyAward> awards = new();
        [Tooltip("For anybody left over.")]
        public List<string> otherwise = new();
        [Tooltip("Worn by whoever's won more than anybody else. How wide it is, and where from the head bone: right, up and forward, metres.")]
        public PrefabModel crown;
        [Min(0.05f)] public float crownWide = 0.46f;
        public Vector3 crownAt = new(0f, 0.47f, -0.02f);
        public Vector3 crownLean = new(-6f, 0f, 7f);

        [Header("Robots")]
        [Tooltip("How many come when you practise alone.")]
        [Range(0, 3)] public int practiseWith = 3;
        public List<string> robotNames = new() { "Bolt", "Sprocket", "Gasket" };
        [Tooltip("How fast they run, and sprint after somebody, m/s, how often they hit what they shoot at, and seconds they take to notice anything.")]
        [Min(0)] public float robotRuns = 5.8f, robotSprints = 7.6f;
        [Range(0, 1)] public float robotAim = 0.42f;
        [Min(0)] public float robotThinks = 0.35f;
        [Tooltip("They dive from this close, and shoot from this far, metres.")]
        [Min(0)] public float robotDives = 3.4f, robotShoots = 17f;

        public float Times(string pattern)
        {
            foreach (var g in perGun) if ((g.pattern ?? "") == (pattern ?? "")) return g.times * gunsHurt;
            return gunsHurt;
        }
    }
}
