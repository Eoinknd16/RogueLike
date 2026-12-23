using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// One version of the game's look, laid over the map's own: how light falls, how colours are pushed, the sky,
    /// the air and the ink. Several can sit in GameConfig and be flipped through while playing (F2, or Settings).
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Look Style", fileName = "LookStyle")]
    public class LookStyle : ScriptableObject
    {
        [Tooltip("Shown in Settings, and saved as the player's choice.")]
        public string displayName;
        [TextArea] public string summary;

        [Header("Light")]
        public Color sunColor = new(1f, 0.92f, 0.76f);
        [Min(0)] public float sunIntensity = 1.3f;
        [Tooltip("What shade is multiplied by. A colour, never grey: this is most of the mood.")]
        public Color shade = new(0.5f, 0.46f, 0.78f);
        [Tooltip("How much shaded stone and sand turn to that colour, instead of a darker version of their own.")]
        [Range(0, 1)] public float shadeWash = 0.25f;
        [Tooltip("Where light turns to shade (0.5 is side-on to the sun), and how softly.")]
        [Range(0, 1)] public float shadeAt = 0.5f;
        [Range(0.004f, 0.5f)] public float shadeSoftness = 0.08f;
        [Tooltip("A third, brighter tone on what faces the sun: how much further on it starts, and how much brighter it is.")]
        [Range(0, 0.5f)] public float brightFrom = 0.26f;
        [Range(0, 1)] public float brighter = 0.14f;
        [Tooltip("The band of rich colour where light meets shade.")]
        public Color edgeGlow = new(1f, 0.45f, 0.3f);
        [Range(0, 1)] public float edgeGlowStrength = 0.25f;
        [Tooltip("Light from the sky, from the sides and off the ground.")]
        public Color ambientSky = new(0.45f, 0.62f, 0.95f), ambientSides = new(0.62f, 0.5f, 0.7f), ambientGround = new(0.5f, 0.36f, 0.34f);

        [Header("Colour")]
        [Tooltip("How much more colour, most of all where there's little, and the same in shade.")]
        [Range(-1, 2)] public float vivid = 0.35f;
        [Range(-1, 2)] public float vividShade = 0.35f;
        [Range(0.5f, 1.6f)] public float lift = 1.05f;
        [Tooltip("Tops lighter than undersides.")]
        [Range(0, 1)] public float fromAbove = 0.35f;

        [Tooltip("What stone, cliffs and sand are multiplied by.")]
        public Color stone = Color.white;
        [Range(0.5f, 1.8f)] public float stoneLift = 1f;
        [Tooltip("How much characters and creatures keep their own colours in shade, instead of taking the shade's.")]
        [Range(0, 1)] public float trueColours = 0.6f;

        [Tooltip("Turns the colours of stone, sand and plants round the wheel, degrees. Characters and creatures keep theirs.")]
        [Range(-180, 180)] public float worldHue = 0f;
        [Tooltip("Softens those same colours towards white, so rich ones turn to sherbet.")]
        [Range(0, 1)] public float pastel = 0f;
        [Tooltip("Drains the colour out of everything but blood, eyes, tongues and fire, leaving this.")]
        [Range(0, 1)] public float drained = 0f;
        public Color drainedTo = Color.white;
        [Tooltip("Strength of lamps and glowing things, and how much eyes glow by themselves.")]
        [Range(0, 5)] public float lamps = 1f;
        [Range(0, 5)] public float eyeGlow = 0f;
        [Tooltip("How much of the lamps' and eyes' strength and of the edge light is left at the surgery table and in the menu, which have strong lamps of their own.")]
        [Range(0, 1)] public float indoors = 1f;

        [Header("Drawn shade")]
        [Tooltip("Comic dots, and pen strokes, over the dark parts.")]
        [Range(0, 1)] public float dots = 0f;
        [Range(0, 1)] public float hatching = 0f;
        [Tooltip("Their spacing in pixels at 1080p, and how far they reach into the light.")]
        [Range(3, 24)] public float printSpacing = 8f;
        [Range(0.1f, 2)] public float printReach = 0.9f;
        [Tooltip("What's under them is multiplied by this. And how far everything is lifted to paper white first.")]
        public Color printInk = new(0.45f, 0.35f, 0.6f);
        [Tooltip("How much of the print lands on characters, creatures and guns. Less keeps faces readable.")]
        [Range(0, 1)] public float printOnBodies = 0.6f;
        [Range(0, 1)] public float paper = 0f;
        [Tooltip("How much of that lands on characters, creatures and guns. Less keeps them darker than the world, so they stand out.")]
        [Range(0, 1)] public float paperOnBodies = 0.3f;

        [Header("Surfaces")]
        [Tooltip("How round low-poly characters, creatures and guns are shaded. 0: every facet shows.")]
        [Range(0, 1)] public float rounded = 1f;
        [Tooltip("Drifts of warm and cool colour brushed over stone and sand.")]
        [Range(0, 1)] public float painted = 0.4f;
        [Tooltip("How much of the cracks, grain and grime on stone is kept.")]
        [Range(0, 1)] public float wear = 0.35f;
        [Tooltip("How ragged the edge of the light is on stone, like a dry brush.")]
        [Range(0, 1)] public float ragged = 0.3f;
        public Color rim = new(1f, 0.92f, 0.75f);
        [Range(0, 2)] public float rimStrength = 0.45f;
        [Tooltip("Narrowness, softness, and the share stone gets.")]
        [Range(0.5f, 8)] public float rimPower = 2.4f;
        [Range(0.005f, 0.5f)] public float rimSoftness = 0.12f;
        [Range(0, 1)] public float rimOnStone = 0f;
        [Tooltip("A soft glow of their own colour round the edges of characters and creatures.")]
        [Range(0, 2)] public float velvet = 0.4f;
        [Tooltip("Highlights: size and strength against the look's own, and a wide soft gloss.")]
        [Range(0, 4)] public float highlightSize = 1f;
        [Range(0, 3)] public float highlight = 1f;
        [Range(0, 2)] public float gloss = 0.2f;

        [Header("Ink")]
        [Range(0, 1)] public float ink = 0.6f;
        [Tooltip("Width in pixels at 1080p.")]
        [Range(0.5f, 6)] public float inkWidth = 1.6f;
        [Tooltip("What's under a line is multiplied by this.")]
        public Color inkColor = new(0.32f, 0.2f, 0.4f);
        [Tooltip("How sharp a crease has to be to get a line. 2: outlines only.")]
        [Range(0, 2)] public float inkCreases = 1.1f;
        public Vector2 inkFade = new(45f, 110f);
        [Tooltip("Hand-drawn: how far lines wander, pixels at 1080p, how uneven they are, and how many times a second they're redrawn (0: they hold still).")]
        [Range(0, 6)] public float inkWander = 0f;
        [Range(0, 1)] public float inkUneven = 0f;
        [Range(0, 24)] public float inkRedraw = 0f;

        [Header("Sky and air")]
        public Color skyTop = new(0.16f, 0.45f, 0.95f);
        public Color skyHorizon = new(0.72f, 0.9f, 1f);
        public Color skyBelow = new(0.8f, 0.8f, 0.9f);
        [Range(0.1f, 8)] public float skySharpness = 2f;
        [ColorUsage(false, true)] public Color sunDisc = new(2.4f, 2f, 1.3f);
        [Range(0, 2)] public float sunGlow = 0.5f;
        [Range(0.0001f, 0.1f)] public float sunSize = 0.004f;
        [Range(0, 3)] public float stars = 0f;
        [Range(0, 1)] public float clouds = 0.45f;
        public Color cloudLit = Color.white, cloudShade = new(0.72f, 0.78f, 0.98f);
        [Tooltip("Distance: what far things fade into, and how thickly.")]
        public Color air = new(0.66f, 0.8f, 1f);
        [Min(0)] public float airDensity = 0.0028f;
        [Tooltip("Haze lying in the low places.")]
        public Color haze = new(0.8f, 0.82f, 1f);
        [Min(0)] public float hazeDensity = 0.004f;
        [Range(0, 1)] public float hazeMost = 0.3f;

        [Header("Water")]
        public Color waterDeep = new(0.03f, 0.5f, 0.72f);
        public Color waterShallow = new(0.3f, 0.95f, 0.88f);
        [Range(0, 1)] public float waterWebs = 0.4f;

        [Header("Finish")]
        public TonemapStyle tonemapping = TonemapStyle.Neutral;
        public float exposure = 0.1f;
        [Range(-100, 100)] public float contrast = 14f;
        [Range(-100, 100)] public float saturation = 14f;
        [Range(-100, 100)] public float warmth = 0f, pinkness = 0f;
        public Color toneShadows = new(0.46f, 0.46f, 0.56f), toneHighlights = new(0.54f, 0.52f, 0.47f);
        [Min(0)] public float bloom = 0.7f;
        [Min(0)] public float bloomFrom = 1f;
        [Range(0, 1)] public float bloomSpread = 0.65f;
        [Range(0, 1)] public float vignette = 0.16f;
        [Tooltip("Film grain, colours printed out of line at the edges, and brightness flickering like an old projector.")]
        [Range(0, 1)] public float grain = 0f;
        [Range(0, 1)] public float misprint = 0f;
        [Range(0, 0.3f)] public float flicker = 0f;
    }
}
