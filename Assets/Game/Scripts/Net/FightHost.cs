using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>The host's fights, told to everybody, and what everybody does to them, done. One for each world.</summary>
    public sealed class FightHost : IDisposable
    {
        sealed class Said { public int sum; public bool any; public double next; }

        readonly CoopSession session;
        readonly HordeSim horde;
        readonly CoopConfig cfg;
        readonly List<(int key, IShared sim)> shared;
        readonly int world;
        readonly Dictionary<(CoopPlayer, int), Said> said = new();
        readonly Dictionary<int, int> sent = new(), moves = new();
        readonly List<int> bodies = new();
        double due, slow;

        /// <param name="fights">What's shared, and the number each goes by, which has to be the same on every machine.</param>
        /// <param name="worldNumber">Different for each world built, so nobody mixes up the fights of two.</param>
        public FightHost(CoopSession session, HordeSim horde, CoopConfig config, List<(int key, IShared sim)> fights, int worldNumber)
        {
            (this.session, this.horde, cfg, shared, world) = (session, horde, config, fights, worldNumber & 0xff);
            (horde.MySlot, horde.FriendHealth, horde.Strays) = (0, cfg.bossPerFriend, cfg.bossStrays);
            session.HerdHeard += Hear;
        }

        public void Dispose()
        {
            session.HerdHeard -= Hear;
            horde.FriendHealth = 0f;
        }

        /// <summary>Call every frame, after everything's moved.</summary>
        public void Tick(double now)
        {
            if (session.Others.Count == 0) return;
            bool all = now >= due, quiet = now >= slow;
            if (all) due = now + 1.0 / Mathf.Max(1, cfg.herdsPerSecond);
            if (quiet) slow = now + 0.4;
            foreach (var (key, sim) in shared)
            {
                // Another move's told at once. The rest can wait until they're all looked over.
                int nth = sim.Headline.nth;
                bool moved = !moves.TryGetValue(key, out int had) || had != nth;
                // Most of them are miles from anybody, with nothing happening.
                if (!moved && !(sim.Busy ? all : quiet)) continue;
                moves[key] = nth;
                int sum = SimState.Decided(sim);
                Packer pack = null;
                foreach (var p in session.Others)
                {
                    if (!p.Track.Any || p.Track.Newest.Is(PoseFlags.Away)) continue;
                    if (!said.TryGetValue((p, key), out var s)) said[(p, key)] = s = new Said();
                    bool changed = !s.any || s.sum != sum;
                    Vector3 off = p.Track.Newest.at - sim.Middle;
                    bool near = off.x * off.x + off.z * off.z < cfg.fightWithin * cfg.fightWithin;
                    if (!changed && (!near || now < s.next)) continue;
                    (s.any, s.sum, s.next) = (true, sum, now + (sim.Busy ? 1.0 / Mathf.Max(1, cfg.fightsPerSecond) : cfg.quietSeconds));
                    pack ??= Pack(key, sim);
                    session.Post(p, sure: changed);
                }
            }
        }

        Packer Pack(int key, IShared sim)
        {
            sent.TryGetValue(key, out int n);
            sent[key] = ++n;
            var h = sim.Headline;
            var p = session.Word(HerdWord.Fight).Byte(world).UShort(key).UShort(n).Int(h.nth).Byte(h.doing).Byte(h.before).Bool(h.ranOut).Vector(h.at);
            SimState.Bodies(sim, bodies);
            p.Byte(bodies.Count);
            foreach (int id in bodies) p.Float(id >= 0 && horde.IsAlive(id) && horde.Driven[id] ? Mathf.Clamp01(horde.Health[id] / Mathf.Max(0.01f, horde.SpawnHealth[id])) : -1f);
            SimState.Write(p, sim);
            return p;
        }

        void Hear(CoopPlayer p, HerdWord word, Unpacker u)
        {
            if (word == HerdWord.Fresh)
            {
                // They've built their world again, so they know nothing.
                foreach (var s in said) if (s.Key.Item1 == p) s.Value.any = false;
                return;
            }
            if (word != HerdWord.Struck && word != HerdWord.Told || u.Byte() != world) return;
            if (word == HerdWord.Struck)
            {
                while (u.Left > 0)
                {
                    int code = u.UShort();
                    float damage = Mathf.Clamp(u.Float(), 0f, cfg.mostDamage);
                    if (Find(code / FightGuest.MostBodies) is not { } hit) continue;
                    SimState.Bodies(hit, bodies);
                    int which = code % FightGuest.MostBodies;
                    if (which < bodies.Count && bodies[which] is >= 0 and var id && id < horde.Capacity && horde.Driven[id]) horde.Struck(p.Slot, id, damage);
                }
                return;
            }
            int key = u.UShort(), what = u.Byte(), arg = u.Int();
            Vector3 way = u.Vector();
            string text = u.Bool() ? u.Text() : null;
            Find(key)?.Told(p.Slot, what, arg, way, text);
        }

        IShared Find(int key)
        {
            foreach (var (k, sim) in shared) if (k == key) return sim;
            return null;
        }
    }

    /// <summary>A guest's copies of the host's fights, kept in step, and what the guest does to them, sent. One for each world.</summary>
    public sealed class FightGuest : IDisposable
    {
        /// <summary>In any one fight.</summary>
        public const int MostBodies = 32;
        // Heard and not looked at yet. Only the newest matter, if it isn't being looked at at all.
        const int MostWaiting = 12;

        readonly CoopSession session;
        readonly HordeSim horde;
        readonly CoopConfig cfg;
        readonly Func<Vector3, PlayerTarget> body;
        readonly List<(int key, IShared sim)> shared;
        readonly List<Action> unhook = new();
        readonly Dictionary<int, int> newest = new();
        readonly List<int> bodies = new();
        int world = -1;
        readonly HashSet<IShared> hooked = new();   // they come and go, in party games
        bool asked;
        double due;

        public FightGuest(CoopSession session, HordeSim horde, CoopConfig config, Func<Vector3, PlayerTarget> bodyAt, List<(int key, IShared sim)> fights)
        {
            (this.session, this.horde, cfg, body, shared) = (session, horde, config, bodyAt, fights);
            horde.MySlot = session.Me;
            session.HerdHeard += Hear;
        }

        public void Dispose()
        {
            session.HerdHeard -= Hear;
            foreach (var u in unhook) u();
            horde.Quarries.Clear();
            horde.Bodies.Clear();
            horde.BodyHits.Clear();
        }

        /// <summary>Call every frame, after the player's gun and parts have done what they do.</summary>
        public void Tick(double now)
        {
            if (session.Player(0) is not { } host) return;
            if (!asked)
            {
                asked = true;
                session.Word(HerdWord.Fresh);
                session.Post(host, sure: true);
            }
            foreach (var (key, sim) in shared)
            {
                if (!hooked.Add(sim)) continue;
                Action<int, int, Vector3, string> tell = (what, which, way, text) => Say(key, what, which, way, text);
                sim.Tell += tell;
                unhook.Add(() => sim.Tell -= tell);
            }

            horde.Quarries.Clear();
            foreach (var p in session.Others)
                if (HerdHost.Fair(p)) horde.Quarries.Add(new HordeSim.Quarry { slot = p.Slot, target = body(p.Track.At(now, 0f, cfg.guessFor, cfg.jumpMetres).at) });

            horde.Bodies.Clear();
            foreach (var (key, sim) in shared)
            {
                SimState.Bodies(sim, bodies);
                for (int i = 0; i < bodies.Count && i < MostBodies; i++)
                    if (bodies[i] >= 0 && horde.IsAlive(bodies[i]) && horde.Driven[bodies[i]]) horde.Bodies[bodies[i]] = key * MostBodies + i;
            }

            if (now < due || horde.BodyHits.Count == 0) return;
            due = now + 1.0 / Mathf.Max(1, cfg.claimsPerSecond);
            if (world >= 0)
            {
                var p = session.Word(HerdWord.Struck).Byte(world);
                foreach (var (code, damage) in horde.BodyHits) p.UShort(code).Float(damage);
                session.Post(host, sure: true);
            }
            horde.BodyHits.Clear();
        }

        void Say(int key, int what, int which, Vector3 way, string text)
        {
            if (world < 0 || session.Player(0) is not { } host) return;
            session.Word(HerdWord.Told).Byte(world).UShort(key).Byte(what).Int(which).Vector(way).Bool(text != null);
            if (text != null) session.Add(text);
            session.Post(host, sure: true);
        }

        void Hear(CoopPlayer from, HerdWord word, Unpacker u)
        {
            if (word != HerdWord.Fight) return;
            int which = u.Byte(), key = u.UShort(), nth = u.UShort();
            if (which != world)
            {
                newest.Clear();
                world = which;
            }
            // One that's been overtaken.
            if (newest.TryGetValue(key, out int had) && (short)(nth - had) <= 0) return;
            bool first = !newest.ContainsKey(key);
            newest[key] = nth;
            IShared sim = null;
            foreach (var (k, s) in shared) if (k == key) sim = s;
            if (sim == null) return;
            var theirs = new Headline { nth = u.Int(), doing = u.Byte(), before = u.Byte(), ranOut = u.Bool(), at = u.Vector(), first = first };
            var shares = new float[u.Byte()];
            for (int i = 0; i < shares.Length; i++) shares[i] = Mathf.Min(1f, u.Float());
            var rest = u.Rest();
            while (sim.Waiting.Count >= MostWaiting) sim.Waiting.Dequeue();
            sim.Waiting.Enqueue(() =>
            {
                try { sim.Lay(theirs, shares, fresh => SimState.Read(new Unpacker().Open(rest), sim, fresh)); }
                catch (BadMessage e) { Debug.LogWarning($"Co-op: a fight that made no sense ({e.Message})."); }
            });
        }
    }
}
