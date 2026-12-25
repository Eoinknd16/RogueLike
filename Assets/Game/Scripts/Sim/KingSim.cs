using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum KingMove { Walking, Waiting, Coming, Waking, Circling, Marching, Winded, Centring, Winding, Spinning, Whistling, Reversing, Dizzy, Toppling, Fleeing, Dead }

    /// <summary>
    /// The Thousand-Legged King, with no GameObjects. He walks his rounds and minds nobody, until somebody runs in under
    /// him and pulls his brake. Then he goes round them in a ring and marches straight over them: keep out from under
    /// each foot as it comes down, and shoot the joints that come open when he stops. Past half his health he lies
    /// down and swings himself round like the hand of a clock, with one way through. And somebody's been driving.
    /// </summary>
    public sealed class KingSim : Fight
    {
        const int Pulls = 1;
        // More than anything does in one step, and little enough that a scratch still counts.
        const float Whole = 20000f;
        /// <summary>How far ahead of its cart's middle a joint is, metres, and how far above. The models are made to it.</summary>
        public const float JointAhead = 2.1f, JointAbove = 0.55f;

        /// <summary>One length of him: a body that takes the damage for all of him.</summary>
        public sealed class Segment
        {
            [Body] public int id = -1;
            [Own] public int generation;
            [Own] public Vector3 at, facing = Vector3.forward;
            /// <summary>Its joint's come open.</summary>
            public bool open;
            /// <summary>1 when it's just been hit, falling to 0.</summary>
            [Own] public float flash;
        }

        public sealed class Foot
        {
            public int segment;
            /// <summary>-1 or 1.</summary>
            public float side;
            public Vector3 at, from, to;
            /// <summary>0 to 1 through a step. 1: it's down.</summary>
            public float step = 1f;
            public bool down = true;
        }

        readonly HostileShots shots;
        // His rounds, smoothed, and how far along them each point is.
        [Own] readonly List<Vector3> rounds = new();
        [Own] readonly List<float> marks = new();
        [Own] readonly List<Vector3> trail = new();   // where his head's been, newest first
        [Own] float walked, wallIn, sank;
        [Own] bool wasChanged, laid;
        float gone, restIn, sackIn, spinIn, ran, runUp, spinAt, spinWay = 1f, side = 1f, boltIn;
        Vector3 marchWay = Vector3.forward, bolt = Vector3.forward;

        public KingConfig Config { get; }
        public KingMove Move { get; private set; } = KingMove.Walking;
        protected override int Doing => (int)Move;
        protected override bool Resting => Move is KingMove.Walking or KingMove.Waiting or KingMove.Coming;
        public readonly List<Segment> Segments = new();
        [Own] public readonly List<Foot> Feet = new();
        /// <summary>The lamp says stop: he waits at his court now.</summary>
        public bool Called { get; private set; }
        public bool Changed { get; private set; }
        /// <summary>He got away, whoever he was.</summary>
        public bool Escaped { get; private set; }
        /// <summary>How low he's sunk, 0 up on his legs, 1 as far as he goes.</summary>
        public float Sunk => sank;
        /// <summary>Which of his lengths there's a way through after, while he's a wall.</summary>
        public int GapAfter { get; private set; } = 1;
        public float WallAngle => spinAt;
        public bool Open => Move is KingMove.Winded or KingMove.Dizzy;
        /// <summary>He's lying out straight from the middle.</summary>
        public bool Wall => Move is KingMove.Winding or KingMove.Spinning or KingMove.Whistling or KingMove.Reversing or KingMove.Dizzy;

        protected override bool Grows => Move < KingMove.Toppling;
        public override FoeBar? Bar => Move == KingMove.Fleeing
            ? new FoeBar { name = Config.driverName, health01 = Health01, notchAt = -1f, color = new Color(1f, 0.78f, 0.3f), open = true, hint = "He's getting away!" }
            : new FoeBar { name = Config.displayName, health01 = Health01, notchAt = Config.changesAt, passed = Changed, color = new Color(0.3f, 0.78f, 0.9f), open = Open, hint = "Shoot the glowing joints!" };

        public event Action Woke, Died, GaveUp, Pulled, Turned, Toppled;
        public event Action<KingMove> Began;
        /// <summary>A foot's come down, here.</summary>
        public event Action<Vector3> Stamped;
        public event Action<SoundSet, Vector3> Sounded;

        /// <summary>There's nobody driving, and it only goes where it's told: on its rounds, or down on its knees at the court.</summary>
        public bool Tame { get; }
        /// <summary>It's only the mill here, but in the host's world he's still lying where he fell.</summary>
        [Own] public bool Fallen { get; private set; }

        /// <param name="tame">Somebody's already seen to him, and this is only the mill.</param>
        public KingSim(KingConfig config, HordeSim hordeSim, HostileShots hostile, int familyIndex, bool called, bool tame = false, int seed = 11)
            : base(hordeSim, familyIndex, config.headRadius, config.headRadius / Mathf.Max(0.05f, config.family.radius), config.health, config.leaveRange, new Vector3(config.court.x, 0f, config.court.y), seed)
        {
            Config = config;
            shots = hostile;
            Called = called;
            Tame = tame;
            LayRounds();
            for (int i = 0; i < config.segments; i++)
            {
                Segments.Add(new Segment());
                foreach (float s in new[] { -1f, 1f }) Feet.Add(new Foot { segment = i, side = s });
            }
            Settle();
        }

        /// <summary>The middle of his court.</summary>
        public Vector3 Court => home;
        /// <summary>Where whoever wants to stop him has to get to.</summary>
        public Vector3 Brake => Segments[Mathf.Min(Config.brakeOn, Segments.Count - 1)].at;
        /// <summary>How high off the ground his belly is.</summary>
        public float High => Mathf.Lerp(Config.high, Config.sags, sank);

        /// <summary>He's between them and the sun.</summary>
        public bool Shades(Vector3 feet)
        {
            if (Move >= KingMove.Toppling && !Tame) return false;
            foreach (var s in Segments) if (Flat(s.at - feet) < Config.gap * 0.62f) return true;
            return false;
        }

        // ---------- his rounds ----------

        void LayRounds()
        {
            var p = Config.route;
            int n = p.Count;
            if (n < 3) { rounds.Add(home); marks.Add(0f); marks.Add(1f); return; }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[(i + n - 1) % n], b = p[i], c = p[(i + 1) % n], d = p[(i + 2) % n];
                for (int k = 0; k < 6; k++)
                {
                    float t = k / 6f, t2 = t * t, t3 = t2 * t;
                    Vector2 q = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3);
                    rounds.Add(new Vector3(q.x, 0f, q.y));
                }
            }
            float far = 0f;
            for (int i = 0; i < rounds.Count; i++)
            {
                marks.Add(far);
                far += Flat(rounds[(i + 1) % rounds.Count] - rounds[i]);
            }
            marks.Add(far);
        }

        /// <summary>How far round it is, metres.</summary>
        public float Lap => marks[^1];

        Vector3 Round(float far)
        {
            if (rounds.Count < 2) return home;
            far = Mathf.Repeat(far, Lap);
            int i = marks.BinarySearch(far);
            if (i < 0) i = ~i - 1;
            i = Mathf.Clamp(i, 0, rounds.Count - 1);
            return Ground(Vector3.Lerp(rounds[i], rounds[(i + 1) % rounds.Count], Mathf.InverseLerp(marks[i], marks[i + 1], far)));
        }

        // Where on his rounds he stops at his court: far enough on that it's his brake that's in the middle.
        float Stop()
        {
            float best = float.MaxValue, at = 0f;
            for (int i = 0; i < rounds.Count; i++)
            {
                float d = Flat(rounds[i] - home);
                if (d < best) (best, at) = (d, marks[i]);
            }
            return at + Config.gap * (Config.brakeOn + 1);
        }

        // ---------- his body ----------

        void Settle()
        {
            (Changed, wasChanged, Escaped) = (false, false, false);
            Move = KingMove.Walking;
            Restore();
            foreach (var s in Segments) s.open = false;
            (restIn, sackIn, spinIn) = (1f, 3f, 0f);
            // On his rounds, or stood where he's been told to.
            if (Called) gone = Stop();
            LayTrail();
            Begin(Called ? KingMove.Waiting : KingMove.Walking);
            Put();
        }

        void LayTrail()
        {
            trail.Clear();
            for (float d = 0f; d < Config.gap * (Config.segments + 2); d += 0.7f) trail.Add(Round(gone - d));
            Position = trail[0];
            Vector3 way = trail[0] - trail[1];
            way.y = 0f;
            if (way.sqrMagnitude > 1e-4f) Facing = way.normalized;
            Follow();
            foreach (var f in Feet) { f.at = f.from = f.to = Under(f, 0f); (f.step, f.down) = (1f, true); }
        }

        protected override void Restore()
        {
            if (Tame) return;
            if (Move == KingMove.Fleeing) Reborn(Config.driverRadius / Mathf.Max(0.05f, Config.family.radius), Config.driverHealth);
            else base.Restore();
        }

        // Every length of him goes where his head went.
        void Follow()
        {
            float along = 0f;
            int k = 0;
            for (int i = 0; i < Segments.Count; i++)
            {
                float want = Config.gap * (i + 1);
                while (k + 1 < trail.Count && along + Flat(trail[k + 1] - trail[k]) < want) { along += Flat(trail[k + 1] - trail[k]); k++; }
                Vector3 a = trail[Mathf.Min(k, trail.Count - 1)], b = trail[Mathf.Min(k + 1, trail.Count - 1)];
                float step = Flat(b - a), t = step > 1e-4f ? Mathf.Clamp01((want - along) / step) : 0f;
                var s = Segments[i];
                s.at = Ground(Vector3.Lerp(a, b, t));
                Vector3 way = (i == 0 ? Position : Segments[i - 1].at) - s.at;
                way.y = 0f;
                if (way.sqrMagnitude > 0.01f) s.facing = way.normalized;
            }
        }

        // Straight out from the middle, at whatever angle he's got to.
        void Lie(float how)
        {
            Vector3 straight = Quaternion.Euler(0f, spinAt, 0f) * Vector3.forward;
            Position = Ground(Vector3.Lerp(Position, home, how));
            Facing = Vector3.Slerp(Facing, -straight, how).normalized;
            for (int i = 0; i < Segments.Count; i++)
            {
                var s = Segments[i];
                s.at = Ground(Vector3.Lerp(s.at, home + straight * (Config.gap * (i + 1)), how));
                s.facing = Vector3.Slerp(s.facing, -straight, how).normalized;
            }
        }

        // Up from lying out straight: his body starts from where it is.
        void Relay()
        {
            trail.Clear();
            trail.Add(Position);
            foreach (var s in Segments) trail.Add(s.at);
        }

        void Advance(float metres)
        {
            walked += metres;
            if (trail.Count == 0 || Flat(Position - trail[0]) > 0.35f) trail.Insert(0, Position);
            // Enough of it for the last of him, and a bit.
            int most = Mathf.CeilToInt(Config.gap * (Config.segments + 2) / 0.35f);
            if (trail.Count > most) trail.RemoveRange(most, trail.Count - most);
            Follow();
        }

        // ---------- feet ----------

        Vector3 Under(Foot f, float ahead)
        {
            var s = Segments[f.segment];
            return Ground(s.at + Vector3.Cross(Vector3.up, s.facing) * (f.side * Config.legOut) + s.facing * ahead);
        }

        float Walk(float dt, float pace)
        {
            float hurt = 0f, air = Config.stride / Mathf.Max(0.2f, pace) * Config.swings;
            foreach (var f in Feet)
            {
                float phase = Mathf.Repeat(walked / Config.stride + f.segment * 0.36f + (f.side > 0f ? 0.5f : 0f), 1f);
                if (f.down && phase < Config.swings * 0.5f)
                {
                    (f.down, f.from, f.step) = (false, f.at, 0f);
                    // Where it'll be wanted by the time it's got there.
                    f.to = Under(f, pace * air + Config.stride * (1f - Config.swings) * 0.5f);
                }
                if (f.down) continue;
                f.step = Mathf.Min(1f, f.step + dt / Mathf.Max(0.05f, air));
                f.at = Vector3.Lerp(f.from, f.to, Mathf.SmoothStep(0f, 1f, f.step));
                bool stands = horde.Ground == null || horde.Ground.Walkable(f.to);
                if (stands) Warnings.Add(new GroundWarning { at = f.to, radius = Config.stampRadius, t = f.step });
                if (f.step < 1f) continue;
                (f.down, f.at) = (true, f.to);
                Stamped?.Invoke(f.at);
                Trample(f.at);
                if (Tame) continue;
                if (!stands || !MeAlive || Flat(Me.position - f.at) > Config.stampRadius + Me.radius || Me.position.y > f.at.y + 2f) continue;
                hurt += horde.HurtPlayer(id, f.at, Config.stampDamage, blast: true);
            }
            return hurt;
        }

        // He doesn't look where he's going.
        void Trample(Vector3 at)
        {
            if (Following || Config.tramples <= 0f || !Resting) return;
            horde.QueryRadius(at, Config.stampRadius, under);
            foreach (int c in under) if (!horde.Driven[c] && !horde.Led[c] && horde.Position[c].y < at.y + 2f) horde.Damage(c, Config.tramples, byPlayer: false);
        }
        [Own] readonly List<int> under = new();

        // Stood still: whatever's in the air comes down, and the rest shuffle to where they ought to be.
        void Stand(float dt)
        {
            float ease = 1f - Mathf.Exp(-7f * dt);
            foreach (var f in Feet)
            {
                (f.step, f.down) = (1f, true);
                f.at = f.to = Vector3.Lerp(f.at, Under(f, 0f), ease);
            }
        }

        void Put()
        {
            if (Tame) return;
            float share = Mathf.Max(0.05f, Config.family.damageTakenMultiplier);
            bool driver = Move == KingMove.Fleeing;
            if (Alive)
            {
                horde.Place(id, Position + Vector3.up * (driver ? 0f : High - Config.headRadius * 0.4f), Facing);
                horde.Awake[id] = !Resting;
                // On his rounds he doesn't notice, and nothing gets through.
                horde.Softness[id] = Resting ? 0f : (driver ? 1f : Config.head) / share;
                horde.BlastShare[id] = driver ? 1f : Config.blasts;
                if (Resting && !Following) horde.Health[id] = horde.SpawnHealth[id];
            }
            foreach (var s in Segments)
            {
                bool lives = s.id >= 0 && horde.IsAlive(s.id) && horde.Generation[s.id] == s.generation;
                if (Move >= KingMove.Toppling)
                {
                    if (lives) horde.Release(s.id);
                    s.id = -1;
                    continue;
                }
                if (!lives)
                {
                    s.id = horde.SpawnDriven(Family, s.at, Config.segmentRadius / Mathf.Max(0.05f, Config.family.radius), Whole);
                    if (s.id < 0) continue;
                    s.generation = horde.Generation[s.id];
                }
                // An open joint's what there is to hit, so that's where its body goes.
                horde.Place(s.id, s.open ? s.at + s.facing * (JointAhead * 0.85f) + Vector3.up * (High + JointAbove - Config.segmentRadius) : s.at + Vector3.up * (High - Config.segmentRadius * 0.5f), s.facing);
                horde.Awake[s.id] = !Resting;
                if (!s.open) horde.PoisonLeft[s.id] = 0f;   // it doesn't get in through the planks
                horde.Softness[s.id] = (s.open ? Config.joint : Config.hide) / share;
                horde.BlastShare[s.id] = Config.blasts;
            }
        }

        // What any length of him takes, he takes.
        void Gather(float dt)
        {
            float took = 0f;
            foreach (var s in Segments)
            {
                s.flash = Mathf.Max(0f, s.flash - dt * 6f);
                if (s.id < 0) continue;
                if (!horde.IsAlive(s.id) || horde.Generation[s.id] != s.generation)
                {
                    if (!Resting) took += Whole;   // more than a whole cart's worth, in one go
                    continue;
                }
                if (horde.HitFlash[s.id] > 0.9f) s.flash = 1f;
                float lost = Whole - horde.Health[s.id];
                horde.Health[s.id] = horde.SpawnHealth[s.id] = Whole;
                if (lost > 0f && !Resting) took += lost;
            }
            if (Following || took <= 0f || !Alive) return;
            horde.Health[id] -= took;
            if (horde.Health[id] <= 0f) horde.Kill(id, byPlayer: true);
        }

        // ---------- what people do ----------

        /// <summary>They can get at the brake from here.</summary>
        public bool CanPull(Vector3 feet) => Alive && Move is KingMove.Walking or KingMove.Waiting && Flat(Brake - feet) < Config.brakeReach;

        public void Pull()
        {
            if (!Alive || Move is not (KingMove.Walking or KingMove.Waiting)) return;
            if (Following) { Ask(Pulls); return; }
            Sounded?.Invoke(Config.pull, Brake + Vector3.up * 2f);
            Pulled?.Invoke();
            if (Flat(Brake - home) < Config.roam) Wake();
            else Begin(KingMove.Coming);
        }

        /// <summary>The lamp's lit. He'll stop at his court when he next gets there.</summary>
        public void Call() => Called = true;

        /// <summary>The mill's to go on its rounds, or to stop at the court.</summary>
        public void Send(bool walking)
        {
            if (!Tame || Following) return;
            Called = !walking;
            if (walking && Move == KingMove.Waiting) Begin(KingMove.Walking);
        }

        public override void Told(int slot, int what, int which, Vector3 way, string text)
        {
            if (what == Pulls) Pull();
        }

        void Wake()
        {
            Rouse();
            Pick();
            Begin(KingMove.Waking, Config.wakeSeconds);
            Woke?.Invoke();
        }

        // ---------- the fight ----------

        void Begin(KingMove move, float seconds = 0f)
        {
            Next(seconds);
            Move = move;
            Announce();
        }

        void Announce()
        {
            var set = Move switch
            {
                KingMove.Waking => Config.roar,
                KingMove.Marching => Config.march,
                KingMove.Winded or KingMove.Dizzy => Config.groan,
                KingMove.Winding => Config.windup,
                KingMove.Spinning or KingMove.Reversing => Config.spin,
                KingMove.Whistling => Config.whistle,
                KingMove.Toppling => Config.crash,
                KingMove.Fleeing => Config.squeal,
                _ => null,
            };
            if (set != null) Sounded?.Invoke(set, Position + Vector3.up * High);
            Began?.Invoke(Move);
        }

        protected override void Caught(int was, bool anew)
        {
            if (Changed && !wasChanged) Turned?.Invoke();
            wasChanged = Changed;
            Fallen = Tame && Move >= KingMove.Toppling;
            if (Fallen)
            {
                // Somebody who's only just come has never seen him up: here he's down on his knees at his court.
                (Move, Called, laid) = (KingMove.Waiting, true, false);
                gone = Stop();
                LayTrail();
                return;
            }
            if (Move is KingMove.Toppling or KingMove.Dead) { Drop(); Put(); }
            if (!anew) return;
            var before = (KingMove)was;
            if (laid && !Wall) Relay();
            laid = Wall;
            Announce();
            if (Move == KingMove.Toppling) { if (before != KingMove.Toppling) Toppled?.Invoke(); }
            else if (Move == KingMove.Dead) { if (before != KingMove.Dead) Died?.Invoke(); }
            else if (Move == KingMove.Waking) { if (before != KingMove.Waking) Woke?.Invoke(); }
            else if (Move == KingMove.Coming) { if (before != KingMove.Coming) Pulled?.Invoke(); }
            else if (Resting && before is not (KingMove.Walking or KingMove.Waiting or KingMove.Coming))
            {
                LayTrail();
                if (before < KingMove.Toppling) GaveUp?.Invoke();
            }
        }

        protected override float Step(float dt)
        {
            Warnings.Clear();
            if (Move == KingMove.Dead) return 0f;
            if (Tame)
            {
                Pass(dt);
                // Down on its knees, but for when it's on its way somewhere.
                sank = Mathf.MoveTowards(sank, Move == KingMove.Walking ? 0f : 1f, dt * 0.7f);
                if (Fallen && trail.Count > 0) Position = trail[0];
                if (Move != KingMove.Walking) { Stand(dt); return 0f; }
                Rounds(dt, Config.pace);
                Warnings.Clear();
                if (!Following && Called && AtStop()) Begin(KingMove.Waiting);
                return 0f;
            }
            Gather(dt);
            if (!Alive && Move != KingMove.Toppling)
            {
                if (Following) return 0f;
                if (Move == KingMove.Fleeing) return End();
                Begin(KingMove.Toppling, Config.topples);
                foreach (var s in Segments) s.open = false;
                Put();
                Toppled?.Invoke();
                return 0f;
            }

            bool anyone = Seek(out var prey);
            Pass(dt);
            bool low = Wall && Move != KingMove.Winding || Move == KingMove.Winded || Move == KingMove.Winding && T > 0.4f;
            sank = Mathf.MoveTowards(sank, low ? 1f : 0f, dt * 1.6f);
            float hurt = 0f;

            if (!Resting && Move < KingMove.Toppling && Deserted(dt, Config.forgetSeconds))
            {
                Settle();
                GaveUp?.Invoke();
                return 0f;
            }
            if (!Changed && !Following && !Resting && Move < KingMove.Toppling && Health01 <= Config.changesAt)
            {
                (Changed, wasChanged, spinIn) = (true, true, 0f);
                Turned?.Invoke();
            }

            switch (Move)
            {
                case KingMove.Walking:
                case KingMove.Coming:
                    hurt += Rounds(dt, Move == KingMove.Coming ? Config.comes : Config.pace);
                    if (Following || Move == KingMove.Walking && !Called || !AtStop()) break;
                    // Stopped by hand he's cross about it, and he starts as soon as there's anybody to start on.
                    Begin(KingMove.Waiting);
                    break;
                case KingMove.Waiting:
                    Stand(dt);
                    break;
                case KingMove.Waking:
                    Stand(dt);
                    if (T >= 1f) Circle();
                    break;
                case KingMove.Circling:
                    hurt += Circling(dt, prey);
                    break;
                case KingMove.Marching:
                    hurt += March(dt, prey);
                    break;
                case KingMove.Winded:
                    Stand(dt);
                    if (T >= 1f) { Shut(); Circle(); }
                    break;
                case KingMove.Centring:
                    hurt += Steer(dt, home, Config.circles * 1.3f, 1.5f);
                    if (Following || Flat(Position - home) > 1.6f && MoveTime < 7f) break;
                    spinAt = Mathf.Atan2(-Facing.x, -Facing.z) * Mathf.Rad2Deg;
                    spinWay = rng.NextDouble() < 0.5 ? -1f : 1f;
                    GapAfter = 1 + rng.Next(2);
                    Begin(KingMove.Winding, Config.spinWindup);
                    break;
                case KingMove.Winding:
                    Lie(1f - Mathf.Exp(-5f * dt));
                    Stand(dt);
                    WarnWall(T);
                    if (T >= 1f) Begin(KingMove.Spinning, Config.spinSeconds);
                    break;
                case KingMove.Spinning:
                case KingMove.Reversing:
                    hurt += Spin(dt);
                    // Whoever's stood out where it can't reach gets the sacks instead.
                    if (Flat(prey.position - home) > WallEnd && (sackIn -= dt) <= 0f)
                    {
                        sackIn = Config.sackEvery * 0.4f;
                        Toss(prey.position);
                    }
                    if (T < 1f) break;
                    if (Move == KingMove.Spinning) Begin(KingMove.Whistling, Config.whistles);
                    else { OpenUp(Config.joints + 1); Begin(KingMove.Dizzy, Config.dizzy); }
                    break;
                case KingMove.Whistling:
                    Lie(1f);
                    Stand(dt);
                    WarnWall(T);
                    if (T >= 1f) { spinWay = -spinWay; Begin(KingMove.Reversing, Config.reverses); }
                    break;
                case KingMove.Dizzy:
                    Stand(dt);
                    if (T >= 1f) { Shut(); Relay(); Circle(); }
                    break;
                case KingMove.Toppling:
                    if (T < 1f || Following) break;
                    // Out of the hatch, whoever it was.
                    Position = Ground(Segments[0].at + Vector3.Cross(Vector3.up, Segments[0].facing) * 2.5f);
                    boltIn = 0f;
                    Begin(KingMove.Fleeing, Config.driverSeconds);
                    Restore();
                    break;
                case KingMove.Fleeing:
                    Bolt(dt, prey, anyone);
                    if (T < 1f || Following) break;
                    Escaped = true;
                    Drop();
                    return End();
            }
            laid = Wall;
            Put();
            return hurt;
        }

        float End()
        {
            Begin(KingMove.Dead);
            Died?.Invoke();
            return 0f;
        }

        // He's got to where he stops, give or take a stride.
        bool AtStop()
        {
            float over = Mathf.Repeat(gone - Stop(), Lap);
            return over < 3f;
        }

        float Rounds(float dt, float pace)
        {
            float step = Mathf.Min(2.5f, pace * dt);
            gone = Mathf.Repeat(gone + step, Lap);
            Vector3 was = Position;
            Position = Round(gone);
            Vector3 way = Position - was;
            way.y = 0f;
            if (way.sqrMagnitude > 1e-7f) Facing = Vector3.RotateTowards(Facing, way.normalized, 3f * dt, 0f).normalized;
            Advance(step);
            return Walk(dt, pace);
        }

        // Towards somewhere, no sharper than he can turn.
        float Steer(float dt, Vector3 goal, float pace, float quick)
        {
            Vector3 to = goal - Position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) Facing = Vector3.RotateTowards(Facing, to.normalized, Config.turnSpeed * quick * Mathf.Deg2Rad * dt, 0f).normalized;
            Position = Ground(Position + Facing * (pace * dt));
            Advance(pace * dt);
            return Walk(dt, pace);
        }

        void Circle()
        {
            restIn = Changed ? Config.pause.y : Config.pause.x;
            Begin(KingMove.Circling);
        }

        float Circling(float dt, in PlayerTarget prey)
        {
            Vector3 off = Position - home;
            float a = Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg + side * 38f;
            float hurt = Steer(dt, home + Quaternion.Euler(0f, a, 0f) * Vector3.forward * Config.circleRing, Config.circles * (Changed ? 1.2f : 1f), 1f);
            (restIn, sackIn, spinIn) = (restIn - dt, sackIn - dt, spinIn - dt);
            if (sackIn <= 0f)
            {
                sackIn = Config.sackEvery * (Changed ? 0.8f : 1f);
                Toss(prey.position);
            }
            if (restIn > 0f || Following) return hurt;
            Pick();
            if (Changed && spinIn <= 0f)
            {
                spinIn = Config.spinEvery;
                Begin(KingMove.Centring);
                return hurt;
            }
            // Right over them and out the other side, wherever they've gone to stand.
            float far = Flat((horde.Someone(this.prey, Me, MeAlive, out var after) ? after : prey).position - Position);
            (ran, runUp) = (0f, Mathf.Clamp(far + 8f, Config.marchMetres, Mathf.Max(Config.marchMetres, Config.chases * 2f)));
            Begin(KingMove.Marching);
            return hurt;
        }

        void Toss(Vector3 at)
        {
            Vector3 from = Segments[Mathf.Min(1, Segments.Count - 1)].at + Vector3.up * (High + 6f);
            Sounded?.Invoke(Config.toss, from);
            for (int i = 0; i < Config.sacks; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = i == 0 ? 0f : Config.sackSpread * (0.4f + 0.6f * (float)rng.NextDouble());
                shots.Lob(from, Ground(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r), Config.sackSeconds + 0.12f * i, Config.sackDamage, 0.45f, Config.sackBurst, Config.sackColor);
            }
        }

        // Straight over them. He only corrects himself on the way in.
        float March(float dt, in PlayerTarget prey)
        {
            Vector3 to = prey.position - Position;
            to.y = 0f;
            float pace = Config.marchPace * (Changed ? 1.12f : 1f);
            float most = Mathf.Max(Config.marchMetres, runUp);
            bool lining = ran < most * 0.3f && to.magnitude > 5f;
            if (lining) marchWay = to.normalized;
            float hurt = Steer(dt, Position + marchWay * 10f, pace, lining ? 1.7f : 0.4f);
            ran += pace * dt;
            Vector3 off = Position - home;
            off.y = 0f;
            float edge = Mathf.Clamp(Flat(prey.position - home) + 5f, Config.roam, Mathf.Max(Config.roam, Config.chases));
            bool outside = off.magnitude > edge && Vector3.Dot(off, Facing) > 0f && ran > 6f;
            if (Following || ran < most && !outside) return hurt;
            side = Vector3.Cross(off, Facing).y >= 0f ? 1f : -1f;
            OpenUp(Config.joints);
            Begin(KingMove.Winded, Config.winded * (Changed ? 0.85f : 1f));
            return hurt;
        }

        // Some of his joints let go, and never two together.
        void OpenUp(int many)
        {
            Shut();
            int start = rng.Next(Segments.Count);
            for (int i = 0; i < Segments.Count && many > 0; i += 2, many--) Segments[(start + i) % Segments.Count].open = true;
        }

        void Shut() { foreach (var s in Segments) s.open = false; }

        // ---------- the wall ----------

        float GapAt => Config.gap * (GapAfter + 1.5f);
        float WallEnd => Config.gap * Segments.Count + 1f;

        void WarnWall(float t)
        {
            const float from = 1.5f;
            Vector3 straight = Quaternion.Euler(0f, spinAt, 0f) * Vector3.forward;
            Warnings.Add(new GroundWarning { at = home + straight * from, along = straight, radius = Config.wallThick, length = GapAt - Config.gapHalf - from, t = t });
            Warnings.Add(new GroundWarning { at = home + straight * (GapAt + Config.gapHalf), along = straight, radius = Config.wallThick, length = WallEnd - GapAt - Config.gapHalf, t = t });
        }

        float Spin(float dt)
        {
            float ease = Mathf.Clamp01(MoveTime / 0.7f), was = spinAt;
            spinAt = Mathf.Repeat(spinAt + spinWay * Config.spinSpeed * (Move == KingMove.Reversing ? 1.15f : 1f) * ease * dt, 360f);
            Lie(1f);
            walked += Config.spinSpeed * ease * dt * 0.12f;
            foreach (var f in Feet)
            {
                // They patter along with it.
                float p = Mathf.Repeat(walked + f.segment * 0.36f + (f.side > 0f ? 0.5f : 0f), 1f);
                (f.down, f.step) = (true, 1f);
                f.at = f.to = Under(f, 0f) + Vector3.up * (p < 0.5f ? 0.7f * Mathf.Sin(p * 2f * Mathf.PI) : 0f);
            }
            wallIn -= dt;
            if (!MeAlive || wallIn > 0f) return 0f;
            Vector3 off = Me.position - home;
            float high = off.y;
            off.y = 0f;
            float r = off.magnitude;
            if (r < 1.2f || r > WallEnd || Mathf.Abs(r - GapAt) < Config.gapHalf || high > Config.sags + 1.5f) return 0f;
            float at = Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg, wide = Mathf.Atan2(Config.wallThick + Me.radius, r) * Mathf.Rad2Deg;
            // Anywhere it's been since the last step counts.
            float past = Mathf.DeltaAngle(was, at), now = Mathf.DeltaAngle(spinAt, at);
            if (Mathf.Abs(now) > wide && !(Mathf.Sign(past) != Mathf.Sign(now) && Mathf.Abs(past) < 40f)) return 0f;
            wallIn = 0.9f;
            Vector3 straight = Quaternion.Euler(0f, spinAt, 0f) * Vector3.forward;
            return horde.HurtPlayer(id, Me.position - Vector3.Cross(Vector3.up, straight) * spinWay, Config.wallDamage, blast: true);
        }

        // ---------- whoever was driving ----------

        void Bolt(float dt, in PlayerTarget prey, bool anyone)
        {
            if ((boltIn -= dt) <= 0f)
            {
                boltIn = 0.5f + 0.7f * (float)rng.NextDouble();
                Vector3 away = Position - prey.position, middle = home - Position;
                away.y = middle.y = 0f;
                float edge = Mathf.Clamp01(middle.magnitude / Config.roam);
                bolt = (away.normalized * (anyone ? 1f : 0f) + middle.normalized * (edge * edge * 1.6f) + Quaternion.Euler(0f, 360f * (float)rng.NextDouble(), 0f) * Vector3.forward * 0.8f).normalized;
            }
            Facing = Vector3.RotateTowards(Facing, bolt, 9f * dt, 0f).normalized;
            Vector3 next = Position + Facing * (Config.driverPace * dt);
            if (horde.Ground != null) next = horde.Ground.Move(Position, next);
            Position = Ground(next);
        }
    }
}
