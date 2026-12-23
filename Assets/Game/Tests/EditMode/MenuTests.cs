using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    public class MenuTests
    {
        [Test]
        public void PointingAtARowIsNoticedInThePassThatPicksIt()
        {
            // Unity goes through every menu twice a frame. The first pass can't pick anything, so it mustn't use the movement up.
            Vector2 last = default, row = new(300f, 200f), next = new(300f, 260f);
            Assert.IsFalse(GameMenu.Moved(EventType.Layout, row, ref last));
            Assert.IsTrue(GameMenu.Moved(EventType.Repaint, row, ref last));
            Assert.IsFalse(GameMenu.Moved(EventType.Layout, row, ref last));
            Assert.IsFalse(GameMenu.Moved(EventType.Repaint, row, ref last), "Lying still, it leaves the choice to the keys");
            Assert.IsFalse(GameMenu.Moved(EventType.Layout, next, ref last));
            Assert.IsTrue(GameMenu.Moved(EventType.Repaint, next, ref last));
        }
    }
}
