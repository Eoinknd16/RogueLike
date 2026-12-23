using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum ThiefMove { Waiting, Swallowing, Under, Rising, Up, Aiming, Lunging, Stuck, Throwing, Diving, Lining, Ploughing, Dazed, Dead }

    /// <summary>
    /// The Pack Thief's fight, with no GameObjects. He waits under his bait until somebody reaches for it. He can't be
    /// hurt under the sand, but shooting the lump he makes brings him up dizzy. Up, he throws things out of his pack
    /// and lunges to snatch a part off Pip: caught, you're without it until he's hurt enough to cough it up; missed, his
    /// drill sticks in the ground. Past half his health the pack splits, and he ploughs through on the surface as well.
    /// </summary>
    public sealed class PackThiefSim
    {
        readonly HordeSim horde;
        readonly HostileShots shots;
        readonly Strikes strikes;
        readonly System.Random rng;
        readonly int family;
        readonly Vector3 home;
        int id = -1, generation;
        float length, restIn, snatchIn, ploughIn, underFor, awayFor, gapIn, bumpIn, poked, sincePoke, healthWhenStolen;
        int turnsLeft, risesLeft, ploughsLeft, left;
        bool struck, running, wentFar;
        Vector3 lastSeen, theirWay;

        public PackThiefConfig Config { get; }
        public ThiefMove Move { get; private set; } = ThiefMove.Waiting;
        public float MoveTime { get; private set; }
        public float T => length > 0f ? Mathf.Clamp01(MoveTime / length) : 1f;
        /// <summary>The hole he's in, or the lump over him.</summary>
        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        /// <summary>Which way he's ploughing, flat.</summary>
        public Vector3 Way { get; private set; } = Vector3.forward;
        public float Radius => Config.family.radius * Config.scale;
        public bool Alive => id >= 0 && horde.IsAlive(id) && horde.Generation[id] == generation;
        public float Health01 => Alive ? Mathf.Clamp01(horde.Health[id] / Config.health) : 0f;
        public bool Fighting => Alive && Move != ThiefMove.Waiting;
        public bool Split { get; private set; }
        /// <summary>Under the sand, where nothing reaches him.</summary>
        public bool Buried => Move is ThiefMove.Waiting or ThiefMove.Swallowing or ThiefMove.Under or ThiefMove.Rising or ThiefMove.Lining;
        /// <summary>The pack's there to be hit.</summary>
        public bool Open => Move is ThiefMove.Stuck or ThiefMove.Dazed;
        /// <summary>What he's taken, by name. Null: nothing.</summary>
        public string Loot { get; private set; }
        public float HitFlash => Alive ? horde.HitFlash[id] : 0f;
        public readonly List<GroundWarning> Warnings = new();

        /// <summary>Takes something off the player and gives its name, or null if there's nothing to take.</summary>
        public Func<string> Take;
        /// <summary>True while the player's in the middle of a dodge: a lunge goes right past them.</summary>
        public Func<bool> Slipped;
        public event Action Woke, Died, GaveUp, PackSplit;
        /// <summary>He's got something. Then: he's let go of it.</summary>
        public event Action<string> Stole, Coughed;
        /// <summary>He came up through the ground, here.</summary>
        public event Action<Vector3> Erupted;
        public event Action<ThiefMove> Began;
        public event Action<SoundSet, Vector3> Sounded;

        public PackThiefSim(PackThiefConfig config, HordeSim hordeSim, HostileShots hostile, Strikes struckBy, int familyIndex, Vector3 middle, int seed = 5)
        {
            Config = config;
            horde = hordeSim;
            shots = hostile;
            strikes = struckBy;
            family = familyIndex;
            rng = new System.Random(seed);
            home = Ground(middle);
            Settle();
        }

        /// <summary>Where the bait lies.</summary>
        public Vector3 Bait => home;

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
            LetGo();
            Position = home;
            Split = false;
            snatchIn = 0f;
            Begin(ThiefMove.Waiting);
            Put();
        }

        void Begin(ThiefMove move, float seconds = 0f)
        {
            Move = move;
            MoveTime = 0f;
            length = seconds;
            struck = false;
            Began?.Invoke(move);
        }

        void Put()
        {
            if (!Alive) return;
            // Lying along the ground, the middle of him is out ahead of his hole.
            Vector3 at = Position + (Move is ThiefMove.Lunging or ThiefMove.Stuck ? Facing * (Config.snatchReach * 0.42f) : Vector3.zero);
            horde.Place(id, Ground(at), Facing);
            horde.Awake[id] = Move != ThiefMove.Waiting;
            horde.Burrow[id] = Buried ? 1f : 0f;
            horde.Softness[id] = (Open ? Config.pack : Config.hide) / Mathf.Max(0.05f, Config.family.damageTakenMultiplier);
            horde.BlastShare[id] = Config.blasts;
        }

        /// <summary>Somebody reached for the pack.</summary>
        public void Reach()
        {
            if (Move != ThiefMove.Waiting || !Alive || horde.Peaceful) return;
            Sounded?.Invoke(Config.rumble, home);
            Begin(ThiefMove.Swallowing, Config.swallowWindup);
            Woke?.Invoke();
        }

        /// <summary>One step. Returns the damage he did to the player, which is also in the horde's list of hits.</summary>
        public float Tick(float dt, in PlayerTarget player, bool playerAlive)
        {
            Warnings.Clear();
            if (Move == ThiefMove.Dead) return 0f;
            if (!Alive) { LetGo(); Begin(ThiefMove.Dead); Died?.Invoke(); return 0f; }
            MoveTime += dt;
            if (Move == ThiefMove.Waiting) { Put(); return 0f; }

            Vector3 off = player.position - home;
            off.y = 0f;
            awayFor = !playerAlive || off.magnitude > Config.leaveRange ? awayFor + dt : 0f;
            if (awayFor > Config.forgetSeconds) { awayFor = 0f; Settle(); GaveUp?.Invoke(); return 0f; }

            Vector3 to = player.position - Position;
            to.y = 0f;
            float dist = to.magnitude, hurt = 0f;
            Vector3 toward = dist > 0.01f ? to / dist : Facing;
            Vector3 went = (player.position - lastSeen) / Mathf.Max(1e-4f, dt);
            went.y = 0f;
            lastSeen = player.position;
            theirWay = Vector3.Lerp(theirWay, Vector3.ClampMagnitude(went, 9f), 1f - Mathf.Exp(-4f * dt));
            restIn -= dt; snatchIn -= dt; ploughIn -= dt; bumpIn -= dt; sincePoke += dt;

            if (Loot != null && horde.Health[id] < healthWhenStolen - Config.coughAt * Config.health) LetGo();
            if (!Split && Health01 <= Config.splitsAt && !Buried)
            {
                Split = true;
                ploughIn = 0f;
                Sounded?.Invoke(Config.split, Position);
                PackSplit?.Invoke();
            }

            switch (Move)
            {
                case ThiefMove.Swallowing:
                    Warnings.Add(new GroundWarning { at = home, radius = Config.riseRadius, t = T });
                    if (T < 1f) break;
                    turnsLeft = Config.turns;
                    hurt += Erupt(home, Config.swallowDamage, player);
                    Sounded?.Invoke(Config.laugh, Position);
                    GetUp(1.1f);
                    break;
                case ThiefMove.Under:
                    Tunnel(player, dt);
                    if (Poked(dt)) break;
                    Emerge(player, dist);
                    break;
                case ThiefMove.Rising:
                    if (!running && T < Config.riseFollows) Position = Under(Vector3.MoveTowards(Position, Within(player.position), Config.tunnelSpeed * 1.5f * dt));
                    Warnings.Add(new GroundWarning { at = Position, radius = Config.riseRadius, t = T });
                    if (T < 0.5f && Poked(dt)) break;
                    if (T < 1f) break;
                    Facing = toward;
                    hurt += Erupt(Position, Config.riseDamage, player);
                    running = false;
                    if (--risesLeft > 0) { Begin(ThiefMove.Diving, Config.diveSeconds); break; }
                    turnsLeft = Config.turns;
                    GetUp(Split ? Config.pause.y : Config.pause.x);
                    break;
                case ThiefMove.Up:
                    Turn(toward, dt, 1f);
                    if (restIn <= 0f) Choose(toward, dist);
                    break;
                case ThiefMove.Aiming:
                    // Goes for where they'll be, so walking on isn't enough.
                    if (T < Config.snatchFollows) Turn(Toward(player.position + theirWay * Config.snatchLeads), dt, 1.6f);
                    Warnings.Add(new GroundWarning { at = Position, along = Facing, radius = Config.snatchWidth * 0.5f, length = Config.snatchReach, t = T });
                    if (T < 1f) break;
                    Sounded?.Invoke(Config.lunge, Position);
                    Begin(ThiefMove.Lunging, 0.16f);
                    break;
                case ThiefMove.Lunging:
                    if (!struck && playerAlive && (Slipped == null || !Slipped()) && InStrip(player, Facing, Config.snatchReach, Config.snatchWidth))
                    {
                        struck = true;
                        float bite = horde.HurtPlayer(id, Position, Config.snatchDamage, blast: true);
                        hurt += bite;
                        if (bite > 0f) Snatch();
                    }
                    if (T < 1f) break;
                    if (struck) { Dive(); break; }
                    Sounded?.Invoke(Config.stuck, Position + Facing * Config.snatchReach);
                    Begin(ThiefMove.Stuck, Config.stuckSeconds);
                    break;
                case ThiefMove.Throwing:
                    Turn(toward, dt, 0.8f);
                    if (MoveTime < Config.throwWindup || (gapIn -= dt) > 0f) break;
                    if (left <= 0) { TurnDone(); break; }
                    left--;
                    gapIn = Config.throwGap;
                    Throw(player);
                    break;
                case ThiefMove.Diving:
                    if (T < 1f) break;
                    if (risesLeft > 0) { Begin(ThiefMove.Rising, Config.riseWindup * 0.8f); Sounded?.Invoke(Config.rumble, Position); }
                    else GoUnder();
                    break;
                case ThiefMove.Lining:
                    if (T < 0.6f) Way = Toward(player.position + theirWay * 0.35f);
                    Facing = Way;
                    Warnings.Add(new GroundWarning { at = Position, along = Way, radius = Config.ploughWidth * 0.5f, length = Run(Way), t = T });
                    if (T < 1f) break;
                    Sounded?.Invoke(Config.plough, Position);
                    Begin(ThiefMove.Ploughing, Run(Way) / Config.ploughSpeed);
                    break;
                case ThiefMove.Ploughing:
                    Position = Under(Position + Way * (Config.ploughSpeed * dt));
                    if (!struck && playerAlive && InStrip(player, Way, Radius * 1.3f, Config.ploughWidth) && to.y > -1f && player.position.y < Position.y + 1.6f)
                    {
                        struck = true;
                        hurt += horde.HurtPlayer(id, player.position - Way, Config.ploughDamage, blast: true);
                    }
                    if (T < 1f) break;
                    if (--ploughsLeft > 0) { Line(player.position); break; }
                    Daze(Config.dazedSeconds);
                    break;
                case ThiefMove.Stuck:
                case ThiefMove.Dazed:
                    if (T >= 1f) Dive();
                    break;
            }

            if (playerAlive && bumpIn <= 0f && Move is ThiefMove.Up or ThiefMove.Throwing && dist < Radius * 0.6f + player.radius)
            {
                bumpIn = 1f;
                hurt += horde.HurtPlayer(id, Position, Config.snatchDamage * 0.6f, blast: true);
            }
            Put();
            return hurt;
        }

        // ---------- under the sand ----------

        void GoUnder()
        {
            wentFar = false;
            underFor = Mathf.Lerp(Config.underSeconds.x, Config.underSeconds.y, (float)rng.NextDouble()) * (Split ? 0.8f : 1f);
            Begin(ThiefMove.Under);
            Sounded?.Invoke(Config.rumble, Position);
        }

        void Dive()
        {
            risesLeft = 0;
            Begin(ThiefMove.Diving, Config.diveSeconds);
        }

        bool Ploughs => Split && ploughIn <= 0f && Loot == null;

        // After the player, or off to the far side with what he's taken, or far enough back for a run-up.
        void Tunnel(in PlayerTarget player, float dt)
        {
            Vector3 away = Position - player.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.1f ? away.normalized : Facing;
            Vector3 goal = Loot != null ? home + (home - player.position).normalized * (Config.roam * 0.75f)
                : Ploughs ? player.position + away * 12f
                : player.position;
            goal = Within(goal);
            Vector3 to = goal - Position;
            to.y = 0f;
            float speed = Config.tunnelSpeed * (Loot != null || Ploughs ? 1.5f : 1f);
            if (to.magnitude < 1.2f) wentFar = true;
            else Facing = Vector3.RotateTowards(Facing, to.normalized, 6f * dt, 0f);
            Position = Under(Vector3.MoveTowards(Position, goal, speed * dt));
        }

        void Emerge(in PlayerTarget player, float dist)
        {
            if (MoveTime < underFor || !wentFar && MoveTime < underFor + 2.2f) return;
            if (Ploughs)
            {
                ploughIn = Config.ploughEvery;
                ploughsLeft = Config.ploughs;
                Line(player.position);
                return;
            }
            // With something to run off with, he comes up where he is.
            running = Loot != null;
            risesLeft = Split && !running ? Config.rises : 1;
            Begin(ThiefMove.Rising, Config.riseWindup);
            Sounded?.Invoke(Config.windup, Position);
        }

        void Line(Vector3 player)
        {
            Way = Toward(player);
            Begin(ThiefMove.Lining, Config.ploughWindup);
            Sounded?.Invoke(Config.windup, Position);
        }

        Vector3 Toward(Vector3 at)
        {
            at -= Position;
            at.y = 0f;
            return at.sqrMagnitude > 0.05f ? at.normalized : Facing;
        }

        // Shots into the lump. Each counts for about as long as its gun takes, so every gun needs the same time.
        bool Poked(float dt)
        {
            poked = Mathf.Max(0f, poked - dt * 0.25f);
            if (strikes == null || !strikes.Touched(Position + Vector3.up * 0.35f, Config.pokeRadius, out _)) return false;
            poked += Mathf.Min(0.55f, sincePoke);
            sincePoke = 0f;
            if (poked < Config.pokeSeconds) return false;
            poked = 0f;
            Erupted?.Invoke(Position);
            Sounded?.Invoke(Config.erupt, Position);
            Daze(Config.pokedSeconds);
            return true;
        }

        void Daze(float seconds)
        {
            LetGo();
            Position = Within(Position);
            Begin(ThiefMove.Dazed, seconds);
        }

        float Erupt(Vector3 at, float damage, in PlayerTarget player)
        {
            Position = Within(at);
            Sounded?.Invoke(Config.erupt, Position);
            Erupted?.Invoke(Position);
            return horde.SlamAt(Position, Config.riseRadius, damage, player);
        }

        // Somewhere he can stand up, inside his ground.
        Vector3 Within(Vector3 p)
        {
            Vector3 off = p - home;
            off.y = 0f;
            if (off.magnitude > Config.roam) p = home + off.normalized * Config.roam;
            if (horde.Ground != null && !horde.Ground.Walkable(p) && horde.Ground.TryNearestWalkable(p, 12, out var near)) p = near;
            return Ground(p);
        }

        // He goes under anything, so only the edge of his ground stops him.
        Vector3 Under(Vector3 p)
        {
            Vector3 off = p - home;
            off.y = 0f;
            if (off.magnitude > Config.roam + 8f) p = home + off.normalized * (Config.roam + 8f);
            return horde.Ground != null && !horde.Ground.Walkable(p) ? new Vector3(p.x, Position.y, p.z) : Ground(p);
        }

        float Run(Vector3 way)
        {
            for (float d = 4f; d < Config.ploughLength; d += 1f)
            {
                Vector3 off = Position + way * d - home;
                off.y = 0f;
                if (off.magnitude > Config.roam + 6f) return d;
            }
            return Config.ploughLength;
        }

        // ---------- up ----------

        void GetUp(float rest)
        {
            restIn = rest;
            Begin(ThiefMove.Up);
        }

        void TurnDone()
        {
            if (--turnsLeft <= 0) { Dive(); return; }
            GetUp(Split ? Config.pause.y : Config.pause.x);
        }

        void Choose(Vector3 toward, float dist)
        {
            if (Loot == null && snatchIn <= 0f && dist < Config.snatchReach * 1.05f && Vector3.Angle(Facing, toward) < 40f)
            {
                snatchIn = 3.5f;
                Sounded?.Invoke(Config.windup, Position);
                Begin(ThiefMove.Aiming, Config.snatchWindup * (Split ? 0.85f : 1f));
                return;
            }
            if (dist < 3.5f && Loot != null) { Dive(); return; }   // not hanging about with it
            left = Config.throws + (Split ? 3 : 0);
            gapIn = 0f;
            Sounded?.Invoke(Config.throwing, Position);
            Begin(ThiefMove.Throwing);
        }

        void Turn(Vector3 toward, float dt, float quick) =>
            Facing = Vector3.RotateTowards(Facing, toward, Config.turnSpeed * quick * Mathf.Deg2Rad * dt, 0f).normalized;

        bool InStrip(in PlayerTarget player, Vector3 way, float reach, float wide)
        {
            Vector3 to = player.position - Position;
            float along = Vector3.Dot(to, way), aside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, way)));
            return along > -player.radius && along < reach + player.radius && aside < wide * 0.5f + player.radius && Mathf.Abs(to.y) < 2.6f;
        }

        void Throw(in PlayerTarget player)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Config.throwStray * Mathf.Sqrt((float)rng.NextDouble());
            // One in three goes right where they are, one where they're running to, and one near enough.
            Vector3 at = Ground(player.position + (left % 3 == 0 ? Vector3.zero : left % 3 == 1 ? theirWay * 1.1f : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r));
            Vector3 from = Position + Vector3.up * (Config.family.model.scale * Config.drawScale * 1.15f) - Facing * 0.6f;
            int junk = Config.junk.Count > 0 ? 1 + rng.Next(Config.junk.Count) : 0;
            shots.Lob(from, at, 1.1f + 0.25f * (float)rng.NextDouble(), Config.throwDamage, 0.4f, Config.throwBurst, Config.shot, junk);
            Sounded?.Invoke(Config.throwing, from);
        }

        // ---------- stealing ----------

        void Snatch()
        {
            string got = Take?.Invoke();
            if (got == null) return;
            Loot = got;
            healthWhenStolen = horde.Health[id];
            Sounded?.Invoke(Config.steal, Position);
            Stole?.Invoke(got);
        }

        void LetGo()
        {
            if (Loot == null) return;
            string had = Loot;
            Loot = null;
            snatchIn = 7f;
            Sounded?.Invoke(Config.cough, Position);
            Coughed?.Invoke(had);
        }
    }
}
