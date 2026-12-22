using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Rounded normals for low-poly models: gentle bends round off, corners stay sharp, whatever size the model is.</summary>
    public class SmoothMeshesTests
    {
        // Two flat faces meeting along Z at this angle, each with its own vertices.
        static Mesh Fold(float degrees, float size)
        {
            Vector3 across = Quaternion.Euler(0f, 0f, -degrees) * Vector3.right;
            var verts = new[]
            {
                Vector3.zero, Vector3.forward, Vector3.left,
                Vector3.zero, across, Vector3.forward,
            };
            for (int i = 0; i < verts.Length; i++) verts[i] *= size;
            var mesh = new Mesh { vertices = verts, triangles = new[] { 0, 2, 1, 3, 5, 4 } };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        [TestCase(1f), TestCase(0.001f)]
        public void GentleBendsRoundOff(float size)
        {
            var source = Fold(40f, size);
            var mesh = SmoothMeshes.Of(source);
            var tangents = mesh.tangents;
            Assert.AreEqual(2f, tangents[0].w, "Marked for the shader.");
            Assert.AreEqual(20f, Vector3.Angle(source.normals[0], tangents[0]), 6f, "Halfway between the faces at the fold.");
            Assert.AreEqual(0f, Vector3.Angle(tangents[0], tangents[3]), 0.5f, "The same on both sides of it.");
        }

        [Test]
        public void CornersStaySharp()
        {
            var source = Fold(90f, 0.001f);
            Assert.AreEqual(0f, Vector3.Angle(source.normals[0], SmoothMeshes.Of(source).tangents[0]), 0.5f);
        }
    }
}
