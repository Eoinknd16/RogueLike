using System.Collections;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Learning a species without killing a hundred of it: a trial for each, and the board at the camp, where there's
    /// always somebody wanted. Whoever it is stands in a den somewhere with a hat on.
    /// </summary>
    public partial class CampaignSite
    {
        const int Posters = 3;

        sealed class Offer
        {
            public SpeciesHunt hunt;
            public string who, crime;
            public Transform sheet;
        }

        readonly List<Offer> offers = new();
        readonly List<Object> printed = new();   // textures and materials to throw away
        Transform board, hat;
        Mesh paper;
        bool printing;
        int offersFor = -1;
        int wanted = -1, wantedGeneration;
        float wantedIn, hatSunk;
        Vector3 hatWay, hatSpin;
        float hatLeft;

        /// <summary>The trial that last moved, how many count, and when. For the HUD.</summary>
        public (SpeciesHunt hunt, int now, float at) TrialNews { get; private set; } = (null, 0, -99f);
        /// <summary>Whoever's on the poster they took, and where that is. Null: no poster, or not there yet.</summary>
        public Vector3? WantedAt => wanted >= 0 && run.Horde.IsAlive(wanted) ? run.Horde.Position[wanted] + Vector3.up * (run.Horde.Radius(wanted) * 2.4f) : null;
        public ContractRecord Contract => session.Character.contract;
        /// <summary>They're near, awake and wanted: a name, how much is left of them, and their species. Null: no such luck.</summary>
        public (string who, float health01, EnemyFamilyConfig species)? WantedFight
        {
            get
            {
                var horde = run.Horde;
                if (wanted < 0 || !Contract.Active || !horde.IsAlive(wanted) || !horde.Awake[wanted] || horde.Generation[wanted] != wantedGeneration) return null;
                if ((horde.Position[wanted] - run.Player.transform.position).sqrMagnitude > 34f * 34f) return null;
                return (Contract.who, Mathf.Clamp01(horde.Health[wanted] / Mathf.Max(1f, horde.SpawnHealth[wanted])), horde.FamilyConfig(horde.Family[wanted]));
            }
        }

        void InitHunts()
        {
            var h = cfg.hunts;
            if (h == null) return;
            var trials = new TrialSim(h, run.Horde, run.Config.families)
            {
                IsOpen = x => session.TrialOpen(CampaignSession.SpeciesOf(x.species)),
                Have = x => session.TrialCount(CampaignSession.SpeciesOf(x.species)),
            };
            run.Sim.Trials = trials;
            trials.Counted += OnTrial;
            run.Horde.Killed += OnMaybeWanted;
            if (!hasCamp || !h.board.IsSet) return;
            board = new GameObject("Wanted Board").transform;
            board.SetParent(transform, false);
            board.SetPositionAndRotation(InCamp(h.boardAt), Quaternion.Euler(0f, h.boardYaw, 0f));
            mats.Convert(h.board.Spawn(board, "Model"));
            var solid = board.gameObject.AddComponent<BoxCollider>();
            (solid.center, solid.size) = (new Vector3(0f, 1.2f, 0f), new Vector3(3.1f, 2.4f, 0.35f));
            paper = PosterPrinter.Sheet(h.posterSize, 0.14f);
        }

        void TickHunts()
        {
            if (cfg.hunts == null) return;
            if (run.Sim.Trials is { } trials && run.Player.Motor is { } motor)
            {
                trials.Airborne = motor.Airborne;
                trials.SinceDodge = motor.State == MoveState.Dash ? 0f : trials.SinceDodge + Time.deltaTime;
            }
            FindWanted();
        }

        // ---------- trials ----------

        void OnTrial(SpeciesHunt h, int now)
        {
            string species = CampaignSession.SpeciesOf(h.species);
            TrialNews = (h, now, Time.time);
            if (now >= h.count)
            {
                Announced?.Invoke(h.title, $"{cfg.hunts.pays} {h.species.displayName} research");
                PlaySound?.Invoke(cfg.hunts.passed, run.Player.transform.position, 1f);
                session.PassTrial(species, h.title);
                return;
            }
            if (!TrialSim.AtOnce(h.rule)) session.CountTrial(species, now);
            if (now > 0) PlaySound?.Invoke(cfg.hunts.counted, run.Player.transform.position, 0.9f + 0.6f * now / h.count);
        }

        /// <summary>The trial a species has open, and what counts so far. Null: none, or passed, or not known well enough.</summary>
        public (SpeciesHunt hunt, int now)? OpenTrial(EnemyFamilyConfig species)
        {
            if (cfg.hunts == null || !session.TrialOpen(CampaignSession.SpeciesOf(species))) return null;
            foreach (var h in cfg.hunts.species)
                if (h.species == species) return (h, TrialNews.hunt == h ? TrialNews.now : session.TrialCount(CampaignSession.SpeciesOf(species)));
            return null;
        }

        public static string TrialText(SpeciesHunt h) => string.Format(h.text, h.count, h.amount);

        // ---------- whoever's wanted ----------

        void OnMaybeWanted(int family, Vector3 at, bool byPlayer)
        {
            var dead = run.Horde.LastDeath;
            if (wanted < 0 || dead.id != wanted || dead.generation != wantedGeneration) return;
            wanted = -1;
            var h = cfg.hunts;
            var c = Contract;
            if (!c.Active) return;
            Announced?.Invoke(c.who, $"{h.wantedPays} {run.Config.families[family].displayName} research. The board at the camp has another job for you");
            session.FinishContract();
            run.Flask?.Regain();
            PlaySound?.Invoke(h.paid, at, 1f);
            // The hat goes up, and comes down by itself.
            hatWay = new Vector3(Random.Range(-1.5f, 1.5f), 9f, Random.Range(-1.5f, 1.5f));
            hatSpin = new Vector3(Random.Range(200f, 420f), 90f, Random.Range(-200f, 200f));
            hatLeft = 4f;
        }

        // They're put in a den of their own kind, once there are dens. A new one each time the world's built.
        void FindWanted()
        {
            if (!Contract.Active || wanted >= 0 && run.Horde.IsAlive(wanted) && run.Horde.Generation[wanted] == wantedGeneration) return;
            wanted = -1;
            if ((wantedIn -= Time.deltaTime) > 0f) return;
            wantedIn = 1f;
            var h = cfg.hunts;
            int family = run.Config.families.FindIndex(f => CampaignSession.SpeciesOf(f) == Contract.speciesId);
            if (family < 0) { session.TakeContract("", "", ""); return; }
            // With none of its own kind about, it's hiding among somebody else's.
            var pick = new System.Random(session.Character.contractsDone * 31 + family);
            var den = Den(family, pick) ?? Den(-1, pick);
            if (den == null) return;
            int id = run.Horde.SpawnResident(family, den.center, den.center, h.roam, h.health);
            if (id < 0) return;
            run.Horde.Grow(id, h.scale);
            (wanted, wantedGeneration) = (id, run.Horde.Generation[id]);
            if (hat != null) Destroy(hat.gameObject);
            hat = null;
            if (h.hats.Count == 0) return;
            hat = new GameObject("Hat").transform;
            hat.SetParent(transform, false);
            mats.Convert(h.hats[Mathf.Abs(Contract.who.Length + session.Character.contractsDone) % h.hats.Count].Spawn(hat, "Model"));
            hatLeft = 0f;
            hatSunk = h.species.Find(s => s.species == run.Config.families[family])?.hatSunk ?? 0f;
        }

        // A den of theirs (or of anybody's: -1) that's a fair walk from the camp.
        TerritorySim.Den Den(int family, System.Random pick)
        {
            var near = new List<TerritorySim.Den>();
            if (run.Sim.Territory == null) return null;
            foreach (var d in run.Sim.Territory.Dens)
            {
                float far = Mathf.Sqrt((d.center.x - campAt.x) * (d.center.x - campAt.x) + (d.center.z - campAt.z) * (d.center.z - campAt.z));
                if ((family < 0 || d.family == family) && far >= cfg.hunts.away.x && far <= cfg.hunts.away.y) near.Add(d);
            }
            return near.Count > 0 ? near[pick.Next(near.Count)] : null;
        }

        void WearHat(float dt)
        {
            if (hat == null) return;
            if (GameMenu.Frozen) dt = 0f;
            var h = cfg.hunts;
            if (wanted >= 0 && run.Horde.IsAlive(wanted))
            {
                var horde = run.Horde;
                var fam = horde.FamilyConfig(horde.Family[wanted]);
                float s = horde.Scale[wanted], r = horde.Radius(wanted);
                float top = fam.model.mesh != null ? (fam.model.mesh.bounds.max.y * fam.model.scale + fam.model.offset.y) * s : r * 2f;
                Vector3 at = horde.Position[wanted];
                // Under the sand, there's a hat going along it.
                float ground = OnGround(at).y, up = at.y + top - r * hatSunk - horde.Burrow[wanted] * fam.burrowDepth * s;
                Vector3 facing = horde.Facing[wanted];
                facing.y = 0f;
                float wobble = Mathf.Sin(Time.time * 5f) * 4f;
                hat.SetPositionAndRotation(new Vector3(at.x, Mathf.Max(up, ground), at.z), (facing.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(facing) : Quaternion.identity) * Quaternion.Euler(-6f + wobble, 0f, 5f));
                hat.localScale = Vector3.one * (r * h.hatSize);
                return;
            }
            if ((hatLeft -= dt) <= 0f) { Destroy(hat.gameObject); hat = null; return; }
            float floor = OnGround(hat.position).y + 0.03f;
            hatWay += Vector3.down * (16f * dt);
            Vector3 p = hat.position + hatWay * dt;
            if (p.y <= floor && hatWay.y < 0f)
            {
                p.y = floor;
                hatWay = new Vector3(hatWay.x * 0.5f, -hatWay.y * 0.35f, hatWay.z * 0.5f);
                hatSpin *= 0.4f;
                if (hatWay.y < 0.8f) { hatWay = hatSpin = Vector3.zero; hat.rotation = Quaternion.Euler(0f, hat.eulerAngles.y, 0f); }
            }
            hat.position = p;
            hat.Rotate(hatSpin * dt, Space.Self);
            hat.localScale *= hatLeft < 0.4f ? Mathf.Clamp01(1f - dt * 6f) : 1f;
        }

        // ---------- the board ----------

        // Three they might like: ones they've met and have more to learn from, and one they haven't met.
        void PickOffers()
        {
            var h = cfg.hunts;
            foreach (var o in offers) if (o.sheet != null) Destroy(o.sheet.gameObject);
            offers.Clear();
            offersFor = session.Character.contractsDone;
            int seed = 17;
            foreach (char c in session.Character.characterId ?? "") seed = seed * 31 + c;
            var pick = new System.Random(seed + offersFor * 7919);
            var known = new List<SpeciesHunt>();
            var strange = new List<SpeciesHunt>();
            var full = new List<SpeciesHunt>();
            int enough = cfg.researchForRank.Length > 0 ? cfg.researchForRank[^1] : int.MaxValue;
            foreach (var s in h.species)
            {
                int family = run.Config.families.IndexOf(s.species);
                if (family < 0 || Den(family, pick) == null) continue;
                int have = session.Character.Research(CampaignSession.SpeciesOf(s.species));
                (have <= 0 ? strange : have < enough ? known : full).Insert(0, s);
            }
            SpeciesHunt Take(params List<SpeciesHunt>[] from)
            {
                foreach (var list in from)
                {
                    if (list.Count == 0) continue;
                    int i = pick.Next(list.Count);
                    var s = list[i];
                    list.RemoveAt(i);
                    return s;
                }
                return null;
            }
            var names = new List<string>(h.names);
            // The first's always one they're after: whatever their pin's in, or whatever they know best and could know better.
            SpeciesHunt After()
            {
                if (known.Count == 0) return null;
                int Have(SpeciesHunt x) => session.Character.Research(CampaignSession.SpeciesOf(x.species));
                var best = known.Find(x => CampaignSession.SpeciesOf(x.species) == session.Character.tracking) ?? known[0];
                if (CampaignSession.SpeciesOf(best.species) != session.Character.tracking) foreach (var x in known) if (Have(x) > Have(best)) best = x;
                known.Remove(best);
                return best;
            }
            for (int i = 0; i < Posters; i++)
            {
                var s = i == 1 ? Take(strange, known, full) : i == 0 && After() is { } after ? after : Take(known, strange, full);
                if (s == null) break;
                string who = "Somebody";
                if (names.Count > 0) { int n = pick.Next(names.Count); who = names[n]; names.RemoveAt(n); }
                var crimes = s.crimes.Count > 0 && (h.crimes.Count == 0 || pick.NextDouble() < 0.6) ? s.crimes : h.crimes;
                offers.Add(new Offer { hunt = s, who = who, crime = crimes.Count > 0 ? crimes[pick.Next(crimes.Count)] : "being there" });
            }
        }

        // Set, photographed a frame later, and hung up.
        IEnumerator PrintOffers()
        {
            printing = true;
            PickOffers();
            var h = cfg.hunts;
            var menu = run.Config.menu;
            for (int i = 0; i < offers.Count; i++)
            {
                var o = offers[i];
                var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var press = new PosterPrinter(h, o.hunt.species, o.who, o.crime, $"{h.wantedPays} research", menu != null && menu.titleFont != null ? menu.titleFont : fallback, menu != null && menu.bodyFont != null ? menu.bodyFont : fallback, mats, i);
                yield return null;
                var picture = press.Print();
                var ink = new Material(mats.Get(Color.white)) { name = "Poster" };
                ink.SetTexture("_BaseMap", picture);
                printed.Add(picture);
                printed.Add(ink);
                if (board == null) yield break;
                var sheet = new GameObject("Poster").transform;
                sheet.SetParent(board, false);
                sheet.localPosition = h.posterAt + Vector3.right * ((1 - i) * h.posterGap);
                sheet.localRotation = Quaternion.Euler(0f, 0f, (i * 37 % 7 - 3) * 1.3f);
                sheet.gameObject.AddComponent<MeshFilter>().sharedMesh = paper;
                sheet.gameObject.AddComponent<MeshRenderer>().sharedMaterial = ink;
                o.sheet = sheet;
            }
            printing = false;
        }

        bool Taken(Offer o) => Contract.Active && Contract.who == o.who && Contract.speciesId == CampaignSession.SpeciesOf(o.hunt.species);

        // True when a poster has the prompt.
        bool UseBoard(Vector3 feet)
        {
            if (board == null || InOpening || printing || (feet - board.position).sqrMagnitude > 60f * 60f || run.Sim.Territory == null || run.Sim.Territory.Dens.Count == 0) return false;
            if (offersFor != session.Character.contractsDone) { StartCoroutine(PrintOffers()); return false; }
            var h = cfg.hunts;
            Offer nearest = null;
            float least = h.reach * h.reach;
            foreach (var o in offers)
            {
                bool there = !Taken(o);
                if (o.sheet.gameObject.activeSelf != there) o.sheet.gameObject.SetActive(there);
                Vector3 to = o.sheet.position - feet;
                to.y = 0f;
                if (!there || to.sqrMagnitude > least || Vector3.Dot(to, board.forward) > 0f || Mathf.Abs(Vector3.Dot(to, board.right)) > h.posterGap * 0.6f) continue;
                (least, nearest) = (to.sqrMagnitude, o);
            }
            if (nearest == null) return false;
            Prompt = $"Take the job: {nearest.who}, wanted for {nearest.crime}";
            if (!input.InteractPressed) return true;
            // Whoever they were after is nobody again.
            if (wanted >= 0 && run.Horde.IsAlive(wanted) && run.Horde.Generation[wanted] == wantedGeneration) run.Horde.Remove(wanted);
            wanted = -1;
            wantedIn = 0f;
            session.TakeContract(CampaignSession.SpeciesOf(nearest.hunt.species), nearest.who, nearest.crime);
            PlaySound?.Invoke(h.taken, nearest.sheet.position, 1f);
            string kind = nearest.hunt.species.displayName.ToLowerInvariant();
            Announced?.Invoke($"Wanted: {nearest.who}", $"{("aeiou".IndexOf(kind[0]) >= 0 ? "An" : "A")} {kind} in a hat. Kill it for +{h.wantedPays} research. It's marked on your map");
            return true;
        }

        void EndHunts()
        {
            foreach (var o in printed) Destroy(o);
            if (paper != null) Destroy(paper);
        }

        void HuntLeads(List<Lead> leads)
        {
            var h = cfg.hunts;
            if (h == null) return;
            var red = new Color(1f, 0.42f, 0.36f);
            if (Contract.Active)
            {
                var f = run.Config.families.Find(x => CampaignSession.SpeciesOf(x) == Contract.speciesId);
                leads.Add(new Lead { id = "wanted", title = $"Wanted: {Contract.who}", line = $"{(f != null ? f.displayName : "Somebody")} in a hat. +{h.wantedPays} research", at = WantedAt, color = red });
            }
            else if (board != null) leads.Add(new Lead { id = "board", kind = LeadKind.People, title = "Wanted board", line = $"At the camp. Take a job for +{h.wantedPays} research", at = board.position, color = red });
            int passed = 0;
            SpeciesHunt next = null;
            foreach (var s in h.species)
            {
                string id = CampaignSession.SpeciesOf(s.species);
                if (session.HasReceipt(CampaignSession.TrialKey(id))) passed++;
                else if (session.TrialOpen(id) && (next == null || session.TrialCount(id) > session.TrialCount(CampaignSession.SpeciesOf(next.species)))) next = s;
            }
            leads.Add(new Lead { id = "trials", kind = LeadKind.Explore, title = $"Species trials   {passed} / {h.species.Count}", line = next != null ? $"{next.species.displayName}: {TrialText(next)}" : passed >= h.species.Count ? "All passed" : $"Get {h.opensAt} research in a species to open its trial", done = passed >= h.species.Count, color = new Color(0.55f, 0.9f, 0.5f) });
        }
    }
}
