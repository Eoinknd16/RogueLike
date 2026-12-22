using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The campaign's opening: find a gun chassis, find Pip, and put one in the other at a surgery table.
    /// Until then the scavenger has nothing to fire and creatures leave them alone.
    /// </summary>
    public partial class CampaignSite
    {
        OpeningStep step;
        Transform chassis;
        PipPet pip;
        Vector3 chassisAt, pipAt;

        /// <summary>True until Pip is in the gun.</summary>
        public bool InOpening => !InRange && step != OpeningStep.Joined;
        /// <summary>What to do next in the opening, or null after it.</summary>
        public string Objective { get; private set; }
        /// <summary>Where, and what the marker says.</summary>
        public Vector3 ObjectiveAt { get; private set; }
        public string ObjectiveLabel { get; private set; }
        /// <summary>Big text and a line under it, when the opening moves on.</summary>
        public event System.Action<string, string> Announced;

        void InitOpening()
        {
            step = session.Character.opening;
            var o = cfg.opening;
            chassisAt = OnGround(Placed(o.chassisMarker, o.chassisOffset));
            pipAt = OnGround(Placed(o.pipMarker, o.pipOffset));
            EnterStep();
        }

        Vector3 Placed(string marker, Vector3 offset) =>
            (run.Map != null && run.Map.TryMarker(marker, out var at) ? at : run.Player.transform.position) + offset;

        void EnterStep()
        {
            var o = cfg.opening;
            var player = run.Player.transform;
            Vector3 beside = OnGround(player.position - (player.right + player.forward) * (o.pipFollowDistance * 0.7f));
            run.SetAssembly(step switch
            {
                OpeningStep.Start => GunController.Assembly.None,
                OpeningStep.Joined => GunController.Assembly.Complete,
                _ => GunController.Assembly.Chassis,
            });

            if (chassis != null && step != OpeningStep.Start) Destroy(chassis.gameObject);
            if (step == OpeningStep.Start) chassis = BuildChassis();

            if (step == OpeningStep.Joined)
            {
                if (pip != null) Destroy(pip.gameObject);
                pip = null;
            }
            else
            {
                if (pip == null) pip = PipPet.Build(o, mats, transform, player, ground, step == OpeningStep.FoundPip ? beside : pipAt);
                pip.Following = step == OpeningStep.FoundPip;
            }

            Objective = step switch
            {
                OpeningStep.Start => "Find a gun chassis",
                OpeningStep.HasChassis => "Find something living to put in it",
                OpeningStep.FoundPip => "Take Pip to a surgery table",
                _ => null,
            };
        }

        // The chassis lying in the sand: the gun's own model with only the metal showing.
        Transform BuildChassis()
        {
            var o = cfg.opening;
            var gun = run.Config.gun;
            var root = new GameObject("Gun Chassis").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(chassisAt + Vector3.up * o.chassisLift, Quaternion.Euler(o.chassisRotation));
            var model = gun.model.Spawn(root, "Model");
            if (model != null)
            {
                mats.Convert(model);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    r.gameObject.SetActive(!r.name.StartsWith(gun.modulePrefix) || gun.chassisModules.Contains(r.name.Substring(gun.modulePrefix.Length)));
            }
            if (o.chassisGlowRange > 0f)
            {
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(root, false);
                glow.transform.position = chassisAt + Vector3.up;
                glow.type = LightType.Point;
                glow.color = o.chassisGlow;
                glow.range = o.chassisGlowRange;
                glow.intensity = o.chassisGlowIntensity;
            }
            return root;
        }

        void Advance(OpeningStep to, string title, string line)
        {
            if (!session.AdvanceOpening(to)) return;
            step = to;
            EnterStep();
            Announced?.Invoke(title, line);
        }

        // True when the opening has the prompt.
        bool UpdateOpening(Vector3 feet)
        {
            // The surgery screen does the joining, so notice when it has.
            if (step != session.Character.opening)
            {
                step = session.Character.opening;
                EnterStep();
                if (step == OpeningStep.Joined)
                {
                    run.Fx.Spawn(run.Gun.transform.position, 0.3f, 2.2f, 0.4f, crackColor);
                    run.Gun.Startle();
                    Announced?.Invoke("Pip is in the gun", "Kill or eat creatures to learn their parts, then fit them at a table");
                }
            }
            if (step == OpeningStep.Joined) return false;

            var o = cfg.opening;
            switch (step)
            {
                case OpeningStep.Start:
                    ObjectiveAt = chassisAt;
                    ObjectiveLabel = "Something metal";
                    if (!Near(feet, chassisAt, o.reach)) return false;
                    Prompt = "Pick up the gun chassis";
                    if (input.InteractPressed) Advance(OpeningStep.HasChassis, "Scrapframe chassis", "It's empty. It needs something living inside it");
                    return true;
                case OpeningStep.HasChassis:
                    ObjectiveAt = pipAt;
                    ObjectiveLabel = "Something moving";
                    if (!Near(feet, pipAt, o.reach)) return false;
                    Prompt = "Hold out your hand";
                    if (input.InteractPressed) Advance(OpeningStep.FoundPip, "Pip", "It trusts you. It'll follow wherever you go");
                    return true;
                default:
                    ObjectiveAt = TablePosition;
                    ObjectiveLabel = "Surgery table";
                    return false;
            }
        }

        static bool Near(Vector3 a, Vector3 b, float reach) => (a - b).sqrMagnitude <= reach * reach;
    }
}
