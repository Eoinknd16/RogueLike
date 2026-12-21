using UnityEngine;

namespace Roguelike
{
    public enum BotStyle
    {
        /// <summary>Stands in the middle of the arena. The worst-case baseline.</summary>
        Idle,
        /// <summary>Runs away from nearby enemies, circling, and dashes out of trouble.</summary>
        Kite,
        /// <summary>Wanders, only reacts to enemies that are close, reacts slowly and dashes late.</summary>
        Casual,
        /// <summary>Main mode on a map: heads for the nearest den it hasn't visited, kiting away whenever creatures get close.</summary>
        Explore,
    }

    /// <summary>
    /// A stand-in for the player in headless runs: a point that moves at the player's run speed,
    /// dashes on the player's cooldown and stays inside the arena. No jumping.
    /// </summary>
    public sealed class BotPlayer
    {
        readonly BotConfig bot;
        readonly PlayerConfig pc;
        readonly HordeSim horde;
        readonly float arenaHalf;
        readonly BotStyle style;
        readonly System.Collections.Generic.List<int> near = new();

        Vector3 wish;
        float replanIn;
        float dashLeft, dashCooldownLeft;
        Vector3 dashDir;
        Vector3 wanderDir;
        float wanderLeft;
        readonly System.Random rng;

        bool IsCasual => style == BotStyle.Casual;
        float DangerRadius => IsCasual ? bot.casualDangerRadius : bot.dangerRadius;
        float ReactionTime => IsCasual ? bot.casualReactionTime : bot.reactionTime;
        float DashTrigger => IsCasual ? bot.casualDashTriggerDistance : bot.dashTriggerDistance;

        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public int Dashes { get; private set; }
        /// <summary>Explore only: the dens to visit. Without them (or a map) Explore just wanders.</summary>
        public TerritorySim Territory { get; set; }
        /// <summary>Morsels to go and eat when it's safe. Null: kills are eaten straight away.</summary>
        public MorselSim Morsels { get; set; }
        /// <summary>Explore only: dens reached so far.</summary>
        public int DensVisited => visited.Count;

        FlowField route;
        int routeDen = -1;
        readonly System.Collections.Generic.HashSet<int> visited = new();

        public BotPlayer(BotStyle botStyle, BotConfig botConfig, PlayerConfig playerConfig, HordeSim hordeSim, float arenaHalfExtent, int seed = 0)
        {
            style = botStyle;
            bot = botConfig;
            pc = playerConfig;
            horde = hordeSim;
            arenaHalf = arenaHalfExtent;
            rng = new System.Random(seed);
        }

        /// <summary>Puts the bot somewhere, e.g. the map's start.</summary>
        public void Place(Vector3 position) => Position = position;

        /// <summary>Where the gun's mouth would be, from the gun's hold offset.</summary>
        public Vector3 Muzzle(GunConfig gun)
        {
            Vector3 right = Vector3.Cross(Vector3.up, Facing);
            return Position + Vector3.up * gun.holdOffset.y + Facing * gun.holdOffset.z + right * gun.holdOffset.x;
        }

        /// <summary>
        /// The bot's decision for this frame, from where the player stands: a move direction (length up to 1,
        /// as a share of run speed) and whether to dash now. Used headless by <see cref="Tick"/> and live as
        /// the debug autopilot.
        /// </summary>
        public (Vector3 move, bool dash) Steer(float dt, Vector3 position, bool dashReady)
        {
            Position = position;
            if (style == BotStyle.Idle) return (Vector3.zero, false);

            bool dash = false;
            replanIn -= dt;
            if (replanIn <= 0f)
            {
                replanIn = ReactionTime;
                wish = AroundRocks(PlanEscape(out float nearest));
                dash = nearest <= DashTrigger && dashReady && wish != Vector3.zero;
            }
            // Safe: go and eat the nearest morsel, if one is close enough.
            if (wish == Vector3.zero && NearestMorsel(out Vector3 toMorsel)) return (AroundRocks(toMorsel), dash);
            if (IsCasual && wish == Vector3.zero) return (AroundRocks(Wander(dt) * bot.casualWander), dash);
            if (style == BotStyle.Explore && wish == Vector3.zero) return (Explore(dt), dash);
            return (wish, dash);
        }

        public void Tick(float dt, bool alive)
        {
            if (!alive || style == BotStyle.Idle) return;

            dashCooldownLeft = Mathf.Max(0f, dashCooldownLeft - dt);
            var (move, dash) = Steer(dt, Position, dashCooldownLeft <= 0f);
            if (dash)
            {
                dashDir = move.normalized;
                dashLeft = pc.dashDuration;
                dashCooldownLeft = pc.dashCooldown;
                Dashes++;
            }

            Vector3 velocity;
            if (dashLeft > 0f)
            {
                dashLeft -= dt;
                velocity = dashDir * pc.dashSpeed;
            }
            else
            {
                velocity = move * pc.moveSpeed;
            }

            Vector3 p = Position + velocity * dt;
            if (horde.Ground != null)
            {
                p = horde.Ground.Move(Position, p);
                p.y = horde.Ground.Height(p);   // stand on the ground, or the gun ends up inside hills
            }
            float lim = arenaHalf - pc.capsuleRadius;
            p.x = Mathf.Clamp(p.x, -lim, lim);
            p.z = Mathf.Clamp(p.z, -lim, lim);
            Position = p;
            if (velocity.sqrMagnitude > 0.01f) Facing = velocity.normalized;
        }

        /// <summary>
        /// On a map, the walkable direction closest to dir: probes a few metres ahead in 16 directions
        /// and keeps the best-matching one that's open, so the bot steers around rocks and cliff edges
        /// instead of running into them. Unchanged on the flat arena or when everything is blocked.
        /// </summary>
        Vector3 AroundRocks(Vector3 dir)
        {
            var g = horde.Ground;
            if (g == null || dir.sqrMagnitude < 1e-6f) return dir;
            Vector3 best = dir; float bestDot = -2f;
            float baseAngle = Mathf.Atan2(dir.z, dir.x);
            for (int i = 0; i < 16; i++)
            {
                float a = baseAngle + i * Mathf.PI * 2f / 16f;
                var c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float dot = Vector3.Dot(c, dir.normalized);
                if (dot <= bestDot) continue;
                if (!g.Walkable(Position + c * 1.5f) || !g.Walkable(Position + c * bot.mapProbe)) continue;
                bestDot = dot;
                best = c * dir.magnitude;
            }
            return best;
        }

        // Heads for the nearest unvisited den along a path around the rocks. A den counts as visited
        // once the bot gets within its sight, which wakes it.
        Vector3 Explore(float dt)
        {
            var g = horde.Ground;
            if (Territory == null || g == null || Territory.Dens.Count == 0) return AroundRocks(Wander(dt));
            if (routeDen >= 0)
            {
                Vector3 to = Territory.Dens[routeDen].center - Position; to.y = 0f;
                if (to.magnitude < bot.exploreVisitDistance) { visited.Add(routeDen); routeDen = -1; }
            }
            if (routeDen < 0)
            {
                float best = float.MaxValue;
                for (int i = 0; i < Territory.Dens.Count; i++)
                {
                    if (visited.Contains(i)) continue;
                    Vector3 d = Territory.Dens[i].center - Position; d.y = 0f;
                    if (d.sqrMagnitude < best) { best = d.sqrMagnitude; routeDen = i; }
                }
                if (routeDen < 0) return AroundRocks(Wander(dt));   // seen every den
                route ??= new FlowField(g, bot.exploreRouteRadius);
                route.Build(Territory.Dens[routeDen].center);
            }
            Vector3 dir = route.Direction(Position);
            if (dir == Vector3.zero)
            {
                dir = Territory.Dens[routeDen].center - Position; dir.y = 0f;
                dir = AroundRocks(dir.normalized);
            }
            return dir;
        }

        bool NearestMorsel(out Vector3 dir)
        {
            dir = Vector3.zero;
            if (Morsels == null) return false;
            float best = bot.morselSeekRadius * bot.morselSeekRadius;
            for (int k = 0; k < Morsels.Count; k++)
            {
                Vector3 d = Morsels.Position[Morsels.Live[k]] - Position; d.y = 0f;
                if (d.sqrMagnitude < best) { best = d.sqrMagnitude; dir = d; }
            }
            if (dir == Vector3.zero) return false;
            dir = dir.normalized;
            return true;
        }

        /// <summary>Strolls in a direction for a few seconds, then picks another, drifting back from the walls.</summary>
        Vector3 Wander(float dt)
        {
            wanderLeft -= dt;
            if (wanderLeft <= 0f || wanderDir == Vector3.zero)
            {
                wanderLeft = 2f + 3f * (float)rng.NextDouble();
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                wanderDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // Lean toward the middle so it doesn't live against a wall.
                Vector3 home = -Position;
                home.y = 0f;
                if (horde.Ground == null && home.magnitude > arenaHalf * 0.5f) wanderDir = (wanderDir + home.normalized * 1.5f).normalized;
            }
            return wanderDir;
        }

        /// <summary>Unit direction away from nearby enemies and walls, or zero when it's safe to stand.</summary>
        Vector3 PlanEscape(out float nearestDistance)
        {
            nearestDistance = float.MaxValue;
            Vector3 away = Vector3.zero;
            horde.QueryRadius(Position, DangerRadius, near);
            foreach (int id in near)
            {
                Vector3 d = Position - horde.Position[id];
                d.y = 0f;
                float dist = Mathf.Max(0.3f, d.magnitude - horde.Radius(id));
                nearestDistance = Mathf.Min(nearestDistance, dist);
                away += d.normalized / (dist * dist);
            }

            Vector3 wall = Vector3.zero;
            float inner = horde.Ground != null ? float.MaxValue : arenaHalf - bot.wallMargin;   // a map's rocks are handled by AroundRocks
            if (Position.x > inner) wall.x -= (Position.x - inner) / bot.wallMargin;
            if (Position.x < -inner) wall.x += (-inner - Position.x) / bot.wallMargin;
            if (Position.z > inner) wall.z -= (Position.z - inner) / bot.wallMargin;
            if (Position.z < -inner) wall.z += (-inner - Position.z) / bot.wallMargin;

            if (away.sqrMagnitude < 1e-6f && wall == Vector3.zero) return Vector3.zero;

            Vector3 dir = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.zero;
            dir += wall * bot.wallWeight;
            // Circle a little so the bot slides around the horde rather than backing straight into a corner.
            dir += Vector3.Cross(Vector3.up, dir).normalized * (dir.magnitude * bot.circleBias);
            dir.y = 0f;
            return dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.zero;
        }
    }
}
