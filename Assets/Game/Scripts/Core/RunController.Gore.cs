using UnityEngine;

namespace Roguelike
{
    /// <summary>Blood in the fight: what bleeds, when and which way. Off with the player's setting.</summary>
    public partial class RunController
    {
        GoreSim gore;
        GoreRenderer goreRenderer;
        /// <summary>Raised when the player is hurt, for blood on the screen. The damage taken.</summary>
        public event System.Action<float> Bled;

        void InitGore()
        {
            var g = config.gore;
            if (g == null) return;
            gore = new GoreSim(g, GroundUnder);
            goreRenderer = new GoreRenderer(gore, materials);

            Bullets.Hit += (at, enemy, secondary) =>
            {
                if (!GameSettings.Gore) return;
                // Out of the back, along the shot, and a little back at the shooter.
                Vector3 along = at - gun.MuzzlePosition;
                int drops = secondary ? g.hitDrops / 2 : g.hitDrops;
                gore.Spray(at, along.normalized + Vector3.up * 0.35f, drops, g.hitSpeed, 0.35f);
                gore.Spray(at, Vector3.up * 0.5f - along.normalized, drops / 3, g.hitSpeed * 0.6f, 0.5f);
            };
            Horde.Killed += (family, at, byPlayer) =>
            {
                if (!GameSettings.Gore || Horde.KillDriven) return;
                float size = Mathf.Clamp(Horde.KillRadius / 0.5f, 0.5f, g.biggest);
                Vector3 middle = at + Vector3.up * Horde.KillRadius;
                // Swallowed whole: it comes apart in Pip's mouth instead.
                if (Horde.KillSwallowed) { BleedFromMouth(g.eatDrops * 2); return; }
                gore.Burst(middle, size, g.killDrops, g.killChunks, g.killSpeed, g.killPool);
                SplashWalls(middle, size);
            };
            Sim.Eating.Eaten += (family, count) => { if (GameSettings.Gore) BleedFromMouth(g.eatDrops); };
            Sim.Health.Damaged += taken =>
            {
                if (!GameSettings.Gore) return;
                Vector3 chest = player.transform.position + Vector3.up * (config.player.capsuleHeight * 0.55f);
                Vector3 away = Horde.PlayerHits.Count > 0 ? chest - Horde.PlayerHits[0].from : Vector3.zero;
                away.y = 0f;
                gore.Spray(chest, away.normalized + Vector3.up * 0.5f, Mathf.Min(g.hurtMaxDrops, Mathf.CeilToInt(taken * g.hurtDropsPerDamage)), g.hitSpeed, 0.45f);
                Bled?.Invoke(taken);
            };
            Sim.Health.Died += () => poolFor = 0f;
        }

        // Where they fell it goes on spreading for a while.
        float poolFor = -1f, poolIn;

        void Pool(float dt)
        {
            if (poolFor < 0f || !Sim.Health.IsDead) { poolFor = -1f; return; }
            var g = config.gore;
            poolFor += dt;
            if (poolFor < g.poolAfter || poolFor > g.poolAfter + g.poolSeconds || (poolIn -= dt) > 0f) return;
            poolIn = 0.12f;
            float grown = (poolFor - g.poolAfter) / g.poolSeconds;
            Vector3 chest = player.transform.position + player.transform.forward * 0.75f + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * (0.45f * grown * Random.value);
            if (GameSettings.Gore && GroundUnder(chest + Vector3.up * 0.3f, out var at, out var normal)) gore.AddStain(at, normal, Mathf.Lerp(0.5f, g.poolWidth, grown) * (0.8f + 0.4f * Random.value));
        }

        /// <summary>A lot of blood in one place, thrown up out of it. For things that happen to bodies.</summary>
        public void Gush(Vector3 at, float size)
        {
            if (GameSettings.Gore && gore != null) gore.Burst(at, size, config.gore.killDrops, config.gore.killChunks / 2, config.gore.killSpeed * 0.7f, 0f);
        }

        // Several bodies' worth, thrown further and further out.
        void BurstGore(Vector3 middle, float size)
        {
            var g = config.gore;
            for (int i = 0; i < 4; i++)
                gore.Burst(middle + Random.insideUnitSphere * (size * 0.4f), g.biggest, g.killDrops * 2, g.killChunks * 2, g.killSpeed * (0.8f + 0.5f * i), g.killPool * (1f + i * 0.5f));
            SplashWalls(middle, g.biggest * 2f);
        }

        void BleedFromMouth(int drops)
        {
            Vector3 out_ = gun.transform.forward;
            gore.Spray(gun.MuzzlePosition - out_ * 0.1f, out_ * 0.5f + Vector3.up * 0.4f, drops, 2.2f, 0.6f, 0.7f);
        }

        // A few rays out from a kill: any wall close by gets a splash.
        void SplashWalls(Vector3 from, float size)
        {
            float reach = config.gore.wallReach * Mathf.Sqrt(size);
            float start = Random.value * 360f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 dir = Quaternion.Euler(-10f, start + i * 90f, 0f) * Vector3.forward;
                if (!Physics.Raycast(from, dir, out var hit, reach, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y > 0.7f) continue;
                if (hit.collider.transform.IsChildOf(player.transform)) continue;
                gore.AddStain(hit.point, hit.normal, Mathf.Lerp(1.3f, 0.5f, hit.distance / reach) * Mathf.Sqrt(size));
            }
        }

        // The creature grid is quick to ask and close enough to tell when a drop is about to land; then one
        // ray finds the real surface, so stains lie on slopes and steps properly.
        bool GroundUnder(Vector3 at, out Vector3 point, out Vector3 normal)
        {
            normal = Vector3.up;
            float height = Horde.Ground != null ? Horde.Ground.Height(at) : 0f;
            point = new Vector3(at.x, height, at.z);
            if (at.y > height + 0.6f) return true;
            if (!Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore) || hit.collider is CharacterController) return true;
            point = hit.point;
            normal = hit.normal;
            return true;
        }

        void TickGore(float dt)
        {
            if (gore == null) return;
            Pool(dt);
            gore.Tick(dt);
        }
        void DrawGore() { if (GameSettings.Gore) goreRenderer?.Render(); }
    }
}
