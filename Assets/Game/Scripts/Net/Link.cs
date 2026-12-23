using System;
using System.Collections.Generic;

namespace Roguelike.Net
{
    /// <summary>
    /// A way of getting bytes to other people's machines. The game only ever talks to this, so what's behind it can
    /// change: Netcode over the network now, Steam later, or nothing but memory in a test.
    /// </summary>
    public interface ILink : IDisposable
    {
        bool Hosting { get; }
        /// <summary>Somebody's connected. For a guest that's the host, and its id is always 0.</summary>
        event Action<ulong> Joined;
        /// <summary>Somebody's gone, and why, if they said.</summary>
        event Action<ulong, string> Left;
        /// <summary>The bytes are only good until this returns.</summary>
        event Action<ulong, ArraySegment<byte>> Got;

        /// <param name="sure">True: it gets there, in order. False: it might not, and an old one never comes after a new one.</param>
        void Send(ulong to, ArraySegment<byte> message, bool sure);
        /// <summary>Host: shows somebody the door.</summary>
        void Drop(ulong id, string why);
        /// <summary>Call every frame.</summary>
        void Poll(double now);
    }

    /// <summary>
    /// Pretend connections in one program, as slow and as leaky as you like. For the tests, and for the robot friend.
    /// </summary>
    public sealed class MemoryLink : ILink
    {
        readonly struct Letter
        {
            public readonly double due;
            public readonly ulong from;
            public readonly byte[] bytes;
            public Letter(double due, ulong from, byte[] bytes) => (this.due, this.from, this.bytes) = (due, from, bytes);
        }

        // One other end, as this end sees it.
        sealed class Wire
        {
            public ulong id, mine;   // what it's called here, and what this end's called there
            public MemoryLink end;
            public double lastSure, lastLoose;
            public bool met, cut;
            public string why = "";
        }

        readonly List<Wire> wires = new();
        readonly List<Letter> inbox = new();
        readonly System.Random rng;
        readonly float lag, uneven, loss;
        double now;
        ulong nextId = 1;

        public bool Hosting { get; }
        public event Action<ulong> Joined;
        public event Action<ulong, string> Left;
        public event Action<ulong, ArraySegment<byte>> Got;
        /// <summary>Bytes sent from this end so far, and the largest single message.</summary>
        public long Sent { get; private set; }
        public int Largest { get; private set; }

        MemoryLink(bool hosting, float lag, float uneven, float loss, int seed)
        {
            Hosting = hosting;
            (this.lag, this.uneven, this.loss) = (lag, uneven, loss);
            rng = new System.Random(seed);
        }

        /// <param name="lag">Seconds each way, and how much more it can be, at random.</param>
        /// <param name="loss">Share of the messages that needn't arrive that don't.</param>
        public static MemoryLink Host(float lag = 0f, float uneven = 0f, float loss = 0f, int seed = 1) => new(true, lag, uneven, loss, seed);

        /// <summary>Host's end: a new guest, connected to it.</summary>
        public MemoryLink Guest()
        {
            var guest = new MemoryLink(false, lag, uneven, loss, (int)nextId + 100);
            guest.wires.Add(new Wire { id = 0, mine = nextId, end = this });
            wires.Add(new Wire { id = nextId++, mine = 0, end = guest });
            return guest;
        }

        public void Send(ulong to, ArraySegment<byte> message, bool sure)
        {
            var w = wires.Find(x => x.id == to);
            if (w == null || w.cut) return;
            Sent += message.Count;
            Largest = Math.Max(Largest, message.Count);
            if (!sure && rng.NextDouble() < loss) return;
            double due = now + lag + rng.NextDouble() * uneven;
            // Never out of order: a sure one waits for the one before, and a loose one that's been overtaken is lost.
            if (sure) w.lastSure = due = Math.Max(due, w.lastSure);
            else if (due < w.lastLoose) return;
            else w.lastLoose = due;
            var copy = new byte[message.Count];
            Buffer.BlockCopy(message.Array, message.Offset, copy, 0, message.Count);
            w.end.inbox.Add(new Letter(due, w.mine, copy));
        }

        public void Drop(ulong id, string why)
        {
            if (wires.Find(x => x.id == id) is { } w) Cut(w, why);
        }

        static void Cut(Wire w, string why)
        {
            w.cut = true;
            if (w.end.wires.Find(x => x.id == w.mine) is { cut: false } theirs) (theirs.cut, theirs.why) = (true, why);
        }

        public void Poll(double time)
        {
            now = time;
            for (int i = 0; i < wires.Count; i++)
                if (!wires[i].met) { wires[i].met = true; Joined?.Invoke(wires[i].id); }
            for (int i = 0; i < inbox.Count; i++)
            {
                if (inbox[i].due > time) continue;
                var letter = inbox[i];
                inbox.RemoveAt(i--);
                Got?.Invoke(letter.from, new ArraySegment<byte>(letter.bytes));
            }
            for (int i = wires.Count - 1; i >= 0; i--)
            {
                if (i >= wires.Count || !wires[i].cut) continue;
                var w = wires[i];
                wires.RemoveAt(i);
                Left?.Invoke(w.id, w.why);
            }
        }

        public void Dispose()
        {
            foreach (var w in wires) Cut(w, "");
        }
    }
}
