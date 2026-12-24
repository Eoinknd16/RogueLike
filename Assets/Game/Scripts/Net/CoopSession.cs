using System;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>Somebody else in the world.</summary>
    public sealed class CoopPlayer
    {
        /// <summary>0 is the host.</summary>
        public int Slot { get; internal set; }
        public PlayerLook Look { get; internal set; }
        public PoseTrack Track { get; } = new();
        /// <summary>Fired, and not shown yet.</summary>
        public readonly Queue<Shot> Shots = new();
        internal ulong link;
    }

    /// <summary>What a guest's told as they're let in.</summary>
    public sealed class Welcome
    {
        public WorldRecord world;
        public Vector3 at;
        public float yaw;
        /// <summary>The party game they're playing, or null: it's a campaign.</summary>
        public PartyGame? party;
    }

    /// <summary>
    /// Who's playing together, and everything they tell each other. Plain C#: it knows nothing of the scene, or of what
    /// carries the messages. Guests only talk to the host, who passes things on. The host owns the world; everybody
    /// owns their own character.
    /// </summary>
    public sealed class CoopSession : IDisposable
    {
        /// <summary>Goes up whenever a message changes, so two versions that would misunderstand each other don't try.</summary>
        public const int Protocol = 8;
        // Bytes of a world's record, and shots waiting to be shown.
        const int MostWorldText = 60000, MostShots = 64;

        enum Kind : byte { Hello = 1, Welcome, Refuse, Arrive, Leave, Look, Pose, Shot, Sky, Flag }

        readonly ILink link;
        readonly CoopConfig cfg;
        readonly Packer pack = new();
        readonly Unpacker open = new();
        readonly List<CoopPlayer> others = new();
        readonly string version;
        double now, poseDue, skyDue;
        double? started;
        string skyWas;
        bool over;

        /// <summary>Host: the world to hand to somebody new, and where they should turn up. Null: not ready for them.</summary>
        public Func<Welcome> Greeting { get; set; }
        /// <summary>Host: the sky everybody's under.</summary>
        public Func<SkyRecord> Sky { get; set; }

        public bool Hosting => link.Hosting;
        /// <summary>This player's slot. The host is 0.</summary>
        public int Me { get; private set; }
        /// <summary>Hosting, or let in by the host.</summary>
        public bool In { get; private set; }
        public IReadOnlyList<CoopPlayer> Others => others;
        public PlayerLook MyLook { get; private set; }

        /// <summary>Guest: let in, with the host's world.</summary>
        public event Action<Welcome> Welcomed;
        public event Action<CoopPlayer> Arrived, LookChanged, Left;
        /// <summary>Guest: the time and the weather, from the host.</summary>
        public event Action<SkyRecord> SkyHeard;
        /// <summary>Something in the world changed on somebody else's machine: its key and its state.</summary>
        public event Action<string, int> FlagHeard;
        /// <summary>Something about the creatures (HerdHost and HerdGuest know what it means). A guest only hears it from the host.</summary>
        public event Action<CoopPlayer, HerdWord, Unpacker> HerdHeard;
        /// <summary>It's finished, and why. Not raised by Dispose.</summary>
        public event Action<string> Ended;

        /// <param name="gameVersion">Both ends have to match.</param>
        public CoopSession(ILink link, CoopConfig config, PlayerLook me, string gameVersion)
        {
            this.link = link;
            cfg = config;
            MyLook = me;
            version = gameVersion ?? "";
            In = link.Hosting;
            link.Joined += OnJoined;
            link.Left += OnLeft;
            link.Got += OnGot;
        }

        public CoopPlayer Player(int slot) => others.Find(p => p.Slot == slot);

        /// <summary>Call every frame.</summary>
        public void Tick(double time)
        {
            now = time;
            started ??= time;
            link.Poll(time);
            if (over) return;
            if (!In && time - started > cfg.knockSeconds) { End("No answer. Check the code, and that their game's still open."); return; }
            if (Hosting && Sky != null && others.Count > 0 && Sky() is { } sky && (time >= skyDue || sky.weather != skyWas)) SendSky(sky);
            for (int i = others.Count - 1; i >= 0 && !over; i--)
            {
                var p = others[i];
                if (!p.Track.Any || time - p.Track.HeardAt < cfg.silentSeconds) continue;
                // The host speaks for everybody, so a guest only ever loses the host.
                if (Hosting) { link.Drop(p.link, "You lost connection."); Remove(p); }
                else if (p.Slot == 0) End("Lost connection to the host.");
            }
        }

        // ---------- what this player does ----------

        /// <summary>Time to say where we are again.</summary>
        public bool PoseDue => In && !over && others.Count > 0 && now >= poseDue;

        public void Say(in Pose pose)
        {
            poseDue = now + 1.0 / Mathf.Max(1, cfg.posesPerSecond);
            pose.Write(pack.Start((byte)Kind.Pose).Byte(Me));
            ToAll(sure: false);
        }

        public void Say(in Shot shot)
        {
            if (!In || others.Count == 0) return;
            shot.Write(pack.Start((byte)Kind.Shot).Byte(Me));
            ToAll(sure: true);
        }

        /// <summary>Tells everybody what we look like now, if it's changed.</summary>
        public void Wear(PlayerLook look)
        {
            if (look == null || look.SameAs(MyLook)) return;
            MyLook = look;
            if (!In) return;
            look.Write(pack.Start((byte)Kind.Look).Byte(Me));
            ToAll(sure: true);
        }

        /// <summary>Something in the world changed here. A guest tells the host, who tells the rest.</summary>
        public void Say(string flag, int state)
        {
            if (!In || others.Count == 0) return;
            pack.Start((byte)Kind.Flag).Byte(Me).Text(flag).Int(state);
            ToAll(sure: true);
        }

        /// <summary>Starts a message about the creatures. Write the rest, then Post it before anything else is said.</summary>
        public Packer Word(HerdWord word) => pack.Start((byte)word);
        /// <summary>More of the message that's been started.</summary>
        public void Add(string text) => pack.Text(text);
        public void Post(CoopPlayer to, bool sure) => link.Send(Hosting ? to.link : 0, pack.Message, sure);

        void SendSky(SkyRecord sky)
        {
            skyDue = now + cfg.skySeconds;
            skyWas = sky.weather;
            pack.Start((byte)Kind.Sky).Float(sky.hour).Int(sky.day).Text(sky.weather).Float(sky.weatherLeft).Float(sky.calm);
            ToAll(sure: true);
        }

        void ToAll(bool sure, CoopPlayer except = null)
        {
            if (!Hosting) { link.Send(0, pack.Message, sure); return; }
            foreach (var p in others) if (p != except) link.Send(p.link, pack.Message, sure);
        }

        // ---------- what the others do ----------

        void OnJoined(ulong id)
        {
            if (Hosting) return;   // they'll introduce themselves
            MyLook.Write(pack.Start((byte)Kind.Hello).UShort(Protocol).Text(version));
            link.Send(id, pack.Message, true);
        }

        void OnLeft(ulong id, string why)
        {
            if (over) return;
            if (!Hosting) { End(!string.IsNullOrEmpty(why) ? why : In ? "The host has left." : "Couldn't join."); return; }
            if (others.Find(o => o.link == id) is { } p) Remove(p);
        }

        void Remove(CoopPlayer p)
        {
            if (!others.Remove(p)) return;
            if (Hosting)
            {
                pack.Start((byte)Kind.Leave).Byte(p.Slot);
                ToAll(sure: true);
            }
            Left?.Invoke(p);
        }

        void End(string why)
        {
            if (over) return;
            over = true;
            In = false;
            while (others.Count > 0)
            {
                var p = others[^1];
                others.RemoveAt(others.Count - 1);
                Left?.Invoke(p);
            }
            Ended?.Invoke(why);
        }

        void OnGot(ulong from, ArraySegment<byte> message)
        {
            if (over) return;
            try { Read(from, open.Open(message)); }
            catch (BadMessage e)
            {
                Debug.LogWarning($"Co-op: a message that made no sense ({e.Message}).");
                if (!Hosting) return;
                link.Drop(from, "Your game doesn't match the host's. You both need the same version.");
                OnLeft(from, "");
            }
        }

        void Read(ulong from, Unpacker u)
        {
            byte first = u.Byte();
            if (first >= (byte)HerdWord.Seen)
            {
                var teller = Hosting ? others.Find(o => o.link == from) : Player(0);
                if (In && teller != null) HerdHeard?.Invoke(teller, (HerdWord)first, u);
                return;
            }
            var kind = (Kind)first;
            if (Hosting)
            {
                if (kind == Kind.Hello) { Meet(from, u); return; }
                // Whatever slot they say they are, it's this one.
                if (others.Find(o => o.link == from) is not { } p) return;
                u.Byte();
                Hear(kind, p, u);
                return;
            }
            switch (kind)
            {
                case Kind.Welcome: Enter(u); return;
                case Kind.Refuse: End(u.Text(200)); return;
            }
            if (!In) return;
            switch (kind)
            {
                case Kind.Arrive:
                    int slot = u.Byte();
                    Add(slot, PlayerLook.Read(u), 0);
                    return;
                case Kind.Leave:
                    if (Player(u.Byte()) is { } gone) Remove(gone);
                    return;
                case Kind.Sky:
                    SkyHeard?.Invoke(new SkyRecord { started = true, hour = Mathf.Repeat(u.Float(), 24f), day = u.Int(), weather = u.Text(), weatherLeft = u.Float(), calm = u.Float() });
                    return;
            }
            int who = u.Byte();
            if (who == Me) return;
            if (Player(who) is { } other) Hear(kind, other, u);
        }

        // From one player, wherever they are. The host passes it on.
        void Hear(Kind kind, CoopPlayer p, Unpacker u)
        {
            bool pass = Hosting && others.Count > 1;
            switch (kind)
            {
                case Kind.Pose:
                    var pose = Pose.Read(u);
                    p.Track.Add(pose, now);
                    if (pass) { pose.Write(pack.Start((byte)kind).Byte(p.Slot)); ToAll(false, p); }
                    break;
                case Kind.Shot:
                    var shot = Shot.Read(u);
                    if (p.Shots.Count < MostShots) p.Shots.Enqueue(shot);
                    if (pass) { shot.Write(pack.Start((byte)kind).Byte(p.Slot)); ToAll(true, p); }
                    break;
                case Kind.Look:
                    p.Look = PlayerLook.Read(u);
                    if (pass) { p.Look.Write(pack.Start((byte)kind).Byte(p.Slot)); ToAll(true, p); }
                    LookChanged?.Invoke(p);
                    break;
                case Kind.Flag:
                    string key = u.Text();
                    int state = u.Int();
                    if (pass) { pack.Start((byte)kind).Byte(p.Slot).Text(key).Int(state); ToAll(true, p); }
                    FlagHeard?.Invoke(key, state);
                    break;
            }
        }

        // Host: somebody at the door.
        void Meet(ulong from, Unpacker u)
        {
            if (others.Exists(o => o.link == from)) return;
            int protocol = u.UShort();
            string theirs = u.Text();
            string no = protocol != Protocol || theirs != version ? $"You have version {theirs} and the host has {version}. You both need the same one."
                : others.Count + 1 >= cfg.mostPlayers ? "That game's full." : null;
            var look = no == null ? PlayerLook.Read(u) : null;
            var welcome = no == null ? Greeting?.Invoke() : null;
            if (welcome == null)
            {
                pack.Start((byte)Kind.Refuse).Text(no ?? "The host isn't ready yet. Try again in a moment.", 200);
                link.Send(from, pack.Message, true);
                return;
            }
            int slot = 1;
            while (Player(slot) != null) slot++;

            pack.Start((byte)Kind.Welcome).Byte(slot).Vector(welcome.at).Angle(welcome.yaw).Byte(welcome.party is { } game ? (int)game + 1 : 0).Text(JsonUtility.ToJson(welcome.world), MostWorldText);
            pack.Byte(others.Count + 1).Byte(0);
            MyLook.Write(pack);
            foreach (var o in others) { pack.Byte(o.Slot); o.Look.Write(pack); }
            link.Send(from, pack.Message, true);

            look.Write(pack.Start((byte)Kind.Arrive).Byte(slot));
            ToAll(sure: true);
            skyDue = 0.0;
            Add(slot, look, from);
        }

        void Add(int slot, PlayerLook look, ulong from)
        {
            if (slot == Me || Player(slot) != null) return;
            var p = new CoopPlayer { Slot = slot, Look = look, link = from };
            others.Add(p);
            Arrived?.Invoke(p);
        }

        // Guest: let in.
        void Enter(Unpacker u)
        {
            if (In) return;
            Me = u.Byte();
            var welcome = new Welcome { at = u.Vector(), yaw = u.Angle() };
            int playing = u.Byte();
            if (playing > 0) welcome.party = (PartyGame)Mathf.Min(playing - 1, 2);
            try { welcome.world = JsonUtility.FromJson<WorldRecord>(u.Text(MostWorldText)); }
            catch (ArgumentException) { throw new BadMessage("a world that can't be read"); }
            if (welcome.world == null) throw new BadMessage("no world");
            int n = u.Byte();
            var here = new List<(int slot, PlayerLook look)>();
            for (int i = 0; i < n; i++)
            {
                int slot = u.Byte();
                here.Add((slot, PlayerLook.Read(u)));
            }
            In = true;
            Welcomed?.Invoke(welcome);
            foreach (var (slot, look) in here) Add(slot, look, 0);
        }

        public void Dispose()
        {
            over = true;
            In = false;
            others.Clear();
            link.Joined -= OnJoined;
            link.Left -= OnLeft;
            link.Got -= OnGot;
            link.Dispose();
        }
    }
}
