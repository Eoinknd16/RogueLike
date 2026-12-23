using NUnit.Framework;
using Roguelike.EditorTools;

namespace Roguelike.Tests
{
    public class BuildReadyTests
    {
        [Test]
        public void ABuildWouldLookLikeTheEditor() => Assert.IsNull(BuildReady.Wrong(), "Missing from a build. Run Roguelike > Get Ready For A Build");
    }
}
