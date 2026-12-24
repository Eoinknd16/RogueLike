using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Plays every sound from <see cref="SoundConfig"/>: a pool of voices for effects, two sources for
    /// cross-fading ambience beds. It lives for the whole session; each new world is bound with
    /// <see cref="Bind"/>. Sounds come from events on the run, plus a little polling of things that have no
    /// event (the tongue, creature wind-ups and hops). Every set has a gap and a voice cap, so a horde
    /// can't turn a sound into noise.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public enum UiCue { Navigate, Confirm, Back, Pause, RunStart, RunEnd }

        sealed class Voice
        {
            public AudioSource source;
            public SoundSet set;
            public float started;
        }

        SoundConfig cfg;
        readonly List<Voice> voices = new();
        readonly Dictionary<SoundSet, float> lastPlayed = new();
        readonly Dictionary<SoundSet, int> lastClip = new();
        AudioSource[] beds;
        int bed;
        AudioClip wantedBed;
        Transform listener;

        // The bound run.
        RunController run;
        PlayerController player;
        CharacterAnimator animator;
        readonly Dictionary<EnemyFamilyConfig, FamilySounds> familySounds = new();
        FamilySounds[] byFamily;
        bool[] armoured;
        float[] lastAttack, lastHop, lastFuse;
        bool tongueOut, tongueLatched;
        float shieldFlash;
        int slams;
        float chatterIn;
        bool inRun;
        readonly RaycastHit[] groundHits = new RaycastHit[8];

        public void Init(SoundConfig config)
        {
            cfg = config;
            for (int i = 0; i < Mathf.Max(1, cfg.voices); i++)
            {
                var go = new GameObject("Voice " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = cfg.minDistance;
                s.maxDistance = cfg.maxDistance;
                s.dopplerLevel = 0f;
                voices.Add(new Voice { source = s, started = -1f });
            }
            beds = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = true;
                s.spatialBlend = 0f;
                s.volume = 0f;
                beds[i] = s;
            }
            ApplyVolume();
            GameMenu.Cue += OnUiCue;
            SurgeryStage.Sounded += OnSurgery;
        }

        void OnDestroy()
        {
            GameMenu.Cue -= OnUiCue;
            SurgeryStage.Sounded -= OnSurgery;
        }

        void OnSurgery(SurgeryCue cue) => Play(cue switch
        {
            SurgeryCue.Pick => cfg.surgeryPick,
            SurgeryCue.Slam => cfg.surgerySlam,
            SurgeryCue.Staple => cfg.surgeryStaple,
            SurgeryCue.Stretch => cfg.surgeryStretch,
            SurgeryCue.Rip => cfg.surgeryRip,
            SurgeryCue.Scream => cfg.surgeryScream,
            SurgeryCue.Whimper => cfg.surgeryWhimper,
            _ => cfg.surgeryRefuse,
        });

        /// <summary>Sets the master level from the settings. Call after changing them.</summary>
        public static void ApplyVolume() => AudioListener.volume = GameSettings.SoundVolume;

        public void Bind(RunController runController, CharacterAnimator characterAnimator, Transform listenerTransform)
        {
            run = runController;
            hushed = 0f;
            player = run.Player;
            animator = characterAnimator;
            listener = listenerTransform;
            var sim = run.Sim;
            var horde = run.Horde;
            var families = run.Config.families;

            familySounds.Clear();
            foreach (var fs in cfg.families) if (fs.family != null) familySounds[fs.family] = fs;
            byFamily = new FamilySounds[families.Count];
            armoured = new bool[families.Count];
            for (int f = 0; f < families.Count; f++)
            {
                familySounds.TryGetValue(families[f], out byFamily[f]);
                armoured[f] = families[f].damageTakenMultiplier < 0.99f;
            }
            int n = horde.Position.Length;
            lastAttack = new float[n];
            lastHop = new float[n];
            lastFuse = new float[n];
            for (int i = 0; i < n; i++) { lastAttack[i] = -1f; lastHop[i] = -1f; lastFuse[i] = -1f; }
            tongueOut = tongueLatched = false;
            shieldFlash = 0f;
            slams = 0;
            chatterIn = Random.Range(cfg.chatterInterval.x, cfg.chatterInterval.y);

            // Pip.
            sim.Gun.Fired += () => Play(run.GunInUse != null && !run.GunInUse.shotSound.IsEmpty ? run.GunInUse.shotSound : cfg.shot);
            sim.Gun.Fired += () => { if (sim.Gun.TimedShot) Play(run.GunInUse.breath.timedSound); };
            sim.Payloads.Bounced += (at, speed) => { if (run.GunInUse != null && run.GunInUse.payload != null) Play(run.GunInUse.payload.bounceSound, at); };
            sim.Gun.Spin.Started += () => { if (run.GunInUse != null && run.GunInUse.spin != null) Play(run.GunInUse.spin.spinSound); };
            sim.Gun.Spin.Overheat += () => { if (run.GunInUse != null && run.GunInUse.spin != null) Play(run.GunInUse.spin.overheatSound); };
            sim.Gun.Spin.Ready += () => { if (run.GunInUse != null && run.GunInUse.spin != null) Play(run.GunInUse.spin.readySound); };
            sim.Gun.Burst.Released += () => { if (run.GunInUse != null && run.GunInUse.burst != null) Play(run.GunInUse.burst.cleanSound); };
            sim.Gun.Breath.Started += () => { if (run.GunInUse != null && run.GunInUse.breath != null) Play(run.GunInUse.breath.drawSound); };
            sim.Gun.Breath.Caught += () => { if (run.GunInUse != null && run.GunInUse.breath != null) Play(run.GunInUse.breath.heldSound); };
            sim.Gun.Breath.Lost += () => { if (run.GunInUse != null && run.GunInUse.breath != null) Play(run.GunInUse.breath.lostSound); };
            sim.SporeFeed.Thrown += () => Play(run.GunInUse != null && !run.GunInUse.shotSound.IsEmpty ? run.GunInUse.shotSound : cfg.shot);
            sim.SporeFeed.Sprayed += () => { if (run.GunInUse != null && run.GunInUse.spores != null) Play(run.GunInUse.spores.spraySound); };
            sim.SporeFeed.Empty += () => { if (run.GunInUse != null && run.GunInUse.spores != null) Play(run.GunInUse.spores.emptySound); };
            sim.SporeFeed.Burst += (at, radius) => { if (run.GunInUse != null && run.GunInUse.spores != null) Play(run.GunInUse.spores.burstSound, at); };
            sim.Eating.Eaten += (family, count) => Play(cfg.swallow);
            if (sim.Hunger != null) sim.Hunger.StageChanged += stage => Play(stage >= cfg.angryFromStage ? cfg.angry : cfg.hungry);
            run.Mutations.LevelChanged += (m, level) => { if (level > 0) Play(cfg.mutationGain); };

            // The scavenger.
            sim.Health.Damaged += taken => Play(cfg.hurt);
            var motor = player.Motor;
            if (motor != null)
            {
                motor.Jumped += () => Play(cfg.jump);
                motor.AirJumped += () => Play(cfg.airJump);
                motor.Landed += fall => { if (fall >= cfg.landMinFallSpeed) Step(s => s.land); };
            }
            player.Dashed += () => { Play(cfg.dash); if (cfg.scuffOnDash) Step(s => s.scuff); };
            player.Slid += () => { Play(cfg.slide); if (cfg.scuffOnDash) Step(s => s.scuff); };
            if (animator != null) animator.Footstep += OnFootstep;

            // Hits and deaths.
            run.Bullets.Hit += (at, id, secondary) =>
            {
                if (secondary) { Play(cfg.ricochet, at); return; }
                int f = id >= 0 && id < horde.Family.Length ? horde.Family[id] : -1;
                Play(f >= 0 && armoured[f] ? cfg.armourHit : cfg.fleshHit, at);
            };
            run.Bullets.HitWall += at => Play(cfg.wallHit, at);
            horde.Killed += (family, at, byPlayer) => Play(cfg.enemyDeath, at);
            horde.Exploded += (at, radius) => Play(cfg.explosion, at);
            sim.Frame.LuckyShot += () => Play(cfg.spineBurst);
            sim.Frame.Snapped += at => Play(cfg.bite, at);
            if (sim.Toad != null) sim.Toad.Sounded += (set, at) => Play(set, at);
            if (sim.Brassback != null)
            {
                var b = sim.Brassback;
                b.Sounded += (set, at) => Play(set, at);
                // Off the tub or the claws: he rings.
                run.Bullets.Hit += (at, id, secondary) => { if (b.Fighting && horde.IsAlive(id) && horde.Driven[id] && horde.Softness[id] < 0.7f && (at - b.Position).sqrMagnitude < 40f) Play(b.Config.clang, at); };
            }
            if (sim.Thief != null) sim.Thief.Sounded += (set, at) => Play(set, at);
            void Husk(HuskSim h)
            {
                h.Sounded += (set, at) => Play(set, at);
                h.Died += () => Play(h.Config.rip, h.Position);
            }
            if (sim.Husk != null) Husk(sim.Husk);
            sim.HuskCame += Husk;
            if (sim.Shots != null) sim.Shots.Ended += (at, burst, color) => Play(burst > 0f ? cfg.spineBurst : cfg.wallHit, at);
            if (run.Flask != null) run.Flask.Drunk += () => Play(cfg.swallow);
            horde.SlamStarted += (id, radius, windup) => Play(cfg.elderSlam, horde.Position[id]);
        }

        void OnUiCue(UiCue cue)
        {
            switch (cue)
            {
                case UiCue.Navigate: Play(cfg.uiNavigate); break;
                case UiCue.Confirm: Play(cfg.uiConfirm); break;
                case UiCue.Back: Play(cfg.uiBack); break;
                case UiCue.Pause: Play(cfg.uiPause); break;
                case UiCue.RunStart: Play(cfg.runStart); break;
                case UiCue.RunEnd: Play(cfg.runEnd); break;
            }
        }

        // ---------- playing ----------

        /// <summary>Plays a flat (non-spatial) sound, or a spatial one at the listener.</summary>
        public void Play(SoundSet set) => Play(set, listener != null ? listener.position : Vector3.zero);

        public void Play(SoundSet set, Vector3 at, float volumeScale = 1f, float pitchScale = 1f)
        {
            if (cfg == null || set == null || set.IsEmpty) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(set, out float last) && now - last < set.minGap) return;
            if (set.spatial && listener != null && (at - listener.position).sqrMagnitude > cfg.maxDistance * cfg.maxDistance) return;

            int playing = 0;
            Voice free = null, oldest = null;
            foreach (var v in voices)
            {
                bool busy = v.source.isPlaying;
                if (busy && v.set == set) playing++;
                if (!busy) { free ??= v; continue; }
                if (oldest == null || v.started < oldest.started) oldest = v;
            }
            if (playing >= Mathf.Max(1, set.maxVoices)) return;
            var voice = free ?? oldest;
            if (voice == null) return;

            lastPlayed[set] = now;
            var s = voice.source;
            s.Stop();
            s.clip = PickClip(set);
            s.volume = set.volume * volumeScale;
            s.pitch = set.pitch * pitchScale * (1f + Random.Range(-set.pitchJitter, set.pitchJitter));
            s.spatialBlend = set.spatial ? 1f : 0f;
            s.transform.position = at;
            s.Play();
            voice.set = set;
            voice.started = now;
        }

        AudioClip PickClip(SoundSet set)
        {
            int n = set.clips.Length;
            lastClip.TryGetValue(set, out int prev);
            int i = Random.Range(0, n);
            if (n > 1 && i == prev) i = (i + 1 + Random.Range(0, n - 1)) % n;
            lastClip[set] = i;
            return set.clips[i];
        }

        // ---------- footsteps ----------

        void OnFootstep(float speed)
        {
            var surface = Surface();
            if (surface == null) return;
            Play(speed >= cfg.runSpeed ? surface.run : surface.walk);
            if (speed >= cfg.runSpeed && Random.value < cfg.gearChance) Play(cfg.gear);
        }

        void Step(System.Func<SurfaceSounds, SoundSet> pick)
        {
            var surface = Surface();
            if (surface != null) Play(pick(surface));
        }

        // What the scavenger is standing on, from the name of the collider under its feet.
        SurfaceSounds Surface()
        {
            if (cfg.surfaces.Count == 0) return null;
            var fallback = cfg.surfaces[Mathf.Clamp(cfg.defaultSurface, 0, cfg.surfaces.Count - 1)];
            if (player == null) return fallback;
            Vector3 from = player.transform.position + Vector3.up * 0.5f;
            int hits = Physics.RaycastNonAlloc(from, Vector3.down, groundHits, 1.5f, ~0, QueryTriggerInteraction.Ignore);
            Collider ground = null;
            float best = float.MaxValue;
            for (int i = 0; i < hits; i++)
            {
                var c = groundHits[i].collider;
                if (c is CharacterController || c.transform.IsChildOf(player.transform)) continue;
                if (groundHits[i].distance < best) { best = groundHits[i].distance; ground = c; }
            }
            if (ground == null) return fallback;
            for (var t = ground.transform; t != null; t = t.parent)
            {
                string name = t.name;
                foreach (var s in cfg.surfaces)
                {
                    if (s.keywords == null) continue;
                    foreach (var k in s.keywords)
                        if (!string.IsNullOrEmpty(k) && name.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) return s;
                }
            }
            return fallback;
        }

        // ---------- every frame ----------

        void LateUpdate()
        {
            if (cfg == null) return;
            // The menu scene has its own bed; the intro has its own soundtrack, so no bed under it.
            bool menuScene = GameMenu.InMenuScene;
            inRun = !menuScene;
            wantedBed = GameMenu.Current == GameMenu.Screen.Intro ? null : !menuScene ? cfg.runAmbience : cfg.menuAmbience;
            UpdateBeds();
            if (run == null || run.Sim == null || !inRun || GameMenu.Frozen) return;
            var sim = run.Sim;

            // The tongue has no events: watch it go out, latch on and come back.
            var tongue = sim.Tongue;
            if (tongue != null)
            {
                bool outNow = tongue.IsOut, latched = tongue.Grabbed >= 0;
                Vector3 mouth = run.Gun != null ? run.Gun.MuzzlePosition : listener.position;
                if (outNow && !tongueOut) Play(cfg.tongueOut, mouth);
                if (latched && !tongueLatched) Play(cfg.tongueLatch, tongue.Tip);
                if (!outNow && tongueOut) Play(cfg.tongueRetract, mouth);
                tongueOut = outNow;
                tongueLatched = latched;
            }

            // Mutations that report what they did this tick.
            if (sim.CrabPlates != null && sim.CrabPlates.SnapsThisTick.Count > 0) Play(cfg.crabSnap, sim.CrabPlates.SnapsThisTick[0]);
            if (sim.Shock != null && sim.Shock.BoltsThisTick.Count > 0) Play(cfg.shockBolt, sim.Shock.BoltsThisTick[0].Item2);
            if (sim.Spores != null && sim.Spores.DroppedThisTick.Count > 0) Play(cfg.sporeDrop, sim.Spores.DroppedThisTick[0].Item1);
            if (sim.Puffer != null && sim.Puffer.BurstsThisTick > 0) Play(cfg.spineBurst);
            if (sim.Venom != null && sim.Venom.PuddlesThisTick.Count > 0) Play(cfg.venomPuddle, sim.Venom.PuddlesThisTick[0].Item1);
            if (sim.Thorns != null && sim.Thorns.VolleysThisTick.Count > 0) Play(cfg.needleVolley);
            if (sim.Jaws != null && sim.Jaws.SwallowedThisTick.Count > 0) Play(cfg.bite);
            if (sim.Shell != null)
            {
                if (sim.Shell.BrokeThisTick) Play(cfg.shieldBreak);
                else if (sim.Shell.Flash01 > shieldFlash + 0.01f) Play(cfg.shieldHit);
                shieldFlash = sim.Shell.Flash01;
            }
            if (sim.Plates != null && sim.Plates.TotalSlams > slams)
            {
                slams = sim.Plates.TotalSlams;
                Play(cfg.groundSlam);
            }

            ListenToCreatures();

            // Pip mutters to itself now and then.
            chatterIn -= Time.deltaTime;
            if (chatterIn <= 0f)
            {
                chatterIn = Random.Range(cfg.chatterInterval.x, cfg.chatterInterval.y);
                bool angry = sim.Hunger != null && sim.Hunger.StageIndex >= cfg.angryFromStage;
                if (!sim.Health.IsDead) Play(angry ? cfg.angry : cfg.chirp);
            }
        }

        // Wind-ups, hops and lit fuses near the player. Only edges count, so each plays once.
        void ListenToCreatures()
        {
            var horde = run.Horde;
            Vector3 ear = player.transform.position;
            float range2 = cfg.creatureHearing * cfg.creatureHearing;
            var live = horde.Live;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = live[k];
                float attack = horde.AttackLeft[id], hop = horde.HopTime[id], fuse = horde.FuseLeft[id];
                bool attackStart = attack > 0f && lastAttack[id] <= 0f;
                bool hopStart = hop >= 0f && lastHop[id] < 0f;
                bool fuseLit = fuse >= 0f && lastFuse[id] < 0f;
                lastAttack[id] = attack;
                lastHop[id] = hop;
                lastFuse[id] = fuse;
                if (!(attackStart || hopStart || fuseLit)) continue;
                Vector3 at = horde.Position[id];
                if ((at - ear).sqrMagnitude > range2) continue;
                var fs = byFamily[horde.Family[id]];
                if (fuseLit) Play(cfg.fuseLit, at);
                if (fs == null) continue;
                if (attackStart) Play(fs.attack, at);
                if (hopStart) Play(fs.hop, at);
            }
        }

        float hushed;

        /// <summary>The world stops making a noise, at once, and comes back slowly after this many seconds.</summary>
        public void Hush(float seconds)
        {
            hushed = seconds;
            if (seconds > 0f) foreach (var s in beds) s.volume = 0f;
        }

        // Cross-fades to the wanted bed, at the ambience volume from settings.
        void UpdateBeds()
        {
            float target = cfg.ambienceVolume * GameSettings.AmbienceVolume;
            if (hushed > 0f) { hushed -= Time.unscaledDeltaTime; return; }
            float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, cfg.ambienceFade);
            var current = beds[bed];
            if (current.clip != wantedBed)
            {
                if (current.volume <= 0.001f || current.clip == null)
                {
                    current.Stop();
                    current.clip = wantedBed;
                    current.volume = 0f;
                    if (wantedBed != null) current.Play();
                }
                else
                {
                    // Fade the old one out on the other source while the new one comes in.
                    bed = 1 - bed;
                    var next = beds[bed];
                    next.Stop();
                    next.clip = wantedBed;
                    next.volume = 0f;
                    if (wantedBed != null) next.Play();
                    current = next;
                }
            }
            for (int i = 0; i < 2; i++)
            {
                var s = beds[i];
                float goal = i == bed && s.clip != null ? target : 0f;
                s.volume = Mathf.MoveTowards(s.volume, goal, step * Mathf.Max(target, 0.1f));
                if (i != bed && s.volume <= 0f && s.isPlaying) s.Stop();
            }
        }
    }
}
