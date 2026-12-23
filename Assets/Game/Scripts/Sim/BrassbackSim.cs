using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum BrassMove { Sitting, Waking, Sidling, Raising, Stuck, Pawing, Charging, Flipped, Skidding, Bubbling, Tucking, Spinning, Dizzy, Dead }

    /// <summary>
    /// The Brassback's fight, with no GameObjects. The tub on his back turns nearly everything, and he keeps his claws
    /// up in front of his face until he uses them. So: come at his face after a slam, or get him to charge into
    /// something, which puts him on his back. Past half his health the tub cracks, and he starts spinning in it.
    /// </summary>
    public sealed class BrassbackSim
    {
        readonly HordeSim horde;
        readonly HostileShots shots;
        readonly System.Random rng;
        readonly int family;
        readonly Vector3 home;
        int id = -1, generation;
        float length, restIn, chargeIn, bubbleIn, spinIn, bumpIn, gapIn, awayFor, side = 1f, sideFor, ran;
        int left;
        Vector3 lastSeen, theirWay;
        bool struck;
        BrassMove last;

        public BrassbackConfig Config { get; }
        public BrassMove Move { get; private set; } = BrassMove.Sitting;
        public float MoveTime { get; private set; }
        public float T => length > 0f ? Mathf.Clamp01(MoveTime / length) : 1f;
        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public Vector3 Velocity { get; private set; }
        /// <summary>Which way he'll charge, flat.</summary>
        public Vector3 ChargeWay { get; private set; } = Vector3.forward;
        public float Radius => Config.family.radius * Config.scale;
        public bool Alive => id >= 0 && horde.IsAlive(id) && horde.Generation[id] == generation;
        public float Health01 => Alive ? Mathf.Clamp01(horde.Health[id] / Config.health) : 0f;
        public bool Fighting => Alive && Move != BrassMove.Sitting;
        public bool Cracked { get; private set; }
        /// <summary>Belly up, or seeing stars.</summary>
        public bool Open => Move is BrassMove.Flipped or BrassMove.Dizzy;
        /// <summary>His claws are down, so his face isn't covered.</summary>
        public bool ClawsDown => Move is BrassMove.Raising or BrassMove.Stuck or BrassMove.Pawing or BrassMove.Bubbling or BrassMove.Skidding;
        public float HitFlash => Alive ? horde.HitFlash[id] : 0f;
        public readonly List<GroundWarning> Warnings = new();

        public event Action Woke, Died, GaveUp, TubCracked;
        /// <summary>He ran into something, here.</summary>
        public event Action<Vector3> Crashed;
        public event Action<BrassMove> Began;
        public event Action<SoundSet, Vector3> Sounded;

        public BrassbackSim(BrassbackConfig config, HordeSim hordeSim, HostileShots hostile, int familyIndex, Vector3 middle, int seed = 3)
        {
            Config = config;
            horde = hordeSim;
            shots = hostile;
            family = familyIndex;
            rng = new System.Random(seed);
            home = Ground(middle);
            Settle();
        }

        Vector3 Ground(Vector3 p)
        {
            p.y = horde.Ground != null ? horde.Ground.Height(p) : 0f;
            return p;
        }

        void Settle()
        {
            if (!Alive)
            {
                id = horde.SpawnDriven(family, home, Config.scale, Config.health);
                generation = id >= 0 ? horde.Generation[id] : 0;
            }
            else horde.Health[id] = Config.health;
            Position = home;
            Velocity = Vector3.zero;
            Cracked = false;
            chargeIn = 1f;
            bubbleIn = Config.bubbleEvery * 0.5f;
            spinIn = 0f;
            Begin(BrassMove.Sitting);
            Put(Position + Facing);
        }

        void Begin(BrassMove move, float seconds = 0f)
        {
            Move = move;
            MoveTime = 0f;
            length = seconds;
            struck = false;
            Began?.Invoke(move);
        }

        // Where the player stands decides what their shots are hitting.
        void Put(Vector3 player)
        {
            if (!Alive) return;
            horde.Place(id, Position, Facing);
            horde.Awake[id] = Move != BrassMove.Sitting;
            Vector3 to = player - Position;
            to.y = 0f;
            bool ahead = Vector3.Angle(Facing, to) < Config.front;
            float through = Open ? Config.belly
                : Move == BrassMove.Spinning ? Config.crackedTub * 0.5f
                : ahead ? ClawsDown ? Config.face : Config.guarded
                : Cracked ? Config.crackedTub : Config.tub;
            // His family's own armour is on top of this, and these numbers are meant as they're written.
            horde.Softness[id] = through / Mathf.Max(0.05f, Config.family.damageTakenMultiplier);
            horde.BlastShare[id] = Config.blasts;
        }

        /// <summary>One step. Returns the damage he did to the player, which is also in the horde's list of hits.</summary>
        public float Tick(float dt, in PlayerTarget player, bool playerAlive)
        {
            Warnings.Clear();
            if (Move == BrassMove.Dead) return 0f;
            if (!Alive) { Begin(BrassMove.Dead); Died?.Invoke(); return 0f; }
            Vector3 to = player.position - Position;
            to.y = 0f;
            float dist = to.magnitude, hurt = 0f;
            Vector3 toward = dist > 0.01f ? to / dist : Facing;
            MoveTime += dt;

            if (Move == BrassMove.Sitting)
            {
                if (playerAlive && !horde.Peaceful && (dist < Config.wakeRange || horde.Health[id] < Config.health - 0.01f))
                {
                    Begin(BrassMove.Waking, Config.wakeSeconds);
                    Sounded?.Invoke(Config.roar, Position);
                    Woke?.Invoke();
                }
                Put(player.position);
                return 0f;
            }
            Vector3 off = player.position - home;
            off.y = 0f;
            awayFor = !playerAlive || off.magnitude > Config.leaveRange ? awayFor + dt : 0f;
            if (awayFor > Config.forgetSeconds) { awayFor = 0f; Settle(); GaveUp?.Invoke(); return 0f; }

            if (!Cracked && Health01 <= Config.cracksAt)
            {
                Cracked = true;
                spinIn = 1f;
                Sounded?.Invoke(Config.crack, Position);
                TubCracked?.Invoke();
            }

            Vector3 went = (player.position - lastSeen) / Mathf.Max(1e-4f, dt);
            went.y = 0f;
            lastSeen = player.position;
            theirWay = Vector3.Lerp(theirWay, Vector3.ClampMagnitude(went, 9f), 1f - Mathf.Exp(-4f * dt));

            restIn -= dt; chargeIn -= dt; bubbleIn -= dt; spinIn -= dt; bumpIn -= dt;
            Vector3 want = Vector3.zero;
            switch (Move)
            {
                case BrassMove.Waking:
                    Turn(toward, dt, 0.8f);
                    if (T >= 1f) Sidle();
                    break;
                case BrassMove.Sidling:
                    Turn(toward, dt, 1f);
                    want = Around(toward, dist, dt);
                    if (restIn <= 0f) Choose(toward, dist);
                    break;
                case BrassMove.Raising:
                {
                    if (T < 0.55f) Turn(toward, dt, 1.2f);
                    Vector3 at = Ground(Position + Facing * Config.slamAhead);
                    Warnings.Add(new GroundWarning { at = at, radius = Config.slamRadius, t = T });
                    if (T < 1f) break;
                    hurt += horde.SlamAt(at, Config.slamRadius, Config.slamDamage, player);
                    Sounded?.Invoke(Config.slam, at);
                    Begin(BrassMove.Stuck, Config.slamStuck * (Cracked ? 0.8f : 1f));
                    break;
                }
                case BrassMove.Pawing:
                    if (T < Config.chargeFollows) { Turn(toward, dt, 2f); ChargeWay = Facing; }
                    Warnings.Add(new GroundWarning { at = Position, along = ChargeWay, radius = Config.chargeWidth * 0.5f, length = Run(ChargeWay), t = T });
                    if (T < 1f) break;
                    ran = 0f;
                    Sounded?.Invoke(Config.charge, Position);
                    Begin(BrassMove.Charging);
                    break;
                case BrassMove.Charging:
                    hurt += Charge(player, dt);
                    break;
                case BrassMove.Bubbling:
                    Turn(toward, dt, 0.6f);
                    gapIn -= dt;
                    if (gapIn > 0f) break;
                    if (left <= 0) { Sidle(); break; }
                    left--;
                    gapIn = Config.bubbleGap;
                    Blow(player);
                    break;
                case BrassMove.Tucking:
                    if (T >= 1f) { Sounded?.Invoke(Config.spin, Position); Begin(BrassMove.Spinning, Config.spinSeconds); }
                    break;
                case BrassMove.Spinning:
                    want = toward * Config.spinSpeed;
                    Warnings.Add(new GroundWarning { at = Position, radius = Radius + 0.7f, t = 1f });
                    if (bumpIn <= 0f && dist < Radius + player.radius + 0.7f)
                    {
                        bumpIn = 0.8f;
                        hurt += horde.HurtPlayer(id, Position, Config.spinDamage, blast: true);
                    }
                    if (T >= 1f) Begin(BrassMove.Dizzy, Config.dizzySeconds);
                    break;
                default:
                    if (T >= 1f) Sidle();
                    break;
            }

            if (Move != BrassMove.Charging)
            {
                Velocity = Vector3.Lerp(Velocity, want, 1f - Mathf.Exp((Move == BrassMove.Spinning ? -2.2f : -7f) * dt));
                Step(Velocity * dt);
            }
            if (playerAlive && bumpIn <= 0f && !Open && Move is not (BrassMove.Waking or BrassMove.Charging) && dist < Radius * 0.9f + player.radius && player.position.y < Position.y + Radius * 1.5f)
            {
                bumpIn = Config.bumpEvery;
                hurt += horde.HurtPlayer(id, Position, Config.bumpDamage, blast: true);
            }
            Put(player.position);
            return hurt;
        }

        void Sidle()
        {
            restIn = Cracked ? Config.pause.y : Config.pause.x;
            Begin(BrassMove.Sidling);
        }

        void Choose(Vector3 toward, float dist)
        {
            if (Cracked && spinIn <= 0f && dist < 16f)
            {
                spinIn = Config.spinEvery;
                last = BrassMove.Spinning;
                Sounded?.Invoke(Config.windup, Position);
                Begin(BrassMove.Tucking, Config.spinWindup);
                return;
            }
            if (Vector3.Angle(Facing, toward) > 35f) { restIn = 0.2f; return; }   // still coming round
            if (dist < Config.slamReach && (last != BrassMove.Raising || rng.NextDouble() < 0.45))
            {
                last = BrassMove.Raising;
                Sounded?.Invoke(Config.windup, Position);
                Begin(BrassMove.Raising, Config.slamWindup * (Cracked ? 0.85f : 1f));
                return;
            }
            if (chargeIn <= 0f)
            {
                chargeIn = Config.chargeEvery;
                last = BrassMove.Charging;
                ChargeWay = Facing;
                Sounded?.Invoke(Config.windup, Position);
                Begin(BrassMove.Pawing, Config.chargeWindup);
                return;
            }
            if (bubbleIn <= 0f || dist > Config.slamReach + 2f)
            {
                if (bubbleIn > 0f && dist < 17f) { restIn = 0.3f; last = BrassMove.Sidling; return; }   // comes closer instead
                bubbleIn = Config.bubbleEvery;
                last = BrassMove.Bubbling;
                left = Config.bubbles + (Cracked ? 3 : 0);
                gapIn = 0.35f;
                Begin(BrassMove.Bubbling);
                return;
            }
            restIn = 0.25f;
            last = BrassMove.Sidling;
        }

        // Crabs go sideways. He works his way in as he does.
        Vector3 Around(Vector3 toward, float dist, float dt)
        {
            if ((sideFor -= dt) <= 0f) { sideFor = 1.4f + 1.6f * (float)rng.NextDouble(); side = -side; }
            Vector3 way = Vector3.Cross(Vector3.up, toward) * side + toward * Mathf.Clamp((dist - Config.slamReach * 0.75f) * 0.35f, -0.6f, 1.6f);
            return way.normalized * (Config.sidle * (Cracked ? 1.35f : 1f));
        }

        void Turn(Vector3 toward, float dt, float quick) =>
            Facing = Vector3.RotateTowards(Facing, toward, Config.turnSpeed * quick * (Cracked ? 1.25f : 1f) * Mathf.Deg2Rad * dt, 0f).normalized;

        bool Clear(Vector3 p)
        {
            Vector3 off = p - home;
            off.y = 0f;
            if (off.magnitude > Config.roam + 6f) return false;
            return horde.Ground == null || horde.Ground.Walkable(p) && Mathf.Abs(horde.Ground.Height(p) - Position.y) < 1.8f;
        }

        // How far he'd get that way before something stops him.
        float Run(Vector3 way)
        {
            for (float d = Radius * 0.6f; d < Config.chargeLength; d += 0.8f) if (!Clear(Position + way * d)) return d;
            return Config.chargeLength;
        }

        void Step(Vector3 by)
        {
            by.y = 0f;
            Vector3 next = Position + by, off = next - home;
            off.y = 0f;
            if (off.magnitude > Config.roam) next = home + off.normalized * Config.roam;
            if (horde.Ground != null) next = horde.Ground.Move(Position, next);
            Position = Ground(next);
        }

        float Charge(in PlayerTarget player, float dt)
        {
            float go = Config.chargeSpeed * Mathf.Clamp01(0.35f + MoveTime * 4f) * dt;
            Velocity = ChargeWay * (go / Mathf.Max(1e-4f, dt));
            ran += go;
            Vector3 nose = Position + ChargeWay * (go + Radius * 0.6f);
            if (!Clear(nose))
            {
                Sounded?.Invoke(Config.crash, nose);
                Crashed?.Invoke(nose);
                Velocity = Vector3.zero;
                Begin(BrassMove.Flipped, Config.flippedSeconds);
                return 0f;
            }
            Position = Ground(Position + ChargeWay * go);
            if (ran > Config.chargeLength) { Begin(BrassMove.Skidding, 0.7f); return 0f; }
            if (struck) return 0f;
            Vector3 to = player.position - Position;
            float along = Vector3.Dot(to, ChargeWay), aside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, ChargeWay)));
            if (along < -Radius || along > Radius + player.radius || aside > Config.chargeWidth * 0.5f + player.radius || to.y > Radius) return 0f;
            struck = true;
            return horde.HurtPlayer(id, player.position - ChargeWay, Config.chargeDamage, blast: true);
        }

        void Blow(in PlayerTarget player)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Config.bubbleStray * Mathf.Sqrt((float)rng.NextDouble());
            // One in three goes right where they are, one where they're running to, and one near enough.
            Vector3 at = Ground(player.position + (left % 3 == 0 ? Vector3.zero : left % 3 == 1 ? theirWay * 1.1f : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r));
            Vector3 mouth = Position + Facing * (Radius * 0.7f) + Vector3.up * (Radius * 0.75f);
            shots.Lob(mouth, at, 1.15f + 0.25f * (float)rng.NextDouble(), Config.bubbleDamage, 0.42f, Config.bubbleBurst, Config.bubble);
            Sounded?.Invoke(Config.bubbleSound, mouth);
        }
    }
}
