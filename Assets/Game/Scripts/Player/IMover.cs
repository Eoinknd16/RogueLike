using UnityEngine;

namespace Roguelike
{
    /// <summary>Somebody whose body can be animated: the player, or a friend moved by what's heard from them.</summary>
    public interface IMover
    {
        PlayerMotor Motor { get; }
        /// <summary>They've been killed, or as good as.</summary>
        bool Fallen { get; }
        /// <summary>Down on one knee over somebody.</summary>
        bool Kneeling { get; }
    }
}
