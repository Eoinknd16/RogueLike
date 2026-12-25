using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>
    /// A robot to play party games with. It joins like anybody else and only asks for what a player could, so the game
    /// can't tell the difference. It reads the rules off the host's own copy, since it's in the same machine.
    /// </summary>
    public sealed class PartyBot : IDisposable
    {
        // Its clock doesn't agree with yours. Nobody's does. Seconds.
        const double ClockIsOut = 4321.0;

        readonly CoopSession session;
        readonly CoopConfig coop;
        readonly PartyConfig cfg;
        readonly GameConfig game;
        readonly RunController run;
        readonly PartySite site;
        readonly System.Random rng;
        readonly string name, hero;

        Vector3 at, velocity, dodge;
        float yaw, pitch, health = 1f, lift, high;
        int life = -1, worn = -1, world = -1, lastBy = -1;
        bool armed, dead;
        float floored, flooredAgain, diving, diveIn, thinkIn, shootIn, askIn, ripFor, stuck, dodgeFor, cardIn = -1f, down, helped, circle = 1f, safe;
        Vector3 diveWay, goal;
        int prey = -1, foe = -1;   // a creature, or a player's slot
        int restAt = -1, nightAt = -1;
        float voteIn;
        bool wasMonster;
        double lastAt, byAt;

        // What creatures have spat, on its way.
        struct Spit { public Vector3 at, way; public float left, damage, size, burst; }
        readonly List<Spit> spits = new();
        readonly List<int> near = new();
        float kickIn;

        PartySim Sim => site.Sim;
        PartySeat Seat => Sim.Seat(session.Me);
        public CoopSession Session => session;
        public string Name => name;

        public PartyBot(ILink link, CoopConfig coopConfig, PartyConfig config, GameConfig gameConfig, RunController controller, PartySite party, string called, string plays, string version)
        {
            (coop, cfg, game, run, site, name, hero) = (coopConfig, config, gameConfig, controller, party, called, plays);
            rng = new System.Random(called.GetHashCode() ^ Environment.TickCount);
            session = new CoopSession(link, coop, Look(), version);
            session.HerdHeard += Hear;
        }

        float Next() => (float)rng.NextDouble();
        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        PlayerLook Look() => new()
        {
            name = name, hero = hero, opening = armed ? OpeningStep.Joined : OpeningStep.Start,
            build = armed && session != null && Seat is { } s ? Sim.BuildOf(s).Clone() : new BuildRecord(),
        };

        void Hear(CoopPlayer from, HerdWord word, Unpacker u)
        {
            switch (word)
            {
                case HerdWord.Seen: world = u.Byte(); break;
                case HerdWord.Bit:
                    world = u.Byte();
                    u.UShort(); u.Byte(); u.Vector();
                    Hurt(-1, u.Float());
                    break;
                case HerdWord.Boom:
                    Vector3 where = u.Vector();
                    float radius = u.Float(), hurts = u.Float();
                    if (hurts > 0f && Flat(where - at).magnitude < radius + 0.4f) Hurt(-1, hurts);
                    break;
                case HerdWord.Spat:
                    var s = new Spit { at = u.Vector(), way = u.Vector(), left = u.Float(), damage = u.Float(), size = u.Float(), burst = u.Float() };
                    // A lobbed one's second place is where it lands.
                    if (s.burst > 0f) s.at = s.way;
                    else if (s.left <= 0f) s.left = 2.2f;
                    if (spits.Count < 64) spits.Add(s);
                    break;
                case HerdWord.PartyHurts:
                    int by = u.Byte();
                    var hit = PartyTalk.ReadWant(u);
                    if (hit.what == PartyWant.Hit) { Hurt(by, hit.damage); break; }
                    if (dead || safe > 0f) break;
                    float dived = Sim.Seats.Count == 2 ? cfg.diveHurtsOfTwo : cfg.diveHurts;
                    if (flooredAgain > 0f) { if (armed) Hurt(by, dived * cfg.diveAgain); break; }
                    if (Sim.Holder == session.Me && Sim.T is { oneDive: true }) Want(new PartyTalk.Want { what = PartyWant.Drop, whom = -1, v = at });
                    (floored, flooredAgain, diving) = (cfg.floorSeconds, cfg.floorSeconds + cfg.floorAgain, 0f);
                    velocity = Flat(hit.v).normalized * cfg.diveThrows;
                    lift = cfg.diveLifts;
                    if (armed) Hurt(by, dived);
                    else (lastBy, byAt) = (by, lastAt);
                    break;
            }
        }

        void Fly(float dt)
        {
            for (int i = spits.Count - 1; i >= 0; i--)
            {
                var s = spits[i];
                s.left -= dt;
                bool hit;
                if (s.burst > 0f) hit = s.left <= 0f && Flat(s.at - at).magnitude < s.burst + 0.4f;
                else
                {
                    s.at += s.way * dt;
                    hit = Flat(s.at - at).magnitude < s.size + 0.4f && s.at.y > at.y - 0.2f && s.at.y < at.y + 1.9f;
                }
                spits[i] = s;
                if (hit) Hurt(-1, s.damage);
                if (hit || s.left <= 0f) spits.RemoveAt(i);
            }
        }

        /// <param name="slowly">A bit at a time: nothing to jump out of the way of.</param>
        void Hurt(int by, float damage, bool slowly = false)
        {
            if (dead || safe > 0f || !Sim.Live || damage <= 0f) return;
            if (by >= 0) (lastBy, byAt) = (by, lastAt);
            health -= damage / MostHealth;
            if (health > 0f)
            {
                if (!slowly && dodgeFor <= 0f && Next() < 0.5f) (dodgeFor, dodge) = (0.35f, Quaternion.Euler(0f, Next() < 0.5f ? 90f : -90f, 0f) * Flat(velocity).normalized);
                return;
            }
            (dead, health) = (true, 0f);
            velocity = Vector3.zero;
            // Its friends might get it up.
            if (Sim.Helping) { (down, helped) = (coop.downSeconds, 0f); return; }
            Want(new PartyTalk.Want { what = PartyWant.Fell, whom = lastBy >= 0 && lastAt - byAt < cfg.creditFor ? lastBy : -1, life = life & 0xffff, v = at });
        }

        // As much as anybody'd have in its place.
        float MostHealth => Mathf.Max(1f, (Sim.T is { health: > 0f } t ? t.health : 100f) + (Seat is { monster: > 0f } ? cfg.monsterHealth : 0f));

        void Want(in PartyTalk.Want w)
        {
            if (session.Player(0) is not { } host) return;
            PartyTalk.Write(session.Word(HerdWord.PartyWants), w);
            session.Post(host, sure: true);
        }

        /// <summary>Call every frame.</summary>
        public void Tick(double now)
        {
            session.Tick(now);
            float dt = Mathf.Min(0.1f, lastAt > 0.0 ? (float)(now - lastAt) : 0f);
            lastAt = now;
            if (!session.In || dt <= 0f || Seat is not { } seat) return;

            if (seat.life != life)
            {
                (life, at, yaw, health, dead, down, floored, diving, velocity, lastBy, ripFor) = (seat.life, seat.at, seat.yaw, 1f, false, 0f, 0f, 0f, Vector3.zero, -1, 0f);
                (high, lift, safe, thinkIn) = (0f, 0f, cfg.safeFor, Next() * cfg.robotThinks);
            }
            if (Sim.Phase is not (PartyPhase.Playing or PartyPhase.Rest)) restAt = nightAt = -1;   // another match, and other nights
            // Dawn does it as much good as anybody, and a bargain costs it as much.
            if (Sim.Phase == PartyPhase.Rest && restAt != Sim.Night)
            {
                restAt = Sim.Night;
                health = dead ? cfg.dawnWakes : Mathf.Min(1f, health + cfg.dawnHeals);
                (dead, down) = (false, 0f);
            }
            if (Sim.Phase == PartyPhase.Playing && nightAt != Sim.Night) { nightAt = Sim.Night; if (seat.half) health *= cfg.bargainHalf; }
            bool monster = seat.monster > 0f && seat.alive;
            if (monster && !wasMonster) health = 1f;
            wasMonster = monster;
            // Out past the edge of what's left.
            if (Sim.Phase == PartyPhase.Playing && Flat(at - Middle).magnitude > Sim.Edge + 0.5f) Hurt(-1, cfg.edgeHurts * dt, slowly: true);
            // It doesn't much mind what's different.
            if (Sim.Phase == PartyPhase.Picking && seat.vote < 0)
            {
                if (voteIn <= 0f) voteIn = 1f + 3f * Next();
                else if ((voteIn -= dt) <= 0f) Want(new PartyTalk.Want { what = PartyWant.Pick, whom = rng.Next(3) });
            }
            if (Sim.Game == PartyGame.LastCamp && !dead && Flat(at - Middle).magnitude < cfg.fireReach) health = Mathf.Min(1f, health + dt * cfg.fireHeals / 100f);
            bool arm = Sim.Armed(session.Me);
            if (arm != armed || worn != seat.worn) { (armed, worn) = (arm, seat.worn); session.Wear(Look()); }
            safe = Mathf.Max(0f, safe - dt);
            if (Sim.Holder == session.Me && Sim.Burns > 0f) Hurt(-1, Sim.Burns * dt, slowly: true);
            Fly(dt);
            floored = Mathf.Max(0f, floored - dt);
            flooredAgain = Mathf.Max(0f, flooredAgain - dt);
            (diveIn, askIn, shootIn, dodgeFor, kickIn) = (diveIn - dt, askIn - dt, shootIn - dt, dodgeFor - dt, kickIn - dt);

            if (dead && Sim.Helping && down > 0f) LieThere(dt);
            bool free = !dead && floored <= 0f && Sim.Live;
            if (free) Think(dt, seat);
            Move(dt, free);
            Say(now);
        }

        void LieThere(float dt)
        {
            bool helpedNow = false, standing = !site.Run.PlayerHealth.IsDead;
            if (Coop.Current != null && Coop.Current.Helping && Coop.Current.ToHelp != null && Coop.Current.ToHelp.Who.Slot == session.Me) helpedNow = true;
            foreach (var p in session.Others)
            {
                if (!p.Track.Any) continue;
                var pose = p.Track.Newest;
                standing |= p.Slot != 0 && !pose.Is(PoseFlags.Dead);
                helpedNow |= pose.Is(PoseFlags.Helping) && Flat(pose.at - at).magnitude < coop.helpReach * 1.3f;
            }
            if (helpedNow) helped += dt / coop.helpSeconds;
            else down -= dt;
            if (helped >= 1f) { (dead, health, down, safe) = (false, coop.helpedHealth, 0f, coop.helpedSafe); return; }
            if (down > 0f && standing) return;
            down = 0f;
            Want(new PartyTalk.Want { what = PartyWant.Fell, whom = -1, life = life & 0xffff, v = at });
        }

        // ---------- deciding ----------

        Vector3? Where(int slot) => slot == session.Me ? at : site.WhereIs(slot);

        void Think(float dt, PartySeat seat)
        {
            if (seat.dealt && seat.chose < 0)
            {
                if (cardIn < 0f) cardIn = 2f + 5f * Next();
                // Nobody thanks a robot for a bargain that costs everybody.
                else if ((cardIn -= dt) <= 0f) { cardIn = -1f; Want(new PartyTalk.Want { what = PartyWant.Pick, whom = rng.Next(seat.cards[2].price == 0 ? 3 : 2) }); }
            }
            if ((thinkIn -= dt) <= 0f)
            {
                thinkIn = cfg.robotThinks * (0.7f + 0.6f * Next());
                if (Next() < 0.18f) circle = -circle;
                Choose();
            }
            switch (Sim.Game)
            {
                case PartyGame.HotPip: HotPip(); break;
                case PartyGame.OrganGrinder: Organs(dt); break;
                default: Camp(); break;
            }
            if (armed) Shoot(dt);
        }

        // Who, or what, to go for.
        void Choose()
        {
            (foe, prey) = (-1, -1);
            // There's something a good deal bigger about.
            atBoss = armed && site.Boss != null && Next() < 0.7f;
            if (atBoss) return;
            float best = float.MaxValue;
            if (Sim.Fighting)
                foreach (var s in Sim.Seats)
                {
                    if (s.slot == session.Me || !s.alive || Where(s.slot) is not { } p) continue;
                    float far = Flat(p - at).magnitude;
                    // The one who's winning is everybody's business.
                    if (s.monster > 0f) far *= 0.25f;
                    if (Sim.Game == PartyGame.OrganGrinder) far *= 1.25f;
                    if (far < best) (best, foe) = (far, s.slot);
                }
            if (!armed || Sim.Phase != PartyPhase.Playing) return;
            var horde = run.Horde;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = horde.Live[k];
                if (horde.Driven[id] || !horde.Hostile(id)) continue;
                float far = Flat(horde.Position[id] - at).magnitude;
                if (far < best) (best, prey, foe) = (far, id, -1);
            }
        }

        Vector3 Middle => site.Middle;

        void HotPip()
        {
            if (Sim.Holder == session.Me)
            {
                // It hangs on a bit longer than it should.
                if (Sim.Heat > 1.12f && askIn <= 0f)
                {
                    askIn = 0.5f;
                    if (Next() < 0.35f) Want(new PartyTalk.Want { what = PartyWant.Drop, whom = -1, v = at });
                }
                // Away from whoever's nearest, round the outside.
                Vector3 threat = foe >= 0 && Where(foe) is { } f ? f : Middle, away = Flat(at - threat).normalized;
                Vector3 round = Quaternion.Euler(0f, 90f * circle, 0f) * Flat(at - Middle).normalized;
                float out01 = Flat(at - Middle).magnitude / Mathf.Max(6f, Sim.Edge);
                goal = at + (away + round * 0.9f - Flat(at - Middle).normalized * (out01 * out01 * 1.8f)) * 8f;
                // Where he counts for more, if it's not too far and he isn't about to burn it.
                if (Sim.SpotLit && Sim.Heat < 0.9f && Flat(Sim.SpotAt - at).magnitude < 34f)
                    goal = Sim.InSpot ? Sim.SpotAt + Quaternion.Euler(0f, Time.time * 90f * circle, 0f) * Vector3.forward * (cfg.spotWide * 0.55f) : Sim.SpotAt;
                return;
            }
            if (Sim.Holder < 0)
            {
                goal = Sim.PipAt + Sim.PipGoing * 0.6f;
                float far = Flat(Sim.PipAt - at).magnitude;
                if (Sim.PipSafe <= 0f && far < cfg.grabReach * 0.75f && askIn <= 0f)
                {
                    askIn = 0.3f;
                    // Nobody likes a robot that never misses.
                    if (Next() < 0.45f) Want(new PartyTalk.Want { what = PartyWant.Grab, whom = -1, v = at });
                }
                return;
            }
            if (Where(Sim.Holder) is not { } him) return;
            Vector3 to = Flat(him - at);
            // One or two of them wait where he's going to want to be.
            if (session.Me % 2 == 0 && to.magnitude > 14f && (Sim.SpotLit || Sim.SpotLeft < 0f && Sim.SpotLeft > -3f) && Flat(Sim.SpotAt - him).magnitude > cfg.spotWide * 1.4f) { goal = Sim.SpotAt; return; }
            // Something to kick at him, if it's in the way.
            if (to.magnitude is > 5f and < 14f && kickIn <= 0f && world >= 0 && session.Player(0) is { } host)
            {
                var horde = run.Horde;
                horde.QueryRadius(at + Vector3.up * 0.5f, 1.3f, near);
                foreach (int id in near)
                {
                    if (!horde.Hostile(id) || horde.Driven[id] || horde.IsElder(id) || horde.Flying[id]) continue;
                    kickIn = 3f + 3f * Next();
                    bool bomb = horde.FamilyConfig(horde.Family[id]).explosionRadius > 0f;
                    Vector3 way = Quaternion.Euler(0f, (Next() - 0.5f) * 24f, 0f) * to.normalized;
                    HerdWords.Write(session.Word(HerdWord.Did).Byte(world), new Claim
                    {
                        deed = Deed.Throw, id = id, generation = horde.Generation[id], v = way * cfg.bootWay.x + Vector3.up * cfg.bootWay.y, byPlayer = true,
                        a = bomb ? cfg.bombHurts : cfg.bootHurts, b = bomb ? cfg.bombWide : cfg.bootWide, c = cfg.bootGravity,
                    });
                    session.Post(host, sure: true);
                    break;
                }
            }
            goal = him + Quaternion.Euler(0f, 90f, 0f) * to.normalized * (Mathf.Sin(Time.time * 1.7f + session.Me * 2f) * Mathf.Min(4f, to.magnitude * 0.4f));
            if (to.magnitude > cfg.robotDives || diveIn > 0f) return;
            (diving, diveIn, diveWay) = (cfg.diveSeconds, cfg.diveEvery * (1.3f + Next()), to.normalized);
            velocity = diveWay * cfg.diveSpeed;
            lift = cfg.diveLift;
        }

        void Organs(float dt)
        {
            // A body with something on it, and nobody at it yet.
            foreach (var s in Sim.Seats)
            {
                if (s.slot == session.Me || s.alive || s.Parts == 0 || s.ripped >= cfg.mostRips || Where(s.slot) is not { } p || Flat(p - at).magnitude > 13f || s.backIn < 1f) continue;
                goal = p;
                if (Flat(p - at).magnitude > cfg.ripReach * 0.7f) { ripFor = 0f; return; }
                goal = at;
                if ((ripFor += dt) < cfg.ripSeconds * 1.25f) return;
                ripFor = 0f;
                Want(new PartyTalk.Want { what = PartyWant.Rip, whom = s.slot, v = at });
                return;
            }
            Circle(foe >= 0 ? 8.5f : 6.5f);
        }

        void Camp()
        {
            foreach (var p in session.Others)
                if (p.Track.Any && p.Track.Newest.Is(PoseFlags.Down) && Flat(p.Track.Newest.at - at).magnitude < 26f)
                {
                    goal = p.Track.Newest.at;
                    return;
                }
            // Out from under whatever's about to land.
            if (site.Boss is { } boss && dodgeFor <= 0f)
                foreach (var w in boss.Warnings)
                    if (w.Holds(at)) { (dodgeFor, dodge) = (0.45f, Flat(at - w.at).sqrMagnitude > 0.1f ? Flat(at - w.at).normalized : Vector3.right); break; }
            if (atBoss && site.Boss != null) { Circle(11f); return; }
            if (prey < 0) { goal = Middle + Quaternion.Euler(0f, session.Me * 120f + Time.time * 6f, 0f) * Vector3.forward * 5f; return; }
            Circle(7.5f);
            if (Flat(at - Middle).magnitude > 20f) goal = Vector3.Lerp(goal, Middle, 0.6f);
        }

        // Round it, at a distance.
        void Circle(float keep)
        {
            if (Target() is not { } p) { goal = Middle + Quaternion.Euler(0f, session.Me * 90f, 0f) * Vector3.forward * 12f; return; }
            Vector3 off = Flat(at - p);
            float far = off.magnitude;
            off = far > 0.1f ? off / far : Vector3.forward;
            goal = p + off * keep + Quaternion.Euler(0f, 90f * circle, 0f) * off * 4f;
            if (far > keep * 2.2f) goal = p;
        }

        bool atBoss;
        Vector3? Target() => atBoss && site.Boss is { } boss ? boss.Position : foe >= 0 ? Where(foe) : prey >= 0 && run.Horde.IsAlive(prey) ? run.Horde.Position[prey] : null;

        // ---------- shooting ----------

        void Shoot(float dt)
        {
            if (Target() is not { } p || Flat(p - at).magnitude > cfg.robotShoots) return;
            bool big = atBoss && site.Boss != null;
            Vector3 chest = at + Vector3.up * 1.1f, aim = big ? p + Vector3.up * site.Boss.Radius : foe >= 0 ? p + Vector3.up * 0.9f : run.Horde.Center(prey);
            Vector3 to = Quaternion.LookRotation(aim - chest).eulerAngles;
            (pitch, yaw) = (Mathf.LerpAngle(pitch, to.x, 12f * dt), Mathf.LerpAngle(yaw, to.y, 12f * dt));
            if (shootIn > 0f || dt <= 0f || run.Horde.Ground != null && !run.Horde.Ground.LineClear(chest, aim)) return;
            string pattern = Seat is { } s ? Sim.BuildOf(s).pattern : "";
            var gun = game.campaign.Pattern(pattern)?.gun ?? game.gun;
            float every = Mathf.Max(0.16f, gun.fireInterval * 1.35f), damage = Mathf.Max(1f, gun.bulletDamage * Mathf.Max(1, gun.pellets)) * Mathf.Min(3f, Mathf.Max(1f, 0.16f / Mathf.Max(0.02f, gun.fireInterval)));
            if (gun.payload != null) (every, damage) = (1.6f, 28f);
            else if (gun.jet != null) (every, damage) = (1.2f, 20f);
            else if (gun.spores != null) (every, damage) = (0.35f, 7f);
            shootIn = every * (0.9f + 0.3f * Next());
            bool hits = Next() < (foe >= 0 ? cfg.robotAim : 0.75f);
            Vector3 lands = hits ? aim : aim + UnityEngine.Random.insideUnitSphere * 1.6f;
            session.Say(new Shot { time = lastAt + ClockIsOut, at = lands });
            if (!hits) return;
            if (big)
            {
                // It isn't clever enough to wait for the soft bit.
                if (world >= 0 && session.Player(0) is { } theirs) { session.Word(HerdWord.Struck).Byte(world).UShort(site.BossKey * FightGuest.MostBodies).Float(damage * 0.5f); session.Post(theirs, sure: true); }
                return;
            }
            if (foe >= 0) { Want(new PartyTalk.Want { what = PartyWant.Hit, whom = foe, damage = damage * cfg.Times(pattern), v = at }); return; }
            if (world < 0 || session.Player(0) is not { } host) return;
            HerdWords.Write(session.Word(HerdWord.Did).Byte(world), new Claim
            {
                deed = Deed.Damage, id = prey, generation = run.Horde.Generation[prey], byPlayer = true, flash = true, a = damage,
            });
            session.Post(host, sure: true);
        }

        // ---------- moving ----------

        void Move(float dt, bool free)
        {
            var ground = run.Horde.Ground;
            Vector3 want = Vector3.zero;
            if (free && diving <= 0f)
            {
                Vector3 to = Flat(goal - at);
                bool after = Sim.Game == PartyGame.HotPip && Sim.Holder != session.Me;
                if (to.magnitude > 0.6f) want = to.normalized * (after ? cfg.robotSprints : cfg.robotRuns);
                if (dodgeFor > 0f) want = dodge * (cfg.robotRuns * 1.6f);
                if (Sim.Holder == session.Me && Sim.Jam > 0f) want *= 0.5f;
            }
            if (diving > 0f)
            {
                diving -= dt;
                foreach (var s in Sim.Seats)
                {
                    if (s.slot == session.Me || !s.alive || Where(s.slot) is not { } p || Flat(p - at).magnitude > cfg.diveReach) continue;
                    diving = 0f;
                    velocity *= -0.2f;
                    Want(new PartyTalk.Want { what = PartyWant.Dive, whom = s.slot, v = diveWay });
                    break;
                }
            }
            else if (floored <= 0f) velocity = Vector3.MoveTowards(velocity, want, 45f * dt);
            else velocity = Vector3.MoveTowards(velocity, Vector3.zero, 14f * dt);
            if (dead) velocity = Vector3.zero;

            Vector3 next = at + Flat(velocity) * dt;
            Vector3 off = Flat(next - Middle);
            float edge = Mathf.Max(4f, Sim.Edge - 1f);
            if (off.magnitude > edge) next = Middle + off.normalized * Mathf.Max(edge, off.magnitude - 6f * dt) + Vector3.up * (at.y - Middle.y);
            if (ground != null)
            {
                Vector3 moved = ground.Move(at, next);
                // Up against something: round it, one way or the other.
                bool blocked = Flat(moved - at).magnitude < Flat(next - at).magnitude * 0.4f && want.sqrMagnitude > 1f;
                stuck = blocked ? stuck + dt : Mathf.Max(0f, stuck - dt);
                if (stuck > 0.25f)
                {
                    stuck = 0f;
                    (dodgeFor, dodge) = (0.7f, Quaternion.Euler(0f, circle * (70f + 50f * Next()), 0f) * want.normalized);
                }
                next = moved;
            }
            lift -= 32f * dt;
            high = Mathf.Max(0f, high + lift * dt);
            if (high <= 0f) lift = Mathf.Max(lift, 0f);
            next.y = (ground != null ? ground.Height(next) : Middle.y) + high;
            at = next;
            if (free && velocity.sqrMagnitude > 1f && (!armed || Target() == null)) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg, 12f * dt);
        }

        void Say(double now)
        {
            if (!session.PoseDue) return;
            var p = new Pose { time = now + ClockIsOut, at = at, velocity = Flat(velocity) + Vector3.up * (high > 0f ? lift : 0f), yaw = yaw, aimYaw = yaw, aimPitch = pitch, health = Mathf.Clamp01(health) };
            if (high > 0.05f) p.flags |= PoseFlags.Airborne;
            if (floored > 0f) p.flags |= PoseFlags.Floored;
            if (armed && Target() is { } t && Flat(t - at).magnitude < cfg.robotShoots) p.flags |= PoseFlags.Aiming;
            if (dead)
            {
                p.flags = PoseFlags.Dead;
                if (down > 0f) { p.flags |= PoseFlags.Down; (p.health, p.charge) = (helped, down / coop.downSeconds); }
            }
            else if (Sim.Helping)
                foreach (var o in session.Others)
                    if (o.Track.Any && o.Track.Newest.Is(PoseFlags.Down) && Flat(o.Track.Newest.at - at).magnitude < coop.helpReach) p.flags |= PoseFlags.Helping;
            session.Say(p);
        }

        public void Dispose() => session.Dispose();
    }
}
