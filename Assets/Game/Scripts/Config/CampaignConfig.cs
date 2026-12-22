using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The campaign mode: its own copy of the Basin, its save folder and how research is earned.
    /// Survival keeps GameConfig's own map and rules untouched.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Campaign Config")]
    public class CampaignConfig : ScriptableObject
    {
        [Tooltip("The campaign's copy of the map. Same art as survival; campaign-only layers go on top.")]
        public MapConfig map;
        [Tooltip("Campaign movement: sprint, stamina, dodge. Empty uses survival's player config.")]
        public PlayerConfig player;
        [Tooltip("Campaign camera, with shoulder swap. Empty uses survival's camera.")]
        public CameraConfig camera;
        [Tooltip("Folder under the player's save directory.")]
        public string saveFolder = "campaign";
        [Tooltip("Seconds between autosaves while playing.")]
        public float autosaveSeconds = 60f;
        [Tooltip("Survival waves in the campaign. Off: creatures only live in their dens and roam.")]
        public bool waves;

        [Header("Research (per species)")]
        public int researchPerKill = 1;
        public int researchPerEat = 2;
    }
}
