using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The rules of the land outside the Basin, with no GameObjects. On the salt they dry out, and shade, water or a meal
    /// puts it right. In the Hollowroot things see badly and hear well, and flowers listen for shots and scream.
    /// </summary>
    public sealed class RegionSim : IHorizon
    {
        /// <summary>A flower that listens.</summary>
        public sealed class Ear
        {
            public HelpPlace place;
            public RegionDef region;
            public Vector3 at;
            /// <summary>How many shots it's minding, and seconds until it can scream again.</summary>
            public float heard, rest;
            /// <summary>Which way the last one came from.</summary>
            public Vector3 toward = Vector3.forward;
            public bool picked;
            /// <summary>Seconds since it screamed.</summary>
            public float screamed = 100f;
        }

        readonly HordeSim horde;
        float hurtIn;

        public RegionConfig Config { get; }
        /// <summary>Where the player is. Null: in the Basin, or somewhere with no rules.</summary>
        public RegionDef Here { get; private set; }
        /// <summary>How dry they are: 0 fresh, 1 parched.</summary>
        public float Dry { get; private set; }
        /// <summary>They're standing in some shade.</summary>
        public bool Shaded { get; private set; }
        /// <summary>They've enough to worry about: nothing dries out while one of the big ones is after them.</summary>
        public bool Busy { get; set; }
        /// <summary>It's night, 0 to 1. Whoever knows the time sets it.</summary>
        public float Night { get; set; }
        /// <summary>Shade that stays where it is: its middle and how wide.</summary>
        public readonly List<(Vector3 at, float radius)> Shade = new();
        /// <summary>Shade that's going somewhere: asked each step whether it's over them.</summary>
        public readonly List<Func<Vector3, bool>> Moving = new();
        public readonly List<Ear> Ears = new();
        /// <summary>They've crossed into somewhere.</summary>
        public event Action<RegionDef> Entered;
        public event Action<Ear> Turned, Screamed;
        /// <summary>Somebody's fired, from here.</summary>
        public event Action<Vector3> ShotHeard;
        /// <summary>The region's own creatures have been told to leave its flowers alone, or it's been talked round.</summary>
        public bool Quietened { get; set; }

        public RegionSim(RegionConfig config, HordeSim hordeSim)
        {
            Config = config;
            horde = hordeSim;
            horde.Horizon = this;
        }

        public float Breath => Here is { rule: TravelRule.Dry } && Dry >= Config.thirstyFrom ? Config.thirstyBreath : 1f;
        /// <summary>The nearest flower to screaming, of the ones that can hear the player. Null: none can.</summary>
        public Ear Listening { get; private set; }

        public float SightAt(Vector3 p) => Rule(p) == TravelRule.Hush ? Config.hushSight : 1f;
        public float NoiseAt(Vector3 p) => Rule(p) == TravelRule.Hush ? Config.hushNoise : 1f;

        TravelRule Rule(Vector3 p) => Config.At(p)?.rule ?? TravelRule.None;

        /// <summary>One step. Returns what being parched has just cost them.</summary>
        public float Tick(float dt, Vector3 feet, bool alive)
        {
            var now = Config.At(feet);
            if (now != Here)
            {
                Here = now;
                if (now != null && alive) Entered?.Invoke(now);
            }
            TickEars(dt, feet);
            return Parch(dt, feet, alive);
        }

        bool InShade(Vector3 feet)
        {
            foreach (var (at, radius) in Shade)
                if ((at.x - feet.x) * (at.x - feet.x) + (at.z - feet.z) * (at.z - feet.z) < radius * radius && Mathf.Abs(at.y - feet.y) < 7f) return true;
            foreach (var over in Moving) if (over(feet)) return true;
            return false;
        }

        float Parch(float dt, Vector3 feet, bool alive)
        {
            bool dry = Here is { rule: TravelRule.Dry };
            Shaded = dry && InShade(feet);
            if (!alive) { Dry = 0f; hurtIn = 0f; return 0f; }
            if (Busy && dry && !Shaded) return 0f;
            Dry = Mathf.Clamp01(Dry + (dry && !Shaded ? dt / Mathf.Lerp(Config.driesByDay, Config.driesByNight, Night) : -dt / Config.freshens));
            if (Dry < 1f) { hurtIn = Config.parchedEvery * 0.5f; return 0f; }
            if ((hurtIn -= dt) > 0f) return 0f;
            hurtIn += Config.parchedEvery;
            return Config.parchedHurts;
        }

        /// <summary>Something wet went down.</summary>
        public void Freshen(float share) => Dry = Mathf.Clamp01(Dry - share);

        // ---------- flowers ----------

        void TickEars(float dt, Vector3 feet)
        {
            Listening = null;
            foreach (var e in Ears)
            {
                e.screamed += dt;
                e.rest = Mathf.Max(0f, e.rest - dt);
                e.heard = Mathf.Max(0f, e.heard - dt / Config.flowerForgets);
                if (e.picked || Quietened || Flat(e.at - feet) > Config.flowerHears) continue;
                if (Listening == null || e.heard > Listening.heard || e.heard == Listening.heard && Flat(e.at - feet) < Flat(Listening.at - feet)) Listening = e;
            }
        }

        /// <summary>A shot's gone off here, this loud (1 is an ordinary one).</summary>
        public void Heard(Vector3 from, float loud = 1f)
        {
            ShotHeard?.Invoke(from);
            if (Quietened) return;
            foreach (var e in Ears)
            {
                if (e.picked || e.rest > 0f || Flat(e.at - from) > Config.flowerHears) continue;
                bool calm = e.heard < 0.5f;
                Vector3 to = from - e.at;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) e.toward = to.normalized;
                e.heard += loud;
                if (calm) Turned?.Invoke(e);
                if (e.heard >= Config.flowerMinds) Scream(e);
            }
        }

        /// <summary>Something's been hit there. If that was a flower, it's not having it.</summary>
        public void Struck(Vector3 at)
        {
            if (Quietened) return;
            foreach (var e in Ears)
                if (!e.picked && e.rest <= 0f && (e.at + Vector3.up * Config.flowerHigh - at).sqrMagnitude < Config.flowerTouch * Config.flowerTouch) Scream(e);
        }

        void Scream(Ear e)
        {
            (e.heard, e.rest, e.screamed) = (0f, Config.flowerRests, 0f);
            // Everything that can hear it knows just where to go.
            horde.Noise(e.at, Config.flowerCalls);
            Screamed?.Invoke(e);
        }

        static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);
    }

    /// <summary>How far things see, and how far noise carries, from place to place. As shares of the usual.</summary>
    public interface IHorizon
    {
        float SightAt(Vector3 p);
        float NoiseAt(Vector3 p);
    }
}
