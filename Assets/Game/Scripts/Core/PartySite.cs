using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using Roguelike.Net;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A party game in the world: the arena, Pip while he's loose, diving at people, ripping bits off them, and coming
    /// back from the dead. The rules are <see cref="PartySim"/>'s, and the host's decides. Built per world.
    /// </summary>
    [DefaultExecutionOrder(45)]   // after the run's been ticked, and before Coop says where everybody is
    public sealed partial class PartySite : MonoBehaviour
    {
        public static PartySite Current { get; private set; }

        PartyConfig cfg;
        RunController run;
        GameInput input;
        MaterialFactory mats;
        GameAudio sound;
        PartyState state;
        PlayerHealth health;
        CoopSession session;
        PartyHerd herd;
        GroundMap ground;
        Vector3 middle;
        bool hosting;

        readonly List<Vector3> near = new();
        readonly Dictionary<int, int> bodies = new();   // slot: the body here that stands for them
        readonly List<int> gone = new();
        readonly Dictionary<(int by, int to), float> owed = new();
        double hitsDue, stateDue, asksDue;

        int life = -1, worn = -1, lastBy = -1;
        float hurtAt = -10f, burnIn;
        bool fed;
        float lastByAt, safe, floored, flooredAgain, diving, diveIn, ripFor, jamCry;
        Vector3 diveWay;
        bool wasArmed, dressed;
        BuildRecord on = new();


        public PartySim Sim { get; private set; }
        public PartyConfig Config => cfg;
        public RunController Run => run;
        public Vector3 Middle => middle;
        public bool Hosting => hosting;
        public int Me => session?.Me ?? 0;
        public PartySeat Seat => Sim.Seat(Me);
        /// <summary>What pressing (or holding) interact would do now, and how far along it is.</summary>
        public string Prompt { get; private set; }
        public float Progress { get; private set; }
        /// <summary>There's no point pressing it: it only says why not.</summary>
        public bool PromptBlocked { get; private set; }
        /// <summary>Seconds until they can dive again, as a share.</summary>
        public float DiveReady => cfg.diveEvery > 0f ? 1f - Mathf.Clamp01(diveIn / cfg.diveEvery) : 1f;
        /// <summary>This player has something creatures would come for.</summary>
        public bool Hunted => !health.IsDead && Sim.Armed(Me) && Sim.Phase == PartyPhase.Playing;
        public bool Floored => floored > 0f;
        /// <summary>Nothing lands on them.</summary>
        public bool Untouchable => safe > 0f || !Sim.Live;
        public bool CanBeHelped => Sim.Helping;

        /// <summary>What's happened lately, newest last.</summary>
        public readonly List<(string text, float at, Color colour)> Feed = new();
        /// <summary>Something big has: a headline and a line under it.</summary>
        public event Action<string, string, Color> Headline;

        public static PartySite Build(PartyConfig config, RunController run, GameInput input, MaterialFactory mats, Transform parent, PartyState state, GameAudio sound)
        {
            var site = new GameObject("Party").AddComponent<PartySite>();
            site.transform.SetParent(parent, false);
            (site.cfg, site.run, site.input, site.mats, site.state, site.sound, site.hosting) = (config, run, input, mats, state, sound, state.hosting);
            Current = site;
            site.Init();
            return site;
        }

        void Init()
        {
            health = run.PlayerHealth;
            ground = run.Map?.Ground;
            middle = run.Map != null && run.Map.TryMarker(cfg.marker, out var at) ? at : run.Player.transform.position;
            if (ground != null) middle.y = ground.Height(middle);
            Sim = new PartySim(cfg, run.Config.campaign, ground, middle, state.game, UnityEngine.Random.Range(1, 1 << 20)) { Families = run.Config.families };
            Sim.Told += Tell;
            BuildArena();
            if (hosting)
            {
                // There are no dens here, but the big ones need their numbers.
                run.Horde.Territory = run.Config.territory;
                herd = new PartyHerd(cfg, run.Horde, Sim, run.Config.families, middle);
                run.Horde.Died += OnCreatureDied;
                Sim.Come(0);
            }
            health.Damaged += taken => hurtAt = Time.time;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            Attach(null);
            if (run != null && run.Sim != null) run.Horde.Died -= OnCreatureDied;
            if (LookSwitcher.Current != null) LookSwitcher.Current.Hold(null);
            for (int i = undoGround.Count - 1; i >= 0; i--) undoGround[i]();
            undoGround.Clear();
        }

        void Attach(CoopSession to)
        {
            if (session == to) return;
            if (session != null) session.HerdHeard -= Hear;
            session = to;
            if (session != null) session.HerdHeard += Hear;
        }

        // ---------- who's where ----------

        public string NameOf(int slot) => slot == Me ? state.name : session?.Player(slot)?.Look.name ?? "Somebody";
        public Color ColourOf(int slot) => run.Config.campaign.coop != null ? run.Config.campaign.coop.Colour(slot) : Color.white;
        static FriendView View(int slot) => Coop.Current == null ? null : FindView(slot);
        static FriendView FindView(int slot)
        {
            foreach (var f in Coop.Current.Friends) if (f != null && f.Who.Slot == slot) return f;
            return null;
        }

        /// <summary>Where somebody's shown to be, here.</summary>
        public Vector3? Shown(int slot) => slot == Me ? run.Player.transform.position : View(slot) is { Here: true } f ? f.transform.position : null;

        /// <summary>Where somebody last said they were.</summary>
        public Vector3? WhereIs(int slot)
        {
            if (slot == Me) return run.Player.transform.position;
            return session?.Player(slot) is { } p && p.Track.Any && !p.Track.Newest.Is(PoseFlags.Away) ? p.Track.Newest.at : null;
        }

        // ---------- every frame ----------

        void Update()
        {
            Attach(Coop.Current != null ? Coop.Current.Session : null);
            float dt = Time.deltaTime;
            if (run == null || run.Player == null || dt <= 0f) return;
            run.Horde.MySlot = Me;
            if (hosting) Host(dt);
            else Sim.Coast(dt);
            Look();
            Fire(dt);
            LiveAndDie(dt);
            Dress();
            Mood();
            Bodies();
            TellHits();
            Dive(dt);
            Use(dt);
            ShowPip(dt);
            Glow();
            Crown();
            KeepIn();
            if (hosting) Say();
        }

        void Host(float dt)
        {
            if (session != null)
            {
                foreach (var p in session.Others) if (Sim.Seat(p.Slot) == null) Sim.Come(p.Slot);
                gone.Clear();
                foreach (var s in Sim.Seats) if (s.slot != 0 && session.Player(s.slot) == null) gone.Add(s.slot);
                foreach (int slot in gone) Sim.Go(slot);
            }
            // Their machine's stopped, or their line's gone. It'll be a while before that's certain.
            if (Sim.Holder > 0 && session?.Player(Sim.Holder) is { Track: { Any: true } track } && Time.realtimeSinceStartupAsDouble - track.HeardAt > cfg.quietFor) Sim.Lost(Sim.Holder);
            Sim.Tick(dt, WhereIs);
            near.Clear();
            foreach (var s in Sim.Seats) if (s.alive && WhereIs(s.slot) is { } at) near.Add(at);
            herd.Tick(dt, near);
        }

        void Look()
        {
            if (state.game != Sim.Game || !fed) run.ApplyStats(new CharacterStats { mealHealing = Sim.Game == PartyGame.HotPip ? 0f : cfg.mealHeals });
            (state.game, fed) = (Sim.Game, true);
            var looks = LookSwitcher.Current;
            var about = cfg.About(Sim.Game);
            if (looks != null) looks.Hold(Sim.Phase == PartyPhase.Rest && about.dawnLook != null ? about.dawnLook : about.look);
        }

        // Being put somewhere, being knocked flat, and being held still.
        void LiveAndDie(float dt)
        {
            safe = Mathf.Max(0f, safe - dt);
            flooredAgain = Mathf.Max(0f, flooredAgain - dt);
            if (Seat is not { } seat) { run.Player.ControlEnabled = false; return; }
            if (seat.life != life)
            {
                life = seat.life;
                run.Player.Warp(seat.at + Vector3.up * 0.1f, seat.yaw);
                if (health.Down) health.GetUp(1f);
                health.Wake();
                (run.Player.Fallen, floored, diving, diveIn, lastBy, safe, ripFor) = (false, 0f, 0f, 0f, -1, cfg.safeFor, 0f);
                run.Fx.Spawn(seat.at + Vector3.up * 0.8f, 0.4f, 2.6f, 0.35f, run.SoftFx(ColourOf(Me)), 0.6f);
            }
            if (floored > 0f && (floored -= dt) <= 0f && !health.IsDead) run.Player.Fallen = false;
            bool helping = Coop.Current != null && Coop.Current.Helping;
            run.Player.ControlEnabled = !health.IsDead && floored <= 0f && Sim.Phase != PartyPhase.Ready && !helping;
        }

        void OnDied()
        {
            Vector3 at = run.Player.transform.position;
            run.Gush(at + Vector3.up * 0.9f, 1.5f);
            Want(new PartyTalk.Want { what = PartyWant.Fell, whom = lastBy >= 0 && Time.time - lastByAt < cfg.creditFor ? lastBy : -1, life = life & 0xffff, v = at });
        }

        // The gun and the parts the rules say they have.
        void Dress()
        {
            if (Seat is not { } seat) return;
            bool armed = Sim.Armed(Me);
            if (dressed && armed == wasArmed && worn == seat.worn) return;
            var build = armed ? Sim.BuildOf(seat) : new BuildRecord();
            if (!dressed || !build.SameAs(on))
            {
                on = build.Clone();
                run.ApplyBuild(on, run.Config.campaign);
                state.build = on;
            }
            if (!dressed || armed != wasArmed)
            {
                run.SetAssembly(armed ? GunController.Assembly.Complete : GunController.Assembly.None);
                if (armed) run.Gun.Startle();
            }
            (dressed, wasArmed, worn, state.armed) = (true, armed, seat.worn, armed);
        }

        // Creatures only care about somebody with a gun that's alive.
        void Mood()
        {
            bool prey = false;
            foreach (var s in Sim.Seats) prey |= s.alive && Sim.Armed(s.slot);
            run.Horde.Peaceful = hosting && !(prey && Sim.Phase == PartyPhase.Playing);
            // Both hands full of him.
            run.Burden = Sim.Holder == Me && Sim.Jam > 0f ? 0.55f : 1f;
            run.Hobble = Sim.Holder == Me ? cfg.pipWeighs : 1f;
            // Too hot to hold.
            burnIn -= Time.deltaTime;
            if (Sim.Holder != Me || Sim.Burns <= 0f || health.IsDead || burnIn > 0f) return;
            burnIn = 0.4f;
            run.Sim.Strike(run.Gun.MuzzlePosition, Sim.Burns * 0.4f);
        }

        // ---------- hurting each other ----------

        void Bodies()
        {
            var horde = run.Horde;
            gone.Clear();
            foreach (var b in bodies) if (!horde.IsAlive(b.Value) || !horde.Rivals.ContainsKey(b.Value) || !Target(b.Key)) gone.Add(b.Key);
            foreach (int slot in gone)
            {
                if (horde.Rivals.ContainsKey(bodies[slot])) horde.DropRival(bodies[slot]);
                bodies.Remove(slot);
            }
            foreach (var s in Sim.Seats)
            {
                if (s.slot == Me || !Target(s.slot) || View(s.slot) is not { } f) continue;
                if (!bodies.TryGetValue(s.slot, out int id))
                {
                    id = horde.SpawnRival(s.slot, 0, f.transform.position, cfg.bodyRadius);
                    if (id < 0) continue;
                    bodies[s.slot] = id;
                }
                horde.Place(id, f.transform.position, f.transform.forward);
            }
        }

        bool Target(int slot) => Sim.Fighting && Sim.Seat(slot) is { alive: true } && View(slot) is { Here: true } f && !f.Pose.Is(PoseFlags.Dead);

        void TellHits()
        {
            var horde = run.Horde;
            foreach (var h in horde.RivalHits)
            {
                float times = cfg.Times(Sim.Seat(h.Key.by) is { } s ? Sim.BuildOf(s).pattern : "");
                owed[h.Key] = (owed.TryGetValue(h.Key, out float had) ? had : 0f) + h.Value * times;
            }
            horde.RivalHits.Clear();
            if (owed.Count == 0 || Time.timeAsDouble < hitsDue) return;
            hitsDue = Time.timeAsDouble + 1.0 / cfg.hitsPerSecond;
            foreach (var o in owed)
            {
                var hit = new PartyTalk.Want { what = PartyWant.Hit, whom = o.Key.to, damage = Mathf.Min(cfg.mostAtOnce, o.Value), v = Shown(o.Key.by) ?? middle };
                if (hosting) Hurt(o.Key.by, hit);
                else Want(hit);
            }
            owed.Clear();
        }

        /// <summary>Host: one player's hurt another. It's theirs to say whether it landed.</summary>
        public void Hurt(int by, in PartyTalk.Want hit)
        {
            if (!Sim.Fighting || by == hit.whom || Sim.Seat(by) is not { alive: true } || Sim.Seat(hit.whom) is not { alive: true }) return;
            if (hit.whom == Me) { Take(by, hit); return; }
            if (session?.Player(hit.whom) is not { } p) return;
            PartyTalk.WriteHurt(session.Word(HerdWord.PartyHurts), by, hit);
            session.Post(p, sure: true);
        }

        // It's got here. A dodge is still a dodge.
        void Take(int by, in PartyTalk.Want hit)
        {
            if (health.IsDead || Untouchable || run.Player.Motor.Invulnerable) return;
            if (hit.what == PartyWant.Hit)
            {
                (lastBy, lastByAt) = (by, Time.time);
                run.Sim.Strike(hit.v, Mathf.Min(hit.damage, cfg.mostAtOnce));
                return;
            }
            if (flooredAgain > 0f) return;
            (lastBy, lastByAt) = (by, Time.time);
            (floored, flooredAgain, diving) = (cfg.floorSeconds, cfg.floorSeconds + cfg.floorAgain, 0f);
            Vector3 way = new Vector3(hit.v.x, 0f, hit.v.z).normalized;
            run.Player.Fallen = true;
            run.Player.ControlEnabled = false;
            run.Player.Motor.Fling(way * cfg.diveThrows + Vector3.up * cfg.diveLifts, 0.35f);
            if (Sim.Armed(Me)) run.Sim.Strike(run.Player.transform.position - way, cfg.diveHurts);
            Thud(run.Player.transform.position, 0.45f);
        }

        void Thud(Vector3 at, float shake)
        {
            var s = run.Config.sound;
            if (sound != null && s != null) sound.Play(s.surgerySlam, at, 0.9f, 1.15f);
            run.Fx.Spawn(at + Vector3.up * 0.7f, 0.3f, 1.8f, 0.2f, run.SoftFx(new Color(1f, 0.93f, 0.8f)));
            if (shake > 0f && Camera.main != null && Camera.main.TryGetComponent(out ThirdPersonCamera follow)) follow.AddShake(shake);
        }

        // ---------- empty hands ----------

        void Dive(float dt)
        {
            diveIn = Mathf.Max(0f, diveIn - dt);
            var motor = run.Player.Motor;
            if (diving <= 0f)
            {
                bool aimed = Cursor.lockState == CursorLockMode.Locked || UnityEngine.InputSystem.Gamepad.current is { rightTrigger: { isPressed: true } };
                if (Sim.Armed(Me) || diveIn > 0f || !run.Player.ControlEnabled || !Sim.Live || run.Player.Input is not { FirePressed: true } || !aimed) return;
                StartDive(Camera.main != null ? Camera.main.transform.forward : run.Player.transform.forward);
                return;
            }
            diving -= dt;
            if (health.IsDead || floored > 0f) { diving = 0f; return; }
            Vector3 me = run.Player.transform.position;
            if (Sim.Game == PartyGame.HotPip && Sim.Holder < 0 && Sim.PipSafe <= 0f && Flat(Sim.PipAt - me).magnitude < cfg.diveReach) { AskForPip(); diving = 0f; return; }
            foreach (var s in Sim.Seats)
            {
                if (s.slot == Me || !Target(s.slot) || Shown(s.slot) is not { } at) continue;
                Vector3 to = at - me;
                if (Flat(to).magnitude > cfg.diveReach || Mathf.Abs(to.y) > 1.7f || Vector3.Dot(Flat(to), diveWay) < -0.3f) continue;
                diving = 0f;
                motor.Fling(-diveWay * 2.5f + Vector3.up * 3f, 0.2f);
                Thud(at, 0.3f);
                var dive = new PartyTalk.Want { what = PartyWant.Dive, whom = s.slot, v = diveWay };
                if (hosting) Hurt(Me, dive);
                else Want(dive);
                return;
            }
        }

        /// <summary>Head first, that way.</summary>
        public void StartDive(Vector3 way)
        {
            diveWay = Flat(way).normalized;
            (diving, diveIn) = (cfg.diveSeconds + 0.08f, cfg.diveEvery);
            run.Player.Motor.Fling(diveWay * cfg.diveSpeed + Vector3.up * cfg.diveLift, cfg.diveSeconds);
            if (sound != null && run.Config.sound != null) sound.Play(run.Config.sound.dash);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void AskForPip()
        {
            if (Time.timeAsDouble < asksDue) return;
            asksDue = Time.timeAsDouble + 0.2;
            Want(new PartyTalk.Want { what = PartyWant.Grab, whom = -1, v = run.Player.transform.position });
        }

        // What there is to do here, and doing it.
        void Use(float dt)
        {
            Prompt = null;
            (Progress, PromptBlocked) = (0f, false);
            if (hosting && Sim.Phase is PartyPhase.Lobby or PartyPhase.Over && hosting && GameMenu.Current == GameMenu.Screen.Playing && run.Player.Input is { BeginPressed: true }) Sim.Begin();
            bool ripping = false;
            if (health.IsDead || !Sim.Live || GameMenu.Current != GameMenu.Screen.Playing || run.Player.Input is not { } hands || Seat is not { } seat) { ripFor = 0f; return; }
            Vector3 me = run.Player.transform.position;
            if (Coop.Current != null && Coop.Current.ToHelp is { } friend) Prompt = $"Hold to get {friend.Who.Look.name} up";
            else if (Sim.Game == PartyGame.HotPip && Sim.Holder < 0 && Sim.PipSafe <= 0f && floored <= 0f)
            {
                float far = Flat(Sim.PipAt - me).magnitude;
                if (Sim.LastHad == Me && Sim.AgainIn > 0f)
                {
                    if (far < cfg.grabReach) (Prompt, PromptBlocked) = ($"He won't have you back for {Mathf.CeilToInt(Sim.AgainIn)}", true);
                }
                else if (far < cfg.grabTouch) AskForPip();
                else if (far < cfg.grabReach)
                {
                    Prompt = "Grab Pip!";
                    if (hands.InteractPressed) AskForPip();
                }
            }
            else if (Sim.Holder == Me && Sim.Jam <= 0f && Sim.Heat > 0.6f)
            {
                Prompt = "Throw him away";
                if (hands.InteractPressed) Want(new PartyTalk.Want { what = PartyWant.Drop, whom = -1, v = me });
            }
            else if (Sim.Game == PartyGame.OrganGrinder)
            {
                PartySeat body = null;
                float best = cfg.ripReach;
                foreach (var s in Sim.Seats)
                    if (s.slot != Me && !s.alive && s.Parts > 0 && Shown(s.slot) is { } at && Flat(at - me).magnitude is var far && far < best) (body, best) = (s, far);
                if (body != null && Sim.Fancy(seat, body) is >= 0 and var part)
                {
                    Prompt = $"Hold to rip off {NameOf(body.slot)}'s {run.Config.campaign.grafts[part].displayName}";
                    if (hands.InteractHeld)
                    {
                        ripping = true;
                        if (ripFor <= 0f && run.BodyMotion != null) run.BodyMotion.Reach(Shown(body.slot).Value + Vector3.up * 0.3f);
                        ripFor += dt;
                        Progress = Mathf.Clamp01(ripFor / Mathf.Max(0.05f, cfg.ripSeconds));
                        if (ripFor >= cfg.ripSeconds)
                        {
                            ripFor = 0f;
                            Want(new PartyTalk.Want { what = PartyWant.Rip, whom = body.slot, v = me });
                        }
                    }
                }
            }
            if (!ripping) ripFor = 0f;
            if (Sim.Phase == PartyPhase.Rest && seat.dealt && seat.chose < 0 && hands.CardPressed is >= 0 and var card)
            {
                Want(new PartyTalk.Want { what = PartyWant.Pick, whom = card });
                if (!hosting) seat.chose = card;   // it's as good as done
            }
        }

        // Nobody leaves until it's over.
        void KeepIn()
        {
            Vector3 off = Flat(run.Player.transform.position - middle);
            bool lost = off.magnitude > cfg.radius + 6f || run.Map != null && run.Player.transform.position.y < run.Map.Bottom - 4f;
            if (!lost) return;
            Vector3 back = middle + off.normalized * (cfg.radius * 0.8f);
            if (ground != null && ground.TryNearestWalkable(back, 10, out var at)) back = at;
            run.Player.Warp(back + Vector3.up * 0.2f, Quaternion.LookRotation(-off.normalized).eulerAngles.y);
        }

        // ---------- asking and telling ----------

        /// <summary>This player wants something. The host's own go straight in.</summary>
        void Want(in PartyTalk.Want w)
        {
            if (hosting) { Grant(0, w); return; }
            if (session?.Player(0) is not { } host) return;
            PartyTalk.Write(session.Word(HerdWord.PartyWants), w);
            session.Post(host, sure: true);
        }

        // Host.
        void Grant(int slot, in PartyTalk.Want w)
        {
            switch (w.what)
            {
                case PartyWant.Grab: Sim.Grab(slot, w.v); break;
                case PartyWant.Drop: Sim.Drop(slot); break;
                case PartyWant.Fell: Sim.Fell(slot, w.whom, w.v, w.life); break;
                case PartyWant.Rip: Sim.Rip(slot, w.whom); break;
                case PartyWant.Pick: Sim.Choose(slot, w.whom); break;
                case PartyWant.Hit or PartyWant.Dive: Hurt(slot, w); break;
            }
        }

        void Hear(CoopPlayer from, HerdWord word, Unpacker u)
        {
            if (hosting)
            {
                if (word == HerdWord.PartyWants) Grant(from.Slot, PartyTalk.ReadWant(u));
                return;
            }
            switch (word)
            {
                case HerdWord.Party: Sim.Read(u); break;
                case HerdWord.PartyNews: Tell(PartyTalk.ReadNews(u)); break;
                case HerdWord.PartyHurts:
                    int by = u.Byte();
                    Take(by, PartyTalk.ReadWant(u));
                    break;
            }
        }

        // Host: how it all stands, a few times a second and whenever something changes.
        void Say()
        {
            if (session == null || session.Others.Count == 0) return;
            double now = Time.unscaledTimeAsDouble;
            if (now < stateDue && !(Sim.Changed && now > stateDue - 0.2)) return;
            bool sure = Sim.Changed;
            stateDue = now + 0.27;
            Sim.Write(session.Word(HerdWord.Party));
            foreach (var p in session.Others) session.Post(p, sure);
        }

        void OnCreatureDied(Departure d) => Sim.Fed(d.credit, d.family);

        /// <summary>Host: a match, or another one.</summary>
        public void Begin() { if (hosting) Sim.Begin(); }
        public void Choose(PartyGame game) { if (hosting) Sim.Choose(game); }
    }
}
