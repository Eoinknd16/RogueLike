using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The creatures in a party game: how many, which, and when they turn up. Only the host has one.</summary>
    public sealed class PartyHerd
    {
        readonly PartyConfig cfg;
        readonly HordeSim horde;
        readonly PartySim sim;
        readonly Vector3 middle;
        readonly List<EnemyFamilyConfig> families;
        int night, toCome, bigToCome;
        float comeIn, nightFor, every;

        public PartyHerd(PartyConfig config, HordeSim hordeSim, PartySim party, List<EnemyFamilyConfig> all, Vector3 centre) =>
            (cfg, horde, sim, families, middle) = (config, hordeSim, party, all, centre);

        /// <summary>How many creatures are about, not counting anybody's body.</summary>
        public int About
        {
            get
            {
                int n = 0;
                for (int k = 0; k < horde.Count; k++) if (!horde.Driven[horde.Live[k]]) n++;
                return n;
            }
        }

        /// <param name="near">Where everybody is.</param>
        public void Tick(float dt, List<Vector3> near)
        {
            if (sim.Phase != PartyPhase.Playing)
            {
                if (sim.Phase != PartyPhase.Rest) night = 0;
                Clear(bang: false);
                return;
            }
            if (sim.Game == PartyGame.LastCamp) { TickNight(dt, near); return; }
            // It's no fun chasing somebody with nothing after them.
            if (sim.Game == PartyGame.HotPip && sim.Holder < 0) return;
            float want = Mathf.Lerp(cfg.fewAbout, cfg.manyAbout, sim.Gone / cfg.busyBy) + cfg.morePerPlayer * Mathf.Max(0, sim.Seats.Count - 2);
            if ((comeIn -= dt) > 0f || About >= want) return;
            comeIn = cfg.comeEvery;
            Come(sim.Gone / cfg.nightWorth, 1f, near);
        }

        void TickNight(float dt, List<Vector3> near)
        {
            float others = 1f + cfg.perPlayer * Mathf.Max(0, sim.Seats.Count - 1);
            if (night != sim.Night)
            {
                night = sim.Night;
                toCome = Mathf.RoundToInt((cfg.firstNight + cfg.eachNight * (night - 1)) * others);
                bigToCome = night % cfg.bigEvery == 0 ? 1 + night / cfg.moreBigEvery : 0;
                (nightFor, comeIn, every) = (0f, 1.2f, cfg.nightArrives / Mathf.Max(1, toCome));
            }
            nightFor += dt;
            float tougher = 1f + cfg.tougherNightly * (night - 1);
            if (toCome > 0 && (comeIn -= dt) <= 0f && About < cfg.mostAtOnceAlive)
            {
                comeIn = every;
                if (Come(night, tougher, near)) toCome--;
            }
            if (bigToCome > 0 && nightFor > 6f + 9f * (bigToCome - 1) && Big(tougher * others, near)) bigToCome--;
            int left = About + toCome + bigToCome;
            if (sim.ToKill != left) sim.ToKill = left;
            // The sun comes up on whatever's lost its way.
            if (left > 0 && nightFor < cfg.nightArrives + cfg.nightLasts + night * 3f) return;
            Clear(bang: true);
            sim.Dawn();
        }

        // One of whatever comes at this time, from outside. False if there was no room for it.
        bool Come(float when, float tougher, List<Vector3> near)
        {
            float total = 0f;
            foreach (var g in cfg.creatures) if (g.family != null && g.after <= when) total += g.weight;
            if (total <= 0f) return false;
            float roll = horde.NextRandom() * total;
            foreach (var g in cfg.creatures)
            {
                if (g.family == null || g.after > when) continue;
                if ((roll -= g.weight) > 0f) continue;
                int family = families.IndexOf(g.family);
                return family >= 0 && horde.Spawn(family, Outside(near), tougher) >= 0;
            }
            return false;
        }

        bool Big(float tougher, List<Vector3> near)
        {
            var elders = horde.Territory != null ? horde.Territory.elders : null;
            if (elders == null || elders.Count == 0) return true;
            for (int i = 0; i < 12; i++)
            {
                int which = Mathf.Min(elders.Count - 1, (int)(horde.NextRandom() * elders.Count)), family = families.IndexOf(elders[which].family);
                // Only what might have come anyway.
                if (family < 0 || !cfg.creatures.Exists(g => g.family == elders[which].family)) continue;
                int id = horde.SpawnElder(which, family, Outside(near), cfg.bigHealth * tougher);
                if (id < 0) return false;
                horde.HomeRadius[id] = 0f;   // it's come for them, and it isn't going home
                horde.WakeUp(id);
                return true;
            }
            return true;
        }

        Vector3 Outside(List<Vector3> near)
        {
            Vector3 at = middle;
            for (int i = 0; i < 10; i++)
            {
                at = middle + Quaternion.Euler(0f, horde.NextRandom() * 360f, 0f) * Vector3.forward * cfg.creaturesFrom;
                bool clear = horde.Ground == null || horde.Ground.Walkable(at);
                foreach (var p in near) clear &= (p.x - at.x) * (p.x - at.x) + (p.z - at.z) * (p.z - at.z) > cfg.notWithin * cfg.notWithin;
                if (clear) break;
            }
            return at;
        }

        void Clear(bool bang)
        {
            for (int k = horde.Count - 1; k >= 0; k--)
            {
                if (k >= horde.Count) continue;
                int id = horde.Live[k];
                if (horde.Driven[id]) continue;
                if (bang) horde.Kill(id, byPlayer: false);
                else horde.Remove(id);
            }
        }
    }
}
