using UnityEngine;

namespace Roguelike
{
    /// <summary>What's added to a creature's own animation while something's happening to it that the horde knows nothing about.</summary>
    public struct PetPose
    {
        /// <summary>Off the ground, in its own radii.</summary>
        public float lift;
        /// <summary>Degrees, in its own frame.</summary>
        public float pitch, twist, roll;
        /// <summary>Added to its width and its height: 0 is as it was.</summary>
        public float wide, tall;
        /// <summary>0 to 1, for its eyes and claws: shut, wide open, reared up, snapping.</summary>
        public float shut, startle, windup, bite;
        /// <summary>It turns over about its middle, not its feet.</summary>
        public bool over;
    }

    /// <summary>How each kind of creature takes to being petted. Sums only: it starts and ends exactly as it was.</summary>
    public static class Petting
    {
        const float Whole = Mathf.PI * 2f;

        /// <param name="u">0 to 1 through it.</param>
        /// <param name="t">Seconds into it, for what shivers at its own speed.</param>
        public static PetPose Pose(PetReaction kind, float u, float t)
        {
            var p = new PetPose();
            if (u <= 0f || u >= 1f) return p;
            // In and out, so nothing jumps.
            float e = Mathf.SmoothStep(0f, 1f, u / 0.14f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.16f);
            switch (kind)
            {
                case PetReaction.Lean:
                    p.shut = e;
                    p.roll = (15f + 4f * Mathf.Sin(t * 3.4f)) * e;
                    p.pitch = -7f * e;
                    p.tall = 0.018f * Mathf.Sin(t * 52f) * e;                      // purring
                    p.lift = 0.06f * Mathf.Abs(Mathf.Sin(t * 17f)) * Step(u, 0.45f, 0.8f);   // the foot's going
                    break;
                case PetReaction.Shake:
                {
                    float up = Mathf.Sin(u * Whole * 3f);
                    p.pitch = 10f * up * e;
                    p.lift = 0.16f * Mathf.Abs(up) * e;
                    p.bite = 0.75f * Mathf.Max(0f, up) * e;
                    break;
                }
                case PetReaction.Puff:
                {
                    float full = Mathf.SmoothStep(0f, 1f, u / 0.32f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.68f) / 0.24f));
                    p.wide = p.tall = 0.5f * full;
                    p.startle = full;
                    p.lift = 1.3f * full + 0.2f * Mathf.Sin(t * 3f) * full;
                    p.roll = 9f * Mathf.Sin(t * 2.6f) * full;
                    // Down again, going round and round.
                    float down = Mathf.Clamp01((u - 0.68f) / 0.24f);
                    p.twist = 1080f * (down * (2f - down)) * (down < 1f ? 1f : 0f);
                    p.roll += 24f * Mathf.Sin(down * Mathf.PI) * Mathf.Sin(t * 19f);
                    break;
                }
                case PetReaction.Hide:
                {
                    float deep = Mathf.SmoothStep(0f, 1f, u / 0.08f) * (1f - 0.42f * Step(u, 0.55f, 0.76f)) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.82f) / 0.12f));
                    p.tall = -0.36f * deep;
                    p.wide = 0.08f * deep;
                    p.shut = deep;
                    p.startle = Step(u, 0.86f, 0.99f);
                    p.twist = 12f * Mathf.Sin(t * 5f) * Step(u, 0.55f, 0.76f);
                    break;
                }
                case PetReaction.Fizz:
                {
                    float worse = u < 0.6f ? Mathf.Pow(u / 0.6f, 1.6f) : Mathf.Clamp01((0.65f - u) / 0.05f), phew = Step(u, 0.62f, 0.97f);
                    p.roll = 8f * Mathf.Sin(t * 47f) * worse;
                    p.twist = 6f * Mathf.Sin(t * 31f) * worse;
                    p.wide = p.tall = 0.2f * worse;
                    p.startle = worse;
                    p.tall -= 0.17f * phew;
                    p.wide += 0.07f * phew;
                    p.shut = phew;
                    break;
                }
                case PetReaction.Twirl:
                {
                    float turn = Mathf.SmoothStep(0f, 1f, (u - 0.08f) / 0.78f);
                    p.twist = turn < 1f ? 1080f * turn : 0f;
                    p.lift = 0.22f * Mathf.Abs(Mathf.Sin(u * Whole * 2f)) * e;
                    p.roll = 8f * e;
                    p.shut = 0.8f * e;
                    break;
                }
                case PetReaction.Zap:
                {
                    float beat = Mathf.Sin(u * Whole * 4f);
                    p.tall = 0.2f * beat * e;
                    p.wide = -0.12f * beat * e;
                    p.lift = 0.55f * Mathf.Sin(u * Mathf.PI) * e;
                    p.startle = Step(u, 0.4f, 0.75f);
                    p.roll = 10f * Mathf.Sin(t * 4.3f) * e;
                    break;
                }
                case PetReaction.Preen:
                {
                    float bow = Step(u, 0.72f, 0.99f), fluff = e * (1f - bow);
                    p.wide = 0.3f * fluff;
                    p.tall = 0.1f * fluff;
                    p.roll = 13f * Mathf.Sin(t * 26f) * Step(u, 0.2f, 0.62f);
                    p.pitch = 34f * bow;
                    p.shut = Mathf.Max(0.7f * fluff, bow);
                    break;
                }
                case PetReaction.Belly:
                {
                    float over = Mathf.SmoothStep(0f, 1f, (u - 0.06f) / 0.16f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.8f) / 0.14f));
                    p.over = true;
                    p.roll = 180f * over + 13f * Mathf.Sin(t * 9f) * Step(u, 0.24f, 0.78f);
                    p.pitch = 7f * Mathf.Sin(t * 13f) * Step(u, 0.24f, 0.78f);
                    p.lift = 0.5f * Mathf.Sin(over * Mathf.PI);
                    p.shut = over;
                    break;
                }
                case PetReaction.Prick:
                {
                    float hops = Mathf.Abs(Mathf.Sin(u * Whole * 1.5f));
                    p.lift = 1.1f * hops * e;
                    p.tall = (0.16f * hops - 0.12f * (1f - hops)) * e;
                    p.wide = -0.4f * p.tall;
                    p.shut = 0.9f * e * hops;
                    p.twist = 16f * Mathf.Sin(u * Whole * 3f) * e;
                    break;
                }
                case PetReaction.Peek:
                    p.twist = 48f * Mathf.Sin((u - 0.3f) * Whole * 1.2f) * Step(u, 0.28f, 0.84f);
                    p.startle = Step(u, 0.3f, 0.7f);
                    p.tall = 0.12f * e;
                    break;
                case PetReaction.Pretend:
                    p.windup = 0.62f * Step(u, 0.34f, 0.7f);
                    p.twist = 5f * Mathf.Sin(t * 7f) * Step(u, 0.72f, 0.82f);
                    break;
            }
            return p;
        }

        /// <summary>How far down in the sand something that lives there is while somebody's knocking, 0 to 1.</summary>
        public static float Under(float u) => 1f - 0.86f * Step(u, 0.12f, 0.95f);

        // Up from one place and down again by the other, smoothly, with a flat top.
        static float Step(float u, float from, float to)
        {
            float edge = (to - from) * 0.22f;
            return Mathf.SmoothStep(0f, 1f, (u - from) / edge) * Mathf.SmoothStep(0f, 1f, (to - u) / edge);
        }
    }
}
