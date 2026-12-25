using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// What the wardens outside the Basin pay: legs for Pip, so he can be stood somewhere to shoot by himself for a bit,
    /// and a whistle that brings something small to fight on your side.
    /// </summary>
    public partial class CampaignSite
    {
        readonly List<ToolDef> tools = new();
        readonly Dictionary<ToolDef, float> resting = new();
        ToolDef inHand;
        Transform stand, seat;
        float standLeft, standFor;
        readonly List<(int id, int generation)> called = new();   // by the whistle, and still here

        /// <summary>The tool on the button, for the HUD. Null: they haven't got one.</summary>
        public ToolDef Tool => inHand;
        /// <summary>How ready it is, 0 to 1.</summary>
        public float ToolReady => inHand == null ? 0f : 1f - Mathf.Clamp01((resting.TryGetValue(inHand, out float left) ? left : 0f) / Mathf.Max(0.1f, inHand.rests));
        /// <summary>Pip's stood on his own, and how much longer he's got, 0 to 1. Below 0: he isn't.</summary>
        public float StandLeft01 => stand != null ? standLeft / Mathf.Max(0.1f, standFor) : -1f;
        public int ToolCount => tools.Count;

        void FindTools()
        {
            tools.Clear();
            if (cfg.tools == null) return;
            foreach (var t in cfg.tools.tools) if (session.HasKeepsake(t.keepsake)) tools.Add(t);
            if (inHand == null || !tools.Contains(inHand)) inHand = tools.Count > 0 ? tools[^1] : null;
        }

        // What goes on whatever they're doing, even lying dead: he comes back to their hands, and the seedlings go home.
        void KeepTools(Vector3 feet, float dt)
        {
            if (cfg.tools == null || tools.Count == 0) return;
            foreach (var t in tools) if (resting.TryGetValue(t, out float left) && left > 0f) resting[t] = Mathf.Max(0f, left - dt);
            if (stand != null) TickStand(feet, dt);
            SendHome();
        }

        void UseTools(Vector3 feet)
        {
            if (cfg.tools == null || tools.Count == 0 || !run.Armed || !run.Player.ControlEnabled || hauledTo != null) return;
            if (input.NextToolPressed && tools.Count > 1)
            {
                inHand = tools[(tools.IndexOf(inHand) + 1) % tools.Count];
                if (run.Config.sound != null) PlaySound?.Invoke(run.Config.sound.gear, feet + Vector3.up, 1.2f);
            }
            if (!input.ToolPressed || inHand == null) return;
            if (inHand.kind == ToolKind.Legs && stand != null) { PickUp(); return; }
            if (ToolReady < 1f) return;
            if (inHand.kind == ToolKind.Legs) StandHim(feet, inHand);
            else Whistle(feet, inHand);
        }

        // ---------- legs ----------

        void StandHim(Vector3 feet, ToolDef t)
        {
            Vector3 facing = run.Player.transform.forward;
            facing.y = 0f;
            facing.Normalize();
            float ahead = Physics.SphereCast(feet + Vector3.up * 1.1f, 0.3f, facing, out var wall, t.ahead + 0.3f, ~0, QueryTriggerInteraction.Ignore) && !wall.collider.transform.IsChildOf(run.Player.transform) ? Mathf.Max(0.6f, wall.distance - 0.1f) : t.ahead;
            Vector3 at = feet + facing * ahead;
            // Down on the ground, however high up they are.
            at = Physics.Raycast(at + Vector3.up * 1.4f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(run.Player.transform) ? hit.point : OnGround(at);
            stand = new GameObject("Walker Legs").transform;
            stand.SetParent(transform, false);
            stand.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
            mats.Convert(t.model.Spawn(stand, "Model"));
            seat = new GameObject("Seat").transform;
            seat.SetParent(stand, false);
            standLeft = standFor = t.seconds;
            run.Gun.PosedAt = seat;
            Sit(t, 0f);
            run.StandGun(at + Vector3.up * 0.1f);
            run.Gun.Startle();
            PlaySound?.Invoke(t.used, at, 1f);
        }

        void TickStand(Vector3 feet, float dt)
        {
            standLeft -= dt;
            int target = run.Sim.Gun.Target;
            Vector3 to = target >= 0 && run.Horde.IsAlive(target) ? run.Horde.Center(target) - seat.position : stand.forward;
            if (to.sqrMagnitude > 0.01f) seat.rotation = Quaternion.RotateTowards(seat.rotation, Quaternion.LookRotation(to), 520f * dt);
            // It unfolds, and shuffles about as he shoots.
            float open = Mathf.Clamp01((standFor - standLeft) / 0.25f), t = Time.time;
            stand.localScale = new Vector3(1f + 0.4f * (1f - open), Mathf.Max(0.1f, open), 1f + 0.4f * (1f - open));
            Sit(cfg.tools.Find(ToolKind.Legs), target >= 0 ? 0.03f * Mathf.Sin(t * 26f) : 0.02f * Mathf.Sin(t * 3f));
            if (standLeft <= 0f || run.PlayerHealth.IsDead || Flat(stand.position - feet) > cfg.tools.leash) PickUp();
        }

        // His belly stays in the seat, whichever way he's looking.
        void Sit(ToolDef t, float bob) => seat.position = stand.position + Vector3.up * ((t.high + bob) * stand.localScale.y) - seat.forward * t.back;

        // Back in their hands. What he didn't use comes off the wait.
        void PickUp()
        {
            if (stand == null) return;
            var t = cfg.tools.Find(ToolKind.Legs);
            if (t != null) resting[t] = t.rests * Mathf.Clamp01(1f - Mathf.Max(0f, standLeft) / Mathf.Max(0.1f, standFor) * 0.85f);
            Vector3 at = stand.position;
            Destroy(stand.gameObject);
            stand = seat = null;
            run.Gun.PosedAt = null;
            run.StandGun(null);
            if (run.Config.sound != null) PlaySound?.Invoke(run.Config.sound.gear, at + Vector3.up, 1f);
        }

        // ---------- the whistle ----------

        // Something small comes up out of the ground and minds whatever Pip minds.
        void Whistle(Vector3 feet, ToolDef t)
        {
            int family = run.Config.families.IndexOf(t.ally);
            if (family < 0) return;
            resting[t] = t.rests;
            PlaySound?.Invoke(t.used, feet + Vector3.up, 1f);
            if (session.Visiting) { run.Sim.Horde.StunRound(feet, t.scatter, 1.6f); Puff(feet, t); return; }   // the host has the creatures: a friend's only frightens them
            for (int i = 0; i < Mathf.Max(1, t.many); i++)
            {
                Vector3 at = feet + Quaternion.Euler(0f, run.Player.transform.eulerAngles.y + 40f + i * 140f, 0f) * Vector3.forward * 1.6f;
                if (ground != null && !ground.Walkable(at) && !ground.TryNearestWalkable(at, 4, out at)) at = feet;
                int id = run.Horde.SpawnResident(family, OnGround(at), feet, 12f);
                if (id < 0) continue;
                run.Horde.Grow(id, t.allyScale);
                run.Horde.Rouse(id);
                run.Horde.Charm(id, t.seconds, t.bite, burstAtEnd: false);
                called.Add((id, run.Horde.Generation[id]));
                Puff(OnGround(at), t);
            }
        }

        // They've done what they came for, and it's back into the ground before they think of anything else.
        void SendHome()
        {
            for (int i = called.Count - 1; i >= 0; i--)
            {
                var (id, generation) = called[i];
                bool here = run.Horde.IsAlive(id) && run.Horde.Generation[id] == generation;
                if (here && run.Horde.CharmLeft[id] > 0f) continue;
                if (here)
                {
                    Puff(run.Horde.Position[id], cfg.tools.Find(ToolKind.Whistle));
                    run.Horde.Remove(id);
                }
                called.RemoveAt(i);
            }
        }

        void Puff(Vector3 at, ToolDef t)
        {
            int color = run.FxColor(t.color);
            run.Fx.Spawn(at + Vector3.up * 0.4f, 0.4f, 2.4f, 0.35f, color, 0.4f);
            for (int i = 0; i < 16; i++) run.Fx.SpawnShard(at + Vector3.up * 0.3f, Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * 2.4f + Vector3.up * 2.6f, 8f, 0.1f, 0.8f, color);
        }
    }
}
