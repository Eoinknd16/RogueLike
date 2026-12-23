using UnityEngine;

namespace Roguelike
{
    /// <summary>The healing flask, for the moment it's in somebody's hand: fat glass with something green in it, a cork's worth of neck and a strap. Its neck points up.</summary>
    public static class FlaskProp
    {
        static readonly Color Glass = new(0.3f, 0.86f, 0.38f), Strap = new(0.42f, 0.24f, 0.14f), Metal = new(0.95f, 0.74f, 0.32f);

        public static Transform Build(MaterialFactory mats, Transform parent)
        {
            var flask = new GameObject("Flask").transform;
            flask.SetParent(parent, false);
            void Piece(PrimitiveType shape, Color color, Vector3 at, Vector3 size, Material look)
            {
                var go = mats.Primitive(shape, color, flask, shape.ToString(), keepCollider: false);
                go.transform.localPosition = at;
                go.transform.localScale = size;
                go.GetComponent<Renderer>().sharedMaterial = look;
            }
            Piece(PrimitiveType.Sphere, Glass, Vector3.zero, new Vector3(0.25f, 0.24f, 0.19f), mats.Shiny(Glass, 0.5f, 0.12f));
            Piece(PrimitiveType.Cylinder, Strap, Vector3.zero, new Vector3(0.262f, 0.022f, 0.202f), mats.Furniture(Strap));
            Piece(PrimitiveType.Cylinder, Metal, new Vector3(0f, 0.135f, 0f), new Vector3(0.09f, 0.045f, 0.09f), mats.Furniture(Metal));
            Piece(PrimitiveType.Cylinder, Metal, new Vector3(0f, 0.185f, 0f), new Vector3(0.12f, 0.014f, 0.12f), mats.Furniture(Metal));
            flask.gameObject.SetActive(false);
            return flask;
        }
    }
}
