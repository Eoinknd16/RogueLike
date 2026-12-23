using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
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
    }
}
