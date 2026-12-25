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
        /// <summary>A line that stays there, not something about to land: how wide it's drawn. 0: it's a warning.</summary>
        public float fence;

        /// <summary>This is somewhere it'll hit.</summary>
        public readonly bool Holds(Vector3 p)
        {
            Vector3 off = p - at;
            off.y = 0f;
            if (length <= 0f) return off.magnitude < radius;
            Vector3 way = new Vector3(along.x, 0f, along.z).normalized;
            float far = Vector3.Dot(off, way);
            return far > 0f && far < length && (off - way * far).magnitude < radius;
        }
    }

    /// <summary>
    /// The Mother Toad's fight, with no GameObjects. The horde holds her body, so every gun and part can hit it;
    /// this moves it and does the hurting. She lashes with her tongue (which sticks), leaps, calls her eggs to hatch
    /// and, from half health, sweeps and leaps three times running. Her throat takes far more than her hide, and hangs
    /// open whenever something has gone wrong for her: a stuck tongue, the last leap, or a bell in her ear.
    /// </summary>
    public sealed class ToadSim : Fight
    {
        // What a friend can do to her that isn't damage.
        const int Rings = 1, Floods = 2;

        public sealed class Egg
        {
            public Vector3 at;
            public bool shaking, hatched;
            /// <summary>Somebody had it away before she'd counted.</summary>
            public bool gone;
        }

        /// <summary>Something to stand on or behind, when there's water in.</summary>
        public sealed class Raft
        {
            public Vector3 at;
            /// <summary>Seconds until there's another. 0: it's afloat.</summary>
            public float broken;
            public bool Afloat => broken <= 0f;
        }

        /// <summary>What a landing does to the water: it goes out once.</summary>
        public sealed class Wave
        {
            public Vector3 at;
            public float radius;
            public bool past;
        }

        public sealed class Bell
        {
            /// <summary>The foot of its post, and the middle of the bell itself.</summary>
            public Vector3 foot, middle;
            /// <summary>Seconds until it can stun her again, and since it was last struck.</summary>
            public float rest;
            [Own] public float struck = 100f;
            [Own] public Vector3 swing;
        }

        readonly Strikes strikes;
        readonly int family;
        [Own] readonly List<(int id, int generation)> brood = new();
        float croakIn;
        [Own] float bumpIn;
        int leapsLeft;
        [Own] bool struck;
        bool wild;
        [Own] bool wasWild, wasFlooded;
        float sweepFrom, sweepSide;
        Vector3 leapFrom;

        public ToadConfig Config { get; }
        public ToadMove Move { get; private set; } = ToadMove.Asleep;
        protected override int Doing => (int)Move;
        protected override bool Resting => Move == ToadMove.Asleep;
        public bool SecondHalf => Health01 <= 0.5f;
        /// <summary>Her throat is hanging open: now's the time.</summary>
        public bool Open => Move is ToadMove.LashStuck or ToadMove.Winded or ToadMove.Stunned;
        /// <summary>Which way the tongue is going (lash and sweep), flat.</summary>
        public Vector3 TongueWay { get; private set; } = Vector3.forward;
        public Vector3 LandAt { get; private set; }
        public readonly List<Egg> Eggs = new();
        public readonly List<Bell> Bells = new();
        public int EggsLeft { get { int n = 0; foreach (var e in Eggs) if (!e.hatched && !e.gone) n++; return n; } }
        /// <summary>There's water in her arena.</summary>
        public bool Flooded { get; private set; }
        public readonly List<Raft> Rafts = new();
        /// <summary>Everybody's own landing makes its own.</summary>
        [Own] public readonly List<Wave> Waves = new();
        /// <summary>How far out the tongue's stuck.</summary>
        public float TongueReach { get; private set; }
        /// <summary>The raft her tongue's stuck in, or null.</summary>
        public Raft Held { get; private set; }
        public event Action<Raft> Smashed;
        public event Action<Wave> Splashed;

        public event Action Woke, Died, GaveUp;
        public event Action<ToadMove> Began;
        public event Action<Egg> Hatched;
        public event Action<Bell> Rang;
        /// <summary>A friend's let the water in or out.</summary>
        public event Action<bool> Turned;
        public event Action<SoundSet, Vector3> Sounded;

        public ToadSim(ToadConfig config, HordeSim hordeSim, Strikes playerStrikes, int familyIndex, Vector3 middle, int seed = 7)
            : base(hordeSim, familyIndex, config.family.radius * config.scale, config.scale, config.health, config.leaveRange, middle, seed)
        {
            Config = config;
            strikes = playerStrikes;
            family = familyIndex;
            for (int i = 0; i < config.eggs; i++) Eggs.Add(new Egg { at = Around(i, config.eggs, config.eggRing, 0.5f) });
            for (int i = 0; i < config.bells; i++)
            {
                Vector3 foot = Around(i, config.bells, config.bellRing, 0.25f);
                Bells.Add(new Bell { foot = foot, middle = foot + Vector3.up * config.bellHeight });
            }
            for (int i = 0; i < config.rafts; i++) Rafts.Add(new Raft { at = Around(i, config.rafts, config.raftRing, 0.75f) });
            Settle();
        }

        /// <summary>Lets the water in or out. Not with her awake.</summary>
        public bool Flood(bool on)
        {
            if (Fighting) return false;
            if (Following) Ask(Floods, on ? 1 : 0);
            Flooded = wasFlooded = on;
            Waves.Clear();
            foreach (var r in Rafts) r.broken = 0f;
            return true;
        }

        /// <summary>This many of her eggs are somewhere else.</summary>
        public void TakeEggs(int many)
        {
            // Every third one round, so there's never a bare side.
            for (int i = 0; i < Eggs.Count && many > 0; i++)
            {
                var e = Eggs[i * 3 % Eggs.Count];
                if (e.gone || e.hatched) continue;
                (e.gone, e.shaking) = (true, false);
                many--;
            }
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
            foreach (var r in Rafts) r.broken = 0f;
            Waves.Clear();
            Restore();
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
            Next(length);
            Move = move;
            Held = null;
            Announce();
        }

        void Announce()
        {
            struck = false;
            var set = Move switch
            {
                ToadMove.Waking => Config.roar,
                ToadMove.LashWindup or ToadMove.SweepWindup => Config.swell,
                ToadMove.Sweeping => Config.sweep,
                ToadMove.Leaping => Config.leap,
                ToadMove.Croaking => Config.croak,
                _ => null,
            };
            if (set != null) Sounded?.Invoke(set, Position);
            Began?.Invoke(Move);
        }

        protected override void Caught(int was, bool anew)
        {
            if (Flooded != wasFlooded)
            {
                wasFlooded = Flooded;
                Waves.Clear();
                Turned?.Invoke(Flooded);
            }
            if (wild && !wasWild) Sounded?.Invoke(Config.roar, Position);
            wasWild = wild;
            // Somebody else rang one, and it told.
            foreach (var b in Bells) if (b.rest > Config.bellCooldown - 0.5f && b.struck > 1f) Swing(b, Vector3.forward);
            if (Move == ToadMove.Dead) Drop();
            if (!anew) return;
            Announce();
            var before = (ToadMove)was;
            if (Move == ToadMove.Dead) { if (before != ToadMove.Dead) Died?.Invoke(); }
            else if (Move == ToadMove.Asleep) { if (before != ToadMove.Asleep) { Waves.Clear(); GaveUp?.Invoke(); } }
            else if (before == ToadMove.Asleep) Woke?.Invoke();
        }

        public override void Told(int slot, int what, int which, Vector3 way, string text)
        {
            if (what == Rings && which >= 0 && which < Bells.Count) Ring(Bells[which], way);
            else if (what == Floods && Flood(which != 0)) Turned?.Invoke(Flooded);
        }

        void Put()
        {
            if (!Alive) return;
            horde.Place(id, Position, Facing);
            horde.Awake[id] = Move != ToadMove.Asleep;
            horde.Softness[id] = Open ? Config.open : Config.hide;
            horde.BlastShare[id] = Config.blasts;
        }

        protected override float Step(float dt)
        {
            Warnings.Clear();
            foreach (var b in Bells) { b.rest = Mathf.Max(0f, b.rest - dt); b.struck += dt; }
            if (Move == ToadMove.Dead) return 0f;
            if (!Alive)
            {
                if (Following) return 0f;
                Begin(ToadMove.Dead, 0f);
                ClearBrood(byPlayer: true);
                Died?.Invoke();
                return 0f;
            }
            foreach (var bell in Bells) if (strikes.Touched(bell.middle, Config.bellRadius, out var way)) Ring(bell, way);

            bool anyone = Seek(out var prey);
            Vector3 to = prey.position - Position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 toward = dist > 0.01f ? to / dist : Facing;
            Pass(dt);

            if (Move == ToadMove.Asleep)
            {
                if (anyone && !Following && !horde.Peaceful && (Hurt || Anybody(Config.wakeRange)))
                {
                    Rouse();
                    Pick();
                    Begin(ToadMove.Waking, Config.wakeSeconds);
                    Woke?.Invoke();
                }
                Put();
                return 0f;
            }

            if (Move != ToadMove.Leaping && Deserted(dt, Config.forgetSeconds))
            {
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
                        var raft = Flooded ? InTheWay() : null;
                        TongueReach = raft != null ? Along(raft.at) : Config.lashRange;
                        hurtNow += Lash(Me, raft);
                        Sounded?.Invoke(Config.lash, Position + TongueWay * (TongueReach * 0.5f));
                        Begin(ToadMove.LashStuck, (raft != null ? Config.raftStuck : Config.stuckSeconds) * (SecondHalf ? 0.8f : 1f));
                        Held = raft;
                    }
                    break;
                case ToadMove.LashStuck:
                    if (T < 1f) break;
                    if (Held != null) Smash(Held);
                    Watch();
                    break;
                case ToadMove.Winded:
                case ToadMove.Stunned:
                    if (T >= 1f) Watch();
                    break;
                case ToadMove.SweepWindup:
                    if (T < 0.7f) Turn(toward, dt, 1f);
                    sweepFrom = -sweepSide * Config.sweepArc * 0.5f;
                    TongueWay = Way(sweepFrom);
                    Warnings.Add(new GroundWarning { at = Position, radius = Config.sweepRange, t = T });
                    if (T >= 1f) Begin(ToadMove.Sweeping, Config.sweepSeconds);
                    break;
                case ToadMove.Sweeping:
                    hurtNow += Sweep(Me, dt);
                    if (T >= 1f) Watch();
                    break;
                case ToadMove.Crouching:
                    if (T < (Flooded ? Config.floodFollows : 0.8f)) { Turn(toward, dt, 1.2f); LandAt = Reach(prey.position); }
                    Warnings.Add(new GroundWarning { at = LandAt, radius = Config.landRadius, t = T * 0.45f });
                    if (T >= 1f)
                    {
                        leapFrom = Position;
                        Begin(ToadMove.Leaping, Config.airSeconds * Hurry);
                    }
                    break;
                case ToadMove.Leaping:
                    hurtNow += Fly(Me, dt);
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

            hurtNow += Water(Me, MeAlive, dt);
            // Walking into her hurts.
            bumpIn -= dt;
            if (MeAlive && bumpIn <= 0f && Move is not (ToadMove.Leaping or ToadMove.Waking) && Flat(Me.position - Position) < Radius + Me.radius + 0.12f && Me.position.y < Position.y + Radius * 1.6f)
            {
                bumpIn = Config.bumpEvery;
                hurtNow += horde.HurtPlayer(id, Position, Config.bumpDamage, blast: true);
            }
            // Drawn on top of the water, not under it.
            if (Flooded) for (int i = 0; i < Warnings.Count; i++) { var w = Warnings[i]; w.at.y += Config.waterDepth; Warnings[i] = w; }
            Put();
            return hurtNow;
        }

        // The waves go out, and broken rafts come back.
        float Water(in PlayerTarget player, bool playerAlive, float dt)
        {
            if (!Flooded) return 0f;
            foreach (var r in Rafts) r.broken = Mathf.Max(0f, r.broken - dt);
            float hurt = 0f, off = Mathf.Max(0f, player.position.y - Ground(player.position).y);
            for (int i = Waves.Count - 1; i >= 0; i--)
            {
                var w = Waves[i];
                w.radius += Config.waveSpeed * dt;
                Vector3 to = player.position - w.at;
                to.y = 0f;
                if (!w.past && w.radius >= to.magnitude - player.radius)
                {
                    w.past = true;
                    if (playerAlive && off < Config.waveHeight) hurt += horde.HurtPlayer(id, w.at, Config.waveDamage, blast: true);
                }
                if (w.radius > Config.waveReach) Waves.RemoveAt(i);
            }
            return hurt;
        }

        void Smash(Raft raft)
        {
            if (!raft.Afloat) return;
            raft.broken = Config.raftBack;
            Sounded?.Invoke(Config.raftBreaks, raft.at);
            Smashed?.Invoke(raft);
        }

        float Along(Vector3 p) => Vector3.Dot(p - Position, TongueWay);
        float Aside(Vector3 p) => Mathf.Abs(Vector3.Dot(p - Position, Vector3.Cross(Vector3.up, TongueWay)));

        // The first raft her tongue would meet.
        Raft InTheWay()
        {
            Raft first = null;
            foreach (var r in Rafts)
            {
                float along = Along(r.at);
                if (!r.Afloat || along < Radius + 0.5f || along > Config.lashRange + Config.raftRadius || Aside(r.at) > Config.lashWidth * 0.5f + Config.raftRadius * 0.7f) continue;
                if (first == null || along < Along(first.at)) first = r;
            }
            return first;
        }

        // The later leaps of three come quicker.
        float Hurry => wild && leapsLeft < Config.leaps ? Config.hurried : 1f;

        void Watch() => Begin(ToadMove.Watching, SecondHalf ? Config.pause.y : Config.pause.x);

        void Choose(Vector3 toward, float dist)
        {
            if (Following) return;
            Pick();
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
                Begin(ToadMove.SweepWindup, Config.sweepWindup);
            }
            else if (Vector3.Angle(Facing, toward) > 40f) Begin(ToadMove.Watching, 0.25f);   // still turning round
            else
            {
                last = ToadMove.LashWindup;
                TongueWay = Facing;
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
            if (Flooded)
            {
                // Nobody's hit by both.
                var wave = new Wave { at = LandAt, radius = Config.landRadius * 0.7f, past = hurt > 0f };
                Waves.Add(wave);
                Sounded?.Invoke(Config.wash, LandAt);
                Splashed?.Invoke(wave);
                foreach (var r in Rafts) if (new Vector2(r.at.x - LandAt.x, r.at.z - LandAt.z).magnitude < Config.landRadius * 0.8f) Smash(r);
            }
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

        // It stops at a raft, so behind one is safe. On one isn't.
        float Lash(in PlayerTarget player, Raft raft)
        {
            Vector3 to = player.position - Position;
            float along = Along(player.position), aside = Aside(player.position), far = raft != null ? TongueReach + Config.raftRadius : Config.lashRange + player.radius;
            bool hit = along > 0f && along < far && aside < Config.lashWidth * 0.5f + player.radius && to.y < Radius;
            return hit ? horde.HurtPlayer(id, player.position - TongueWay, Config.lashDamage, blast: true) : 0f;
        }

        // The tongue goes round once. Jump it, or roll through it.
        float Sweep(in PlayerTarget player, float dt)
        {
            static float Ease(float t) => t * t * (3f - 2f * t);
            float was = Mathf.Clamp01((MoveTime - dt) / Length), now = T;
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
                if (e.hatched || e.shaking || e.gone) continue;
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
                // The host's comes out for everybody.
                int frog = Following ? -1 : horde.Spawn(family, e.at);
                if (frog >= 0) brood.Add((frog, horde.Generation[frog]));
                Sounded?.Invoke(Config.crack, e.at);
                Hatched?.Invoke(e);
            }
        }

        void Swing(Bell bell, Vector3 push)
        {
            bell.struck = 0f;
            push.y = 0f;
            bell.swing = push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.forward;
            Sounded?.Invoke(Config.bellSound, bell.middle);
            Rang?.Invoke(bell);
        }

        /// <summary>Strikes a bell. It stuns her if she was getting ready for something and it's had time to settle.</summary>
        public void Ring(Bell bell, Vector3 push)
        {
            if (bell.struck < 0.4f) return;
            Swing(bell, push);
            if (Following) { Ask(Rings, Bells.IndexOf(bell), push); return; }
            if (!Alive || bell.rest > 0f || Move is not (ToadMove.LashWindup or ToadMove.SweepWindup or ToadMove.Crouching or ToadMove.Croaking)) return;
            bell.rest = Config.bellCooldown;
            leapsLeft = 0;
            foreach (var e in Eggs) e.shaking = false;
            Begin(ToadMove.Stunned, Config.bellStun);
        }
    }
}
