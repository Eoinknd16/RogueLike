using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>For testing (editor and development builds): somewhere to stand to try each thing there is.</summary>
    public partial class CampaignSite
    {
        /// <summary>A name, and how to get there. Worked out only when it's gone to.</summary>
        public List<(string name, Func<(Vector3 at, float yaw, float pitch)> where)> Stops()
        {
            var stops = new List<(string, Func<(Vector3, float, float)>)>();
            void Add(string name, Vector3 at, float back, Vector3 from) => stops.Add((name, () => Facing(at, back, from)));
            if (board != null) Add("The wanted board", board.position, 3.2f, board.forward);
            foreach (var view in people) Add(view.Who.displayName, view.transform.position, view.Stuck ? 16f : 3.4f, Quaternion.Euler(0f, view.Who.yaw, 0f) * Vector3.forward);
            foreach (var f in fires) Add("A fire", f.transform.position, 3f, Vector3.forward);
            if (hasCamp && cfg.camp != null) Add("The camp's keeps", InCamp(cfg.camp.rackAt), 7f, Vector3.back);
            foreach (var r in run.Sim.Roads)
                if (r is CapsRoad caps && caps.Count > 1) Add("Road: caps", caps.Cap(0), 6f, caps.Cap(0) - caps.Cap(1));
                else if (r is PlumeRoad plume) Add("Road: plume", plume.Grate(0), 9f, -plume.Way);
                else Add("Road: " + r.Sight.id, r.At, r.Sight.kind is RoadKind.Bell or RoadKind.Belt ? 9f : 17f, r.Sight.kind is RoadKind.Mirrors or RoadKind.Choir ? -r.Forward * (r.Sight.kind == RoadKind.Mirrors ? -1f : 1f) : r.Forward);
            if (king != null) Add(cfg.king.displayName, king.Brake, 26f, Vector3.forward);
            if (shepherd != null) Add(cfg.shepherd.displayName, OnGround(new Vector3(cfg.shepherd.glade.x, 0f, cfg.shepherd.glade.y)), 24f, Vector3.right);
            foreach (var s in sails) if (!s.up) { Add("A sail", s.at, 5f, Vector3.forward); break; }
            foreach (var f in listeners) if (!f.ear.picked) { Add("A listening flower", f.ear.at, 9f, Vector3.forward); break; }
            if (pool != null) Add("The sluice wheel", pool.Wheel, 2.4f, Quaternion.Euler(0f, cfg.toad.sluiceYaw, 0f) * Vector3.forward);
            if (toad != null) Add(cfg.toad.displayName, toad.Position, 30f, Vector3.forward);
            if (brassback != null) Add(cfg.brassback.displayName, brassback.Position, 17f, new Vector3(-0.4f, 0f, 1f));
            if (thief != null) Add(cfg.thief.displayName, thief.Bait, 5f, -thief.Bait);
            if (flames.Count > 0) Add("The first socket", flames[0].parent.position, 3f, -flames[0].parent.forward);
            foreach (var d in doors)
            {
                var door = d;
                if (!d.def.locked) Add("Door: " + d.def.displayName, d.front, 0.5f, d.back - d.front);
                // There's no way in yet but this one: the room's there, and nothing's in it.
                else stops.Add(("Test room: " + d.def.displayName, () => (door.inside, Quaternion.LookRotation(Vector3.ProjectOnPlane(door.inside - door.exit, Vector3.up)).eulerAngles.y, 7f)));
            }
            foreach (var l in ledges) { var ledge = l; stops.Add(("Ring: " + l.def.title, () => Under(ledge))); }
            return stops;
        }

        // This far back from something with a clear view of it, as near as can be to the side asked for.
        (Vector3, float, float) Facing(Vector3 at, float back, Vector3 from)
        {
            from.y = 0f;
            from = from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward;
            Vector3 best = OnGround(at + from * back);
            for (int i = 0; i < 24; i++)
            {
                float turn = (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 15f;
                Vector3 p = OnGround(at + Quaternion.Euler(0f, turn, 0f) * from * back);
                if (ground != null && !ground.Walkable(p) || Mathf.Abs(p.y - at.y) > 6f) continue;
                Vector3 eye = p + Vector3.up * 1.6f, to = at + Vector3.up * 1.6f - eye;
                if (back > 4f && Physics.Raycast(eye, to.normalized, to.magnitude * 0.7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                best = p;
                break;
            }
            return (best, Mathf.Atan2(at.x - best.x, at.z - best.z) * Mathf.Rad2Deg, 7f);
        }

        // Somewhere below a ring it can be reached from.
        (Vector3, float, float) Under(Ledge l)
        {
            float reach = cfg.grapple.reach - 3f;
            Vector3 best = OnGround(l.ring);
            float off = float.MaxValue;
            for (int a = 0; a < 72; a++)
                for (float k = 8f; k < reach; k += 2f)
                {
                    float turn = a * Mathf.PI / 36f;
                    Vector3 p = OnGround(l.ring + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * k);
                    if (ground != null && !ground.Walkable(p) || p.y > l.ring.y - 6f) continue;
                    // From further off there's less looking straight up.
                    float far = (l.ring - p).magnitude, miss = Mathf.Abs(far - (reach - 2f));
                    if (far > reach || miss >= off || !Clear(p + Vector3.up * 1.2f, l.ring)) continue;
                    (best, off) = (p, miss);
                }
            Vector3 to = l.ring - best - Vector3.up * 2.4f;
            return (best, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
        }
    }
}
