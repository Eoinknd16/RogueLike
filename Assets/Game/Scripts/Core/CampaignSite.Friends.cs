using Roguelike.Campaign;

namespace Roguelike
{
    /// <summary>What a friend's done to this world, done here too, so nobody has to leave and come back to see it.</summary>
    public partial class CampaignSite
    {
        void Hear(string key, int state)
        {
            int cut = key.IndexOf('/');
            if (cut < 0) return;
            string region = key.Substring(0, cut), what = key.Substring(cut + 1);
            if (HearRegion(region, what)) return;
            if (region == SaltRegion && what == MillFlag) { HearMill(state == MillWalks); return; }
            if (region == "road")
            {
                if (what == PlumeFlag) { foreach (var r in run.Sim.Roads) if (r is PlumeRoad plume && plume.Open != (state == 1)) plume.Hear(state == 1); return; }
                foreach (var r in run.Sim.Roads) if (r.Sight.id == what) r.DoneElsewhere(state == 2);
            }
            else if (region == CampaignSession.VaultRegion) { foreach (var v in vaults) if (v.sim.Room.id == what) v.sim.SolvedElsewhere(); }
            else if (region == CampRegion && what == BasketFlag) { foreach (var r in run.Sim.Roads) if (r is BeltRoad belt) belt.Emptied = state != 0; }
            else if (region == CampRegion && what == HomeFlag && state != 0) ClearNests();
            else if (region == CrownRegion && what == WaterFlag) TurnWater(state != 0);
            else if (key == WorldKey.Of(cfg.region, cfg.vaultId + "_open") && state != 0 && cracked != null) BreakWall();
        }
    }
}
