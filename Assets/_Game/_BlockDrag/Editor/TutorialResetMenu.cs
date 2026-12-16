#if UNITY_EDITOR
using System;
using Quang.Base;
using Quang.Data.Persistence;
using UnityEditor;
using UnityEngine;

namespace Gameplay.BlockDrag.EditorTools
{
    /// <summary>
    /// Menu dev: reset save để chơi lại tutorial lần đầu (tutorialDone = false, highScore = 0)
    /// </summary>
    public static class TutorialResetMenu
    {
        [MenuItem("Tools/BlockDrag/Reset Tutorial")]
        public static void ResetTutorial()
        {
            try
            {
                // Đang Play: DataManager giữ GameData trong bộ nhớ và sẽ ghi đè file, nên sửa qua nó
                if (Application.isPlaying && Locator.Data != null)
                {
                    TutorialGate.ResetProgress(Locator.Data.GetData<GameData>());
                    Locator.Data.Save();
                    Debug.Log("[TutorialResetMenu] Đã reset tutorial (tutorialDone=false, highScore=0). Có hiệu lực ở lần Play sau.");
                    return;
                }

                // Edit mode: cùng đường Load/Save với DataManager
                PersistenceBootstrap.InstallDefault();
                GameData data = Database.Load<GameData>(GameData.SaveKey);
                TutorialGate.ResetProgress(data);
                Database.Save(data, GameData.SaveKey);
                Debug.Log("[TutorialResetMenu] Đã reset tutorial (tutorialDone=false, highScore=0).");
            }
            catch (Exception e)
            {
                Debug.LogError($"[TutorialResetMenu] Reset tutorial thất bại: {e}");
            }
        }
    }
}
#endif
