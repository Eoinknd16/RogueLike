using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum ToadMove { Asleep, Waking, Watching, LashWindup, LashStuck, SweepWindup, Sweeping, Crouching, Leaping, Landed, Winded, Croaking, Stunned, Dead }

    /// <summary>Somewhere on the ground that's about to hurt: a ring, or a strip when it has a length.</summary>
    public struct GroundWarning
    {
        public Vector3 at, along;
        /// <summary>A ring's radius, or half a strip's width.</summary>
        public float radius;
        /// <summary>A strip's length. 0 for a ring.</summary>
        public float length;
        /// <summary>0 when it appears, 1 when it lands.</summary>
        public float t;
    }

    /// <summary>
    /// The Mother Toad's fight, with no GameObjects. The horde holds her body, so every gun and part can hit it;
    /// this moves it and does the hurting. She lashes with her tongue (which sticks), leaps, calls her eggs to hatch
    /// and, from half health, sweeps and leaps three times running. Her throat takes far more than her hide, and hangs
    /// open whenever something has gone wrong for her: a stuck tongue, the last leap, or a bell in her ear.
    /// </summary>
    public sealed class ToadSim
    {
        public sealed class Egg
        {
            public Vector3 at;
            public bool shaking, hatched;
        }

        public sealed class Bell
        {
            /// <summary>The foot of its post, and the middle of the bell itself.</summary>
            public Vector3 foot, middle;
            /// <summary>Seconds until it can stun her again, and since it was last struck.</summary>
            public float rest, struck = 100f;
            public Vector3 swing;
        }

        readonly HordeSim horde;
        readonly BulletSim bullets;
        readonly int family;
        readonly System.Random rng;
        readonly List<(int id, int generation)> brood = new();
        readonly Vector3 home;
        int id = -1, generation;
        float croakIn, bumpIn, awayFor, moveLength;
        int leapsLeft;
        bool struck, wild;
        float sweepFrom, sweepSide;
        ToadMove before;
        Vector3 leapFrom;

        public ToadConfig Config { get; }
        public ToadMove Move { get; private set; } = ToadMove.Asleep;
        /// <summary>Seconds into the current move, and 0 to 1 through it.</summary>
        public float MoveTime { get; private set; }
        public float T => moveLength > 0f ? Mathf.Clamp01(MoveTime / moveLength) : 1f;
        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public float Radius => Config.family.radius * Config.scale;
        public bool Alive => id >= 0 && horde.IsAlive(id) && horde.Generation[id] == generation;
        public float Health01 => Alive ? Mathf.Clamp01(horde.Health[id] / Config.health) : 0f;
        public bool Fighting => Alive && Move != ToadMove.Asleep;
        public bool SecondHalf => Health01 <= 0.5f;
        /// <summary>Her throat is hanging open: now's the time.</summary>
        public bool Open => Move is ToadMove.LashStuck or ToadMove.Winded or ToadMove.Stunned;
        /// <summary>Which way the tongue is going (lash and sweep), flat.</summary>
        public Vector3 TongueWay { get; private set; } = Vector3.forward;
        public Vector3 LandAt { get; private set; }
        public float HitFlash => Alive ? horde.HitFlash[id] : 0f;
        public readonly List<Egg> Eggs = new();
        public readonly List<Bell> Bells = new();
        public readonly List<GroundWarning> Warnings = new();
        public int EggsLeft { get { int n = 0; foreach (var e in Eggs) if (!e.hatched) n++; return n; } }

        public event Action Woke, Died, GaveUp;
        public event Action<ToadMove> Began;
        public event Action<Egg> Hatched;
        public event Action<Bell> Rang;
        public event Action<SoundSet, Vector3> Sounded;

        public ToadSim(ToadConfig config, HordeSim hordeSim, BulletSim bulletSim, int familyIndex, Vector3 middle, int seed = 7)
        {
            Config = config;
            horde = hordeSim;
            bullets = bulletSim;
            family = familyIndex;
            rng = new System.Random(seed);
            home = Ground(middle);
            for (int i = 0; i < config.eggs; i++) Eggs.Add(new Egg { at = Around(i, config.eggs, config.eggRing, 0.5f) });
            for (int i = 0; i < config.bells; i++)
            {
                Vector3 foot = Around(i, config.bells, config.bellRing, 0.25f);
                Bells.Add(new Bell { foot = foot, middle = foot + Vector3.up * config.bellHeight });
            }
            horde.Exploded += OnBlast;
            Settle();
        }

        public void Dispose() => horde.Exploded -= OnBlast;

        Vector3 Ground(Vector3 p)
        {
            p.y = horde.Ground != null ? horde.Ground.Height(p) : 0f;
            return p;
        }

        Vector3 Around(int i, int of, float ring, float offset)
        {
            float a = (i + offset) * Mathf.PI * 2f / Mathf.Max(1, of);
            Vector3 p = home + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * ring;
            if (horde.Ground != null && !horde.Ground.Walkable(p) && horde.Ground.TryNearestWalkable(p, 12, out var near)) p = near;
            return Ground(p);
        }

        // Asleep in the middle, whole, with every egg where it was.
        void Settle()
        {
            ClearBrood(byPlayer: false);
            foreach (var e in Eggs) e.shaking = e.hatched = false;
            if (!Alive)
            {
                id = horde.SpawnDriven(family, home, Config.scale, Config.health);
                generation = id >= 0 ? horde.Generation[id] : 0;
            }
            else horde.Health[id] = Config.health;
            Position = home;
            croakIn = Config.croakEvery * 0.4f;
            wild = false;
            leapsLeft = 0;
            Begin(ToadMove.Asleep, 0f);
            Put();
        }

        void ClearBrood(bool byPlayer)
        {
            foreach (var (b, g) in brood) if (horde.IsAlive(b) && horde.Generation[b] == g) horde.Kill(b, byPlayer);
            brood.Clear();
        }

        void Begin(ToadMove move, float length)
        {
            before = Move;
            Move = move;
            MoveTime = 0f;
            moveLength = length;
            struck = false;
            Began?.Invoke(move);
        }

        void Put()
        {
            if (!Alive) return;
            horde.Place(id, Position, Facing);
            horde.Awake[id] = Move != ToadMove.Asleep;
            horde.Softness[id] = Open ? Config.open : Config.hide;
            horde.BlastShare[id] = Config.blasts;
        }

        /// <summary>One step. Returns the damage she did to the player, which is also in the horde's list of hits.</summary>
        public float Tick(float dt, in PlayerTarget player, bool playerAlive)
        {
            Warnings.Clear();
            foreach (var b in Bells) { b.rest = Mathf.Max(0f, b.rest - dt); b.struck += dt; }
            if (Move == ToadMove.Dead) return 0f;
            if (!Alive)
            {
                Begin(ToadMove.Dead, 0f);
                ClearBrood(byPlayer: true);
                Died?.Invoke();
                return 0f;
            }
            ListenForBells(dt);

            Vector3 to = player.position - Position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 toward = dist > 0.01f ? to / dist : Facing;
            MoveTime += dt;

            if (Move == ToadMove.Asleep)
            {
                bool hurt = horde.Health[id] < Config.health - 0.01f;
                if (playerAlive && !horde.Peaceful && (hurt || dist <= Config.wakeRange))
                {
                    Begin(ToadMove.Waking, Config.wakeSeconds);
                    Sounded?.Invoke(Config.roar, Position);
                    Woke?.Invoke();
                }
                Put();
                return 0f;
            }

            Vector3 fromHome = player.position - home;
            fromHome.y = 0f;
            awayFor = !playerAlive || fromHome.magnitude > Config.leaveRange ? awayFor + dt : 0f;
            if (awayFor > Config.forgetSeconds && Move != ToadMove.Leaping)
            {
                awayFor = 0f;
                Settle();
                GaveUp?.Invoke();
                return 0f;
            }

            croakIn -= dt;
            float hurtNow = 0f;
            switch (Move)
            {
                case ToadMove.Waking:
                    Turn(toward, dt, 0.7f);
                    if (T >= 1f) Watch();
                    break;
                case ToadMove.Watching:
                    Turn(toward, dt, 1f);
                    if (T >= 1f) Choose(toward, dist);
                    break;
                case ToadMove.LashWindup:
                    if (T < Config.lashFollows) { Turn(toward, dt, 1.4f); TongueWay = Facing; }
                    Warnings.Add(new GroundWarning { at = Position, along = TongueWay, radius = Config.lashWidth * 0.5f, length = Config.lashRange, t = T });
                    if (T >= 1f)
                    {
                        hurtNow += Lash(player);
                        Sounded?.Invoke(Config.lash, Position + TongueWay * (Config.lashRange * 0.5f));
                        Begin(ToadMove.LashStuck, Config.stuckSeconds * (SecondHalf ? 0.8f : 1f));
                    }
                    break;
                case ToadMove.LashStuck:
                case ToadMove.Winded:
                case ToadMove.Stunned:
                    if (T >= 1f) Watch();
                    break;
                case ToadMove.SweepWindup:
                    if (T < 0.7f) Turn(toward, dt, 1f);
                    sweepFrom = -sweepSide * Config.sweepArc * 0.5f;
                    TongueWay = Way(sweepFrom);
                    Warnings.Add(new GroundWarning { at = Position, radius = Config.sweepRange, t = T });
                    if (T >= 1f)
                    {
                        Sounded?.Invoke(Config.sweep, Position);
                        Begin(ToadMove.Sweeping, Config.sweepSeconds);
                    }
                    break;
                case ToadMove.Sweeping:
                    hurtNow += Sweep(player, dt);
                    if (T >= 1f) Watch();
                    break;
                case ToadMove.Crouching:
                    if (T < 0.8f) { Turn(toward, dt, 1.2f); LandAt = Reach(player.position); }
                    Warnings.Add(new GroundWarning { at = LandAt, radius = Config.landRadius, t = T * 0.45f });
                    if (T >= 1f)
                    {
                        leapFrom = Position;
                        Sounded?.Invoke(Config.leap, Position);
                        Begin(ToadMove.Leaping, Config.airSeconds * Hurry);
                    }
                    break;
                case ToadMove.Leaping:
                    hurtNow += Fly(player, dt);
                    break;
                case ToadMove.Landed:
                    if (T < 1f) break;
                    if (leapsLeft > 0) Crouch();
                    else Watch();
                    break;
                case ToadMove.Croaking:
                    Turn(toward, dt, 0.5f);
                    if (T >= 1f) { Hatch(); Watch(); }
                    break;
            }

            // Walking into her hurts.
            bumpIn -= dt;
            if (playerAlive && bumpIn <= 0f && Move is not (ToadMove.Leaping or ToadMove.Waking) && dist < Radius + player.radius + 0.12f && player.position.y < Position.y + Radius * 1.6f)
            {
                bumpIn = Config.bumpEvery;
                hurtNow += horde.HurtPlayer(id, Position, Config.bumpDamage, blast: true);
            }
            Put();
            return hurtNow;
        }

        // The later leaps of three come quicker.
        float Hurry => wild && leapsLeft < Config.leaps ? Config.hurried : 1f;

        void Watch() => Begin(ToadMove.Watching, SecondHalf ? Config.pause.y : Config.pause.x);

        void Choose(Vector3 toward, float dist)
        {
            // Half her health gone: from here she leaps in threes.
            if (SecondHalf && !wild)
            {
                wild = true;
                Sounded?.Invoke(Config.roar, Position);
                leapsLeft = Config.leaps;
                Crouch();
                return;
            }
            if (croakIn <= 0f && EggsLeft > 0 && Brood() < Config.mostBrood)
            {
                croakIn = Config.croakEvery;
                ShakeEggs();
                Sounded?.Invoke(Config.croak, Position);
                Begin(ToadMove.Croaking, Config.croakSeconds);
                return;
            }
            double roll = rng.NextDouble();
            bool far = dist > Config.lashRange * 0.92f, close = dist < Config.sweepRange * 0.9f;
            if (far || (roll < 0.34 && last != ToadMove.Leaping))
            {
                last = ToadMove.Leaping;
                leapsLeft = wild ? Config.leaps : 1;
                Crouch();
            }
            else if (wild && close && roll < 0.66 && last != ToadMove.Sweeping)
            {
                last = ToadMove.Sweeping;
                sweepSide = rng.NextDouble() < 0.5 ? -1f : 1f;
                Sounded?.Invoke(Config.swell, Position);
                Begin(ToadMove.SweepWindup, Config.sweepWindup);
            }
            else if (Vector3.Angle(Facing, toward) > 40f) Begin(ToadMove.Watching, 0.25f);   // still turning round
            else
            {
                last = ToadMove.LashWindup;
                TongueWay = Facing;
                Sounded?.Invoke(Config.swell, Position);
                Begin(ToadMove.LashWindup, Config.lashWindup * (SecondHalf ? 0.85f : 1f));
            }
        }
        ToadMove last;

        void Crouch()
        {
            LandAt = Position;
            Begin(ToadMove.Crouching, Config.crouchSeconds * Hurry);
        }

        float Fly(in PlayerTarget player, float dt)
        {
            Warnings.Add(new GroundWarning { at = LandAt, radius = Config.landRadius, t = 0.45f + T * 0.55f });
            Vector3 p = Vector3.Lerp(leapFrom, LandAt, T);
            p.y += Mathf.Sin(T * Mathf.PI) * Config.leapHeight;
            Position = p;
            Vector3 way = LandAt - leapFrom;
            way.y = 0f;
            if (way.sqrMagnitude > 1f) Turn(way.normalized, dt, 2f);
            if (T < 1f) return 0f;
            Position = LandAt;
            float hurt = horde.SlamAt(LandAt, Config.landRadius, Config.landDamage, player);
            Sounded?.Invoke(Config.land, LandAt);
            leapsLeft--;
            if (leapsLeft > 0) Begin(ToadMove.Landed, 0.22f);
            else if (wild) Begin(ToadMove.Winded, Config.windedSeconds);
            else Begin(ToadMove.Landed, Config.landSeconds);
            return hurt;
        }

        void Turn(Vector3 toward, float dt, float quick) =>
            Facing = Vector3.RotateTowards(Facing, toward, Config.turnSpeed * quick * Mathf.Deg2Rad * dt, 0f).normalized;

        // A way relative to where she's facing, degrees clockwise.
        Vector3 Way(float angle) => Quaternion.Euler(0f, angle, 0f) * Facing;

        // As near the player as her arena allows.
        Vector3 Reach(Vector3 p)
        {
            Vector3 off = p - home;
            off.y = 0f;
            p = home + Vector3.ClampMagnitude(off, Config.roam);
            if (horde.Ground != null && !horde.Ground.Walkable(p)) p = horde.Ground.TryNearestWalkable(p, 12, out var near) ? near : home;
            return Ground(p);
        }

        float Lash(in PlayerTarget player)
        {
            Vector3 to = player.position - Position;
            float along = Vector3.Dot(to, TongueWay), aside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, TongueWay)));
            bool hit = along > 0f && along < Config.lashRange + player.radius && aside < Config.lashWidth * 0.5f + player.radius && to.y < Radius;
            return hit ? horde.HurtPlayer(id, player.position - TongueWay, Config.lashDamage, blast: true) : 0f;
        }

        // The tongue goes round once. Jump it, or roll through it.
        float Sweep(in PlayerTarget player, float dt)
        {
            static float Ease(float t) => t * t * (3f - 2f * t);
            float was = Mathf.Clamp01((MoveTime - dt) / moveLength), now = T;
            float a = sweepFrom + sweepSide * Config.sweepArc * Ease(was), b = sweepFrom + sweepSide * Config.sweepArc * Ease(now);
            TongueWay = Way(b);
            if (struck) return 0f;
            Vector3 to = player.position - Position;
            float high = to.y;
            to.y = 0f;
            float r = to.magnitude;
            if (r > Config.sweepRange + player.radius || r < 0.01f) return 0f;
            float at = Vector3.SignedAngle(Facing, to, Vector3.up), wide = Mathf.Atan2(player.radius + 0.3f, r) * Mathf.Rad2Deg;
            if (at < Mathf.Min(a, b) - wide || at > Mathf.Max(a, b) + wide || high > Config.sweepHeight) return 0f;
            struck = true;
            return horde.HurtPlayer(id, player.position - Vector3.Cross(Vector3.up, TongueWay) * sweepSide, Config.sweepDamage, blast: true);
        }

        int Brood()
        {
            brood.RemoveAll(b => !horde.IsAlive(b.id) || horde.Generation[b.id] != b.generation);
            return brood.Count;
        }

        // Any that are left will do.
        void ShakeEggs()
        {
            int left = Config.hatches, start = rng.Next(Mathf.Max(1, Eggs.Count));
            for (int i = 0; i < Eggs.Count && left > 0; i++)
            {
                var e = Eggs[(start + i * 3) % Eggs.Count];
                if (e.hatched || e.shaking) continue;
                e.shaking = true;
                left--;
            }
        }

        void Hatch()
        {
            foreach (var e in Eggs)
            {
                if (!e.shaking) continue;
                e.shaking = false;
                e.hatched = true;
                int frog = horde.Spawn(family, e.at);
                if (frog >= 0) brood.Add((frog, horde.Generation[frog]));
                Sounded?.Invoke(Config.crack, e.at);
                Hatched?.Invoke(e);
            }
        }

        void ListenForBells(float dt)
        {
            if (bullets == null) return;
            for (int k = 0; k < bullets.Count; k++)
            {
                int b = bullets.Live[k];
                Vector3 end = bullets.Position[b], step = bullets.Velocity[b] * dt;
                foreach (var bell in Bells)
                {
                    Vector3 rel = bell.middle - (end - step);
                    float t = step.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(rel, step) / step.sqrMagnitude) : 0f;
                    float reach = Config.bellRadius + bullets.Radius[b];
                    if ((rel - step * t).sqrMagnitude <= reach * reach) Ring(bell, step);
                }
            }
        }

        void OnBlast(Vector3 at, float radius)
        {
            if (horde.BlastIsSlam) return;
            float reach = radius + Config.bellRadius;
            foreach (var bell in Bells)
                if ((bell.middle - at).sqrMagnitude < reach * reach) Ring(bell, bell.middle - at);
        }

        /// <summary>Strikes a bell. It stuns her if she was getting ready for something and it's had time to settle.</summary>
        public void Ring(Bell bell, Vector3 push)
        {
            if (bell.struck < 0.4f) return;
            bell.struck = 0f;
            push.y = 0f;
            bell.swing = push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.forward;
            Sounded?.Invoke(Config.bellSound, bell.middle);
            Rang?.Invoke(bell);
            if (!Alive || bell.rest > 0f || Move is not (ToadMove.LashWindup or ToadMove.SweepWindup or ToadMove.Crouching or ToadMove.Croaking)) return;
            bell.rest = Config.bellCooldown;
            leapsLeft = 0;
            foreach (var e in Eggs) e.shaking = false;
            Begin(ToadMove.Stunned, Config.bellStun);
        }
    }
}
