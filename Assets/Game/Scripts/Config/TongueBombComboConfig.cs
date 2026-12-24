using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Combo: tongue + bomb sacs. Enemies the tongue yanks in detonate at the gun's mouth,
    /// damaging everything nearby. Active while both mutations are at least level 1.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Combos/Tongue + Bomb Sacs", fileName = "TongueBombCombo")]
    public class TongueBombComboConfig : ScriptableObject
    {
        public string displayName;
        [Min(0)] public float radius;
        [Min(0)] public float damage;
        [Tooltip("In the campaign. 0: the same.")]
        [Min(0)] public float campaignRadius, campaignDamage;
    }
}

