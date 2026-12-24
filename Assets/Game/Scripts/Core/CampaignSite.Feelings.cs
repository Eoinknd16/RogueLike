using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// What Pip makes of things while he's being carried about: he can't take his eye off an operating table, or the hands of
    /// anybody who works at one, or a flower that somebody isn't wearing any more. It's only ever his eye, his teeth and his
    /// tongue, and it's gone the moment there's a fight.
    /// </summary>
    public partial class CampaignSite
    {
        float afraid, whimperIn, glanceIn = 6f, glanceFor, feltIn;
        Vector3? stares;
        float dreads;

        void Feel(Vector3 feet, float dt)
        {
            var f = cfg.feelings;
            if (f == null || !run.Armed) return;
            // Things don't move much: a look round a few times a second will do.
            if ((feltIn -= dt) <= 0f)
            {
                feltIn = 0.2f;
                (stares, dreads) = run.Horde.FindNearest(feet, f.calmFrom, awakeOnly: true) >= 0 ? (null, 0f) : OnHisMind(feet);
            }
            Vector3? at = stares;
            // Nothing in particular. Now and then he looks up at whoever's carrying him.
            glanceIn -= dt;
            if (at == null && stoodStill > 1.5f && glanceIn <= 0f) (glanceIn, glanceFor) = (Random.Range(f.looksUpEvery.x, f.looksUpEvery.y), f.looksUpFor);
            if ((glanceFor -= dt) > 0f && at == null) at = feet + Vector3.up * 1.35f;
            stoodStill = run.Player.Motor != null && run.Player.Motor.Speed > 0.3f ? 0f : stoodStill + dt;

            afraid = Mathf.MoveTowards(afraid, dreads, dt * (dreads > afraid ? 0.9f : 1.6f));
            run.Gun.Watching = at;
            run.Gun.Fear = afraid;
            whimperIn -= dt;
            if (dreads < f.whimpersAt || afraid < f.whimpersAt || whimperIn > 0f) return;
            whimperIn = Random.Range(f.whimperEvery.x, f.whimperEvery.y);
            PlaySound?.Invoke(f.whimper, run.Gun.transform.position, 1f);
        }
        float stoodStill;

        // What he's looking at, and how much he minds.
        (Vector3?, float) OnHisMind(Vector3 feet)
        {
            var f = cfg.feelings;
            float Near01(Vector3 at, float within) => 1f - Mathf.Clamp01((at - feet).magnitude / Mathf.Max(0.1f, within));
            Vector3 table = TablePosition;
            if ((table - feet).magnitude < f.tableWithin) return (table + Vector3.up * 0.9f, Mathf.Lerp(0.25f, f.tableDread, Near01(table, f.tableWithin) * 1.4f));
            if (cfg.people != null && Person(f.surgeon) is { } surgeon && (surgeon.transform.position - feet).magnitude < f.surgeonWithin)
                return (surgeon.transform.position + surgeon.transform.forward * 0.4f + Vector3.up * 0.95f, f.surgeonDread);
            foreach (var one in fallen) if (one.lies && (one.t.position - feet).magnitude < f.flowerWithin) return (one.t.position, 0f);
            if (hasCamp && Brood > 0 && InCamp(cfg.camp.penAt) is var pen && (pen - feet).magnitude < f.penWithin) return (pen + Vector3.up * 0.3f, 0f);
            if (Speech != null && speaker != null) return (speaker.transform.position + Vector3.up * 1.3f, 0f);
            return (null, 0f);
        }

        void StopFeeling()
        {
            if (run == null || run.Gun == null) return;
            run.Gun.Watching = null;
            run.Gun.Fear = 0f;
        }
    }
}
