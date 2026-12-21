using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public struct PlayerTarget
    {
        public Vector3 position;   // feet
        public float radius;
        public float height;
    }

    /// <summary>
    /// Every enemy in the run, stored as flat arrays indexed by slot id. No GameObjects and
    /// no physics: steering toward the player, separation through a spatial grid, hops,
    /// fuses and contact damage. Rendering reads these arrays; it never writes them.
    /// </summary>
    public sealed class HordeSim
    {
        public readonly Vector3[] Position;     // feet
        public readonly Vector3[] Facing;       // unit, XZ
        public readonly float[] Health;
        public readonly int[] Family;
        public readonly float[] HopTime;        // < 0 resting, else seconds into the current hop
        public readonly float[] RestTime;       // seconds until the next hop
        public readonly float[] FuseLeft;       // < 0 not lit
        public readonly float[] ContactCooldown;
        public readonly float[] HitFlash;       // 1 at the moment of a hit, falls to 0
        /// <summary>Held by the tongue: skips its own movement, fuse and contact damage.</summary>
        public readonly bool[] Grabbed;
        /// <summary>Bumped on every spawn, so a stored id can tell if its slot was reused.</summary>
        public readonly int[] Generation;
        /// <summary>Poison damage per second, and seconds of poison left (0 = not poisoned).</summary>
        public readonly float[] PoisonDps;
        public readonly float[] PoisonLeft;
        /// <summary>Hunting the player. Calm creatures (territory residents) wander near Home instead.</summary>
        public readonly bool[] Awake;
        public readonly Vector3[] Home;
        /// <summary>How far from Home it wanders while calm. 0 = no home: it never calms down.</summary>
        public readonly float[] HomeRadius;
        readonly Vector3[] wanderTarget;
        readonly float[] wanderWait, lostFor;

        readonly HordeConfig cfg;
        readonly EnemyFamilyConfig[] families;
        readonly SlotPool pool;
        readonly SpatialGrid grid;
        readonly float arenaHalf;
        readonly System.Random rng;
        readonly float maxRadius;
        readonly List<int> pendingExplode = new();
        readonly List<int> queryScratch = new();
        readonly List<int> pendingPoisonKill = new();
        List<Vector3> pendingAlerts = new(), alertsNow = new();
        float elapsed;

        /// <summary>family index, position, killed by the player (counts as eaten)</summary>
        public event Action<int, Vector3, bool> Killed;
        /// <summary>position, radius</summary>
        public event Action<Vector3, float> Exploded;
        /// <summary>A calm creature just woke up and is coming for the player. Its id.</summary>
        public event Action<int> Woke;

        /// <summary>Sight, alert and wander settings for calm creatures. Null: everything is always awake.</summary>
        public TerritoryConfig Territory { get; set; }

        /// <param name="seedOverride">Replaces the config's random seed, e.g. so a bot can play many different runs.</param>
        public HordeSim(HordeConfig config, IReadOnlyList<EnemyFamilyConfig> familyConfigs, float arenaHalfExtent, int? seedOverride = null)
        {
            cfg = config;
            families = new EnemyFamilyConfig[familyConfigs.Count];
            for (int f = 0; f < families.Length; f++)
            {
                families[f] = familyConfigs[f];
                maxRadius = Mathf.Max(maxRadius, families[f].radius);
            }

            int n = cfg.capacity;
            Position = new Vector3[n];
            Facing = new Vector3[n];
            Health = new float[n];
            Family = new int[n];
            HopTime = new float[n];
            RestTime = new float[n];
            FuseLeft = new float[n];
            ContactCooldown = new float[n];
            HitFlash = new float[n];
            Grabbed = new bool[n];
            Generation = new int[n];
            PoisonDps = new float[n];
            PoisonLeft = new float[n];
            Awake = new bool[n];
            Home = new Vector3[n];
            HomeRadius = new float[n];
            wanderTarget = new Vector3[n];
            wanderWait = new float[n];
            lostFor = new float[n];

            pool = new SlotPool(n);
            arenaHalf = arenaHalfExtent;
            grid = new SpatialGrid(arenaHalfExtent, cfg.gridCellSize, n);
            rng = new System.Random(seedOverride ?? cfg.randomSeed);
        }

        /// <summary>The map's walkable ground, or null for the flat arena at y = 0.</summary>
        public GroundMap Ground
        {
            get => ground;
            set { ground = value; flow = value != null ? new FlowField(value, cfg.flowFieldRadius) : null; flowTimer = 0f; }
        }
        GroundMap ground;
        FlowField flow;
        float flowTimer;

        float GroundHeight(Vector3 p) => Ground != null ? Ground.Height(p) : 0f;

        public int Count => pool.Count;
        public int Capacity => pool.Capacity;
        public int[] Live => pool.Live;
        public float MaxRadius => maxRadius;
        public EnemyFamilyConfig FamilyConfig(int familyIndex) => families[familyIndex];
        public int FamilyCount => families.Length;
        public bool IsAlive(int id) => pool.IsLive(id);
        public float NextRandom() => (float)rng.NextDouble();

        /// <param name="healthMultiplier">Scales the family's max health, e.g. from the spawner's ramp.</param>
        public int Spawn(int familyIndex, Vector3 feet, float healthMultiplier = 1f)
        {
            int id = pool.Allocate();
            if (id < 0) return -1;
            var fam = families[familyIndex];
            Family[id] = familyIndex;
            Vector3 at = ClampToArena(new Vector3(feet.x, 0f, feet.z), fam.radius);
            if (Ground != null && !Ground.Walkable(at) && Ground.TryNearestWalkable(at, 16, out Vector3 near)) at = new Vector3(near.x, 0f, near.z);
            at.y = GroundHeight(at);
            Position[id] = at;
            Facing[id] = Vector3.forward;
            Health[id] = fam.maxHealth * healthMultiplier;
            HopTime[id] = -1f;
            RestTime[id] = fam.hopInterval * NextRandom();   // stagger so hoppers don't sync up
            FuseLeft[id] = -1f;
            ContactCooldown[id] = 0f;
            HitFlash[id] = 0f;
            Grabbed[id] = false;
            PoisonDps[id] = 0f;
            PoisonLeft[id] = 0f;
            Awake[id] = true;
            HomeRadius[id] = 0f;
            lostFor[id] = 0f;
            if (fam.movement == EnemyMovement.Float) Position[id].y += fam.floatHeight;
            Generation[id]++;
            return id;
        }

        /// <summary>
        /// Spawns a calm territory resident: it wanders within homeRadius of home until it sees the
        /// player, hears a fight or gets hurt.
        /// </summary>
        public int SpawnResident(int familyIndex, Vector3 feet, Vector3 home, float homeRadius, float healthMultiplier = 1f)
        {
            int id = Spawn(familyIndex, feet, healthMultiplier);
            if (id < 0) return -1;
            Awake[id] = false;
            Home[id] = new Vector3(home.x, 0f, home.z);
            HomeRadius[id] = Mathf.Max(0.5f, homeRadius);
            wanderTarget[id] = Position[id];
            wanderWait[id] = Territory != null ? Mathf.Lerp(Territory.wanderPauseMin, Territory.wanderPauseMax, NextRandom()) : 1f;
            return id;
        }

        /// <summary>Wakes a calm creature. It wakes its calm neighbours next tick, and they theirs.</summary>
        public void WakeUp(int id)
        {
            if (!pool.IsLive(id) || Awake[id]) return;
            Awake[id] = true;
            lostFor[id] = 0f;
            pendingAlerts.Add(Position[id]);
            Woke?.Invoke(id);
        }

        /// <summary>A loud noise (a shot, a fight): wakes calm creatures within radius.</summary>
        public void Noise(Vector3 at, float radius)
        {
            if (radius <= 0f) return;
            queryScratch.Clear();
            QueryRadius(at, radius, queryScratch);
            foreach (int id in queryScratch) WakeUp(id);
        }

        // Each creature that woke up last tick wakes the calm ones around it, so a den swarms in a
        // ripple rather than all at once.
        void SpreadAlerts()
        {
            if (pendingAlerts.Count == 0 || Territory == null) { pendingAlerts.Clear(); return; }
            (alertsNow, pendingAlerts) = (pendingAlerts, alertsNow);
            pendingAlerts.Clear();
            foreach (var at in alertsNow) Noise(at, Territory.alertRadius);
            alertsNow.Clear();
        }

        bool CanSee(Vector3 from, Vector3 playerFeet)
        {
            if (Ground == null) return true;
            float eye = Territory.eyeHeight;
            return Ground.LineClear(from + Vector3.up * eye, playerFeet + Vector3.up * eye);
        }

        /// <summary>Deals damage after the family's armour multiplier. Returns true if it killed.</summary>
        /// <param name="flash">False for damage over time, so the enemy doesn't pulse every frame.</param>
        public bool Damage(int id, float amount, bool byPlayer, bool flash = true)
        {
            if (!pool.IsLive(id) || amount <= 0f) return false;
            var fam = families[Family[id]];
            Health[id] -= amount * fam.damageTakenMultiplier;
            if (flash) HitFlash[id] = 1f;
            if (byPlayer) WakeUp(id);
            if (Health[id] > 0f) return false;
            Kill(id, byPlayer);
            return true;
        }

        /// <summary>Poisons an enemy. A new dose refreshes the timer and keeps the stronger damage; it doesn't stack.</summary>
        public void Poison(int id, float damagePerSecond, float duration)
        {
            if (!pool.IsLive(id) || damagePerSecond <= 0f || duration <= 0f) return;
            PoisonDps[id] = PoisonLeft[id] > 0f ? Mathf.Max(PoisonDps[id], damagePerSecond) : damagePerSecond;
            PoisonLeft[id] = Mathf.Max(PoisonLeft[id], duration);
        }

        /// <summary>True while the Killed event runs for a creature the gun swallowed whole (the tongue), so it doesn't drop a morsel.</summary>
        public bool KillSwallowed { get; private set; }

        /// <param name="swallowed">The gun ate it whole (the tongue): it's eaten now instead of dropping a morsel.</param>
        public void Kill(int id, bool byPlayer, bool swallowed = false)
        {
            if (!pool.IsLive(id)) return;
            int fam = Family[id];
            Vector3 pos = Position[id];
            pool.Release(id);
            KillSwallowed = swallowed;
            Killed?.Invoke(fam, pos, byPlayer);
            KillSwallowed = false;
        }

        public void Clear() => pool.Clear();

        /// <summary>Centre of the enemy's body, for aiming and hit tests.</summary>
        public Vector3 Center(int id) => Position[id] + Vector3.up * families[Family[id]].radius;

        /// <summary>Nearest live enemy to <paramref name="from"/> within range, or -1.</summary>
        public int FindNearest(Vector3 from, float range)
        {
            int best = -1;
            float bestSq = range * range;
            int[] live = pool.Live;
            for (int k = 0; k < pool.Count; k++)
            {
                int id = live[k];
                if (Grabbed[id]) continue;
                Vector3 d = Position[id] - from;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = id;
                }
            }
            return best;
        }

        /// <summary>
        /// First live enemy body (a sphere at Center) along a ray, between minDistance and maxDistance.
        /// Returns its id and the distance to where the ray enters it, or -1.
        /// </summary>
        public int Raycast(Vector3 origin, Vector3 dir, float minDistance, float maxDistance, out float hitDistance)
        {
            int best = -1;
            hitDistance = maxDistance;
            int[] live = pool.Live;
            for (int k = 0; k < pool.Count; k++)
            {
                int id = live[k];
                if (Grabbed[id]) continue;
                float r = families[Family[id]].radius;
                Vector3 oc = Center(id) - origin;
                float along = Vector3.Dot(oc, dir);
                if (along < minDistance - r || along > hitDistance + r) continue;
                float missSq = oc.sqrMagnitude - along * along;
                if (missSq > r * r) continue;
                float t = along - Mathf.Sqrt(r * r - missSq);
                if (t < minDistance) t = along;   // the ray starts inside it: count its middle
                if (t < minDistance || t >= hitDistance) continue;
                hitDistance = t;
                best = id;
            }
            return best;
        }

        /// <summary>
        /// Adds live enemies whose body overlaps the XZ circle at p to results.
        /// Uses the grid from the last Tick, so it's slightly conservative.
        /// </summary>
        public void QueryRadius(Vector3 p, float radius, List<int> results)
        {
            results.Clear();
            float reach = radius + maxRadius;
            int x0 = grid.CellX(p.x - reach), x1 = grid.CellX(p.x + reach);
            int z0 = grid.CellZ(p.z - reach), z1 = grid.CellZ(p.z + reach);
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                grid.CellRange(cx, cz, out int s, out int e);
                for (int k = s; k < e; k++)
                {
                    int id = grid.Item(k);
                    if (!pool.IsLive(id)) continue;
                    float r = radius + families[Family[id]].radius;
                    Vector3 d = Position[id] - p;
                    d.y = 0f;
                    if (d.sqrMagnitude <= r * r) results.Add(id);
                }
            }
        }

        /// <summary>Damages everything in the radius. Returns damage dealt to the player.</summary>
        public float Explode(Vector3 center, float radius, float enemyDamage, float playerDamage, bool byPlayer, in PlayerTarget player)
        {
            Exploded?.Invoke(center, radius);

            if (enemyDamage > 0f)
            {
                QueryRadius(center, radius, queryScratch);
                foreach (int id in queryScratch) Damage(id, enemyDamage, byPlayer);
            }

            if (playerDamage <= 0f) return 0f;
            Vector3 d = player.position - center;
            d.y = 0f;
            float reach = radius + player.radius;
            return d.sqrMagnitude <= reach * reach ? playerDamage : 0f;
        }

        /// <summary>Advances every enemy. Returns damage dealt to the player this tick.</summary>
        public float Tick(float dt, in PlayerTarget player)
        {
            int[] live = pool.Live;
            int count = pool.Count;
            grid.Build(Position, live, count);

            elapsed += dt;
            float damageToPlayer = 0f;
            if (flow != null && (flowTimer -= dt) <= 0f)
            {
                flow.Build(player.position);
                flowTimer = cfg.flowFieldRefresh;
            }
            pendingExplode.Clear();
            pendingPoisonKill.Clear();
            SpreadAlerts();
            var terr = Territory;

            for (int k = 0; k < count; k++)
            {
                int id = live[k];
                var fam = families[Family[id]];
                if (Grabbed[id])
                {
                    // The tongue moves it; it only keeps its hit flash ticking.
                    HitFlash[id] = cfg.hitFlashDuration > 0f ? Mathf.Max(0f, HitFlash[id] - dt / cfg.hitFlashDuration) : 0f;
                    continue;
                }
                // Poison. Kills wait until after the loop, since killing reorders the live list.
                if (PoisonLeft[id] > 0f)
                {
                    PoisonLeft[id] -= dt;
                    Health[id] -= PoisonDps[id] * Mathf.Min(dt, PoisonLeft[id] + dt) * fam.damageTakenMultiplier;
                    if (Health[id] <= 0f)
                    {
                        pendingPoisonKill.Add(id);
                        continue;
                    }
                }

                Vector3 p = Position[id];

                Vector3 toPlayer = player.position - p;
                toPlayer.y = 0f;
                float dist = toPlayer.magnitude;
                Vector3 dir = dist > 1e-4f ? toPlayer / dist : Vector3.zero;
                // On a map, follow the path around rocks until close; outside the field, head straight in.
                if (flow != null && dist > cfg.flowDirectRange)
                {
                    Vector3 path = flow.Direction(p);
                    if (path != Vector3.zero) dir = path;
                }

                // Calm territory residents: wake on sight, otherwise wander near home. Awake ones with
                // a home calm down again if the player has been far away for a while.
                float pace = 1f;
                if (terr != null)
                {
                    if (!Awake[id] && dist <= terr.sightRange && CanSee(p, player.position)) WakeUp(id);
                    if (!Awake[id])
                    {
                        dir = Wander(id, p, dt);
                        pace = terr.wanderSpeed;
                    }
                    else if (HomeRadius[id] > 0f)
                    {
                        lostFor[id] = dist > terr.loseRange ? lostFor[id] + dt : 0f;
                        if (lostFor[id] >= terr.loseSeconds)
                        {
                            Awake[id] = false;
                            wanderTarget[id] = Home[id];
                            wanderWait[id] = 0f;
                        }
                    }
                }

                // Steering.
                Vector3 desired;
                if (fam.movement == EnemyMovement.Hop)
                {
                    if (HopTime[id] < 0f)
                    {
                        desired = Vector3.zero;
                        RestTime[id] -= dt;
                        // A calm hopper with nowhere to go stays sat.
                        if (RestTime[id] <= 0f && dir != Vector3.zero)
                        {
                            HopTime[id] = 0f;
                            Facing[id] = dir;
                        }
                    }
                    else
                    {
                        desired = Facing[id] * (fam.hopSpeed * pace);
                        HopTime[id] += dt;
                        if (HopTime[id] >= fam.hopDuration)
                        {
                            HopTime[id] = -1f;
                            float jitter = 1f + (NextRandom() * 2f - 1f) * cfg.hopIntervalJitter;
                            RestTime[id] = fam.hopInterval * jitter;
                        }
                    }
                }
                else
                {
                    float speed = fam.moveSpeed * pace * (FuseLeft[id] >= 0f ? fam.fuseMoveMultiplier : 1f);
                    if (Awake[id] && fam.chargeRange > 0f && dist <= fam.chargeRange) speed *= fam.chargeSpeedMultiplier;
                    desired = dir * speed;
                    if (dir != Vector3.zero) Facing[id] = dir;
                }

                Vector3 move = desired + Separation(id, p, fam.radius) * cfg.separationStrength;
                p += move * dt;

                // Keep out of the player's body.
                float touch = fam.radius + player.radius;
                Vector3 fromPlayer = p - player.position;
                fromPlayer.y = 0f;
                float pd = fromPlayer.magnitude;
                if (pd < touch && pd > 1e-4f)
                {
                    p += fromPlayer / pd * (touch - pd);
                    pd = touch;
                }

                p = ClampToArena(p, fam.radius);
                // On a map: no walking into walls or up cliffs, and stand on the ground.
                if (Ground != null) p = Ground.Move(Position[id], p);
                float ground = GroundHeight(p);
                if (fam.movement == EnemyMovement.Float)
                    // Each enemy gets its own bob phase from its id so a swarm doesn't bob in step.
                    p.y = ground + fam.floatHeight + Mathf.Sin((elapsed * fam.bobSpeed + id * 0.618f) * Mathf.PI * 2f) * fam.bobHeight;
                else
                    p.y = ground + (HopTime[id] >= 0f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(HopTime[id] / fam.hopDuration)) * fam.hopHeight : 0f);
                Position[id] = p;

                // Contact damage, skipped while the player is clear above the enemy.
                bool playerAbove = player.position.y > p.y + fam.radius * 2f;
                ContactCooldown[id] = Mathf.Max(0f, ContactCooldown[id] - dt);
                if (fam.contactDamage > 0f && !playerAbove && pd <= touch + cfg.contactReach && ContactCooldown[id] <= 0f)
                {
                    damageToPlayer += fam.contactDamage;
                    ContactCooldown[id] = fam.contactCooldown;
                }

                // Fuse.
                if (fam.explodes)
                {
                    if (FuseLeft[id] < 0f && Awake[id] && pd <= fam.fuseRange) FuseLeft[id] = fam.fuseTime;
                    if (FuseLeft[id] >= 0f)
                    {
                        FuseLeft[id] -= dt;
                        if (FuseLeft[id] <= 0f) pendingExplode.Add(id);
                    }
                }

                HitFlash[id] = cfg.hitFlashDuration > 0f ? Mathf.Max(0f, HitFlash[id] - dt / cfg.hitFlashDuration) : 0f;
            }

            foreach (int id in pendingPoisonKill) Kill(id, byPlayer: true);

            // Explosions run after the loop so removals can't disturb the iteration.
            foreach (int id in pendingExplode)
            {
                if (!pool.IsLive(id)) continue;
                var fam = families[Family[id]];
                Vector3 at = Position[id];
                Kill(id, byPlayer: false);
                damageToPlayer += Explode(at, fam.explosionRadius, fam.explosionEnemyDamage, fam.explosionPlayerDamage, false, player);
            }

            return damageToPlayer;
        }

        // Calm wandering: wait a bit, then stroll to a random spot near home. Zero while waiting.
        Vector3 Wander(int id, Vector3 p, float dt)
        {
            Vector3 to = wanderTarget[id] - p;
            to.y = 0f;
            if (to.sqrMagnitude > 0.5f * 0.5f) return to.normalized;
            wanderWait[id] -= dt;
            if (wanderWait[id] > 0f) return Vector3.zero;
            wanderWait[id] = Mathf.Lerp(Territory.wanderPauseMin, Territory.wanderPauseMax, NextRandom());
            float a = NextRandom() * Mathf.PI * 2f, r = Mathf.Sqrt(NextRandom()) * HomeRadius[id];
            Vector3 next = Home[id] + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            if (Ground == null || Ground.Walkable(next)) wanderTarget[id] = next;
            return Vector3.zero;
        }

        Vector3 Separation(int self, Vector3 p, float radius)
        {
            Vector3 push = Vector3.zero;
            int cx = grid.CellX(p.x), cz = grid.CellZ(p.z);
            int x0 = Mathf.Max(0, cx - 1), x1 = Mathf.Min(grid.Width - 1, cx + 1);
            int z0 = Mathf.Max(0, cz - 1), z1 = Mathf.Min(grid.Height - 1, cz + 1);
            for (int gz = z0; gz <= z1; gz++)
            for (int gx = x0; gx <= x1; gx++)
            {
                grid.CellRange(gx, gz, out int s, out int e);
                for (int k = s; k < e; k++)
                {
                    int other = grid.Item(k);
                    if (other == self) continue;
                    float want = (radius + families[Family[other]].radius) * cfg.separationSpacing;
                    Vector3 d = p - Position[other];
                    d.y = 0f;
                    float sq = d.sqrMagnitude;
                    if (sq >= want * want) continue;
                    if (sq < 1e-8f)
                    {
                        // Exactly stacked: nudge apart in a direction picked from the ids.
                        float a = (self * 2.399f) % (Mathf.PI * 2f);
                        push += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        continue;
                    }
                    float dist = Mathf.Sqrt(sq);
                    push += d / dist * (1f - dist / want);
                }
            }
            return push;
        }

        Vector3 ClampToArena(Vector3 p, float radius)
        {
            float lim = arenaHalf - radius;
            p.x = Mathf.Clamp(p.x, -lim, lim);
            p.z = Mathf.Clamp(p.z, -lim, lim);
            return p;
        }
    }
}
