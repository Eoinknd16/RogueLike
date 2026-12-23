using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum SceneryZone
    {
        /// <summary>Inside the play area. Flat or small things only; nothing here blocks movement.</summary>
        Inside,
        /// <summary>Just outside the walls.</summary>
        Near,
        /// <summary>Further out, filling the view past the walls.</summary>
        Far,
        /// <summary>Big distant silhouettes on the horizon.</summary>
        Backdrop,
    }

    [Serializable]
    public struct SceneryEntry
    {
        public GameObject prefab;
        public SceneryZone zone;
        [Min(0)] public int count;
        [Tooltip("Random uniform scale between x and y.")]
        public Vector2 scale;
        [Tooltip("Sink into the ground by this share of the height, so rocks look bedded in.")]
        [Range(0, 1)] public float sink;
    }

    [Serializable]
    public struct ColorSwap
    {
        public string materialName;
        public Color color;
    }

    public enum TonemapStyle
    {
        None,
        Neutral,
        ACES,
    }

    /// <summary>The game's look: toon shading, sky, ground, scenery and post-processing.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Visual Config", fileName = "VisualConfig")]
    public class VisualConfig : ScriptableObject
    {
        [Header("Toon shading")]
        [Tooltip("Off = the plain URP Lit look, to compare.")]
        public bool useToon = true;
        public Shader toonShader;
        [Tooltip("Roguelike/Puff: soft smoke, fire and haze. Empty: plain see-through balls.")]
        public Shader puffShader;
        [Tooltip("Roguelike/Water, for the map's lakes. Empty: they're a plain toon colour.")]
        public Shader waterShader;
        [Tooltip("Colour the shadow side is multiplied by. A cool purple reads as golden-hour shade.")]
        public Color shadowTint = new(0.55f, 0.45f, 0.62f);
        [Range(0, 1)] public float shadeThreshold = 0.45f;
        [Range(0.001f, 0.5f)] public float shadeSoftness = 0.12f;
        [Tooltip("How much sky light fills in everything.")]
        [Range(0, 2)] public float ambientStrength = 0.6f;
        public Color rimColor = new(1f, 0.85f, 0.7f);
        [Range(0.5f, 8)] public float rimPower = 3f;
        [Range(0, 2)] public float rimStrength = 0.35f;
        [Tooltip("Rim on the ground and scenery. On big flat surfaces a rim lights everything past one view angle, a hard band across the floor, so it's usually off.")]
        [Range(0, 2)] public float sceneryRimStrength = 0f;
        [Tooltip("Size of the hard cartoon highlight on characters, enemies and the gun.")]
        [Range(0, 0.5f)] public float highlightSize = 0.06f;
        [Tooltip("Highlight brightness. Scenery and ground never get one.")]
        [Range(0, 2)] public float highlightStrength = 0.35f;

        [Header("Outlines")]
        [Tooltip("0 = no ink lines. The Toon Outline feature on PC_Renderer reads these.")]
        [Range(0, 1)] public float outlineStrength = 0.85f;
        [Tooltip("Line width in pixels.")]
        [Range(0.5f, 4)] public float outlineThickness = 1.5f;
        [Tooltip("Lines multiply the colour under them by this, so they stay tinted, not black.")]
        public Color outlineColor = new(0.22f, 0.12f, 0.16f);
        [Tooltip("Silhouette sensitivity. Lower draws more lines.")]
        [Min(0.001f)] public float outlineDepthThreshold = 0.25f;
        [Tooltip("Crease sensitivity (1 - cosine of the angle). Lower draws more inner lines.")]
        [Range(0, 2)] public float outlineNormalThreshold = 0.5f;
        [Tooltip("Lines fade out between these distances, metres.")]
        public Vector2 outlineFade = new(35f, 80f);
        [Tooltip("Materials whose name contains any of these glow (bomb sacs, fuses, ammo windows).")]
        public List<string> glowNameKeys = new() { "glow", "Glow" };
        [Tooltip("Materials of characters, creatures and guns whose name contains any of these are eyes: they keep their colour when a look style drains the rest, and glow in the dark ones.")]
        public List<string> eyeNameKeys = new() { "amber" };
        [Tooltip("The same for tongues and other wet flesh, which keeps its colour but doesn't glow.")]
        public List<string> vitalNameKeys = new() { "tongue" };
        [Tooltip("Materials by their whole names that never catch a highlight: wood, stone, straw, cloth. On a wide flat face it would bleach the lot.")]
        public List<string> matteNames = new();
        [Tooltip("Glowing materials with any of these in their name are patches of skin, not lamps: they glow this share as much, so eyes stay the brightest thing about a creature.")]
        public List<string> softGlowKeys = new() { "Pufferbeast_Mat_yellowGlow", "Pufferbeast_Mat_orangeGlow" };
        [Range(0, 1)] public float softGlow = 0.16f;
        [Tooltip("Glow brightness as a multiple of the material colour. Above 1 feeds the bloom.")]
        [Min(0)] public float glowIntensity = 2.5f;
        [Tooltip("Scenery materials with these exact names get a new colour, to retint the kit to the palette.")]
        public List<ColorSwap> sceneryColorSwaps = new();
        [Tooltip("Player, gun and enemy materials with these exact names get a new colour: the cartoon palette.")]
        public List<ColorSwap> modelColorSwaps = new();
        [Tooltip("Sun brightness with this look. Overrides ArenaConfig.sunIntensity.")]
        [Min(0)] public float sunIntensity = 1.2f;
        [Tooltip("Sun colour with this look. Overrides ArenaConfig.sunColor. Too warm and green enemies turn yellow.")]
        public Color sunColor = new(1f, 0.93f, 0.82f);

        [Header("Sky")]
        public Shader skyShader;
        public Color skyTop = new(0.42f, 0.38f, 0.72f);
        public Color skyHorizon = new(1f, 0.74f, 0.6f);
        public Color skyBelowHorizon = new(0.9f, 0.62f, 0.45f);
        [Range(0.1f, 8)] public float horizonSharpness = 1.6f;
        [ColorUsage(false, true)] public Color sunDiscColor = new(2f, 1.6f, 1.1f);
        [Range(0.0001f, 0.1f)] public float sunDiscSize = 0.004f;
        [Range(1, 64)] public float sunGlowSize = 8f;
        [Range(0, 2)] public float sunGlowStrength = 0.5f;
        [Tooltip("Fog fades distant scenery into the horizon colour.")]
        [Min(0)] public float fogDensity = 0.006f;

        [Header("Ground")]
        public Color groundColor = new(0.93f, 0.66f, 0.42f);
        [Tooltip("Second sand colour blended in by world-space noise.")]
        public Color groundNoiseColor = new(0.84f, 0.55f, 0.34f);
        [Tooltip("Noise frequency, per metre. Lower = bigger patches.")]
        [Min(0)] public float groundNoiseScale = 0.08f;
        [Range(0, 1)] public float groundNoiseStrength = 0.6f;
        [Tooltip("The ground extends this far past the arena, so it reaches the horizon, metres.")]
        [Min(0)] public float groundExtent = 400f;

        [Header("Scenery")]
        public int scenerySeed = 7;
        [Tooltip("Wall pieces placed along the arena edge, picked at random.")]
        public List<GameObject> boundaryPieces = new();
        [Min(0.1f)] public float boundaryScale = 2.2f;
        [Tooltip("A pillar every this many boundary pieces. 0 = none.")]
        [Min(0)] public int boundaryPillarEvery = 4;
        public GameObject boundaryPillar;
        [Tooltip("Near zone: distance band outside the walls, metres.")]
        public Vector2 nearBand = new(3f, 22f);
        public Vector2 farBand = new(22f, 70f);
        public Vector2 backdropBand = new(110f, 190f);
        [Tooltip("Inside props keep this far from the arena centre, where the player starts, metres.")]
        [Min(0)] public float insideClearRadius = 8f;
        [Tooltip("Scenery closer to the camera than this dithers away, so it never hides the player, metres. 0 = off.")]
        [Min(0)] public float sceneryNearFade = 7f;
        [Tooltip("Characters, enemies and the gun dither away closer to the camera than this, metres, so a camera squeezed in by a wall never fills the screen with the player's hood. Keep it well under the camera distance. 0 = off.")]
        [Min(0)] public float modelNearFade = 1.2f;
        public List<SceneryEntry> scenery = new();

        [Header("Scenery detail (stone, ruins, cliffs)")]
        [Tooltip("Faces shade gently by their angle to the sun inside each toon band, so big faceted rocks read as form, not one flat fill. 0 = flat two-tone.")]
        [Range(0, 1)] public float sceneryLitGradient = 0f;
        [Tooltip("The same for characters, enemies and the gun.")]
        [Range(0, 1)] public float modelLitGradient = 0f;
        [Tooltip("World-space mottling and grain on untextured scenery, so stone looks old and worn.")]
        [Range(0, 1)] public float weathering = 0f;
        [Tooltip("Size of the weathering patches: higher is smaller, per metre.")]
        [Min(0.001f)] public float weatheringScale = 0.15f;
        [Tooltip("Gentle mottling on textured ground (the sand), so big dunes in shade don't read as one flat fill.")]
        [Range(0, 1)] public float groundWeathering = 0f;
        [Tooltip("Wind ripples on flat textured ground.")]
        [Range(0, 1)] public float sandRipples = 0f;
        [Min(0.05f)] public float sandRippleSpacing = 0.7f;
        [Tooltip("Sediment bands across steep faces (cliffs, walls).")]
        [Range(0, 1)] public float strata = 0f;
        [Min(0.05f)] public float strataSpacing = 1.6f;
        [Tooltip("Sand settled on the upward faces of ruins and rocks.")]
        public Color settledDustColor = new(0.95f, 0.75f, 0.62f);
        [Range(0, 1)] public float settledDust = 0f;
        [Tooltip("Darkens the undersides of arches and overhangs.")]
        [Range(0, 1)] public float grime = 0f;
        [Tooltip("Thin dark cracks in patches across the stone.")]
        [Range(0, 1)] public float cracks = 0f;
        public Color crackColor = new(0.35f, 0.2f, 0.22f);

        [Header("Atmosphere")]
        [Tooltip("Low-lying haze: thick at the base height, thinning upwards. Density 0 = off.")]
        public Color heightFogColor = new(1f, 0.74f, 0.68f);
        public float heightFogBase = 0f;
        [Min(0)] public float heightFogFalloff = 0.12f;
        [Min(0)] public float heightFogDensity = 0f;
        [Range(0, 1)] public float heightFogMaxOpacity = 0.6f;
        [Tooltip("Cloud cover in the sky, 0 = clear.")]
        [Range(0, 1)] public float cloudCoverage = 0f;
        public Color cloudColor = new(1f, 0.93f, 0.9f);
        public Color cloudShade = new(0.85f, 0.66f, 0.78f);
        [Min(0.01f)] public float cloudScale = 1.4f;
        public float cloudSpeed = 0.004f;
        [Tooltip("Never drawn. A build leaves out any kind of shader it can't see being used, and the game makes its materials as it runs. Roguelike > Get Ready For A Build fills this in.")]
        public System.Collections.Generic.List<Material> keepForBuilds = new();
        [Tooltip("Drifting dust motes around the camera. Needs a particle shader (URP Particles/Unlit). 0 = off.")]
        public Shader motesShader;
        [Min(0)] public int motesMax = 0;
        [Min(0)] public float motesPerSecond = 60f;
        public Vector2 motesSize = new(0.03f, 0.1f);
        public Vector2 motesLifetime = new(2f, 5f);
        public Color motesColor = new(1f, 0.82f, 0.55f, 0.5f);
        [Tooltip("Box around the camera the motes appear in, metres.")]
        public Vector3 motesArea = new(22f, 9f, 18f);
        [Tooltip("Wind the motes drift on, metres per second.")]
        public Vector3 motesWind = new(0.8f, 0.05f, 0.1f);

        [Header("Post-processing")]
        public TonemapStyle tonemapping = TonemapStyle.Neutral;
        [Min(0)] public float bloomIntensity = 0.8f;
        [Min(0)] public float bloomThreshold = 1f;
        [Range(0, 1)] public float bloomScatter = 0.7f;
        public float postExposure = 0.1f;
        [Range(-100, 100)] public float contrast = 12f;
        [Range(-100, 100)] public float saturation = 12f;
        public Color colorFilter = new(1f, 0.97f, 0.92f);
        [Range(0, 1)] public float vignetteIntensity = 0.22f;
        [Tooltip("Split toning: tints the shadows and the highlights separately, e.g. cool lavender shade under a warm sun. Grey = off.")]
        public Color splitShadows = new(0.5f, 0.5f, 0.5f);
        public Color splitHighlights = new(0.5f, 0.5f, 0.5f);
        [Range(-100, 100)] public float splitBalance = 0f;
        [Tooltip("White balance: positive temperature is warmer, positive tint is pinker.")]
        [Range(-100, 100)] public float whiteBalanceTemperature = 0f;
        [Range(-100, 100)] public float whiteBalanceTint = 0f;
        [Tooltip("SMAA smooths jagged edges; costs a little GPU.")]
        public bool antialiasing = true;
    }
}
