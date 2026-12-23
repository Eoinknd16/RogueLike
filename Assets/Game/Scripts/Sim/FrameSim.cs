using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What a gun frame does besides carrying parts.</summary>
    public enum FrameRule
    {
        None,
        /// <summary>Every so many shots, one does more damage.</summary>
        LuckySeed,
        /// <summary>Fires quicker for a while after a sprint.</summary>
        QuickDraw,
        /// <summary>Pip snaps at whatever gets right up to him, and stuns it.</summary>
        Snap,
    }

    /// <summary>The frame Pip is in, at work. Nothing happens with none (survival).</summary>
    public sealed class FrameSim
    {
        readonly HordeSim horde;
        GunFrame frame;
        int count;
        float sprinted, quickLeft, snapIn;

        /// <summary>The next shot is the lucky one.</summary>
        public bool Lucky => Rule == FrameRule.LuckySeed && count >= Mathf.Max(1, frame.ruleEvery) - 1;
        public bool Quick => quickLeft > 0f;
        public FrameRule Rule => frame != null ? frame.rule : FrameRule.None;
        /// <summary>Multipliers for the gun this step.</summary>
        public float Damage => Lucky ? frame.ruleAmount : 1f;
        public float FireRate => Quick ? frame.ruleAmount : 1f;

        /// <summary>A lucky shot left the gun.</summary>
        public event Action LuckyShot;
        /// <summary>A sprint paid off.</summary>
        public event Action Drew;
        /// <summary>Pip bit something here.</summary>
        public event Action<Vector3> Snapped;

        public FrameSim(HordeSim hordeSim) => horde = hordeSim;

        public void Use(GunFrame next)
        {
            if (frame == next) return;
            frame = next;
            count = 0;
            sprinted = quickLeft = snapIn = 0f;
        }

        /// <summary>The gun went off.</summary>
        public void Fired()
        {
            if (Rule != FrameRule.LuckySeed) return;
            if (Lucky) { count = 0; LuckyShot?.Invoke(); }
            else count++;
        }

        public void Tick(float dt, bool alive, bool sprinting, Vector3 muzzle)
        {
            if (Rule == FrameRule.None) return;
            quickLeft = Mathf.Max(0f, quickLeft - dt);
            if (Rule == FrameRule.QuickDraw)
            {
                // Half a second of sprinting counts, so tapping it doesn't.
                if (sprinting) sprinted += dt;
                else
                {
                    if (sprinted > 0.5f) { quickLeft = frame.ruleSeconds; Drew?.Invoke(); }
                    sprinted = 0f;
                }
            }
            if (Rule != FrameRule.Snap || !alive) return;
            snapIn -= dt;
            if (snapIn > 0f) return;
            int near = horde.FindNearest(muzzle, frame.ruleReach, awakeOnly: true);
            if (near < 0) return;
            snapIn = frame.ruleSeconds;
            Vector3 at = horde.Center(near);
            if (!horde.Damage(near, frame.ruleAmount, byPlayer: true)) horde.Stun(near, frame.ruleStun);
            Snapped?.Invoke(at);
        }
    }
}
