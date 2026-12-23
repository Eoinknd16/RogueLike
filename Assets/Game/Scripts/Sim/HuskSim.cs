using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    public enum HuskMove { Roaming, Screaming, Circling, Aiming, Firing, Rolling, Rearing, Reaching, Kneeling, Gone, Rising }

    /// <summary>
    /// The player's own body, up and walking with Pip where its head was. He fights the way they were built to:
    /// their gun decides how he shoots, and their parts what else he can do. No GameObjects; the horde holds his
    /// body so everything can hit it. Once he's nearly beaten he goes down on his knees, and Pip can be ripped off.
    /// </summary>
    public sealed class HuskSim
    {
        readonly HordeSim horde;
        readonly HostileShots shots;
        readonly HuskConfig cfg;
        readonly HuskFire fire;
        readonly System.Random rng;
        readonly bool blasts, pulls, tough;
        readonly Vector3 home;
        int id = -1, generation;
        float length, max, hurtFor;
        float restIn, rollIn, biteIn, pullIn, gapIn, sideFor, awayFor;
        int left;
        float side = 1f;
        bool knelt;
        Vector3 goal, aimAt, rollWay;

        public BuildRecord Build { get; }
        public HuskConfig Config => cfg;
        public HuskMove Move { get; private set; } = HuskMove.Roaming;
        public float MoveTime { get; private set; }
        public float T => length > 0f ? Mathf.Clamp01(MoveTime / length) : 1f;
        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        /// <summary>How he's moving over the ground, metres a second.</summary>
        public Vector3 Velocity { get; private set; }
        public bool Alive => id >= 0 && horde.IsAlive(id) && horde.Generation[id] == generation;
        public bool Fighting => Alive && Move is not (HuskMove.Roaming or HuskMove.Rising);
        public float Health01 => Alive ? Mathf.Clamp01(horde.Health[id] / max) : 0f;
        public float HitFlash => Alive ? horde.HitFlash[id] : 0f;
        /// <summary>Where Pip's mouth is. The view sets it, so shots leave from what you see.</summary>
        public Vector3 Mouth { get; set; }
        /// <summary>The end of the tongue while he's reaching for the player.</summary>
        public Vector3 TongueTip { get; private set; }

        /// <summary>Which way he turns as he first gets up. Null: he doesn't.</summary>
        public Vector3? LooksTo { get; set; }

        /// <summary>He's just seen the player.</summary>
        public event Action Woke;
        /// <summary>His health ran out.</summary>
        public event Action Died;
        public event Action<HuskMove> Began;
        public event Action Shot;
        /// <summary>He has the player by the tongue: pull them this way, this fast.</summary>
        public event Action<Vector3> Pulled;
        public event Action<SoundSet, Vector3> Sounded;

        public HuskSim(HuskConfig config, HordeSim hordeSim, HostileShots hostile, int familyIndex, BuildRecord build, int level, Vector3 at, int seed = 11, Vector3? risingFrom = null)
        {
            cfg = config;
            horde = hordeSim;
            shots = hostile;
            Build = build;
            rng = new System.Random(seed);
            foreach (var f in cfg.fire) if (f.pattern == build.pattern) fire = f;
            fire ??= cfg.fire.Count > 0 ? cfg.fire[0] : new HuskFire();
            blasts = Wears(cfg.blastParts);
            pulls = Wears(cfg.pullParts);
            tough = Wears(cfg.toughParts);
            home = Position = goal = Ground(at);
            max = (cfg.health + cfg.healthPerLevel * Mathf.Max(0, level - 1)) * (1f + cfg.healthPerPart * build.fitted.Count);
            id = horde.SpawnDriven(familyIndex, home, cfg.scale, max);
            generation = id >= 0 ? horde.Generation[id] : 0;
            Mouth = Position + Vector3.up * 1.6f;
            if (risingFrom is { } lay)
            {
                // Right where it fell, whatever's there.
                Position = new Vector3(at.x, horde.Ground != null ? horde.Ground.Height(at) : at.y, at.z);
                if (lay.sqrMagnitude > 0.01f) Facing = lay.normalized;
                Begin(HuskMove.Rising, cfg.riseSeconds);
            }
            Put();
        }

        bool Wears(List<GraftConfig> any)
        {
            foreach (var g in any)
                foreach (var f in Build.fitted) if (g != null && g.id == f.graftId) return true;
            return false;
        }

        Vector3 Ground(Vector3 p)
        {
            if (horde.Ground == null) { p.y = 0f; return p; }
            if (!horde.Ground.Walkable(p) && horde.Ground.TryNearestWalkable(p, 24, out var near)) p = near;
            p.y = horde.Ground.Height(p);
            return p;
        }

        void Begin(HuskMove move, float seconds = 0f)
        {
            Move = move;
            MoveTime = 0f;
            length = seconds;
            Began?.Invoke(move);
        }

        void Put()
        {
            if (!Alive) return;
            horde.Place(id, Position, Facing);
            horde.Awake[id] = Move != HuskMove.Roaming;
            // Nothing lands while he rolls, the way nothing lands on the player.
            horde.Softness[id] = Move == HuskMove.Rolling ? 0f : Move == HuskMove.Kneeling ? 1.5f : tough ? cfg.tough : 1f;
            horde.BlastShare[id] = 0.6f;
        }

        /// <summary>Pip comes off in the player's hands. False unless he's on his knees and within reach.</summary>
        public bool Rip(Vector3 by)
        {
            if (!Alive || !CanRip(by)) return false;
            horde.Kill(id, byPlayer: true);
            return true;
        }

        /// <summary>He isn't here any more, and nobody beat him.</summary>
        public void Vanish()
        {
            if (Alive) horde.Remove(id);
            Move = HuskMove.Gone;
        }

        public bool CanRip(Vector3 by) => Alive && Move == HuskMove.Kneeling && (by - Position).sqrMagnitude <= cfg.ripReach * cfg.ripReach;

        /// <summary>One step. Returns the damage his bite did; his shots are counted by whoever ticks those.</summary>
        public float Tick(float dt, in PlayerTarget player, bool playerAlive)
        {
            if (Move == HuskMove.Gone) return 0f;
            if (!Alive) { Begin(HuskMove.Gone); Died?.Invoke(); return 0f; }

            MoveTime += dt;
            restIn -= dt; rollIn -= dt; biteIn -= dt; pullIn -= dt;
            Vector3 to = player.position - Position;
            to.y = 0f;
            float dist = to.magnitude, hurt = 0f;
            Vector3 toward = dist > 0.01f ? to / dist : Facing;
            Vector3 want = Vector3.zero;

            if (Move == HuskMove.Rising)
            {
                if (T > 0.5f && LooksTo is { } way && way.sqrMagnitude > 0.5f) Face(way, dt, 4.5f);
                if (T >= 0.82f && T - dt / Mathf.Max(0.01f, length) < 0.82f) Sounded?.Invoke(cfg.scream, Position);
                if (T >= 1f) Begin(HuskMove.Roaming);
                Put();
                return 0f;
            }
            if (Move == HuskMove.Roaming)
            {
                want = Roam(dt);
                if (playerAlive && !horde.Peaceful && (horde.Health[id] < max - 0.01f || (dist < cfg.sight && Sees(player.position))))
                {
                    Begin(HuskMove.Screaming, cfg.screamSeconds);
                    Sounded?.Invoke(cfg.scream, Position);
                    Woke?.Invoke();
                }
                Go(want, dt, Position);
                Put();
                return 0f;
            }

            // Nobody to fight, or too far from home: he forgets, and what hurt him heals.
            Vector3 off = player.position - home;
            off.y = 0f;
            awayFor = !playerAlive || off.magnitude > cfg.giveUp ? awayFor + dt : 0f;
            if (awayFor > 5f)
            {
                awayFor = 0f;
                knelt = false;
                horde.Health[id] = max;
                Begin(HuskMove.Roaming);
                Put();
                return 0f;
            }

            if (!knelt && Health01 <= cfg.kneelAt)
            {
                knelt = true;
                Sounded?.Invoke(cfg.kneel, Position);
                Begin(HuskMove.Kneeling, cfg.kneelSeconds);
            }

            switch (Move)
            {
                case HuskMove.Screaming:
                    Face(toward, dt, 5f);
                    if (T >= 1f) { restIn = 0.4f; Circle(); }
                    break;
                case HuskMove.Kneeling:
                    if (T >= 1f) { Sounded?.Invoke(cfg.scream, Position); Circle(); }
                    break;
                case HuskMove.Rolling:
                    want = rollWay * cfg.rollSpeed;
                    if (T >= 1f) Circle();
                    break;
                case HuskMove.Circling:
                    Face(toward, dt, 9f);
                    want = Around(toward, dist, dt);
                    Decide(toward, dist, player);
                    break;
                case HuskMove.Aiming:
                    Face(toward, dt, 7f);
                    want = Around(toward, dist, dt) * 0.35f;
                    aimAt = player.position;
                    if (T >= 1f) { left = fire.shots; gapIn = 0f; Begin(HuskMove.Firing); }
                    break;
                case HuskMove.Firing:
                    Face(toward, dt, 4f);
                    want = Around(toward, dist, dt) * 0.3f;
                    // He leads less than he could: he follows the player's last place a little behind.
                    aimAt = Vector3.Lerp(aimAt, player.position, 1f - Mathf.Exp(-7f * dt));
                    gapIn -= dt;
                    if (gapIn > 0f) break;
                    if (left <= 0) { restIn = fire.rest; Circle(); break; }
                    left--;
                    gapIn = fire.gap;
                    Spit(player);
                    break;
                case HuskMove.Rearing:
                    if (T < 0.7f) Face(toward, dt, 6f);
                    want = T > 0.6f ? Facing * cfg.fightSpeed * 1.6f : Vector3.zero;
                    if (T < 1f) break;
                    Sounded?.Invoke(cfg.bite, Position);
                    if (dist < cfg.biteReach + 0.4f && Vector3.Angle(Facing, toward) < 70f) hurt += horde.HurtPlayer(id, Position, cfg.biteDamage, blast: false);
                    biteIn = cfg.biteEvery;
                    Circle();
                    break;
                case HuskMove.Reaching:
                    hurt += Reach(player, dist, toward, dt);
                    break;
            }
            Go(want, dt, player.position);
            Put();
            return hurt;
        }

        void Circle() => Begin(HuskMove.Circling);

        void Decide(Vector3 toward, float dist, in PlayerTarget player)
        {
            if (dist < cfg.biteReach && biteIn <= 0f) { Begin(HuskMove.Rearing, cfg.biteWindup); return; }
            // Being hit hard makes him roll, the way the player would.
            if (rollIn <= 0f && (HitFlash > 0.7f || dist < cfg.biteReach * 0.8f) && rng.NextDouble() < 0.5)
            {
                rollIn = cfg.rollEvery * (0.8f + 0.5f * (float)rng.NextDouble());
                Vector3 across = Vector3.Cross(Vector3.up, toward) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                rollWay = (across + (dist < fire.distance.x ? -toward : Vector3.zero) * 0.7f).normalized;
                Begin(HuskMove.Rolling, cfg.rollSeconds);
                return;
            }
            if (pulls && pullIn <= 0f && dist > fire.distance.x && dist < cfg.pullRange && Sees(player.position))
            {
                pullIn = cfg.pullEvery;
                Begin(HuskMove.Reaching, cfg.pullWindup + 0.9f);
                return;
            }
            if (restIn <= 0f && dist < fire.distance.y + 8f && Sees(player.position)) Begin(HuskMove.Aiming, fire.windup);
        }

        // Keeps his distance and drifts sideways, changing his mind now and then.
        Vector3 Around(Vector3 toward, float dist, float dt)
        {
            if ((sideFor -= dt) <= 0f)
            {
                sideFor = 1.2f + 1.8f * (float)rng.NextDouble();
                side = rng.NextDouble() < 0.5 ? -1f : 1f;
            }
            Vector3 way = Vector3.Cross(Vector3.up, toward) * side;
            if (dist > fire.distance.y) way = way * 0.4f + toward;
            else if (dist < fire.distance.x) way = way * 0.6f - toward;
            return way.normalized * cfg.fightSpeed;
        }

        void Spit(in PlayerTarget player)
        {
            Vector3 chest = aimAt + Vector3.up * (player.height * 0.55f);
            Shot?.Invoke();
            Sounded?.Invoke(cfg.shoot, Mouth);
            float burst = Mathf.Max(fire.burst, blasts ? cfg.blastRadius : 0f);
            for (int i = 0; i < fire.pellets; i++)
            {
                float fan = fire.pellets > 1 ? (i / (fire.pellets - 1f) - 0.5f) * fire.fan : 0f;
                float yaw = fan + Stray(), pitch = Stray() * 0.5f;
                if (fire.burst > 0f)
                {
                    Vector3 spot = Ground(aimAt + Quaternion.Euler(0f, rng.Next(360), 0f) * Vector3.forward * (fire.stray * 0.18f * (float)rng.NextDouble()));
                    shots.Lob(Mouth, spot, Mathf.Clamp(Vector3.Distance(Mouth, spot) / fire.speed, 0.7f, 1.6f), fire.damage, fire.radius, burst, cfg.shot);
                    continue;
                }
                Vector3 way = (chest - Mouth).normalized;
                way = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.Cross(Vector3.up, way)) * way;
                shots.Fire(Mouth, way * fire.speed, fire.damage, fire.radius, cfg.shot, burst);
            }
        }

        float Stray() => ((float)rng.NextDouble() * 2f - 1f) * fire.stray;

        // The tongue: drawn back, then out. If it gets there the player is hauled in.
        float Reach(in PlayerTarget player, float dist, Vector3 toward, float dt)
        {
            float outFor = MoveTime - cfg.pullWindup;
            if (outFor < 0f)
            {
                if (MoveTime < cfg.pullWindup * 0.75f) { Face(toward, dt, 6f); aimAt = Facing; }
                TongueTip = Mouth;
                return 0f;
            }
            float far = Mathf.Min(cfg.pullRange, outFor * 38f), back = Mathf.Clamp01((T - 0.75f) * 4f);
            TongueTip = Vector3.Lerp(Position + Vector3.up * 1.1f + aimAt * far, Mouth, back);
            float hurt = 0f;
            if (hurtFor <= 0f && outFor < 0.5f)
            {
                Vector3 rel = player.position - Position;
                float along = Vector3.Dot(rel, aimAt), aside = Vector3.Cross(Vector3.up, aimAt).x * rel.x + Vector3.Cross(Vector3.up, aimAt).z * rel.z;
                if (along > 0f && along < far + 0.5f && Mathf.Abs(aside) < 0.6f + player.radius && Mathf.Abs(rel.y) < 1.6f)
                {
                    hurtFor = 1f;
                    hurt = horde.HurtPlayer(id, player.position + toward, cfg.pullDamage, blast: false);
                    Pulled?.Invoke(-toward * cfg.pullSpeed * Mathf.Clamp01(dist / 6f) + Vector3.up * 2.5f);
                }
            }
            if (T >= 1f) { hurtFor = 0f; Circle(); }
            return hurt;
        }

        Vector3 Roam(float dt)
        {
            Vector3 to = goal - Position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.4f && MoveTime < 9f)
            {
                Face(to.normalized, dt, 2.5f);
                return to.normalized * cfg.wanderSpeed;
            }
            if (MoveTime < 9f && rng.NextDouble() > dt * 0.6) return Vector3.zero;   // stands about, swaying
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = cfg.wanderRadius * Mathf.Sqrt((float)rng.NextDouble());
            goal = Ground(home + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
            MoveTime = 0f;
            return Vector3.zero;
        }

        void Face(Vector3 way, float dt, float quick) => Facing = Vector3.Slerp(Facing, way, 1f - Mathf.Exp(-quick * dt)).normalized;

        bool Sees(Vector3 feet) => horde.Ground == null || horde.Ground.LineClear(Position + Vector3.up * 1.4f, feet + Vector3.up * 1.2f);

        void Go(Vector3 want, float dt, Vector3 player)
        {
            Velocity = Vector3.Lerp(Velocity, want, 1f - Mathf.Exp((Move == HuskMove.Rolling ? -30f : -9f) * dt));
            Vector3 next = Position + new Vector3(Velocity.x, 0f, Velocity.z) * dt;
            // Not through the player.
            Vector3 gap = next - player;
            gap.y = 0f;
            if (Move != HuskMove.Roaming && gap.magnitude < 0.9f && gap.sqrMagnitude > 1e-4f) next = new Vector3(player.x, next.y, player.z) + gap.normalized * 0.9f;
            if (horde.Ground != null) { next = horde.Ground.Move(Position, next); next.y = horde.Ground.Height(next); }
            else next.y = 0f;
            Position = next;
        }
    }
}
