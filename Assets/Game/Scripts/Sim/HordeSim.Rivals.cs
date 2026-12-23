using System.Collections.Generic;

namespace Roguelike
{
    /// <summary>
    /// Other players who can be hurt (party games). Each has a driven body in here, where they're seen to be, so every
    /// gun and every part works on them the way it does on a creature. What's done to one isn't done here: it's
    /// noted, for telling the machine whose player it is.
    /// </summary>
    public sealed partial class HordeSim
    {
        /// <summary>The bodies here that stand for other players, and whose each is.</summary>
        public readonly Dictionary<int, int> Rivals = new();
        /// <summary>What's been done to them since this was last cleared: by whom, and to whom. Slots.</summary>
        public readonly Dictionary<(int by, int to), float> RivalHits = new();

        /// <summary>A body for another player, this big. It takes hits like a creature of that family, and nothing moves it but Place.</summary>
        public int SpawnRival(int slot, int familyIndex, UnityEngine.Vector3 feet, float radius)
        {
            int id = SpawnDriven(familyIndex, feet, radius / UnityEngine.Mathf.Max(0.05f, families[familyIndex].radius), 1e6f);
            if (id >= 0) Rivals[id] = slot;
            return id;
        }

        public void DropRival(int id)
        {
            Rivals.Remove(id);
            Remove(id);
        }

        void HitRival(int id, int whose, float amount, bool byPlayer, bool flash)
        {
            // Creatures' own blasts reach everybody on their own machines, and nobody hurts themselves.
            int by = Attacker == 0 ? MySlot : Attacker;
            if (!byPlayer || by == whose) return;
            var key = (by, whose);
            RivalHits[key] = RivalHits.TryGetValue(key, out float had) ? had + amount : amount;
            if (flash) HitFlash[id] = 1f;
        }
    }
}
