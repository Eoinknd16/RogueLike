using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Roguelike
{
    /// <summary>
    /// Takes the player's own body out of the way when a wall pushes the camera right up against it, all at once and
    /// shadow aside, so there's never half a see-through hood across the screen. The gun stays: it's what's being aimed.
    /// </summary>
    [DefaultExecutionOrder(200)]   // after the camera's settled for the frame
    public sealed class BodyHider : MonoBehaviour
    {
        static readonly int NearFadeId = Shader.PropertyToID("_NearFade");

        CameraConfig cfg;
        PlayerConfig size;
        Transform eye;
        MaterialPropertyBlock solid, close;
        Transform gun;
        readonly Dictionary<Renderer, ShadowCastingMode> had = new();
        float lookAgain;

        public bool Hidden { get; private set; }

        /// <param name="body">The model, with whatever's sewn onto it.</param>
        public static void On(GameObject body, Transform gun, CameraConfig config, PlayerConfig player, Transform camera)
        {
            if (body == null || config.hideBodyWithin <= 0f) return;
            var h = body.AddComponent<BodyHider>();
            (h.cfg, h.size, h.eye, h.gun) = (config, player, camera, gun);
            h.solid = new MaterialPropertyBlock();
            h.solid.SetFloat(NearFadeId, 0f);   // it goes as a whole, never bit by bit
            h.close = new MaterialPropertyBlock();
            h.close.SetFloat(NearFadeId, config.gunNearFade);
            h.Set(false);
        }

        void LateUpdate()
        {
            if (eye == null) return;
            // How far the camera is from the line up the middle of them.
            Vector3 feet = transform.parent != null ? transform.parent.position : transform.position;
            float up = Mathf.Clamp(eye.position.y - feet.y, 0f, size.capsuleHeight);
            float far = Vector3.Distance(eye.position, feet + Vector3.up * up);
            bool hide = !GameMenu.InMenuScene && far < (Hidden ? cfg.showBodyBeyond : cfg.hideBodyWithin);
            // Parts come and go at the table, so what there is to hide is looked up again now and then.
            if (hide != Hidden || (lookAgain -= Time.unscaledDeltaTime) <= 0f) Set(hide);
        }

        void Set(bool hide)
        {
            Hidden = hide;
            lookAgain = 0.5f;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.SetPropertyBlock(solid);
                if (!had.TryGetValue(r, out var usual)) had[r] = usual = r.shadowCastingMode;
                if (usual != ShadowCastingMode.Off) r.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : usual;
                r.forceRenderingOff = hide && usual == ShadowCastingMode.Off;
            }
            if (gun != null) foreach (var r in gun.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(close);
        }
    }
}
