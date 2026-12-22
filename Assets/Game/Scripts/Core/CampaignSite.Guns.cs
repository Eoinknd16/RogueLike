using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Guns lying about the world. Each is an empty chassis on show where the map marks it; taking it makes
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
                if (p.gun == null || string.IsNullOrEmpty(p.marker) || Surgery.PatternOwned(session.Character, p, cfg)) continue;
                if (!run.Map.TryMarker(p.marker, out var at)) continue;
                at += p.offset;
                // It lies on whatever is under the marker: a plinth, or the floor.
                if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
                var root = new GameObject("Gun: " + p.displayName).transform;
                root.SetParent(transform, false);
                root.position = at + Vector3.up * 0.9f;
                root.localScale = Vector3.one * cfg.patternShowScale;
                EmptyChassis(p.gun, root);
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(root, false);
                glow.transform.position = at + Vector3.up * 1.6f;
                glow.type = LightType.Point;
                glow.color = cfg.opening.chassisGlow;
                glow.range = cfg.opening.chassisGlowRange;
                glow.intensity = cfg.opening.chassisGlowIntensity;
                guns.Add(new FoundGun { pattern = p, root = root, at = at });
            }
        }

        // The metal of a gun, with nothing living in it.
        void EmptyChassis(GunConfig gun, Transform root)
        {
            var model = gun.model.Spawn(root, "Model");
            if (model == null) return;
            mats.Convert(model);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                r.gameObject.SetActive(!r.name.StartsWith(gun.modulePrefix) || gun.chassisModules.Contains(r.name.Substring(gun.modulePrefix.Length)));
        }

        // True when a gun has the prompt.
        bool TakeGun(Vector3 feet)
        {
            for (int i = 0; i < guns.Count; i++)
            {
                var g = guns[i];
                g.root.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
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
