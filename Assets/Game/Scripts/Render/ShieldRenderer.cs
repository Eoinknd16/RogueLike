using UnityEngine;

namespace Roguelike
{
    /// <summary>The snail shield: little shells circling the player. Fewer of them as it wears down, and they jump outwards on a hit.</summary>
    public sealed class ShieldRenderer
    {
        readonly SnailShellMutationConfig config;
        readonly InstancedBatch[] batches;   // one per submesh
        readonly float[] shown;

        public ShieldRenderer(SnailShellMutationConfig shell, MaterialFactory mats)
        {
            config = shell;
            shown = new float[Mathf.Max(1, shell.plates)];
            batches = new InstancedBatch[shell.plate.IsSet ? shell.plate.mesh.subMeshCount : 0];
            for (int i = 0; i < batches.Length; i++) batches[i] = new InstancedBatch(shell.plate.mesh, mats.Convert(shell.plate.materials[i]), shown.Length, submesh: i);
        }

        public void Render(Vector3 feet, SnailShellSim shell, bool alive, float time, float dt)
        {
            foreach (var b in batches) b.Clear();
            int want = alive && shell.Shield > 0f ? Mathf.CeilToInt(shell.Shield01 * shown.Length) : 0;
            float ring = config.ringSize * 0.5f * (1f + 0.25f * shell.Flash01);
            for (int i = 0; i < shown.Length; i++)
            {
                shown[i] = Mathf.MoveTowards(shown[i], i < want ? 1f : 0f, dt * 5f);
                if (shown[i] <= 0.01f) continue;
                var turn = Turn(i, time);
                Vector3 at = feet + turn * new Vector3(0f, 0f, ring) + Vector3.up * (config.plateHeight + 0.05f * Mathf.Sin(time * 2.3f + i * 1.7f));
                float size = config.plate.scale * shown[i];
                // Facing out, leaning back a little at the top.
                var facing = turn * Quaternion.Euler(-12f - 18f * shell.Flash01, 0f, 0f) * Quaternion.Euler(0f, -90f, 0f);
                var m = Matrix4x4.TRS(at, facing, new Vector3(size * config.plateThick, size, size));
                foreach (var b in batches) b.Add(m);
            }
            foreach (var b in batches) b.Draw();
        }

        Quaternion Turn(int i, float time) => Quaternion.Euler(0f, time * config.plateSpin + i * 360f / shown.Length, 0f);

        /// <summary>Where plate i is, for bits to fly off when the shield breaks.</summary>
        public Vector3 PlateAt(int i, Vector3 feet, float time) => feet + Turn(i, time) * new Vector3(0f, 0f, config.ringSize * 0.5f) + Vector3.up * config.plateHeight;

        public int Plates => shown.Length;
    }
}
