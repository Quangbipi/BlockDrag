using NUnit.Framework;
using Quang.Base;
using Gameplay.BlockDrag;

namespace Tests.EditMode
{
    public class TutorialGateTests
    {
        [Test]
        public void ShouldRun_NewPlayer_True()
        {
            Assert.IsTrue(TutorialGate.ShouldRun(false, 0));
        }

        [Test]
        public void ShouldRun_WhenDone_False()
        {
            Assert.IsFalse(TutorialGate.ShouldRun(true, 0));
        }

        [Test]
        public void ShouldRun_WhenHasHighScore_False()
        {
            Assert.IsFalse(TutorialGate.ShouldRun(false, 120));
        }

        [Test]
        public void ResetProgress_ClearsDoneAndHighScore()
        {
            var data = new GameData { tutorialDone = true, highScore = 500 };

            TutorialGate.ResetProgress(data);

            Assert.IsFalse(data.tutorialDone);
            Assert.AreEqual(0, data.highScore);
        }

        [Test]
        public void ResetProgress_ThenShouldRun_True()
        {
            var data = new GameData { tutorialDone = true, highScore = 500 };

            TutorialGate.ResetProgress(data);

            Assert.IsTrue(TutorialGate.ShouldRun(data.tutorialDone, data.highScore));
        }

        [Test]
        public void ResetProgress_Null_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => TutorialGate.ResetProgress(null));
        }
    }
}
