using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Roguelike.Campaign;
using Roguelike.Net;
using UnityEngine;
using Pose = Roguelike.Net.Pose;

namespace Roguelike
{
    /// <summary>
    /// Playing the campaign with friends, as the running game sees it. Outlives the world, which is rebuilt every time
    /// somebody dies or goes to the practice range; <see cref="Bind"/> hands it each new one.
    /// </summary>
    [DefaultExecutionOrder(50)]   // after the player's moved, before anybody's posed
    public sealed class Coop : MonoBehaviour
    {
        public static Coop Current { get; private set; }
        /// <summary>Somebody else is in this world, so nothing may stop time.</summary>
        public static bool Together => Current != null && Current.session != null && Current.session.Others.Count > 0;

        /// <summary>This player's just been got up, so nothing lands for a moment.</summary>
        public static bool JustUp => Current != null && Current.down is { Safe: > 0f };
        /// <summary>The state this player's in when they're on the ground, or null.</summary>
        public DownSim Down => run != null && run.PlayerHealth.Down ? down : null;
        /// <summary>A friend who's down, near enough to be got up.</summary>
        public FriendView ToHelp { get; private set; }
        /// <summary>Whoever's getting this player up, or null.</summary>
        public FriendView Helper { get; private set; }

        GameConfig config;
        CoopConfig cfg;
        MaterialFactory mats;
        GameAudio sound;
        Action enter;
        Action<string> thrownOut;
        CoopSession session;
        CampaignSession told;     // whose changes to the world are being passed on
        RobotFriend robot;
        MemoryLink pretend;
        int robots;
        RunController run;
        Transform world;
        readonly List<FriendView> friends = new();
        HerdHost herdHost;
        HerdGuest herdGuest;
        FightHost fightHost;
        FightGuest fightGuest;
        static int worlds;
        DownSim down;
        bool ranInBackground;
        double lookDue;

        public CoopConfig Config => cfg;
        public IReadOnlyList<FriendView> Friends => friends;
        public bool Hosting => session is { Hosting: true };
        /// <summary>In somebody else's world.</summary>
        public bool Visiting => session is { Hosting: false, In: true };
        /// <summary>Waiting to be let in, or finding the way there.</summary>
        public bool Knocking => way != null || session is { Hosting: false, In: false };
        /// <summary>The code for this game, and whether the router's letting friends in. Null: not open.</summary>
        public FrontDoor Door { get; private set; }
        Task<string> way;
        int wayPort;
        public bool WithRobot => robot != null;
        public int Players => session == null ? 1 : session.Others.Count + 1;
        /// <summary>The last thing that happened, and when (unscaled).</summary>
        public string News { get; private set; }
        public float NewsAt { get; private set; } = -100f;
        /// <summary>What to tell a friend to type, and the name of the network it's on. The first is for the same house.</summary>
        public IReadOnlyList<(string address, string network)> Addresses { get; private set; } = Array.Empty<(string, string)>();

        // Both ends have to match, down to the build.
        static string Version => Application.version;

        /// <param name="enterCampaign">Builds the campaign's world again and starts playing in it.</param>
        /// <param name="onThrownOut">The host's gone, or wouldn't have us: back to the menu, and say why.</param>
        public static Coop Create(GameObject on, GameConfig config, MaterialFactory mats, GameAudio sound, Action enterCampaign, Action<string> onThrownOut)
        {
            if (config.campaign == null || config.campaign.coop == null) return null;
            var c = on.AddComponent<Coop>();
            (c.config, c.cfg, c.mats, c.sound, c.enter, c.thrownOut) = (config, config.campaign.coop, mats, sound, enterCampaign, onThrownOut);
            Current = c;
            return c;
        }

        void Tell(string what) => (News, NewsAt) = (what, Time.unscaledTime);

        // ---------- starting and stopping ----------

        /// <summary>Opens this world to friends. False if it can't be.</summary>
        /// <param name="everywhere">False only lets in this machine, for testing.</param>
        public bool Open(bool everywhere = true)
        {
            if (session != null || GameSession.Campaign == null) return false;
            var link = NetcodeLink.Host(cfg, everywhere);
            if (link == null) { Tell($"Couldn't open the game. Something else is using port {cfg.port}."); return false; }
            Addresses = NetcodeLink.Addresses();
            // Only this machine's allowed in otherwise, so there's nobody to send a code to.
            if (everywhere) Door = new FrontDoor(Addresses[0].address, cfg.port, cfg.routerHours);
            Begin(link, Me());
            return true;
        }

        /// <summary>Goes to somebody's game, with the character that was played last.</summary>
        /// <param name="typed">Their code, or their address.</param>
        public bool Join(string typed)
        {
            Leave();
            GameSession.Campaign ??= CampaignSession.Latest(SaveStore.Default(config.campaign.saveFolder)) != null
                ? CampaignSession.LoadOrCreate(SaveStore.Default(config.campaign.saveFolder), config.campaign) : null;
            if (GameSession.Campaign == null) { Tell("Start a campaign of your own first, so there's somebody to take."); return false; }
            GameSession.Campaign.Save();
            if (!RoomCode.TryRead(typed, out string outside, out string home, out int port)) return Knock(typed);
            Tell("Finding the way there...");
            (way, wayPort) = (FrontDoor.Way(outside, home), port);
            return true;
        }

        bool Knock(string address)
        {
            var link = NetcodeLink.Join(cfg, address);
            if (link == null) { Tell("That isn't a code. It's sixteen letters and numbers, like ABCD-EFGH-JKLM-NPQR."); return false; }
            Begin(link, Me());
            Tell("Knocking...");
            return true;
        }

        PlayerLook Me()
        {
            var c = GameSession.Campaign.Character;
            return PlayerLook.Of(c, config.campaign.Hero(c.heroId)?.displayName ?? c.displayName);
        }

        void Begin(ILink link, PlayerLook me)
        {
            ranInBackground = Application.runInBackground;
            Application.runInBackground = true;   // the others don't stop when you look away
            session = new CoopSession(link, cfg, me, Version) { Greeting = Greet, Sky = () => GameSession.Campaign?.World.sky };
            session.Welcomed += OnWelcomed;
            session.Arrived += p => { Tell($"{p.Look.name} is here"); Show(p); };
            session.Left += p => { Tell($"{p.Look.name} has gone"); Drop(p); };
            session.LookChanged += p => View(p)?.Dress();
            session.SkyHeard += sky => GameSession.Campaign?.Sky?.Adopt(sky);
            session.FlagHeard += (key, state) => GameSession.Campaign?.HearFlag(key, state);
            session.Ended += OnEnded;
            ShareHerd();
        }

        // The creatures: ours for everybody, or the host's for us.
        void ShareHerd()
        {
            herdHost?.Dispose();
            herdGuest?.Dispose();
            fightHost?.Dispose();
            fightGuest?.Dispose();
            (herdHost, herdGuest, fightHost, fightGuest) = (null, null, null, null);
            if (session == null || run == null || run.Sim == null) return;
            if (session.Hosting)
            {
                herdHost = new HerdHost(session, run.Horde, cfg, run.Sim.PlayerAt, ++worlds);
                fightHost = new FightHost(session, run.Horde, cfg, run.Sim.Shared, worlds);
            }
            else if (session.In && run.Horde.Visiting)
            {
                herdGuest = new HerdGuest(session, run.Horde, cfg);
                herdGuest.Spat += run.Sim.Take;
                fightGuest = new FightGuest(session, run.Horde, cfg, run.Sim.PlayerAt, run.Sim.Shared);
            }
        }

        /// <summary>Goes home, or shuts the door. Everybody's character is saved.</summary>
        public void Leave()
        {
            way = null;
            if (session == null) return;
            bool visiting = !session.Hosting && session.In;
            Stop();
            if (visiting) GoHome();
        }

        void Stop()
        {
            // Nobody's coming now, and there's nobody to help.
            if (run != null)
            {
                run.PlayerHealth.GiveUp();
                if (wasHelping && !run.PlayerHealth.IsDead) run.Player.ControlEnabled = !(run.Player.Kneeling = false);
            }
            (wasHelping, ToHelp, Helper) = (false, null, null);
            Listen(null);
            for (int i = friends.Count - 1; i >= 0; i--) Remove(friends[i]);
            robot?.Dispose();
            (robot, pretend) = (null, null);
            session?.Dispose();
            session = null;
            Door?.Shut();
            Door = null;
            ShareHerd();
            Application.runInBackground = ranInBackground;
        }

        // The character's own world again, from where it was saved.
        void GoHome()
        {
            var c = GameSession.Campaign;
            if (c is not { Visiting: true }) return;
            c.Save();
            GameSession.Campaign = CampaignSession.LoadOrCreate(c.Store, config.campaign);
        }

        void OnEnded(string why)
        {
            bool visiting = GameSession.Campaign is { Visiting: true };
            Stop();
            Tell(why);
            if (!visiting) return;
            GoHome();
            thrownOut?.Invoke(why);
        }

        // Host: what a new guest gets.
        Welcome Greet()
        {
            if (run == null || run.Player == null || GameSession.Mode != GameMode.Campaign || GameSession.InPractice || GameMenu.InMenuScene) return null;
            var t = run.Player.transform;
            Vector3 at = t.position;
            var ground = run.Horde.Ground;
            for (int i = 0; i < 12 && ground != null; i++)
            {
                Vector3 p = t.position + Quaternion.Euler(0f, t.eulerAngles.y + 90f + i * 30f, 0f) * Vector3.forward * cfg.arriveBeside;
                p.y = ground.Height(p);
                if (!ground.Walkable(p) || Mathf.Abs(p.y - t.position.y) > 1.5f) continue;
                at = p;
                break;
            }
            return new Welcome { world = GameSession.Campaign.World, at = at + Vector3.up * 0.1f, yaw = t.eulerAngles.y };
        }

        // Guest: into the host's world, as ourselves.
        void OnWelcomed(Welcome w)
        {
            var mine = GameSession.Campaign;
            GameSession.EndPractice(resume: false);
            GameSession.Campaign = mine.Visit(w.world);
            GameSession.Arrive = (w.at, w.yaw);
            enter?.Invoke();
        }

        // ---------- each world ----------

        /// <summary>A new world's been built. Null: it isn't one friends can be in.</summary>
        public void Bind(RunController controller, Transform parent)
        {
            friends.Clear();   // they went with the old one
            (run, world) = (controller, parent);
            ShareHerd();
            if (robot != null && run != null) CallRobot();   // it goes by the old world's ground
            (down, wasHelping, ToHelp, Helper) = (null, false, null, null);
            if (run == null) return;
            down = new DownSim(cfg, run.PlayerHealth);
            run.PlayerHealth.Spared = AnybodyStanding;
            run.Sim.Gun.Fired += () => Shoot(run.Sim.Gun.TimedShot);
            run.Sim.SporeFeed.Thrown += () => Shoot(false);
            if (session == null) return;
            foreach (var p in session.Others) Show(p);
        }

        void Shoot(bool good) => session?.Say(new Shot { time = Now, at = run.Sim.Gun.AimPoint, good = good });

        static double Now => Time.realtimeSinceStartupAsDouble;

        FriendView View(CoopPlayer p) => friends.Find(f => f != null && f.Who == p);

        void Show(CoopPlayer p)
        {
            if (run == null || View(p) != null) return;
            friends.Add(FriendView.Build(p, run, cfg, mats, world, (set, at, loud) => { if (sound != null) sound.Play(set, at, loud); }));
        }

        void Drop(CoopPlayer p) { if (View(p) is { } f) Remove(f); }

        void Remove(FriendView f)
        {
            friends.Remove(f);
            if (f == null) return;
            f.gameObject.SetActive(false);
            Destroy(f.gameObject);
        }

        void Update()
        {
            if (way is { IsCompleted: true } found)
            {
                way = null;
                if (GameSession.Campaign != null) Knock(found.Status == TaskStatus.RanToCompletion ? $"{found.Result}:{wayPort}" : "");
            }
            if (session == null) return;
            // Somebody pressed New campaign, or the test character came or went.
            if (GameSession.Campaign == null || GameSession.Mode != GameMode.Campaign && session.In) { Leave(); return; }
            Listen(GameSession.Campaign);
            double now = Now;
            session.Tick(now);
            if (session == null) return;   // that ended it
            if (run != null) Help(Time.deltaTime);
            if (now >= lookDue) { lookDue = now + cfg.lookSeconds; session.Wear(Me()); }
            var me = MyPose(now);
            if (session.PoseDue) session.Say(me);
            if (run != null) run.Horde.MeOut = run.PlayerHealth.IsDead;
            herdHost?.Tick(now);
            herdGuest?.Tick(now);
            fightHost?.Tick(now);
            fightGuest?.Tick(now);
            robot?.Tick(now, me);
            foreach (var f in friends) if (f != null) f.Step(now, Time.deltaTime);
        }

        bool AnybodyStanding()
        {
            if (session != null) foreach (var p in session.Others) if (Standing(p)) return true;
            return false;
        }

        static bool Standing(CoopPlayer p) => p.Track.Any && !p.Track.Newest.Is(PoseFlags.Away) && !p.Track.Newest.Is(PoseFlags.Dead);

        // Who's down, who's near enough to do something about it, and whether they are.
        void Help(float dt)
        {
            (ToHelp, Helper) = (null, null);
            var health = run.PlayerHealth;
            Vector3 me = run.Player.transform.position;
            float best = cfg.helpReach * cfg.helpReach;
            int helpers = 0;
            bool anybody = false;
            foreach (var p in session.Others) anybody |= Standing(p);
            foreach (var f in friends)
            {
                if (f == null || !f.Here) continue;
                float far = (f.transform.position - me).sqrMagnitude;
                if (health.Down)
                {
                    // A little further than it says, since nobody's quite where they look.
                    if (!f.Pose.Is(PoseFlags.Helping) || f.Pose.Is(PoseFlags.Dead) || far > cfg.helpReach * cfg.helpReach * 1.6f) continue;
                    helpers++;
                    Helper = f;
                }
                else if (!health.IsDead && f.Pose.Is(PoseFlags.Down) && far < best) (ToHelp, best) = (f, far);
            }
            // Both hands, and all your attention.
            if (Helping != wasHelping)
            {
                wasHelping = Helping;
                run.Player.Kneeling = Helping;
                if (!health.IsDead) run.Player.ControlEnabled = !Helping;
            }
            down?.Tick(dt, helpers, anybody, health.Down && GameMenu.Current == GameMenu.Screen.Playing && run.Player.Input is { InteractHeld: true });
        }

        // Passes on what changes in the world here.
        void Listen(CampaignSession to)
        {
            if (told == to) return;
            if (told != null) told.FlagSet -= SayFlag;
            told = to;
            if (told != null) told.FlagSet += SayFlag;
        }

        void SayFlag(string key, int state) => session?.Say(key, state);

        bool wasHelping;
        /// <summary>This player's getting somebody up.</summary>
        public bool Helping => ToHelp != null && GameMenu.Current == GameMenu.Screen.Playing && run != null && run.Player.Input is { InteractHeld: true };

        Pose MyPose(double now)
        {
            var p = new Pose { time = now, health = 1f, flags = PoseFlags.Away };
            if (run == null || run.Player == null || run.Player.Motor == null) return p;
            var motor = run.Player.Motor;
            var t = run.Player.transform;
            var gun = run.Gun;
            Vector3 aim = Quaternion.LookRotation(gun.transform.forward).eulerAngles;
            (p.at, p.velocity, p.yaw, p.aimPitch, p.aimYaw) = (t.position, motor.Velocity, t.eulerAngles.y, aim.x, aim.y);
            p.health = run.PlayerHealth.Current / Mathf.Max(1f, run.PlayerHealth.Max);
            p.charge = run.GunInUse.spin != null ? run.Sim.Gun.Spin.Speed : gun.Pressure;
            p.flags = GameMenu.InMenuScene || GameSession.InPractice ? PoseFlags.Away : PoseFlags.None;
            if (motor.Airborne) p.flags |= PoseFlags.Airborne;
            if (motor.State == MoveState.Slide) p.flags |= PoseFlags.Sliding;
            if (motor.State == MoveState.Dash) p.flags |= PoseFlags.Dashing;
            if (gun.AimAtCrosshair) p.flags |= PoseFlags.Aiming;
            if (run.PlayerHealth.IsDead) p.flags |= PoseFlags.Dead;
            if (Down != null)
            {
                p.flags |= PoseFlags.Down;
                (p.health, p.charge) = (down.Helped, down.Left01);
            }
            if (Helping) p.flags |= PoseFlags.Helping;
            if (GameMenu.Current != GameMenu.Screen.Playing) p.flags |= PoseFlags.Busy;
            if (run.Flask is { Drinking: true }) p.flags |= PoseFlags.Drinking;
            return p;
        }

        // ---------- testing alone ----------

        /// <summary>For testing: a robot comes to play, or the ones that are here go.</summary>
        /// <param name="more">Another one, instead of sending them away.</param>
        public string RobotForTesting()
        {
            if (robot != null) { Leave(); return "The robot's gone home"; }
            if (session != null) return "Not while real people are here";
            if (run == null || GameSession.Campaign == null || GameSession.InPractice) return null;
            pretend = MemoryLink.Host(cfg.robotLag, cfg.robotUneven, cfg.robotLoss);
            Begin(pretend, Me());
            robots++;
            CallRobot();
            return $"A robot's come to play, {Mathf.RoundToInt(cfg.robotLag * 2000f)} ms away";
        }

        void CallRobot()
        {
            robot?.Dispose();
            robot = new RobotFriend(pretend.Guest(), cfg, RobotFriend.Somebody(config.campaign, robots - 1), Version, run);
        }

        void OnDestroy()
        {
            Stop();
            if (Current == this) Current = null;
        }
    }
}
