using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The map ground grid: connectivity, step limits, sliding, heights and the flow field.</summary>
    public class GroundMapTests
    {
        // A 10 x 10 grid of 1 m cells from (0, 0). Rows are listed top (z = 9) to bottom (z = 0):
        // '.' flat ground at 0, '#' unwalkable, digits are walkable ground at that height.
        static GroundMap Make(string[] rows, Vector3 seed, float maxStep = 1f)
        {
            int depth = rows.Length, width = rows[0].Length;
            var heights = new float[width * depth];
            var walkable = new bool[width * depth];
            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
            {
                char c = rows[depth - 1 - z][x];
                int i = z * width + x;
                walkable[i] = c != '#';
                heights[i] = char.IsDigit(c) ? c - '0' : 0f;
            }
            return new GroundMap(0f, 0f, 1f, width, depth, heights, walkable, maxStep, seed);
        }

        static Vector3 At(float x, float z) => new(x, 0f, z);

        [Test]
        public void OnlyGroundConnectedToTheSeedIsWalkable()
        {
            var map = Make(new[]
            {
                "....#.....",
                "....#.....",
                "....#.....",
            }, At(0.5f, 0.5f));
            Assert.IsTrue(map.Walkable(At(2.5f, 1.5f)));
            Assert.IsFalse(map.Walkable(At(4.5f, 1.5f)), "wall");
            Assert.IsFalse(map.Walkable(At(7.5f, 1.5f)), "cut off behind the wall");
            Assert.AreEqual(12, map.WalkableCount);
        }

        [Test]
        public void TooHighAStepCutsOffAPlateau()
        {
            var map = Make(new[]
            {
                "..1255",
                "..1255",
            }, At(0.5f, 0.5f));
            Assert.IsTrue(map.Walkable(At(3.5f, 0.5f)), "a ramp of 1 m steps is fine");
            Assert.IsFalse(map.Walkable(At(4.5f, 0.5f)), "a 3 m cliff isn't");
        }

        [Test]
        public void MovesSlideAlongWallsAndStopAtCorners()
        {
            var map = Make(new[]
            {
                "....",
                "....",
                "####",
            }, At(0.5f, 1.5f));
            Vector3 from = At(1.5f, 1.2f);
            Vector3 slid = map.Move(from, At(2.2f, 0.5f));
            Assert.AreEqual(2.2f, slid.x, 1e-4f, "keeps the sideways part");
            Assert.AreEqual(1.2f, slid.z, 1e-4f, "doesn't enter the wall");
            Assert.AreEqual(At(2.5f, 2.5f), map.Move(At(2.5f, 1.5f), At(2.5f, 2.5f)), "open moves go through");
        }

        [Test]
        public void SomethingOffTheGroundMovesFreelyBackOn()
        {
            var map = Make(new[] { "##..", "##.." }, At(2.5f, 0.5f));
            Vector3 to = At(1.8f, 0.5f);
            Assert.AreEqual(to, map.Move(At(1.5f, 0.5f), to));
        }

        [Test]
        public void HeightBlendsAcrossASlopeButNotOffACliff()
        {
            var map = Make(new[] { ".1", ".1" }, At(0.5f, 0.5f));
            Assert.AreEqual(0.5f, map.Height(At(1f, 0.5f)), 1e-4f, "half way up a 1 m step");

            var cliff = Make(new[] { ".5", ".5" }, At(0.5f, 0.5f), maxStep: 1f);
            Assert.AreEqual(0f, cliff.Height(At(0.9f, 0.5f)), 1e-4f, "the cliff top doesn't lift the cell below it");
        }

        [Test]
        public void NearestWalkableSearchesOutwards()
        {
            var map = Make(new[] { "###.", "####" }, At(3.5f, 1.5f));
            Assert.IsTrue(map.TryNearestWalkable(At(0.5f, 0.5f), 5, out var found));
            Assert.AreEqual(3.5f, found.x, 1e-4f);
            Assert.AreEqual(1.5f, found.z, 1e-4f);
            Assert.IsFalse(map.TryNearestWalkable(At(0.5f, 0.5f), 1, out _), "too far for one ring");
        }

        [Test]
        public void FlowFieldLeadsAroundAWall()
        {
            // Target bottom left, enemy bottom right, a wall between them with a gap at the top.
            var map = Make(new[]
            {
                "..........",
                "..........",
                ".....#....",
                ".....#....",
                ".....#....",
                ".....#....",
            }, At(0.5f, 0.5f));
            var flow = new FlowField(map, 20f);
            Assert.IsTrue(flow.Build(At(1.5f, 0.5f)));

            Vector3 dir = flow.Direction(At(8.5f, 0.5f));
            Assert.Greater(dir.z, 0.5f, "heads up towards the gap, not into the wall");
            Assert.Greater(flow.Distance(At(8.5f, 0.5f)), 10f, "walking distance goes round the wall");

            // Walk it: following the field gets there.
            Vector3 p = At(8.5f, 0.5f);
            for (int i = 0; i < 400 && (p - At(1.5f, 0.5f)).magnitude > 0.6f; i++)
                p = map.Move(p, p + flow.Direction(p) * 0.1f);
            Assert.Less((p - At(1.5f, 0.5f)).magnitude, 0.6f, "reached the target");
        }
    }
}
