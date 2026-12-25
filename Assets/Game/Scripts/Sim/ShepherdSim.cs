using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum ShepherdMove { Asleep, Waking, Herding, Found, Burrowing, Climbing, Swaying, Fallen, Dead }

    /// <summary>
    /// The Hollow Shepherd, with no GameObjects. She's in one of the mounds round her glade with a root to each of three
    /// puppets, and a beat goes down the roots from wherever she is. Follow it back, hit the mound, and she's out on the
    /// grass. The puppets throw back as many seeds as they've heard shots. From half her health she takes to a vine too.
    /// The horns round the glade lend her thorns, poison and a mound that isn't her, whichever are open.
    /// </summary>
    public sealed class ShepherdSim : Fight
    {
        public const int Thorns = 1, Poison = 2, Decoys = 4;

        public enum Mood { Limp, Walking, Rearing, Struck, Down }

        public sealed class Puppet
        {
            [Body] public int id = -1;
            [Own] public int generation;
            public Mood mood;
            public Vector3 at, facing = Vector3.forward;
            public float time;
            /// <summary>What it's about to throw. 0: it's going to hit them with its arms.</summary>
            public int seeds;
            /// <summary>It's been seen to fall, here.</summary>
            [Own] public bool shownDown;
            public float T(ShepherdConfig c) => mood == Mood.Rearing ? Mathf.Clamp01(time / c.rears) : 0f;
        }

        /// <summary>Poison on its way down.</summary>
        public sealed class Blob
        {
            public Vector3 from, at;
            public float time;
        }

        public sealed class Thorn
        {
            public Vector3 at;
            public float time;
            /// <summary>It's come up.</summary>
            public bool up;
        }

        public sealed class Pool
        {
            public Vector3 at;
            public float left;
        }

        readonly HostileShots shots;
        readonly Strikes strikes;
        [Own] readonly List<float> heard = new();   // how long ago each shot was
        [Own] float stungIn;
        [Own] bool wasWild;
        [Own] int hadDecoy = -1;
        [Own] Vector3 lobbedAt;   // the last one thrown on this machine
        float turnIn, ringIn, thornIn, poisonIn, tetherLeft, fallsAt, had;
        int next;
        [Own] public readonly List<Vector3> Mounds = new();
        const float Lobs = 1.2f;   // seconds poison's in the air

        public ShepherdConfig Config { get; }
        public ShepherdMove Move { get; private set; } = ShepherdMove.Asleep;
        protected override int Doing => (int)Move;
        protected override bool Resting => Move == ShepherdMove.Asleep;
        public readonly List<Puppet> Puppets = new();
        public readonly List<Thorn> Thornbushes = new();
        public readonly List<Pool> Pools = new();
        public readonly List<Blob> Coming = new();
        /// <summary>The mound she's in, or over.</summary>
        public int Where { get; private set; }
        /// <summary>The one she isn't in that beats as if she were. -1: none.</summary>
        public int Decoy { get; private set; } = -1;
        public bool Wild { get; private set; }
        /// <summary>What the horns are lending her.</summary>
        public int Gifts { get; private set; }
        /// <summary>How high up her vine she is, metres.</summary>
        public float Up { get; private set; }
        public bool Open => Move is ShepherdMove.Found or ShepherdMove.Fallen;
        /// <summary>How far a beat's got along the roots, 0 to 1. Below 0: there isn't one.</summary>
        public float Beat
        {
            get
            {
                if (Move != ShepherdMove.Herding) return -1f;
                float into = Mathf.Repeat(MoveTime, Config.beats);
                return into < Config.beatTakes ? into / Config.beatTakes : -1f;
            }
        }

        public override FoeBar? Bar => new FoeBar
        {
            name = Config.displayName, health01 = Health01, notchAt = Config.wildAt, passed = Wild, color = new Color(0.45f, 0.85f, 0.5f),
            open = Open, hint = "She's out! Shoot her!",
        };

        public event Action Woke, Died, GaveUp, Wilded;
        public event Action<ShepherdMove> Began;
        public event Action<Puppet> Slammed, Threw, Fell;
        public event Action<Vector3> Sprouted, DecoyBurst;
        public event Action<SoundSet, Vector3> Sounded;

        public ShepherdSim(ShepherdConfig config, HordeSim hordeSim, HostileShots hostile, Strikes playerStrikes, int familyIndex, int seed = 19)
            : base(hordeSim, familyIndex, config.radius, config.radius / Mathf.Max(0.05f, config.family.radius), config.health, config.leaveRange, new Vector3(config.glade.x, 0f, config.glade.y), seed)
        {
            Config = config;
            shots = hostile;
            strikes = playerStrikes;
            for (int i = 0; i < config.mounds; i++) Mounds.Add(Spot(i * 360f / config.mounds + 20f, config.moundRing));
            for (int i = 0; i < config.puppets; i++) Puppets.Add(new Puppet());
            Settle();
        }

        Vector3 Spot(float degrees, float ring)
        {
            Vector3 p = home + Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * ring;
            if (horde.Ground != null && !horde.Ground.Walkable(p) && horde.Ground.TryNearestWalkable(p, 8, out var near)) p = near;
            return Ground(p);
        }

        /// <summary>Which horns are open. Not while she's fighting.</summary>
        public void Lend(int gifts) { if (!Fighting && !Following) Gifts = gifts; }

        /// <summary>Somebody's fired, somewhere she could hear it.</summary>
        public void Hear(Vector3 at) { if (Fighting && Flat(at - home) < Config.leaveRange && heard.Count < 60) heard.Add(0f); }

        void Settle()
        {
            Restore();
            (Wild, wasWild, Up, Decoy, Where) = (false, false, 0f, -1, 0);
            (turnIn, ringIn, thornIn, poisonIn, next) = (2f, 0f, Config.thornsEvery * 0.6f, Config.poisonEvery * 0.8f, 0);
            Thornbushes.Clear();
            Pools.Clear();
            Coming.Clear();
            heard.Clear();
            (hadDecoy, lobbedAt) = (-1, Vector3.zero);
            // Stood round like scarecrows, looking in.
            for (int i = 0; i < Puppets.Count; i++)
            {
                var p = Puppets[i];
                p.at = Spot(i * 360f / Puppets.Count + 60f, 6.5f);
                p.facing = (home - p.at).normalized;
                (p.mood, p.time, p.seeds, p.shownDown) = (Mood.Limp, 0f, 0, false);
                if (Lives(p)) horde.Health[p.id] = horde.SpawnHealth[p.id];
            }
            Position = Mounds[Where];
            Begin(ShepherdMove.Asleep);
            Put();
        }

        void Begin(ShepherdMove move, float seconds = 0f)
        {
            Next(seconds);
            Move = move;
            Announce();
        }

        void Announce()
        {
            var set = Move switch
            {
                ShepherdMove.Waking => Config.roar,
                ShepherdMove.Found => Config.pulled,
                ShepherdMove.Burrowing or ShepherdMove.Climbing => Config.burrow,
                ShepherdMove.Fallen => Config.fall,
                ShepherdMove.Dead => Config.crumble,
                _ => null,
            };
            if (set != null) Sounded?.Invoke(set, Position + Vector3.up);
            Began?.Invoke(Move);
        }

        protected override void Caught(int was, bool anew)
        {
            if (Wild && !wasWild) Wilded?.Invoke();
            wasWild = Wild;
            foreach (var p in Puppets)
            {
                bool down = p.mood == Mood.Down;
                if (down && !p.shownDown) Crumble(p);
                p.shownDown = down;
            }
            // Somebody's hit the mound that wasn't her. Each machine has its own seeds, for its own player.
            if (hadDecoy >= 0 && Decoy < 0 && Move == ShepherdMove.Herding && (Gifts & Decoys) != 0) Spill(Mounds[hadDecoy]);
            hadDecoy = Decoy;
            if (Move == ShepherdMove.Dead)
            {
                Drop();
                Clear();
                Put();
            }
            if (!anew) return;
            Announce();
            var before = (ShepherdMove)was;
            if (Move == ShepherdMove.Dead) { if (before != ShepherdMove.Dead) Died?.Invoke(); }
            else if (Move == ShepherdMove.Asleep) { if (before != ShepherdMove.Asleep) GaveUp?.Invoke(); }
            else if (before == ShepherdMove.Asleep) Woke?.Invoke();
        }

        public override void Told(int slot, int what, int which, Vector3 way, string text)
        {
            if (what == Decoys && Decoy >= 0) Burst();
        }

        // Nothing of hers goes on once she's dead.
        void Clear()
        {
            Thornbushes.Clear();
            Pools.Clear();
            Coming.Clear();
        }

        void Put()
        {
            float share = Mathf.Max(0.05f, Config.family.damageTakenMultiplier);
            if (Alive)
            {
                horde.Place(id, Position + Vector3.up * Up, Facing);
                horde.Awake[id] = Move != ShepherdMove.Asleep;
                horde.Softness[id] = (Open ? Config.found : Move is ShepherdMove.Swaying or ShepherdMove.Climbing ? Config.swaying : Move == ShepherdMove.Burrowing ? 0f : Config.hidden) / share;
                horde.BlastShare[id] = Config.blasts;
            }
            foreach (var p in Puppets)
            {
                bool lives = Lives(p), wants = Move != ShepherdMove.Dead && p.mood != Mood.Down;
                if (!wants)
                {
                    if (lives) horde.Release(p.id);
                    p.id = -1;
                    continue;
                }
                if (!lives)
                {
                    p.id = horde.SpawnDriven(Family, p.at, Config.puppetRadius / Mathf.Max(0.05f, Config.family.radius), Config.puppetHealth);
                    if (p.id < 0) continue;
                    p.generation = horde.Generation[p.id];
                }
                horde.Place(p.id, p.at + Vector3.up * 0.7f, p.facing);
                horde.Awake[p.id] = Move != ShepherdMove.Asleep;
                horde.Softness[p.id] = Config.puppetSoft / share;
                horde.BlastShare[p.id] = 1f;
            }
        }

        bool Lives(Puppet p) => p.id >= 0 && horde.IsAlive(p.id) && horde.Generation[p.id] == p.generation;

        protected override float Step(float dt)
        {
            Warnings.Clear();
            if (Move == ShepherdMove.Dead) return 0f;
            if (!Alive)
            {
                if (Following) return 0f;
                Begin(ShepherdMove.Dead);
                Clear();
                Put();
                Died?.Invoke();
                return 0f;
            }
            for (int i = heard.Count - 1; i >= 0; i--) if ((heard[i] += dt) > Config.remembers) heard.RemoveAt(i);

            bool anyone = Seek(out var prey);
            Pass(dt);
            bool poked = Mend(dt);
            if (Move == ShepherdMove.Asleep)
            {
                if (anyone && !Following && !horde.Peaceful && (Hurt || poked || InTheGlade(Config.wakeRange)))
                {
                    Rouse();
                    Pick();
                    Where = rng.Next(Mounds.Count);
                    Begin(ShepherdMove.Waking, Config.wakeSeconds);
                    Woke?.Invoke();
                }
                Put();
                return 0f;
            }
            if (Deserted(dt, Config.forgetSeconds)) { Settle(); GaveUp?.Invoke(); return 0f; }

            float now = Alive ? horde.Health[id] : 0f, lost = Mathf.Max(0f, had - now);
            had = now;
            float hurt = Bushes(dt, prey) + Slime(dt, prey);
            Vector3 to = prey.position - Position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) Facing = Vector3.RotateTowards(Facing, to.normalized, 5f * dt, 0f).normalized;

            switch (Move)
            {
                case ShepherdMove.Waking:
                    if (T < 1f) break;
                    Hide();
                    break;
                case ShepherdMove.Herding:
                    Position = Mounds[Where];
                    hurt += Herd(dt, prey);
                    int hums = Mathf.FloorToInt(MoveTime / Config.humsEvery);
                    if (hums != Mathf.FloorToInt((MoveTime - dt) / Config.humsEvery)) Sounded?.Invoke(Config.hum, Mounds[Where] + Vector3.up);
                    if (Decoy >= 0 && strikes.Touched(Mounds[Decoy] + Vector3.up * 0.7f, 1.3f, out _)) { if (Following) Ask(Decoys); else Burst(); }
                    if (Following) break;
                    tetherLeft -= lost;
                    if (tetherLeft <= 0f) { Limp(); Begin(ShepherdMove.Found, Config.foundSeconds); }
                    break;
                case ShepherdMove.Found:
                case ShepherdMove.Fallen:
                    Up = Mathf.MoveTowards(Up, 0f, dt * 16f);
                    if (T < 1f || Following) break;
                    if (!Wild && Health01 <= Config.wildAt)
                    {
                        (Wild, wasWild) = (true, true);
                        Wilded?.Invoke();
                    }
                    // Wild, she's as likely to go up as down.
                    if (Wild && Move == ShepherdMove.Found) { Where = Elsewhere(); Begin(ShepherdMove.Climbing, Config.climbs); }
                    else Begin(ShepherdMove.Burrowing, Config.burrowSeconds);
                    break;
                case ShepherdMove.Burrowing:
                    if (T < 1f) break;
                    Where = Elsewhere();
                    Hide();
                    break;
                case ShepherdMove.Climbing:
                    Position = Vector3.Lerp(Position, Mounds[Where], 1f - Mathf.Exp(-6f * dt));
                    Up = Config.vineHigh * Mathf.SmoothStep(0f, 1f, T);
                    if (T < 1f) break;
                    Position = Mounds[Where];
                    fallsAt = horde.Health[id] - Config.fallsFor * horde.SpawnHealth[id];
                    ringIn = 0.8f;
                    Raise();
                    Begin(ShepherdMove.Swaying, Config.swaysFor);
                    break;
                case ShepherdMove.Swaying:
                    Up = Config.vineHigh;
                    hurt += Herd(dt, prey);
                    if ((ringIn -= dt) <= 0f)
                    {
                        ringIn = Config.ringEvery;
                        Ring(prey);
                    }
                    if (Following) break;
                    if (horde.Health[id] <= fallsAt) { Limp(); Begin(ShepherdMove.Fallen, Config.fallenSeconds); }
                    else if (T >= 1f) { Limp(); Begin(ShepherdMove.Burrowing, Config.burrowSeconds); }
                    break;
            }
            if (Move == ShepherdMove.Burrowing) Up = Mathf.MoveTowards(Up, 0f, dt * 9f);
            had = Alive ? horde.Health[id] : 0f;
            Put();
            return hurt;
        }

        // Anybody near the glade, wherever in it her mound is.
        bool InTheGlade(float within)
        {
            if (MeAlive && Flat(Me.position - home) <= within) return true;
            foreach (var q in horde.Quarries) if (Flat(q.target.position - home) <= within) return true;
            return false;
        }

        int Elsewhere()
        {
            int to = rng.Next(Mounds.Count - 1);
            return to >= Where ? to + 1 : to;
        }

        void Hide()
        {
            Position = Mounds[Where];
            Up = 0f;
            Decoy = -1;
            if ((Gifts & Decoys) != 0) { int other = rng.Next(Mounds.Count - 1); Decoy = other >= Where ? other + 1 : other; }
            tetherLeft = Config.tether * horde.Tougher;
            Raise();
            Begin(ShepherdMove.Herding);
        }

        void Limp() { foreach (var p in Puppets) if (p.mood != Mood.Down) (p.mood, p.time) = (Mood.Limp, 0f); }
        void Raise() { foreach (var p in Puppets) if (p.mood == Mood.Limp) (p.mood, p.time) = (Mood.Walking, 0f); }

        // ---------- the puppets ----------

        // The ones that have been cut down, whatever she's doing, and the ones that have had long enough to grow back. True if anybody's had a go at one.
        bool Mend(float dt)
        {
            bool poked = false;
            foreach (var p in Puppets)
            {
                if (p.mood == Mood.Down)
                {
                    p.time += dt;
                    if (p.time < Config.puppetBack || Following) continue;
                    p.at = Spot(360f * (float)rng.NextDouble(), 7f);
                    (p.mood, p.time, p.shownDown) = (Move is ShepherdMove.Herding or ShepherdMove.Swaying ? Mood.Walking : Mood.Limp, 0f, false);
                    continue;
                }
                if (Following || p.id < 0) continue;
                bool lives = Lives(p);
                poked |= !lives || horde.Health[p.id] < horde.SpawnHealth[p.id] - 0.01f;
                if (lives) continue;
                (p.mood, p.time, p.id, p.shownDown) = (Mood.Down, 0f, -1, true);
                Crumble(p);
            }
            return poked;
        }

        void Crumble(Puppet p)
        {
            Sounded?.Invoke(Config.crumble, p.at + Vector3.up);
            Fell?.Invoke(p);
        }

        float Herd(float dt, in PlayerTarget prey)
        {
            float hurt = 0f;
            turnIn -= dt;
            for (int i = 0; i < Puppets.Count; i++)
            {
                var p = Puppets[i];
                if (p.mood == Mood.Down) continue;
                p.time += dt;
                Vector3 to = prey.position - p.at;
                to.y = 0f;
                float far = to.magnitude;
                Vector3 way = far > 0.05f ? to / far : p.facing;
                switch (p.mood)
                {
                    case Mood.Walking:
                    {
                        // Round them, each on its own side, and only the one whose turn it is comes right up.
                        bool mine = next % Puppets.Count == i;
                        Vector3 side = Quaternion.Euler(0f, i * 360f / Puppets.Count + MoveTime * 9f, 0f) * Vector3.forward;
                        Vector3 goal = mine ? prey.position - way * 2.6f : prey.position + side * 7.5f, go = goal - p.at;
                        go.y = 0f;
                        if (go.magnitude > 0.4f)
                        {
                            Vector3 step = p.at + go.normalized * (Config.puppetPace * (Wild ? 1.25f : 1f) * dt), off = step - home;
                            off.y = 0f;
                            if (off.magnitude > Config.roam) step = home + off.normalized * Config.roam;
                            p.at = Ground(horde.Ground != null ? horde.Ground.Move(p.at, step) : step);
                        }
                        p.facing = Vector3.RotateTowards(p.facing, way, 6f * dt, 0f).normalized;
                        if (Following || !mine || turnIn > 0f) break;
                        turnIn = Wild ? Config.turns.y : Config.turns.x;
                        next++;
                        Pick();
                        // Something loud's worth throwing things at, however near it is.
                        p.seeds = far < Config.slamReach && heard.Count < Config.shotsForASeed * 2 ? 0 : Mathf.Min(Config.mostSeeds, 1 + heard.Count / Config.shotsForASeed);
                        (p.mood, p.time) = (Mood.Rearing, 0f);
                        Sounded?.Invoke(Config.rear, p.at + Vector3.up * 2f);
                        break;
                    }
                    case Mood.Rearing:
                    {
                        if (p.T(Config) < 0.75f) p.facing = Vector3.RotateTowards(p.facing, way, 7f * dt, 0f).normalized;
                        Vector3 at = Ground(p.at + p.facing * 2.2f);
                        if (p.seeds == 0) Warnings.Add(new GroundWarning { at = at, radius = Config.slamRadius, t = p.T(Config) });
                        if (p.time < Config.rears) break;
                        if (p.seeds == 0)
                        {
                            hurt += horde.SlamAt(at, Config.slamRadius, Config.slamDamage, Me);
                            Sounded?.Invoke(Config.slam, at);
                            Slammed?.Invoke(p);
                        }
                        else Throw(p);
                        (p.mood, p.time) = (Mood.Struck, 0f);
                        break;
                    }
                    case Mood.Struck:
                        if (p.time > 0.7f) (p.mood, p.time) = (Mood.Walking, 0f);
                        break;
                }
            }
            return hurt;
        }

        void Throw(Puppet p)
        {
            Vector3 from = p.at + Vector3.up * 1.7f + p.facing * 0.7f;
            for (int k = 0; k < p.seeds; k++)
            {
                Vector3 way = Quaternion.Euler(0f, (k - (p.seeds - 1) * 0.5f) * Config.seedFan, 0f) * p.facing;
                // They come down a little, to chest height by the time they're there.
                shots.Fire(from, (way + Vector3.down * 0.06f).normalized * Config.seedSpeed, Config.seedDamage, Config.seedSize, Config.seedColor, 0f, 2.6f);
            }
            Sounded?.Invoke(Config.throws, from);
            Threw?.Invoke(p);
        }

        void Ring(in PlayerTarget prey)
        {
            Vector3 from = Position + Vector3.up * (Up + 0.4f);
            Vector3 chest = prey.position + Vector3.up;
            float turn = (float)rng.NextDouble() * 360f, down = Mathf.Clamp((from.y - chest.y) / Mathf.Max(4f, Flat(chest - from)), 0.15f, 1.2f);
            for (int i = 0; i < Config.ringSeeds; i++)
            {
                Vector3 way = Quaternion.Euler(0f, turn + i * 360f / Config.ringSeeds, 0f) * Vector3.forward + Vector3.down * down;
                shots.Fire(from, way.normalized * Config.seedSpeed, Config.seedDamage, Config.seedSize, Config.seedColor, 0f, 3.2f);
            }
            // One of them's meant.
            shots.Fire(from, (chest - from).normalized * (Config.seedSpeed * 1.2f), Config.seedDamage, Config.seedSize, Config.seedColor, 0f, 3.2f);
            Sounded?.Invoke(Config.throws, from);
        }

        // ---------- what the horns lend ----------

        // The mound that wasn't her: it goes off in their faces.
        void Burst()
        {
            if (Decoy < 0) return;
            Vector3 at = Mounds[Decoy];
            Decoy = -1;
            Spill(at);
        }

        void Spill(Vector3 at)
        {
            for (int i = 0; i < 10; i++)
                shots.Fire(at + Vector3.up * 0.9f, Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * Config.seedSpeed, Config.seedDamage, Config.seedSize, Config.seedColor, 0f, 2.2f);
            DecoyBurst?.Invoke(at);
        }

        // The host's own say, while she's at it.
        bool Lent(int gift) => (Gifts & gift) != 0 && !Following && (Move == ShepherdMove.Herding || Move == ShepherdMove.Swaying);

        float Bushes(float dt, in PlayerTarget prey)
        {
            float hurt = 0f;
            if (Lent(Thorns) && (thornIn -= dt) <= 0f)
            {
                thornIn = Config.thornsEvery * (Wild ? 0.75f : 1f);
                for (int i = 0; i < Config.thorns; i++)
                {
                    float a = 360f * (float)rng.NextDouble();
                    Vector3 at = prey.position + (i == 0 ? Vector3.zero : Quaternion.Euler(0f, a, 0f) * Vector3.forward * (3f + 2f * (float)rng.NextDouble()));
                    Thornbushes.Add(new Thorn { at = Ground(at), time = -0.25f * i });
                }
            }
            for (int i = Thornbushes.Count - 1; i >= 0; i--)
            {
                var b = Thornbushes[i];
                b.time += dt;
                if (!b.up)
                {
                    if (b.time > 0f) Warnings.Add(new GroundWarning { at = b.at, radius = Config.thornRadius, t = Mathf.Clamp01(b.time / Config.thornWarns) });
                    if (b.time < Config.thornWarns) continue;
                    b.up = true;
                    Sounded?.Invoke(Config.thornSound, b.at);
                    Sprouted?.Invoke(b.at);
                    if (MeAlive && Flat(Me.position - b.at) < Config.thornRadius + Me.radius && Me.position.y < b.at.y + 1.6f) hurt += horde.HurtPlayer(id, b.at, Config.thornDamage, blast: true);
                }
                else if (b.time > Config.thornWarns + 1.4f) Thornbushes.RemoveAt(i);
            }
            return hurt;
        }

        float Slime(float dt, in PlayerTarget prey)
        {
            if (Lent(Poison) && (poisonIn -= dt) <= 0f)
            {
                poisonIn = Config.poisonEvery * (Wild ? 0.75f : 1f);
                Vector3 at = Ground(prey.position);
                // Out of one of the puppets, so it's seen coming.
                Vector3 from = Position + Vector3.up * (Up + 1f);
                foreach (var p in Puppets) if (p.mood != Mood.Down) { from = p.at + Vector3.up * 2f; break; }
                Coming.Add(new Blob { from = from, at = at });
            }
            for (int i = Coming.Count - 1; i >= 0; i--)
            {
                var blob = Coming[i];
                // Everybody throws their own, since it's only their own player it can land on. One heard of late has less far to go.
                if (blob.time < Lobs * 0.5f && (blob.at - lobbedAt).sqrMagnitude > 0.01f)
                {
                    lobbedAt = blob.at;
                    shots.Lob(blob.from, blob.at, Lobs - blob.time, Config.poisonDamage, 0.4f, Config.poisonBurst, Config.poisonColor);
                }
                if ((blob.time += dt) < Lobs) continue;
                Coming.RemoveAt(i);
                Pools.Add(new Pool { at = blob.at, left = Config.poisonLasts });
            }
            float hurt = 0f;
            stungIn -= dt;
            for (int i = Pools.Count - 1; i >= 0; i--)
            {
                var pool = Pools[i];
                if ((pool.left -= dt) <= 0f) { Pools.RemoveAt(i); continue; }
                if (!MeAlive || stungIn > 0f || Flat(Me.position - pool.at) > Config.poisonBurst || Mathf.Abs(Me.position.y - pool.at.y) > 1.2f) continue;
                stungIn = Config.poisonEach;
                hurt += horde.HurtPlayer(-1, pool.at, Config.poisonStings, blast: false);
            }
            return hurt;
        }
    }
}
