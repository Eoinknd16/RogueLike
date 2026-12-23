using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What stands in the vault rooms: fans, singing teeth, eye rings, the canister and the parcels on the plinths.</summary>
    static partial class PartModelBuilder
    {
        const string VaultOut = "Assets/Game/Art/LivingArsenal/Vaults/";

        [MenuItem("Roguelike/Build Vault Models")]
        static void BuildVaults()
        {
            Directory.CreateDirectory(VaultOut);
            AssetDatabase.Refresh();
            string old = outFolder;
            outFolder = VaultOut;
            try
            {
                var gold = Paint("Toad_gold", "FFC23A");
                var goldDark = Paint("Toad_goldDark", "C77A1C");
                var wood = Paint("Toad_wood", "6B3F2A");
                var bone = Paint("Vault_bone", "F6E6C4");
                var gum = Paint("Vault_gum", "D9435F");
                var teal = Paint("Vault_teal", "2FA39A");
                var iron = Paint("Vault_iron", "5B5470");
                var cloth = Paint("Vault_cloth", "E8573F");
                Save("Vault_Fan", Fan(), gold, wood, goldDark);
                Save("Vault_Blades", Blades(), teal, goldDark);
                Save("Vault_Tooth", Tooth(), bone, gum);
                Save("Vault_Ring", EyeRing(), gold, goldDark);
                Save("Vault_Canister", Canister(), teal, iron, goldDark);
                Save("Vault_Parcel", Parcel(), cloth, gold);
                Save("Vault_Lamp", Lamp(), iron, goldDark);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        static void Hoop(Shape shape, int material, float radius, float thick, float from, float to, int steps, float z = 0f, int sides = 7)
        {
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad;
                Vector3 dir = new(Mathf.Sin(a), Mathf.Cos(a), 0f);
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++) { float b = s * Mathf.PI * 2f / sides; ring[s] = dir * (radius + Mathf.Cos(b) * thick) + Vector3.forward * (z + Mathf.Sin(b) * thick); }
                rings.Add(ring);
            }
            shape.Tube(rings, _ => material);
        }

        // A round frame two metres across facing +Z, with a cross of struts behind.
        static Mesh Fan()
        {
            var shape = new Shape(3);
            Hoop(shape, 0, 1f, 0.12f, 0f, 360f, 26);
            for (int i = 0; i < 2; i++)
            {
                var turn = Quaternion.Euler(0f, 0f, 45f + i * 90f);
                Pipe(shape, 1, new[] { turn * new Vector3(-1f, 0f, 0f) + Vector3.back * 0.16f, turn * new Vector3(1f, 0f, 0f) + Vector3.back * 0.16f }, new[] { 0.05f, 0.05f }, 5);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Blob(shape, 2, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.1f), n => n * 0.07f, 4, 6);
            }
            return shape.Build();
        }

        static Mesh Blades()
        {
            var shape = new Shape(2);
            for (int i = 0; i < 5; i++)
            {
                var turn = Quaternion.Euler(0f, 0f, i * 72f);
                Vector3 P(float along, float across, float z) => turn * new Vector3(across, along, z);
                Vector3 a = P(0.12f, -0.06f, 0.05f), b = P(0.12f, 0.08f, -0.05f), c = P(0.84f, 0.3f, -0.09f), d = P(0.88f, -0.16f, 0.09f);
                shape.Quad(0, a, b, c, d);
                shape.Quad(0, d, c, b, a);
            }
            Blob(shape, 1, Vector3.zero, n => new Vector3(n.x * 0.19f, n.y * 0.19f, n.z * 0.13f), 6, 9);
            return shape.Build();
        }

        // A tooth two metres tall standing in its gum.
        static Mesh Tooth()
        {
            var shape = new Shape(2);
            Pipe(shape, 0, new[] { new Vector3(0f, -0.2f, 0f), new(0f, 0.5f, 0.02f), new(0f, 1.2f, 0.1f), new(0f, 1.8f, 0.26f), new(0f, 2.15f, 0.42f) }, new[] { 0.46f, 0.48f, 0.38f, 0.2f, 0.03f }, 9);
            Blob(shape, 1, Vector3.zero, n => new Vector3(n.x * 0.72f, Mathf.Max(-0.05f, n.y * 0.42f), n.z * 0.72f), 6, 12);
            return shape.Build();
        }

        // Three quarters of a hoop with a spur pointing in from its middle, so which way it's turned is plain.
        static Mesh EyeRing()
        {
            var shape = new Shape(2);
            Hoop(shape, 0, 0.82f, 0.13f, 45f, 315f, 24);
            foreach (float a in new[] { 45f, 315f }) Blob(shape, 1, Quaternion.Euler(0f, 0f, -a) * Vector3.up * 0.82f, n => n * 0.2f, 6, 8);
            shape.Cone(1, new Vector3(0f, -0.75f, 0f), new Vector3(0f, -0.12f, 0f), 0.16f, 7);
            return shape.Build();
        }

        static Mesh Canister()
        {
            var shape = new Shape(3);
            Pipe(shape, 0, new[] { new Vector3(0f, 0.08f, 0f), new(0f, 0.14f, 0f), new(0f, 0.72f, 0f), new(0f, 0.8f, 0f) }, new[] { 0.28f, 0.33f, 0.33f, 0.27f }, 11);
            foreach (float y in new[] { 0.06f, 0.42f, 0.8f }) Pipe(shape, 1, new[] { new Vector3(0f, y - 0.045f, 0f), new(0f, y + 0.045f, 0f) }, new[] { 0.365f, 0.365f }, 11);
            for (int i = 0; i < 4; i++) { float a = (i + 0.5f) * Mathf.PI * 0.5f; Pipe(shape, 1, new[] { new Vector3(Mathf.Cos(a) * 0.36f, 0.05f, Mathf.Sin(a) * 0.36f), new(Mathf.Cos(a) * 0.36f, 0.82f, Mathf.Sin(a) * 0.36f) }, new[] { 0.03f, 0.03f }, 5); }
            Pipe(shape, 2, new[] { new Vector3(-0.17f, 0.84f, 0f), new(-0.14f, 1.02f, 0f), new(0.14f, 1.02f, 0f), new(0.17f, 0.84f, 0f) }, new[] { 0.035f, 0.035f, 0.035f, 0.035f }, 6);
            return shape.Build();
        }

        // Something wrapped in red cloth and tied with gold, half a metre across.
        static Mesh Parcel()
        {
            var shape = new Shape(2);
            Blob(shape, 0, Vector3.zero, n => new Vector3(Mathf.Sign(n.x) * Mathf.Pow(Mathf.Abs(n.x), 0.6f) * 0.27f, Mathf.Sign(n.y) * Mathf.Pow(Mathf.Abs(n.y), 0.7f) * 0.2f, Mathf.Sign(n.z) * Mathf.Pow(Mathf.Abs(n.z), 0.6f) * 0.22f), 9, 14);
            for (int k = 0; k < 2; k++)
            {
                var rings = new List<Vector3[]>();
                for (int i = 0; i <= 20; i++)
                {
                    float a = i * Mathf.PI * 2f / 20f;
                    Vector3 mid = k == 0 ? new Vector3(0f, Mathf.Cos(a) * 0.205f, Mathf.Sin(a) * 0.23f) : new Vector3(Mathf.Sin(a) * 0.28f, Mathf.Cos(a) * 0.205f, 0f);
                    var ring = new Vector3[5];
                    for (int s = 0; s < 5; s++) { float b = s * Mathf.PI * 2f / 5f; ring[s] = mid * (1f + 0.1f * Mathf.Cos(b)) + (k == 0 ? Vector3.right : Vector3.forward) * (0.028f * Mathf.Sin(b)); }
                    rings.Add(ring);
                }
                shape.Tube(rings, _ => 1);
            }
            foreach (float x in new[] { -1f, 1f }) Blob(shape, 1, new Vector3(x * 0.075f, 0.25f, 0f), n => Quaternion.Euler(0f, 0f, x * -30f) * new Vector3(n.x * 0.085f, n.y * 0.05f, n.z * 0.03f), 6, 8);
            Blob(shape, 1, new Vector3(0f, 0.22f, 0f), n => n * 0.04f, 5, 6);
            return shape.Build();
        }

        // A lighthouse no taller than a man: a post, a cage and a hat.
        static Mesh Lamp()
        {
            var shape = new Shape(2);
            Pipe(shape, 0, new[] { new Vector3(0f, -0.2f, 0f), new(0f, 0.25f, 0f), new(0f, 0.35f, 0f), new(0f, 1.3f, 0f), new(0f, 1.5f, 0f) }, new[] { 0.55f, 0.5f, 0.2f, 0.16f, 0.4f }, 9);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Pipe(shape, 1, new[] { new Vector3(Mathf.Cos(a) * 0.36f, 1.5f, Mathf.Sin(a) * 0.36f), new(Mathf.Cos(a) * 0.36f, 2.2f, Mathf.Sin(a) * 0.36f) }, new[] { 0.035f, 0.035f }, 5); }
            Pipe(shape, 0, new[] { new Vector3(0f, 2.18f, 0f), new(0f, 2.28f, 0f), new(0f, 2.75f, 0f) }, new[] { 0.5f, 0.46f, 0.04f }, 9);
            return shape.Build();
        }
    }
}
