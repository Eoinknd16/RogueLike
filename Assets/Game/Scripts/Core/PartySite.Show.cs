using System;
using System.Collections.Generic;
using Roguelike.Net;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What a party game looks and sounds like: the arena, Pip on the loose, and everything that happens in it.</summary>
    public sealed partial class PartySite
    {
        const int Walls = 48;
        readonly List<Action> undoGround = new();
        Transform pipAt, pipBody;
        LoosePip pip;
        Light pipLight, bigLight;
        float smokeIn, pipLand, pipWas = 1f, pipSize = 1f, squealIn;
        static readonly Color Gold = new(1f, 0.82f, 0.29f), Blood = new(1f, 0.42f, 0.36f), Cream = new(1f, 0.95f, 0.86f);

        // ---------- the arena ----------

        void BuildArena()
        {
            // A ring nobody can walk through, tall enough for wings.
            var ring = new GameObject("Edge").transform;
            ring.SetParent(transform, false);
            float wide = 2f * Mathf.PI * cfg.radius / Walls * 1.15f;
            for (int i = 0; i < Walls; i++)
            {
                var wall = new GameObject("Wall").transform;
                wall.SetParent(ring, false);
                var turn = Quaternion.Euler(0f, i * 360f / Walls, 0f);
                wall.SetPositionAndRotation(middle + turn * Vector3.forward * (cfg.radius + 0.5f) + Vector3.up * 14f, turn);
                wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(wide, 40f, 1f);
            }
            foreach (var c in cfg.cover)
            {
                if (c.prefab == null || c.scale <= 0f) continue;
                Vector3 at = middle + new Vector3(c.at.x, 0f, c.at.y);
                if (ground != null) at.y = ground.Height(at);
                var root = new GameObject(c.prefab.name).transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(at, Quaternion.Euler(0f, c.yaw, 0f));
                var model = new PrefabModel { prefab = c.prefab, scale = c.scale }.Spawn(root, "Model");
                mats.Convert(model, scenery: true);
                Bounds? all = null;
                foreach (var r in model.GetComponentsInChildren<MeshFilter>())
                {
                    if (r.sharedMesh == null) continue;
                    r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.sharedMesh;
                    var b = r.GetComponent<Renderer>().bounds;
                    if (all is { } had) { had.Encapsulate(b); all = had; }
                    else all = b;
                }
                // Creatures and bullets stop at it too.
                if (ground != null && all is { } box) undoGround.Add(ground.Block(box.center, box.extents.x * 0.8f, box.extents.z * 0.8f, box.max.y));
            }
            for (int i = 0; i < cfg.lamps; i++)
            {
                Vector3 at = middle + Quaternion.Euler(0f, (i + 0.5f) * 360f / cfg.lamps, 0f) * Vector3.forward * (cfg.radius - 3f);
                if (ground != null) at.y = ground.Height(at);
                var lamps = run.Config.campaign.lamps;
                var post = new GameObject("Lamp").transform;
                post.SetParent(transform, false);
                post.SetPositionAndRotation(at, Quaternion.Euler(0f, (i + 0.5f) * 360f / cfg.lamps + 180f, 0f));
                if (lamps != null && lamps.model.IsSet)
                {
                    lamps.model.Spawn(post, "Model");
                    mats.Convert(post.gameObject, scenery: true);
                }
                this.lamps.Add(MakeLight(post, lamps != null ? lamps.jar : Vector3.up * 3f, cfg.lampColour, cfg.lampRange, cfg.lampBright));
                posts.Add(post);
            }
            BuildSpot();
            Physics.SyncTransforms();
            BuildFire();

            var looks = run.Config.campaign.opening;
            pipAt = new GameObject("Loose Pip").transform;
            pipAt.SetParent(transform, false);
            pipBody = new GameObject("Body").transform;
            pipBody.SetParent(pipAt, false);
            pipSize = looks.pipLook.IsSet ? looks.pipLookScale : looks.pipScale;
            if (looks.pipLook.IsSet) pip = LoosePip.Build(looks.pipLook, mats, pipBody);
            else mats.Primitive(PrimitiveType.Sphere, new Color(0.9f, 0.5f, 0.6f), pipBody, "Pip", keepCollider: false).transform.localPosition = Vector3.up * 0.5f;
            pipLight = MakeLight(pipAt, Vector3.up * 1.6f, new Color(1f, 0.6f, 0.85f), 8f, 5f);
            pipAt.gameObject.SetActive(false);
            bigLight = MakeLight(transform, Vector3.zero, Gold, 9f, 0f);
        }

        static Light MakeLight(Transform on, Vector3 at, Color colour, float range, float bright)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(on, false);
            light.transform.localPosition = at;
            (light.type, light.color, light.range, light.intensity, light.shadows) = (LightType.Point, colour, range, bright, LightShadows.None);
            return light;
        }

        readonly List<Light> lamps = new();
        readonly List<Transform> posts = new();

        // ---------- his warm spot ----------

        Transform spot;
        Light spotLight;
        Renderer spotFace;
        Material spotDim, spotBright;

        void BuildSpot()
        {
            spot = new GameObject("Warm Spot").transform;
            spot.SetParent(transform, false);
            var disc = mats.Primitive(PrimitiveType.Cylinder, Gold, spot, "Light on the ground", keepCollider: false);
            disc.transform.localScale = new Vector3(cfg.spotWide * 2f, 0.03f, cfg.spotWide * 2f);
            spotFace = disc.GetComponent<Renderer>();
            spotFace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            (spotDim, spotBright) = (mats.Get(new Color(0.5f, 0.38f, 0.26f)), mats.Glow(new Color(1f, 0.62f, 0.3f)));
            for (int i = 0; i < 12; i++)
            {
                var stone = mats.Primitive(PrimitiveType.Sphere, new Color(1f, 0.8f, 0.45f), spot, "Edge", keepCollider: false);
                stone.GetComponent<Renderer>().sharedMaterial = spotBright;
                stone.transform.localPosition = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * cfg.spotWide + Vector3.up * 0.1f;
                stone.transform.localScale = Vector3.one * 0.34f;
            }
            spotLight = MakeLight(spot, Vector3.up * 3.4f, new Color(1f, 0.7f, 0.35f), cfg.spotWide * 2.4f, 0f);
            spot.gameObject.SetActive(false);
        }

        // It's marked out before it's lit.
        void ShowSpot()
        {
            bool there = Sim.Game == PartyGame.HotPip && Sim.Phase == PartyPhase.Playing && (Sim.SpotLeft > 0f || Sim.SpotLeft < 0f && Sim.SpotLeft > -cfg.spotWarns);
            if (spot.gameObject.activeSelf != there) spot.gameObject.SetActive(there);
            if (!there) return;
            spot.position = Sim.SpotAt + Vector3.up * 0.04f;
            bool lit = Sim.SpotLit;
            var face = lit ? spotBright : spotDim;
            if (spotFace.sharedMaterial != face) spotFace.sharedMaterial = face;
            // It gutters as it's going out.
            spotLight.intensity = lit ? (Sim.InSpot ? 9f : 6f) * (Sim.SpotLeft < 4f ? 0.6f + 0.4f * Mathf.Sin(Time.time * 18f) : 1f) : 0.8f;
        }

        // ---------- the fire ----------

        Campfire fire;

        // Last Camp's: it's what they're camped round. Sitting by it does you good.
        void Fire(float dt)
        {
            bool lit = Sim.Game == PartyGame.LastCamp && !(Sim.NoFire && Sim.Phase == PartyPhase.Playing);
            if (fire.gameObject.activeSelf != lit) fire.gameObject.SetActive(lit);
            if (!lit) return;
            if (health.IsDead || Time.time - hurtAt < cfg.fireAfter || Flat(run.Player.transform.position - fire.transform.position).magnitude > cfg.fireReach) return;
            health.Heal(cfg.fireHeals * dt);
        }

        void BuildFire()
        {
            fire = Campfire.Build(run, mats, transform, middle, new Color(1f, 0.6f, 0.28f), 19f, 5f);
            fire.gameObject.SetActive(false);
        }

        // ---------- Pip on the loose ----------

        void ShowPip(float dt)
        {
            bool loose = Sim.Game == PartyGame.HotPip && Sim.Holder < 0 && Sim.Phase != PartyPhase.Over;
            if (pipAt.gameObject.activeSelf != loose) pipAt.gameObject.SetActive(loose);
            if (!loose)
            {
                // He never stops complaining.
                if (Sim.Holder >= 0 && Sim.Phase == PartyPhase.Playing && (squealIn -= dt) <= 0f && Shown(Sim.Holder) is { } him)
                {
                    squealIn = UnityEngine.Random.Range(5f, 9f);
                    if (sound != null && run.Config.sound != null) sound.Play(run.Config.sound.surgeryWhimper, him, 0.7f);
                }
                return;
            }
            pipAt.position = Vector3.Lerp(pipAt.position, Sim.PipAt, (Sim.PipAt - pipAt.position).sqrMagnitude > 16f ? 1f : 1f - Mathf.Exp(-30f * dt));
            float hop = Sim.PipHop;
            if (hop >= 1f && pipWas < 1f) pipLand = 1f;
            pipWas = hop;
            pipLand = Mathf.Max(0f, pipLand - dt * 6f);
            Vector3 me = run.Player.transform.position, off = Flat(me - pipAt.position);
            bool puffed = Sim.PipPuffed;
            // Where he's going, or back over his shoulder at whoever's after him.
            Vector3 face = hop < 1f ? Sim.PipGoing : puffed ? off : Sim.PipGoing;
            if (face.sqrMagnitude > 0.01f) pipAt.rotation = Quaternion.Slerp(pipAt.rotation, Quaternion.LookRotation(face), 1f - Mathf.Exp(-14f * dt));
            float air = hop < 1f ? Mathf.Sin(hop * Mathf.PI) : 0f, pant = puffed ? 0.07f * Mathf.Sin(Time.time * 17f) : 0f;
            float tall = 1f + 0.22f * air - 0.28f * pipLand + pant;
            pipBody.localScale = new Vector3(2f - tall, tall, 2f - tall) * pipSize;
            // Thrown, he goes head over heels.
            pipBody.localRotation = Sim.PipSafe > 0f && hop < 1f ? Quaternion.Euler(hop * 720f, 0f, 0f) : Quaternion.identity;
            if (pip != null)
            {
                pip.Fear = Mathf.MoveTowards(pip.Fear, off.magnitude < cfg.pipScared ? 1f : 0.25f, dt * 3f);
                pip.LookAt = me + Vector3.up * 1.3f;
            }
            pipLight.intensity = 4f + 1.5f * Mathf.Sin(Time.time * 5f);
        }

        // Whoever everybody's after can't hide in the dark.
        void Glow()
        {
            int who = Sim.Game == PartyGame.HotPip ? Sim.Holder : -1;
            foreach (var s in Sim.Seats) if (s.monster > 0f && s.alive) who = s.slot;
            bool on = who >= 0 && Shown(who).HasValue;
            // Up above them, so it's the ground that's lit and not their face. Hardly any for yourself: you know.
            bigLight.intensity = Mathf.MoveTowards(bigLight.intensity, on ? (who == Me ? 0.7f : 2.4f) * (1f + 0.3f * Mathf.Sin(Time.time * 7f)) : 0f, Time.deltaTime * 20f);
            if (!on) return;
            bigLight.color = Sim.Game == PartyGame.OrganGrinder ? Blood : Color.Lerp(Gold, new Color(1f, 0.25f, 0.1f), Sim.Heat);
            // Smoke, and then more than smoke.
            if (Sim.Game == PartyGame.HotPip && Sim.Heat > 0.55f && (smokeIn -= Time.deltaTime) <= 0f)
            {
                smokeIn = Mathf.Lerp(0.16f, 0.04f, Mathf.InverseLerp(0.55f, 1.1f, Sim.Heat));
                Vector3 from = who == Me ? run.Gun.MuzzlePosition : View(who) is { } v ? v.Gun.MuzzlePosition : Shown(who).Value + Vector3.up;
                var h = run.Config.horde;
                run.Fx.SpawnShard(from, new Vector3(UnityEngine.Random.value - 0.5f, 1.3f + UnityEngine.Random.value, UnityEngine.Random.value - 0.5f), -0.8f, 0.25f + 0.3f * UnityEngine.Random.value, 0.7f, run.SoftFx(Sim.Heat >= 1f && UnityEngine.Random.value < 0.7f ? h.explosionFire : new Color(0.85f, 0.8f, 0.85f, 0.5f)));
            }
            bigLight.transform.position = Shown(who).Value + Vector3.up * 3.6f;
        }

        // ---------- what happens ----------

        /// <summary>A part or a gun, by the number in the news.</summary>
        public string Called(int what) => what >= PartyNews.GunsFrom
            ? run.Config.campaign.patterns[Mathf.Clamp(what - PartyNews.GunsFrom, 0, run.Config.campaign.patterns.Count - 1)].displayName
            : what >= 0 && what < run.Config.campaign.grafts.Count && run.Config.campaign.grafts[what] != null ? run.Config.campaign.grafts[what].displayName : "something";

        // The same, and how far it's got, if they had one already.
        string Grown(int what, Campaign.BuildRecord on)
        {
            string name = Called(what);
            var parts = run.Config.campaign.grafts;
            if (what >= PartyNews.GunsFrom || what < 0 || what >= parts.Count || parts[what] == null) return name;
            int rank = on?.Get(parts[what].mount)?.rank ?? 1;
            return rank > 1 ? $"{name} {rank}" : name;
        }

        void Line(string text, Color colour)
        {
            Feed.Add((text, Time.time, colour));
            if (Feed.Count > 6) Feed.RemoveAt(0);
        }

        void Tell(PartyNews n)
        {
            if (hosting && session != null && session.Others.Count > 0)
            {
                // How it stands goes first, or they'd hear of things that hadn't happened yet.
                Sim.Write(session.Word(HerdWord.Party));
                foreach (var p in session.Others) session.Post(p, sure: true);
                PartyTalk.Write(session.Word(HerdWord.PartyNews), n);
                foreach (var p in session.Others) session.Post(p, sure: true);
            }
            Show(n);
        }

        void Show(in PartyNews n)
        {
            var s = run.Config.sound;
            void Play(SoundSet set, Vector3? at, float loud = 1f, float pitch = 1f) { if (sound != null && set != null) sound.Play(set, at ?? run.Player.transform.position, loud, pitch); }
            bool me = n.who == Me, mine = n.other == Me;
            string who = n.who >= 0 ? me ? "You" : NameOf(n.who) : "", other = n.other >= 0 ? mine ? "you" : NameOf(n.other) : "";
            Vector3? there = n.who >= 0 ? Shown(n.who) : null, theirs = n.other >= 0 ? Shown(n.other) : null;
            Color colour = n.who >= 0 ? ColourOf(n.who) : Cream;
            bool counts = Sim.Phase != PartyPhase.Lobby;
            string part = Grown(n.what, Sim.Game == PartyGame.HotPip ? Sim.PipBuild : Sim.Seat(n.who)?.build);
            switch (n.word)
            {
                case PartyWord.Grabbed:
                    Line($"{who} jammed Pip in {(me ? "your" : "their")} gun", colour);
                    if (there is { } g) { run.Gush(g + Vector3.up * 1.2f, 0.8f); Play(s?.surgerySlam, g); Play(s?.surgeryScream, g); }
                    if (me) Headline?.Invoke("You've got Pip!", counts ? "Everything's after you now. RUN" : "Nothing counts until the match starts", Gold);
                    squealIn = 4f;
                    break;
                case PartyWord.Loose:
                    if (n.who >= 0) Line(me ? "You've lost Pip" : $"{who} lost Pip", colour);
                    Play(s?.surgeryScream, Sim.PipAt, 1f, 1.12f);
                    run.Gush(Sim.PipAt + Vector3.up, 0.7f);
                    if (counts && n.who >= 0 && !me) Headline?.Invoke("Pip's loose!", null, Gold);
                    break;
                case PartyWord.Grew:
                    Line(n.what >= PartyNews.GunsFrom ? $"Pip turned into the {Called(n.what)}" : $"Pip grew {part}", Gold);
                    if (there is { } h) Bloom(h + Vector3.up * 1.1f);
                    Play(s?.mutationGain, there);
                    if (me) Headline?.Invoke(part + "!", null, Gold);
                    break;
                case PartyWord.Gained:
                    if (n.what >= PartyNews.GunsFrom && me) Headline?.Invoke(Called(n.what) + "!", "Pip's outgrown his gun", Gold);
                    else if (me) Headline?.Invoke(part + "!", About(n.what), Gold);
                    else Line($"{who} grew {part}", colour);
                    if (there is { } b) Bloom(b + Vector3.up * 1.1f);
                    if (me) { Play(s?.mutationGain, null); run.Gun.Startle(); }
                    break;
                case PartyWord.Killed:
                    Line(me ? $"You killed {other}" : $"{who} killed {other}", colour);
                    if (!mine && theirs is { } dead) run.Gush(dead + Vector3.up * 0.9f, 1.5f);
                    Play(s?.enemyDeath, theirs, 1f, 0.8f);
                    if (me) run.GotOne();
                    if (me && Sim.Seat(Me) is { monster: > 0f }) { health.Heal(cfg.monsterEats); Line($"You ate {other}. +{cfg.monsterEats:0} health", Gold); }
                    break;
                case PartyWord.Fell:
                    Line(me ? "You died" : $"{who} died", colour);
                    if (!me && there is { } f) run.Gush(f + Vector3.up * 0.9f, 1.5f);
                    break;
                case PartyWord.Ripped:
                    Line(me ? $"You ripped off {other}'s {Called(n.what)}" : mine ? $"{who} ripped off your {Called(n.what)}" : $"{who} ripped off {other}'s {Called(n.what)}", colour);
                    if (theirs is { } torn) { run.Gush(torn + Vector3.up * 0.5f, 1.1f); Play(s?.surgeryRip, torn); }
                    if (me) Headline?.Invoke(Called(n.what) + "!", $"It was {other}'s", Gold);
                    break;
                case PartyWord.Monster:
                    Headline?.Invoke(me ? "You're the monster!" : $"{who} is the monster!", me ? $"Stay alive for {cfg.monsterSeconds:0} seconds. Eat somebody" : $"Kill them in {cfg.monsterSeconds:0} seconds! Everybody who helps gets a part", Blood);
                    Play(s?.angry, null);
                    break;
                case PartyWord.MonsterFell:
                    Headline?.Invoke("The monster's down!", null, Gold);
                    break;
                case PartyWord.Night:
                    string big = n.what % cfg.bigEvery == 0 ? "Something big's coming" : null;
                    if (Sim.BossOn(n.what)) Headline?.Invoke($"Night {n.what}: {cfg.bossNightTitle}", Sim.ToadOn(n.what) ? cfg.toadLine : cfg.brassLine, Blood);
                    else Headline?.Invoke(Sim.T is { } on ? $"Night {n.what}: {on.title}" : $"Night {n.what}", Sim.T is { } what ? big != null ? $"{what.line} And something big" : what.line : big, Cream);
                    if (Seat is { half: true } && !health.IsDead) health.Restore(health.Max * cfg.bargainHalf);
                    Play(s?.runStart, null);
                    break;
                case PartyWord.Dawn:
                    bool earned = n.what < PartySim.BadDawn;
                    Headline?.Invoke(earned ? "Dawn" : "Dawn, just about", earned ? "You lived! Now choose one of these" : "You didn't kill them all. No reward, and they'll be back tomorrow", earned ? Gold : Blood);
                    if (health.Down) health.GetUp(1f);
                    if (!health.IsDead) health.Heal(health.Max * cfg.dawnHeals);
                    break;
                case PartyWord.Picked:
                    Play(s?.runStart, null);   // it's up with the countdown
                    break;
                case PartyWord.Spot:
                    Headline?.Invoke("Pip likes it over there!", $"He counts {cfg.spotTimes:0.#} times as fast in the light", Gold);
                    Play(s?.mutationGain, Sim.SpotAt, 1f, 0.8f);
                    break;
                case PartyWord.Prize:
                    if (n.what >= 1 && n.what <= cfg.prices.Count) Line($"{who} took a bargain. {cfg.prices[n.what - 1]}", Blood);
                    break;
                case PartyWord.Swapped:
                    Headline?.Invoke("Swap!", "You're wearing somebody else's parts now", Gold);
                    Play(s?.surgeryRip, null);
                    run.Gush(run.Player.transform.position + Vector3.up, 1.1f);
                    break;
                case PartyWord.NewGuns:
                    Headline?.Invoke(Called(n.what) + "!", Sim.Game == PartyGame.HotPip ? "Pip's changed again" : "That's everybody's gun now", Gold);
                    Play(s?.mutationGain, null);
                    break;
                case PartyWord.Big:
                    Headline?.Invoke("Something big!", Sim.Game == PartyGame.OrganGrinder ? "Hurt it and you grow a part. Kill it and you grow two" : null, Blood);
                    Play(s?.angry, null);
                    break;
                case PartyWord.Hot:
                    Line(me ? "Pip's burning you" : $"Pip's burning {who}", Blood);
                    if (me) Headline?.Invoke("He's burning you!", "Throw him away with " + Buttons.Name(Act.Interact) + ", or cook", Blood);
                    Play(s?.surgeryScream, there, 1f, 1.1f);
                    break;
                case PartyWord.LastBit:
                    Headline?.Invoke("Last minute!", $"Pip counts for {cfg.lastTimes:0.#} times as much", Blood);
                    Play(s?.angry, null);
                    break;
                case PartyWord.Won: Over(n, me, who); Play(s?.runEnd, null); break;
            }
        }

        /// <summary>What a part does, in a line.</summary>
        public string About(int part)
        {
            if (part < 0 || part >= run.Config.campaign.grafts.Count) return null;
            var g = run.Config.campaign.grafts[part];
            return g == null ? null : !string.IsNullOrEmpty(g.summary) ? g.summary : g.rankText.Length > 0 ? g.rankText[0] : null;
        }

        // ---------- the crown ----------

        Transform crown;
        int crowned = -1;

        /// <summary>Whoever's won the most, or -1.</summary>
        public int Champion => PartyAwards.Champion(Sim.Seats);

        // On whoever's ahead. Everybody works that out for themselves.
        void Crown()
        {
            // The last match's titles go with it.
            if (Sim.Phase != PartyPhase.Over) titles = null;
            int who = Champion;
            // Gone with the head it was on: they've left, or they've been put together again.
            if (crown == null || who != crowned)
            {
                if (crown != null) Destroy(crown.gameObject);
                (crown, crowned) = (null, who);
            }
            if (crown != null || who < 0 || !cfg.crown.IsSet) return;
            var head = who == Me ? run.BodyMotion != null ? run.BodyMotion.Head : null : View(who) is { Here: true } v ? v.Head : null;
            var body = who == Me ? run.Player.transform : View(who) is { } them ? them.transform : null;
            var motor = who == Me ? run.Player.Motor : View(who) is { } other ? other.Motor : null;
            // Not while they're upside down, or on the floor.
            bool up = who == Me ? run.BodyMotion != null && run.BodyMotion.Standing && !run.Player.Fallen : View(who) is { Standing: true };
            if (!up || head == null || body == null || motor == null || motor.State != MoveState.Run || motor.Airborne || Sim.Seat(who) is not { alive: true }) return;
            crown = new GameObject("Crown").transform;
            var model = cfg.crown.Spawn(crown, "Model");
            mats.Convert(model);
            Bounds box = default;
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) if (!any) (box, any) = (r.bounds, true); else box.Encapsulate(r.bounds);
            // It's made for somebody a good deal bigger, and it isn't in the middle of itself: by the middle of its brim, then.
            model.transform.position -= new Vector3(box.center.x, box.min.y, box.center.z);
            crown.localScale = Vector3.one * (cfg.crownWide / Mathf.Max(0.05f, box.size.x));
            var turn = Quaternion.Euler(0f, body.eulerAngles.y, 0f);
            crown.SetPositionAndRotation(head.position + turn * cfg.crownAt, turn * Quaternion.Euler(cfg.crownLean));
            crown.SetParent(head, true);
            Bloom(crown.position);
        }

        /// <summary>What everybody's called, in the seats' order. Worked out once, when it's over.</summary>
        public string TitleOf(int slot)
        {
            if (Sim.Phase != PartyPhase.Over) return null;
            // Or somebody's come in at the end of it.
            if (titles == null || !titles.ContainsKey(slot))
            {
                titles = new Dictionary<int, string>();
                var given = PartyAwards.Give(cfg.awards, cfg.otherwise, Sim.Game, Sim.Seats, Sim.Winner);
                for (int i = 0; i < given.Length; i++) titles[Sim.Seats[i].slot] = given[i];
            }
            return titles.TryGetValue(slot, out var title) ? title : null;
        }
        Dictionary<int, string> titles;

        /// <summary>This player's beaten what this many of them had managed before.</summary>
        public bool NewBest { get; private set; }

        void Over(in PartyNews n, bool me, string who)
        {
            if (Sim.Game != PartyGame.LastCamp && n.who < 0) { Headline?.Invoke("Nobody wins!", "It's a tie", Cream); return; }
            if (Sim.Game != PartyGame.LastCamp)
            {
                int now = Champion;
                string crownSays = now < 0 ? "Tied on wins, so nobody gets the crown" : now != n.who ? $"{(now == Me ? "You've" : NameOf(now) + " has")} still got the crown"
                    : crowned == now ? me ? "You keep the crown" : "They keep the crown" : me ? "The crown's yours" : "And takes the crown";
                Headline?.Invoke(me ? "You win!" : $"{who} wins!", crownSays, me ? Gold : ColourOf(Mathf.Max(0, n.who)));
                return;
            }
            int players = Sim.Seats.Count, nights = Mathf.Max(0, n.what);
            NewBest = nights > GameSettings.BestNight(players);
            if (NewBest) GameSettings.SetBestNight(players, nights);
            Headline?.Invoke(nights == 1 ? "You lasted 1 night" : $"You lasted {nights} nights", NewBest ? "Your best yet" : $"Best with {(players == 1 ? "one" : players.ToString())} of you: {GameSettings.BestNight(players)}", Blood);
        }

        // Something's grown on somebody: a burst off them.
        void Bloom(Vector3 at)
        {
            int c = run.FxColor(Gold);
            run.Fx.Spawn(at, 0.3f, 2.2f, 0.3f, c, 0.6f);
            for (int i = 0; i < 14; i++) run.Fx.SpawnShard(at, UnityEngine.Random.onUnitSphere * 4f + Vector3.up * 2f, 12f, 0.09f, 0.7f, c);
        }
    }
}
