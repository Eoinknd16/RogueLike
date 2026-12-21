using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>One placeholder shape in a composite body (enemy, gun, mutation part).</summary>
    [Serializable]
    public struct PartDef
    {
        public string name;
        public PrimitiveType shape;
        [Tooltip("Local position, relative to the owner's root.")]
        public Vector3 offset;
        public Vector3 scale;
        public Color color;
        [Tooltip("Local rotation in degrees.")]
        public Vector3 rotation;
    }

    /// <summary>
    /// A real mesh drawn instead of placeholder parts. The mesh's submeshes pair with the materials
    /// by index. Bake source models with Roguelike > Bake Model For Instancing.
    /// </summary>
    [Serializable]
    public struct ModelDef
    {
        public Mesh mesh;
        [Tooltip("One per submesh. Must have GPU instancing enabled.")]
        public Material[] materials;
        [Tooltip("Uniform scale applied to the mesh.")]
        [Min(0)] public float scale;
        [Tooltip("Local position of the mesh origin, relative to the owner's feet.")]
        public Vector3 offset;
        [Tooltip("Extra rotation in degrees, applied before facing.")]
        public Vector3 rotation;

        public bool IsSet => mesh != null && materials != null && materials.Length > 0 && scale > 0f;
    }

    /// <summary>
    /// A model placed as a normal GameObject (player, gun, gun parts): drag an FBX or prefab in.
    /// Use ModelDef instead for things drawn in the hundreds, like enemies.
    /// </summary>
    [Serializable]
    public struct PrefabModel
    {
        public GameObject prefab;
        [Tooltip("Uniform scale applied to the model.")]
        [Min(0)] public float scale;
        [Tooltip("Local position of the model origin.")]
        public Vector3 offset;
        [Tooltip("Extra rotation in degrees.")]
        public Vector3 rotation;
        [Tooltip("Mirror left to right, e.g. to use one claw model on both sides.")]
        public bool mirror;

        public bool IsSet => prefab != null && scale > 0f;

        /// <summary>Instantiates the model under parent, visual only (colliders removed). Null if not set.</summary>
        public GameObject Spawn(Transform parent, string name)
        {
            if (!IsSet) return null;
            var go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = name;
            go.transform.localPosition = offset;
            go.transform.localRotation = Quaternion.Euler(rotation) * prefab.transform.localRotation;
            go.transform.localScale = Vector3.Scale(prefab.transform.localScale, new Vector3(mirror ? -scale : scale, scale, scale));
            // No controller is assigned to imported animators here, so they'd only cost time.
            foreach (var a in go.GetComponentsInChildren<Animator>()) a.enabled = a.runtimeAnimatorController != null;
            // Immediate, so no collider exists when a CharacterController moves this frame.
            foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            return go;
        }
    }

    /// <summary>A named attachment point on the gun body. Mutations snap parts onto these.</summary>
    [Serializable]
    public struct SocketDef
    {
        public string name;
        public Vector3 localPosition;
    }
}
