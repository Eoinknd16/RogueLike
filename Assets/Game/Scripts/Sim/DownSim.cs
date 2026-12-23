using System;

namespace Roguelike
{
    /// <summary>
    /// Down, but not dead: with friends about, somebody has a while to get you up. Everybody's machine keeps its own
    /// player's, and counts whoever it can see bending over them. Go down again too soon and there's less time.
    /// </summary>
    public sealed class DownSim
    {
        readonly CoopConfig cfg;
        readonly PlayerHealth health;
        float whole;     // the time there was, this time
        int times;
        float sinceUp;

        /// <summary>Seconds left, and how far through being helped up they are, 0 to 1.</summary>
        public float Left { get; private set; }
        public float Left01 => whole > 0f ? Math.Clamp(Left / whole, 0f, 1f) : 0f;
        public float Helped { get; private set; }
        /// <summary>Seconds that nothing lands, after getting up.</summary>
        public float Safe { get; private set; }
        /// <summary>How long they've held the button that says never mind, 0 to 1.</summary>
        public float Giving { get; private set; }

        public DownSim(CoopConfig config, PlayerHealth playerHealth) => (cfg, health) = (config, playerHealth);

        /// <param name="helpers">How many friends are bending over them.</param>
        /// <param name="anybody">There's a friend still standing somewhere.</param>
        /// <param name="givingUp">They're holding the button.</param>
        public void Tick(float dt, int helpers, bool anybody, bool givingUp)
        {
            Safe = Math.Max(0f, Safe - dt);
            if (!health.Down)
            {
                if ((sinceUp += dt) > cfg.downForgets) times = 0;
                (Left, Helped, Giving) = (0f, 0f, 0f);
                return;
            }
            if (Left <= 0f)
            {
                // Only just gone down.
                Left = whole = Math.Max(cfg.downLeast, cfg.downSeconds - cfg.downShorter * times);
                times++;
                sinceUp = 0f;
            }
            Giving = givingUp ? Giving + dt / Math.Max(0.1f, cfg.giveUpSeconds) : 0f;
            // Nobody bleeds out in somebody's arms.
            if (helpers > 0) Helped += dt * (1f + 0.5f * (helpers - 1)) / Math.Max(0.1f, cfg.helpSeconds);
            else
            {
                Helped = Math.Max(0f, Helped - dt * 0.5f);
                Left -= dt;
            }
            if (Helped >= 1f)
            {
                Safe = cfg.helpedSafe;
                health.GetUp(cfg.helpedHealth);
            }
            else if (Left <= 0f || !anybody || Giving >= 1f) health.GiveUp();
            else return;
            (Left, Helped, Giving) = (0f, 0f, 0f);
        }
    }
}
