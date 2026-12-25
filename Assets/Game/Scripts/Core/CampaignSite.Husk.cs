using System.Collections;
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
        HuskView huskView;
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
            MakeHusk(new Vector3(h.x, h.y, h.z), null);
        }

        // He's put there, or he gets up there.
        void MakeHusk(Vector3 at, Vector3? risingFrom)
        {
            var h = session.Character.husk;
            var c = cfg.husk;
            if (c == null || !h.active || c.family == null) return;
            int family = run.Config.families.IndexOf(c.family);
            if (family < 0) return;
            run.Sim.Shots ??= new HostileShots(run.Horde);
            husk = new HuskSim(c, run.Horde, run.Sim.Shots, family, h.build, session.Character.level, at, risingFrom: risingFrom);
            run.Sim.Husk = husk;
            husk.Woke += () => Announced?.Invoke(c.wokeTitle, c.wokeLine);
            husk.Pulled += pull => { if (run.Player.ControlEnabled) run.Player.Motor?.Push(pull); };
            huskView = HuskView.Build(husk, run, mats, heroModel.IsSet ? heroModel : run.Config.player.model, cfg.Pattern(h.build.pattern)?.gun ?? run.Config.gun, cfg, transform, TakeBack);
        }

        // Beaten, or Pip was ripped off him: the build he was wearing goes straight back on.
        void TakeBack()
        {
            if (!session.RecoverHusk()) return;
            Dread(quiet: true);   // they'll be frightened again, but this is about Pip
            run.ApplyBuild(session.Character.build, cfg);
            ApplyStats();
            run.Gun.Gulp(1.5f, 0.6f, true);
            run.PlayerHealth.Heal(run.PlayerHealth.Max);
            Announced?.Invoke(cfg.husk.backTitle, cfg.husk.backLine);
        }

        void OnPlayerDied()
        {
            if (step != OpeningStep.Joined) return;
            bool another = session.Character.husk.active;   // there's one out there already
            session.Fall(HuskSpot(run.Player.transform.position));
            GettingUp = !another && session.Character.husk.active && BodyMotion != null;
            if (GettingUp) StartCoroutine(GetUp());
        }

        /// <summary>Pip's about to walk off in the player's body, or is.</summary>
        public bool GettingUp { get; private set; }

        /// <summary>What moves the player's body.</summary>
        public CharacterAnimator BodyMotion { get; set; }

        // Pip goes for the neck, and what's left of them stands up under him.
        IEnumerator GetUp()
        {
            var c = cfg.husk;
            yield return new WaitForSeconds(c.takenAfter);
            Vector3 ahead = run.Player.transform.forward;
            var gun = run.Gun.transform;
            Vector3 from = gun.position;
            Quaternion was = gun.rotation, upright = Quaternion.LookRotation(ahead);
            run.Gun.Startle();
            for (float t = 0f; t < 1f; t += Time.deltaTime / c.takenSeconds)
            {
                BodyMotion.GunTaken = (Vector3.Lerp(from, BodyMotion.Neck, t) + Vector3.up * (c.takenHigh * Mathf.Sin(t * Mathf.PI)), Quaternion.Slerp(was, upright, t * 1.4f));
                yield return null;
            }
            Vector3 neck = BodyMotion.Neck;
            run.Gush(neck, 1.3f);
            PlaySound?.Invoke(c.rip, neck, 1f);
            BodyMotion.GunTaken = null;
            if (run.Worn != null) run.Worn.gameObject.SetActive(false);
            run.Gun.gameObject.SetActive(false);
            MakeHusk(run.Player.transform.position, ahead);
            // He's got something to say about it, and he says it to whoever's watching.
            if (husk != null && Camera.main is { } eye) husk.LooksTo = Vector3.ProjectOnPlane(eye.transform.position - husk.Position, Vector3.up).normalized;
        }

        /// <summary>They've woken at a table, in a world that never stopped: friends are in it.</summary>
        public void WakeUp()
        {
            StopAllCoroutines();
            (GettingUp, going, Dark) = (false, false, 0f);
            if (BodyMotion != null) BodyMotion.GunTaken = null;
            if (run.Worn != null) run.Worn.gameObject.SetActive(true);
            run.Gun.gameObject.SetActive(true);
            // One that got up just now goes to wherever it's been written down that he is.
            var h = session.Character.husk;
            bool there = husk != null && husk.Alive && h.active && (husk.Position - new Vector3(h.x, h.y, h.z)).sqrMagnitude < 60f * 60f;
            if (!there)
            {
                husk?.Vanish();
                if (huskView != null) Destroy(huskView.gameObject);
                (husk, huskView) = (null, null);
                MakeHusk(new Vector3(h.x, h.y, h.z), null);
                if (husk == null) run.Sim.Husk = null;
            }
            run.ApplyBuild(session.Character.build, cfg);
            ApplyStats();
            run.PlayerHealth.Heal(run.PlayerHealth.Max);
            run.Flask?.Fill();
            safeSpot = run.Player.transform.position;
            safeYaw = run.Player.transform.eulerAngles.y;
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
            Vector3 Clear(Vector2 middle, float clear)
            {
                Vector3 off = fell - new Vector3(middle.x, fell.y, middle.y);
                return off.sqrMagnitude >= clear * clear ? fell : new Vector3(middle.x, fell.y, middle.y) + (off.sqrMagnitude > 1f ? off.normalized : Vector3.forward) * clear;
            }
            if (king is { Alive: true, Tame: false }) fell = Clear(cfg.king.court, cfg.king.roam + 6f);
            if (shepherd is { Alive: true }) fell = Clear(cfg.shepherd.glade, cfg.shepherd.leaveRange + 4f);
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
