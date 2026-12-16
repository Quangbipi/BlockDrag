using NUnit.Framework;
using UI;

namespace Tests.EditMode
{
    public class GameplayCanvasBgColorTests
    {
        [Test]
        public void NextBgColorIndex_DuringTutorial_KeepsIndex()
        {
            Assert.AreEqual(0, GameplayCanvas.NextBgColorIndex(0, 5, true));
        }

        [Test]
        public void NextBgColorIndex_NormalPlay_Advances()
        {
            Assert.AreEqual(1, GameplayCanvas.NextBgColorIndex(0, 5, false));
        }

        [Test]
        public void NextBgColorIndex_AtLast_WrapsToZero()
        {
            Assert.AreEqual(0, GameplayCanvas.NextBgColorIndex(4, 5, false));
        }

        [Test]
        public void NextBgColorIndex_NoColors_ReturnsZero()
        {
            Assert.AreEqual(0, GameplayCanvas.NextBgColorIndex(3, 0, false));
        }
    }
}
