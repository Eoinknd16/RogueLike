using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using Roguelike.Net;
using UnityEngine;
using Pose = Roguelike.Net.Pose;

namespace Roguelike
{
    /// <summary>
    /// Somebody else in the world: their hero, in the parts they've had sewn on, with their Pip in their gun. The same
    /// animation as the player's own, moved by what's heard from them instead of by a controller.
    /// </summary>
    public sealed class FriendView : MonoBehaviour, IMover
    {
        const float AimAhead = 40f;

        RunController run;
        GameConfig config;
        CoopConfig cfg;
        MaterialFactory mats;
        Action<SoundSet, Vector3, float> play;
        PlayerConfig body;
        GameObject shown;       // everything there is to see
        GunController gun;
        GunSim sim;
        float swallow;
        double lastShown;

        public CoopPlayer Who { get; private set; }
        public PlayerMotor Motor { get; private set; }
        /// <summary>What's being shown of them this frame.</summary>
        public Pose Pose { get; private set; }
        /// <summary>They're in this world, standing or not.</summary>
        public bool Here => shown != null && shown.activeSelf;
        public Color Colour => cfg.Colour(Who.Slot);
        public GunController Gun => gun;
        public bool Fallen => Pose.Is(PoseFlags.Dead) || Pose.Is(PoseFlags.Floored);
        public bool Kneeling => Pose.Is(PoseFlags.Helping);
        public bool Drinking => Pose.Is(PoseFlags.Drinking);
        CharacterAnimator motion;
        public Transform Head => motion != null ? motion.Head : null;
        public bool Standing => motion != null && motion.Standing && !Fallen;
        float hadHealth = 1f;

        /// <param name="sound">Plays one, somewhere, this loud.</param>
        public static FriendView Build(CoopPlayer who, RunController run, CoopConfig coop, MaterialFactory mats, Transform parent, Action<SoundSet, Vector3, float> sound)
        {
            var view = new GameObject($"Friend {who.Slot}: {who.Look.name}").AddComponent<FriendView>();
            view.transform.SetParent(parent, false);
            (view.Who, view.run, view.config, view.cfg, view.mats, view.play) = (who, run, run.Config, coop, mats, sound);
            var campaign = run.Config.campaign;
            view.body = campaign.player != null ? campaign.player : run.Config.player;
            view.Motor = new PlayerMotor(view.body);
            view.Dress();
            return view;
        }

        /// <summary>Puts them together again from what they say they look like.</summary>
        public void Dress()
        {
            if (shown != null)
            {
                shown.SetActive(false);
                Destroy(shown);
            }
            var look = Who.Look;
            var campaign = config.campaign;
            shown = new GameObject("Shown");
            shown.transform.SetParent(transform, false);

            var hero = campaign.Hero(look.hero);
            var model = hero != null && hero.model.IsSet ? hero.model : body.model;
            var figure = model.Spawn(shown.transform, "Body Model");
            mats.Convert(figure);

            // What's in the gun, and what's on the body.
            var mutations = new MutationSystem(RunSim.MutationsIn(config), config.families, null) { GrowsFromEating = false };
            var sewn = new List<(GraftConfig, int)>();
            foreach (var f in look.build.fitted)
            {
                var graft = campaign.Graft(f.graftId);
                if (graft == null) continue;   // from a version with more parts than this one
                if (graft.mutation == null) sewn.Add((graft, f.rank));
                else if (mutations.IndexOf(graft.mutation) is var m && m >= 0) mutations.SetLevel(m, f.rank);
            }
            if (figure != null) WornParts.On(figure, model, mats, config.gore, config.gun.pipBody)?.Show(sewn);

            var kind = campaign.Pattern(look.build.pattern)?.gun ?? config.gun;
            var hand = new GameObject("Gun");
            hand.transform.SetParent(shown.transform, false);
            sim = new GunSim(kind, run.Horde, null);
            gun = hand.AddComponent<GunController>();
            gun.Init(kind, run.Horde, sim, transform, mats);
            gun.Dress(campaign.Frame(look.build.frame));
            gun.SetAssembly(look.opening switch
            {
                OpeningStep.Start => GunController.Assembly.None,
                OpeningStep.Joined => GunController.Assembly.Complete,
                _ => GunController.Assembly.Chassis,
            });
            gun.ApplyMutations(mutations, settled: true);

            if (figure == null || body.animation == null) return;
            motion = shown.AddComponent<CharacterAnimator>();
            motion.Init(body.animation, this, body, figure.transform, gun);
            motion.Flask = FlaskProp.Build(mats, shown.transform);
        }

        /// <summary>Moves them to where they are now, and fires whatever they've fired.</summary>
        public void Step(double now, float dt)
        {
            if (!Who.Track.Any) { shown.SetActive(false); return; }
            var p = Pose = Who.Track.At(now, cfg.lateBy, cfg.guessFor, cfg.jumpMetres);
            bool here = !p.Is(PoseFlags.Away);
            if (shown.activeSelf != here) shown.SetActive(here);
            if (!here) { Who.Shots.Clear(); return; }

            transform.SetPositionAndRotation(p.at, Quaternion.Euler(0f, p.yaw, 0f));
            var state = p.Is(PoseFlags.Dashing) ? MoveState.Dash : p.Is(PoseFlags.Sliding) ? MoveState.Slide : MoveState.Run;
            Motor.Follow(p.velocity, p.Is(PoseFlags.Airborne), state);

            // Something's hit them, going by how they are.
            if (motion != null && !Fallen && p.health < hadHealth - 0.03f) motion.Jolt(transform.position + transform.forward, (hadHealth - p.health) * 3f);
            hadHealth = p.health;

            sim.PointAt(transform.position + Vector3.up * (body.capsuleHeight * 0.6f) + p.Aim * AimAhead);
            gun.AimAtCrosshair = p.Is(PoseFlags.Aiming);
            gun.UpdateAim(dt);
            gun.Pressure = p.charge;
            gun.Turning = sim.Config.spin != null ? p.charge : 0f;
            if (p.Is(PoseFlags.Drinking) && (swallow -= dt) <= 0f) { swallow = 0.5f; gun.Gulp(1.1f, 0.4f, true); }

            // A shot's heard of before the pose that goes with it is shown. It waits for it.
            double showing = Who.Track.Showing(now, cfg.lateBy);
            while (Who.Shots.Count > 0 && Who.Shots.Peek().time <= showing + 0.02) Fire(Who.Shots.Dequeue());
        }

        void Fire(in Shot shot)
        {
            sim.PointAt(shot.at);
            gun.AimAtCrosshair = true;
            gun.UpdateAim(0f);
            gun.OnFired();
            run.FriendFired(sim.Config, gun.MuzzlePosition, shot.at);
            // As loud as anybody's. Only the host's creatures have ears.
            if (config.territory != null) run.Horde.ShotHeard(transform.position, config.territory.shotNoiseRadius);
            run.Sim.Regions?.Heard(transform.position);
            Shooting = Time.time;
            var sound = !sim.Config.shotSound.IsEmpty ? sim.Config.shotSound : config.sound != null ? config.sound.shot : null;
            if (sound == null) return;
            float far = Vector3.Distance(run.Player.transform.position, transform.position) / cfg.halfHeardAt;
            play?.Invoke(sound, transform.position, cfg.shotVolume / (1f + far * far));
        }

        /// <summary>When they last fired.</summary>
        public float Shooting { get; private set; } = -100f;

        /// <summary>Somewhere over their head, for a name.</summary>
        public Vector3 Over => transform.position + Vector3.up * (Fallen ? 0.95f : body.capsuleHeight + 0.35f);
    }
}
