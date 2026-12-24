using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The rooms behind the doors: each holds a puzzle, and a keepsake on its plinth once that's solved.</summary>
    public partial class CampaignSite
    {
        sealed class VaultRoom
        {
            public VaultSim sim;
            public Transform parcel;
            public Vector3 plinth;
            public string name;
        }

        readonly List<VaultRoom> vaults = new();

        void InitVaults()
        {
            var v = cfg.vaults;
            if (v == null || run.Map == null) return;
            foreach (var room in v.rooms)
            {
                if (!run.Map.TryMarker(room.marker, out var middle) || !run.Map.TryMarker(room.rewardMarker, out var plinth)) continue;
                // The marker hangs at the floor or a little under it.
                if (Physics.Raycast(middle + Vector3.up * 2f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) middle = hit.point;
                var sim = VaultSim.Make(v, room, middle, run.Config.families);
                if (session.VaultSolved(room.id)) sim.AlreadySolved();
                run.Sim.Vaults.Add(sim);
                run.Sim.Share(64 + v.rooms.IndexOf(room), sim);
                var vault = new VaultRoom { sim = sim, plinth = plinth, name = room.marker };
                vaults.Add(vault);
                VaultView.Build(sim, v, run, mats, cfg, transform);
                sim.WasSolved += () => OnVaultSolved(vault);
                sim.Sounded += (set, at, pitch) => PlaySound?.Invoke(set, at, pitch);
                if (Waiting(vault)) SetOut(vault);
            }
        }

        /// <summary>A sound from a room: which, where, and a pitch over its own.</summary>
        public event System.Action<SoundSet, Vector3, float> PlaySound;

        // There's something on the plinth this character hasn't got.
        bool Waiting(VaultRoom v) =>
            (!string.IsNullOrEmpty(v.sim.Room.keepsake) && !session.HasKeepsake(v.sim.Room.keepsake)) ||
            (v.sim.Room.specimen != null && !session.HasReceipt(SpecimenKey(v)));

        static string SpecimenKey(VaultRoom v) => WorldKey.Of("vault", v.sim.Room.id + "/specimen");

        void SetOut(VaultRoom v)
        {
            v.parcel = new GameObject("Parcel").transform;
            v.parcel.SetParent(transform, false);
            v.parcel.position = v.plinth + Vector3.up * 0.9f;
            mats.Convert(cfg.vaults.parcel.Spawn(v.parcel, "Model"));
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(v.parcel, false);
            (glow.type, glow.color, glow.range, glow.intensity) = (LightType.Point, v.sim.Room.light, 5f, 2.5f);
        }

        void OnVaultSolved(VaultRoom v)
        {
            session.SolveVault(v.sim.Room.id, v.name);
            run.SlowTime(0.4f);
            OpenShortcuts();
            Announced?.Invoke(v.name + " is open", Waiting(v) ? "You did it! Your prize is on the plinth" : "");
        }

        // True when a room has the prompt.
        bool UseVaults(Vector3 feet)
        {
            float burden = 1f;
            bool prompted = false;
            foreach (var v in vaults)
            {
                if ((v.sim.Middle - feet).sqrMagnitude > 40f * 40f) continue;
                burden = v.sim.Burden;
                if (v.parcel != null)
                {
                    v.parcel.position = v.plinth + Vector3.up * (1.55f + 0.07f * Mathf.Sin(Time.time * 1.8f));
                    v.parcel.Rotate(0f, (v.sim.Solved ? 50f : 12f) * Time.deltaTime, 0f, Space.World);
                    Vector3 d = v.plinth - feet;
                    if (new Vector2(d.x, d.z).magnitude < cfg.vaults.takeReach)
                    {
                        prompted = true;
                        if (!v.sim.Solved) { Prompt = "It's stuck! Solve the room to free it"; PromptBlocked = true; }
                        else
                        {
                            var k = cfg.levels != null ? cfg.levels.Keepsake(v.sim.Room.keepsake) : null;
                            Prompt = "Take " + (k != null ? k.displayName : "what's here");
                            if (input.InteractPressed) Take(v, k);
                        }
                        break;
                    }
                }
                if (v.sim.Prompt(feet) is not { } text) continue;
                Prompt = text;
                prompted = true;
                if (input.InteractPressed) v.sim.Interact(feet);
                break;
            }
            run.Burden = burden;
            return prompted;
        }

        void Take(VaultRoom v, Keepsake k)
        {
            if (v.sim.Room.specimen != null) session.CollectSpecimen(SpecimenKey(v), CampaignSession.SpeciesOf(v.sim.Room.specimen));
            if (k != null && session.TakeKeepsake(k.id)) Announced?.Invoke(char.ToUpperInvariant(k.displayName[0]) + k.displayName[1..], k.line);
            Pocket(v.parcel, v.sim.Room.light);
            v.parcel = null;
            run.Gun.Gulp(1.2f, 0.4f, true);
        }

        // What to say on the way into a room: its puzzle's hint, until it's solved.
        string RoomHint(Vector3 inside)
        {
            foreach (var v in vaults) if ((v.sim.Middle - inside).sqrMagnitude < 30f * 30f) return v.sim.Solved ? "" : v.sim.Room.hint;
            return "";
        }
    }
}
