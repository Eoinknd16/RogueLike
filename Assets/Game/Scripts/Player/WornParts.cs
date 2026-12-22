using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The creature parts sewn onto a hero, for all to see: each made from its creature, set in raw flesh and
    /// stapled down. Used on the player and on the patient at the table. Looks only.
    /// </summary>
    public sealed class WornParts : MonoBehaviour
    {
        sealed class Piece
        {
            public GraftConfig graft;
            public Transform t;
            public Vector3 scale;
            public Quaternion turn;
            public PartMotion motion;
            public Vector3 rest, way;   // on its bone: where it sits, and the way it stands out
            public Jiggle jiggle;
            public float phase, pop = 1f, popVel;
        }

        readonly List<Piece> pieces = new();
        readonly List<(GraftConfig graft, GameObject go)> made = new();
        readonly Dictionary<string, Transform> bones = new();
        PrefabModel hero;
        MaterialFactory mats;
        Color meat, metal;
        bool stapled;
        PipBodyConfig flesh;

        /// <param name="model">The hero model in the world.</param>
        /// <param name="source">What it was made from, for the fitting.</param>
        /// <param name="staples">False where something else puts the staples in (the table).</param>
        public static WornParts On(GameObject model, in PrefabModel source, MaterialFactory materials, GoreConfig gore, PipBodyConfig body, bool staples = true)
        {
            if (model == null || !source.IsSet) return null;
            var worn = model.AddComponent<WornParts>();
            worn.hero = source;
            worn.mats = materials;
            worn.meat = gore != null ? gore.meat : new Color(0.75f, 0.16f, 0.2f);
            worn.metal = new Color(0.7f, 0.72f, 0.78f);
            worn.flesh = body;
            worn.stapled = staples;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) worn.bones.TryAdd(t.name, t);
            return worn;
        }

        /// <summary>Wears exactly these.</summary>
        public void Show(IEnumerable<(GraftConfig graft, int rank)> grafts)
        {
            foreach (var (_, go) in made) Drop(go);
            made.Clear();
            pieces.Clear();
            foreach (var (graft, rank) in grafts) Put(graft, rank);
        }

        public void Take(GraftConfig graft)
        {
            for (int i = made.Count - 1; i >= 0; i--)
                if (made[i].graft == graft) { Drop(made[i].go); made.RemoveAt(i); }
            pieces.RemoveAll(p => p.graft == graft);
        }

        // Out of sight at once: destroying waits for the end of the frame.
        static void Drop(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            Destroy(go);
        }

        /// <summary>Adds one. False when it has nothing to show.</summary>
        public bool Put(GraftConfig graft, int rank)
        {
            if (graft == null || graft.mutation != null) return false;
            Take(graft);
            bool any = false;
            foreach (var at in HeroFit.Of(hero, graft))
            {
                if (!bones.TryGetValue(at.bone, out var bone)) continue;
                var p = graft.worn[at.piece];
                float grown = 1f + p.growthPerRank * (rank - 1);
                var holder = Hang(graft, bone, at.at, at.turn, at.scale * grown);
                var plain = new PrefabModel { prefab = p.model.prefab, scale = 1f };
                mats.Convert(plain.Spawn(holder, p.model.prefab.name));
                pieces.Add(new Piece { graft = graft, t = holder, scale = holder.localScale, turn = holder.localRotation, motion = p.motion,
                    rest = holder.localPosition, way = p.press.sqrMagnitude > 0f ? at.rimTurn * Vector3.up : at.rimTurn * Vector3.down });
                any = true;
                if (p.raw <= 0f) continue;
                var rim = Hang(graft, bone, at.rimAt, at.rimTurn, at.rimScale * grown).gameObject;
                rim.AddComponent<MeshFilter>().sharedMesh = stapled ? StapledRim : RawRim;
                var wet = GoreRenderer.Wet(mats, meat, 0.7f);
                rim.AddComponent<MeshRenderer>().sharedMaterials = stapled ? new[] { wet, mats.Get(metal) } : new[] { wet };
            }
            return any;
        }

        Transform Hang(GraftConfig graft, Transform bone, Vector3 at, Quaternion turn, Vector3 scale)
        {
            var t = new GameObject("Worn " + graft.id).transform;
            t.SetParent(bone, false);
            t.SetLocalPositionAndRotation(at, turn);
            t.localScale = scale;
            made.Add((graft, t.gameObject));
            return t;
        }

        /// <summary>Where a graft goes in, on this hero as they stand now: the middle of its main pieces, the way out of the body, and how wide its edge is.</summary>
        public bool Site(GraftConfig graft, out Vector3 at, out Vector3 faces, out float wide)
        {
            at = faces = Vector3.zero;
            wide = 0f;
            int n = 0;
            foreach (var p in HeroFit.Of(hero, graft))
            {
                if (!p.main || !bones.TryGetValue(p.bone, out var bone)) continue;
                if (n == 0) faces = transform.parent != null ? transform.parent.rotation * p.faces : p.faces;
                at += bone.TransformPoint(p.at);
                wide = Mathf.Max(wide, graft.worn[p.piece].raw);
                n++;
            }
            if (n > 0) at /= n;
            return n > 0;
        }

        /// <summary>The raw edge staple number i goes through: its middle, the way out of the body and its width. They take turns between the pieces that have one.</summary>
        public bool Rim(GraftConfig graft, int i, out Vector3 at, out Vector3 faces, out float wide)
        {
            at = faces = Vector3.zero;
            wide = 0f;
            var placed = HeroFit.Of(hero, graft).FindAll(p => graft.worn[p.piece].raw > 0f && bones.ContainsKey(p.bone));
            if (placed.Count == 0) return false;
            var pick = placed[i % placed.Count];
            var bone = bones[pick.bone];
            at = bone.TransformPoint(pick.rimAt);
            faces = bone.rotation * pick.rimTurn * Vector3.up;
            wide = graft.worn[pick.piece].raw;
            return true;
        }

        /// <summary>It just did its thing: its pieces jump.</summary>
        public void Kick(BodyTrait trait)
        {
            foreach (var p in pieces) if (p.graft.trait == trait) p.popVel += p.motion.actionKick * 12f;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(GameMenu.Frozen ? Time.unscaledDeltaTime : Time.deltaTime, 0.05f);
            foreach (var p in pieces)
            {
                if (p.t == null) continue;
                p.phase += dt;
                var bone = p.t.parent;
                p.popVel += ((1f - p.pop) * 220f - p.popVel * 14f) * dt;
                p.pop += p.popVel * dt;
                var m = p.motion;
                float beat = p.phase * m.beatRate;
                // Two quick beats and a rest.
                float swell = m.beat <= 0f ? 0f : Mathf.Max(0f, Mathf.Sin(beat * Mathf.PI * 2f)) + 0.6f * Mathf.Max(0f, Mathf.Sin((beat - 0.22f) * Mathf.PI * 2f));
                p.t.localScale = p.scale * Mathf.Max(0.05f, p.pop * (1f + m.beat * swell));
                p.t.SetLocalPositionAndRotation(p.rest, p.turn);
                if (m.loose <= 0f) continue;
                // It hinges where it's sewn on, and hangs from there as the hero moves.
                p.t.rotation = p.jiggle.Swing(p.t.position, bone.TransformDirection(p.way).normalized, m.loose, 1f, flesh, dt) * p.t.rotation;
            }
        }

        // ---------- the raw edge ----------

        static Mesh stapledRim, rawRim;
        static Mesh RawRim => rawRim != null ? rawRim : rawRim = BuildRim(0);
        static Mesh StapledRim => stapledRim != null ? stapledRim : stapledRim = BuildRim(6);

        // A flat ragged swelling a metre across with staples driven in round its edge, lying in XZ.
        static Mesh BuildRim(int staples)
        {
            var lump = GoreRenderer.Lump;
            var flesh = new Mesh();
            flesh.CombineMeshes(new[] { new CombineInstance { mesh = lump, transform = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(1.05f, 0.2f, 1.05f)) } });
            var rim = new Mesh { name = "Sewn Edge" };
            if (staples == 0) { rim.CombineMeshes(new[] { new CombineInstance { mesh = flesh, transform = Matrix4x4.identity } }); return rim; }
            var pins = new CombineInstance[staples];
            for (int i = 0; i < staples; i++)
            {
                float a = (i + 0.3f) * Mathf.PI * 2f / staples;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                pins[i] = new CombineInstance { mesh = GoreRenderer.StapleShape, transform = Matrix4x4.TRS(way * 0.44f + Vector3.up * 0.045f, Quaternion.LookRotation(way) * Quaternion.Euler(14f, 0f, 0f), Vector3.one * 0.27f) };
            }
            var metal = new Mesh();
            metal.CombineMeshes(pins);
            rim.CombineMeshes(new[] { new CombineInstance { mesh = flesh, transform = Matrix4x4.identity }, new CombineInstance { mesh = metal, transform = Matrix4x4.identity } }, mergeSubMeshes: false);
            return rim;
        }
    }
}
