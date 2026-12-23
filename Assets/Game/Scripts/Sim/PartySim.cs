using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using Roguelike.Net;
using UnityEngine;

namespace Roguelike
{
    public enum PartyGame : byte { HotPip, OrganGrinder, LastCamp }

    /// <summary>Lobby: everybody's messing about until the host starts it, and nothing counts.</summary>
    public enum PartyPhase : byte { Lobby, Ready, Playing, Rest, Over }

    /// <summary>Things that happen, for everybody to see and hear.</summary>
    public enum PartyWord : byte { Grabbed, Loose, Grew, Killed, Fell, Gained, Ripped, Monster, MonsterFell, Night, Dawn, LastBit, Won, Back, Hot }

    public struct PartyNews
    {
        public PartyWord word;
        /// <summary>Whose doing, whose misfortune (-1: nobody's), and which: a part, a gun (from GunsFrom up) or a night.</summary>
        public int who, other, what;
        public const int GunsFrom = 200;
    }

    /// <summary>Something to choose between nights: a gun, or a part at a rank.</summary>
    public struct PartyCard
    {
        public bool gun;
        public int which, rank;
    }

    /// <summary>One player in a party game, robots included.</summary>
    public sealed class PartySeat
    {
        public int slot;
        public bool alive = true;
        /// <summary>Goes up every time they're put somewhere: here, facing this way.</summary>
        public int life;
        public Vector3 at;
        public float yaw;
        /// <summary>Seconds until they're back.</summary>
        public float backIn;
        /// <summary>Hot Pip: seconds they've had him.</summary>
        public float held;
        /// <summary>Organ Grinder: seconds they have left to live to win, or below 0.</summary>
        public float monster = -1f;
        public int kills, deaths, rips, fed, wins;
        /// <summary>Organ Grinder: creatures killed towards the next part.</summary>
        public int toward;
        /// <summary>What they're made of now, and a number that goes up when it changes.</summary>
        public BuildRecord build = new();
        public int worn;
        public bool dealt;
        public readonly PartyCard[] cards = new PartyCard[3];
        public int chose = -1;
        internal float ripAgain;

        public int Parts => build.fitted.Count;
    }

    /// <summary>
    /// The rules of the party games. Plain C#. The host's is the real one: it's ticked, and asked for things. Everybody
    /// else's is read off the host's, and only counts its clocks down between one reading and the next.
    /// </summary>
    public sealed class PartySim
    {
        readonly PartyConfig cfg;
        readonly CampaignConfig parts;
        readonly GroundMap ground;
        readonly Vector3 middle;
        readonly System.Random rng;
        readonly List<PartySeat> seats = new();
        readonly List<int> pick = new();
        uint nth, heard;

        public PartyGame Game { get; private set; }
        public PartyPhase Phase { get; private set; }
        /// <summary>Seconds left of the match, the count-down, or the peace.</summary>
        public float Left { get; private set; }
        /// <summary>How long this match has been going.</summary>
        public float Gone { get; private set; }
        public int Night { get; private set; }
        /// <summary>Last Camp: how many are still to be killed tonight. The herd says.</summary>
        public int ToKill { get; set; }
        /// <summary>The slot of whoever won, or -1.</summary>
        public int Winner { get; private set; } = -1;
        public IReadOnlyList<PartySeat> Seats => seats;
        /// <summary>Something's changed that the others should hear of now.</summary>
        public bool Changed { get; set; }
        public event Action<PartyNews> Told;

        // Pip.
        /// <summary>Whoever has him, or -1.</summary>
        public int Holder { get; private set; } = -1;
        /// <summary>Seconds until he's in the gun and it works.</summary>
        public float Jam { get; private set; }
        /// <summary>Loose: seconds until anybody can catch him.</summary>
        public float PipSafe { get; private set; }
        /// <summary>Loose: he's worn out and sitting there.</summary>
        public bool PipPuffed => hop >= 1f && rest > cfg.pipHopRest * 2f;
        /// <summary>How hot he is: from 1 up he burns whoever has him.</summary>
        public float Heat { get; private set; }
        /// <summary>Health a second it costs to go on holding him.</summary>
        public float Burns => Holder >= 0 && Heat >= 1f ? cfg.pipBurns + cfg.pipBurnsMore * (Heat - 1f) * cfg.pipHotAfter : 0f;
        /// <summary>Whoever had him last can't have him back for so many seconds.</summary>
        public int LastHad { get; private set; } = -1;
        public float AgainIn { get; private set; }
        /// <summary>What he's grown so far. He keeps it, whoever has him.</summary>
        public BuildRecord PipBuild { get; private set; } = new();
        public int PipEaten { get; private set; }
        public int PipNeeds { get; private set; }
        int pipGrew;
        Vector3 pipFrom, pipTo;
        float hop = 1f, hopFor = 1f, hopHigh, rest;
        int puff;

        /// <summary>Creatures and players can hurt each other now.</summary>
        public bool Live => Phase is PartyPhase.Lobby or PartyPhase.Playing or PartyPhase.Rest;
        /// <summary>Players can hurt each other now.</summary>
        public bool Fighting => Game != PartyGame.LastCamp && Phase is PartyPhase.Lobby or PartyPhase.Playing;
        /// <summary>Friends can get each other up.</summary>
        public bool Helping => Game == PartyGame.LastCamp && Phase is PartyPhase.Playing or PartyPhase.Rest;
        public bool LastBit => Game == PartyGame.HotPip && Phase == PartyPhase.Playing && Left <= cfg.lastSeconds;

        public PartySim(PartyConfig config, CampaignConfig campaign, GroundMap map, Vector3 centre, PartyGame game, int seed = 1)
        {
            (cfg, parts, ground, middle, Game) = (config, campaign, map, centre, game);
            rng = new System.Random(seed);
            Clear();
        }

        public PartySeat Seat(int slot) => seats.Find(s => s.slot == slot);
        float Next() => (float)rng.NextDouble();
        void Tell(PartyWord word, int who = -1, int other = -1, int what = -1)
        {
            Changed = true;
            Told?.Invoke(new PartyNews { word = word, who = who, other = other, what = what });
        }

        /// <summary>This one has a gun that works.</summary>
        public bool Armed(int slot) => Game != PartyGame.HotPip || Holder == slot && Jam <= 0f;

        /// <summary>What they're made of: Pip's, if they have him.</summary>
        public BuildRecord BuildOf(PartySeat s) => Game == PartyGame.HotPip ? PipBuild : s.build;

        // ---------- who's here ----------

        public void Come(int slot)
        {
            if (Seat(slot) != null) return;
            var s = new PartySeat { slot = slot };
            seats.Add(s);
            seats.Sort((a, b) => a.slot.CompareTo(b.slot));
            Put(s);
            Changed = true;
        }

        public void Go(int slot)
        {
            var s = Seat(slot);
            if (s == null) return;
            Lost(slot);
            seats.Remove(s);
            Changed = true;
            if (Game == PartyGame.LastCamp && Phase == PartyPhase.Playing) AnybodyLeft();
        }

        // ---------- starting and ending ----------

        /// <summary>Another game, or the same one from the lobby again.</summary>
        public void Choose(PartyGame game)
        {
            Game = game;
            Phase = PartyPhase.Lobby;
            Clear();
            foreach (var s in seats) Put(s);
            Changed = true;
        }

        public void Begin()
        {
            if (Phase is PartyPhase.Ready or PartyPhase.Playing or PartyPhase.Rest) return;
            Phase = PartyPhase.Ready;
            Clear();
            Left = cfg.readySeconds;
            for (int i = 0; i < seats.Count; i++) Put(seats[i], i * 360f / seats.Count + 45f);
            Changed = true;
        }

        void Clear()
        {
            (Gone, Night, ToKill, Winner, Left) = (0f, 0, 0, -1, 0f);
            (Holder, Jam, PipSafe) = (-1, 0f, 0f);
            (Heat, LastHad, AgainIn) = (0f, -1, 0f);
            PipBuild = new BuildRecord();
            (PipEaten, pipGrew, PipNeeds) = (0, 0, cfg.pipGrowsOn);
            (pipFrom, pipTo, hop, hopFor, rest, puff) = (Ground(middle), Ground(middle), 1f, 1f, 0.4f, 0);
            foreach (var s in seats)
            {
                (s.held, s.monster, s.kills, s.deaths, s.rips, s.fed, s.toward) = (0f, -1f, 0, 0, 0, 0, 0);
                (s.dealt, s.chose) = (false, -1);
                s.build = new BuildRecord();
                s.worn++;
            }
        }

        void Win(int slot)
        {
            Phase = PartyPhase.Over;
            Winner = slot;
            Left = 0f;
            if (Seat(slot) is { } s) s.wins++;
            // Everybody's up for the end of it.
            foreach (var other in seats) if (!other.alive) Put(other);
            Tell(PartyWord.Won, slot, -1, Night);
        }

        // ---------- every frame, on the host ----------

        /// <param name="whereIs">Where a player is now. Null: not known.</param>
        public void Tick(float dt, Func<int, Vector3?> whereIs)
        {
            foreach (var s in seats)
            {
                s.ripAgain = Mathf.Max(0f, s.ripAgain - dt);
                if (s.alive || Game == PartyGame.LastCamp && Phase != PartyPhase.Lobby) continue;
                if ((s.backIn -= dt) <= 0f) { Put(s, null, whereIs); Tell(PartyWord.Back, s.slot); }
            }
            if (Phase == PartyPhase.Playing) Gone += dt;
            switch (Phase)
            {
                case PartyPhase.Ready:
                    if ((Left -= dt) > 0f) return;
                    Phase = PartyPhase.Playing;
                    Left = Game == PartyGame.HotPip ? cfg.pipMatch : Game == PartyGame.OrganGrinder ? cfg.organMatch : 0f;
                    Changed = true;
                    if (Game == PartyGame.LastCamp) NextNight();
                    return;
                case PartyPhase.Over: return;
            }
            switch (Game)
            {
                case PartyGame.HotPip: TickPip(dt, whereIs); break;
                case PartyGame.OrganGrinder: TickOrgans(dt); break;
                default: TickCamp(dt); break;
            }
        }

        /// <summary>Everybody else's: the clocks, between hearing from the host.</summary>
        public void Coast(float dt)
        {
            if (Left > 0f) Left = Mathf.Max(0f, Left - dt);
            if (Phase == PartyPhase.Playing) Gone += dt;
            Jam = Mathf.Max(0f, Jam - dt);
            PipSafe = Mathf.Max(0f, PipSafe - dt);
            Warm(dt);
            if (hop < 1f) hop = Mathf.Min(1f, hop + dt / Mathf.Max(0.05f, hopFor));
            else rest = Mathf.Max(0f, rest - dt);
            foreach (var s in seats)
            {
                if (!s.alive) s.backIn = Mathf.Max(0f, s.backIn - dt);
                if (s.monster > 0f && s.alive) s.monster = Mathf.Max(0.01f, s.monster - dt);
                if (Game == PartyGame.HotPip && Phase == PartyPhase.Playing && Holder == s.slot && Jam <= 0f) s.held += dt * (LastBit ? cfg.lastTimes : 1f);
            }
        }

        // ---------- putting people places ----------

        Vector3 Ground(Vector3 p)
        {
            if (ground == null) { p.y = middle.y; return p; }
            if (!ground.Walkable(p) && ground.TryNearestWalkable(p, 8, out var near)) p = near;
            p.y = ground.Height(p);
            return p;
        }

        // At this angle round the middle, or as far from everybody as there is.
        void Put(PartySeat s, float? angle = null, Func<int, Vector3?> whereIs = null)
        {
            const int places = 10;
            float best = -1f, chosen = angle ?? Next() * 360f;
            if (angle == null)
            {
                float turn = Next() * 360f / places;
                for (int i = 0; i < places; i++)
                {
                    float a = turn + i * 360f / places, nearest = 1e6f;
                    Vector3 at = Round(a);
                    foreach (var o in seats)
                        if (o != s && o.alive) nearest = Mathf.Min(nearest, Flat((whereIs?.Invoke(o.slot) ?? o.at) - at).magnitude);
                    // Fighting on the same side, they'd rather be near.
                    if (Game == PartyGame.LastCamp) nearest = -nearest;
                    if (i > 0 && nearest <= best) continue;
                    (best, chosen) = (nearest, a);
                }
            }
            s.at = Round(chosen);
            Vector3 to = Flat(middle - s.at);
            s.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            s.alive = true;
            s.backIn = 0f;
            s.life++;
            Changed = true;
        }

        Vector3 Round(float angle) => Ground(middle + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (Game == PartyGame.LastCamp ? cfg.startAt * 0.35f : cfg.startAt));
        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // ---------- dying ----------

        /// <summary>Somebody's dead, and whose doing they say it was (-1: a creature's, or their own).</summary>
        /// <param name="at">Where they are.</param>
        /// <param name="life">Which of their lives it was, or -1. If they've been put back since, it's old news.</param>
        public void Fell(int slot, int by, Vector3 at, int life = -1)
        {
            var s = Seat(slot);
            if (s == null || !s.alive || life >= 0 && life != (s.life & 0xffff)) return;
            // They went just as the sun came up.
            if (Game == PartyGame.LastCamp && Phase == PartyPhase.Rest) { Put(s); return; }
            var killer = by == slot ? null : Seat(by);
            s.alive = false;
            s.at = at;
            s.backIn = Game == PartyGame.HotPip ? cfg.pipBack : Game == PartyGame.OrganGrinder ? cfg.organBack : cfg.pipBack;
            bool counts = Phase == PartyPhase.Playing;
            if (counts) s.deaths++;
            if (counts && killer != null) killer.kills++;
            Tell(killer != null ? PartyWord.Killed : PartyWord.Fell, killer != null ? killer.slot : slot, killer != null ? slot : -1);
            if (Holder == slot) Loosen(at);
            if (s.monster >= 0f)
            {
                s.monster = -1f;
                Tell(PartyWord.MonsterFell, killer?.slot ?? -1, slot);
                // It costs them one whatever happens, or they'd only have to try again.
                if ((killer == null || !Take(killer, s)) && s.Parts > 0) { s.build.fitted.RemoveAt(rng.Next(s.Parts)); s.worn++; }
            }
            if (Game == PartyGame.LastCamp && Phase == PartyPhase.Playing) AnybodyLeft();
        }

        // ---------- Hot Pip ----------

        /// <summary>Where Pip is while he's loose.</summary>
        public Vector3 PipAt => Vector3.Lerp(pipFrom, pipTo, hop) + Vector3.up * (Mathf.Sin(Mathf.Clamp01(hop) * Mathf.PI) * hopHigh);
        /// <summary>Which way he's going, and how far through a hop he is, 0 to 1.</summary>
        public Vector3 PipGoing => Flat(pipTo - pipFrom);
        public float PipHop => hop;

        void Warm(float dt)
        {
            AgainIn = Mathf.Max(0f, AgainIn - dt);
            if (Game != PartyGame.HotPip) return;
            Heat = Holder >= 0 && Jam <= 0f ? Heat + dt / cfg.pipHotAfter : Holder >= 0 ? Heat : Mathf.Max(0f, Mathf.Min(1f, Heat) - dt / Mathf.Max(0.1f, cfg.pipCools));
        }

        /// <summary>They've had enough of him, and throw him away.</summary>
        public void Drop(int slot)
        {
            if (Game == PartyGame.HotPip && Holder == slot && Jam <= 0f) Loosen(Seat(slot)?.at ?? middle);
        }

        void TickPip(float dt, Func<int, Vector3?> whereIs)
        {
            Jam = Mathf.Max(0f, Jam - dt);
            PipSafe = Mathf.Max(0f, PipSafe - dt);
            bool cool = Heat < 1f;
            Warm(dt);
            if (cool && Heat >= 1f) Tell(PartyWord.Hot, Holder);
            if (Holder >= 0 && Seat(Holder) is { } him && whereIs?.Invoke(Holder) is { } now) him.at = now;   // he's thrown from here
            if (Holder >= 0)
            {
                if (Seat(Holder) is not { alive: true } s) { Loosen(Seat(Holder)?.at ?? middle); return; }
                if (Phase == PartyPhase.Playing && Jam <= 0f)
                {
                    s.held += dt * (LastBit ? cfg.lastTimes : 1f);
                    if (s.held >= cfg.holdToWin) { Win(s.slot); return; }
                }
            }
            else RunAbout(dt, whereIs);
            if (Phase != PartyPhase.Playing) return;
            bool was = LastBit;
            Left -= dt;
            if (LastBit && !was) Tell(PartyWord.LastBit);
            if (Left <= 0f) Win(seats.Exists(s => s.held > 0f) ? Best(s => s.held) : -1);
        }

        // Whoever's done best. Level, it's whoever's died least, then whoever's killed most. Still level, nobody has: -1.
        int Best(Func<PartySeat, float> by)
        {
            PartySeat best = null;
            bool level = false;
            foreach (var s in seats)
            {
                int c = best == null ? 1 : by(s).CompareTo(by(best));
                if (c == 0) c = best.deaths.CompareTo(s.deaths);
                if (c == 0) c = (s.kills, s.fed).CompareTo((best.kills, best.fed));
                if (c > 0) (best, level) = (s, false);
                else if (c == 0) level = true;
            }
            return best == null || level && seats.Count > 1 ? -1 : best.slot;
        }

        /// <summary>Host: they've gone, or gone quiet. They can't sit on him.</summary>
        public void Lost(int slot) { if (Holder == slot) Loosen(Seat(slot)?.at ?? middle); }

        /// <summary>Somebody's got hold of him, or says so. True if they have.</summary>
        public bool Grab(int slot, Vector3 at)
        {
            if (Game != PartyGame.HotPip || !Live || Holder >= 0 || PipSafe > 0f || slot == LastHad && AgainIn > 0f || Seat(slot) is not { alive: true }) return false;
            // Nobody's quite where they look.
            if (Flat(at - PipAt).magnitude > cfg.grabReach * 1.9f + 0.6f) return false;
            (Holder, Jam) = (slot, cfg.jamSeconds);
            Tell(PartyWord.Grabbed, slot);
            return true;
        }

        // Out of the gun, up in the air, and away.
        void Loosen(Vector3 at)
        {
            int had = Holder;
            (Holder, Jam, PipSafe) = (-1, 0f, cfg.tossSafe);
            (LastHad, AgainIn) = (had, cfg.tossSafe + cfg.grabAgain);
            pipFrom = at;
            pipTo = Somewhere(at, Quaternion.Euler(0f, Next() * 360f, 0f) * Vector3.forward, cfg.tossFar);
            (hop, hopFor, hopHigh, rest, puff) = (0f, cfg.tossSeconds, cfg.tossHigh, 0.15f, 0);
            Tell(PartyWord.Loose, had);
        }

        // About this far that way, or the nearest thing to it that's on the ground and in the arena.
        Vector3 Somewhere(Vector3 from, Vector3 way, float far)
        {
            for (int i = 0; i < 12; i++)
            {
                float off = (i + 1) / 2 * 32f * (i % 2 == 0 ? 1f : -1f);
                Vector3 to = from + Quaternion.Euler(0f, off, 0f) * way * far;
                if (Flat(to - middle).magnitude > cfg.radius - 2.5f) continue;
                if (ground != null && (!ground.Walkable(to) || !ground.Walkable(Vector3.Lerp(from, to, 0.5f)) || Mathf.Abs(ground.Height(to) - from.y) > 2.5f)) continue;
                return Ground(to);
            }
            return Ground(from + Vector3.ClampMagnitude(Flat(middle - from), far));
        }

        void RunAbout(float dt, Func<int, Vector3?> whereIs)
        {
            if (hop < 1f)
            {
                if ((hop += dt / Mathf.Max(0.05f, hopFor)) < 1f) return;
                hop = 1f;
                return;
            }
            if ((rest -= dt) > 0f) return;
            // Away from everybody near, the nearest most of all.
            Vector3 here = pipTo, away = Vector3.zero;
            bool scared = false;
            foreach (var s in seats)
            {
                if (!s.alive) continue;
                Vector3 off = Flat(here - (whereIs?.Invoke(s.slot) ?? s.at));
                float far = off.magnitude;
                if (far > cfg.pipScared) continue;
                scared = true;
                away += off / Mathf.Max(0.3f, far * far);
            }
            if (!scared)
            {
                // He wanders, a little at a time.
                puff = Mathf.Max(0, puff - 2);
                rest = 0.6f + 1.3f * Next();
                Hop(Quaternion.Euler(0f, Next() * 360f, 0f) * Vector3.forward, cfg.pipHop * 0.6f);
                return;
            }
            if (++puff > cfg.pipPuff) { (puff, rest) = (0, cfg.pipPuffed); Changed = true; return; }
            // Not into the wall.
            float out01 = Flat(here - middle).magnitude / cfg.radius;
            away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.forward;
            away += Flat(middle - here).normalized * (out01 * out01 * out01 * 1.7f);
            rest = cfg.pipHopRest;
            Hop(Quaternion.Euler(0f, (Next() - 0.5f) * 70f, 0f) * Flat(away).normalized, cfg.pipHop);
        }

        void Hop(Vector3 way, float far)
        {
            pipFrom = pipTo;
            pipTo = Somewhere(pipFrom, way, far);
            (hop, hopFor, hopHigh) = (0f, cfg.pipHopSeconds, cfg.pipHopHigh);
            Changed = true;
        }

        // ---------- eating ----------

        /// <summary>A creature's died. Whoever had a hand in it (a bit for each slot) is fed.</summary>
        public void Fed(int credit, int species)
        {
            if (Phase != PartyPhase.Playing) return;
            foreach (var s in seats)
            {
                if ((credit & 1 << s.slot) == 0) continue;
                s.fed++;
                if (Game == PartyGame.HotPip && s.slot == Holder && ++PipEaten >= PipNeeds) GrowPip(species);
                if (Game != PartyGame.OrganGrinder || ++s.toward < Needs(s)) continue;
                s.toward = 0;
                int part = PartFor(s.build, species, false);
                if (part >= 0) Give(s, part);
            }
            Changed = true;
        }

        /// <summary>Organ Grinder: creatures it takes to grow their next part.</summary>
        public int Needs(PartySeat s) => cfg.killsForPart + Mathf.FloorToInt(s.Parts * cfg.killsMore);

        void GrowPip(int species)
        {
            PipEaten = 0;
            pipGrew++;
            PipNeeds = cfg.pipGrowsOn + Mathf.FloorToInt(pipGrew * cfg.pipGrowsMore);
            int part = cfg.pipGunEvery > 0 && pipGrew % cfg.pipGunEvery == 0 ? -1 : PartFor(PipBuild, species, true);
            foreach (var s in seats) s.worn++;
            if (part >= 0)
            {
                Fit(PipBuild, part);
                Tell(PartyWord.Grew, Holder, -1, part);
            }
            else if (NewGun(PipBuild) is >= 0 and var gun) Tell(PartyWord.Grew, Holder, -1, PartyNews.GunsFrom + gun);
        }

        /// <summary>A part for somebody made of this: off that species if it can be, and somewhere there's nothing yet. -1: there's nothing left.</summary>
        int PartFor(BuildRecord b, int species, bool onlyPips)
        {
            pick.Clear();
            int best = 0;
            for (int i = 0; i < parts.grafts.Count; i++)
            {
                var g = parts.grafts[i];
                if (g == null || onlyPips && g.mutation == null) continue;
                int score = Worth(b, i, species);
                if (score < best || score == 0) continue;
                if (score > best) { best = score; pick.Clear(); }
                pick.Add(i);
            }
            return pick.Count > 0 ? pick[rng.Next(pick.Count)] : -1;
        }

        // How much good a part would do. 0: none.
        int Worth(BuildRecord b, int part, int species)
        {
            var g = parts.grafts[part];
            var had = b.Get(g.mount);
            bool theirs = species >= 0 && g.species != null && families != null && species < families.Count && families[species] == g.species;
            if (had == null) return theirs ? 4 : 2;
            return had.graftId == g.id && had.rank < g.MaxRank ? theirs ? 3 : 1 : 0;
        }

        /// <summary>The species, by the numbers creatures go by.</summary>
        public IList<EnemyFamilyConfig> Families { set => families = value; }
        IList<EnemyFamilyConfig> families;

        void Fit(BuildRecord b, int part, int rank = 0)
        {
            var g = parts.grafts[part];
            var had = b.Get(g.mount);
            if (rank <= 0) rank = had != null && had.graftId == g.id ? had.rank + 1 : 1;
            b.Set(g.mount, g.id, Mathf.Clamp(rank, 1, Mathf.Max(1, g.MaxRank)));
        }

        // Any gun but this one. Gives which.
        int NewGun(BuildRecord b)
        {
            if (parts.patterns.Count < 2) return -1;
            int now = PatternOf(b), next = rng.Next(parts.patterns.Count - 1);
            if (next >= now) next++;
            b.pattern = GunId(next);
            return next;
        }

        // The first one goes by no name at all, here and on everybody else's machine.
        string GunId(int which) => which == 0 ? "" : parts.patterns[which].id;

        int PatternOf(BuildRecord b) => string.IsNullOrEmpty(b.pattern) ? 0 : Mathf.Max(0, parts.patterns.FindIndex(p => p.id == b.pattern));

        // ---------- Organ Grinder ----------

        void Give(PartySeat s, int part, int rank = 0)
        {
            int had = s.Parts;
            Fit(s.build, part, rank);
            s.worn++;
            Tell(PartyWord.Gained, s.slot, -1, part);
            Outgrown(s, had);
        }

        void Outgrown(PartySeat s, int had)
        {
            foreach (int at in cfg.newGunAt)
                if (had < at && s.Parts >= at && NewGun(s.build) is >= 0 and var gun) Tell(PartyWord.Gained, s.slot, -1, PartyNews.GunsFrom + gun);
        }

        void TickOrgans(float dt)
        {
            foreach (var s in seats)
            {
                if (s.Parts < cfg.monsterParts) { s.monster = -1f; continue; }
                if (!s.alive || Phase != PartyPhase.Playing) continue;
                if (s.monster < 0f) { s.monster = cfg.monsterSeconds; Tell(PartyWord.Monster, s.slot); continue; }
                if ((s.monster -= dt) <= 0f) { Win(s.slot); return; }
            }
            if (Phase == PartyPhase.Playing && (Left -= dt) <= 0f) Win(Best(s => s.Parts + s.kills * 0.01f));
        }

        /// <summary>Rips something off somebody who's lying there. True if there was anything.</summary>
        public bool Rip(int slot, int from)
        {
            if (Game != PartyGame.OrganGrinder || !Live || Seat(slot) is not { alive: true } s || Seat(from) is not { alive: false } dead || s.ripAgain > 0f || !Take(s, dead)) return false;
            s.ripAgain = cfg.ripSeconds * 0.6f;
            return true;
        }

        // The best of what they've got, for whoever's taking it. -1: none of it's any better than what they have.
        int BestOf(PartySeat s, PartySeat from)
        {
            int best = -1, bestScore = 0;
            for (int i = 0; i < from.Parts; i++)
            {
                var f = from.build.fitted[i];
                int part = parts.grafts.FindIndex(g => g != null && g.id == f.graftId);
                if (part < 0) continue;
                var had = s.build.Get(f.mount);
                int score = had == null ? 10 + f.rank : f.rank > had.rank ? 5 : had.graftId == f.graftId && had.rank < parts.grafts[part].MaxRank ? 3 : 0;
                if (score > bestScore) (best, bestScore) = (i, score);
            }
            return best;
        }

        /// <summary>The part they'd get off somebody, by its number. -1: there's nothing they'd want.</summary>
        public int Fancy(PartySeat s, PartySeat from) => BestOf(s, from) is >= 0 and var b ? parts.grafts.FindIndex(g => g != null && g.id == from.build.fitted[b].graftId) : -1;

        // False if there was nothing they'd want.
        bool Take(PartySeat s, PartySeat from)
        {
            int best = BestOf(s, from);
            if (best < 0) return false;
            var taken = from.build.fitted[best];
            from.build.fitted.RemoveAt(best);
            from.worn++;
            s.rips++;
            int which = parts.grafts.FindIndex(g => g != null && g.id == taken.graftId), before = s.Parts;
            var had = s.build.Get(taken.mount);
            Fit(s.build, which, had != null && had.graftId == taken.graftId && had.rank >= taken.rank ? had.rank + 1 : taken.rank);
            s.worn++;
            Tell(PartyWord.Ripped, s.slot, from.slot, which);
            Outgrown(s, before);
            return true;
        }

        // ---------- Last Camp ----------

        void TickCamp(float dt)
        {
            if (Phase != PartyPhase.Rest) return;
            Left -= dt;
            bool all = true;
            foreach (var s in seats) all &= !s.dealt || s.chose >= 0;
            if (all && Left > 2.5f) { Left = 2.5f; Changed = true; }
            if (Left > 0f) return;
            foreach (var s in seats) if (s.dealt && s.chose < 0) Choose(s.slot, rng.Next(3));
            Phase = PartyPhase.Playing;
            NextNight();
        }

        void NextNight()
        {
            Night++;
            ToKill = 1;   // until the herd's counted
            foreach (var s in seats) (s.dealt, s.chose) = (false, -1);
            Tell(PartyWord.Night, -1, -1, Night);
        }

        /// <summary>Everything that came tonight is dead.</summary>
        public void Dawn()
        {
            if (Game != PartyGame.LastCamp || Phase != PartyPhase.Playing) return;
            Phase = PartyPhase.Rest;
            Left = cfg.restSeconds;
            foreach (var s in seats)
            {
                if (!s.alive) Put(s);
                Deal(s);
            }
            Tell(PartyWord.Dawn, -1, -1, Night);
        }

        void Deal(PartySeat s)
        {
            bool guns = Night % cfg.gunsEvery == 0 && parts.patterns.Count > 3;
            pick.Clear();
            var spare = s.build.Clone();
            for (int i = 0; i < s.cards.Length; i++)
            {
                if (guns)
                {
                    int now = PatternOf(s.build), n;
                    do n = rng.Next(parts.patterns.Count); while (n == now || Array.Exists(s.cards, c => c.gun && c.which == n && c.rank == Night));
                    s.cards[i] = new PartyCard { gun = true, which = n, rank = Night };
                    continue;
                }
                // Three different ones, each for somewhere else.
                int part = PartFor(spare, -1, false);
                if (part < 0) { s.cards[i] = new PartyCard { gun = true, which = rng.Next(parts.patterns.Count), rank = Night }; continue; }
                var had = s.build.Get(parts.grafts[part].mount);
                s.cards[i] = new PartyCard { which = part, rank = had != null && had.graftId == parts.grafts[part].id ? had.rank + 1 : 1 };
                spare.Set(parts.grafts[part].mount, parts.grafts[part].id, 99);
            }
            (s.dealt, s.chose) = (true, -1);
        }

        public void Choose(int slot, int card)
        {
            if (Seat(slot) is not { dealt: true, chose: < 0 } s || card < 0 || card >= s.cards.Length) return;
            s.chose = card;
            var c = s.cards[card];
            if (c.gun) { s.build.pattern = GunId(c.which); s.worn++; Tell(PartyWord.Gained, slot, -1, PartyNews.GunsFrom + c.which); }
            else { Fit(s.build, c.which, c.rank); s.worn++; Tell(PartyWord.Gained, slot, -1, c.which); }
        }

        void AnybodyLeft()
        {
            foreach (var s in seats) if (s.alive) return;
            Night = Mathf.Max(0, Night - 1);   // the ones they lived through
            Win(-1);
        }

        // ---------- telling everybody else ----------

        /// <summary>All of it, for the others.</summary>
        public void Write(Packer p)
        {
            Changed = false;
            p.UInt(++nth).Byte((int)Game).Byte((int)Phase).Float(Left).Float(Gone).Byte(Night).UShort(ToKill).Byte(Winner + 1);
            p.Float(Heat).Byte(LastHad + 1).Float(AgainIn);
            p.Byte(Holder + 1).Float(Jam).Float(PipSafe).Vector(pipFrom).Vector(pipTo).Float(hop).Float(hopFor).Float(hopHigh).Float(rest).Byte(PipEaten).Byte(PipNeeds);
            Write(p, PipBuild);
            p.Byte(seats.Count);
            foreach (var s in seats)
            {
                p.Byte(s.slot).Bool(s.alive).UShort(s.life).Vector(s.at).Angle(s.yaw).Float(s.backIn).Float(s.held).Float(s.monster);
                p.UShort(s.kills).UShort(s.deaths).UShort(s.rips).UShort(s.fed).Byte(s.wins).Byte(s.toward).UShort(s.worn);
                Write(p, s.build);
                p.Bool(s.dealt).Byte(s.chose + 1);
                if (s.dealt) foreach (var c in s.cards) p.Bool(c.gun).Byte(c.which).Byte(c.rank);
            }
        }

        void Write(Packer p, BuildRecord b)
        {
            p.Byte(PatternOf(b));
            int at = 0;
            foreach (var f in b.fitted) if (parts.grafts.FindIndex(g => g != null && g.id == f.graftId) >= 0) at++;
            p.Byte(at);
            foreach (var f in b.fitted)
            {
                int which = parts.grafts.FindIndex(g => g != null && g.id == f.graftId);
                if (which >= 0) p.Byte(which).Byte(f.rank);
            }
        }

        /// <summary>The host's, as it was when it said so. An old one that turns up late is thrown away.</summary>
        public void Read(Unpacker u)
        {
            uint n = u.UInt();
            if (heard != 0 && n <= heard) return;
            heard = n;
            Game = (PartyGame)Mathf.Clamp(u.Byte(), 0, 2);
            Phase = (PartyPhase)Mathf.Clamp(u.Byte(), 0, (int)PartyPhase.Over);
            (Left, Gone, Night, ToKill, Winner) = (u.Float(), u.Float(), u.Byte(), u.UShort(), u.Byte() - 1);
            (Heat, LastHad, AgainIn) = (u.Float(), u.Byte() - 1, u.Float());
            (Holder, Jam, PipSafe) = (u.Byte() - 1, u.Float(), u.Float());
            (pipFrom, pipTo, hop, hopFor, hopHigh, rest) = (u.Vector(), u.Vector(), Mathf.Clamp01(u.Float()), Mathf.Clamp(u.Float(), 0.05f, 5f), u.Float(), u.Float());
            (PipEaten, PipNeeds) = (u.Byte(), u.Byte());
            PipBuild = ReadBuild(u);
            int count = u.Byte();
            if (count > 16) throw new BadMessage("too many players");
            pick.Clear();
            for (int i = 0; i < count; i++)
            {
                int slot = u.Byte();
                pick.Add(slot);
                var s = Seat(slot);
                if (s == null) seats.Add(s = new PartySeat { slot = slot });
                (s.alive, s.life, s.at, s.yaw) = (u.Bool(), u.UShort(), u.Vector(), u.Angle());
                (s.backIn, s.held, s.monster) = (u.Float(), u.Float(), u.Float());
                (s.kills, s.deaths, s.rips, s.fed, s.wins, s.toward, s.worn) = (u.UShort(), u.UShort(), u.UShort(), u.UShort(), u.Byte(), u.Byte(), u.UShort());
                s.build = ReadBuild(u);
                (s.dealt, s.chose) = (u.Bool(), u.Byte() - 1);
                if (s.dealt)
                    for (int c = 0; c < s.cards.Length; c++)
                    {
                        var card = new PartyCard { gun = u.Bool(), which = u.Byte(), rank = u.Byte() };
                        if (card.which >= (card.gun ? parts.patterns.Count : parts.grafts.Count)) throw new BadMessage("no such card");
                        s.cards[c] = card;
                    }
            }
            seats.RemoveAll(s => !pick.Contains(s.slot));
            seats.Sort((a, b) => a.slot.CompareTo(b.slot));
        }

        BuildRecord ReadBuild(Unpacker u)
        {
            var b = new BuildRecord();
            int gun = u.Byte(), n = u.Byte();
            if (gun >= parts.patterns.Count) throw new BadMessage("no such gun");
            b.pattern = GunId(gun);
            for (int i = 0; i < n; i++)
            {
                int which = u.Byte(), rank = u.Byte();
                if (which >= parts.grafts.Count || parts.grafts[which] == null) throw new BadMessage("no such part");
                b.Set(parts.grafts[which].mount, parts.grafts[which].id, Mathf.Clamp(rank, 1, 9));
            }
            return b;
        }
    }
}
