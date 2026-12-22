using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A rigged creature model cut into one rigid piece per bone (legs, eyes, jaws, claws...), so a
    /// horde can be drawn with GPU instancing and still move its limbs. Made by the rig baker
    /// (Assets > Roguelike > Bake Enemy Rigs). Vertices stay in model space; each piece turns about
    /// its bone's pivot.
    /// </summary>
    public sealed class CreatureRig : ScriptableObject
    {
        [Serializable]
        public class Part
        {
            public string bone;
            [Tooltip("Index of the parent part, or -1. Parents come before their children.")]
            public int parent = -1;
            [Tooltip("The bone's joint, model space.")]
            public Vector3 pivot;
            [Tooltip("From the joint to the middle of the piece, model space: which way the limb points.")]
            public Vector3 reach;
            [Tooltip("Null for bones with no geometry of their own.")]
            public Mesh mesh;
            [Tooltip("One per submesh of the mesh.")]
            public Material[] materials;
        }

        public List<Part> parts = new();
    }
}
