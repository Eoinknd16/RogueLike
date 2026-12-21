using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Draws every enemy from HordeSim's arrays with GPU instancing. A family with a real model gets
    /// one batch per submesh; otherwise one batch per placeholder part.
    /// Motion is faked with transform tricks (hop stretch, hit squash, fuse pulse), not skeletons.
    /// </summary>
    public sealed class HordeRenderer
    {
        readonly HordeSim horde;
        readonly HordeConfig cfg;
        readonly InstancedBatch[][] batches;  // [family][part or submesh]
        readonly List<PartDef>[] parts;
        readonly bool[] usesModel;
        readonly InstancedBatch poisonBatch;   // null when venom sacs aren't in the game
        readonly float poisonBubbleScale;

        /// <param name="venom">Draws a bubble around poisoned enemies when set.</param>
        public HordeRenderer(HordeSim hordeSim, HordeConfig config, MaterialFactory mats, VenomSacsMutationConfig venom = null)
        {
            poisonBubbleScale = venom != null ? venom.bubbleScale : 0f;
            var pc = venom != null ? venom.poisonColor : Color.clear;
            if (venom != null)
                poisonBatch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere),
                    mats.GetTransparent(new Color(pc.r, pc.g, pc.b, config.effectOpacity)), hordeSim.Capacity, castShadows: false);
            horde = hordeSim;
            cfg = config;
            batches = new InstancedBatch[horde.FamilyCount][];
            parts = new List<PartDef>[horde.FamilyCount];
            usesModel = new bool[horde.FamilyCount];
            for (int f = 0; f < horde.FamilyCount; f++)
            {
                var fam = horde.FamilyConfig(f);
                parts[f] = fam.parts;
                if (fam.model.IsSet)
                {
                    usesModel[f] = true;
                    var model = fam.model;
                    int subs = Mathf.Min(model.mesh.subMeshCount, model.materials.Length);
                    if (model.mesh.subMeshCount != model.materials.Length)
                        Debug.LogWarning($"{fam.name}: model has {model.mesh.subMeshCount} submeshes but {model.materials.Length} materials. Drawing {subs}.");
                    batches[f] = new InstancedBatch[subs];
                    for (int s = 0; s < subs; s++)
                        batches[f][s] = new InstancedBatch(model.mesh, mats.Convert(model.materials[s]), horde.Capacity, true, s);
                }
                else
                {
                    batches[f] = new InstancedBatch[parts[f].Count];
                    for (int p = 0; p < parts[f].Count; p++)
                        batches[f][p] = new InstancedBatch(MeshLibrary.Get(parts[f][p].shape), mats.Get(parts[f][p].color), horde.Capacity);
                }
            }
        }

        public void Render(float time)
        {
            foreach (var family in batches)
                foreach (var b in family) b.Clear();
            poisonBatch?.Clear();

            int[] live = horde.Live;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = live[k];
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

                Quaternion rot = Quaternion.LookRotation(horde.Facing[id], Vector3.up);
                Vector3 pos = horde.Position[id];

                if (poisonBatch != null && horde.PoisonLeft[id] > 0f)
                {
                    float d = horde.Radius(id) * 2f * poisonBubbleScale;
                    poisonBatch.Add(Matrix4x4.TRS(horde.Center(id), Quaternion.identity, new Vector3(d, d, d)));
                }

                if (usesModel[f])
                {
                    var model = fam.model;
                    // Squash and stretch happen around the feet, in the enemy's facing frame.
                    Matrix4x4 m = Matrix4x4.TRS(pos, rot, s)
                                * Matrix4x4.TRS(model.offset, Quaternion.Euler(model.rotation), Vector3.one * model.scale);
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
        }
    }
}
