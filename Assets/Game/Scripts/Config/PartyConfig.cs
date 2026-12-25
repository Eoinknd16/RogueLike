using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Something different about a match. Three are drawn before each one and everybody votes; in Last Camp they're what
    /// the nights are called. A 0 or an empty list leaves things as they usually are.
    /// </summary>
    [Serializable]
    public class PartyTwist
    {
        public string title, line;
        [Tooltip("The games it can come up in, and in Last Camp the first night it can be.")]
        public bool hotPip, organGrinder, lastCamp;
        [Min(1)] public int fromNight = 2;
        [Tooltip("The look it's played in. Empty: the game's own.")]
        public LookStyle look;

        [Header("Creatures")]
        [Tooltip("Only these come.")]
        public List<EnemyFamilyConfig> only = new();
        [Tooltip("Times as many, times the health, times the bite and times the size.")]
        [Min(0.05f)] public float creatures = 1f, tough = 1f, bites = 1f, size = 1f;
        [Tooltip("A big one every so many seconds.")]
        [Min(0)] public float bigEvery;
        [Tooltip("Acid comes down every so many seconds, so many globs for each player.")]
        [Min(0)] public float rainEvery;
        [Min(0)] public int rainDrops;

        [Header("Players")]
        [Tooltip("Their health.")]
        [Min(0)] public float health;
        [Tooltip("Meals don't heal anybody, and this share of the damage they do to other players does.")]
        public bool noMeals;
        [Range(0, 2)] public float drains;
        [Tooltip("Everybody's gun changes every so many seconds, and everything everybody's wearing goes to the next one along.")]
        [Min(0)] public float gunsEvery, swapEvery;
        [Tooltip("Organ Grinder: parts everybody starts with. And whoever has the most is marked, and worth two.")]
        [Min(0)] public int startParts;
        public bool bounty;

        [Header("Hot Pip")]
        [Min(0)] public float holdToWin, hotAfter, grabAgain;
        [Tooltip("Times he's grown before it starts, and what he has to eat to grow again.")]
        [Min(0)] public int startGrown, growsOn;
        [Tooltip("One good dive has him loose. And whoever hasn't got him can jump twice.")]
        public bool oneDive, chasersJump;

        [Header("The arena")]
        [Tooltip("The edge comes in to this far from the middle, metres, over so many seconds.")]
        [Min(0)] public float closesTo, closesIn;
        [Tooltip("The lamps are out, and nobody can see a name from further than a few metres.")]
        public bool dark;

        public bool For(PartyGame game, int night) => game switch { PartyGame.HotPip => hotPip, PartyGame.OrganGrinder => organGrinder, _ => lastCamp && night >= fromNight };
    }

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
        [Tooltip("Seconds everybody has to vote on what's different about it, and seconds after one ends before the next begins by itself. 0: when the host says.")]
        [Min(0)] public float pickSeconds = 10f, nextIn = 20f;
        public List<PartyTwist> twists = new();
        [Tooltip("The one that isn't one.")]
        public string plainTitle = "No surprises", plainLine = "Just the game, as it comes.";
        [Tooltip("What acid rain does: damage, how wide, metres, and seconds of warning.")]
        [Min(0)] public float rainHurts = 16f, rainWide = 2.4f, rainWarns = 1.1f;
        [Tooltip("What being outside the edge costs, once it's come in: health a second.")]
        [Min(0)] public float edgeHurts = 8f;
        [Tooltip("How wide the line on the ground is that shows where the edge has got to, metres.")]
        [Min(0.05f)] public float fenceWide = 0.55f;

        [Header("Kicking things (with no gun)")]
        [Tooltip("Diving into a creature sends it where you're looking: how fast along and up, m/s, and what it does where it lands, how wide. And a bomb.")]
        public Vector2 bootWay = new(17f, 7f);
        [Min(0)] public float bootGravity = 20f, bootHurts = 16f, bootWide = 1.8f, bombHurts = 34f, bombWide = 3.5f;
        [Tooltip("Share of a dive's damage somebody takes who's only just been floored: they can't be floored again yet, but it isn't nothing.")]
        [Range(0, 1)] public float diveAgain = 0.2f;
        [Tooltip("What a dive does when there are only two of them.")]
        [Min(0)] public float diveHurtsOfTwo = 51f;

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

        [Header("Hot Pip: his warm spot")]
        [Tooltip("Held in it he counts this many times over. How wide it is, metres, seconds before the first, how long each stays, and how long between.")]
        [Min(0)] public float spotTimes = 3f;
        [Min(0.5f)] public float spotWide = 6f;
        [Min(0)] public float spotFirst = 18f, spotStays = 20f, spotGap = 8f;
        [Tooltip("How far each is from the last, and the furthest it can be from the middle, metres. And how long before it lights it's marked, seconds.")]
        public Vector2 spotFrom = new(26f, 44f);
        [Min(0)] public float spotMost = 40f, spotWarns = 6f;

        [Header("Organ Grinder")]
        [Tooltip("Parts that make a monster, and how long they have to live to win.")]
        [Min(1)] public int monsterParts = 8;
        [Min(0)] public float monsterSeconds = 20f;
        [Min(1)] public float organMatch = 480f, organBack = 6f;
        [Tooltip("Creatures killed for a part, how many more each time for every part they've got on already, and how long it takes to rip one off somebody, from how near. So it's soon quicker to take somebody else's.")]
        [Min(1)] public int killsForPart = 3;
        [Min(0)] public float killsMore = 0.8f;
        [Min(0)] public float ripSeconds = 0.9f, ripReach = 2.6f;
        [Tooltip("The most that can be ripped off one body.")]
        [Min(1)] public int mostRips = 3;
        [Tooltip("The monster: how big, how much more health, and health back for each player it kills. And how soon everybody else is back while there is one, seconds.")]
        [Min(1)] public float monsterSize = 1.35f;
        [Min(0)] public float monsterHealth = 150f, monsterEats = 50f, monsterBack = 3f;
        [Tooltip("Something big turns up after this long, and every so often after that, seconds. Everybody who hurts it grows a part, and whoever kills it grows two. 0: never.")]
        [Min(0)] public float prizeFirst = 35f, prizeEvery = 50f;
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
        [Tooltip("A boss comes every so many nights, the Mother Toad and the Brassback by turns. 0: never.")]
        [Min(0)] public int bossEvery = 4;
        [Tooltip("Share of its campaign health, how much more each time round, how far from the fire it turns up, metres, and share of the usual creatures that night.")]
        [Min(0.01f)] public float bossHealth = 0.3f, bossAgain = 0.5f, bossFrom = 26f, bossCrowd = 0.4f;
        [Tooltip("What a boss night's called, and what to do about each.")]
        public string bossNightTitle = "Boss night", toadLine = "Shoot her throat while it's open. Hit a bell to stun her", brassLine = "Make him charge a rock, then shoot his belly", bossTomorrow = "Tomorrow: a boss. Get ready";
        [Tooltip("How much of an elder's usual health it has.")]
        [Range(0.02f, 2)] public float bigHealth = 0.4f;
        [Tooltip("The most there can be about at once.")]
        [Min(1)] public int mostAtOnceAlive = 70;
        [Tooltip("Every so many dawns, one of the choices is a gun.")]
        [Min(1)] public int gunsEvery = 3;
        [Tooltip("Dawn gives back this share of their health, and whoever was dead comes back with this much.")]
        [Range(0, 1)] public float dawnHeals = 0.35f, dawnWakes = 0.5f;
        [Tooltip("They come in so many waves, each from one side: this many degrees of it.")]
        [Range(1, 8)] public int waves = 3;
        [Range(10, 360)] public float waveArc = 70f;
        [Tooltip("The third choice is a rank better, at a price: so many more tomorrow, a share of their health gone, or no fire.")]
        [Min(0)] public float bargainMore = 0.25f;
        [Range(0.05f, 1)] public float bargainHalf = 0.5f;
        [Tooltip("What those are called, in that order.")]
        public List<string> prices = new() { "But a quarter more of them come tomorrow", "But you start tomorrow on half health", "But there's no fire tomorrow" };
        [Tooltip("If the sun comes up on a night that isn't finished there's nothing to choose, a short rest, and up to this many of what's left come back tomorrow.")]
        [Min(0)] public int mostCarried = 30;
        [Min(0)] public float badRest = 9f;

        [Header("Creatures in the other two")]
        [Tooltip("How many there are about at the start and by the end, how many more for each player past two, and seconds between them.")]
        [Min(0)] public float fewAbout = 9f, manyAbout = 24f, morePerPlayer = 4f, comeEvery = 0.55f;
        [Tooltip("Seconds until there are as many as there will be.")]
        [Min(1)] public float busyBy = 200f;
        [Tooltip("In those two, this many seconds stand for a night in the list below.")]
        [Min(1)] public float nightWorth = 22f;
        [Tooltip("Nothing turns up closer to anybody than this, metres.")]
        [Min(0)] public float notWithin = 15f;
        [Tooltip("When somebody has Pip, or somebody's the monster, they come up this far round them, metres.")]
        public Vector2 comeRound = new(24f, 32f);
        [Tooltip("Times the damage they do: at the start and once it's busy, and in Last Camp on the first night and so much more each night.")]
        [Min(0)] public float bitesFrom = 1.25f, bitesTo = 2f, bitesFirstNight = 1.15f, bitesNightly = 0.07f;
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
