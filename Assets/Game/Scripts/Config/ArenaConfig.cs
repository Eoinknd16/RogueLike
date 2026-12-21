using UnityEngine;

namespace Roguelike
{
    [CreateAssetMenu(menuName = "Roguelike/Arena Config", fileName = "ArenaConfig")]
    public class ArenaConfig : ScriptableObject
    {
        [Header("Ground")]
        [Tooltip("Width and length of the square arena, metres.")]
        [Min(1)] public float size;
        [Tooltip("Ground is split into checker tiles this size so movement speed reads on screen.")]
        [Min(1)] public float tileSize;
        public Color groundColorA;
        public Color groundColorB;

        [Header("Walls")]
        [Min(0)] public float wallHeight;
        [Min(0.1f)] public float wallThickness;
        public Color wallColor;

        [Header("Lighting")]
        public Color sunColor;
        [Min(0)] public float sunIntensity;
        [Tooltip("Sun rotation in degrees. A low X angle gives long golden-hour shadows.")]
        public Vector3 sunEuler;
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;

        [Header("Sky and fog")]
        public Color skyColor;
        public bool fog;
        public Color fogColor;
        [Min(0)] public float fogDensity;

        [Header("Placeholder materials")]
        [Tooltip("Smoothness of the flat-colour stage 1 materials. Low reads as matte and painted.")]
        [Range(0, 1)] public float surfaceSmoothness;
    }
}
