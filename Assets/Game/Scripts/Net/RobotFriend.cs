using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>
    /// Somebody to play with when there's nobody. It joins like anybody else, over a pretend connection with a delay and
    /// some loss, then does what you did a second ago a few steps to one side, and shoots at whatever's close.
    /// </summary>
    public sealed class RobotFriend : IDisposable
    {
        // Its clock doesn't agree with yours. Nobody's does. Seconds.
        const double ClockIsOut = 4321.0;

        struct Step
        {
            public double at;
            public Pose pose;
        }

        readonly CoopSession session;
        readonly CoopConfig cfg;
        readonly RunController run;
        readonly GunConfig gun;
        readonly Queue<Step> path = new();
        double shootAt, lastAt;
        int world = -1;
        float health = 1f, left, helped;
        Pose lay;

        public RobotFriend(ILink link, CoopConfig config, PlayerLook look, string version, RunController controller)
        {
            (cfg, run) = (config, controller);
            session = new CoopSession(link, config, look, version);
            gun = controller.Config.campaign.Pattern(look.build.pattern)?.gun ?? controller.Config.gun;
            // It doesn't keep creatures of its own: it can see yours. It only needs to know which world they're in, and what's biting it.
            session.HerdHeard += (_, word, u) =>
            {
                if (word is HerdWord.Seen or HerdWord.Bit) world = u.Byte();
                if (word != HerdWord.Bit) return;
                u.UShort(); u.Byte(); u.Vector();
                health = Mathf.Max(0f, health - u.Float() / Mathf.Max(1f, controller.Config.player.maxHealth));
            };
        }

        /// <summary>A different one each time: the next hero, with the next gun and something in its mouth.</summary>
        public static PlayerLook Somebody(CampaignConfig c, int which)
        {
            var look = new PlayerLook { name = "Robot " + (which + 1), level = 5 };
            if (c.heroes.Count > 0) look.hero = c.heroes[(which + 1) % c.heroes.Count].id;
            if (c.patterns.Count > 0) look.build.pattern = c.patterns[(which + 1) % c.patterns.Count].id;
            if (c.frames.Count > 0) look.build.frame = c.frames[which % c.frames.Count].id;
            // Every third part there is, starting from a different one, each on a mount of its own.
            for (int i = which; i < c.grafts.Count; i += 3)
                if (c.grafts[i] != null && look.build.Get(c.grafts[i].mount) == null) look.build.Set(c.grafts[i].mount, c.grafts[i].id, c.grafts[i].MaxRank);
            return look;
        }

        /// <summary>Call every frame, after the player's moved.</summary>
        /// <param name="you">What you're up to.</param>
        public void Tick(double now, in Pose you)
        {
            session.Tick(now);
            if (!session.In || run == null || run.Player == null) return;
            path.Enqueue(new Step { at = now, pose = you });
            Step then = path.Peek();
            while (path.Count > 1 && path.Peek().at <= now - cfg.robotBehind) then = path.Dequeue();
            var p = then.pose;

            // To one side of where you were, on whatever's under it there, unless that's a wall.
            var ground = run.Horde.Ground;
            Vector3 beside = p.at + Quaternion.Euler(0f, p.yaw, 0f) * Vector3.right * cfg.robotBeside;
            if (ground == null) p.at = beside;
            else if (ground.Walkable(beside) && Mathf.Abs(ground.Height(beside) - ground.Height(p.at)) < 1.5f)
                p.at = new Vector3(beside.x, ground.Height(beside) + Mathf.Max(0f, p.at.y - ground.Height(p.at)), beside.z);

            Vector3 chest = p.at + Vector3.up * 1.1f;
            int prey = run.Armed ? run.Horde.FindNearest(p.at, cfg.robotShoots, awakeOnly: true) : -1;
            p.flags &= ~(PoseFlags.Aiming | PoseFlags.Busy | PoseFlags.Dead | PoseFlags.Down | PoseFlags.Helping | PoseFlags.Drinking);
            p.time = now + ClockIsOut;
            float dt = lastAt > 0.0 ? (float)(now - lastAt) : 0f;
            lastAt = now;
            // It goes down like anybody, and waits for you. Given up on, it picks itself up.
            if (health <= 0f)
            {
                if (left <= 0f) (left, helped, lay) = (cfg.downSeconds, 0f, p);
                bool here = you.Is(PoseFlags.Helping) && (you.at - lay.at).sqrMagnitude < cfg.helpReach * cfg.helpReach * 1.5f;
                if (here) helped += dt / cfg.helpSeconds;
                else left -= dt;
                (p.at, p.yaw, p.velocity, p.health, p.charge) = (lay.at, lay.yaw, Vector3.zero, helped, left / cfg.downSeconds);
                p.flags = PoseFlags.Dead | PoseFlags.Down;
                if (session.PoseDue) session.Say(p);
                if (helped >= 1f) health = cfg.helpedHealth;
                else if (left <= 0f) health = 1f;
                if (health > 0f) left = 0f;
                return;
            }
            health = Mathf.Min(1f, health + dt * cfg.robotHeals);
            p.health = health;
            p.charge = 0f;
            // It comes over and gets you up.
            if (you.Is(PoseFlags.Down) && (p.at - you.at).sqrMagnitude < cfg.helpReach * cfg.helpReach)
            {
                p.flags |= PoseFlags.Helping;
                Vector3 to = you.at - p.at;
                p.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                (p.aimPitch, p.aimYaw) = (25f, p.yaw);
                if (session.PoseDue) session.Say(p);
                return;
            }
            Vector3 target = default;
            if (prey >= 0)
            {
                target = run.Horde.Center(prey);
                Vector3 to = Quaternion.LookRotation(target - chest).eulerAngles;
                (p.aimPitch, p.aimYaw, p.yaw) = (to.x, to.y, to.y);
                p.flags |= PoseFlags.Aiming;
            }
            else (p.aimPitch, p.aimYaw) = (0f, p.yaw);
            if (session.PoseDue) session.Say(p);
            if (prey < 0 || now < shootAt || p.Is(PoseFlags.Dead)) return;
            shootAt = now + Mathf.Max(0.12f, gun.fireInterval * 1.4f);
            session.Say(new Shot { time = p.time, at = target });
            if (world < 0) return;
            // It never misses, but it's told to go easy.
            HerdWords.Write(session.Word(HerdWord.Did).Byte(world), new Claim
            {
                deed = Deed.Damage, id = prey, generation = run.Horde.Generation[prey], byPlayer = true, flash = true,
                a = Mathf.Max(1f, gun.bulletDamage * Mathf.Max(1, gun.pellets)) * cfg.robotHurts,
            });
            session.Post(session.Player(0), sure: true);
        }

        public void Dispose() => session.Dispose();
    }
}
