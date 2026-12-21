using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Pip's hunger: the more the gun eats and grows, the less the scavenger controls it. Hunger rises
    /// with everything eaten and every mutation level, and passes through stages that make Pip stronger
    /// and more independent: helping the aim, then shooting threats on his own, then taking the aim.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Hunger Config")]
    public class HungerConfig : ScriptableObject
    {
        [Tooltip("The gun's name, shown on the hunger meter.")]
        public string gunName = "Pip";
        [Tooltip("Hunger at the top of the meter.")]
        [Min(1)] public float max = 100f;
        [Tooltip("Hunger per creature eaten (an elder's morsel counts as its whole worth).")]
        [Min(0)] public float perEaten = 0.12f;
        [Tooltip("Hunger per mutation level gained.")]
        [Min(0)] public float perLevel = 2.5f;
        [Tooltip("In order, lowest first. The first stage should start at 0.")]
        public List<HungerStage> stages = new();
    }

    [Serializable]
    public class HungerStage
    {
        public string name = "Docile";
        [Tooltip("Hunger where this stage begins.")]
        [Min(0)] public float start;
        public Color color = Color.green;
        [TextArea] public string description;

        [Header("Stronger")]
        [Min(0)] public float damageMultiplier = 1f;
        [Min(0.1f)] public float fireRateMultiplier = 1f;
        [Tooltip("Extra metres the gun's mouth slurps morsels from.")]
        [Min(0)] public float slurpBonus;
        [Tooltip("Multiplies the tongue's cooldown. Below 1, it lashes more often.")]
        [Min(0.1f)] public float tongueCooldownMultiplier = 1f;

        [Header("Less obedient")]
        [Tooltip("While the player fires, shots bend to an enemy within this many degrees of the crosshair.")]
        [Min(0)] public float assistAngle;
        [Tooltip("While the player isn't firing, Pip shoots awake creatures within this many metres on his own. 0: never.")]
        [Min(0)] public float autoFireRadius;
        [Tooltip("Pip's own shooting also goes for calm creatures, waking their dens.")]
        public bool attacksCalm;
        [Tooltip("While the player fires, Pip turns the shot to any creature within this many metres instead. 0: never.")]
        [Min(0)] public float hijackRadius;
    }
}
