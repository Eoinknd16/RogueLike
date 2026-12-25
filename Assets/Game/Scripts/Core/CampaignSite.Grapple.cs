using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The Brood Reel, for killing the Mother Toad: Pip's tongue takes hold of a ring and they both go up to it. The
    /// rings hang off the tops of the rocks from the start, and there's a chest by each.
    /// </summary>
    public partial class CampaignSite
    {
        sealed class Ledge
        {
            public LedgeDef def;
            public Vector3 ring, top;
            public Transform closed, open;
        }

        readonly List<Ledge> ledges = new();
        TongueRenderer reel;
        Ledge hauledTo;
        float heldFor, stuckFor;
        Vector3 heldLast;

        /// <summary>A ring that could be taken hold of now. Null: none.</summary>
        public Vector3? RingAt { get; private set; }
        /// <summary>There's a ring up there, and no way of holding on to it yet.</summary>
        public bool RingOutOfReach { get; private set; }
        public bool HasReel => cfg.grapple != null && session.HasKeepsake(cfg.grapple.keepsake);

        void InitGrapple()
        {
            var g = cfg.grapple;
            if (g == null || run.Map == null || !g.post.IsSet) return;
            foreach (var def in g.ledges)
            {
                if (!Top(new Vector3(def.at.x, 0f, def.at.y), out var top)) continue;
                Vector3 way = Quaternion.Euler(0f, def.yaw, 0f) * Vector3.forward, edge = top;
                for (float d = 0.5f; d < 16f; d += 0.5f)
                {
                    if (!Top(top + way * d, out var p) || p.y < top.y - 2.5f) break;
                    edge = p;
                }
                Vector3 foot = edge - way * g.postBack;
                if (Top(foot, out var on)) foot = on;
                var post = new GameObject("Ring Post").transform;
                post.SetParent(transform, false);
                post.SetPositionAndRotation(foot, Quaternion.LookRotation(way));
                mats.Convert(g.post.Spawn(post, "Model"));
                var ledge = new Ledge { def = def, ring = post.TransformPoint(g.ringAt), top = top };
                bool had = session.HasReceipt("xp/ledge/" + def.id);
                // Set back from the edge, looking at it.
                Vector3 at = Vector3.Lerp(top, edge, 0.35f);
                if (Top(at, out var flat)) at = flat;
                ledge.closed = Chest(g.chest, at, way, !had);
                ledge.open = Chest(g.chestOpen, at, way, had);
                ledge.top = at;
                ledges.Add(ledge);
            }
            reel = new TongueRenderer(g.tongueWidth, run.Config.tongue.tongueColor, run.Config.tongue.tongueShine, mats, 1);
            // For anybody who'd already killed her.
            if (WardenBeaten && cfg.toad != null && !HasReel) session.TakeKeepsake(g.keepsake);
        }

        Transform Chest(in PrefabModel model, Vector3 at, Vector3 facing, bool shown)
        {
            var root = new GameObject("Chest").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
            mats.Convert(model.Spawn(root, "Model"));
            root.gameObject.SetActive(shown);
            return root;
        }

        static bool Top(Vector3 at, out Vector3 top)
        {
            top = at;
            if (!Physics.Raycast(new Vector3(at.x, 150f, at.z), Vector3.down, out var hit, 260f, ~0, QueryTriggerInteraction.Ignore)) return false;
            top = hit.point;
            return true;
        }


        /// <summary>The reel's theirs: said once the shouting's died down.</summary>
        System.Collections.IEnumerator GiveReel()
        {
            var g = cfg.grapple;
            if (g == null || !session.TakeKeepsake(g.keepsake)) yield break;
            yield return new WaitForSeconds(6f);
            Announced?.Invoke(g.title, g.line);
        }

        // Every frame, whatever else has the prompt.
        void Grapple(Vector3 feet)
        {
            RingAt = null;
            RingOutOfReach = false;
            var g = cfg.grapple;
            var motor = run.Player.Motor;
            if (g == null || ledges.Count == 0 || motor == null || !run.Armed) return;
            Vector3 chest = feet + Vector3.up * 1.2f;
            if (hauledTo != null) { Haul(chest, motor); return; }
            var cam = Camera.main;
            if (cam == null) return;
            Ledge best = null;
            float least = g.aim;
            foreach (var l in ledges)
            {
                Vector3 to = l.ring - chest;
                if (to.magnitude > g.reach || to.magnitude < g.letGo + 1.5f) continue;
                if (feet.y > l.top.y - 1f && Near(feet, l.top, g.postBack + 16f)) continue;   // already up there
                float off = Vector3.Angle(cam.transform.forward, l.ring - cam.transform.position);
                if (off > least || !Clear(chest, l.ring)) continue;
                (least, best) = (off, l);
            }
            if (best == null) return;
            if (!HasReel) { RingOutOfReach = true; return; }
            RingAt = best.ring;
            if (!input.GrapplePressed || !run.Player.ControlEnabled) return;
            PickUp();   // it's his tongue
            (hauledTo, heldFor, stuckFor, heldLast) = (best, 0f, 0f, feet);
            PlaySound?.Invoke(g.shoot, chest, 1f);
        }

        // Nothing but them in the way.
        bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float far = way.magnitude;
            foreach (var hit in Physics.RaycastAll(from, way / far, far - 1.5f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(run.Player.transform)) return false;
            return true;
        }

        void Haul(Vector3 chest, PlayerMotor motor)
        {
            var g = cfg.grapple;
            float dt = Time.deltaTime;
            heldFor += dt;
            Vector3 to = hauledTo.ring - chest;
            if (heldFor < g.shootSeconds) return;   // it's still on its way up
            if (heldFor - dt < g.shootSeconds) PlaySound?.Invoke(g.latch, hauledTo.ring, 1f);
            float moved = (chest - Vector3.up * 1.2f - heldLast).magnitude;
            heldLast = chest - Vector3.up * 1.2f;
            stuckFor = moved < g.speed * dt * 0.2f && heldFor > g.shootSeconds + 0.15f ? stuckFor + dt : 0f;
            bool there = to.magnitude < g.letGo, enough = input.DodgePressed || stuckFor > 0.3f || heldFor > g.mostSeconds;
            if (!there && !enough)
            {
                float quick = g.speed * Mathf.Clamp01(0.35f + (heldFor - g.shootSeconds) * 4f);
                motor.Pull(to.normalized * quick);
                return;
            }
            // Over the top, and on.
            Vector3 on = hauledTo.top - chest;
            on.y = 0f;
            if (there) motor.Fling((on.sqrMagnitude > 0.1f ? on.normalized : Vector3.zero) * g.carry + Vector3.up * g.hop, 0.45f);
            hauledTo = null;
        }

        void OnDestroy()
        {
            reel?.Dispose();
            EndHunts();
        }

        void DrawReel()
        {
            if (hauledTo == null || reel == null) return;
            float t = Mathf.Clamp01(heldFor / Mathf.Max(0.02f, cfg.grapple.shootSeconds));
            Vector3 from = run.Gun.MuzzlePosition;
            reel.Clear();
            reel.Add(from, Vector3.Lerp(from, hauledTo.ring, t), Time.time);
            reel.Draw();
        }

        // True when a chest has the prompt.
        bool OpenChests(Vector3 feet)
        {
            foreach (var l in ledges)
            {
                if (!l.closed.gameObject.activeSelf || !Near(feet, l.closed.position, cfg.grapple.chestReach)) continue;
                Prompt = "Open it";
                if (!input.InteractPressed) return true;
                l.closed.gameObject.SetActive(false);
                l.open.gameObject.SetActive(true);
                var g = cfg.grapple;
                run.Flask?.Fill();
                session.Award("ledge/" + l.def.id, g.xp, l.def.title);
                string learned = session.LearnWhatTheyKnowLeast(g.research);
                var who = run.Config.families.Find(f => CampaignSession.SpeciesOf(f) == learned);
                Announced?.Invoke(l.def.title, who != null ? $"{l.def.line}. {g.research} {who.displayName} research" : l.def.line);
                PlaySound?.Invoke(g.opened, l.closed.position, 1f);
                int gold = run.FxColor(new Color(1f, 0.82f, 0.3f));
                for (int i = 0; i < 24; i++)
                {
                    Vector3 way = Random.insideUnitSphere;
                    way.y = 1f + Random.value;
                    run.Fx.SpawnShard(l.closed.position + Vector3.up * 0.7f, way * (2.5f + 3f * Random.value), 13f, 0.1f, 1f, gold);
                }
                return true;
            }
            return false;
        }
    }
}
