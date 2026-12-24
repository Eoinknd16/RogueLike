using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The camp keeps what you've done: the guns you've found on a rack, a crown on a post, somebody's bath, what was
    /// in a thief's pack, and a pen for whatever hatches out of the eggs you brought back.
    /// </summary>
    public partial class CampaignSite
    {
        const string CampRegion = "camp", LeftFlag = "eggs_left", HomeFlag = "eggs_home", BasketFlag = "basket";
        const int LeftInNests = 24;   // metres out from the Crown's middle that nests stand, as she laid them

        Vector3 campAt;
        bool hasCamp;
        Transform keeps, orphans;
        int shownKeeps = -1;
        float keepsIn;
        Vector3? bath;
        float steamIn;

        void InitCamp()
        {
            step = session.Character.opening;
            hasCamp = cfg.camp != null && run.Map != null && run.Map.TryMarker(cfg.camp.marker, out campAt);
            LayOrphans();
            ShowKeeps();
        }

        // ---------- her eggs ----------

        // She's dead, and some of them aren't.
        void EggsLeft()
        {
            session.SetFlag(CampRegion, LeftFlag, toad.EggsLeft);
            session.Save();
        }

        int Orphans => session.GetFlag(CampRegion, HomeFlag) != 0 ? 0 : session.GetFlag(CampRegion, LeftFlag);

        // In a world where she died another day, the nests are still there.
        void LayOrphans()
        {
            var t = cfg.toad;
            if (t == null || toad != null || Orphans <= 0 || t.eggModels.Count == 0 || !run.Map.TryMarker(t.marker, out var crown)) return;
            orphans = new GameObject("Her Eggs").transform;
            orphans.SetParent(transform, false);
            int n = Orphans;
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / n;
                Vector3 out_ = new(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var nest = new GameObject("Nest").transform;
                nest.SetParent(orphans, false);
                nest.SetPositionAndRotation(OnGround(crown + out_ * Mathf.Min(t.eggRing, LeftInNests)), Quaternion.LookRotation(-out_));
                mats.Convert(t.nest.Spawn(nest, "Straw"));
                mats.Convert(t.eggModels[i % t.eggModels.Count].Spawn(nest, "Egg"));
            }
        }

        bool NearAnEgg(Vector3 feet)
        {
            float reach = cfg.camp.reach;
            if (orphans != null)
            {
                foreach (Transform nest in orphans) if (Near(feet, nest.position, reach)) return true;
                return false;
            }
            if (toad != null && !toad.Alive) foreach (var e in toad.Eggs) if (!e.hatched && !e.gone && Near(feet, e.at, reach)) return true;
            return false;
        }

        void TakeEggs()
        {
            int n = Orphans;
            session.SetFlag(CampRegion, HomeFlag, 1);
            session.Save();
            ClearNests();
            run.Gun.Gulp(1.2f, 0.4f, true);
            Announced?.Invoke(n == 1 ? "One egg" : $"{n} eggs", "They'll be looked after in the pen at your camp");
        }

        void ClearNests()
        {
            if (orphans != null) Destroy(orphans.gameObject);
            orphans = null;
            if (toad != null) foreach (var e in toad.Eggs) e.hatched = true;
        }

        // ---------- what's on show ----------

        // Changes when anything it depends on does.
        int KeepsNow()
        {
            int k = InOpening ? 19 : 17;
            foreach (var p in cfg.patterns) k = k * 31 + (Surgery.PatternOwned(session.Character, p, cfg) ? run.GunInUse == p.gun ? 2 : 1 : 0);
            k = k * 31 + (WardenBeaten && cfg.toad != null ? 1 : 0);
            k = k * 31 + (cfg.brassback != null && session.HuntDone(cfg.brassback.id) ? 1 : 0);
            k = k * 31 + (cfg.thief != null && session.HuntDone(cfg.thief.id) ? 1 : 0);
            return k * 31 + Brood;
        }

        // Out of her nests, off the belt, and the ones that got lost.
        int Brood => ToadletsHome + (session.GetFlag(CampRegion, HomeFlag) != 0 ? session.GetFlag(CampRegion, LeftFlag) : 0) + session.GetFlag(CampRegion, BasketFlag);

        Vector3 InCamp(Vector2 p) => OnGround(campAt + new Vector3(p.x, 0f, p.y));

        void ShowKeeps()
        {
            // Before there's a gun there's nothing to keep, but there's a pen for anybody who's lost.
            if (!hasCamp || InOpening && cfg.before == null) return;
            int now = KeepsNow();
            if (now == shownKeeps) return;
            shownKeeps = now;
            if (keeps != null) Destroy(keeps.gameObject);
            keeps = new GameObject("Kept").transform;
            keeps.SetParent(transform, false);
            bath = null;
            var c = cfg.camp;
            StandPen(c);
            if (InOpening) return;
            if (c.rack.IsSet) HangGuns(c);
            if (cfg.toad != null && WardenBeaten && c.post.IsSet)
            {
                var post = Stand(c.post, InCamp(c.postAt), 0f, 1f, new Vector3(0.6f, 1.4f, 0.6f), 0.7f);
                var crown = new GameObject("Crown").transform;
                crown.SetParent(post, false);
                crown.localPosition = Vector3.up * 1.5f;
                crown.localRotation = Quaternion.Euler(4f, 20f, -7f);
                var model = cfg.toad.crown.Spawn(crown, "Model");
                if (model != null) model.transform.localPosition = Vector3.zero;
                mats.Convert(model);
                crown.localScale = Vector3.one * c.crownScale;
            }
            if (cfg.brassback != null && session.HuntDone(cfg.brassback.id) && cfg.brassback.tubModel.IsSet) RunBath(c);
            if (cfg.thief != null && session.HuntDone(cfg.thief.id)) PackThiefView.LeavePack(cfg.thief, mats, keeps, InCamp(c.packAt), OnGround).localScale = Vector3.one;
        }

        void StandPen(CampConfig c)
        {
            int brood = Brood;
            if (cfg.toad == null || !c.pen.IsSet || brood <= 0 && cfg.before == null) return;
            Vector3 at = InCamp(c.penAt);
            Stand(c.pen, at, c.penYaw, 1f, Vector3.zero, 0f);
            if (brood <= 0) return;
            var pen = ToadletPen.Build(c, cfg.toad, brood, mats, keeps, at, run.Player.transform, OnGround);
            pen.Croaked += p => PlaySound?.Invoke(c.toadletCroak, p, 1.7f);
            // They know what a gun is.
            pen.Afraid = () => run.Armed;
        }

        Transform Stand(in PrefabModel model, Vector3 at, float yaw, float scale, Vector3 solid, float solidUp)
        {
            var root = new GameObject("Keep").transform;
            root.SetParent(keeps, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            root.localScale = Vector3.one * scale;
            mats.Convert(model.Spawn(root, "Model"));
            if (solid != Vector3.zero)
            {
                var box = root.gameObject.AddComponent<BoxCollider>();
                (box.center, box.size) = (Vector3.up * solidUp, solid);
            }
            return root;
        }

        // Two rows of four, in the order they're found. The one in use leaves its pegs empty.
        void HangGuns(CampConfig c)
        {
            var rack = Stand(c.rack, InCamp(c.rackAt), c.rackYaw, 1f, new Vector3(4.8f, 2.4f, 0.6f), 1.2f);
            for (int i = 0; i < cfg.patterns.Count && i < 8; i++)
            {
                var p = cfg.patterns[i];
                if (p.gun == null || run.GunInUse == p.gun || !Surgery.PatternOwned(session.Character, p, cfg)) continue;
                var gun = new GameObject(p.displayName).transform;
                gun.SetParent(rack, false);
                gun.localRotation = Quaternion.Euler(0f, 90f, 0f);
                gun.localScale = Vector3.one * c.rackGunScale;
                EmptyChassis(p.gun, gun);
                // On its pegs by the middle of whatever shape it is.
                var box = new Bounds(gun.position, Vector3.zero);
                bool any = false;
                foreach (var r in gun.GetComponentsInChildren<Renderer>(false)) if (!any) { box = r.bounds; any = true; } else box.Encapsulate(r.bounds);
                Vector3 want = rack.TransformPoint(new Vector3(-1.68f + 1.12f * (i % 4), i < 4 ? 1.62f : 0.82f, 0.2f));
                gun.position += want - box.center;
            }
        }

        // The right way up, with hot water in.
        void RunBath(CampConfig c)
        {
            Vector3 at = InCamp(c.bathAt);
            float s = c.bathScale;
            var root = new GameObject("The Bath").transform;
            root.SetParent(keeps, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, c.bathYaw, 0f));
            var tub = new GameObject("Tub").transform;
            tub.SetParent(root, false);
            tub.localPosition = Vector3.up * (1.5f * s);
            tub.localRotation = Quaternion.Euler(0f, 0f, 180f);
            tub.localScale = Vector3.one * s;
            var model = cfg.brassback.tubModel.Spawn(tub, "Model");
            if (model != null)
            {
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
            }
            mats.Convert(model);
            var water = mats.Primitive(PrimitiveType.Cylinder, c.bathWater, root, "Water", keepCollider: false).transform;
            water.GetComponent<Renderer>().sharedMaterial = mats.Shiny(c.bathWater, 0.8f, 0.3f);
            water.localPosition = new Vector3(0f, 0.83f * s, -0.08f * s);
            water.localScale = new Vector3(1.52f * s, 0.01f, 1.46f * s);
            var solid = root.gameObject.AddComponent<CapsuleCollider>();
            (solid.radius, solid.height, solid.center) = (0.86f * s, 2f * s, Vector3.up * 0.1f * s);
            bath = at;
        }

        // ---------- using it ----------

        // True when something here has the prompt.
        bool UseCamp(Vector3 feet)
        {
            if (cfg.camp == null) return false;
            if (Orphans > 0 && NearAnEgg(feet))
            {
                Prompt = Orphans == 1 ? "Take the egg back to camp" : $"Take the {Orphans} eggs back to camp";
                if (input.InteractPressed) TakeEggs();
                return true;
            }
            if (!hasCamp || (feet - campAt).sqrMagnitude > 90f * 90f) return false;
            if ((keepsIn -= Time.deltaTime) <= 0f) { keepsIn = 1f; ShowKeeps(); }
            if (bath is not { } tub) return false;
            if ((steamIn -= Time.deltaTime) <= 0f)
            {
                steamIn = 0.22f;
                Vector2 off = Random.insideUnitCircle * (0.6f * cfg.camp.bathScale);
                run.Fx.SpawnShard(tub + new Vector3(off.x, 0.9f * cfg.camp.bathScale, off.y), new Vector3(0.15f, 0.9f, 0.1f), -0.2f, 0.8f, 1.9f, run.SoftFx(new Color(1f, 1f, 1f, 0.3f)));
            }
            if (!Near(feet, tub, cfg.camp.reach) || run.PlayerHealth.Current >= run.PlayerHealth.Max - 0.5f) return false;
            Prompt = "Have a bath (heals you)";
            if (input.InteractPressed) Bathe(tub);
            return true;
        }

        void Bathe(Vector3 tub)
        {
            run.PlayerHealth.Heal(run.PlayerHealth.Max);
            PlaySound?.Invoke(cfg.camp.splash, tub, 1f);
            int drops = run.FxColor(cfg.camp.bathWater);
            for (int i = 0; i < 40; i++)
            {
                Vector3 way = Random.insideUnitSphere;
                way.y = 0.8f + Random.value;
                run.Fx.SpawnShard(tub + Vector3.up * cfg.camp.bathScale, way * (3f + 4f * Random.value), 13f, 0.1f + 0.14f * Random.value, 1f, drops);
            }
            Announced?.Invoke("Clean", "Fully healed! Try to keep the blood off for five minutes");
        }
    }
}
