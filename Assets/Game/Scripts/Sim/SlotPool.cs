namespace Roguelike
{
    /// <summary>
    /// Fixed set of slot ids with O(1) allocate and release, plus a dense list of live ids to iterate.
    /// Releasing swaps the last live id into the hole, so the live list stays packed.
    /// </summary>
    public sealed class SlotPool
    {
        readonly int[] free;
        readonly int[] live;
        readonly int[] slotOf;
        int freeCount;

        public int Capacity { get; }
        public int Count { get; private set; }
        /// <summary>Live ids, packed in [0, Count).</summary>
        public int[] Live => live;

        public SlotPool(int capacity)
        {
            Capacity = capacity;
            free = new int[capacity];
            live = new int[capacity];
            slotOf = new int[capacity];
            for (int i = 0; i < capacity; i++)
            {
                free[i] = capacity - 1 - i;
                slotOf[i] = -1;
            }
            freeCount = capacity;
        }

        public bool IsLive(int id) => id >= 0 && id < Capacity && slotOf[id] >= 0;

        /// <returns>A new id, or -1 if full.</returns>
        public int Allocate()
        {
            if (freeCount == 0) return -1;
            int id = free[--freeCount];
            slotOf[id] = Count;
            live[Count++] = id;
            return id;
        }

        public void Release(int id)
        {
            if (!IsLive(id)) return;
            int slot = slotOf[id];
            int last = live[--Count];
            live[slot] = last;
            slotOf[last] = slot;
            slotOf[id] = -1;
            free[freeCount++] = id;
        }

        public void Clear()
        {
            while (Count > 0) Release(live[Count - 1]);
        }
    }
}
