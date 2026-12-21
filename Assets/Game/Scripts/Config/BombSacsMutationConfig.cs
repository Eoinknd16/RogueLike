namespace Roguelike
{
    /// <summary>Bomb mutation: bullets explode in a small area where they hit.</summary>
    [UnityEngine.CreateAssetMenu(menuName = "Roguelike/Mutations/Bomb Sacs", fileName = "BombSacs")]
    public class BombSacsMutationConfig : MutationConfig
    {
        [UnityEngine.Header("Per level (index 0 = level 1)")]
        [UnityEngine.Tooltip("Blast radius around each bullet impact, metres.")]
        public float[] radius = { };
        [UnityEngine.Tooltip("Blast damage to every enemy in the radius.")]
        public float[] damage = { };
    }
}

