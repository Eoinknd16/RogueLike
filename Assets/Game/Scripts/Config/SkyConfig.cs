using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What comes down, or past.</summary>
    public enum Falling { Nothing, Rain, Dust }

    /// <summary>One kind of weather: what it does to whichever look is up, what's in the air, and how it sounds.</summary>
    [Serializable]
    public class WeatherDef
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public string displayName;
        [Tooltip("How likely it is against the others, by day and by night, and how long it lasts, in real minutes.")]
        [Min(0)] public float dayWeight = 1f, nightWeight = 1f;
        public Vector2 minutes = new(3f, 6f);
        [Tooltip("It never comes straight after one of its own kind, and not until the player's had some calm.")]
        public bool rough;

        [Header("On top of the look")]
        [Tooltip("Share of the sun or moon that gets through.")]
        [Range(0, 1.5f)] public float sun = 1f;
        [Tooltip("What the sky, the distance and the haze turn towards, by day and by night, and how far.")]
        public Color tint = Color.white, nightTint = Color.black;
        [Range(0, 1)] public float tinted;
        [Tooltip("The distance and the low haze, times this, and the most the haze hides.")]
        [Min(0)] public float airTimes = 1f, hazeTimes = 1f;
        [Range(0, 1)] public float hazeMost;
        [Tooltip("Share of the sky that's cloud. Below 0: as the look has it.")]
        [Range(-1, 1)] public float clouds = -1f;
        [Tooltip("How far the clouds take the tint, and how many of the stars they hide.")]
        [Range(0, 1)] public float cloudsTinted, hidesStars;
        [Range(-60, 60)] public float saturation;
        [Range(-1, 1)] public float exposure;

        [Header("In the air")]
        public Falling falling;
        [Range(0, 1)] public float amount;
        [Tooltip("Metres a second.")]
        [Min(0)] public float wind = 1f;
        [Tooltip("Seconds between flashes (from, to). 0: no lightning.")]
        public Vector2 lightning;

        [Header("Sound")]
        public AudioClip loop;
        [Range(0, 1)] public float loopVolume = 0.5f;
    }

    /// <summary>
    /// The campaign's sky: which look is night and which is day, how long each lasts, where the sun and the moon go, and
    /// the weather. Looks and sounds only: nothing here changes a fight.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Sky")]
    public class SkyConfig : ScriptableObject
    {
        [Header("Looks")]
        [Tooltip("The look of the middle of the night, and of the day.")]
        public LookStyle night;
        public LookStyle day;
        [Tooltip("Passed through on the way. Empty: straight from one to the other.")]
        public LookStyle dawn, dusk;

        [Header("The clock")]
        [Tooltip("Real minutes for the whole 24 hours.")]
        [Min(1)] public float minutesPerDay = 40f;
        [Tooltip("When it goes from night to day, and back (from, to).")]
        public Vector2 dawnHours = new(5f, 7f), duskHours = new(18.5f, 20.5f);
        [Tooltip("What time a new world starts at. Until Pip's in the gun the clock stops at Held At, so the opening is always at night.")]
        [Range(0, 24)] public float startHour = 22.5f, heldAt = 2.5f;

        [Header("Sun and moon")]
        [Tooltip("How high each is as it comes up, and at its highest, degrees. Low light is long shadows.")]
        public Vector2 sunHeight = new(20f, 52f), moonHeight = new(26f, 46f);
        [Tooltip("How far round each goes from rising to setting, degrees, with the map's own sun direction in the middle.")]
        [Range(0, 180)] public float sweep = 110f;
        [Tooltip("Hours either side of sunrise and sunset that the light's dim, and how dim: it's when the sun and the moon swap.")]
        [Min(0.05f)] public float dimHours = 0.5f;
        [Range(0, 1)] public float dimTo = 0.12f;

        [Header("Weather")]
        [Tooltip("The first is what a new world starts with, and what it is throughout the opening.")]
        public List<WeatherDef> weathers = new();
        [Tooltip("Real minutes after the opening before anything rough, and the seconds one takes to turn into the next.")]
        [Min(0)] public float calmMinutes = 8f, turnSeconds = 22f;
        [Tooltip("How many streaks of rain and of dust there are round the camera at the most.")]
        [Range(0, 1000)] public int rainStreaks = 420, dustStreaks = 180;
        [Tooltip("How long a streak of rain is (from, to) and how thick, metres, and how many drops land a second in a downpour.")]
        public Vector2 rainLength = new(0.9f, 1.9f);
        [Range(0.005f, 0.1f)] public float rainThick = 0.028f;
        [Range(0, 400)] public float rainSplashes = 170f;
        [Tooltip("How much brighter rain is at night, so the moon catches it.")]
        [Range(1, 4)] public float rainAtNight = 2.2f;
        public Color rain = new(0.75f, 0.88f, 1f, 0.42f), dust = new(1f, 0.72f, 0.4f, 0.3f), nightDust = new(0.62f, 0.42f, 0.8f, 0.3f);
        [Tooltip("How bright a flash of lightning is, and the seconds till it's heard (from, to).")]
        [Range(0, 3)] public float flash = 1.1f;
        public Vector2 thunderAfter = new(0.5f, 2.4f);
        public Color bolt = new(0.86f, 0.9f, 1f);
        public SoundSet thunder;

        [Header("Night sounds")]
        public AudioClip nightLoop;
        [Range(0, 1)] public float nightVolume = 0.35f;

        public WeatherDef Weather(string id)
        {
            foreach (var w in weathers) if (w.id == id) return w;
            return weathers.Count > 0 ? weathers[0] : null;
        }
    }
}
