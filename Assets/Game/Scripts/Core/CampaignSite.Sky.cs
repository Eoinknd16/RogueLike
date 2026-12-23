using UnityEngine;

namespace Roguelike
{
    /// <summary>The time of day and the weather, for this world.</summary>
    public partial class CampaignSite
    {
        void InitSky()
        {
            if (run.Map != null) NightLamps.Build(cfg.lamps, session.Sky, mats, transform);
            if (session.Sky == null) return;
            WeatherView.Build(session.Sky, run, mats, transform, () => run.Player != null && cfg.mapArea.Contains(new Vector2(run.Player.transform.position.x, run.Player.transform.position.z)),
                (set, at, pitch) => PlaySound?.Invoke(set, at, pitch));
        }

        /// <summary>What the time is, and the weather. Null: this world has neither.</summary>
        public string SkyWords => session.Sky?.Words;

        /// <summary>For testing: an hour later, or the next kind of weather.</summary>
        public string LaterForTesting()
        {
            session.Sky?.Skip(1f);
            return SkyWords;
        }

        public string WeatherForTesting()
        {
            var sky = session.Sky;
            if (sky == null || sky.Config.weathers.Count == 0) return null;
            sky.Turn(sky.Config.weathers[(sky.Config.weathers.IndexOf(sky.Weather) + 1) % sky.Config.weathers.Count]);
            return SkyWords;
        }
    }
}
