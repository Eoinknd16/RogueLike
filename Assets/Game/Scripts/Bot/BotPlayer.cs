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

        public BotPlayer(BotStyle botStyle, BotConfig botConfig, PlayerConfig playerConfig, HordeSim hordeSim, float arenaHalfExtent, int seed = 0)
        {
            style = botStyle;
            bot = botConfig;
            pc = playerConfig;
            horde = hordeSim;
            arenaHalf = arenaHalfExtent;
            rng = new System.Random(seed);
        }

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
                wish = PlanEscape(out float nearest);
                dash = nearest <= DashTrigger && dashReady && wish != Vector3.zero;
            }
            if (IsCasual && wish == Vector3.zero) return (Wander(dt) * bot.casualWander, dash);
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
            float lim = arenaHalf - pc.capsuleRadius;
            p.x = Mathf.Clamp(p.x, -lim, lim);
            p.z = Mathf.Clamp(p.z, -lim, lim);
            Position = p;
            if (velocity.sqrMagnitude > 0.01f) Facing = velocity.normalized;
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
                if (home.magnitude > arenaHalf * 0.5f) wanderDir = (wanderDir + home.normalized * 1.5f).normalized;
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
                float dist = Mathf.Max(0.3f, d.magnitude - horde.FamilyConfig(horde.Family[id]).radius);
                nearestDistance = Mathf.Min(nearestDistance, dist);
                away += d.normalized / (dist * dist);
            }

            Vector3 wall = Vector3.zero;
            float inner = arenaHalf - bot.wallMargin;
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
