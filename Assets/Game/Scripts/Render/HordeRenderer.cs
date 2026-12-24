using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Draws every enemy from HordeSim's arrays with GPU instancing. A family with a real model gets
    /// one batch per submesh; otherwise one batch per placeholder part.
    /// Whole-body motion comes from transform tricks: hop stretch, hit squash, fuse pulse, and each family's
    /// cartoon animation (EnemyFamilyConfig.anim). A family with a baked rig is cut into pieces and RigDrawer
    /// moves its legs, eyes, mouths, claws and tentacles too.
    /// </summary>
    public sealed class HordeRenderer
    {
        const int Motes = 5;   // bubbles or spores round one creature
        readonly HordeSim horde;
        readonly HordeConfig cfg;
        readonly InstancedBatch[][] batches;  // [family][part or submesh]
        readonly List<PartDef>[] parts;
        readonly bool[] usesModel;
        readonly RigDrawer[] rigs;     // per family; null unless it has a rigged model
        readonly InstancedBatch poisonBatch;   // null when venom sacs aren't in the game
        readonly float poisonBubbleScale;
        readonly InstancedBatch allyBatch, allyHaze;     // spores drifting round charmed creatures; null without spore cap
        readonly float[] strideOf;             // per family: world metres per step at scale 1, or 0

        /// <param name="venom">Draws a bubble around poisoned enemies when set.</param>
        /// <param name="spores">Draws a haze around creatures turned to the player's side when set.</param>
        public HordeRenderer(HordeSim hordeSim, HordeConfig config, MaterialFactory mats, VenomSacsMutationConfig venom = null, SporeCapMutationConfig spores = null)
        {
            if (spores != null)
            {
                var ac = spores.allyColor;
                allyBatch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Get(new Color(ac.r, ac.g, ac.b)), hordeSim.Capacity * Motes, castShadows: false);
                allyHaze = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Puff(new Color(ac.r, ac.g, ac.b, 0.3f)), hordeSim.Capacity, castShadows: false);
            }
            strideOf = new float[hordeSim.FamilyCount];
            poisonBubbleScale = venom != null ? venom.bubbleScale : 0f;
            var pc = venom != null ? venom.poisonColor : Color.clear;
            if (venom != null)
                poisonBatch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Get(new Color(pc.r, pc.g, pc.b)), hordeSim.Capacity * Motes, castShadows: false);
            horde = hordeSim;
            cfg = config;
            int cap = horde.Capacity;
            animGen = new int[cap];
            for (int i = 0; i < cap; i++) animGen[i] = -1;
            prevPos = new Vector3[cap];
            speed = new float[cap]; gait = new float[cap]; prevYaw = new float[cap]; yawRate = new float[cap];
            wakeT = new float[cap]; landT = new float[cap]; seed = new float[cap];
            for (int i = 0; i < cap; i++) wakeT[i] = -1f;
            wasHopping = new bool[cap];
            horde.Woke += OnWoke;
            batches = new InstancedBatch[horde.FamilyCount][];
            parts = new List<PartDef>[horde.FamilyCount];
            usesModel = new bool[horde.FamilyCount];
            rigs = new RigDrawer[horde.FamilyCount];
            for (int f = 0; f < horde.FamilyCount; f++)
            {
                var fam = horde.FamilyConfig(f);
                parts[f] = fam.parts;
                if (fam.model.IsSet)
                {
                    usesModel[f] = true;
                    var model = fam.model;
                    if (fam.rig != null)
                    {
                        // Cut into moving pieces: legs, eyes, jaws. Replaces the one-piece mesh.
                        rigs[f] = new RigDrawer(fam.rig, fam.anim, fam.movement == EnemyMovement.Hop, mats, horde.Capacity);
                        strideOf[f] = rigs[f].Stride * model.scale;
                        batches[f] = new InstancedBatch[0];
                        continue;
                    }
                    int subs = Mathf.Min(model.mesh.subMeshCount, model.materials.Length);
                    if (model.mesh.subMeshCount != model.materials.Length)
                        Debug.LogWarning($"{fam.name}: model has {model.mesh.subMeshCount} submeshes but {model.materials.Length} materials. Drawing {subs}.");
                    batches[f] = new InstancedBatch[subs];
                    for (int s = 0; s < subs; s++)
                        batches[f][s] = new InstancedBatch(SmoothMeshes.Of(model.mesh), mats.Convert(model.materials[s]), horde.Capacity, true, s);
                }
                else
                {
                    batches[f] = new InstancedBatch[parts[f].Count];
                    for (int p = 0; p < parts[f].Count; p++)
                        batches[f][p] = new InstancedBatch(MeshLibrary.Get(parts[f][p].shape), mats.Get(parts[f][p].color), horde.Capacity);
                }
            }
        }

        /// <summary>What something else is having some of them do, on top of everything they do by themselves.</summary>
        public readonly Dictionary<int, PetPose> Posed = new();

        readonly Plane[] view = new Plane[6];
        Vector3 eye;
        bool culls;

        // Worth drawing: near enough to make out, and on screen, or close enough for its shadow to fall there.
        bool Seen(int id)
        {
            if (!culls) return true;
            Vector3 at = horde.Position[id];
            float r = horde.Radius(id), far = cfg.drawDistance * Mathf.Max(1f, horde.Scale[id]), sq = (at - eye).sqrMagnitude;
            if (sq > far * far) return false;
            if (sq < 28f * 28f) return true;
            at.y += r;
            for (int i = 0; i < view.Length; i++) if (view[i].GetDistanceToPoint(at) < -(r * 2f + cfg.shadowMargin)) return false;
            return true;
        }

        /// <param name="viewer">Creatures this camera can't see aren't drawn. Null: draws them all.</param>
        public void Render(float time, Camera viewer = null)
        {
            culls = viewer != null && cfg.drawDistance > 0f;
            if (culls)
            {
                GeometryUtility.CalculateFrustumPlanes(viewer, view);
                eye = viewer.transform.position;
            }
            foreach (var family in batches)
                foreach (var b in family) b.Clear();
            poisonBatch?.Clear();
            allyBatch?.Clear();
            allyHaze?.Clear();
            foreach (var r in rigs) r?.Clear();

            float dt = lastTime < 0f ? 0f : Mathf.Clamp(time - lastTime, 0f, 0.1f);
            lastTime = time;

            int[] live = horde.Live;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = live[k];
                if (horde.Driven[id]) continue;   // a warden draws herself
                if (!Seen(id))
                {
                    // So it doesn't look like it leapt when it's back in view.
                    prevPos[id] = horde.Position[id];
                    continue;
                }
                int f = horde.Family[id];
                var fam = horde.FamilyConfig(f);

                // Body scale: hit squash, hop stretch, fuse pulse.
                float flash = 1f + horde.HitFlash[id] * cfg.hitFlashScale;
                Vector3 s = new Vector3(flash, flash, flash) * horde.Scale[id];
                if (horde.HopTime[id] >= 0f)
                {
                    float h = Mathf.Sin(Mathf.PI * Mathf.Clamp01(horde.HopTime[id] / fam.hopDuration)) * cfg.hopStretch;
                    s.y *= 1f + h;
                    s.x *= 1f - h * 0.5f;
                    s.z *= 1f - h * 0.5f;
                }
                if (horde.FuseLeft[id] >= 0f)
                    s *= 1f + Mathf.Abs(Mathf.Sin(time * cfg.fusePulseSpeed * Mathf.PI)) * cfg.fusePulseScale;

                Vector3 pos = horde.Position[id];
                Animate(id, fam, dt, time, ref pos, ref s, out Quaternion pose);
                float rad = horde.Radius(id);
                PetPose extra = default;
                if (Posed.Count > 0 && Posed.TryGetValue(id, out extra))
                {
                    s = Vector3.Scale(s, new Vector3(1f + extra.wide, 1f + extra.tall, 1f + extra.wide));
                    var turn = Quaternion.Euler(extra.pitch, extra.twist, extra.roll);
                    pose *= turn;
                    pos.y += extra.lift * rad;
                    if (extra.over)
                    {
                        float mid = fam.model.mesh != null ? (fam.model.mesh.bounds.center.y * fam.model.scale + fam.model.offset.y) * horde.Scale[id] : rad;
                        pos += Vector3.up * mid - Quaternion.LookRotation(horde.Facing[id], Vector3.up) * turn * Vector3.up * mid;
                    }
                }
                Quaternion rot = Quaternion.LookRotation(horde.Facing[id], Vector3.up) * pose;

                // Stunned: a buzzing shiver on the spot.
                if (horde.StunLeft[id] > 0f)
                    pos += new Vector3(Mathf.Sin(time * 71f + id), 0f, Mathf.Cos(time * 63f + id * 1.3f)) * (cfg.stunJitter * rad);
                // Thrown: tumbling end over end about its middle.
                if (horde.Flying[id])
                {
                    Vector3 mid = pos + Vector3.up * rad;
                    rot *= Quaternion.Euler(time * cfg.thrownSpin + seed[id] * 57f, 0f, 0f);
                    pos = mid - rot * Vector3.up * rad;
                }
                // Burrowing: sunk into the sand with only its top showing, rocking as it tunnels.
                if (horde.Burrow[id] > 0f)
                {
                    float b = horde.Burrow[id];
                    pos.y -= b * fam.burrowDepth * horde.Scale[id];
                    rot *= Quaternion.Euler(0f, 0f, Mathf.Sin(time * 9f + seed[id] * 5f) * 6f * b);
                }
                if (allyBatch != null && horde.CharmLeft[id] > 0f)
                {
                    // Spores circling its head, and a faint haze.
                    Vector3 head = horde.Center(id) + Vector3.up * (rad * 0.9f);
                    allyHaze.Add(Matrix4x4.TRS(head, Quaternion.identity, new Vector3(rad * 2f, rad * 1.1f, rad * 2f)));
                    for (int m = 0; m < Motes; m++)
                    {
                        float turn = time * 2.2f + m * Mathf.PI * 2f / Motes + seed[id], bob = Mathf.Sin(time * 3f + m * 2f) * 0.18f;
                        allyBatch.Add(Matrix4x4.TRS(head + new Vector3(Mathf.Cos(turn), bob, Mathf.Sin(turn)) * (rad * 1.15f), Quaternion.identity, Vector3.one * (rad * 0.24f)));
                    }
                }

                if (poisonBatch != null && horde.PoisonLeft[id] > 0f)
                {
                    // Bubbles that swell out of its skin, float up and pop.
                    for (int m = 0; m < Motes; m++)
                    {
                        float u = Mathf.Repeat(time * 0.9f + m * 0.37f + seed[id], 1f), around = m * 2.4f + seed[id] + Mathf.Floor(time * 0.9f + m * 0.37f + seed[id]) * 1.9f;
                        float size = rad * 0.32f * poisonBubbleScale * Mathf.Sin(Mathf.Min(1f, u * 1.15f) * Mathf.PI);
                        poisonBatch.Add(Matrix4x4.TRS(horde.Center(id) + new Vector3(Mathf.Cos(around) * rad * 0.85f, rad * (u * 1.7f - 0.4f), Mathf.Sin(around) * rad * 0.85f), Quaternion.identity, Vector3.one * Mathf.Max(0.001f, size)));
                    }
                }

                if (usesModel[f])
                {
                    var model = fam.model;
                    // Squash and stretch happen around the feet, in the enemy's facing frame.
                    Matrix4x4 m = Matrix4x4.TRS(pos, rot, s)
                                * Matrix4x4.TRS(model.offset, Quaternion.Euler(model.rotation), Vector3.one * model.scale);
                    if (rigs[f] != null)
                    {
                        var limbs = PoseOf(id, fam, time);
                        limbs.asleep = Mathf.Max(limbs.asleep, extra.shut);
                        limbs.startle = Mathf.Max(limbs.startle, extra.startle);
                        limbs.windup = Mathf.Max(limbs.windup, extra.windup);
                        limbs.bite = Mathf.Max(limbs.bite, extra.bite);
                        rigs[f].Add(m, limbs);
                        continue;
                    }
                    var famBatches = batches[f];
                    for (int b = 0; b < famBatches.Length; b++) famBatches[b].Add(m);
                    continue;
                }

                var famParts = parts[f];
                for (int p = 0; p < famParts.Count; p++)
                {
                    PartDef part = famParts[p];
                    Vector3 offset = rot * Vector3.Scale(part.offset, s);
                    batches[f][p].Add(Matrix4x4.TRS(pos + offset, rot, Vector3.Scale(part.scale, s)));
                }
            }

            foreach (var family in batches)
                foreach (var b in family) b.Draw();
            poisonBatch?.Draw();
            allyBatch?.Draw();
            allyHaze?.Draw();
            foreach (var r in rigs) r?.Draw();
        }

        // ---- Cartoon body animation ----
        // Per-creature motion state, by horde slot. A new generation in a slot means a new creature.
        readonly int[] animGen;
        readonly Vector3[] prevPos;
        readonly float[] speed, gait, prevYaw, yawRate, wakeT, landT, seed;
        readonly bool[] wasHopping;
        float lastTime = -1f;

        void OnWoke(int id) => wakeT[id] = 0f;

        // 0..1 through an attack's wind-up.
        float Windup(int id, EnemyFamilyConfig fam) =>
            horde.AttackLeft[id] >= 0f && horde.WindupOf(id) is > 0f and var whole ? 1f - Mathf.Clamp01(horde.AttackLeft[id] / whole) : 0f;

        // 0..1..0 over the strike: the contact cooldown restarting marks the moment the attack lands.
        float Strike(int id, EnemyFamilyConfig fam)
        {
            float len = fam.anim.biteTime;
            if (horde.StruckAgo(id) < len) return Mathf.Sin(Mathf.PI * horde.StruckAgo(id) / len);
            if (fam.contactCooldown <= 0f || horde.ContactCooldown[id] <= 0f) return 0f;
            float since = fam.contactCooldown - horde.ContactCooldown[id];
            return since < len ? Mathf.Sin(Mathf.PI * since / len) : 0f;
        }

        // What the limbs of a rigged creature should be doing. Call after Animate for the same creature.
        RigPose PoseOf(int id, EnemyFamilyConfig fam, float time)
        {
            var a = fam.anim;
            float crouch = 0f;
            if (fam.movement == EnemyMovement.Hop && horde.HopTime[id] < 0f && horde.Awake[id])
                crouch = 1f - Mathf.Clamp01(horde.RestTime[id] / a.hopCrouchTime);
            float bite = Strike(id, fam);
            return new RigPose
            {
                time = time,
                seed = seed[id],
                gait = gait[id],
                run = Mathf.Clamp01(speed[id] / Mathf.Max(0.5f, fam.moveSpeed)),
                hop = horde.HopTime[id] >= 0f ? Mathf.Clamp01(horde.HopTime[id] / fam.hopDuration) : -1f,
                crouch = crouch,
                land = landT[id] < a.landTime ? 1f - landT[id] / a.landTime : 0f,
                windup = Windup(id, fam),
                bite = bite,
                hit = horde.HitFlash[id],
                startle = wakeT[id] >= 0f ? Mathf.Clamp01(1f - wakeT[id] / (a.wakeTime * 3f)) : 0f,
                awake = horde.Awake[id],
                fuse = horde.FuseLeft[id] >= 0f,
            };
        }

        /// <summary>
        /// Adds the family's cartoon motion on top of the sim's position: walk cycle, breathing, looking
        /// around, floating sway and pulse, hop crouch and splat, a startled jump on waking, hit recoil,
        /// fuse panic and an elder's rear-up. Works on the feet position, the body scale and an extra
        /// rotation in the creature's facing frame (pitch forward, yaw, roll).
        /// </summary>
        void Animate(int id, EnemyFamilyConfig fam, float dt, float time, ref Vector3 pos, ref Vector3 s, out Quaternion pose)
        {
            var a = fam.anim;
            float r = fam.radius * horde.Scale[id];
            Vector3 facing = horde.Facing[id];
            float yaw = Mathf.Atan2(facing.x, facing.z);

            if (animGen[id] != horde.Generation[id])
            {
                animGen[id] = horde.Generation[id];
                prevPos[id] = horde.Position[id];
                speed[id] = 0f;
                gait[id] = 0f;
                prevYaw[id] = yaw;
                yawRate[id] = 0f;
                landT[id] = 99f;
                wasHopping[id] = false;
                seed[id] = Mathf.Repeat(id * 0.6180339f + animGen[id] * 0.3819660f, 1f) * Mathf.PI * 2f;
                if (wakeT[id] > 0f) wakeT[id] = -1f;   // a wake from the slot's last owner
            }

            if (dt > 0f)
            {
                Vector3 v = horde.Position[id] - prevPos[id];
                v.y = 0f;
                float sp = v.magnitude / dt;
                if (sp > 30f) sp = 0f;   // teleported (pulled by the tongue, thrown, respawned)
                speed[id] = Mathf.Lerp(speed[id], sp, 1f - Mathf.Exp(-10f * dt));
                float turn = Mathf.DeltaAngle(prevYaw[id] * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg) * Mathf.Deg2Rad / dt;
                yawRate[id] = Mathf.Lerp(yawRate[id], Mathf.Clamp(turn, -12f, 12f), 1f - Mathf.Exp(-8f * dt));
            }
            prevPos[id] = horde.Position[id];
            prevYaw[id] = yaw;

            float pitch = 0f, twist = 0f, roll = 0f, lift = 0f;
            float sy = 1f, sxz = 1f;
            float run = Mathf.Clamp01(speed[id] / Mathf.Max(0.5f, fam.moveSpeed * fam.chargeSpeedMultiplier));
            float rest = 1f - run;

            switch (fam.movement)
            {
                case EnemyMovement.Walk:
                {
                    // Half a turn per step. With legs, a step covers exactly one stride, so feet stay planted.
                    float stride = strideOf[horde.Family[id]] * horde.Scale[id];
                    gait[id] += speed[id] * (stride > 1e-3f ? 1f / stride : a.stepsPerMetre) * Mathf.PI * dt;
                    float step = Mathf.Sin(gait[id]);
                    float foot = Mathf.Abs(step);   // 0 as a foot lands, 1 mid-step
                    lift += foot * a.stepBounce * r * run;
                    roll += step * a.waddle * run;
                    twist += step * a.stepTwist * run;
                    pitch += a.lean * run;
                    float land = (1f - foot) * a.stepSquash * run;
                    sy *= 1f - land;
                    sxz *= 1f + land * 0.5f;
                    break;
                }
                case EnemyMovement.Float:
                {
                    roll += Mathf.Sin(time * a.floatSwayRate * Mathf.PI * 2f + seed[id]) * a.floatSway;
                    pitch += Mathf.Cos(time * a.floatSwayRate * 1.3f * Mathf.PI * 2f + seed[id]) * a.floatSway * 0.6f + a.lean * run;
                    float p = Mathf.Sin(time * a.pulseRate * Mathf.PI * 2f + seed[id]);
                    sy *= 1f + p * a.pulse;
                    sxz *= 1f - p * a.pulse * 0.6f;
                    break;
                }
                case EnemyMovement.Hop:
                {
                    bool hopping = horde.HopTime[id] >= 0f;
                    if (wasHopping[id] && !hopping) landT[id] = 0f;
                    wasHopping[id] = hopping;
                    if (hopping)
                    {
                        float u = Mathf.Clamp01(horde.HopTime[id] / fam.hopDuration);
                        pitch += Mathf.Lerp(-a.hopPitch, a.hopPitch, u);
                        rest = 0f;
                    }
                    else
                    {
                        float left = horde.RestTime[id];
                        if (left < a.hopCrouchTime && horde.Awake[id])
                        {
                            float c = 1f - Mathf.Clamp01(left / a.hopCrouchTime);
                            sy *= 1f - a.hopCrouch * c;
                            sxz *= 1f + a.hopCrouch * 0.5f * c;
                            pitch -= a.hopPitch * 0.3f * c;
                        }
                    }
                    landT[id] += dt;
                    if (landT[id] < a.landTime)
                    {
                        float c = 1f - landT[id] / a.landTime;
                        sy *= 1f - a.landSquash * c;
                        sxz *= 1f + a.landSquash * 0.6f * c;
                    }
                    break;
                }
            }

            // Standing about: breathing and glancing around, more while calm.
            if (a.breath > 0f)
            {
                float b = Mathf.Sin(time * a.breathRate * Mathf.PI * 2f + seed[id]) * a.breath * (0.4f + 0.6f * rest);
                sy *= 1f + b;
                sxz *= 1f - b * 0.4f;
            }
            if (a.lookAround > 0f)
            {
                float calm = horde.Awake[id] ? 0.35f : 1f;
                float look = Mathf.Sin(time * a.lookRate * Mathf.PI * 2f + seed[id] * 1.7f)
                           + 0.5f * Mathf.Sin(time * a.lookRate * 2.3f * Mathf.PI * 2f + seed[id]);
                twist += look * a.lookAround * rest * calm * 0.67f;
            }

            // Lean into turns.
            roll += Mathf.Clamp(-yawRate[id] * a.turnLean, -18f, 18f) * (0.3f + 0.7f * run);

            // Startled: a jump with a stretch when it first spots the player.
            if (wakeT[id] >= 0f)
            {
                wakeT[id] += dt;
                if (wakeT[id] < a.wakeTime)
                {
                    float u = Mathf.Sin(Mathf.PI * wakeT[id] / a.wakeTime);
                    lift += u * a.wakeJump * r;
                    sy *= 1f + u * 0.25f;
                    sxz *= 1f - u * 0.12f;
                    pitch -= u * 10f;
                }
                else wakeT[id] = -1f;
            }

            pitch -= horde.HitFlash[id] * a.hitTilt;
            if (horde.FuseLeft[id] >= 0f)
            {
                roll += Mathf.Sin(time * 47f + seed[id]) * a.fuseShake;
                twist += Mathf.Sin(time * 31f + seed[id]) * a.fuseShake * 0.6f;
            }
            if (horde.Elder[id] >= 0 && horde.SlamWindup[id] >= 0f && horde.Territory != null)
            {
                float windup = Mathf.Max(0.01f, horde.Territory.elders[horde.Elder[id]].slamWindup);
                float c = 1f - Mathf.Clamp01(horde.SlamWindup[id] / windup);
                pitch -= a.slamRear * c;
                sy *= 1f + 0.15f * c;
            }

            // Attacks: coil down and rear back through the wind-up, then lunge and dive on the strike.
            float w = Windup(id, fam), w2 = w * w * (3f - 2f * w);
            float strike = Strike(id, fam);
            pitch += -a.attackRear * w2 + a.attackPitch * strike;
            sy *= 1f - a.attackSquash * w2 + 0.1f * strike;
            sxz *= 1f + a.attackSquash * 0.5f * w2;
            pos += facing * (a.attackLunge * r * strike - a.attackLunge * 0.3f * r * w2);

            pos.y += lift;
            s.y *= sy;
            s.x *= sxz;
            s.z *= sxz;
            pose = Quaternion.Euler(pitch, twist, roll);
        }
    }
}
