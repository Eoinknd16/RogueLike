using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What an attribute's choice at 20 points does.</summary>
    public enum Perk
    {
        None,
        /// <summary>Nearly dead, hits do a share less for some seconds, once in a while.</summary>
        Stubborn,
        /// <summary>Something big going down fills a flask swig.</summary>
        Pickings,
        /// <summary>One more jump in mid-air.</summary>
        AirStep,
        /// <summary>The first seconds of a sprint are free.</summary>
        LightStart,
        /// <summary>Slower than this many metres a second, hits don't shove and do a share less.</summary>
        Braced,
        /// <summary>Heavy guns don't slow you.</summary>
        StrongWrist,
        /// <summary>Slides steer this much harder and keep their speed.</summary>
        FreeSlide,
        /// <summary>A dodge's opening is this much longer.</summary>
        LongDodge,
        /// <summary>After some seconds without firing, a shot does this many times the damage.</summary>
        FirstShot,
        /// <summary>A kill readies the gun at once.</summary>
        KillReady,
        /// <summary>Poison, stuns and slowness last this share longer.</summary>
        LongStatus,
        /// <summary>Pip eats what's dropped from this many metres further.</summary>
        LongArms,
        /// <summary>The map shows doors, guns and what's on the roads before they're found.</summary>
        Nose,
        /// <summary>One kill in this many teaches several times as much.</summary>
        Lesson,
        /// <summary>The tongue reaches this share further.</summary>
        LongTongue,
        /// <summary>This much more health from every creature eaten.</summary>
        GoodMeal,
    }

    /// <summary>One of the things an attribute offers once it has enough points.</summary>
    [Serializable]
    public class AttributeChoice
    {
        [UnityEngine.Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public string displayName;
        public string line;
        public Perk perk;
        [UnityEngine.Tooltip("What it does, how much: see the perk.")]
        public float amount;
        [UnityEngine.Tooltip("How long, for the ones that are timed.")]
        public float seconds;
        [UnityEngine.Tooltip("How long before it can happen again, or one time in this many.")]
        public float every;
    }

    /// <summary>The choices a character's made, at work in a fight. With none, everything here changes nothing (survival).</summary>
    public sealed class PerkSim
    {
        readonly List<AttributeChoice> all = new();
        float holding, wait, idle = 100f, speed;
        Vector3 last;

        /// <summary>Stubborn has just kicked in.</summary>
        public event Action Held;

        public bool Holding => holding > 0f;
        /// <summary>Hits don't shove.</summary>
        public bool Steady { get; private set; }

        public void Use(IReadOnlyList<AttributeChoice> chosen)
        {
            all.Clear();
            if (chosen != null) all.AddRange(chosen);
        }

        public AttributeChoice Get(Perk perk)
        {
            foreach (var c in all) if (c.perk == perk) return c;
            return null;
        }

        public float Amount(Perk perk) => Get(perk)?.amount ?? 0f;

        public void Tick(float dt, Vector3 feet)
        {
            holding = Mathf.Max(0f, holding - dt);
            wait = Mathf.Max(0f, wait - dt);
            idle += dt;
            Vector3 moved = feet - last;
            last = feet;
            moved.y = 0f;
            float now = dt > 0f ? moved.magnitude / dt : 0f;
            speed = now > 40f ? 0f : Mathf.Lerp(speed, now, 1f - Mathf.Exp(-14f * dt));   // over that, they were put somewhere
            Steady = Get(Perk.Braced) is { } b && speed < b.seconds;
        }

        /// <summary>What's left of this step's damage.</summary>
        public float Defend(float damage, PlayerHealth health)
        {
            if (damage <= 0f) return damage;
            if (Steady) damage *= 1f - Mathf.Clamp01(Amount(Perk.Braced));
            if (Get(Perk.Stubborn) is not { } s) return damage;
            if (holding <= 0f && wait <= 0f && health.Current - damage < health.Max * 0.25f)
            {
                (holding, wait) = (s.seconds, s.every);
                Held?.Invoke();
            }
            return holding > 0f ? damage * (1f - Mathf.Clamp01(s.amount)) : damage;
        }

        /// <summary>The gun went off.</summary>
        public void Fired() => idle = 0f;

        public float Damage => Get(Perk.FirstShot) is { } f && idle >= f.seconds ? Mathf.Max(1f, f.amount) : 1f;
    }
}
