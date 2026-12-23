using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Roguelike
{
    /// <summary>
    /// Makes a look that's part of the way between two others, and lays weather over it. It works from LookStyle's own
    /// fields, so a new one is blended without anybody remembering to.
    /// </summary>
    public sealed class LookMixer : IDisposable
    {
        static readonly List<FieldInfo> Numbers = new(), Colours = new(), Pairs = new(), Rest = new();

        readonly LookStyle mix;

        static LookMixer()
        {
            foreach (var f in typeof(LookStyle).GetFields(BindingFlags.Public | BindingFlags.Instance))
                (f.FieldType == typeof(float) ? Numbers : f.FieldType == typeof(Color) ? Colours : f.FieldType == typeof(Vector2) ? Pairs : Rest).Add(f);
        }

        public LookMixer()
        {
            mix = ScriptableObject.CreateInstance<LookStyle>();
            mix.name = "Sky (runtime)";
            mix.hideFlags = HideFlags.HideAndDontSave;
        }

        /// <summary>The same object every time, changed. What can't be part of the way (a tone curve) goes with whichever there's more of.</summary>
        public LookStyle Mix(LookStyle a, LookStyle b, float t)
        {
            a = a != null ? a : b;
            b = b != null ? b : a;
            if (a == null) return null;
            foreach (var f in Numbers) f.SetValue(mix, Mathf.Lerp((float)f.GetValue(a), (float)f.GetValue(b), t));
            foreach (var f in Colours) f.SetValue(mix, Color.Lerp((Color)f.GetValue(a), (Color)f.GetValue(b), t));
            foreach (var f in Pairs) f.SetValue(mix, Vector2.Lerp((Vector2)f.GetValue(a), (Vector2)f.GetValue(b), t));
            foreach (var f in Rest) f.SetValue(mix, f.GetValue(t < 0.5f ? a : b));
            return mix;
        }

        /// <param name="share">0 to 1: how much of this weather there is.</param>
        public static void Lay(LookStyle s, WeatherDef w, float share, float night)
        {
            if (s == null || w == null || share <= 0f) return;
            Color tint = Color.Lerp(w.tint, w.nightTint, night);
            float k = w.tinted * share, sun = Mathf.Lerp(1f, w.sun, share);
            s.sunIntensity *= sun;
            s.sunGlow *= sun;
            s.sunDisc *= sun * sun;
            s.brighter *= sun;
            s.edgeGlowStrength *= sun;
            s.air = Color.Lerp(s.air, tint, k);
            s.haze = Color.Lerp(s.haze, tint, k);
            s.skyHorizon = Color.Lerp(s.skyHorizon, tint, k);
            s.skyBelow = Color.Lerp(s.skyBelow, tint, k);
            s.skyTop = Color.Lerp(s.skyTop, tint * 0.62f, k);
            s.airDensity *= Mathf.Lerp(1f, w.airTimes, share);
            s.hazeDensity *= Mathf.Lerp(1f, w.hazeTimes, share);
            s.hazeMost = Mathf.Lerp(s.hazeMost, Mathf.Max(s.hazeMost, w.hazeMost), share);
            if (w.clouds >= 0f) s.clouds = Mathf.Lerp(s.clouds, w.clouds, share);
            s.cloudLit = Color.Lerp(s.cloudLit, tint * 1.12f, w.cloudsTinted * share);
            s.cloudShade = Color.Lerp(s.cloudShade, tint * 0.66f, w.cloudsTinted * share);
            s.stars *= 1f - w.hidesStars * share;
            s.saturation = Mathf.Clamp(s.saturation + w.saturation * share, -100f, 100f);
            s.exposure += w.exposure * share;
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(mix); else Object.DestroyImmediate(mix);
        }
    }
}
