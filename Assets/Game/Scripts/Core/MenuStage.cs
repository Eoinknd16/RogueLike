using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Roguelike
{
    /// <summary>
    /// The scene behind the main menu, built from MenuStageConfig at the player's spawn. While shown it
    /// turns the scavenger to face the camera, plays the creatures' idle loops on unscaled time (the run is
    /// frozen under the menu) and drifts the camera. Hidden as soon as a run starts.
    /// </summary>
    public class MenuStage : MonoBehaviour
    {
        MenuStageConfig cfg;
        Quaternion frame;
        Vector3 origin;
        Transform player;
        Animator playerAnimator;
        AnimatorUpdateMode playerUpdateMode;
        Quaternion playerRotation;
        readonly List<PlayableGraph> graphs = new();
        float clock;

        public bool Shown { get; private set; }
        /// <summary>Whether a menu stage is up, for whoever lights the world.</summary>
        public static bool AnyShown { get; private set; }

        public static MenuStage Build(MenuStageConfig cfg, MaterialFactory materials, Transform parent, Vector3 origin, float yaw)
        {
            var go = new GameObject("Menu Stage");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(origin, Quaternion.Euler(0f, yaw, 0f));
            var stage = go.AddComponent<MenuStage>();
            stage.cfg = cfg;
            stage.origin = origin;
            stage.frame = go.transform.rotation;

            foreach (var p in cfg.props)
            {
                if (p.prefab == null || p.scale <= 0f) continue;
                var model = new PrefabModel { prefab = p.prefab, scale = p.scale };
                var inst = model.Spawn(go.transform, string.IsNullOrEmpty(p.name) ? p.prefab.name : p.name);
                Vector3 world = origin + stage.frame * p.position;
                if (p.snapToGround) world.y = GroundY(world) + p.position.y;
                inst.transform.position = world;
                inst.transform.rotation = stage.frame * Quaternion.Euler(p.rotation) * p.prefab.transform.localRotation;
                materials.Convert(inst, scenery: p.look == MenuStageConfig.Look.Scenery, nearFade: false);
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

                if (p.clip != null)
                {
                    var animator = inst.GetComponentInChildren<Animator>();
                    if (animator == null) animator = inst.AddComponent<Animator>();
                    animator.enabled = true;
                    animator.applyRootMotion = false;
                    var playable = AnimationPlayableUtilities.PlayClip(animator, p.clip, out var graph);
                    graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
                    playable.SetSpeed(p.clipSpeed > 0f ? p.clipSpeed : 1f);
                    playable.SetTime(p.clipOffset);
                    stage.graphs.Add(graph);
                }
            }
            go.SetActive(false);
            return stage;
        }

        // The highest ground under a point, ignoring characters (the player's capsule).
        static float GroundY(Vector3 p)
        {
            float best = p.y;
            float bestDist = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider is CharacterController) continue;
                if (hit.distance < bestDist) { bestDist = hit.distance; best = hit.point.y; }
            }
            return best;
        }

        /// <summary>Shows or hides the stage. Showing turns the scavenger to face the camera; hiding puts them back.</summary>
        public void Show(bool on, Transform playerTransform)
        {
            if (on == Shown) return;
            Shown = on;
            AnyShown = on;
            gameObject.SetActive(on);
            if (on)
            {
                player = playerTransform;
                if (player == null) return;
                playerRotation = player.rotation;
                player.rotation = frame * Quaternion.Euler(0f, cfg.heroYaw, 0f);
                // The run is frozen under the menu, so the scavenger idles on real time.
                playerAnimator = player.GetComponentInChildren<Animator>();
                if (playerAnimator != null)
                {
                    playerUpdateMode = playerAnimator.updateMode;
                    playerAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
                }
                foreach (var g in graphs) if (g.IsValid()) g.Play();
            }
            else
            {
                if (player != null) player.rotation = playerRotation;
                if (playerAnimator != null) playerAnimator.updateMode = playerUpdateMode;
                foreach (var g in graphs) if (g.IsValid()) g.Stop();
            }
        }

        /// <summary>Turns the character to show their front (choosing one) or back to the usual pose.</summary>
        public void Pose(bool picking)
        {
            if (Shown && player != null) player.rotation = frame * Quaternion.Euler(0f, picking ? cfg.heroPickYaw : cfg.heroYaw, 0f);
        }

        /// <summary>Places the camera for this frame: the configured shot plus a slow sway.</summary>
        public void PlaceCamera(Camera cam)
        {
            clock += Time.unscaledDeltaTime;
            float w = clock * cfg.driftSpeed * Mathf.PI * 2f;
            var sway = new Vector3(Mathf.Sin(w) * cfg.drift.x, Mathf.Sin(w * 0.73f + 1.3f) * cfg.drift.y, Mathf.Sin(w * 0.51f + 2.1f) * cfg.drift.z);
            Vector3 pos = origin + frame * (cfg.cameraPosition + sway);
            Vector3 look = origin + frame * cfg.lookAt;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
            cam.fieldOfView = cfg.fieldOfView;
        }

        void OnDestroy()
        {
            AnyShown = false;
            foreach (var g in graphs) if (g.IsValid()) g.Destroy();
            graphs.Clear();
        }
    }
}
