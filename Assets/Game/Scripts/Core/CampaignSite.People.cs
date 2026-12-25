using System.Collections;
using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The people in the Basin: talking to them, what they give, and getting them out of trouble. What they say comes
    /// from what's happened, so nobody has to be spoken to in any order. And the fires, where a night can be slept through.
    /// </summary>
    public partial class CampaignSite
    {
        readonly List<PersonView> people = new();
        readonly List<Campfire> fires = new();
        readonly HashSet<PersonView> greeted = new();
        PersonView speaker;
        float speechUntil, syllableIn, mumbleUntil, calledIn = 3f, startledIn;
        string lastChatter;
        /// <summary>Whoever's up something, and what.</summary>
        readonly Dictionary<PersonView, RescueRoad> stuckOn = new();

        /// <summary>What's being said, and by whom. Null: nobody's talking.</summary>
        public (string who, string text)? Speech { get; private set; }

        void InitPeople()
        {
            var p = cfg.people;
            if (p == null || run.Map == null) return;
            foreach (var who in p.people) if (string.IsNullOrEmpty(who.after) || StepDone(who.after)) Meet(who); else absent.Add(who);
            RaisePoles();
            foreach (var f in p.fires) fires.Add(Campfire.Build(run, mats, transform, OnGround(new Vector3(f.x, 0f, f.y)), p.flame, p.fireLight, p.fireBright));
            run.Sim.Gun.Fired += Startle;
        }

        /// <summary>Whoever isn't here yet, and what they're waiting on.</summary>
        readonly List<PersonDef> absent = new();
        float absentIn;

        /// <summary>A road event's been seen to, or a boss has, here.</summary>
        bool StepDone(string id) => session.GetFlag("road", id) != 0 || session.WardenBeaten(id) || session.HuntDone(id);

        bool InTime(PersonLine l) => (string.IsNullOrEmpty(l.after) || StepDone(l.after)) && (string.IsNullOrEmpty(l.until) || !StepDone(l.until) && !Over(l.until));

        // Somebody, where they work, or up whatever they're stuck on.
        void Meet(PersonDef who)
        {
            var p = cfg.people;
            var view = PersonView.Build(who, p, run, mats, transform);
            people.Add(view);
            var road = string.IsNullOrEmpty(who.stuckOn) ? null : run.Sim.Roads.Find(r => r.Sight.id == who.stuckOn) as RescueRoad;
            if (road != null && !road.Done)
            {
                stuckOn[view] = road;
                view.Stand(road.Perch, road.Sight.yaw, stuck: true);
                road.WasDone += () => GetDown(view, road);
                road.Noticed += () => Bark(view, SaidWhen.Stuck);
            }
            else GoToWork(view);
            if (!who.stall.IsSet) return;
            Vector3 at = OnGround(new Vector3(who.at.x, 0f, who.at.y) + Quaternion.Euler(0f, who.yaw, 0f) * who.stallAt);
            var stall = new GameObject(who.displayName + "'s things").transform;
            stall.SetParent(transform, false);
            stall.SetPositionAndRotation(at, Quaternion.Euler(0f, who.yaw + who.stallYaw, 0f));
            mats.Convert(who.stall.Spawn(stall, "Model"));
            if (who.stallSolid == Vector2.zero) return;
            var box = stall.gameObject.AddComponent<BoxCollider>();
            (box.center, box.size) = (Vector3.up * 0.45f, new Vector3(who.stallSolid.x * 2f, 0.95f, who.stallSolid.y * 2f));
            Block(at, Mathf.Max(who.stallSolid.x, who.stallSolid.y), Mathf.Max(who.stallSolid.x, who.stallSolid.y), at.y + 1f);
        }

        void EndPeople()
        {
            if (run != null && run.Sim != null) run.Sim.Gun.Fired -= Startle;
        }

        void GoToWork(PersonView view) => view.Stand(OnGround(new Vector3(view.Who.at.x, 0f, view.Who.at.y)), view.Who.yaw, stuck: false);

        // Off the mushroom, to where they can be spoken to. They're at the camp once nobody's looking.
        void GetDown(PersonView view, RescueRoad road)
        {
            Vector3 to = run.Player.transform.position - road.At;
            to.y = 0f;
            to = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward;
            view.Stand(OnGround(road.At + to * (road.PerchRadius + 0.8f)), Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, stuck: false);
            stuckOn.Remove(view);
            // From too far off to hear it, it keeps until they've come over, or till they meet at the camp.
            if ((view.transform.position - run.Player.transform.position).magnitude < 12f) Say(view, Next(view));
        }

        PersonView Person(string id) => people.Find(p => p.Who.id == id);

        // ---------- what they say ----------

        bool Holds(SaidWhen when, PersonView who)
        {
            var c = session.Character;
            switch (when)
            {
                case SaidWhen.Always: return true;
                case SaidWhen.EmptyHanded: return step == OpeningStep.Start;
                case SaidWhen.EmptyChassis: return step == OpeningStep.HasChassis;
                case SaidWhen.PipLoose: return step == OpeningStep.FoundPip;
                case SaidWhen.Armed: return step == OpeningStep.Joined;
                case SaidWhen.Fitted: return step == OpeningStep.Joined && c.build.fitted.Count > 0;
                case SaidWhen.Toadlets: return !session.Visiting && session.GetFlag(CampRegion, ToadletsFlag) > 0;
                case SaidWhen.HuskAbout: return HuskAbout;
                // Whoever they're talking to was there or they weren't, whichever world it was in.
                case SaidWhen.ThiefDead: return cfg.thief != null && session.WasAtHunt(cfg.thief.id);
                case SaidWhen.ThiefAbout: return cfg.thief != null && !session.WasAtHunt(cfg.thief.id);
                case SaidWhen.BrassbackDead: return cfg.brassback != null && session.WasAtHunt(cfg.brassback.id);
                case SaidWhen.BrassbackAbout: return step == OpeningStep.Joined && cfg.brassback != null && !session.WasAtHunt(cfg.brassback.id);
                case SaidWhen.ToadLast: return step == OpeningStep.Joined && !Holds(SaidWhen.BrassbackAbout, who) && !Holds(SaidWhen.ThiefAbout, who) && cfg.toad != null && !session.WasAtWarden(cfg.toad.id);
                case SaidWhen.ToadDead: return cfg.toad != null && session.WasAtWarden(cfg.toad.id);
                case SaidWhen.ByDay: return session.Sky != null && session.Sky.Night01 <= 0f;
                case SaidWhen.ByNight: return session.Sky == null || session.Sky.Night01 >= 1f;
                case SaidWhen.FlagsLeft: return !who.Stuck && !session.Visiting && FlagsUp < cfg.people.flags.Count;
                case SaidWhen.FlagsUp: return !who.Stuck && !session.Visiting && FlagsUp >= cfg.people.flags.Count;
                case SaidWhen.Rescued: return !who.Stuck;
                case SaidWhen.Stuck: return who.Stuck;
                case SaidWhen.KilledAFriend:
                    if (cfg.before != null)
                        foreach (var s in cfg.before.species)
                            if (s.species != null && WasFriendly(s.species) && session.HasKilled(CampaignSession.SpeciesOf(s.species))) return true;
                    return false;
                default: return false;
            }
        }

        static string SaidKey(PersonView who, PersonLine line) => $"said/{who.Who.id}/{line.id}";
        bool Said(PersonView who, PersonLine line) => session.HasReceipt("once/" + SaidKey(who, line));

        // The first thing they've got to say that they haven't said. Null: it's all been said.
        PersonLine Next(PersonView who)
        {
            foreach (var l in who.Who.lines) if (!l.chatter && Holds(l.when, who) && InTime(l) && !Said(who, l)) return l;
            return null;
        }

        PersonLine Chatter(PersonView who, SaidWhen? only = null)
        {
            var any = new List<PersonLine>();
            foreach (var l in who.Who.lines) if (l.chatter && InTime(l) && (only == null ? Holds(l.when, who) : l.when == only)) any.Add(l);
            if (any.Count > 1) any.RemoveAll(l => l.id == lastChatter);
            if (any.Count == 0) return null;
            var said = any[Random.Range(0, any.Count)];
            lastChatter = said.id;
            return said;
        }

        void Say(PersonView who, PersonLine line)
        {
            if (line == null) return;
            Speak(who, line.text);
            if (line.chatter) return;
            session.Once(SaidKey(who, line));
            Give(line);
            session.Save();
        }

        void Speak(PersonView who, string text)
        {
            var p = cfg.people;
            speaker = who;
            Speech = (who.Who.displayName, text);
            speechUntil = Time.time + p.staysFor + p.perLetter * text.Length;
            who.TalksUntil = speechUntil;
            mumbleUntil = Time.time + Mathf.Min(p.mumblesFor, text.Length * 0.03f);
            syllableIn = 0f;
        }

        // Something shouted, not said to anybody. It doesn't talk over anybody else.
        void Bark(PersonView who, SaidWhen when)
        {
            if (Speech == null && Chatter(who, when) is { } line) Speak(who, line.text);
        }

        void Give(PersonLine line)
        {
            switch (line.gift)
            {
                case PersonGift.FirstParts when line.giftSpecies != null && cfg.researchForRank.Length > 0:
                    session.Teach(CampaignSession.SpeciesOf(line.giftSpecies), cfg.researchForRank[0] - session.Character.Research(CampaignSession.SpeciesOf(line.giftSpecies)));
                    break;
                case PersonGift.Research when line.giftSpecies != null:
                    session.Teach(CampaignSession.SpeciesOf(line.giftSpecies), cfg.researchPerSpecimen);
                    break;
                case PersonGift.Keepsake:
                    if (session.TakeKeepsake(line.giftKeepsake)) ApplyStats();
                    break;
                default: return;
            }
            if (!string.IsNullOrEmpty(line.giftTitle)) Announced?.Invoke(line.giftTitle, line.giftLine);
        }

        // ---------- every frame ----------

        void TickPeople(Vector3 feet)
        {
            if (people.Count == 0) return;
            var p = cfg.people;
            if (absent.Count > 0 && (absentIn -= Time.deltaTime) <= 0f)
            {
                absentIn = 1f;
                for (int i = absent.Count - 1; i >= 0; i--)
                    if (StepDone(absent[i].after)) { Meet(absent[i]); absent.RemoveAt(i); }
            }
            if (Speech != null)
            {
                float far = (speaker.transform.position - feet).magnitude;
                if (Time.time >= speechUntil || far > (speaker.Stuck ? 45f : 14f)) Speech = null;
                else if (Time.time < mumbleUntil && (syllableIn -= Time.deltaTime) <= 0f)
                {
                    syllableIn = Random.Range(p.syllable.x, p.syllable.y);
                    PlaySound?.Invoke(p.mumble, speaker.Over, speaker.Who.voice * Random.Range(0.92f, 1.12f));
                }
            }
            foreach (var view in people)
            {
                float far = (view.transform.position - feet).magnitude;
                // Off home, now nobody's looking.
                if (!view.Stuck && far > 75f && !string.IsNullOrEmpty(view.Who.stuckOn) && (view.transform.position - OnGround(new Vector3(view.Who.at.x, 0f, view.Who.at.y))).sqrMagnitude > 4f) GoToWork(view);
                if (far < p.notices && !view.Stuck && Next(view) != null && greeted.Add(view)) view.Wave();
                else if (far > 40f) greeted.Remove(view);
            }
            // Somebody up a mushroom wants to be noticed.
            if (stuckOn.Count > 0 && (calledIn -= Time.deltaTime) <= 0f)
            {
                calledIn = Random.Range(8f, 13f);
                foreach (var stuck in stuckOn.Keys) if ((stuck.transform.position - feet).magnitude < 40f) { Bark(stuck, SaidWhen.Stuck); break; }
            }
            startledIn -= Time.deltaTime;
        }

        void Startle()
        {
            if (startledIn > 0f || run.Player == null) return;
            Vector3 feet = run.Player.transform.position;
            foreach (var view in people)
            {
                if ((view.transform.position - feet).magnitude > cfg.people.jumpy) continue;
                startledIn = 7f;
                view.Jump(feet);
                if (Speech == null && !view.Stuck) Speak(view, view.Who.startled);
                return;
            }
        }

        /// <summary>Whoever's near: where to write their name, what it is, and whether they've something new to say.</summary>
        public void Names(List<(Vector3 at, string name, bool news)> names)
        {
            names.Clear();
            if (people.Count == 0 || run.Player == null) return;
            Vector3 feet = run.Player.transform.position;
            foreach (var view in people)
                if ((view.transform.position - feet).magnitude < (view.Stuck ? cfg.people.named * 2.5f : cfg.people.named)) names.Add((view.Over, view.Who.displayName, Next(view) != null));
        }

        // True when somebody or a fire has the prompt.
        bool UsePeople(Vector3 feet)
        {
            if (people.Count == 0) return false;
            var p = cfg.people;
            PersonView near = null;
            float least = float.MaxValue;
            foreach (var view in people)
            {
                Vector3 to = view.transform.position - feet;
                to.y = 0f;
                float far = to.magnitude;
                if (far > (stuckOn.TryGetValue(view, out var up) ? p.reach + up.PerchRadius : p.reach) || far >= least) continue;
                (least, near) = (far, view);
            }
            if (near != null)
            {
                Prompt = $"Talk to {Lower(near.Who.displayName)}";
                if (input.InteractPressed) Say(near, Next(near) ?? Chatter(near));
                return true;
            }
            return UsePoles(feet) || UseFires(feet);
        }

        // "The keeper" in the middle of a sentence. A name's a name.
        static string Lower(string name) => name.StartsWith("The ") ? "the " + name[4..] : name;

        // ---------- the fires ----------

        bool UseFires(Vector3 feet)
        {
            var sky = session.Sky;
            if (sky == null || InOpening || session.Visiting) return false;
            foreach (var f in fires)
            {
                if (!Near(feet, f.transform.position, cfg.people.fireReach)) continue;
                bool night = sky.Night01 > 0.5f;
                if (run.Horde.FindNearest(feet, cfg.tableDangerRadius, awakeOnly: true) >= 0)
                {
                    (Prompt, PromptBlocked) = (cfg.people.hunted, true);
                    return true;
                }
                Prompt = night ? cfg.people.tillMorning : cfg.people.tillDark;
                if (input.InteractPressed) StartCoroutine(SitTill(night));
                return true;
            }
            return false;
        }

        IEnumerator SitTill(bool morning)
        {
            going = true;
            var p = cfg.people;
            var sky = session.Sky;
            run.Player.ControlEnabled = false;
            run.Player.Kneeling = true;
            for (Dark = 0f; Dark < 1f; Dark += Time.deltaTime / p.sleepSeconds) yield return null;
            Dark = 1f;
            run.Player.Kneeling = false;
            // Something may have got them while they sat there.
            if (!run.PlayerHealth.IsDead)
            {
                sky.Till(morning ? sky.Config.dawnHours.y : sky.Config.duskHours.y);
                run.PlayerHealth.Heal(run.PlayerHealth.Max);
                run.Flask?.Fill();
                session.Save();
                yield return new WaitForSeconds(0.6f);
                run.Player.ControlEnabled = !run.PlayerHealth.IsDead;
                Announced?.Invoke(morning ? p.sleptTitle : p.darkTitle, morning ? p.sleptLine : p.darkLine);
            }
            going = false;
            for (; Dark > 0f; Dark -= Time.deltaTime / p.sleepSeconds) yield return null;
            Dark = 0f;
        }
    }
}
