using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Pip before the surgery: a small creature that sits where it's found, looks up at whoever comes near,
    /// then hops along behind the scavenger. Visual only; CampaignSite decides when it exists.
    /// </summary>
    public class PipPet : MonoBehaviour
    {
        CampaignOpening cfg;
        Transform leader;
        GroundMap ground;
        Transform body;
        float hop = -1f;   // seconds into the current hop, or below zero while sitting
        float rest;
        Vector3 from, to;

        public bool Following { get; set; }
        /// <summary>Somebody's petting him: he stays put, and can't quite keep still.</summary>
        public bool Petted { get; set; }

        public static PipPet Build(CampaignOpening config, MaterialFactory mats, Transform parent, Transform follow, GroundMap map, Vector3 at)
        {
            var pet = new GameObject("Pip").AddComponent<PipPet>();
            pet.transform.SetParent(parent, false);
            pet.transform.position = at;
            pet.cfg = config;
            pet.leader = follow;
            pet.ground = map;
            pet.body = new GameObject("Body").transform;
            pet.body.SetParent(pet.transform, false);
            pet.size = config.pipLook.IsSet ? config.pipLookScale : config.pipScale;
            pet.body.localScale = Vector3.one * pet.size;
            if (config.pipLook.IsSet) pet.pip = LoosePip.Build(config.pipLook, mats, pet.body);
            else foreach (var part in config.pipParts)
            {
                var t = mats.Primitive(part.shape, part.color, pet.body, part.name, keepCollider: false).transform;
                t.localPosition = part.offset;
                t.localRotation = Quaternion.Euler(part.rotation);
                t.localScale = part.scale;
            }
            pet.GroundY(at);
            pet.lean = pet.slope;
            pet.Face(1f);
            return pet;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (cfg == null || leader == null || dt <= 0f) return;

            if (Petted && hop < 0f)
            {
                // Up and down on the spot.
                if ((rest -= dt) <= 0f) (from, to, hop) = (transform.position, transform.position, 0f);
            }
            else if (Following && hop < 0f)
            {
                rest -= dt;
                Vector3 gap = leader.position - transform.position;
                if (gap.magnitude > cfg.pipCatchUpDistance) transform.position = Behind();   // lost: turn up again out of sight
                else if (Flat(gap) > cfg.pipFollowDistance && rest <= 0f) StartHop(gap);
            }
            if (hop >= 0f)
            {
                hop += dt;
                float t = Mathf.Clamp01(hop / cfg.pipHopSeconds);
                transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * cfg.pipHopHeight * (Petted ? 0.45f : 1f));
                if (t >= 1f) { hop = -1f; rest = landedRest = Petted ? 0.34f : cfg.pipRestSeconds; }
            }
            Face(1f - Mathf.Exp(-cfg.pipTurnSharpness * dt));
            // Sits square to the slope, so no foot hangs in the air.
            lean = Vector3.Slerp(lean, hop >= 0f ? Vector3.up : slope, 1f - Mathf.Exp(-cfg.pipTurnSharpness * dt));
            body.rotation = Quaternion.FromToRotation(Vector3.up, lean) * transform.rotation;

            // Squashes on landing and stretches in the air; breathes while it sits.
            float air = hop >= 0f ? Mathf.Sin(Mathf.Clamp01(hop / cfg.pipHopSeconds) * Mathf.PI) : 0f;
            float breath = Mathf.Sin(Time.time * cfg.pipBreathsPerSecond * Mathf.PI * 2f) * cfg.pipBreath * (1f - air);
            float land = hop < 0f && rest > 0f ? Mathf.Clamp01(1f - (landedRest - rest) / Mathf.Max(0.01f, cfg.pipRestSeconds)) * cfg.pipSquash : 0f;
            float tall = 1f + air * cfg.pipSquash + breath - land;
            body.localScale = new Vector3(2f - tall, tall, 2f - tall) * size;
            if (pip == null) return;
            // Up at whoever it is, and very glad once he's coming along.
            float near = (leader.position - transform.position).magnitude;
            pip.LookAt = near < 14f ? leader.position + Vector3.up * 1.4f : null;
            pip.Pleased = Mathf.MoveTowards(pip.Pleased, Petted ? 1.35f : Following ? 0.85f : near < 5f ? 0.55f : 0f, dt * 1.5f);
        }
        LoosePip pip;
        float size = 1f, landedRest;
        Vector3 slope = Vector3.up, lean = Vector3.up;   // the ground's normal under him, and how much of it he's taken up

        void StartHop(Vector3 gap)
        {
            // Further behind means longer hops, so a sprinting scavenger never loses it for long.
            float length = Mathf.Clamp(Flat(gap) - cfg.pipFollowDistance * 0.6f, 0.3f, cfg.pipHopLength);
            gap.y = 0f;
            from = transform.position;
            to = from + gap.normalized * length;
            if (ground != null && ground.Walkable(from)) to = ground.Move(from, to);
            to.y = GroundY(to);
            hop = 0f;
        }

        Vector3 Behind()
        {
            Vector3 at = leader.position - leader.forward * cfg.pipFollowDistance;
            if (ground != null && !ground.Walkable(at)) at = leader.position;
            at.y = GroundY(at);
            return at;
        }

        float GroundY(Vector3 at)
        {
            Vector3 top = new(at.x, Mathf.Max(at.y, leader.position.y) + 1.5f, at.z);
            float best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(top, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(leader) && hit.point.y > best) (best, slope) = (hit.point.y, hit.normal);
            return float.IsNegativeInfinity(best) ? leader.position.y : best;
        }

        void Face(float share)
        {
            Vector3 look = leader.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), share);
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
