using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The marker that points the way: round what's in it, not through.</summary>
    public class GuideTests
    {
        const int Wide = 120;

        // Flat ground with a wall across the middle, open only at the right-hand end.
        static GroundMap Walled(bool wall)
        {
            var heights = new float[Wide * Wide];
            var walkable = new bool[Wide * Wide];
            for (int z = 0; z < Wide; z++) for (int x = 0; x < Wide; x++) walkable[z * Wide + x] = !(wall && z is >= 58 and <= 62 && x < 100);
            return new GroundMap(0f, 0f, 1f, Wide, Wide, heights, walkable, 1f, new Vector3(110f, 0f, 60f));
        }

        static Vector3 Point(Guide g, Vector3 from, Vector3 to)
        {
            g.Next(from, to, 0.02f);
            g.Wait();
            return g.Next(from, to, 0.02f);
        }

        [Test]
        public void WithNothingInTheWayItPointsStraightThere()
        {
            var g = new Guide(Walled(false), 50f, 22f);
            Vector3 to = new(30f, 0f, 100f);
            Assert.Less((Point(g, new Vector3(30f, 0f, 20f), to) - to).magnitude, 0.5f);
            Assert.AreEqual(80f, g.Far, 3f);
        }

        [Test]
        public void WithAWallInTheWayItPointsAtTheEndOfTheWall()
        {
            var map = Walled(true);
            var g = new Guide(map, 90f, 22f);
            Vector3 from = new(30f, 0f, 20f), to = new(30f, 0f, 100f), next = Point(g, from, to);
            Assert.Greater((next - to).magnitude, 40f, "It's still pointing through the wall");
            for (float t = 0f; t <= 1f; t += 0.02f) Assert.IsTrue(map.Walkable(Vector3.Lerp(from, next, t)), "It can't be walked straight to");
            Assert.Greater(next.x, 60f, "The gap's to the right");
            Assert.Greater(g.Far, 150f, "It's a longer walk than it looks");
        }

        [Test]
        public void FollowingItGetsYouThere()
        {
            var map = Walled(true);
            var g = new Guide(map, 50f, 22f);
            Vector3 at = new(30f, 0f, 20f), to = new(30f, 0f, 100f);
            Point(g, at, to);
            var feet = new FlowField(map, 150f);
            feet.Build(to);
            // Walks at the marker. Up against something, they feel their way along it for a few steps, as anybody would.
            int feeling = 0, blocked = 0;
            for (int i = 0; i < 4000 && (at - to).magnitude > 2f; i++)
            {
                Vector3 next = g.Next(at, to, 0.05f), was = at;
                if (feeling-- > 0) { at = map.Move(at, at + feet.Direction(at) * 0.3f); continue; }
                at = map.Move(at, Vector3.MoveTowards(at, next, 0.3f));
                if ((at - was).magnitude < 0.12f) (feeling, blocked) = (12, blocked + 1);
            }
            Assert.Less((at - to).magnitude, 2.5f);
            Assert.LessOrEqual(blocked, 6, "It kept walking them into the wall");
        }

        [Test]
        public void UpAgainstTheWallItDoesntChangeItsMind()
        {
            var g = new Guide(Walled(true), 50f, 22f);
            Vector3 to = new(30f, 0f, 100f);
            Point(g, new Vector3(60f, 0f, 57.5f), to);
            for (float x = 60f; x < 99f; x += 0.5f)
            {
                Vector3 from = new(x, 0f, 57.9f), next = from;
                for (int i = 0; i < 60; i++) next = g.Next(from, to, 0.05f);
                Assert.Greater(next.x, x, $"At {x} it points back through the wall");
            }
        }

        [Test]
        public void SomewhereItCantReachItPointsAtAnyway()
        {
            var g = new Guide(Walled(true), 50f, 22f);
            Vector3 to = new(900f, 0f, 900f);
            Assert.AreEqual(to, Point(g, new Vector3(30f, 0f, 20f), to));
        }
    }
}
