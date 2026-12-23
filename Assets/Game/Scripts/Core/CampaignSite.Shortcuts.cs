using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>A second way through each vault room, open for good once its puzzle's solved: up a ladder to somewhere else, and back down a hatch.</summary>
    public partial class CampaignSite
    {
        sealed class OpenWay { public Shortcut def; public Vector3 ladder, hatch; public Transform rungs, lid; }

        readonly List<OpenWay> openWays = new();

        // Any that have been earned and aren't there yet.
        void OpenShortcuts()
        {
            if (run.Map == null || !cfg.ladder.IsSet || !cfg.hatch.IsSet) return;
            foreach (var s in cfg.shortcuts)
            {
                if (openWays.Exists(w => w.def == s)) continue;
                var door = doors.Find(d => d.def.marker == s.room);
                if (door == null || !run.Map.TryMarker(s.marker, out var at)) continue;
                VaultRoom room = null;
                foreach (var v in vaults) if ((v.sim.Middle - door.inside).sqrMagnitude < 30f * 30f) room = v;
                // The Dry Lock has no puzzle: its gun's the thing.
                bool open = room != null ? room.sim.Solved : RoomDone(door);
                if (!open) continue;
                Vector3 hatch = at + new Vector3(s.offset.x, 0f, s.offset.y);
                if (ground != null && !ground.Walkable(hatch) && ground.TryNearestWalkable(hatch, 24, out var near)) hatch = near;
                hatch = OnGround(hatch);
                Vector3 middle = room != null ? room.sim.Middle : door.inside + (door.inside - door.exit).normalized * 10f;
                Vector3 foot = middle + cfg.ladderAt;
                if (Physics.Raycast(foot + Vector3.up * 2f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) foot = hit.point;
                openWays.Add(new OpenWay { def = s, ladder = foot, hatch = hatch, rungs = Way(cfg.ladder, foot, middle), lid = Way(cfg.hatch, hatch, at) });
            }
        }

        // Faces the middle of wherever it is.
        Transform Way(in PrefabModel model, Vector3 at, Vector3 towards)
        {
            var root = new GameObject("Shortcut").transform;
            root.SetParent(transform, false);
            Vector3 way = Vector3.ProjectOnPlane(towards - at, Vector3.up);
            root.SetPositionAndRotation(at, Quaternion.LookRotation(way.sqrMagnitude > 0.01f ? way : Vector3.forward));
            mats.Convert(model.Spawn(root, "Model"));
            return root;
        }

        bool UseShortcuts(Vector3 feet)
        {
            foreach (var w in openWays)
            {
                bool up = Near(feet, w.ladder, cfg.shortcutReach);
                if (!up && !Near(feet, w.hatch, cfg.shortcutReach)) continue;
                Prompt = up ? w.def.upText : w.def.downText;
                if (!input.InteractPressed) return true;
                var to = up ? w.lid : w.rungs;
                WarpTo(to.position + to.forward * (cfg.shortcutReach * 0.7f), to.forward);
                return true;
            }
            return false;
        }
    }
}
