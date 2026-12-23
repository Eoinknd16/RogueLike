using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The way in to the Crown: a wheel that fills the Mother Toad's arena, once there's a pump running to fill it from.
    /// It's a choice, not an upgrade: rafts for her tongue to stick in, against waves and wet feet.
    /// </summary>
    public partial class CampaignSite
    {
        const string CrownRegion = "crown", WaterFlag = "water";
        CrownPool pool;

        void InitCrown()
        {
            var t = cfg.toad;
            if (t == null || run.Map == null || !t.kerb.IsSet || !t.sluice.IsSet || !run.Map.TryMarker(t.marker, out var at)) return;
            Vector3 middle = OnGround(at), sluice = OnGround(middle + new Vector3(t.sluiceAt.x, 0f, t.sluiceAt.y));
            bool full = session.GetFlag(CrownRegion, WaterFlag) != 0;
            toad?.Flood(full);
            pool = CrownPool.Build(t, toad, run, mats, transform, middle, sluice, full);
            pool.Gushed += p => PlaySound?.Invoke(t.gush, p, 1f);
            Block(sluice, 0.9f, 0.5f, sluice.y + 2.2f);
        }

        // Something's pumping, up at the aqueduct.
        bool PumpRuns
        {
            get
            {
                foreach (var r in run.Sim.Roads) if (r is PumpRoad { Running: true }) return true;
                return false;
            }
        }

        void Wade(Vector3 feet) => run.WadePace = pool != null && pool.Wet(feet) ? cfg.toad.wade : 1f;

        // True when the wheel has the prompt.
        // A friend's been at the wheel.
        void TurnWater(bool on)
        {
            if (pool == null || pool.Full == on) return;
            pool.Full = on;
            PlaySound?.Invoke(cfg.toad.gush, pool.Wheel, on ? 1f : 0.7f);
            Announced?.Invoke(on ? cfg.toad.floodTitle : cfg.toad.drainTitle, on ? cfg.toad.floodLine : cfg.toad.drainLine);
        }

        bool UseSluice(Vector3 feet)
        {
            if (pool == null || !Near(feet, new Vector3(pool.Wheel.x, feet.y, pool.Wheel.z), cfg.toad.sluiceReach)) return false;
            var t = cfg.toad;
            bool busy = toad is { Fighting: true };
            if (busy || !pool.Full && !PumpRuns)
            {
                Prompt = busy ? t.sluiceBusy : t.sluiceDry;
                PromptBlocked = true;
                return true;
            }
            Prompt = pool.Full ? t.sluiceOut : t.sluiceIn;
            if (!input.InteractPressed) return true;
            pool.Full = !pool.Full;
            toad?.Flood(pool.Full);
            session.SetFlag(CrownRegion, WaterFlag, pool.Full ? 1 : 0);
            session.Save();
            PlaySound?.Invoke(t.gush, pool.Wheel, pool.Full ? 1f : 0.7f);
            if (toad is { Alive: true }) Announced?.Invoke(pool.Full ? t.floodTitle : t.drainTitle, pool.Full ? t.floodLine : t.drainLine);
            return true;
        }
    }
}
