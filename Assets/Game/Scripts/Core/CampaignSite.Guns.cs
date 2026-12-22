using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Guns lying about the world. Each is an empty chassis lying on a crate where the map marks it; taking it makes
    /// it the character's for good, and Pip can be put in it at a surgery table.
    /// </summary>
    public partial class CampaignSite
    {
        sealed class FoundGun
        {
            public GunPattern pattern;
            public Transform root;
            public Vector3 at;
        }

        readonly List<FoundGun> guns = new();

        void LayOutGuns()
        {
            if (run.Map == null) return;
            foreach (var p in cfg.patterns)
            {
                if (p.gun == null || string.IsNullOrEmpty(p.marker)) continue;
                if (!run.Map.TryMarker(p.marker, out var at)) continue;
                at += p.offset;
                // It lies on whatever is under the marker: a plinth, or the floor.
                if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
                float yaw = p.showYaw;
                Vector3 lid = Crate(at, yaw, cfg.patternCrateScale, transform);
                if (Surgery.PatternOwned(session.Character, p, cfg)) continue;   // the crate stays, empty
                var root = new GameObject("Gun: " + p.displayName).transform;
                root.SetParent(transform, false);
                root.localScale = Vector3.one * cfg.patternShowScale;
                EmptyChassis(p.gun, root);
                LieDown(root, lid, yaw);
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(root, false);
                glow.transform.position = lid + Vector3.up * 0.8f;
                glow.type = LightType.Point;
                glow.color = cfg.opening.chassisGlow;
                glow.range = cfg.opening.chassisGlowRange;
                glow.intensity = cfg.opening.chassisGlowIntensity;
                guns.Add(new FoundGun { pattern = p, root = root, at = at });
            }
        }

        // On its side, resting on the crate's lid with its middle over the crate's.
        void LieDown(Transform gun, Vector3 lid, float yaw)
        {
            gun.SetPositionAndRotation(lid, Quaternion.Euler(0f, yaw + 12f, 0f) * Quaternion.Euler(0f, 0f, 90f));
            Rest(gun, lid);
        }

        // Moves something, however it's turned, so its lowest point is at this height and its middle over the spot.
        static void Rest(Transform gun, Vector3 lid)
        {
            bool any = false;
            var box = new Bounds();
            foreach (var r in gun.GetComponentsInChildren<Renderer>(false))
                if (!any) { box = r.bounds; any = true; } else box.Encapsulate(r.bounds);
            if (any) gun.position += lid - new Vector3(box.center.x, box.min.y, box.center.z);
        }

        // The metal of a gun, with nothing living in it.
        void EmptyChassis(GunConfig gun, Transform root)
        {
            GunController.SpawnParts(gun, root, mats, gun.chassisModules.Contains);
        }

        // True when a gun has the prompt.
        bool TakeGun(Vector3 feet)
        {
            for (int i = 0; i < guns.Count; i++)
            {
                var g = guns[i];
                if (!Near(new Vector3(feet.x, g.at.y, feet.z), g.at, cfg.patternReach) || Mathf.Abs(feet.y - g.at.y) > 3f) continue;
                Prompt = "Take the " + g.pattern.displayName;
                if (!input.InteractPressed || !session.UnlockPattern(g.pattern.id)) return true;
                Destroy(g.root.gameObject);
                guns.RemoveAt(i);
                Announced?.Invoke(g.pattern.displayName, step == OpeningStep.Joined ? "Put Pip in it at a surgery table" : "It's empty, like the other one");
                return true;
            }
            return false;
        }
    }
}
