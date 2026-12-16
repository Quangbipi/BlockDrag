using System;
using Quang.Base;
using UnityEngine;

namespace Gameplay.BlockDrag
{
    /// <summary>
    /// Tutorial lần đầu vào gameplay: bàn lấp sẵn hình dấu cộng chừa ô 2x2 ở giữa, khay chỉ có 1 khối 2x2,
    /// bàn tay hướng dẫn kéo vào ô trống. Đặt xong → đánh dấu GameData.tutorialDone, spawner tự sinh 3 khối như thường.
    /// BlockSpawner.Start gọi ShouldRun()/Begin().
    /// </summary>
    [AddComponentMenu("Gameplay/Tutorial Controller")]
    public class TutorialController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Để trống sẽ tự tìm trong scene")]
        [SerializeField] private BlockGrid blockGrid;
        [Tooltip("Để trống sẽ tự tìm trong scene")]
        [SerializeField] private BlockSpawner blockSpawner;
        [SerializeField] private TutorialHandPointer handPointer;
        [Tooltip("Input kéo khối: bàn tay chỉ chạy khi input bật (đã vào gameplay). Để trống sẽ tự tìm trong scene")]
        [SerializeField] private BlockDragInput dragInput;
        [Tooltip("Khối duy nhất trong khay lúc tutorial (Block_Square 2x2)")]
        [SerializeField] private BlockShapeData tutorialShape;

#if UNITY_EDITOR
        [Header("Debug (Editor only)")]
        [Tooltip("Luôn chạy tutorial khi Play trong Editor, bỏ qua save")]
        [SerializeField] private bool forceTutorialInEditor;
#endif

        public event Action OnTutorialCompleted;

        public bool IsActive { get; private set; }

        private TutorialBoardLayout layout;
        private BlockDragHandler shapeDragHandler;
        private Vector3 handFrom;
        private Vector3 handTo;
        private bool handStarted;

        // Không có BlockDragInput thì chạy bàn tay ngay như cũ
        private bool CanShowHand => dragInput == null || dragInput.IsInputEnabled;

        private bool ForceRun
        {
            get
            {
#if UNITY_EDITOR
                return forceTutorialInEditor;
#else
                return false;
#endif
            }
        }

        private void Awake()
        {
            if (blockGrid == null)
            {
                blockGrid = FindObjectOfType<BlockGrid>();
            }
            if (blockSpawner == null)
            {
                blockSpawner = FindObjectOfType<BlockSpawner>();
            }
            if (dragInput == null)
            {
                dragInput = FindObjectOfType<BlockDragInput>();
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        /// <summary>
        /// Có chạy tutorial không. Người chơi cũ (đã có HighScore) được đánh dấu xong luôn.
        /// </summary>
        public bool ShouldRun()
        {
            if (tutorialShape == null || blockGrid == null || blockSpawner == null)
            {
                Debug.LogWarning("[TutorialController] Thiếu tutorialShape / BlockGrid / BlockSpawner, bỏ qua tutorial.");
                return false;
            }

            if (ForceRun) return true;

            GameData data = Locator.Data?.GetData<GameData>();
            if (data == null)
            {
                Debug.LogWarning("[TutorialController] Chưa có DataManager (chạy thẳng GameScene?), bỏ qua tutorial.");
                return false;
            }

            if (!data.tutorialDone && data.highScore > 0)
            {
                data.tutorialDone = true;
                Locator.Data.Save();
            }

            return TutorialGate.ShouldRun(data.tutorialDone, data.highScore);
        }

        /// <summary>
        /// Dựng bàn tutorial, sinh khối 2x2 ở slot giữa; bàn tay hướng dẫn chạy khi người chơi vào gameplay (input kéo khối bật)
        /// </summary>
        public void Begin()
        {
            if (IsActive) return;

            // Spawner.Start có thể chạy trước BlockGrid.Start: sinh grid ngay để GenerateGrid sau đó không xoá ô lấp sẵn
            blockGrid.EnsureGenerated();

            // Sinh khối trước để palette tránh màu khối 2x2 khi lấp sẵn
            BlockShape shape = blockSpawner.SpawnTutorialShape(tutorialShape);
            if (shape == null)
            {
                Debug.LogWarning("[TutorialController] Không sinh được khối tutorial.");
                return;
            }

            layout = new TutorialBoardLayout(blockGrid.MaxRow, blockGrid.MaxColumn);
            blockGrid.PlaceStaticBlocks(layout.PrefilledCells, blockSpawner.singleBlockPrefab, blockSpawner.PickRandomSkin);
            blockGrid.PlacementFilter = IsTargetPlacement;

            IsActive = true;

            shapeDragHandler = shape.GetComponent<BlockDragHandler>();
            if (shapeDragHandler != null)
            {
                shapeDragHandler.OnBeginDragEvent += HandleBeginDrag;
                shapeDragHandler.OnEndDragEvent += HandleEndDrag;
            }

            // OnShapePlacedWithCount bắn cuối cùng (sau khi ScoreManager cộng điểm đặt khối)
            blockGrid.OnShapePlacedWithCount += HandleShapePlaced;

            if (dragInput != null)
            {
                dragInput.OnInputEnabledChanged += HandleInputEnabledChanged;
            }

            handFrom = shape.transform.position;
            handTo = blockGrid.CalculateCellsCenterPosition(layout.TargetCells);
            TryShowHand();
        }

        /// <summary>
        /// Chạy bàn tay (lần đầu Play, các lần sau Resume) khi người chơi đang ở gameplay
        /// </summary>
        private void TryShowHand()
        {
            if (!IsActive || handPointer == null || !CanShowHand) return;

            if (handStarted)
            {
                handPointer.Resume();
            }
            else
            {
                handStarted = true;
                handPointer.Play(handFrom, handTo, blockGrid.CellSize);
            }
        }

        private void HandleInputEnabledChanged(bool enabled)
        {
            if (!IsActive) return;

            if (enabled)
            {
                TryShowHand();
            }
            else if (handStarted && handPointer != null)
            {
                handPointer.Pause();
            }
        }

        /// <summary>
        /// Huỷ tutorial (vd. RestartGame) mà không đánh dấu hoàn thành
        /// </summary>
        public void Cancel()
        {
            if (!IsActive) return;
            Finish();
        }

        private bool IsTargetPlacement(BlockShape shape, Vector2Int baseCoord)
        {
            return layout != null && layout.IsTarget(baseCoord);
        }

        private void HandleBeginDrag(BlockDragHandler handler)
        {
            if (IsActive && handPointer != null)
            {
                handPointer.Pause();
            }
        }

        private void HandleEndDrag(BlockDragHandler handler)
        {
            // Thả trượt thì khối bay về khay → bàn tay chạy lại; thả trúng thì HandleShapePlaced dừng hẳn cùng frame
            TryShowHand();
        }

        private void HandleShapePlaced(int placedCount)
        {
            if (!IsActive) return;

            Finish();

            GameData data = Locator.Data?.GetData<GameData>();
            if (data != null)
            {
                data.tutorialDone = true;
                Locator.Data.Save();
            }

            OnTutorialCompleted?.Invoke();
        }

        private void Finish()
        {
            IsActive = false;
            handStarted = false;
            if (blockGrid != null)
            {
                blockGrid.PlacementFilter = null;
            }
            if (handPointer != null)
            {
                handPointer.Stop();
            }
            Unbind();
        }

        private void Unbind()
        {
            if (blockGrid != null)
            {
                blockGrid.OnShapePlacedWithCount -= HandleShapePlaced;
            }
            if (dragInput != null)
            {
                dragInput.OnInputEnabledChanged -= HandleInputEnabledChanged;
            }
            if (shapeDragHandler != null)
            {
                shapeDragHandler.OnBeginDragEvent -= HandleBeginDrag;
                shapeDragHandler.OnEndDragEvent -= HandleEndDrag;
                shapeDragHandler = null;
            }
        }
    }
}
