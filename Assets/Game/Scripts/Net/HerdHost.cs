using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>What's said about creatures and fights: Did, Holding, Fresh, Struck and Told to the host, and the rest by them.</summary>
    public enum HerdWord : byte { Seen = 32, Died, Bit, Boom, Did, Holding, Spat, Fight, Fresh, Struck, Told, Party, PartyNews, PartyWants, PartyHurts, Called }

    /// <summary>One creature, and one deed, as bytes.</summary>
    public static class HerdWords
    {
        // Seconds fit in a byte up to this, metres of size likewise. Sizes: a frog's 1, the biggest elder about 4.
        const float LongestAct = 4f, Biggest = 12f;

        [Flags] enum State : byte { Awake = 1, Lurking = 2, Stunned = 4, Charmed = 8, Poisoned = 16, Slowed = 32, Flying = 64, Held = 128 }
        [Flags] enum More : byte { Attack = 1, Hop = 2, Fuse = 4, Slam = 8, Burrow = 16, Special = 32 }

        /// <param name="from">Somewhere near all of them, so their places are small numbers.</param>
        public static void Write(Packer p, in Sighting s, Vector3 from)
        {
            var state = (s.awake ? State.Awake : 0) | (s.lurking ? State.Lurking : 0) | (s.stunned ? State.Stunned : 0) | (s.charmed ? State.Charmed : 0)
                | (s.poisoned ? State.Poisoned : 0) | (s.slowed ? State.Slowed : 0) | (s.flying ? State.Flying : 0) | (s.held ? State.Held : 0);
            bool special = s.elder >= 0 || Mathf.Abs(s.scale - 1f) > 0.01f;
            var more = (s.attack >= 0f ? More.Attack : 0) | (s.hop >= 0f ? More.Hop : 0) | (s.fuse >= 0f ? More.Fuse : 0) | (s.slam >= 0f ? More.Slam : 0)
                | (s.burrow > 0f ? More.Burrow : 0) | (special ? More.Special : 0);
            Vector3 at = (s.at - from) * 100f;
            p.UShort(s.id).Byte(s.generation).Byte(s.family).Byte((byte)state).Byte((byte)more).Short(at.x).Short(at.y).Short(at.z)
                .Byte(Mathf.RoundToInt(Mathf.Repeat(s.facing, 360f) / 360f * 256f)).Share(s.health).UShort(Mathf.Clamp(Mathf.RoundToInt(s.most * 4f), 1, ushort.MaxValue));
            if ((more & More.Attack) != 0) p.Share(s.attack / LongestAct);
            if ((more & More.Hop) != 0) p.Share(s.hop / LongestAct);
            if ((more & More.Fuse) != 0) p.Share(s.fuse / LongestAct);
            if ((more & More.Slam) != 0) p.Share(s.slam / LongestAct);
            if ((more & More.Burrow) != 0) p.Share(s.burrow);
            if (special) p.Byte(s.elder + 1).Share(s.scale / Biggest);
        }

        public static Sighting Read(Unpacker u, Vector3 from)
        {
            var s = new Sighting { id = u.UShort(), generation = u.Byte(), family = u.Byte() };
            var state = (State)u.Byte();
            var more = (More)u.Byte();
            s.at = from + new Vector3(u.Short(), u.Short(), u.Short()) * 0.01f;
            s.facing = u.Byte() / 256f * 360f;
            s.health = u.Share();
            s.most = u.UShort() * 0.25f;
            s.attack = (more & More.Attack) != 0 ? u.Share() * LongestAct : -1f;
            s.hop = (more & More.Hop) != 0 ? u.Share() * LongestAct : -1f;
            s.fuse = (more & More.Fuse) != 0 ? u.Share() * LongestAct : -1f;
            s.slam = (more & More.Slam) != 0 ? u.Share() * LongestAct : -1f;
            s.burrow = (more & More.Burrow) != 0 ? u.Share() : 0f;
            (s.elder, s.scale) = (more & More.Special) != 0 ? (u.Byte() - 1, u.Share() * Biggest) : (-1, 1f);
            (s.awake, s.lurking, s.stunned, s.charmed) = (Has(State.Awake), Has(State.Lurking), Has(State.Stunned), Has(State.Charmed));
            (s.poisoned, s.slowed, s.flying, s.held) = (Has(State.Poisoned), Has(State.Slowed), Has(State.Flying), Has(State.Held));
            return s;

            bool Has(State f) => (state & f) != 0;
        }

        public static void Write(Packer p, in Claim c)
        {
            p.Byte((byte)c.deed).UShort(c.id).Byte(c.generation);
            p.Byte((c.byPlayer ? 1 : 0) | (c.flash ? 2 : 0) | (c.pastArmour ? 4 : 0) | (c.swallowed ? 8 : 0));
            if (c.deed is Deed.Damage or Deed.Poison or Deed.Stun or Deed.Slow or Deed.Charm or Deed.Throw or Deed.Boom) p.Float(c.a);
            if (c.deed is Deed.Poison or Deed.Slow or Deed.Charm or Deed.Throw) p.Float(c.b);
            if (c.deed is Deed.Throw) p.Float(c.c);
            if (c.deed is Deed.Throw or Deed.Nudge or Deed.Boom) p.Vector(c.v);
        }

        /// <param name="most">Damage. More than this in one go isn't honest, or isn't right.</param>
        public static Claim ReadClaim(Unpacker u, float most)
        {
            var c = new Claim { deed = (Deed)u.Byte(), id = u.UShort(), generation = u.Byte() };
            if (c.deed < Deed.Damage || c.deed > Deed.Boom) throw new BadMessage("a deed nobody's heard of");
            int flags = u.Byte();
            (c.byPlayer, c.flash, c.pastArmour, c.swallowed) = ((flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0);
            if (c.deed is Deed.Damage or Deed.Poison or Deed.Stun or Deed.Slow or Deed.Charm or Deed.Throw or Deed.Boom) c.a = Mathf.Clamp(u.Float(), 0f, most);
            if (c.deed is Deed.Poison or Deed.Slow or Deed.Charm or Deed.Throw) c.b = Mathf.Clamp(u.Float(), 0f, 60f);
            if (c.deed is Deed.Throw) c.c = Mathf.Clamp(u.Float(), 0f, 200f);
            if (c.deed is Deed.Throw or Deed.Nudge or Deed.Boom) c.v = u.Vector();
            // A shove across the map isn't a shove.
            if (c.deed is Deed.Throw or Deed.Nudge) c.v = Vector3.ClampMagnitude(c.v, 80f);
            return c;
        }
    }

    /// <summary>The host's creatures, told to everybody near them, and what everybody does to them, done. One for each world.</summary>
    public sealed class HerdHost : IDisposable
    {
        // As much as goes in one message without being split up. Bytes.
        const int Full = 1000;

        readonly CoopSession session;
        readonly HordeSim horde;
        readonly CoopConfig cfg;
        readonly Func<Vector3, PlayerTarget> body;
        readonly int world;
        double due;
        int turn;

        /// <param name="bodyAt">Somebody the size of a player, standing there.</param>
        /// <param name="worldNumber">Different for each world built, so nobody mixes up the creatures of two.</param>
        public HerdHost(CoopSession session, HordeSim horde, CoopConfig config, Func<Vector3, PlayerTarget> bodyAt, int worldNumber)
        {
            (this.session, this.horde, cfg, body, world) = (session, horde, config, bodyAt, worldNumber & 0xff);
            horde.Died += OnDied;
            horde.Boomed += OnBoom;
            horde.Spat += OnSpat;
            horde.ElderCalled += OnCalled;
            session.HerdHeard += Hear;
        }

        public void Dispose()
        {
            horde.Died -= OnDied;
            horde.Boomed -= OnBoom;
            horde.Spat -= OnSpat;
            horde.ElderCalled -= OnCalled;
            session.HerdHeard -= Hear;
            horde.Quarries.Clear();
        }

        static bool About(CoopPlayer p) => p.Track.Any && !p.Track.Newest.Is(PoseFlags.Away);
        /// <summary>Here, alive, and with a Pip: somebody with no Pip yet has nothing anything would want.</summary>
        public static bool Fair(CoopPlayer p) => About(p) && !p.Track.Newest.Is(PoseFlags.Dead) && p.Look.opening == Campaign.OpeningStep.Joined;

        /// <summary>Call every frame, after the creatures have moved.</summary>
        public void Tick(double now)
        {
            foreach (var (slot, hit) in horde.FriendHits)
            {
                if (session.Player(slot) is not { } p) continue;
                session.Word(HerdWord.Bit).Byte(world).UShort(hit.id).Byte(horde.Generation[hit.id]).Vector(hit.from).Float(hit.damage);
                session.Post(p, sure: true);
            }
            horde.FriendHits.Clear();

            horde.Quarries.Clear();
            foreach (var p in session.Others)
            {
                if (!Fair(p)) continue;
                // Where they are, as near as can be told, not where they're being shown.
                Vector3 at = p.Track.At(now, 0f, cfg.guessFor, cfg.jumpMetres).at;
                horde.Quarries.Add(new HordeSim.Quarry { slot = p.Slot, target = body(at) });
            }

            if (now < due) return;
            due = now + 1.0 / Mathf.Max(1, cfg.herdsPerSecond);
            turn++;
            foreach (var p in session.Others) if (About(p)) Show(p);
        }

        // Everything near one of them: the close ones every time, the rest now and then.
        void Show(CoopPlayer p)
        {
            Vector3 at = p.Track.Newest.at;
            float far = cfg.herdWithin * cfg.herdWithin, near = cfg.herdNear * cfg.herdNear;
            Packer pack = null;
            int n = 0;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = horde.Live[k];
                if (horde.Driven[id]) continue;   // part of a fight, which everybody's machine runs
                Vector3 d = horde.Position[id] - at;
                float sq = d.x * d.x + d.z * d.z;
                if (sq > far || sq > near && (id + turn) % Mathf.Max(1, cfg.herdFarEvery) != 0) continue;
                pack ??= session.Word(HerdWord.Seen).Byte(world).Vector(at);
                HerdWords.Write(pack.Byte(1), horde.See(id), at);
                n++;
                if (pack.Message.Count < Full) continue;
                session.Post(p, sure: false);
                pack = null;
            }
            if (pack != null) session.Post(p, sure: false);
        }

        void OnDied(Departure d)
        {
            foreach (var p in session.Others)
            {
                if (d.swallowed && d.by == p.Slot) continue;   // they know. They ate it
                session.Word(HerdWord.Died).Byte(world).UShort(d.id).Byte(d.generation).Bool((d.credit & 1 << p.Slot) != 0);
                session.Post(p, sure: true);
            }
        }

        // Everybody has their own copy in the air, and it only hurts them on their own machine.
        void OnSpat(HordeSim.Spit s)
        {
            foreach (var p in session.Others)
            {
                if (!About(p) || (p.Track.Newest.at - s.from).sqrMagnitude > cfg.herdWithin * cfg.herdWithin) continue;
                session.Word(HerdWord.Spat).Vector(s.from).Vector(s.burst > 0f ? s.at : s.velocity).Float(s.seconds).Float(s.damage).Float(s.size).Float(s.burst)
                    .Share(s.colour.r).Share(s.colour.g).Share(s.colour.b);
                session.Post(p, sure: true);
            }
        }

        void OnCalled(int id, int came)
        {
            foreach (var p in session.Others)
            {
                if (!About(p) || (p.Track.Newest.at - horde.Position[id]).sqrMagnitude > cfg.herdWithin * cfg.herdWithin) continue;
                session.Word(HerdWord.Called).Byte(world).UShort(id).Byte(horde.Generation[id]).Byte(came);
                session.Post(p, sure: true);
            }
        }

        void OnBoom(Vector3 at, float radius, float hurts, bool slam) => Boom(at, radius, hurts, slam, -1);

        void Boom(Vector3 at, float radius, float hurts, bool slam, int notTo)
        {
            foreach (var p in session.Others)
            {
                if (p.Slot == notTo || !About(p) || (p.Track.Newest.at - at).sqrMagnitude > cfg.herdWithin * cfg.herdWithin) continue;
                session.Word(HerdWord.Boom).Vector(at).Float(radius).Float(hurts).Bool(slam);
                session.Post(p, sure: true);
            }
        }

        void Hear(CoopPlayer p, HerdWord word, Unpacker u)
        {
            if (word != HerdWord.Did && word != HerdWord.Holding) return;
            if (u.Byte() != world) return;   // about a world that's gone
            if (word == HerdWord.Holding)
            {
                while (u.Left > 0) horde.HoldFor(p.Slot, Slot(u.UShort()), u.Byte(), u.Vector(), cfg.heldSeconds);
                return;
            }
            while (u.Left > 0)
            {
                var c = HerdWords.ReadClaim(u, cfg.mostDamage);
                Slot(c.id);
                horde.Do(p.Slot, c);
                if (c.deed == Deed.Boom) Boom(c.v, c.a, 0f, false, p.Slot);
            }
        }

        int Slot(int id) => id < horde.Capacity ? id : throw new BadMessage("no such creature");
    }

    /// <summary>A guest's copies of the host's creatures, kept up to date, and what the guest does to them, sent. One for each world.</summary>
    public sealed class HerdGuest : IDisposable
    {
        const int Full = 1000;

        readonly CoopSession session;
        readonly HordeSim horde;
        readonly CoopConfig cfg;
        readonly List<(int id, int generation, Vector3 at)> held = new();
        int world = -1;
        double claimsDue, heldDue;

        /// <summary>Something's been shot, on the host's machine.</summary>
        public event Action<HordeSim.Spit> Spat;

        public HerdGuest(CoopSession session, HordeSim horde, CoopConfig config)
        {
            (this.session, this.horde, cfg) = (session, horde, config);
            horde.Boomed += OnBoom;
            session.HerdHeard += Hear;
        }

        public void Dispose()
        {
            horde.Boomed -= OnBoom;
            session.HerdHeard -= Hear;
            horde.ForgetEchoes();
        }

        void OnBoom(Vector3 at, float radius, float hurts, bool slam) => horde.Claims.Add(new Claim { deed = Deed.Boom, v = at, a = radius });

        /// <summary>Call every frame, after the player's gun and parts have done what they do.</summary>
        public void Tick(double now)
        {
            if (session.Player(0) is not { } host || world < 0) { horde.Claims.Clear(); return; }
            if (now >= claimsDue && horde.Claims.Count > 0)
            {
                claimsDue = now + 1.0 / Mathf.Max(1, cfg.claimsPerSecond);
                Packer pack = null;
                foreach (var c in horde.Claims)
                {
                    HerdWords.Write(pack ??= session.Word(HerdWord.Did).Byte(world), c);
                    if (pack.Message.Count < Full) continue;
                    session.Post(host, sure: true);
                    pack = null;
                }
                if (pack != null) session.Post(host, sure: true);
                horde.Claims.Clear();
            }
            if (now < heldDue) return;
            heldDue = now + 1.0 / Mathf.Max(1, cfg.posesPerSecond);
            horde.Held(held);
            if (held.Count == 0) return;
            var p = session.Word(HerdWord.Holding).Byte(world);
            foreach (var (id, generation, at) in held) p.UShort(id).Byte(generation).Vector(at);
            session.Post(host, sure: false);
        }

        void Hear(CoopPlayer from, HerdWord word, Unpacker u)
        {
            if (word == HerdWord.Boom) { horde.EchoBoom(u.Vector(), Mathf.Clamp(u.Float(), 0f, 60f), Mathf.Max(0f, u.Float()), u.Bool()); return; }
            if (word == HerdWord.Spat)
            {
                var s = new HordeSim.Spit { from = u.Vector() };
                Vector3 v = u.Vector();
                (s.seconds, s.damage, s.size, s.burst) = (Mathf.Clamp(u.Float(), 0f, 5f), Mathf.Clamp(u.Float(), 0f, 200f), Mathf.Clamp(u.Float(), 0.05f, 2f), Mathf.Clamp(u.Float(), 0f, 12f));
                (s.at, s.velocity) = s.burst > 0f ? (v, Vector3.zero) : (Vector3.zero, Vector3.ClampMagnitude(v, 80f));
                s.colour = new Color(u.Share(), u.Share(), u.Share());
                Spat?.Invoke(s);
                return;
            }
            if (word is not (HerdWord.Seen or HerdWord.Died or HerdWord.Bit or HerdWord.Called)) return;
            int which = u.Byte();
            if (which != world)
            {
                // Built again: none of these are the ones there were.
                if (word != HerdWord.Seen) return;
                horde.ForgetEchoes();
                world = which;
            }
            switch (word)
            {
                case HerdWord.Seen:
                    Vector3 near = u.Vector();
                    while (u.Left > 0 && u.Byte() == 1) horde.Show(HerdWords.Read(u, near));
                    break;
                case HerdWord.Called: horde.EchoCalled(u.UShort(), u.Byte(), u.Byte()); break;
                case HerdWord.Died: horde.EchoDied(u.UShort(), u.Byte(), u.Bool()); break;
                case HerdWord.Bit: horde.EchoBit(u.UShort(), u.Byte(), u.Vector(), Mathf.Max(0f, u.Float())); break;
            }
        }
    }
}
