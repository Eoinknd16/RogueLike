using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    public class MenuTests
    {
        [Test]
        public void FullscreenIsAllOfTheMonitorAndAWindowFitsOnIt()
        {
            foreach (var monitor in new[] { new Vector2Int(2560, 1440), new Vector2Int(1920, 1080), new Vector2Int(3440, 1440), new Vector2Int(1366, 768), new Vector2Int(1280, 720) })
            {
                Assert.AreEqual(monitor, GameDisplay.SizeOn(monitor, true));
                var window = GameDisplay.SizeOn(monitor, false);
                Assert.That(window.x, Is.InRange(1280, monitor.x));
                Assert.That(window.y, Is.InRange(720, monitor.y));
            }
            Assert.AreEqual(new Vector2Int(1920, 1080), GameDisplay.SizeOn(new Vector2Int(2560, 1440), false));
        }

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
