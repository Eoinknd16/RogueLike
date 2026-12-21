using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Flat-colour URP Lit materials for the stage 1 placeholder shapes. One shared material
    /// per colour, so identical shapes batch together.
    /// </summary>
    public sealed class MaterialFactory : IDisposable
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        readonly Shader shader;
        readonly float smoothness;
        readonly Dictionary<Color, Material> cache = new();

        public MaterialFactory(float surfaceSmoothness)
        {
            shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) Debug.LogError("URP Lit shader not found. Is URP the active render pipeline?");
            smoothness = surfaceSmoothness;
        }

        public Material Get(Color color)
        {
            if (cache.TryGetValue(color, out var mat)) return mat;
            mat = new Material(shader) { name = $"Flat {ColorUtility.ToHtmlStringRGB(color)}", enableInstancing = true };
            mat.SetColor(BaseColorId, color);
            mat.SetFloat(SmoothnessId, smoothness);
            cache[color] = mat;
            return mat;
        }

        readonly Dictionary<Color, Material> transparentCache = new();

        /// <summary>A see-through flat colour (URP Lit, alpha blended). Alpha comes from the colour.</summary>
        public Material GetTransparent(Color color)
        {
            if (transparentCache.TryGetValue(color, out var mat)) return mat;
            mat = new Material(shader) { name = $"Fx {ColorUtility.ToHtmlStringRGBA(color)}", enableInstancing = true };
            mat.SetColor(BaseColorId, color);
            mat.SetFloat(SmoothnessId, smoothness);
            mat.SetFloat("_Surface", 1f);  // Transparent
            mat.SetFloat("_Blend", 0f);    // Alpha
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            transparentCache[color] = mat;
            return mat;
        }

        /// <summary>Creates a primitive with a flat colour. Pass keepCollider=false for visual-only parts.</summary>
        public GameObject Primitive(PrimitiveType type, Color color, Transform parent, string name, bool keepCollider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = Get(color);
            // Immediate, so the collider is gone before any CharacterController moves this frame.
            if (!keepCollider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public void Dispose()
        {
            foreach (var mat in cache.Values) UnityEngine.Object.Destroy(mat);
            cache.Clear();
            foreach (var mat in transparentCache.Values) UnityEngine.Object.Destroy(mat);
            transparentCache.Clear();
        }
    }
}
