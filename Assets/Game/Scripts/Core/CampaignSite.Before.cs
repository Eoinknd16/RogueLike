using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The campaign before there's a gun: creatures to pet, who come along afterwards, flowers for them to wear, and
    /// toadlets to take home. The moment Pip's in the gun they all see it, back away, and come for whoever's heldFlower it.
    /// </summary>
    public partial class CampaignSite
    {
        const string ToadletsFlag = "toadlets", WhichToadletsFlag = "toadlets_which";   // how many are home, and one bit for each

        sealed class Friend
        {
            public int id, generation;
            public PetSpecies how;
            public Tagalong walk;
            public Gait gait;
            public Transform flower;
            public float pettedAt, goesIn, health, backsTo;
        }

        sealed class Heart { public Transform t; public Vector3 way; public float age, size, turn; }

        /// <summary>A flower nobody's wearing any more.</summary>
        sealed class Fallen { public Transform t; public Vector3 way, spin; public bool lies; }

        Trail trail;
        Ducklings ducklings;
        Fireflies flies;
        readonly List<Friend> friends = new();
        readonly List<Transform> flowers = new();
        readonly List<Heart> hearts = new();
        readonly List<Fallen> fallen = new();
        readonly List<int> nearby = new();
        Transform heldFlower;
        bool shotAt;

        // Whoever's being petted.
        int petId = -1, petGeneration;
        PetSpecies petHow;
        Friend petFriend;
        float petT, petSince, strokeIn, petFrom, petHeight, turnedAt = -1f;
        bool petSounded, petAfter, petLoved, petBuried, petLurks, petHurry, giving;

        /// <summary>True once they've made a friend, for the notebook's tip.</summary>
        public bool WroteItDown { get; private set; }
        /// <summary>What they're seen through.</summary>
        public ThirdPersonCamera View { get; set; }
        /// <summary>Everything stops making a noise, for this many seconds.</summary>
        public event System.Action<float> Hushed;

        // Pip's no creature of the horde's, so he's petted by himself.
        float pipFor = -1f, pipPettedAt = -100f, stoodFor;

        bool Petting_ => petId >= 0 || pipFor >= 0f;
        static string PetKey(EnemyFamilyConfig species) => "once/pet/" + CampaignSession.SpeciesOf(species);
        /// <summary>They made friends with one of these once, before they had a gun.</summary>
        public bool WasFriendly(EnemyFamilyConfig species) => session.HasReceipt(PetKey(species));

        int ToadletsHome => session.GetFlag(CampRegion, ToadletsFlag) - (ducklings != null ? ducklings.OnTheWay : 0);

        void InitBefore()
        {
            var b = cfg.before;
            if (b == null || !InOpening || session.Visiting || run.Map == null) return;
            trail = new Trail();
            trail.Step(run.Player.transform.position);
            foreach (var p in b.species) WroteItDown |= p.species != null && WasFriendly(p.species);
            if (b.fireflies > 0) flies = Fireflies.Build(b, mats, transform, run.Player.transform, OnGround);
            int home = session.GetFlag(CampRegion, ToadletsFlag), which = session.GetFlag(CampRegion, WhichToadletsFlag);
            if (which == 0 && home > 0) which = (1 << home) - 1;   // from before it was written down which
            if (cfg.toad != null && cfg.toad.family != null && hasCamp && home < b.toadletsAt.Count)
            {
                ducklings = Ducklings.Build(b, cfg.toad, mats, transform, run.Player.transform, trail, OnGround, InCamp(cfg.camp.penAt), cfg.camp.penRadius, which);
                ducklings.Called += (p, pitch) => PlaySound?.Invoke(b.peep, p, pitch);
                ducklings.AllIn += () =>
                {
                    shownKeeps = -1;
                    ShowKeeps();
                    // Not in the middle of all that.
                    if (turnedAt < 0f) Announced?.Invoke(b.homeTitle, b.homeLine);
                };
            }
            for (int i = 0; b.flower.IsSet && i < b.flowersAt.Count; i++)
                for (int k = 0; k < b.flowersEach; k++)
                {
                    float a = k * 2.39996f + i, r = b.flowerPatch * Mathf.Sqrt((k + 0.4f) / b.flowersEach);
                    var f = Flower("Flower");
                    f.SetPositionAndRotation(OnGround(new Vector3(b.flowersAt[i].x + Mathf.Cos(a) * r, 0f, b.flowersAt[i].y + Mathf.Sin(a) * r)), Quaternion.Euler(9f * Mathf.Sin(k * 5f), k * 77f, 9f * Mathf.Cos(k * 3f)));
                    f.localScale = Vector3.one * (0.85f + 0.3f * Mathf.Repeat(k * 0.618f, 1f));
                    flowers.Add(f);
                }
            run.Sim.Gun.Fired += HeardAShot;
        }

        void EndBefore()
        {
            if (run != null && run.Sim != null) run.Sim.Gun.Fired -= HeardAShot;
        }

        void HeardAShot() => shotAt |= turnedAt >= 0f;

        Transform Flower(string name)
        {
            var f = new GameObject(name).transform;
            f.SetParent(transform, false);
            mats.Convert(cfg.before.flower.Spawn(f, "Model"));
            return f;
        }

        // Every frame, whatever else they're near.
        void TickBefore(Vector3 feet)
        {
            if (trail == null) return;
            float dt = Time.deltaTime;
            if (trail.Step(feet)) GatherRound(feet);
            stoodFor = input.Move.sqrMagnitude > 0.02f ? 0f : stoodFor + dt;
            if (petId >= 0) TickPetting(dt);
            else if (pipFor >= 0f) TickPip(dt);
            if (turnedAt >= 0f) TickTurn(feet, dt);
            else LeadFriends(feet, dt);
        }

        // ---------- coming along ----------

        // They've gone through a door, and so has everybody with them. Behind them, not on top of them.
        void GatherRound(Vector3 feet)
        {
            Vector3 back = -run.Player.transform.forward;
            Vector3 Place(int n)
            {
                // Rows of four, spreading out.
                for (float far = 2.2f + 1.3f * (n / 4); far > 0.5f; far *= 0.6f)
                {
                    Vector3 p = feet + Quaternion.Euler(0f, (n % 4 - 1.5f) * 34f + n / 4 * 15f, 0f) * back * far;
                    if (ground == null || ground.Walkable(p) && Mathf.Abs(ground.Height(p) - feet.y) < 1.5f) return OnGround(p);
                }
                return feet;
            }
            int first = 0;
            if (ducklings != null)
            {
                ducklings.Gather(Place);
                first = ducklings.Following;
            }
            for (int i = 0; i < friends.Count; i++) friends[i].walk.Put(Place(first + i) + Vector3.up * friends[i].gait.hover);
        }

        Gait GaitOf(EnemyFamilyConfig f) => new()
        {
            hops = f.movement == EnemyMovement.Hop, pace = cfg.before.pace, hop = cfg.before.hop,
            hopSeconds = f.hopDuration, hopHeight = f.hopHeight, hopRest = 0.3f, hover = f.movement == EnemyMovement.Float ? f.floatHeight : 0f,
        };

        bool Still(Friend f) => run.Horde.IsAlive(f.id) && run.Horde.Generation[f.id] == f.generation;

        void LeadFriends(Vector3 feet, float dt)
        {
            var b = cfg.before;
            float back = Mathf.Max(b.firstBehind, ducklings != null ? ducklings.LineLength + b.gap : 0f);
            for (int i = 0; i < friends.Count; i++, back += b.gap)
            {
                var f = friends[i];
                if (!Still(f)) { Drop(f); friends.RemoveAt(i--); continue; }
                if (f.id == petId) continue;
                f.walk.Follow(trail, back, f.gait, b.lostAt, dt, OnGround, feet);
                PutFriend(f);
            }
        }

        void PutFriend(Friend f)
        {
            var horde = run.Horde;
            var fam = horde.FamilyConfig(horde.Family[f.id]);
            float bob = f.gait.hover > 0f ? Mathf.Sin((Time.time * fam.bobSpeed + f.id * 0.618f) * Mathf.PI * 2f) * fam.bobHeight : 0f;
            horde.Lead(f.id, f.walk.at + Vector3.up * bob, f.walk.Facing);
            horde.HopTime[f.id] = f.gait.hops && f.walk.hop >= 0f ? f.walk.hop * fam.hopDuration : -1f;
        }

        // ---------- petting ----------

        // True when there's somebody to be nice to.
        bool UseBefore(Vector3 feet)
        {
            var b = cfg.before;
            if (trail == null || !InOpening) return false;
            if (Petting_) return true;
            if (ducklings != null)
            {
                int lost = ducklings.Near(feet);
                if (lost >= 0)
                {
                    Prompt = b.lost;
                    if (input.InteractPressed) FindToadlet(lost);
                    return true;
                }
                Vector3 pen = InCamp(cfg.camp.penAt) - feet;
                if (ducklings.Following > 0 && pen.x * pen.x + pen.z * pen.z < b.penReach * b.penReach)
                {
                    Prompt = b.letIn;
                    if (input.InteractPressed) LetToadletsIn(false);
                    return true;
                }
            }
            int who = Nearest(feet, out var how, out var friend);
            if (who >= 0)
            {
                bool give = heldFlower != null && how.follows && friend?.flower == null && !run.Horde.IsElder(who);
                Prompt = give ? b.give : how.verb;
                if (input.InteractPressed) BePetted(who, how, friend, give);
                return true;
            }
            float least = b.flowerReach * b.flowerReach;
            Transform flower = null;
            if (heldFlower == null) foreach (var f in flowers) if ((f.position - feet).sqrMagnitude < least) (least, flower) = ((f.position - feet).sqrMagnitude, f);
            if (flower == null)
            {
                // He's always there, so only when there's nothing else, and they've stopped.
                if (step != OpeningStep.FoundPip || pip == null || stoodFor < b.pipWaits || Time.time - pipPettedAt <= b.pipAgain || !Near(feet, pip.transform.position, b.reach + 1.2f)) return false;
                Prompt = b.petPip;
                if (input.InteractPressed) PetPip();
                return true;
            }
            Prompt = b.pick;
            if (!input.InteractPressed) return true;
            flowers.Remove(flower);
            PlaySound?.Invoke(b.picked, flower.position, 1f);
            Destroy(flower.gameObject);
            heldFlower = Flower("Held Flower");
            if (BodyMotion != null) BodyMotion.Carried = heldFlower;
            return true;
        }

        // Whoever's in reach that would like it, the one in front first.
        int Nearest(Vector3 feet, out PetSpecies how, out Friend friend)
        {
            how = null;
            friend = null;
            var b = cfg.before;
            var horde = run.Horde;
            nearby.Clear();
            horde.QueryRadius(feet, b.reach + horde.MaxRadius + 0.5f, nearby);
            float least = float.MaxValue;
            int best = -1;
            Vector3 way = run.Player.transform.forward;
            foreach (int id in nearby)
            {
                if (!horde.IsAlive(id) || horde.Driven[id] || horde.EchoOf[id] >= 0 || horde.Awake[id] || horde.Grabbed[id] || horde.Flying[id]) continue;
                var f = friends.Find(x => x.id == id && Still(x));
                if (f == null && horde.Led[id] || f != null && Time.time - f.pettedAt < (heldFlower != null && f.flower == null ? 0.5f : b.again)) continue;
                if (run.Sim.Elites != null && run.Sim.Elites.All.Exists(e => e.id == id)) continue;
                Vector3 to = horde.Position[id] - feet;
                float up = to.y;
                to.y = 0f;
                float skin = to.magnitude - horde.Radius(id);
                if (skin > b.reach || up > 3.6f || up < -1.6f) continue;
                var s = b.Find(horde.FamilyConfig(horde.Family[id]));
                if (s == null) continue;
                float score = skin - 0.9f * Vector3.Dot(to.normalized, way);
                if (score < least) (least, best, how, friend) = (score, id, s, f);
            }
            return best;
        }

        void BePetted(int id, PetSpecies how, Friend friend, bool give)
        {
            var horde = run.Horde;
            if (friend == null && !horde.Befriend(id)) return;
            (petId, petGeneration, petHow, petFriend, giving) = (id, horde.Generation[id], how, friend, give);
            (petT, petSince, strokeIn, petSounded, petAfter, petLoved, petHurry) = (0f, 0f, 0f, false, false, false, false);
            (petBuried, petLurks) = (horde.Burrow[id] > 0.5f, horde.Lurking[id]);
            petHeight = horde.Position[id].y - OnGround(horde.Position[id]).y;
            Vector3 face = horde.Facing[id];
            petFrom = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            run.Player.ControlEnabled = false;
            // Down to it, unless it's come down to them.
            run.Player.Kneeling = horde.Scale[id] < 1.5f;
        }

        void TickPetting(float dt)
        {
            var horde = run.Horde;
            var b = cfg.before;
            if (!horde.IsAlive(petId) || horde.Generation[petId] != petGeneration) { StopPetting(false); return; }
            var fam = horde.FamilyConfig(horde.Family[petId]);
            float r = horde.Radius(petId);
            // They needn't stay for all of it.
            if (petSince > 0.7f && input.Move.sqrMagnitude > 0.2f) LeaveOff();
            petSince += dt;
            petT += dt * (petHurry ? 3f : 1f) / petHow.seconds;
            if (petT >= 1f) { StopPetting(true); return; }

            // Face to face, and anything that hovers comes down to be reached.
            Vector3 at = horde.Position[petId], me = run.Player.transform.position, to = me - at;
            to.y = 0f;
            float turn = Mathf.LerpAngle(petFrom, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, Mathf.SmoothStep(0f, 1f, petSince / 0.35f));
            float low = Mathf.Min(petHeight, 0.55f), down = Mathf.SmoothStep(0f, 1f, petT / 0.2f) * (1f - Mathf.SmoothStep(0f, 1f, (petT - 0.84f) / 0.16f));
            at.y = OnGround(at).y + (fam.movement == EnemyMovement.Float ? Mathf.Lerp(petHeight, low, down) : 0f);
            horde.HopTime[petId] = -1f;
            horde.Lead(petId, at, Quaternion.Euler(0f, turn, 0f) * Vector3.forward);
            if (petBuried) horde.Burrow[petId] = Petting.Under(petT);
            run.Posed[petId] = Petting.Pose(petHow.reaction, petT, petSince);
            if (!petHurry)
            {
                run.Player.LookHere = at;
                if (View != null) (View.BesideFrom, View.Beside) = (BodyMotion != null ? BodyMotion.FreeSide : 0f, at);
            }

            // A hand on it, again and again.
            Vector3 top = at + Vector3.up * (r * 1.5f) + to.normalized * (r * 0.75f);
            if ((strokeIn -= dt) <= 0f && !petHurry && petT < 0.8f)
            {
                strokeIn = b.strokeEvery;
                if (BodyMotion != null) BodyMotion.Reach(top + 0.12f * Random.insideUnitSphere);
            }
            if (!petSounded && petT >= petHow.soundAt) { petSounded = true; PlaySound?.Invoke(petHow.sound, at, 1f); }
            if (!petAfter && petT >= petHow.afterAt) { petAfter = true; PlaySound?.Invoke(petHow.after, at, 1f); }
            Mess(at, r, dt);
            if (petT > 0.42f && !petLoved)
            {
                petLoved = true;
                for (int i = 0; i < b.hearts; i++) Love(at + Vector3.up * (r * 2f), r);
                if (giving) PutOn(petId);
            }
        }

        void PetPip()
        {
            (pipFor, petSince, strokeIn, petLoved, petHurry) = (0f, 0f, 0f, false, false);
            pip.Petted = true;
            run.Player.ControlEnabled = false;
            run.Player.Kneeling = true;
            PlaySound?.Invoke(cfg.before.pipSound, pip.transform.position, 1f);
        }

        void TickPip(float dt)
        {
            var b = cfg.before;
            if (pip == null) { StopPip(); return; }
            petSince += dt;
            pipFor += dt * (petHurry ? 3f : 1f) / b.pipSeconds;
            if (petSince > 0.7f && input.Move.sqrMagnitude > 0.2f) LeaveOff();
            if (pipFor >= 1f) { StopPip(); return; }
            Vector3 at = pip.transform.position;
            if (petHurry) return;
            run.Player.LookHere = at;
            if (View != null) (View.BesideFrom, View.Beside) = (BodyMotion != null ? BodyMotion.FreeSide : 0f, at);
            if ((strokeIn -= dt) <= 0f && pipFor < 0.8f)
            {
                strokeIn = b.strokeEvery;
                if (BodyMotion != null) BodyMotion.Reach(at + Vector3.up * 0.75f + 0.1f * Random.insideUnitSphere);
            }
            if (petLoved || pipFor < 0.4f) return;
            petLoved = true;
            for (int i = 0; i < b.hearts; i++) Love(at + Vector3.up * 0.9f, 0.5f);
            PlaySound?.Invoke(b.pipSound, at, 1.2f);
        }

        void StopPip()
        {
            LeaveOff();
            pipFor = -1f;
            pipPettedAt = Time.time;
            if (pip != null) pip.Petted = false;
            WroteItDown = true;
        }

        bool petDone;

        // What comes off each of them.
        void Mess(Vector3 at, float r, float dt)
        {
            bool now = petT > 0.4f;
            Vector3 head = at + Vector3.up * (r * 2f);
            switch (petHow.reaction)
            {
                case PetReaction.Fizz:
                    if (petT < 0.6f && Random.value < dt * 40f * petT) run.Fx.SpawnShard(head, Random.insideUnitSphere * 2f + Vector3.up * 2.4f, 7f, 0.07f, 0.5f, run.FxColor(new Color(1f, 0.75f, 0.25f)));
                    if (petT > 0.62f && !petDone) { petDone = true; for (int i = 0; i < 7; i++) run.Fx.SpawnShard(head, Random.insideUnitSphere * 0.8f + Vector3.up, -0.3f, 0.3f, 1.3f, run.SoftFx(new Color(1f, 1f, 1f, 0.35f))); }
                    break;
                case PetReaction.Zap:
                    if (now && !petDone)
                    {
                        petDone = true;
                        if (BodyMotion != null) BodyMotion.Jolt(at, 0.25f);
                        for (int i = 0; i < 14; i++) run.Fx.SpawnShard(at + Vector3.up * r, Random.onUnitSphere * 3.6f, 0f, 0.07f, 0.28f, run.FxColor(new Color(0.55f, 0.95f, 1f)));
                    }
                    break;
                case PetReaction.Prick:
                    if (now && !petDone) { petDone = true; if (BodyMotion != null) BodyMotion.Jolt(at, 0.12f); }
                    break;
                case PetReaction.Twirl:
                    if (petT < 0.85f && Random.value < dt * 16f) run.Fx.SpawnShard(head, Random.insideUnitSphere * 1.6f + Vector3.up * 0.6f, 0.6f, 0.1f, 1.2f, run.FxColor(new Color(0.8f, 0.6f, 1f)));
                    break;
                case PetReaction.Peek:
                    if (petT is > 0.1f and < 0.3f && Random.value < dt * 50f) run.Fx.SpawnShard(at, Random.insideUnitSphere * 1.6f + Vector3.up * 2.6f, 9f, 0.12f, 0.8f, run.FxColor(new Color(0.93f, 0.62f, 0.3f)));
                    break;
            }
        }

        // Up they get, and it finishes in its own time.
        void LeaveOff()
        {
            if (petHurry) return;
            petHurry = true;
            if (View != null) View.Beside = null;
            run.Player.LookHere = null;
            run.Player.Kneeling = false;
            run.Player.ControlEnabled = true;
        }

        void StopPetting(bool done)
        {
            var horde = run.Horde;
            LeaveOff();
            int id = petId;
            run.Posed.Remove(id);
            petId = -1;
            petDone = false;
            if (!done) return;
            if (petBuried) horde.Burrow[id] = 1f;
            horde.Lurking[id] = petLurks;
            session.Once("pet/" + CampaignSession.SpeciesOf(petHow.species));
            WroteItDown = true;
            if (petFriend != null) { petFriend.pettedAt = Time.time; petFriend.walk.Put(horde.Position[id]); return; }
            if (!petHow.follows || horde.IsElder(id)) { horde.SetFree(id); return; }
            ComeAlong(id);
        }

        Friend ComeAlong(int id)
        {
            var horde = run.Horde;
            var b = cfg.before;
            Vector3 face = horde.Facing[id];
            var f = new Friend
            {
                id = id, generation = horde.Generation[id], how = petHow, gait = GaitOf(horde.FamilyConfig(horde.Family[id])), pettedAt = Time.time,
                walk = new Tagalong(horde.Position[id], Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg), flower = worn,
            };
            worn = null;
            friends.Add(f);
            // Somebody has to go home, and it isn't anybody with a flower on.
            if (friends.Count > b.mostAlong)
            {
                var first = friends.Find(x => x.flower == null) ?? friends[0];
                if (Still(first)) horde.SetFree(first.id);
                Drop(first);
                friends.Remove(first);
            }
            return f;
        }

        // ---------- a flower to wear ----------

        Transform worn;   // on somebody who isn't a friend quite yet

        void PutOn(int id)
        {
            if (heldFlower == null) return;
            if (BodyMotion != null) BodyMotion.Carried = null;
            if (petFriend != null) petFriend.flower = heldFlower;
            else worn = heldFlower;
            heldFlower.name = "Worn Flower";
            heldFlower = null;
            PlaySound?.Invoke(cfg.before.picked, run.Horde.Position[id], 1.25f);
            if (session.Once("flower")) Announced?.Invoke(cfg.before.givenTitle, cfg.before.givenLine);
        }

        void Wear(Transform flower, int id)
        {
            var b = cfg.before;
            var horde = run.Horde;
            var fam = horde.FamilyConfig(horde.Family[id]);
            float s = horde.Scale[id], r = horde.Radius(id);
            float top = fam.model.mesh != null ? (fam.model.mesh.bounds.max.y * fam.model.scale + fam.model.offset.y) * s : r * 2f;
            run.Posed.TryGetValue(id, out var p);
            Vector3 facing = horde.Facing[id];
            facing.y = 0f;
            var turn = (facing.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(facing) : Quaternion.identity) * Quaternion.Euler(p.pitch, p.twist, p.roll);
            Vector3 feet = horde.Position[id] + Vector3.up * (p.lift * r), up = Vector3.up * (top * (1f + p.tall));
            float mid = fam.model.mesh != null ? (fam.model.mesh.bounds.center.y * fam.model.scale + fam.model.offset.y) * s : r;
            if (p.over) feet += Vector3.up * mid - turn * Vector3.up * mid;
            float sunk = cfg.hunts != null ? cfg.hunts.species.Find(x => x.species == fam)?.hatSunk ?? 0f : 0f;
            flower.SetPositionAndRotation(feet + turn * (up + new Vector3(b.flowerAt.x, b.flowerAt.y - sunk, b.flowerAt.z) * r), turn * Quaternion.Euler(b.flowerLean));
            flower.localScale = Vector3.one * (r * b.flowerSize);
        }

        // It comes off whoever was wearing it.
        void Drop(Friend f)
        {
            if (f.flower == null) return;
            fallen.Add(new Fallen { t = f.flower, way = new Vector3(Random.Range(-1f, 1f), 4.2f, Random.Range(-1f, 1f)), spin = new Vector3(Random.Range(-160f, 160f), 90f, Random.Range(-160f, 160f)) });
            f.flower = null;
        }

        // After everything's moved.
        void TickFlowers()
        {
            if (trail == null) return;
            float dt = GameMenu.Frozen ? 0f : Time.deltaTime;
            foreach (var f in friends) if (f.flower != null && Still(f)) Wear(f.flower, f.id);
            if (worn != null)
            {
                if (petId >= 0) Wear(worn, petId);
                else { fallen.Add(new Fallen { t = worn, way = Vector3.up * 3f, spin = Vector3.one * 60f }); worn = null; }
            }
            foreach (var f in fallen)
            {
                if (f.lies || dt <= 0f) continue;
                // A flower doesn't drop like a stone.
                f.way = Vector3.MoveTowards(f.way + Vector3.down * (9f * dt), new Vector3(0f, -1.9f, 0f), 5f * dt);
                Vector3 p = f.t.position + f.way * dt;
                float floor = OnGround(p).y + 0.04f;
                f.t.Rotate(f.spin * dt, Space.Self);
                if (p.y <= floor)
                {
                    p.y = floor;
                    f.lies = true;
                    f.t.rotation = Quaternion.Euler(74f, f.t.eulerAngles.y, 0f);
                }
                f.t.position = p;
            }
            for (int i = hearts.Count - 1; i >= 0; i--)
            {
                var h = hearts[i];
                h.age += dt / cfg.before.heartSeconds;
                if (h.age >= 1f) { Destroy(h.t.gameObject); hearts.RemoveAt(i); continue; }
                h.t.position += (h.way + new Vector3(Mathf.Sin(h.age * 9f + h.turn), 0f, Mathf.Cos(h.age * 7f + h.turn)) * 0.35f) * dt;
                h.t.rotation = Quaternion.Euler(0f, h.turn * 57f + 130f * h.age, 0f);
                h.t.localScale = Vector3.one * (h.size * Mathf.SmoothStep(0f, 1f, h.age / 0.16f) * (1f - Mathf.SmoothStep(0f, 1f, (h.age - 0.7f) / 0.3f)));
            }
        }

        void Love(Vector3 from, float r)
        {
            if (!cfg.before.heart.IsSet) return;
            var t = new GameObject("Heart").transform;
            t.SetParent(transform, false);
            t.position = from + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.2f, 0.3f), Random.Range(-0.6f, 0.6f)) * r;
            t.localScale = Vector3.zero;
            mats.Convert(cfg.before.heart.Spawn(t, "Model"));
            hearts.Add(new Heart { t = t, way = Vector3.up * Random.Range(0.7f, 1.4f), size = Random.Range(0.75f, 1.25f), turn = Random.value * 6f, age = -0.25f * Random.value });
        }

        // ---------- toadlets ----------

        void FindToadlet(int i)
        {
            var b = cfg.before;
            ducklings.Take(i);
            WroteItDown = true;
            int found = ducklings.Found, of = ducklings.Count;
            if (found >= of && of > 1) Announced?.Invoke(b.allTitle, b.allLine);
            else if (found == 1) Announced?.Invoke(b.firstTitle, b.firstLine);
            else Announced?.Invoke(string.Format(b.nextTitle, found, of), b.nextLine);
        }

        void LetToadletsIn(bool frightened)
        {
            if (ducklings == null || ducklings.Following == 0) return;
            ducklings.LetIn(frightened);
            session.SetFlag(CampRegion, ToadletsFlag, ducklings.Homeward);
            session.SetFlag(CampRegion, WhichToadletsFlag, ducklings.HomeMask);
            session.Save();
        }

        /// <summary>The surgery's done, and saved. So is where the toadlets go, whatever happens while they watch it.</summary>
        public void HideToadlets() => LetToadletsIn(true);

        // ---------- and then there's a gun ----------

        void TheTurn()
        {
            if (trail == null || turnedAt >= 0f) return;
            var b = cfg.before;
            if (petId >= 0) StopPetting(false);
            else if (pipFor >= 0f) StopPip();
            turnedAt = 0f;
            shotAt = false;
            Hushed?.Invoke(b.quiet);
            if (flies != null) flies.Out();
            if (ducklings != null)
            {
                LetToadletsIn(true);
                ducklings.ForgetLost();
            }
            if (heldFlower != null)
            {
                if (BodyMotion != null) BodyMotion.Carried = null;
                fallen.Add(new Fallen { t = heldFlower, way = Vector3.up, spin = Vector3.one * 40f });
                heldFlower = null;
            }
            friends.RemoveAll(f => !Still(f));
            if (friends.Count > 0 && cfg.people != null && Person(cfg.people.turnSaidBy) is { } witness && (witness.transform.position - run.Player.transform.position).magnitude < 14f) StartCoroutine(SayLater(witness));
            // Whoever they gave a flower to, first.
            friends.Sort((x, y) => (y.flower != null).CompareTo(x.flower != null));
            for (int i = 0; i < friends.Count; i++)
            {
                friends[i].goesIn = b.backsAway + b.thenEvery * i;
                friends[i].health = run.Horde.Health[friends[i].id];
                Vector3 off = friends[i].walk.at - run.Player.transform.position;
                off.y = 0f;
                friends[i].backsTo = Mathf.Max(b.backsTo, off.magnitude + 1.6f);
            }
        }

        System.Collections.IEnumerator SayLater(PersonView who)
        {
            yield return new WaitForSeconds(cfg.before.backsAway * 0.6f);
            Speak(who, cfg.people.turnSays);
        }

        void TickTurn(Vector3 feet, float dt)
        {
            turnedAt += dt;
            var b = cfg.before;
            var horde = run.Horde;
            for (int i = friends.Count - 1; i >= 0; i--)
            {
                var f = friends[i];
                if (!Still(f)) { run.Posed.Remove(f.id); Drop(f); friends.RemoveAt(i); continue; }
                if (!horde.Led[f.id]) continue;   // it's coming for them already: only its flower's still ours to look after
                if (shotAt || turnedAt >= f.goesIn || horde.Health[f.id] < f.health - 0.01f)
                {
                    run.Posed.Remove(f.id);
                    horde.LetGo(f.id);
                    continue;
                }
                // Looking at it, and at them, and going backwards.
                f.walk.BackAway(feet, 1.9f, f.backsTo, f.gait, dt, ground, OnGround);
                PutFriend(f);
                run.Posed[f.id] = new PetPose { startle = 1f, pitch = -8f, tall = 0.06f, roll = 2.2f * Mathf.Sin(Time.time * 43f + f.id) };
            }
        }
    }
}
