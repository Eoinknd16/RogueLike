using System;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// What time it is in a world and what the weather's doing, with no GameObjects. It keeps its place in the world's
    /// record, so it's saved with everything else and belongs to whoever hosts.
    /// </summary>
    public sealed class SkyClock
    {
        readonly SkyRecord record;
        readonly System.Random rng;
        float turning = 1f;

        public SkyConfig Config { get; }
        /// <summary>0 to 24, and how many midnights there have been.</summary>
        public float Hour => record.hour;
        public int Day => record.day;
        /// <summary>The weather, what it was before, and how far it's got from one to the other.</summary>
        public WeatherDef Weather { get; private set; }
        public WeatherDef Before { get; private set; }
        public float Turned => Mathf.SmoothStep(0f, 1f, turning);
        public bool Turning => turning < 1f;
        /// <summary>It's somewhere between night and day.</summary>
        public bool Twilight => Night01 is > 0f and < 1f;

        public SkyClock(SkyConfig config, SkyRecord sky, int seed)
        {
            Config = config;
            record = sky;
            rng = new System.Random(seed);
            if (!record.started)
            {
                (record.started, record.hour, record.day, record.calm) = (true, Mathf.Repeat(config.startHour, 24f), 0, config.calmMinutes * 60f);
                record.weather = config.weathers.Count > 0 ? config.weathers[0].id : "";
                record.weatherLeft = 0f;
            }
            Weather = Before = config.Weather(record.weather);
        }

        /// <param name="held">The opening isn't over: it stays night, and calm.</param>
        public void Tick(float dt, bool held)
        {
            turning = Mathf.Min(1f, turning + dt / Mathf.Max(0.1f, Config.turnSeconds));
            float hours = dt * 24f / (Config.minutesPerDay * 60f);
            if (held)
            {
                // As far into the night as it's allowed, and no further.
                float left = Mathf.Repeat(Config.heldAt - record.hour, 24f);
                if (left < 12f) Pass(Mathf.Min(hours, left));
                return;
            }
            Pass(hours);
            record.calm = Mathf.Max(0f, record.calm - dt);
            if ((record.weatherLeft -= dt) <= 0f) Turn(Pick());
        }

        void Pass(float hours)
        {
            record.hour += hours;
            while (record.hour >= 24f) { record.hour -= 24f; record.day++; }
        }

        /// <summary>In a friend's world: what the host says the time and the weather are.</summary>
        public void Adopt(SkyRecord host)
        {
            // Close enough is left alone, so the sun doesn't twitch.
            if (host.day != record.day || Mathf.Abs(host.hour - record.hour) > 0.02f) (record.day, record.hour) = (host.day, host.hour);
            if (host.weather != record.weather) Turn(Config.Weather(host.weather));
            record.calm = host.calm;
            // The host turns it, so this never gets to the end first.
            record.weatherLeft = host.weatherLeft + 60f;
        }

        /// <summary>That much later, all at once.</summary>
        public void Skip(float hours) => Pass(Mathf.Max(0f, hours));

        /// <summary>The next time it's this o'clock, all at once.</summary>
        public void Till(float hour) => Pass(Mathf.Repeat(hour - record.hour, 24f));

        /// <summary>The weather starts turning into this.</summary>
        public void Turn(WeatherDef to)
        {
            if (to == null) return;
            if (to != Weather)
            {
                // From wherever it had got to: whichever of the two there's more of.
                Before = Turned < 0.5f ? Before : Weather;
                Weather = to;
                turning = 0f;
            }
            record.weather = to.id;
            record.weatherLeft = 60f * Mathf.Lerp(to.minutes.x, Mathf.Max(to.minutes.x, to.minutes.y), (float)rng.NextDouble());
        }

        // Anything but what it is now, if there's a choice, and nothing rough too soon or twice running.
        WeatherDef Pick()
        {
            float all = 0f;
            bool Can(WeatherDef w) => w != Weather && !(w.rough && (record.calm > 0f || Weather != null && Weather.rough));
            float Likely(WeatherDef w) => Can(w) ? Mathf.Lerp(w.dayWeight, w.nightWeight, Night01) : 0f;
            foreach (var w in Config.weathers) all += Likely(w);
            if (all <= 0f) return Weather;
            float roll = (float)rng.NextDouble() * all;
            foreach (var w in Config.weathers) if ((roll -= Likely(w)) < 0f) return w;
            return Weather;
        }

        /// <summary>1 in the night, 0 in the day, and between the two at dawn and dusk.</summary>
        public float Night01 => NightAt(Config, record.hour);

        public static float NightAt(SkyConfig c, float hour)
        {
            if (hour >= c.dawnHours.y && hour <= c.duskHours.x) return 0f;
            if (hour > c.dawnHours.x && hour < c.dawnHours.y) return 1f - (hour - c.dawnHours.x) / (c.dawnHours.y - c.dawnHours.x);
            if (hour > c.duskHours.x && hour < c.duskHours.y) return (hour - c.duskHours.x) / (c.duskHours.y - c.duskHours.x);
            return 1f;
        }

        /// <summary>The two looks it's between, and how far along.</summary>
        public (LookStyle from, LookStyle to, float t) Looks()
        {
            var c = Config;
            float night = Night01;
            var middle = record.hour < 12f ? c.dawn : c.dusk;
            if (night <= 0f) return (c.day, c.day, 0f);
            if (night >= 1f) return (c.night, c.night, 0f);
            if (middle == null) return (c.day, c.night, Mathf.SmoothStep(0f, 1f, night));
            return night < 0.5f ? (c.day, middle, Mathf.SmoothStep(0f, 1f, night * 2f)) : (middle, c.night, Mathf.SmoothStep(0f, 1f, night * 2f - 1f));
        }

        /// <summary>Whichever's up: how far round from the middle of its way, how high, degrees, and how much of its light there is.</summary>
        public (float round, float high, float light) Sun()
        {
            var c = Config;
            float rise = (c.dawnHours.x + c.dawnHours.y) * 0.5f, set = (c.duskHours.x + c.duskHours.y) * 0.5f, h = record.hour;
            bool sun = h >= rise && h < set;
            float since = sun ? h - rise : Mathf.Repeat(h - set, 24f), whole = sun ? set - rise : 24f - (set - rise), u = Mathf.Clamp01(since / whole);
            var height = sun ? c.sunHeight : c.moonHeight;
            float near = Mathf.Min(since, whole - since) / Mathf.Max(0.05f, c.dimHours);
            return ((u - 0.5f) * c.sweep, Mathf.Lerp(height.x, height.y, Mathf.Sin(u * Mathf.PI)), Mathf.Lerp(c.dimTo, 1f, Mathf.SmoothStep(0f, 1f, near)));
        }

        /// <summary>A share of a thing that only some weathers have, as one turns into the next.</summary>
        public float Share(Func<WeatherDef, float> of) => Mathf.Lerp(Before != null ? of(Before) : 0f, Weather != null ? of(Weather) : 0f, Turned);

        public string Clock => $"{(int)record.hour:00}:{(int)(Mathf.Repeat(record.hour, 1f) * 60f):00}";
        public string Words => $"{(Night01 >= 1f ? "Night" : Night01 <= 0f ? "Day" : record.hour < 12f ? "Dawn" : "Dusk")}, {Clock}{(Weather != null ? $"   {Weather.displayName}" : "")}";
    }
}
