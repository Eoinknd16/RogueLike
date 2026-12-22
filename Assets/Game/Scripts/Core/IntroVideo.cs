using System;
using UnityEngine;
using UnityEngine.Video;

namespace Roguelike
{
    /// <summary>
    /// Plays the intro cutscene into a texture the menu draws full screen. Its own camera only clears to
    /// black, since the world camera is off meanwhile.
    /// Runs on its own clock, so it plays while the game is frozen under the menu.
    /// </summary>
    public class IntroVideo : MonoBehaviour
    {
        VideoPlayer player;
        Camera cam;
        Action done;
        RenderTexture target;

        /// <summary>The current video frame, drawn full screen by the menu. Null when not playing.</summary>
        public Texture Frame => Playing ? target : null;

        public bool Playing { get; private set; }
        /// <summary>True once the first frame is up, so the skip prompt doesn't show over black.</summary>
        public bool Started => Playing && player != null && player.isPlaying && player.frame > 0;

        public static IntroVideo Create(Transform parent)
        {
            var go = new GameObject("Intro Video");
            go.transform.SetParent(parent, false);
            var intro = go.AddComponent<IntroVideo>();
            intro.cam = go.AddComponent<Camera>();
            intro.cam.clearFlags = CameraClearFlags.SolidColor;
            intro.cam.backgroundColor = Color.black;
            intro.cam.cullingMask = 0;
            intro.cam.depth = 100;
            intro.cam.enabled = false;
            intro.player = go.AddComponent<VideoPlayer>();
            intro.player.playOnAwake = false;
            intro.player.isLooping = false;
            intro.player.renderMode = VideoRenderMode.RenderTexture;
            intro.player.audioOutputMode = VideoAudioOutputMode.Direct;
            intro.player.timeUpdateMode = VideoTimeUpdateMode.DSPTime;
            intro.player.skipOnDrop = true;
            intro.player.loopPointReached += _ => intro.Finish();
            intro.player.errorReceived += (_, message) => { Debug.LogWarning("Intro video: " + message); intro.Finish(); };
            intro.player.prepareCompleted += p => p.Play();
            return intro;
        }

        public void Play(VideoClip clip, Action onDone)
        {
            done = onDone;
            Playing = true;
            cam.enabled = true;
            if (target == null || target.width != (int)clip.width || target.height != (int)clip.height)
            {
                if (target != null) target.Release();
                target = new RenderTexture((int)clip.width, (int)clip.height, 0) { name = "Intro Video" };
            }
            player.targetTexture = target;
            player.clip = clip;
            player.Prepare();
        }

        /// <summary>Stops early. Calls the done callback once, like reaching the end.</summary>
        public void Skip() => Finish();

        void Finish()
        {
            if (!Playing) return;
            Playing = false;
            player.Stop();
            cam.enabled = false;
            if (target != null) { target.Release(); Destroy(target); target = null; }
            var d = done;
            done = null;
            d?.Invoke();
        }
    }
}
