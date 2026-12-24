using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Somebody who lives here: one of the heroes' bodies in other colours, moved by the player's own animation. They get
    /// on with their work, look round when somebody comes, and jump when a gun goes off.
    /// </summary>
    public sealed class PersonView : MonoBehaviour, IMover
    {
        RunController run;
        PeopleConfig cfg;
        CharacterAnimator motion;
        CapsuleCollider solid;
        float home, busyIn, body;
        Transform held;

        public PersonDef Who { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public bool Fallen => false;
        /// <summary>Making themselves small.</summary>
        public bool Kneeling { get; set; }
        public bool Drinking => false;
        /// <summary>Not at their work: up on something, say.</summary>
        public bool Stuck { get; private set; }
        /// <summary>Until when they're talking to somebody.</summary>
        public float TalksUntil { get; set; } = -1f;
        /// <summary>Somewhere over their head.</summary>
        public Vector3 Over => transform.position + Vector3.up * (body * Who.size + 0.4f);

        public static PersonView Build(PersonDef who, PeopleConfig config, RunController run, MaterialFactory mats, Transform parent)
        {
            var view = new GameObject(who.displayName).AddComponent<PersonView>();
            view.transform.SetParent(parent, false);
            (view.Who, view.cfg, view.run) = (who, config, run);
            var campaign = run.Config.campaign;
            var frame = campaign.player != null ? campaign.player : run.Config.player;
            view.Motor = new PlayerMotor(frame);
            view.body = frame.capsuleHeight;
            var hero = campaign.Hero(who.hero);
            var model = hero != null && hero.model.IsSet ? hero.model : frame.model;
            var figure = model.Spawn(view.transform, "Body");
            if (figure == null) return view;
            mats.Convert(figure);
            foreach (var r in figure.GetComponentsInChildren<Renderer>(true))
            {
                if (who.without.Exists(w => r.name.StartsWith(w, System.StringComparison.Ordinal))) { r.enabled = false; continue; }
                var now = r.sharedMaterials;
                for (int i = 0; i < now.Length; i++)
                    foreach (var p in who.paint)
                        if (now[i] != null && Plain(now[i].name) == p.material) { now[i] = mats.Painted(now[i], p.color); break; }
                r.sharedMaterials = now;
            }

            // The animation wants a gun to hold. Theirs isn't there.
            var hand = new GameObject("Hand");
            hand.transform.SetParent(view.transform, false);
            var gun = hand.AddComponent<GunController>();
            gun.Init(run.Config.gun, run.Horde, new GunSim(run.Config.gun, run.Horde, null), view.transform, mats);
            gun.SetAssembly(GunController.Assembly.None);
            view.motion = view.gameObject.AddComponent<CharacterAnimator>();
            view.motion.Init(frame.animation, view, frame, figure.transform, gun);
            if (who.holds.IsSet)
            {
                view.held = new GameObject("Held").transform;
                view.held.SetParent(view.transform, false);
                mats.Convert(who.holds.Spawn(view.held, "Model"));
                view.motion.Carried = view.held;
            }
            view.transform.localScale = Vector3.one * who.size;
            view.solid = view.gameObject.AddComponent<CapsuleCollider>();
            (view.solid.radius, view.solid.height, view.solid.center) = (0.42f, 1.7f, Vector3.up * 0.85f);
            return view;
        }

        // A material's own name, without what's been done to it since.
        static string Plain(string name)
        {
            int cut = name.IndexOf(" (", System.StringComparison.Ordinal);
            return cut > 0 ? name[..cut] : name;
        }

        public void Stand(Vector3 at, float yaw, bool stuck)
        {
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            (home, Stuck, Kneeling) = (yaw, stuck, stuck);
            solid.enabled = !stuck;
        }

        /// <summary>Something went off right by them.</summary>
        public void Jump(Vector3 from) { if (motion != null) motion.Jolt(from, 0.4f); }

        /// <summary>A hand goes up, to somebody.</summary>
        public void Wave() { if (motion != null) motion.Reach(transform.position + transform.forward * 0.5f + Vector3.up * (body * Who.size + 0.5f)); }

        void Update()
        {
            if (run == null || run.Player == null || GameMenu.Frozen) return;
            float dt = Time.deltaTime;
            Vector3 to = run.Player.transform.position - transform.position;
            to.y = 0f;
            float far = to.magnitude;
            if (far > 70f) return;
            Motor.Follow(Vector3.zero, false, MoveState.Run);
            bool minds = far < cfg.notices && !run.PlayerHealth.IsDead || Time.time < TalksUntil;
            float want = minds && far > 0.05f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : home;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, want, 0f), cfg.turns * dt);
            if (motion == null || (busyIn -= dt) > 0f) return;
            busyIn = Random.Range(cfg.busyEvery.x, cfg.busyEvery.y);
            if (Time.time < TalksUntil) motion.Reach(transform.position + transform.rotation * new Vector3(Random.Range(-0.5f, 0.1f), 1.15f + 0.3f * Random.value, 0.6f) * Who.size);
            else if (!minds && !Stuck && Who.worksAt != Vector3.zero)
                motion.Reach(transform.position + Quaternion.Euler(0f, home, 0f) * (Who.worksAt + 0.12f * Random.insideUnitSphere));
        }
    }
}
