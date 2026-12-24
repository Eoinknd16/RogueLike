using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Pip's pieces before he was a gun, and where each is jointed on him.</summary>
    [Serializable]
    public class LoosePipLook
    {
        public GameObject body, hood, eye, lid, armLeft, armRight, tail, seed;
        public Vector3 eyeAt = new(0f, 0.6f, 0.27f);
        [Tooltip("The left one; the right is mirrored.")]
        public Vector3 armAt = new(0.2f, 0.27f, 0.3f);
        public Vector3 tailAt = new(0f, 0.28f, -0.43f);
        public Vector3 seedAt = new(0f, 0.285f, 0.535f);
        [Tooltip("Seconds between blinks.")]
        public Vector2 blinkEvery = new(1.6f, 4.5f);
        [Min(0.02f)] public float blinkSeconds = 0.16f;
        [Tooltip("How far the eye turns in its socket, degrees.")]
        [Min(0)] public float eyeTurn = 26f;

        public bool IsSet => body != null && eye != null;
    }

    /// <summary>
    /// Pip as a creature: he breathes, blinks, looks where he's told, wags when he's pleased, and shakes when he's
    /// frightened. Whoever owns him moves the whole of him; this only does what he does by himself. Runs on real time,
    /// because the operating room is frozen.
    /// </summary>
    public sealed class LoosePip : MonoBehaviour
    {
        LoosePipLook look;
        Transform body, eye, lid, armL, armR, tail, seed;
        float blinkIn = 1f, blink = 1f, lidNow = -70f, wag, dartIn;
        Vector2 gaze, dart;

        /// <summary>A place in the world he's looking at. Null: he looks about.</summary>
        public Vector3? LookAt { get; set; }
        /// <summary>0 content, 1 terrified.</summary>
        public float Fear { get; set; }
        /// <summary>0 to 1: how hard he wags.</summary>
        public float Pleased { get; set; }
        /// <summary>He's still got his seed.</summary>
        public bool HasSeed { set { if (seed != null) seed.gameObject.SetActive(value); } }

        /// <summary>Puts him together under a parent, facing its +Z with his feet at its origin.</summary>
        public static LoosePip Build(LoosePipLook look, MaterialFactory mats, Transform parent)
        {
            var pip = new GameObject("Loose Pip").AddComponent<LoosePip>();
            pip.transform.SetParent(parent, false);
            pip.look = look;
            Transform Piece(GameObject prefab, Transform under, Vector3 at)
            {
                var joint = new GameObject(prefab != null ? prefab.name : "Missing").transform;
                joint.SetParent(under, false);
                joint.localPosition = at;
                if (prefab != null) mats.Convert(new PrefabModel { prefab = prefab, scale = 1f }.Spawn(joint, "Model"));
                return joint;
            }
            pip.body = Piece(look.body, pip.transform, Vector3.zero);
            Piece(look.hood, pip.body, look.eyeAt);
            pip.eye = Piece(look.eye, pip.body, look.eyeAt);
            pip.lid = Piece(look.lid, pip.body, look.eyeAt);
            pip.armL = Piece(look.armLeft, pip.body, look.armAt);
            pip.armR = Piece(look.armRight, pip.body, new Vector3(-look.armAt.x, look.armAt.y, look.armAt.z));
            pip.tail = Piece(look.tail, pip.body, look.tailAt);
            pip.seed = Piece(look.seed, pip.body, look.seedAt);
            return pip;
        }

        /// <summary>For a drawing of him: looking at whoever's drawing, wide awake.</summary>
        public void Pose()
        {
            lid.localRotation = Quaternion.Euler(-50f, 0f, 0f);
            tail.localRotation = Quaternion.Euler(-6f, 18f, 0f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime, time = Time.unscaledTime;
            if (look == null || dt <= 0f) return;

            // Breathing, or shaking.
            float breath = Mathf.Sin(time * Mathf.Lerp(2.2f, 9f, Fear)), shake = Fear * Fear;
            body.localScale = new Vector3(1f + 0.014f * breath, 1f - 0.012f * breath - 0.05f * Fear, 1f + 0.01f * breath);
            body.localPosition = new Vector3(Mathf.Sin(time * 47f), Mathf.Abs(Mathf.Sin(time * 53f)), Mathf.Sin(time * 41f)) * (0.006f * shake);
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 1.4f) * 1.5f * (1f - Fear));

            // The eye: on something, with little darts, or wandering.
            if ((dartIn -= dt) <= 0f)
            {
                dartIn = UnityEngine.Random.Range(0.4f, 1.8f) * Mathf.Lerp(1f, 0.3f, Fear);
                dart = UnityEngine.Random.insideUnitCircle * (LookAt.HasValue ? Mathf.Lerp(3f, 9f, Fear) : look.eyeTurn);
            }
            Vector2 want = dart;
            if (LookAt is { } at)
            {
                Vector3 local = body.InverseTransformPoint(at) - look.eyeAt;
                if (local.sqrMagnitude > 1e-4f)
                    want += new Vector2(Mathf.Atan2(local.x, Mathf.Max(0.05f, local.z)) * Mathf.Rad2Deg, Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg);
            }
            want = Vector2.ClampMagnitude(want, look.eyeTurn);
            gaze = Vector2.Lerp(gaze, want, 1f - Mathf.Exp(-22f * dt));
            eye.localRotation = Quaternion.Euler(-gaze.y, gaze.x, 0f);

            // Blinks: often when he's calm, hardly at all when he's afraid.
            if ((blinkIn -= dt) <= 0f)
            {
                blinkIn = UnityEngine.Random.Range(look.blinkEvery.x, look.blinkEvery.y) * (1f + Fear);
                blink = 0f;
            }
            blink += dt / look.blinkSeconds;
            float shut = blink < 1f ? Mathf.Sin(blink * Mathf.PI) : 0f;
            // Content, the lid hangs a little. Frightened, it's gone.
            float rest = Mathf.Lerp(-38f, -75f, Mathf.Max(Fear, Pleased * 0.5f));
            lidNow = Mathf.Lerp(lidNow, rest, 1f - Mathf.Exp(-8f * dt));
            lid.localRotation = Quaternion.Euler(Mathf.Lerp(lidNow, 84f, shut), 0f, 0f);

            wag += dt * Mathf.Lerp(2.2f, 17f, Pleased);
            tail.localRotation = Quaternion.Euler(-6f + 5f * Mathf.Sin(time * 1.7f) + 24f * Fear, Mathf.Sin(wag) * Mathf.Lerp(7f, 26f, Pleased), Mathf.Sin(wag * 0.5f) * 5f);

            // Fidgeting with the seed, or both hands clutched to him.
            float turn = Mathf.Sin(time * 2.6f) * 5f * (1f - Fear), up = -12f * Fear + Mathf.Sin(time * 1.9f) * 2f;
            armL.localRotation = Quaternion.Euler(up + turn, 0f, 0f);
            armR.localRotation = Quaternion.Euler(up - turn, 0f, 0f);
            seed.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 2.6f) * 26f, Mathf.Sin(time * 1.3f) * 7f);
            seed.localPosition = look.seedAt + Vector3.up * (0.012f * Mathf.Sin(time * 2.6f) + 0.035f * Fear);
        }
    }
}
