using NUnit.Framework;

namespace Roguelike.Tests
{
    public class SpringTests
    {
        [Test]
        public void ASpringSettlesHoweverSlowTheFrames([Values(0.004f, 0.016f, 0.033f, 0.1f, 0.33f)] float dt)
        {
            float at = 1f, speed = 0f, most = 0f;
            for (float t = 0f; t < 4f; t += dt)
            {
                Spring.Step(ref at, ref speed, 0f, 400f, 18f, dt);
                most = UnityEngine.Mathf.Max(most, UnityEngine.Mathf.Abs(at));
            }
            Assert.LessOrEqual(most, 1f, "It went further than it was pulled");
            Assert.AreEqual(0f, at, 0.01f);
        }
    }
}
