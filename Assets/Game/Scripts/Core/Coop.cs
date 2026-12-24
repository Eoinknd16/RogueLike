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
        bool forParty;            // what's open, or been let into, is a party game and not a campaign
        MixedLink mixed;
        readonly List<PartyBot> bots = new();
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
        public CoopSession Session => session;
        public int Bots => bots.Count;
        /// <summary>Host of a party game: there's somewhere for another robot.</summary>
        public bool RoomForBot => mixed != null && Players < cfg.mostPlayers;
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
            forParty = false;
            var link = NetcodeLink.Host(cfg, everywhere);
            if (link == null) { Tell($"Couldn't open the game. Something else is using port {cfg.port}."); return false; }
            Addresses = NetcodeLink.Addresses();
            // Only this machine's allowed in otherwise, so there's nobody to send a code to.
            if (everywhere) Door = new FrontDoor(Addresses[0].address, cfg.port, cfg.routerHours);
            Begin(link, Me());
            return true;
        }

        // ---------- party games ----------

        /// <summary>Opens the party game that's just been set up. Robots can always come in; friends if it says so.</summary>
        /// <param name="everywhere">False only lets in this machine, for testing.</param>
        public bool HostParty(bool friends, bool everywhere = true)
        {
            if (session != null || GameSession.Party == null) return false;
            NetcodeLink link = null;
            if (friends)
            {
                link = NetcodeLink.Host(cfg, everywhere);
                if (link == null) { Tell($"Couldn't open the game. Something else is using port {cfg.port}."); return false; }
                Addresses = NetcodeLink.Addresses();
                if (everywhere) Door = new FrontDoor(Addresses[0].address, cfg.port, cfg.routerHours);
            }
            forParty = true;
            mixed = new MixedLink(link, MemoryLink.Host(cfg.robotLag, cfg.robotUneven, cfg.robotLoss));
            Begin(mixed, Me());
            return true;
        }

        public void AddBot()
        {
            if (!RoomForBot || run == null || PartySite.Current == null || config.party == null) return;
            var names = config.party.robotNames;
            string called = names.Find(n => !bots.Exists(b => b.Name == n)) ?? $"Robot {bots.Count + 1}";
            var heroes = config.campaign.heroes;
            // Somebody nobody's playing yet, if there is one.
            string plays = heroes.Count == 0 ? "" : heroes[(bots.Count + 1 + Mathf.Max(0, heroes.FindIndex(h => h.id == GameSession.Party?.hero))) % heroes.Count].id;
            bots.Add(new PartyBot(mixed.Robot(), cfg, config.party, config, run, PartySite.Current, called, plays, Version));
        }

        public void DropBot()
        {
            if (bots.Count == 0) return;
            bots[^1].Dispose();
            bots.RemoveAt(bots.Count - 1);
        }

        /// <summary>Goes to somebody's game, with the character that was played last, or none for a party game.</summary>
        /// <param name="typed">Their code, or their address.</param>
        public bool Join(string typed, bool party = false)
        {
            typedLast = typed;
            Leave();
            forParty = party;
            if (!party)
            {
                GameSession.Campaign ??= CampaignSession.Latest(SaveStore.Default(config.campaign.saveFolder)) != null
                    ? CampaignSession.LoadOrCreate(SaveStore.Default(config.campaign.saveFolder), config.campaign) : null;
                if (GameSession.Campaign == null) { Tell("That's a campaign, and you need a character to bring. Start one under Campaign first."); return false; }
                GameSession.Campaign.Save();
            }
            if (!RoomCode.TryRead(typed, out string outside, out string home, out int port)) return Knock(typed);
            Tell("Looking for their game...");
            (way, wayPort) = (FrontDoor.Way(outside, home), port);
            return true;
        }

        bool Knock(string address)
        {
            var link = NetcodeLink.Join(cfg, address);
            if (link == null)
            {
                forParty = false;
                Tell("That isn't a code. It's sixteen letters and numbers, like ABCD-EFGH-JKLM-NPQR.");
                return false;
            }
            Begin(link, Me());
            Tell("Connecting...");
            return true;
        }

        // Who they are in party games, whatever they were last time.
        PartyState Partygoer()
        {
            var heroes = config.campaign.heroes;
            string hero = config.campaign.Hero(GameSettings.PartyHero)?.id ?? "", name = GameSettings.PartyName;
            return new PartyState { hero = hero, name = PlayerLook.Clean(string.IsNullOrWhiteSpace(name) ? config.campaign.Hero(hero)?.displayName : name) };
        }

        PlayerLook Me()
        {
            if (forParty)
            {
                var me = GameSession.Party ?? Partygoer();
                return new PlayerLook { name = me.name, hero = me.hero, opening = me.armed ? OpeningStep.Joined : OpeningStep.Start, build = me.build.Clone() };
            }
            var c = GameSession.Campaign.Character;
            return PlayerLook.Of(c, config.campaign.Hero(c.heroId)?.displayName ?? c.displayName);
        }

        void Begin(ILink link, PlayerLook me)
        {
            ranInBackground = Application.runInBackground;
            Application.runInBackground = true;   // the others don't stop when you look away
            // Whoever's campaign is open meanwhile, a party game has nothing to do with it.
            session = new CoopSession(link, cfg, me, Version) { Greeting = Greet, Sky = () => forParty ? null : GameSession.Campaign?.World.sky };
            session.Welcomed += OnWelcomed;
            session.Arrived += p => { Tell($"{p.Look.name} is here"); Show(p); };
            session.Left += p => { Tell($"{p.Look.name} has gone"); Drop(p); };
            session.LookChanged += p => View(p)?.Dress();
            session.SkyHeard += sky => { if (!forParty) GameSession.Campaign?.Sky?.Adopt(sky); };
            session.FlagHeard += (key, state) => { if (!forParty) GameSession.Campaign?.HearFlag(key, state); };
            session.Ended += OnEnded;
            ShareHerd();
        }

        // The creatures: ours for everybody, or the host's for us.
        void ShareHerd()
        {
            if (run != null) run.Horde.MeOut = false;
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
            if (session == null) { forParty = false; return; }
            bool visiting = !session.Hosting && session.In && !forParty;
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
            foreach (var b in bots) b.Dispose();
            bots.Clear();
            (mixed, forParty) = (null, false);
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
            bool visiting = GameSession.Campaign is { Visiting: true } && !forParty, partying = forParty && GameSession.Mode == GameMode.Party;
            Stop();
            Tell(why);
            if (partying) { thrownOut?.Invoke(why); return; }
            if (!visiting) return;
            GoHome();
            thrownOut?.Invoke(why);
        }

        // Host: what a new guest gets.
        Welcome Greet()
        {
            if (forParty)
            {
                // The rules say where they'll be, as soon as they've heard them.
                if (run == null || PartySite.Current is not { } site || GameSession.Mode != GameMode.Party) return null;
                return new Welcome { world = new WorldRecord { worldId = "party" }, at = site.Middle, party = site.Sim.Game };
            }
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
            if (w.party is { } game)
            {
                // Whichever menu they came by. Their campaign's put away as it is.
                if (!forParty) GameSession.Campaign?.Save();
                forParty = true;
                GameSession.EndPractice(resume: false);
                GameSession.Party = Partygoer();
                (GameSession.Party.game, GameSession.Party.hosting) = (game, false);
                GameSession.Mode = GameMode.Party;
                enter?.Invoke();
                return;
            }
            if (forParty)
            {
                // Not from inside the message that says so.
                (refused, asCampaign) = ("", true);
                return;
            }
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
            foreach (var b in bots) b.Dispose();
            bots.Clear();
            (run, world) = (controller, parent);
            ShareHerd();
            if (robot != null && run != null) CallRobot();   // it goes by the old world's ground
            (down, wasHelping, ToHelp, Helper) = (null, false, null, null);
            if (run == null) return;
            down = new DownSim(cfg, run.PlayerHealth);
            run.PlayerHealth.Spared = () => (PartySite.Current == null || PartySite.Current.CanBeHelped) && AnybodyStanding();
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
                if (forParty || GameSession.Campaign != null) Knock(found.Status == TaskStatus.RanToCompletion ? $"{found.Result}:{wayPort}" : "");
            }
            if (session == null) return;
            if (refused != null)
            {
                string why = refused;
                bool campaign = asCampaign;
                (refused, asCampaign) = (null, false);
                Leave();
                if (campaign) Join(typedLast, party: false);   // it's a campaign they've got open: knock again, with a character
                else Tell(why);
                return;
            }
            // Somebody pressed New campaign, or the test character came or went.
            if (forParty ? GameSession.Mode != GameMode.Party && session.In : GameSession.Campaign == null || GameSession.Mode != GameMode.Campaign && session.In) { Leave(); return; }
            Listen(forParty ? null : GameSession.Campaign);
            double now = Now;
            session.Tick(now);
            if (session == null) return;   // that ended it
            if (run != null) Help(Time.deltaTime);
            if (now >= lookDue) { lookDue = now + cfg.lookSeconds; session.Wear(Me()); }
            var me = MyPose(now);
            if (session.PoseDue) session.Say(me);
            if (run != null) run.Horde.MeOut = run.PlayerHealth.IsDead || PartySite.Current is { Hunted: false };
            herdHost?.Tick(now);
            herdGuest?.Tick(now);
            fightHost?.Tick(now);
            fightGuest?.Tick(now);
            robot?.Tick(now, me);
            for (int i = 0; i < bots.Count; i++) bots[i].Tick(now);
            foreach (var f in friends) if (f != null) f.Step(now, Time.deltaTime);
        }

        string refused, typedLast;
        bool asCampaign;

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
            if (PartySite.Current is { Floored: true }) p.flags |= PoseFlags.Floored;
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
            forParty = false;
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
