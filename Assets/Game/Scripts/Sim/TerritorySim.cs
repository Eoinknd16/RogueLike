using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Main mode's living map: each family gets a territory (centres spread as far apart as the map
    /// allows), a few dens inside it, and calm residents in each den. Dens regrow lost residents
    /// while the player is away. Plain C#, seeded from the horde's random numbers.
    /// </summary>
    public sealed class TerritorySim
    {
        public sealed class Den
        {
            public int family;
            public Vector3 center;
            public float radius;
            public int[] ids, generations;
            public float[] regrow;
            /// <summary>How many live there when nobody's frightened. There's room for more.</summary>
            public int lives;
        }

        readonly TerritoryConfig cfg;
        readonly HordeSim horde;
        readonly int[] entryFamily;
        readonly IList<EnemyFamilyConfig> familyList;
        int FamilyIndex(EnemyFamilyConfig f) => familyList.IndexOf(f);
        readonly float halfExtent;
        readonly List<Den> dens = new();
        bool built;

        public IReadOnlyList<Den> Dens => dens;
        /// <summary>Places no random den or territory may touch, set before the first tick (campaign).</summary>
        public List<(Vector3 center, float radius)> KeepClear { get; } = new();
        /// <summary>Random dens and territories stay inside this (x, z), set before the first tick. Null: the whole map.</summary>
        public Rect? Area { get; set; }
        /// <summary>Dens that are always there, set before the first tick (campaign).</summary>
        public List<StarterDen> FixedDens { get; } = new();
        /// <summary>Territory centres after the first tick, and the config entry (family) each belongs to.</summary>
        public Vector3[] Centers { get; private set; } = Array.Empty<Vector3>();
        public int[] CenterEntry { get; private set; } = Array.Empty<int>();
        /// <summary>How many times as many live in each den as usual (campaign).</summary>
        public float Packs { get; set; } = 1f;
        int Room(Den den) => Mathf.Min(den.ids.Length, Mathf.RoundToInt(den.lives * Packs));

        /// <summary>Horde ids of the elders spawned at the start (check IsElder, since slots get reused).</summary>
        public int[] ElderIds { get; private set; } = Array.Empty<int>();

        public TerritorySim(TerritoryConfig config, HordeSim hordeSim, IList<EnemyFamilyConfig> families, float mapHalfExtent)
        {
            cfg = config;
            horde = hordeSim;
            halfExtent = mapHalfExtent;
            familyList = families;
            entryFamily = new int[cfg.entries.Count];
            for (int i = 0; i < entryFamily.Length; i++)
            {
                entryFamily[i] = families.IndexOf(cfg.entries[i].family);
                if (entryFamily[i] < 0) Debug.LogError($"Territory entry {i} uses a family that isn't in GameConfig.families.");
            }
        }

        /// <param name="healthMultiplier">For regrown residents, so dens keep up with the run's ramp.</param>
        public void Tick(float dt, Vector3 playerFeet, float healthMultiplier)
        {
            if (!built) { Build(playerFeet); built = true; }

            var threat = horde.Threat;
            float every = threat != null && threat.refillSeconds > 0f ? threat.refillSeconds : cfg.refillSeconds;
            float minSq = threat != null && threat.refillAway > 0f ? threat.refillAway * threat.refillAway : cfg.refillMinDistance * cfg.refillMinDistance;
            foreach (var den in dens)
            {
                Vector3 d = den.center - playerFeet; d.y = 0f;
                bool away = d.sqrMagnitude >= minSq;
                foreach (var q in horde.Quarries)
                {
                    Vector3 theirs = den.center - q.target.position; theirs.y = 0f;
                    away &= theirs.sqrMagnitude >= minSq;
                }
                for (int i = 0, room = Room(den); i < room; i++)
                {
                    if (Alive(den, i)) continue;
                    den.regrow[i] += dt;
                    if (den.regrow[i] < every || !away) continue;
                    den.regrow[i] = 0f;
                    Populate(den, i, healthMultiplier);
                }
            }
        }

        bool Alive(Den den, int i) =>
            den.ids[i] >= 0 && horde.IsAlive(den.ids[i]) && horde.Generation[den.ids[i]] == den.generations[i];

        void Build(Vector3 start)
        {
            foreach (var f in FixedDens)
            {
                int family = FamilyIndex(f.family);
                if (family < 0) { Debug.LogError("A starter den uses a family that isn't in GameConfig.families."); continue; }
                Vector3 at = f.position;
                if (horde.Ground != null && !horde.Ground.Walkable(at) && horde.Ground.TryNearestWalkable(at, 10, out Vector3 near)) at = near;
                AddDen(family, at, f.radius, f.residents);
            }

            // Territories go round-robin by family, each at the best of a handful of random spots: the
            // one furthest from every territory placed so far. That spreads them evenly over the map.
            int n = entryFamily.Length;
            var centers = new List<Vector3>();
            var owner = new List<int>();
            for (int round = 0; round < cfg.territoriesPerFamily; round++)
            for (int e = 0; e < n; e++)
            {
                if (entryFamily[e] < 0 || cfg.entries[e].dens <= 0) continue;
                Vector3 best = start; float bestScore = -1f;
                for (int t = 0; t < 40; t++)
                {
                    if (!RandomSpot(out Vector3 p)) continue;
                    if (Flat(p - start) < cfg.safeRadius + cfg.territoryRadius * 0.5f) continue;   // not right on top of the start
                    float score = float.MaxValue;
                    foreach (var q in centers) score = Mathf.Min(score, Flat(p - q));
                    if (score > bestScore) { bestScore = score; best = p; }
                }
                if (bestScore < 0f) continue;
                centers.Add(best);
                owner.Add(e);
            }
            Centers = centers.ToArray();
            CenterEntry = owner.ToArray();

            for (int c = 0; c < centers.Count; c++)
            {
                int e = owner[c];
                var entry = cfg.entries[e];
                for (int k = 0; k < entry.dens; k++)
                {
                    if (!PlaceDen(centers[c], start, out Vector3 at)) continue;
                    int residents = Mathf.RoundToInt(Mathf.Lerp(entry.residentsMin, Mathf.Max(entry.residentsMin, entry.residentsMax), horde.NextRandom()));
                    AddDen(entryFamily[e], at, entry.denRadius, residents);
                }
            }

            // Elders: one per entry, in the heart of the furthest of its family's territories, so
            // they're met later in a run. They don't regrow.
            var elderIds = new List<int>();
            for (int i = 0; i < cfg.elders.Count; i++)
            {
                var def = cfg.elders[i];
                int family = def.family != null ? FamilyIndex(def.family) : -1;
                if (family < 0) continue;
                Vector3 lair = default; float far = -1f;
                for (int c = 0; c < centers.Count; c++)
                {
                    if (entryFamily[owner[c]] != family) continue;
                    float d = Flat(centers[c] - start);
                    if (d > far) { far = d; lair = centers[c]; }
                }
                if (far < 0f) continue;
                // Not in anyone else's place: out to its edge, and a bit.
                foreach (var (center, radius) in KeepClear)
                {
                    if (Flat(lair - center) >= radius) continue;
                    Vector3 off = lair - center;
                    off.y = 0f;
                    lair = center + (off.sqrMagnitude > 1f ? off.normalized : Vector3.forward) * (radius + def.guardRadius);
                }
                if (horde.Ground != null && !horde.Ground.Walkable(lair) && horde.Ground.TryNearestWalkable(lair, 20, out Vector3 near)) lair = near;
                int id = horde.SpawnElder(i, family, lair);
                // Every one's the same amount of work, whatever it's made of.
                if (id >= 0 && horde.Threat is { elderTakes: > 0f } t)
                    horde.Health[id] = horde.SpawnHealth[id] = t.elderTakes * horde.FamilyConfig(family).damageTakenMultiplier;
                if (id >= 0) elderIds.Add(id);
            }
            ElderIds = elderIds.ToArray();
        }

        void AddDen(int family, Vector3 at, float radius, int residents)
        {
            if (horde.Threat != null) residents = Mathf.RoundToInt(residents * horde.Threat.packs);
            int most = horde.Threat != null ? Mathf.CeilToInt(residents * horde.Threat.MostPacks) : residents;
            var den = new Den
            {
                family = family, center = at, radius = radius, lives = residents,
                ids = new int[most], generations = new int[most], regrow = new float[most],
            };
            int room = Room(den);
            for (int i = 0; i < most; i++)
            {
                den.ids[i] = -1;
                if (i < room) Populate(den, i, 1f);
                else den.regrow[i] = float.MaxValue;   // they move in as soon as there's reason to, once nobody's looking
            }
            dens.Add(den);
        }

        bool PlaceDen(Vector3 territory, Vector3 start, out Vector3 at)
        {
            for (int t = 0; t < cfg.placementAttempts; t++)
            {
                float a = horde.NextRandom() * Mathf.PI * 2f, r = Mathf.Sqrt(horde.NextRandom()) * cfg.territoryRadius;
                at = territory + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (!OnGround(at) || !InArea(at)) continue;
                if (Flat(at - start) < cfg.safeRadius) continue;
                bool clear = true;
                foreach (var (center, radius) in KeepClear)
                    if (Flat(at - center) < radius) { clear = false; break; }
                foreach (var other in dens)
                    if (Flat(at - other.center) < cfg.minDenSpacing) { clear = false; break; }
                if (clear) return true;
            }
            at = default;
            return false;
        }

        void Populate(Den den, int i, float healthMultiplier)
        {
            Vector3 p = den.center;
            for (int t = 0; t < 8; t++)
            {
                float a = horde.NextRandom() * Mathf.PI * 2f, r = Mathf.Sqrt(horde.NextRandom()) * den.radius;
                Vector3 q = den.center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (OnGround(q)) { p = q; break; }
            }
            int id = horde.SpawnResident(den.family, p, den.center, den.radius, healthMultiplier);
            den.ids[i] = id;
            den.generations[i] = id >= 0 ? horde.Generation[id] : 0;
        }

        bool RandomSpot(out Vector3 p)
        {
            if (horde.Ground != null)
            {
                for (int t = 0; t < 40; t++)
                    if (!horde.Ground.TryRandomWalkable(horde.NextRandom, 200, out p)) return false;
                    else if (InArea(p)) return true;
                p = default;
                return false;
            }
            p = new Vector3((horde.NextRandom() * 2f - 1f) * halfExtent * 0.9f, 0f, (horde.NextRandom() * 2f - 1f) * halfExtent * 0.9f);
            return true;
        }

        bool InArea(Vector3 p) => Area is not { } area || area.Contains(new Vector2(p.x, p.z));

        bool OnGround(Vector3 p) =>
            horde.Ground != null ? horde.Ground.Walkable(p) : Mathf.Abs(p.x) < halfExtent - 1f && Mathf.Abs(p.z) < halfExtent - 1f;

        static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);
    }
}
