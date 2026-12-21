using UnityEngine;

namespace Roguelike
{
    /// <summary>Destroys a runtime asset (such as a volume profile) along with the object that owns it.</summary>
    public class DestroyWith : MonoBehaviour
    {
        public Object target;

        void OnDestroy()
        {
            if (target != null) Destroy(target);
        }
    }
}
