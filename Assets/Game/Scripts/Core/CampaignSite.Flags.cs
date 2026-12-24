using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Tern's three flags, which can be put up before anybody's asked, and the pin they pay with: stuck in a species, it
    /// shows where the dens are.
    /// </summary>
    public partial class CampaignSite
    {
        const string FlagRegion = "flags";

        sealed class Pole
        {
            public FlagPlace def;
            public Vector3 at;
            public Transform cloth;
            public bool up;
            public float raised;
        }

        readonly List<Pole> poles = new();
        readonly List<TerritorySim.Den> dens = new();
        float densIn;

        int FlagsUp
        {
            get
            {
                int n = 0;
                foreach (var p in poles) if (p.up) n++;
                return n;
            }
        }

        void RaisePoles()
        {
            var c = cfg.people;
            if (!c.flagPole.IsSet || !c.flag.IsSet) return;
            foreach (var f in c.flags)
            {
                Vector3 at = OnGround(new Vector3(f.at.x, 0f, f.at.y));
                var root = new GameObject("Flag: " + f.place).transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(at, Quaternion.Euler(0f, f.yaw, 0f));
                mats.Convert(c.flagPole.Spawn(root, "Pole"));
                var solid = root.gameObject.AddComponent<CapsuleCollider>();
                (solid.radius, solid.height, solid.center) = (0.14f, 3.2f, Vector3.up * 1.6f);
                var cloth = new GameObject("Cloth").transform;
                cloth.SetParent(root, false);
                mats.Convert(c.flag.Spawn(cloth, "Model"));
                bool up = session.GetFlag(FlagRegion, f.id) != 0;
                poles.Add(new Pole { def = f, at = at, cloth = cloth, up = up, raised = up ? 1f : 0f });
            }
        }

        void TickPoles(Vector3 feet)
        {
            var c = cfg.people;
            float t = Time.time;
            foreach (var p in poles)
            {
                if ((p.at - feet).sqrMagnitude > 160f * 160f) continue;
                p.raised = Mathf.MoveTowards(p.raised, p.up ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, c.flagSeconds));
                float s = p.at.x * 0.3f, high = Mathf.SmoothStep(0f, 1f, p.raised);
                // Rolled up at the bottom until it's wanted. Then it's out in whatever wind there is.
                p.cloth.localPosition = Vector3.up * Mathf.Lerp(0.42f, c.flagHigh, high);
                p.cloth.localScale = new Vector3(1f, Mathf.Lerp(0.42f, 1f, high), Mathf.Lerp(0.2f, 1f, high));
                p.cloth.localRotation = Quaternion.Euler(4f * high * Mathf.Sin(t * 3.1f + s), high * (13f * Mathf.Sin(t * 1.3f + s) + 5f * Mathf.Sin(t * 4.7f + s)), high * 7f * Mathf.Sin(t * 2.4f + s));
            }
            if ((densIn -= Time.deltaTime) > 0f) return;
            densIn = 0.7f;
            dens.Clear();
            if (Tracked is not { } species || run.Sim.Territory == null) return;
            int family = run.Config.families.IndexOf(species);
            foreach (var d in run.Sim.Territory.Dens) if (d.family == family && Somebody(d)) dens.Add(d);
            dens.Sort((a, b) => (a.center - feet).sqrMagnitude.CompareTo((b.center - feet).sqrMagnitude));
        }

        // Is anybody at home?
        bool Somebody(TerritorySim.Den d)
        {
            for (int i = 0; i < d.ids.Length; i++) if (d.ids[i] >= 0 && run.Horde.IsAlive(d.ids[i]) && run.Horde.Generation[d.ids[i]] == d.generations[i]) return true;
            return false;
        }

        // True when a pole has the prompt.
        bool UsePoles(Vector3 feet)
        {
            if (session.Visiting) return false;
            var c = cfg.people;
            foreach (var p in poles)
            {
                if (p.up || Mathf.Abs(feet.y - p.at.y) > 3f || !Near(new Vector3(feet.x, p.at.y, feet.z), p.at, c.reach)) continue;
                Prompt = c.putUp;
                if (!input.InteractPressed) return true;
                p.up = true;
                session.SetFlag(FlagRegion, p.def.id, 1);
                session.Save();
                PlaySound?.Invoke(c.flagUp, p.at + Vector3.up * 1.5f, 1f);
                int up = FlagsUp, of = poles.Count;
                Announced?.Invoke(string.Format(c.flagTitle, up, of, p.def.place), up >= of ? c.flagsDone : string.Format(c.flagLine, up, of, p.def.place));
                return true;
            }
            return false;
        }

        // Only once they've been asked, or have found one for themselves.
        void FlagLead(List<Lead> leads)
        {
            if (poles.Count == 0 || session.Visiting) return;
            int up = FlagsUp;
            bool asked = HasPin || people.Exists(p => p.Who.lines.Exists(l => l.when == SaidWhen.FlagsLeft && !l.chatter && Said(p, l)));
            if (up == 0 && !asked) return;
            Vector3 feet = run.Player.transform.position;
            Pole next = null;
            foreach (var p in poles) if (!p.up && (next == null || (p.at - feet).sqrMagnitude < (next.at - feet).sqrMagnitude)) next = p;
            leads.Add(new Lead { id = "flags", kind = LeadKind.People, title = $"Tern's flags   {up} / {poles.Count}", line = next != null ? "The nearest is by " + LowerThe(next.def.place) : HasPin ? "All up" : "All up. Tell Tern", done = next == null && HasPin, at = next?.at, color = new Color(0.98f, 0.45f, 0.35f) });
        }

        static string LowerThe(string place) => place.StartsWith("The ") ? "the " + place[4..] : place;

        // ---------- the pin ----------

        bool HasPin => cfg.people != null && session.HasKeepsake(cfg.people.pin);

        /// <summary>What the pin's stuck in. Null: nothing, or they haven't got one.</summary>
        public EnemyFamilyConfig Tracked
        {
            get
            {
                string id = session.Character.tracking;
                if (string.IsNullOrEmpty(id) || InOpening || !HasPin) return null;
                return run.Config.families.Find(f => CampaignSession.SpeciesOf(f) == id);
            }
        }

        /// <summary>Where the nearest of them live, or null.</summary>
        public Vector3? NearestDen => dens.Count > 0 ? dens[0].center : null;

        IEnumerable<TerritorySim.Den> TrackedDens()
        {
            for (int i = 0; i < dens.Count && i < cfg.people.pinShows; i++) yield return dens[i];
        }

        /// <summary>The pin, into this one, or out of it.</summary>
        public void Track(EnemyFamilyConfig species)
        {
            session.Track(CampaignSession.SpeciesOf(species));
            densIn = 0f;
        }
    }
}
