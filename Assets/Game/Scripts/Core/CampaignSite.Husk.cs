using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Dying in the campaign: Pip walks off in the player's body with everything they'd fitted, and stays out there
    /// until it's taken back. Resting at a table heals, fills the flask, and is where the player wakes next time.
    /// </summary>
    public partial class CampaignSite
    {
        HuskSim husk;
        PrefabModel heroModel;
        /// <summary>The model of whoever's being played. Set before Init.</summary>
        public PrefabModel HeroModel { set => heroModel = value; }

        /// <summary>He's out there somewhere on this map.</summary>
        public bool HuskAbout => husk != null && husk.Alive;
        public Vector3 HuskAt => husk != null ? husk.Position : Vector3.zero;

        void InitHusk()
        {
            run.PlayerHealth.Died += OnPlayerDied;
            var h = session.Character.husk;
            var c = cfg.husk;
            if (c == null || !h.active || c.family == null) return;
            int family = run.Config.families.IndexOf(c.family);
            if (family < 0) return;
            run.Sim.Shots ??= new HostileShots(run.Horde);
            husk = new HuskSim(c, run.Horde, run.Sim.Shots, family, h.build, session.Character.level, new Vector3(h.x, h.y, h.z));
            run.Sim.Husk = husk;
            husk.Woke += () => Announced?.Invoke(c.wokeTitle, c.wokeLine);
            husk.Pulled += pull => { if (run.Player.ControlEnabled) run.Player.Motor?.Push(pull); };
            HuskView.Build(husk, run, mats, heroModel.IsSet ? heroModel : run.Config.player.model, cfg.Pattern(h.build.pattern)?.gun ?? run.Config.gun, cfg, transform, TakeBack);
        }

        // Beaten, or Pip was ripped off him: the build he was wearing goes straight back on.
        void TakeBack()
        {
            if (!session.RecoverHusk()) return;
            run.ApplyBuild(session.Character.build, cfg);
            ApplyStats();
            run.Gun.Gulp(1.5f, 0.6f, true);
            run.PlayerHealth.Heal(run.PlayerHealth.Max);
            Announced?.Invoke(cfg.husk.backTitle, cfg.husk.backLine);
        }

        void OnPlayerDied()
        {
            if (step != OpeningStep.Joined) return;
            session.Fall(HuskSpot(run.Player.transform.position));
        }

        // Where he gets up: where the player fell, unless that's a warden's arena, a room behind a door or a hole.
        Vector3 HuskSpot(Vector3 fell)
        {
            foreach (var d in doors)
                if ((d.inside - fell).sqrMagnitude < 60f * 60f) { fell = d.back; break; }
            if (toad != null && toad.Alive && run.Map.TryMarker(cfg.toad.marker, out var lair))
            {
                Vector3 off = fell - lair;
                off.y = 0f;
                float clear = cfg.toad.leaveRange + 8f;
                if (off.magnitude < clear) fell = lair + (off.sqrMagnitude > 1f ? off.normalized : Vector3.forward) * clear;
            }
            if (brassback != null && brassback.Alive && run.Map.TryMarker(cfg.brassback.marker, out var bath))
            {
                Vector3 off = fell - bath;
                off.y = 0f;
                float clear = cfg.brassback.leaveRange + 4f;
                if (off.magnitude < clear) fell = bath + (off.sqrMagnitude > 1f ? off.normalized : Vector3.forward) * clear;
            }
            if (thief != null && thief.Alive && (fell - thief.Bait).sqrMagnitude < 12f * 12f)
            {
                Vector3 off = Vector3.ProjectOnPlane(fell - thief.Bait, Vector3.up);   // not on top of the bait
                fell = thief.Bait + (off.sqrMagnitude > 1f ? off.normalized : Vector3.forward) * 12f;
            }
            if (ground == null) return fell;
            if ((!ground.Walkable(fell) || Mathf.Abs(ground.Height(fell) - fell.y) > 4f) && ground.TryNearestWalkable(fell, 40, out var near)) fell = near;
            else if (!ground.Walkable(fell)) fell = safeSpot;
            return OnGround(fell);
        }

        // True when he has the prompt.
        bool RipPipOff(Vector3 feet)
        {
            if (husk == null || !husk.CanRip(feet)) return false;
            Prompt = "Rip Pip off";
            if (input.InteractPressed) husk.Rip(feet);
            return true;
        }

        /// <summary>A table is where you stop: health and flask come back, and it's where you wake if you die.</summary>
        void Rest(string marker)
        {
            run.PlayerHealth.Heal(run.PlayerHealth.Max);
            run.Flask?.Fill();
            if (!string.IsNullOrEmpty(marker)) session.RestAt(marker);
        }

        /// <summary>Beside the table this character rested at last, facing it. Null if they never have, or the map has no such table.</summary>
        public static (Vector3 at, float yaw)? Bed(CampaignConfig cfg, MapInstance map, CharacterRecord character)
        {
            if (map == null || character == null || string.IsNullOrEmpty(character.restMarker)) return null;
            foreach (var m in map.Markers)
            {
                if (m.name != character.restMarker) continue;
                Vector3 way = Quaternion.Euler(0f, m.yaw, 0f) * Vector3.forward, at = m.position + way * cfg.wakeDistance;
                if (map.Ground != null)
                {
                    if (!map.Ground.Walkable(at) && map.Ground.TryNearestWalkable(at, 12, out var near)) at = near;
                    at.y = map.Ground.Height(at);
                }
                return (at + Vector3.up * 0.05f, m.yaw + 180f);
            }
            return null;
        }
    }
}
