using Quang.Base;

namespace Gameplay.BlockDrag
{
    /// <summary>
    /// Điều kiện chạy tutorial: chưa xong và chưa từng có điểm (người chơi cũ cập nhật bản mới thì bỏ qua)
    /// </summary>
    public static class TutorialGate
    {
        public static bool ShouldRun(bool tutorialDone, int highScore)
        {
            return !tutorialDone && highScore <= 0;
        }

        /// <summary>
        /// Đặt lại tiến trình để tutorial chạy lại: tutorialDone = false, highScore = 0
        /// </summary>
        public static void ResetProgress(GameData data)
        {
            if (data == null) return;
            data.tutorialDone = false;
            data.highScore = 0;
        }
    }
}
