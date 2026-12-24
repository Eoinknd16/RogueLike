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
        int night, toCome, bigToCome, wave, inWave;
        float comeIn, nightFor, side, rainIn, bigIn;

        /// <summary>Whoever everybody's after, them included: they come up round them. Null: from the edge.</summary>
        public Vector3? Prize { get; set; }

        /// <summary>There's a boss tonight, and it's still alive. Null: no boss.</summary>
        public bool? Boss { get; set; }
        bool bossSeen;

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
                (rainIn, bigIn) = (3f, FirstBig);
                Clear(bang: false);
                return;
            }
            Rain(dt, near);
            if (sim.Game == PartyGame.LastCamp) { TickNight(dt, near); return; }
            // It's no fun chasing somebody with nothing after them.
            if (sim.Game == PartyGame.HotPip && sim.Holder < 0) return;
            float busy = Mathf.Clamp01(sim.Gone / cfg.busyBy);
            horde.Bites = Mathf.Lerp(cfg.bitesFrom, cfg.bitesTo, busy) * (sim.T?.bites ?? 1f);
            if (BigEvery > 0f && (bigIn -= dt) <= 0f)
            {
                bigIn = BigEvery;
                if (Big(1f + cfg.perPlayer * Mathf.Max(0, sim.Seats.Count - 1), near)) sim.BigCame();
            }
            float want = (Mathf.Lerp(cfg.fewAbout, cfg.manyAbout, busy) + cfg.morePerPlayer * Mathf.Max(0, sim.Seats.Count - 2)) * (sim.T?.creatures ?? 1f);
            if ((comeIn -= dt) > 0f || About >= Mathf.Min(want, cfg.mostAtOnceAlive)) return;
            comeIn = cfg.comeEvery;
            Come(sim.Gone / cfg.nightWorth, 1f, near, null);
        }

        // Organ Grinder always has something to fight over. The others, if that's what's different about them.
        float BigEvery => sim.T is { bigEvery: > 0f } t ? t.bigEvery : sim.Game == PartyGame.OrganGrinder ? cfg.prizeEvery : 0f;
        float FirstBig => sim.T is { bigEvery: > 0f } t ? t.bigEvery * 0.5f : cfg.prizeFirst;

        void Rain(float dt, List<Vector3> near)
        {
            if (sim.T is not { rainEvery: > 0f } t || (rainIn -= dt) > 0f) return;
            rainIn = t.rainEvery;
            // One where they are, and the rest where they might be going.
            foreach (var p in near)
                for (int i = 0; i < Mathf.Max(1, t.rainDrops); i++)
                {
                    Vector3 off = Quaternion.Euler(0f, horde.NextRandom() * 360f, 0f) * Vector3.forward * (i == 0 ? 0f : 3f + 3f * horde.NextRandom());
                    horde.Rain(p + off, cfg.rainWarns, cfg.rainHurts, cfg.rainWide, new Color(0.72f, 0.9f, 0.18f));
                }
        }

        void TickNight(float dt, List<Vector3> near)
        {
            float others = 1f + cfg.perPlayer * Mathf.Max(0, sim.Seats.Count - 1);
            if (night != sim.Night)
            {
                night = sim.Night;
                bool bossy = sim.BossOn(night);
                bossSeen = false;
                toCome = Mathf.RoundToInt((cfg.firstNight + cfg.eachNight * (night - 1)) * others * sim.MoreTonight * (sim.T?.creatures ?? 1f) * (bossy ? cfg.bossCrowd : 1f)) + sim.Carried;
                bigToCome = night % cfg.bigEvery == 0 && !bossy ? 1 + night / cfg.moreBigEvery : 0;
                (nightFor, comeIn, wave) = (0f, 1.2f, 0);
                inWave = Mathf.CeilToInt(toCome / (float)cfg.waves);
                side = horde.NextRandom() * 360f;
                horde.Bites = (cfg.bitesFirstNight + cfg.bitesNightly * (night - 1)) * (sim.T?.bites ?? 1f);
                bigIn = FirstBig;
            }
            nightFor += dt;
            float tougher = 1f + cfg.tougherNightly * (night - 1);
            if (toCome > 0 && (comeIn -= dt) <= 0f && About < cfg.mostAtOnceAlive)
            {
                // A wave at a time, each from one side, and never the same side twice running.
                if (inWave <= 0)
                {
                    inWave = Mathf.CeilToInt(toCome / (float)Mathf.Max(1, cfg.waves - ++wave));
                    side += 110f + 140f * horde.NextRandom();
                    comeIn = Mathf.Max(0.5f, cfg.nightArrives / cfg.waves * wave - nightFor);
                }
                else
                {
                    comeIn = 0.14f;
                    if (Come(night, tougher, near, side)) { toCome--; inWave--; }
                }
            }
            if (bigToCome > 0 && nightFor > 6f + 9f * (bigToCome - 1) && Big(tougher * others, near)) bigToCome--;
            if (sim.T is { bigEvery: > 0f } t && nightFor < t.bigEvery * 2.2f && (bigIn -= dt) <= 0f && Big(tougher * others, near)) bigIn = t.bigEvery;
            int left = About + toCome + bigToCome;
            if (Boss is { } alive)
            {
                // It's over when the boss is, whatever else is about.
                bossSeen |= alive;
                if (sim.ToKill != left + 1) sim.ToKill = left + 1;
                if (!bossSeen || alive) return;
                Clear(bang: true);
                sim.Dawn();
                return;
            }
            if (sim.ToKill != left) sim.ToKill = left;
            // The sun comes up on whatever's lost its way. Not on anything big: that has to be dealt with.
            if (left > 0 && (bigToCome > 0 || AnyBig() || nightFor < cfg.nightArrives + cfg.nightLasts + night * 3f)) return;
            Clear(bang: true);
            sim.Dawn(left);
        }

        bool AnyBig()
        {
            for (int k = 0; k < horde.Count; k++) if (horde.Elder[horde.Live[k]] >= 0) return true;
            return false;
        }

        // One of whatever comes at this time, from outside. False if there was no room for it.
        bool Come(float when, float tougher, List<Vector3> near, float? from)
        {
            var t = sim.T;
            tougher *= t?.tough ?? 1f;
            if (t != null && t.only.Count > 0)
            {
                int one = families.IndexOf(t.only[Mathf.Min(t.only.Count - 1, (int)(horde.NextRandom() * t.only.Count))]);
                return one >= 0 && Put(one, tougher, near, from);
            }
            float total = 0f;
            foreach (var g in cfg.creatures) if (g.family != null && g.after <= when) total += g.weight;
            if (total <= 0f) return false;
            float roll = horde.NextRandom() * total;
            foreach (var g in cfg.creatures)
            {
                if (g.family == null || g.after > when) continue;
                if ((roll -= g.weight) > 0f) continue;
                int family = families.IndexOf(g.family);
                return family >= 0 && Put(family, tougher, near, from);
            }
            return false;
        }

        bool Put(int family, float tougher, List<Vector3> near, float? from)
        {
            int id = horde.Spawn(family, Outside(near, from), tougher);
            if (id < 0) return false;
            if (sim.T is { } t && !Mathf.Approximately(t.size, 1f)) horde.Grow(id, t.size);
            return true;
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
                int id = horde.SpawnElder(which, family, Outside(near, null), cfg.bigHealth * tougher);
                if (id < 0) return false;
                horde.HomeRadius[id] = 0f;   // it's come for them, and it isn't going home
                horde.WakeUp(id);
                return true;
            }
            return true;
        }

        /// <param name="from">Which side, degrees. Null: any.</param>
        Vector3 Outside(List<Vector3> near, float? from)
        {
            Vector3 at = middle;
            float edge = sim.Edge;
            for (int i = 0; i < 14; i++)
            {
                float turn = from is { } one ? one + (horde.NextRandom() - 0.5f) * cfg.waveArc : horde.NextRandom() * 360f;
                bool round = Prize != null && i < 9;
                at = (round ? Prize.Value : middle) + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (round ? Mathf.Lerp(cfg.comeRound.x, cfg.comeRound.y, horde.NextRandom()) : Mathf.Min(cfg.creaturesFrom, edge - 2f));
                bool clear = (horde.Ground == null || horde.Ground.Walkable(at)) && new Vector2(at.x - middle.x, at.z - middle.z).magnitude < edge;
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
