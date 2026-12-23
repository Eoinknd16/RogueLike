using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What a friend's gun does on this screen. It's all for show: their shots hurt things on their own machine.</summary>
    public partial class RunController
    {
        // Lobbed things and clouds have no bullet of their own to copy. Metres a second, and metres.
        const float CloudSpeed = 20f, CloudSize = 0.16f, LongestLob = 1.6f;

        // For each kind of gun a friend's fired: the number its bullets are drawn by.
        readonly Dictionary<GunConfig, int> friendBullets = new();
        readonly Dictionary<int, (GunConfig gun, int color)> friendGuns = new();

        public void FriendFired(GunConfig g, Vector3 from, Vector3 at)
        {
            Vector3 way = at - from;
            float far = way.magnitude;
            Vector3 dir = far > 0.05f ? way / far : Vector3.forward;
            if (g.jet != null) { Ink(g.jet, from, dir); return; }
            if (!friendBullets.TryGetValue(g, out int look))
            {
                if (friendBullets.Count == 0) Bullets.Spent += FriendShotOver;
                Color color = g.spores != null ? g.spores.sporeColor : g.bulletColor;
                friendBullets[g] = look = fxRenderer.AddBullets(color, g.bulletStreak, config.gun.bulletCapacity);
                friendGuns[look] = (g, fxRenderer.ColorIndex(color));
            }
            if (g.payload != null || g.spores != null)
            {
                float speed = g.payload != null ? g.payload.speed : CloudSpeed;
                Bullets.FireForShow(from, dir * speed, g.payload != null ? g.payload.radius : CloudSize, Mathf.Min(LongestLob, far / speed), look);
                return;
            }
            float spread = g.spin != null ? g.spin.spread.x : g.spread;
            for (int i = 0; i < Mathf.Max(1, g.pellets); i++)
            {
                Vector3 off = i == 0 || spread <= 0f ? dir : Quaternion.Slerp(Quaternion.LookRotation(dir), Random.rotationUniform, spread / 180f) * Vector3.forward;
                if (i > 0) off = Vector3.RotateTowards(dir, off, spread * Mathf.Deg2Rad, 0f);
                Bullets.FireForShow(from, off * g.bulletSpeed, g.bulletRadius, g.bulletLifetime, look);
            }
        }

        void FriendShotOver(Vector3 at, int look)
        {
            if (!friendGuns.TryGetValue(look, out var f)) return;
            float size = f.gun.payload != null ? f.gun.payload.blastRadius.x * 1.4f : f.gun.spores != null ? 3f : feel != null ? feel.hitSparkSize : 0f;
            if (size > 0f) Fx.Spawn(at, size * 0.3f, size, f.gun.payload != null || f.gun.spores != null ? 0.35f : 0.12f, f.color);
        }
    }
}
