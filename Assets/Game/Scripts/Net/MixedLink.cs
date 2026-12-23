using System;

namespace Roguelike.Net
{
    /// <summary>A host with two ways in: the network, for friends, and memory, for robots. Either end can be missing.</summary>
    public sealed class MixedLink : ILink
    {
        // Robots' numbers start here, well past any the network gives out.
        const ulong Robots = 1UL << 40;

        readonly ILink net;
        readonly MemoryLink memory;

        public bool Hosting => true;
        public event Action<ulong> Joined;
        public event Action<ulong, string> Left;
        public event Action<ulong, ArraySegment<byte>> Got;

        /// <param name="network">Null: nobody but robots.</param>
        public MixedLink(ILink network, MemoryLink robots)
        {
            (net, memory) = (network, robots);
            if (net != null)
            {
                net.Joined += id => Joined?.Invoke(id);
                net.Left += (id, why) => Left?.Invoke(id, why);
                net.Got += (id, bytes) => Got?.Invoke(id, bytes);
            }
            memory.Joined += id => Joined?.Invoke(id + Robots);
            memory.Left += (id, why) => Left?.Invoke(id + Robots, why);
            memory.Got += (id, bytes) => Got?.Invoke(id + Robots, bytes);
        }

        /// <summary>The other end of a new wire, for a robot.</summary>
        public MemoryLink Robot() => memory.Guest();

        public void Send(ulong to, ArraySegment<byte> message, bool sure)
        {
            if (to >= Robots) memory.Send(to - Robots, message, sure);
            else net?.Send(to, message, sure);
        }

        public void Drop(ulong id, string why)
        {
            if (id >= Robots) memory.Drop(id - Robots, why);
            else net?.Drop(id, why);
        }

        public void Poll(double now)
        {
            net?.Poll(now);
            memory.Poll(now);
        }

        public void Dispose()
        {
            net?.Dispose();
            memory.Dispose();
        }
    }
}
