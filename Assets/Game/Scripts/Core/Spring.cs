using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A weight on a spring. A slow frame is taken in small steps, since in one big one a stiff spring throws the weight
    /// further than it started and never settles: one hitch, and everything's rubber.
    /// </summary>
    public static class Spring
    {
        // Seconds.
        const float Most = 0.02f;
        const int MostSteps = 24;

        static int Steps(float dt) => Mathf.Clamp(Mathf.CeilToInt(dt / Most), 1, MostSteps);

        public static void Step(ref float at, ref float speed, float to, float stiffness, float damping, float dt)
        {
            int n = Steps(dt);
            float h = Mathf.Min(dt / n, Most);
            for (int i = 0; i < n; i++)
            {
                speed += ((to - at) * stiffness - speed * damping) * h;
                at += speed * h;
            }
        }

        public static void Step(ref Vector3 at, ref Vector3 speed, Vector3 to, float stiffness, float damping, float dt)
        {
            int n = Steps(dt);
            float h = Mathf.Min(dt / n, Most);
            for (int i = 0; i < n; i++)
            {
                speed += ((to - at) * stiffness - speed * damping) * h;
                at += speed * h;
            }
        }
    }
}
