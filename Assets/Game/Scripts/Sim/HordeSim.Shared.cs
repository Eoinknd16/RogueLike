using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What somebody did to a creature that lives on the host's machine.</summary>
    public enum Deed : byte { Damage = 1, Poison, Stun, Slow, Charm, Throw, Nudge, Kill, Boom }

    /// <summary>One of those, on its way to the host.</summary>
    public struct Claim
    {
        public Deed deed;
        /// <summary>The host's number for the creature, and which of those that have had that number.</summary>
        public int id, generation;
        public float a, b, c;
        public Vector3 v;
        public bool byPlayer, flash, pastArmour, swallowed;
    }

    /// <summary>One creature as the host sees it, for showing on somebody else's machine.</summary>
    public struct Sighting
    {
        public int id, generation, family, elder;
        public Vector3 at;
        public float facing, health, scale, burrow;
        /// <summary>What its health is out of.</summary>
        public float most;
        /// <summary>Seconds: below 0 when it isn't doing that.</summary>
        public float attack, hop, fuse, slam;
        public bool awake, lurking, stunned, charmed, poisoned, slowed, flying, held;
    }

    /// <summary>One that died: who had a hand in it (a bit for each slot), and whether it was swallowed, and by whom.</summary>
    public struct Departure
    {
        public int id, generation, credit, by, family;
        public bool swallowed;
    }

    /// <summary>
    /// The horde with friends about. On the host the creatures go for whoever's nearest, and remember who hurt them. On a
    /// guest most of what's here is an echo: a copy of one of the host's, in the same arrays as any other, so everything
    /// that draws, hears or aims at creatures works on it. What's done to an echo is asked of the host, not done.
    /// </summary>
    public sealed partial class HordeSim
    {
        // An echo nobody's mentioned for this long has gone somewhere this player can't see. Seconds.
        const float ForgetAfter = 1.6f;
        // It's carried on past the last place it was heard of by this share of a step at most.
        const float Overrun = 1.4f, EchoJump = 9f;
        // What an echo's told it is (stunned, poisoned), it stays until it's told otherwise, or this long. Seconds.
        const float SaidLasts = 0.7f;

        /// <summary>Somebody else the creatures can go for.</summary>
        public struct Quarry
        {
            public int slot;
            public PlayerTarget target;
        }

        // ---------- the host's side ----------

        /// <summary>The friends in this world, besides the player at this machine.</summary>
        public readonly List<Quarry> Quarries = new();
        /// <summary>The player at this machine is dead, so nothing's after them while there's somebody else.</summary>
        public bool MeOut { get; set; }
        /// <summary>The player here can be hit by what other people throw (party games).</summary>
        public bool InTheWay { get; set; }
        /// <summary>Bites that were for a friend this tick: whose, and what.</summary>
        public readonly List<(int slot, PlayerHit hit)> FriendHits = new();
        /// <summary>Whose doing the next thing is: a friend's slot, or 0 for the player here.</summary>
        public int Attacker { get; set; }
        /// <summary>One of this machine's own has died.</summary>
        public event Action<Departure> Died;
        /// <summary>Something went off for all to see: where, how far, how much it hurts players, and whether it was a slam.</summary>
        public event Action<Vector3, float, float, bool> Boomed;

        int[] helped;            // a bit for everybody who's hurt it
        int[] heldBy, charmedBy, thrownBy;
        float[] heldLeft;
        readonly Dictionary<int, FlowField> friendFlow = new();
        int flowTurn;

        // ---------- a guest's side ----------

        /// <summary>The host's number for an echo, or -1 for one of this machine's own.</summary>
        public int[] EchoOf { get; private set; }
        /// <summary>What this player's done to echoes, waiting to be sent.</summary>
        public readonly List<Claim> Claims = new();
        /// <summary>In a friend's world. Whatever lives here is theirs.</summary>
        public bool Visiting { get; set; }

        int[] echoGeneration;
        float[] unseen, glide, glideStep;
        Vector3[] glideFrom, glideTo, wantFacing;
        readonly Dictionary<int, int> echoes = new();   // the host's number: ours
        readonly Dictionary<(int, int), float> buried = new();
        readonly List<int> pendingForget = new();
        readonly List<PlayerHit> bites = new();
        readonly List<(Vector3 at, float radius, float damage)> booms = new();
        readonly List<(int, int)> buryScratch = new();

        public bool IsEcho(int id) => EchoOf[id] >= 0;

        void MakeShared(int n)
        {
            (helped, heldBy, charmedBy, thrownBy, heldLeft) = (new int[n], new int[n], new int[n], new int[n], new float[n]);
            (EchoOf, echoGeneration, unseen, glide, glideStep) = (new int[n], new int[n], new float[n], new float[n], new float[n]);
            (glideFrom, glideTo, wantFacing) = (new Vector3[n], new Vector3[n], new Vector3[n]);
            for (int i = 0; i < n; i++) EchoOf[i] = -1;
        }

        void ResetShared(int id)
        {
            helped[id] = heldBy[id] = charmedBy[id] = thrownBy[id] = 0;
            EchoOf[id] = -1;
        }

        // Whoever's nearest, as the one this creature's after. Gives their slot, 0 for the player here.
        int Nearest(Vector3 p, ref PlayerTarget player)
        {
            if (Quarries.Count == 0 || Visiting) return 0;
            int whose = 0;
            float best = MeOut ? float.MaxValue : Flat(player.position - p);
            foreach (var q in Quarries)
            {
                float far = Flat(q.target.position - p);
                if (far >= best) continue;
                (best, whose, player) = (far, q.slot, q.target);
            }
            return whose;
        }

        static float Flat(Vector3 d) => d.x * d.x + d.z * d.z;

        // ---------- the big ones, which everybody's machine runs ----------

        /// <summary>Which player the one at this machine is. The host is 0.</summary>
        public int MySlot { get; set; }
        /// <summary>How much more health a boss has for each friend who's here. 0.5: half as much again.</summary>
        public float FriendHealth { get; set; }
        /// <summary>How often a boss goes for somebody who isn't the nearest, 0 to 1.</summary>
        public float Strays { get; set; }
        public float Tougher => 1f + FriendHealth * Quarries.Count;

        /// <summary>Where a player is, by number. False if they aren't about, or aren't alive.</summary>
        public bool Someone(int slot, in PlayerTarget me, bool meAlive, out PlayerTarget who)
        {
            who = me;
            if (slot == MySlot) return meAlive;
            foreach (var q in Quarries)
                if (q.slot == slot) { who = q.target; return true; }
            return false;
        }

        /// <summary>The number of whoever's nearest and alive. -1: nobody is.</summary>
        public int Whoever(Vector3 near, in PlayerTarget me, bool meAlive, out PlayerTarget who)
        {
            who = me;
            int slot = meAlive ? MySlot : -1;
            float best = meAlive ? Flat(me.position - near) : float.MaxValue;
            foreach (var q in Quarries)
            {
                float far = Flat(q.target.position - near);
                if (far < best) (best, slot, who) = (far, q.slot, q.target);
            }
            return slot;
        }

        /// <summary>Guest: creatures here that are part of something the host's running, and what the host knows each by.</summary>
        public readonly Dictionary<int, int> Bodies = new();
        /// <summary>Guest: what this player's done to those, waiting to be sent.</summary>
        public readonly Dictionary<int, float> BodyHits = new();
        readonly Dictionary<int, float> bodyHitAt = new();

        void HitBody(int id, int code, float damage)
        {
            BodyHits[code] = BodyHits.TryGetValue(code, out float had) ? had + damage : damage;
            bodyHitAt[id] = elapsed;
            // Near enough for a health bar, until the host says.
            Health[id] = Mathf.Max(SpawnHealth[id] * 0.001f, Health[id] - damage);
        }

        /// <summary>Guest: the host's word on the health of one of those.</summary>
        public void HeardHealth(int id, float health)
        {
            // What this player's just done may not have got there yet. It isn't put back up for that.
            float more = health - Health[id];
            if (more > 0f && more < SpawnHealth[id] * 0.08f && bodyHitAt.TryGetValue(id, out float at) && elapsed - at < 0.5f) return;
            Health[id] = health;
        }

        /// <summary>Host: a friend's hurt something that's shared. It's been through its armour already, where they are.</summary>
        public void Struck(int slot, int id, float damage)
        {
            if (!pool.IsLive(id) || !(damage > 0f)) return;
            Health[id] -= damage;
            HitFlash[id] = 1f;
            if (Health[id] > 0f) return;
            Attacker = slot;
            Kill(id, byPlayer: true);
            Attacker = 0;
        }

        // Ways round the rocks to each friend, one of them worked out again each time.
        void BuildFriendFlow()
        {
            if (Quarries.Count == 0 || ground == null || Visiting) return;
            var q = Quarries[flowTurn++ % Quarries.Count];
            if (!friendFlow.TryGetValue(q.slot, out var f)) friendFlow[q.slot] = f = new FlowField(ground, cfg.flowFieldRadius);
            f.Build(q.target.position);
        }

        FlowField FlowTo(int slot) => slot == 0 ? flow : friendFlow.TryGetValue(slot, out var f) ? f : null;

        float Bite(int whose, int id, Vector3 from, float damage)
        {
            if (whose == 0) return HitPlayer(id, from, damage, false);
            if (damage > 0f) FriendHits.Add((whose, new PlayerHit { id = id, from = from, damage = damage }));
            return 0f;
        }

        /// <summary>A friend has this one on their tongue, or in their claws, here. They have to keep saying so.</summary>
        public void HoldFor(int slot, int id, int generation, Vector3 at, float seconds)
        {
            if (!Is(id, generation) || Driven[id] || Grabbed[id] && heldBy[id] != slot) return;
            (Grabbed[id], heldBy[id], heldLeft[id], Position[id]) = (true, slot, seconds, at);
            helped[id] |= 1 << slot;
        }

        // True while it's still held.
        bool StillHeld(int id, float dt)
        {
            if (heldBy[id] == 0 || (heldLeft[id] -= dt) > 0f) return true;
            heldBy[id] = 0;
            Grabbed[id] = false;
            return false;
        }

        /// <summary>The number still belongs to the same creature.</summary>
        public bool Is(int id, int generation) => pool.IsLive(id) && (Generation[id] & 0xff) == (generation & 0xff);

        /// <summary>Does what a friend says they did.</summary>
        public void Do(int slot, in Claim c)
        {
            if (c.deed == Deed.Boom)
            {
                Exploded?.Invoke(c.v, c.a);
                return;
            }
            if (!Is(c.id, c.generation) || EchoOf[c.id] >= 0) return;
            Attacker = slot;
            try
            {
                switch (c.deed)
                {
                    case Deed.Damage: Damage(c.id, c.a, c.byPlayer, c.flash, c.pastArmour); break;
                    case Deed.Poison: Poison(c.id, c.a, c.b); break;
                    case Deed.Stun: Stun(c.id, c.a); break;
                    case Deed.Slow: Slow(c.id, c.a, c.b); break;
                    case Deed.Charm: Charm(c.id, c.a, c.b, c.flash); break;
                    case Deed.Throw: Throw(c.id, c.v, c.a, c.b, c.c); break;
                    case Deed.Nudge: Nudge(c.id, c.v); break;
                    // Nothing's too big for a claim, but some things are too big to swallow.
                    case Deed.Kill: if (!Driven[c.id] && Elder[c.id] < 0) Kill(c.id, c.byPlayer, c.swallowed); break;
                }
            }
            finally { Attacker = 0; }
        }

        /// <summary>What there is to tell a friend about this one.</summary>
        public Sighting See(int id) => new()
        {
            id = id, generation = Generation[id], family = Family[id], elder = Elder[id], at = Position[id],
            facing = Mathf.Atan2(Facing[id].x, Facing[id].z) * Mathf.Rad2Deg, health = Mathf.Clamp01(Health[id] / Mathf.Max(0.01f, SpawnHealth[id])), most = SpawnHealth[id],
            scale = Scale[id], burrow = Burrow[id], attack = AttackLeft[id], hop = HopTime[id], fuse = FuseLeft[id], slam = SlamWindup[id],
            awake = Awake[id], lurking = Lurking[id], stunned = StunLeft[id] > 0f, charmed = CharmLeft[id] > 0f, poisoned = PoisonLeft[id] > 0f,
            slowed = slowLeft[id] > 0f, flying = Flying[id], held = Grabbed[id],
        };

        // ---------- echoes ----------

        /// <summary>The host's told us about one of theirs: it appears, or it's moved on.</summary>
        public void Show(in Sighting s)
        {
            if (s.family < 0 || s.family >= families.Length || buried.ContainsKey((s.id, s.generation & 0xff))) return;
            bool known = echoes.TryGetValue(s.id, out int id) && pool.IsLive(id) && EchoOf[id] == s.id;
            if (known && echoGeneration[id] != (s.generation & 0xff)) { Forget(id); known = false; }   // that number's somebody else now
            if (!known)
            {
                id = pool.Allocate();
                if (id < 0) return;
                Family[id] = s.family;
                Clean(id, families[s.family]);
                (EchoOf[id], echoGeneration[id]) = (s.id, s.generation & 0xff);
                echoes[s.id] = id;
                Elder[id] = Territory != null && s.elder >= 0 && s.elder < Territory.elders.Count ? s.elder : -1;

                Position[id] = glideFrom[id] = s.at;
                Facing[id] = Quaternion.Euler(0f, s.facing, 0f) * Vector3.forward;
                Awake[id] = s.awake;
            }
            if (Scale[id] != s.scale)
            {
                Scale[id] = Mathf.Clamp(s.scale, 0.1f, 12f);
                maxRadius = Mathf.Max(maxRadius, Radius(id));
            }
            // It takes as long to get there as it was since the last we heard, so the ones far off, heard of less often, don't stop and start.
            glideStep[id] = known ? Mathf.Clamp(unseen[id] * 1.1f, 0.05f, 0.6f) : 0.1f;
            unseen[id] = 0f;
            SpawnHealth[id] = Mathf.Max(0.01f, s.most);
            Health[id] = Mathf.Max(0.01f, s.health * SpawnHealth[id]);
            wantFacing[id] = Quaternion.Euler(0f, s.facing, 0f) * Vector3.forward;
            glideFrom[id] = (s.at - Position[id]).sqrMagnitude > EchoJump * EchoJump ? s.at : Position[id];
            (glideTo[id], glide[id]) = (s.at, 0f);
            if (s.awake && !Awake[id]) Woke?.Invoke(id);
            (Awake[id], Lurking[id], Flying[id], Burrow[id]) = (s.awake, s.lurking, s.flying, s.burrow);
            (AttackLeft[id], HopTime[id], FuseLeft[id]) = (s.attack, s.hop, s.fuse);
            if (s.slam >= 0f && SlamWindup[id] < 0f && Elder[id] >= 0) SlamStarted?.Invoke(id, Territory.elders[Elder[id]].slamRadius, s.slam);
            SlamWindup[id] = s.slam;
            StunLeft[id] = s.stunned ? SaidLasts : 0f;
            CharmLeft[id] = s.charmed ? SaidLasts : 0f;
            PoisonLeft[id] = s.poisoned ? SaidLasts : 0f;
            (slowLeft[id], slowPace[id]) = (s.slowed ? SaidLasts : 0f, 0.5f);
        }

        /// <summary>One of the host's has died.</summary>
        /// <param name="mine">This player had a hand in it: it feeds them and teaches them, as if they'd killed it alone.</param>
        public void EchoDied(int hostId, int generation, bool mine)
        {
            var key = (hostId, generation & 0xff);
            if (buried.ContainsKey(key)) return;   // swallowed here already
            buried[key] = elapsed;
            if (!echoes.TryGetValue(hostId, out int id) || !pool.IsLive(id) || EchoOf[id] != hostId || echoGeneration[id] != key.Item2) return;
            Die(id, mine ? 1 : 0, false);
        }

        /// <summary>One of the host's bit this player, as the host sees it.</summary>
        public void EchoBit(int hostId, int generation, Vector3 from, float damage)
        {
            if (echoes.TryGetValue(hostId, out int id) && pool.IsLive(id) && EchoOf[id] == hostId && echoGeneration[id] == (generation & 0xff))
                bites.Add(new PlayerHit { id = id, from = from, damage = damage });
        }

        /// <summary>Something went off on somebody else's machine. If it hurts, it hurts whoever's in it on their own.</summary>
        public void EchoBoom(Vector3 at, float radius, float damage, bool slam)
        {
            BlastIsSlam = slam;
            Exploded?.Invoke(at, radius);
            BlastIsSlam = false;
            if (damage > 0f) booms.Add((at, radius, damage));
        }

        /// <summary>The host's world has been built again, or it's not theirs any more: all the echoes go.</summary>
        public void ForgetEchoes()
        {
            for (int k = pool.Count - 1; k >= 0; k--) if (EchoOf[pool.Live[k]] >= 0) Forget(pool.Live[k]);
            echoes.Clear();
            buried.Clear();
            Claims.Clear();
        }

        void Forget(int id)
        {
            if (echoes.TryGetValue(EchoOf[id], out int now) && now == id) echoes.Remove(EchoOf[id]);
            EchoOf[id] = -1;
            pool.Release(id);
        }

        /// <summary>Echoes this player has hold of, for telling the host where they are.</summary>
        public void Held(List<(int id, int generation, Vector3 at)> into)
        {
            into.Clear();
            for (int k = 0; k < pool.Count; k++)
            {
                int id = pool.Live[k];
                if (EchoOf[id] >= 0 && Grabbed[id]) into.Add((EchoOf[id], echoGeneration[id], Position[id]));
            }
        }

        bool Ask(int id, Claim c)
        {
            if (EchoOf[id] < 0) return false;
            (c.id, c.generation) = (EchoOf[id], echoGeneration[id]);
            // A spray does a little, very often. It adds up on the way.
            if (c.deed == Deed.Damage)
                for (int i = Claims.Count - 1; i >= 0 && i >= Claims.Count - 24; i--)
                {
                    var had = Claims[i];
                    if (had.deed != Deed.Damage || had.id != c.id || had.byPlayer != c.byPlayer || had.pastArmour != c.pastArmour) continue;
                    had.a += c.a;
                    had.flash |= c.flash;
                    Claims[i] = had;
                    return true;
                }
            Claims.Add(c);
            return true;
        }

        // Moves an echo towards where it was last heard to be, and carries on with whatever it was doing.
        void Echo(int id, float dt)
        {
            TickFlash(id, dt);
            unseen[id] += dt;
            if (unseen[id] > ForgetAfter && !Grabbed[id]) { pendingForget.Add(id); return; }
            struckAgo[id] += dt;
            if (AttackLeft[id] >= 0f && (AttackLeft[id] -= dt) < 0f) (AttackLeft[id], struckAgo[id]) = (-1f, 0f);
            if (FuseLeft[id] >= 0f) FuseLeft[id] = Mathf.Max(0f, FuseLeft[id] - dt);
            if (SlamWindup[id] >= 0f) SlamWindup[id] = Mathf.Max(0f, SlamWindup[id] - dt);
            if (HopTime[id] >= 0f) HopTime[id] = Mathf.Min(HopTime[id] + dt, families[Family[id]].hopDuration);
            StunLeft[id] = Mathf.Max(0f, StunLeft[id] - dt);
            CharmLeft[id] = Mathf.Max(0f, CharmLeft[id] - dt);
            PoisonLeft[id] = Mathf.Max(0f, PoisonLeft[id] - dt);
            slowLeft[id] = Mathf.Max(0f, slowLeft[id] - dt);
            if (Grabbed[id]) { glideFrom[id] = glideTo[id] = Position[id]; return; }   // it goes where this player's pulling it
            glide[id] = Mathf.Min(glide[id] + dt / glideStep[id], Overrun);
            Position[id] = Vector3.LerpUnclamped(glideFrom[id], glideTo[id], glide[id]);
            Vector3 face = Vector3.Slerp(Facing[id], wantFacing[id], 1f - Mathf.Exp(-14f * dt));
            face.y = 0f;
            if (face.sqrMagnitude > 1e-4f) Facing[id] = face.normalized;
        }

        // The host says it bit us. Whether it did depends on where we are, not on where we were when it did.
        float TakeEchoes(in PlayerTarget me)
        {
            foreach (int id in pendingForget) if (pool.IsLive(id) && EchoOf[id] >= 0) Forget(id);
            pendingForget.Clear();
            float hurt = 0f;
            foreach (var b in bites)
            {
                if (!pool.IsLive(b.id) || StunLeft[b.id] > 0f || Grabbed[b.id]) continue;
                float reach = Radius(b.id) + me.radius + cfg.contactReach + cfg.attackLunge + EchoReach;
                if (Flat(me.position - Position[b.id]) > reach * reach || me.position.y > Position[b.id].y + Radius(b.id) * 2f + 0.3f) continue;
                hurt += HitPlayer(b.id, Position[b.id], b.damage, false);
            }
            bites.Clear();
            foreach (var (at, radius, damage) in booms)
            {
                float reach = radius + me.radius;
                if (Flat(me.position - at) <= reach * reach) hurt += HitPlayer(-1, at, damage, true);
            }
            booms.Clear();
            if (buried.Count > 0)
            {
                buryScratch.Clear();
                foreach (var b in buried) if (elapsed - b.Value > ForgetAfter * 2f) buryScratch.Add(b.Key);
                foreach (var key in buryScratch) buried.Remove(key);
            }
            return hurt;
        }
        // The two machines never quite agree where anybody is. Metres.
        const float EchoReach = 0.5f;
    }
}
