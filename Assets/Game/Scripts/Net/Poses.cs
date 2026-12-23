using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike.Net
{
    [Flags]
    public enum PoseFlags : ushort
    {
        None = 0,
        Airborne = 1, Aiming = 2, Sliding = 4, Dashing = 8, Dead = 16,
        /// <summary>On the menu, or in the practice range: not in the world to be seen.</summary>
        Away = 32,
        /// <summary>At the surgery table, or in some other menu.</summary>
        Busy = 64,
        Drinking = 128,
        /// <summary>Dead as far as anything else goes, but there's still time to get them up. Then their health is how far
        /// along that is, and their charge how much time there is.</summary>
        Down = 256,
        /// <summary>Getting somebody up.</summary>
        Helping = 512,
        /// <summary>Knocked flat by somebody, for a moment.</summary>
        Floored = 1024,
    }

    /// <summary>Where somebody is and what they're up to, a few times a second.</summary>
    public struct Pose
    {
        /// <summary>Seconds, on the sender's own clock.</summary>
        public double time;
        public Vector3 at, velocity;
        public float yaw;
        /// <summary>Which way the gun points.</summary>
        public float aimYaw, aimPitch;
        /// <summary>0 to 1: their health, and whatever their gun's building up (a spin, a breath, a mouthful).</summary>
        public float health, charge;
        public PoseFlags flags;

        public bool Is(PoseFlags f) => (flags & f) != 0;
        public Vector3 Aim => Quaternion.Euler(aimPitch, aimYaw, 0f) * Vector3.forward;

        public void Write(Packer p) => p.UInt((uint)(long)(time * 1000.0)).Vector(at)
            .Short(velocity.x * 100f).Short(velocity.y * 100f).Short(velocity.z * 100f)
            .Angle(yaw).Angle(aimYaw).Angle(aimPitch).Share(health).Share(charge).UShort((ushort)flags);

        public static Pose Read(Unpacker u) => new()
        {
            time = u.UInt() / 1000.0,
            at = u.Vector(),
            velocity = new Vector3(u.Short(), u.Short(), u.Short()) * 0.01f,
            yaw = u.Angle(),
            aimYaw = u.Angle(),
            aimPitch = u.Angle(),
            health = u.Share(),
            charge = u.Share(),
            flags = (PoseFlags)u.UShort(),
        };
    }

    /// <summary>A shot somebody fired: when, on their clock, and at what.</summary>
    public struct Shot
    {
        public double time;
        public Vector3 at;
        /// <summary>One that came out better than usual (timed right).</summary>
        public bool good;

        public void Write(Packer p) => p.UInt((uint)(long)(time * 1000.0)).Vector(at).Bool(good);
        public static Shot Read(Unpacker u) => new() { time = u.UInt() / 1000.0, at = u.Vector(), good = u.Bool() };
    }

    /// <summary>What somebody looks like: enough to build them.</summary>
    public sealed class PlayerLook
    {
        const int MostParts = 32, MostRank = 9;

        public string name = "", hero = "";
        public int level = 1;
        public OpeningStep opening = OpeningStep.Joined;
        public BuildRecord build = new();

        public static PlayerLook Of(CharacterRecord c, string name) =>
            new() { name = Clean(name), hero = c.heroId ?? "", level = c.level, opening = c.opening, build = c.build.Clone() };

        public bool SameAs(PlayerLook o) => o != null && o.name == name && o.hero == hero && o.level == level && o.opening == opening && o.build.SameAs(build);

        public void Write(Packer p)
        {
            p.Text(name, 48).Text(hero).UShort(level).Byte((int)opening).Text(build.frame).Text(build.pattern);
            int n = Mathf.Min(MostParts, build.fitted.Count);
            p.Byte(n);
            for (int i = 0; i < n; i++) p.Text(build.fitted[i].mount).Text(build.fitted[i].graftId).Byte(build.fitted[i].rank);
        }

        public static PlayerLook Read(Unpacker u)
        {
            var look = new PlayerLook { name = Clean(u.Text(48)), hero = u.Text(), level = u.UShort(), opening = (OpeningStep)Mathf.Clamp(u.Byte(), 0, (int)OpeningStep.Joined) };
            look.build.frame = u.Text();
            look.build.pattern = u.Text();
            int n = u.Byte();
            if (n > MostParts) throw new BadMessage("too many parts");
            for (int i = 0; i < n; i++) look.build.fitted.Add(new FittedGraft { mount = u.Text(), graftId = u.Text(), rank = Mathf.Clamp(u.Byte(), 0, MostRank) });
            return look;
        }

        /// <summary>A name fit to be put on the screen: one line, no markup, not too long, not nothing.</summary>
        public static string Clean(string name)
        {
            var s = new System.Text.StringBuilder();
            foreach (char c in name ?? "") if (!char.IsControl(c) && c != '<' && c != '>' && s.Length < 20) s.Append(c);
            string done = s.ToString().Trim();
            return done.Length > 0 ? done : "Scavenger";
        }
    }

    /// <summary>
    /// The last few poses heard from somebody, and where to show them now: a little in the past, between two that are
    /// known, so they glide however unevenly the messages come.
    /// </summary>
    public sealed class PoseTrack
    {
        const int Kept = 24;
        // The two clocks drift apart, and connections get slower. Seconds a second.
        const double Slack = 0.002;
        // A pose this much older than the last isn't late: their clock's started again. Seconds.
        const double Restarted = 5.0;

        readonly List<Pose> poses = new();
        double ahead = double.MaxValue;

        public bool Any => poses.Count > 0;
        public Pose Newest => poses[^1];
        /// <summary>When the last one came, on this machine's clock.</summary>
        public double HeardAt { get; private set; }

        public void Add(in Pose pose, double now)
        {
            if (Any && pose.time <= Newest.time)
            {
                if (Newest.time - pose.time < Restarted) return;
                poses.Clear();
                ahead = double.MaxValue;
            }
            // The quickest message there's been says how far apart the clocks are, give or take.
            double apart = now - pose.time;
            ahead = ahead == double.MaxValue ? apart : Math.Min(ahead + Slack * (now - HeardAt), apart);
            HeardAt = now;
            poses.Add(pose);
            if (poses.Count > Kept) poses.RemoveAt(0);
        }

        /// <summary>What their clock says at the moment being shown.</summary>
        public double Showing(double now, float lateBy) => now - ahead - lateBy;

        /// <param name="lateBy">Seconds in the past to show.</param>
        /// <param name="guessFor">Seconds to carry on past the last one known.</param>
        /// <param name="jump">Metres between two of them that mean a jump, not a run.</param>
        public Pose At(double now, float lateBy, float guessFor, float jump)
        {
            if (!Any) return default;
            double t = Showing(now, lateBy);
            int i = poses.Count - 1;
            while (i > 0 && poses[i].time > t) i--;
            var a = poses[i];
            if (t <= a.time) return a;
            if (i == poses.Count - 1)
            {
                float past = Mathf.Min((float)(t - a.time), guessFor);
                a.at += new Vector3(a.velocity.x, a.Is(PoseFlags.Airborne) ? a.velocity.y : 0f, a.velocity.z) * past;
                // Nothing for too long: they've stopped, as far as anybody here knows.
                if (t - a.time > guessFor) a.velocity = Vector3.zero;
                return a;
            }
            var b = poses[i + 1];
            float u = (float)((t - a.time) / Math.Max(1e-4, b.time - a.time));
            var p = u < 0.5f ? a : b;
            if ((b.at - a.at).sqrMagnitude > jump * jump) return p;
            p.time = t;
            p.at = Vector3.Lerp(a.at, b.at, u);
            p.velocity = Vector3.Lerp(a.velocity, b.velocity, u);
            p.yaw = Mathf.LerpAngle(a.yaw, b.yaw, u);
            p.aimYaw = Mathf.LerpAngle(a.aimYaw, b.aimYaw, u);
            p.aimPitch = Mathf.LerpAngle(a.aimPitch, b.aimPitch, u);
            p.health = Mathf.Lerp(a.health, b.health, u);
            p.charge = Mathf.Lerp(a.charge, b.charge, u);
            return p;
        }
    }
}
