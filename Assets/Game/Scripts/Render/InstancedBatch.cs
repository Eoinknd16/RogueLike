using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Roguelike
{
    /// <summary>Built-in primitive meshes, fetched once.</summary>
    public static class MeshLibrary
    {
        static readonly Dictionary<PrimitiveType, Mesh> meshes = new();

        public static Mesh Get(PrimitiveType type)
        {
            if (meshes.TryGetValue(type, out var mesh) && mesh != null) return mesh;
            var go = GameObject.CreatePrimitive(type);
            mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            meshes[type] = mesh;
            return mesh;
        }
    }

    /// <summary>
    /// One mesh and material drawn many times with GPU instancing. Fill it each frame with Add,
    /// then Draw. No GameObjects per instance.
    /// </summary>
    public sealed class InstancedBatch
    {
        // Unity's per-call instancing limit.
        const int MaxPerCall = 1023;

        readonly Mesh mesh;
        readonly int submesh;
        readonly Matrix4x4[] matrices;
        RenderParams renderParams;
        int count;

        public InstancedBatch(Mesh mesh, Material material, int capacity, bool castShadows = true, int submesh = 0)
        {
            this.mesh = mesh;
            this.submesh = submesh;
            matrices = new Matrix4x4[Mathf.Max(1, capacity)];
            renderParams = new RenderParams(material)
            {
                shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f),
            };
        }

        public void Clear() => count = 0;

        public void Add(in Matrix4x4 m)
        {
            if (count < matrices.Length) matrices[count++] = m;
        }

        public void Draw()
        {
            for (int start = 0; start < count; start += MaxPerCall)
                Graphics.RenderMeshInstanced(renderParams, mesh, submesh, matrices, Mathf.Min(MaxPerCall, count - start), start);
        }
    }
}
