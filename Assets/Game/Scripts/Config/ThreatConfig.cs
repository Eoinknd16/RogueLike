using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What an elder does with somebody it can't reach.</summary>
    public enum ElderAct { Throws, Fires, Leaps }

    /// <summary>
    /// How dangerous the campaign's creatures are. Survival has none of this: there they walk up and bite. Here each rears
    /// up, follows its prey for a moment, picks a line and springs along it, and is open while it gets its breath back.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Threat")]
    public class ThreatConfig : ScriptableObject
    {
        [Serializable]
        public class Spring
        {
            public EnemyFamilyConfig family;
            [Tooltip("How fast it comes once it's seen you, m/s: walkers and floaters, then hoppers. Its family's own charge comes on top.")]
            [Min(0)] public float speed = 4f, hopSpeed = 8f;
            [Tooltip("Seconds a hopper sits between hops once it's after you.")]
            [Min(0)] public float hopRest = 0.35f;
            [Tooltip("Times its family's health.")]
            [Min(0.1f)] public float health = 1f;
            [Tooltip("For the ones that go off: lit from this close, for this long, and share of its speed it keeps meanwhile. Metres and seconds. 0: as its family.")]
            [Min(0)] public float fuseRange, fuse, fusePace;
            [Tooltip("What being hit by it costs. 0: it never springs (bombs).")]
            [Min(0)] public float damage = 10f;
            [Tooltip("It rears up from this close, metres past touching, for this long. The plan wants 0.6 seconds or more.")]
            [Min(0)] public float range = 3f, windup = 0.6f;
            [Tooltip("How fast it springs, m/s, and the furthest it can. It goes as far as it takes to land on you.")]
            [Min(0)] public float lungeSpeed = 10f, lungeMetres = 3.5f;
            [Tooltip("Seconds it stands about afterwards.")]
            [Min(0)] public float rest = 1.1f;

            [Tooltip("From further off it can shoot: this many at once, spread over so many degrees. 0: it can't.")]
            [Min(0)] public int spits;
            [Range(0, 360)] public float spitFan = 40f;
            [Tooltip("From how near to how far, metres, how long it rears up first, and how long between, seconds.")]
            public Vector2 spitRange = new(6f, 15f);
            [Min(0)] public float spitWindup = 0.8f, spitEvery = 4f;
            [Tooltip("How fast it flies, m/s, how big it is, and what being hit costs.")]
            [Min(1)] public float spitSpeed = 12f;
            [Min(0.05f)] public float spitSize = 0.22f;
            [Min(0)] public float spitDamage = 8f;
            [Tooltip("Lobbed to burst this wide where you're going to be, with a ring on the ground first. 0: it flies straight.")]
            [Min(0)] public float spitBurst;
            public Color spitColour = new(1f, 0.8f, 0.3f);
        }

        public List<Spring> springs = new();
        [Tooltip("Share of the wind-up it keeps turning to face you for. After that its line's set, and you can be off it.")]
        [Range(0, 1)] public float follows = 0.6f;
        [Tooltip("How well it leads somebody going sideways, as a share of a perfect lead. Somebody backing straight off it always reaches, if it can jump that far.")]
        [Range(0, 1)] public float leads = 0.65f;
        [Tooltip("In the air it can still turn towards you this fast, degrees a second, and it catches you from this much further than touching, metres.")]
        [Min(0)] public float curves = 60f, swipe = 0.35f;
        [Tooltip("Times as many live in a den as in Survival.")]
        [Min(0.1f)] public float packs = 1.4f;
        [Tooltip("Further off than this they run, at so many times their speed, to get to you together. Metres.")]
        [Min(0)] public float rushBeyond = 8f;
        [Min(1)] public float rush = 1.4f;
        [Tooltip("How many may be rearing or springing at one player at once. The rest circle in and wait.")]
        [Range(1, 12)] public int mostAtOnce = 3;
        [Tooltip("A pack spreads out as it comes: up to this many degrees off the straight way, from this far, closing in by this near.")]
        [Range(0, 80)] public float spreads = 42f;
        public Vector2 spreadBetween = new(4.5f, 16f);
        [Tooltip("Whoever isn't attacking keeps this far off, metres past touching, and circles. So there's a ring round you and not a heap on you.")]
        [Min(0)] public float keepsOff = 2.4f;
        [Tooltip("Share of its speed while it gets its breath back, and how high it comes off the ground as it springs, metres.")]
        [Range(0, 1)] public float restPace = 0.2f;
        [Min(0)] public float rise = 0.35f;
        [Tooltip("Creatures get tougher the further they live from where the campaign starts: times their health and damage right beside it, and then (with their speed) at this many metres.")]
        [Min(0.1f)] public float nearHealth = 1f, nearDamage = 1f;
        [Min(1)] public float farMetres = 650f;
        [Min(0.1f)] public float farHealth = 1.5f, farDamage = 1.25f, farSpeed = 1.1f;

        [Header("Dens")]
        [Tooltip("Seconds before a dead one's place in its den is taken, and how far off everybody has to be, metres. 0: as in Survival.")]
        [Min(0)] public float refillSeconds, refillAway;
        [Tooltip("Damage it takes to kill any elder, whatever it's made of. 0: by its family.")]
        [Min(0)] public float elderTakes;
        [Tooltip("What each species' elder does about somebody who keeps back. One species can have several, and picks whichever fits.")]
        public List<ElderMove> elderMoves = new();
        [Tooltip("An elder rears up for at least this long before it bites, seconds, and its bite does so many times what its family's and its size say.")]
        [Min(0)] public float elderBiteWindup = 0.6f, elderBites = 0.7f;
        [Tooltip("A burrowing elder comes up from so many times as far off as its family, and stays up at least this long, seconds.")]
        [Min(0)] public float elderUpFrom = 2.2f, elderStaysUp = 4f;
        [Tooltip("With this share of its health left it calls for help, once: this many of its own. After that it rests less, by so many times.")]
        [Range(0, 1)] public float elderCallsAt = 0.5f;
        [Range(0, 12)] public int elderCalls = 4;
        [Min(1)] public float elderHurries = 1.4f;
        [Tooltip("{0} is its name, {1} is how many came.")]
        public string elderCallTitle, elderCallLine, elderCallOne;
        [Tooltip("Seconds after a stun before the same one can be stunned again.")]
        [Min(0)] public float stunAgain;

        /// <summary>One way an elder has of getting at somebody it can't reach.</summary>
        [Serializable]
        public class ElderMove
        {
            public EnemyFamilyConfig family;
            [Tooltip("Throws: lobbed, each with a ring where it'll burst. Fires: straight at them. Leaps: the elder itself, with a ring where it'll land.")]
            public ElderAct act;
            [Tooltip("From how near to how far, metres past touching.")]
            public Vector2 between = new(6f, 26f);
            [Tooltip("How long it rears up first, and how long before it does anything else like it. Seconds.")]
            [Min(0.3f)] public float windup = 0.75f;
            [Min(0)] public float rests = 4f;
            [Tooltip("What being hit costs, wherever it lives, and how wide it bursts, metres.")]
            [Min(0)] public float damage = 14f, wide = 2.5f;
            [Tooltip("Seconds in the air, for what's thrown and for a leap.")]
            [Min(0.3f)] public float seconds = 1.2f;
            [Tooltip("How many. Spread is metres between them for what's thrown, and degrees for what's fired (360: all round).")]
            [Range(1, 30)] public int many = 1;
            [Min(0)] public float spread = 4f;
            [Tooltip("How fast what's fired goes, m/s, and how big it is.")]
            [Min(1)] public float speed = 12f;
            [Min(0.05f)] public float size = 0.3f;
            [Tooltip("How high a leap goes, metres. Low is a charge.")]
            [Min(0)] public float height = 4f;
            public Color colour = Color.white;
        }

        /// <summary>How frightened they are of somebody wearing this much, and what they do about it.</summary>
        [Serializable]
        public class Fear
        {
            [Tooltip("Ranks of parts being worn that bring it on (a found gun counts as one).")]
            [Min(0)] public int ranks;
            [Tooltip("How many may attack at once, how many times as many live in a den, and how many times as much it takes to kill an ordinary one. Elders and bosses aren't afraid of anybody.")]
            [Range(1, 12)] public int atOnce = 4;
            [Min(0.1f)] public float packs = 1f, tougher = 1f;
            [Tooltip("How many come looking for them, and every how many seconds. 0: nobody does.")]
            [Min(0)] public int party;
            [Min(0)] public float every;
            public string title, line;
        }

        [Header("Fear: the more of them you wear, the worse it gets")]
        [Tooltip("In order. The first is a bare gun's.")]
        public List<Fear> fears = new();
        [Tooltip("When it goes down again.")]
        public string calmTitle, calmLine;
        [Tooltip("A hunting party arrives from this far off, metres. Its leader is this big and has this many times the health, and killing it teaches this much.")]
        public Vector2 partyFrom = new(45f, 60f);
        [Min(0.1f)] public float leaderScale = 1.45f, leaderHealth = 4f;
        [Min(0)] public int partyPays = 10;
        [Tooltip("None this near the camp or a table, metres, or with this many already awake.")]
        [Min(0)] public float partyQuiet = 60f;
        [Min(0)] public int partyCrowd = 4;
        [Tooltip("{0} is how many and of what.")]
        public string partyTitle, partyLine, leaderTitle;
        public SoundSet partyHorn = new();

        /// <summary>How frightened they are of this many ranks: a place in Fears. 0 with none.</summary>
        public int FearOf(int ranks)
        {
            int at = 0;
            for (int i = 0; i < fears.Count; i++) if (ranks >= fears[i].ranks) at = i;
            return at;
        }

        /// <summary>The biggest a den ever gets, times its usual.</summary>
        public float MostPacks
        {
            get
            {
                float most = 1f;
                foreach (var f in fears) most = Mathf.Max(most, f.packs);
                return most;
            }
        }
    }
}
