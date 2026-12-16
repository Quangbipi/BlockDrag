using System.Collections.Generic;
using Quang.Base;
using UnityEngine;

namespace Gameplay.BlockDrag
{
    /// <summary>
    /// Đăng ký vào <see cref="Locator.BoardSession"/> trong Awake để UI điều khiển ván chơi qua IBoardSessionService
    /// </summary>
    public class BlockSpawner : MonoBehaviour, IBoardSessionService
    {
        [Header("Prefabs & References")]
        [Tooltip("Prefab ô vuông 1x1 chỉ gồm SpriteRenderer và BoxCollider2D")]
        public GameObject singleBlockPrefab;

        [Tooltip("Prefab rỗng có gắn sẵn script BlockShape")]
        public GameObject shapeContainerPrefab;

        [Tooltip("Tham chiếu BlockGrid để lấy cellSize và spacing thực tế")]
        public BlockGrid blockGrid;

        [Header("Shape Data Pool")]
        public List<BlockShapeData> availableShapes;

        [Tooltip("Trọng số shape và tham số độ khó. Để trống → dùng mặc định (trọng số đều)")]
        [SerializeField] private SpawnConfigSO spawnConfig;

        [Header("Spawn Position – Screen Percentages")]
        [Tooltip("Khoảng cách từ cạnh dưới màn hình, tính theo % chiều cao (0 = sát đáy, 1 = đỉnh)")]
        [SerializeField, Range(0f, 1f)]
        private float bottomOffsetPercent = 0.12f;

        [Tooltip("Lề trái / phải, tính theo % chiều rộng màn hình (0 = sát mép, 0.5 = giữa màn)")]
        [SerializeField, Range(0f, 0.5f)]
        private float sideMarginPercent = 0.15f;

        [Header("Spawn Scale")]
        [Tooltip("Tỷ lệ thu nhỏ của khối khi nằm tại slot so với kích thước grid (1 = bằng grid, 0.5 = nhỏ bằng nửa)")]
        [SerializeField, Range(0.1f, 1f)]
        private float spawnScaleRatio = 0.6f;

        [Header("Touch Area")]
        [Tooltip("Chiều cao vùng chạm của mỗi slot, tính theo % chiều cao màn hình (rộng = khoảng cách giữa 2 slot)")]
        [SerializeField, Range(0.05f, 0.4f)]
        private float touchAreaHeightPercent = 0.16f;

        [Header("Camera")]
        [Tooltip("Camera dùng để tính toạ độ (nếu để trống sẽ tự lấy Camera.main)")]
        [SerializeField] private Camera targetCamera;

        [Header("Game Over Settings")]
        [Tooltip("Thời gian chờ (giây) trước khi kích hoạt Game Over để đợi animation phá hàng hoàn tất")]
        [SerializeField] private float gameOverDelay = 0.35f;

        [Header("Tutorial")]
        [Tooltip("Tutorial lần đầu vào gameplay (để trống = không có tutorial)")]
        [SerializeField] private TutorialController tutorial;

        // Events
        public event System.Action OnOutOfMoves;
        public event System.Action OnGameOver;
        public event System.Action OnRevived;
        public event System.Action OnGameRestarted;

        private const int SlotCount = 3;
        private Transform[] spawnSlots;
        private Vector2 touchAreaWorldSize;
        private bool isGameOver = false;
        // Hết nước đi, đang chờ UI quyết định hồi sinh hay thua hẳn
        private bool awaitingRevive;
        // Mỗi ván chỉ hồi sinh 1 lần
        private bool reviveUsed;
        private Coroutine gameOverRoutine;
        private BlockColorPaletteSO colorPalette;
        private bool paletteWarningLogged;
        private readonly List<BlockSkin> usedSkins = new List<BlockSkin>();

        private HandGenerator handGenerator;
        private SpawnSettings defaultSettings;
        private BlockBoard fallbackBoard;
        // HighScore chụp ở hand đầu tiên của ván: ScoreManager.HighScore cập nhật trực tiếp nên không dùng làm mốc được
        private int runBaselineHighScore;
        private bool baselineCaptured;

        public bool IsGameOver => isGameOver;
        public bool CanRevive => !reviveUsed;
        public bool IsTutorialActive => tutorial != null && tutorial.IsActive;

        private SpawnSettings Settings
        {
            get
            {
                if (spawnConfig != null) return spawnConfig.Settings;
                if (defaultSettings == null)
                {
                    defaultSettings = SpawnSettings.CreateDefault();
                    Debug.LogWarning("[BlockSpawner] Chưa gán SpawnConfigSO, dùng tham số sinh khối mặc định.");
                }
                return defaultSettings;
            }
        }

        private HandGenerator Generator => handGenerator ??= new HandGenerator(
            availableShapes, Settings, spawnConfig != null ? spawnConfig.Weights : null, new System.Random());

        private void Awake()
        {
            if (blockGrid == null)
            {
                blockGrid = FindObjectOfType<BlockGrid>();
            }

            Locator.BoardSession = this;
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(Locator.BoardSession, this))
            {
                Locator.BoardSession = null;
            }
        }

        private void OnEnable()
        {
            if (blockGrid != null)
            {
                blockGrid.OnShapePlaced -= HandleShapePlaced;
                blockGrid.OnShapePlaced += HandleShapePlaced;
            }
        }

        private void OnDisable()
        {
            if (blockGrid != null)
            {
                blockGrid.OnShapePlaced -= HandleShapePlaced;
            }
        }

        void Start()
        {
            if (blockGrid == null)
            {
                blockGrid = FindObjectOfType<BlockGrid>();
            }

            if (blockGrid != null)
            {
                blockGrid.OnShapePlaced -= HandleShapePlaced;
                blockGrid.OnShapePlaced += HandleShapePlaced;
            }

            // Đảm bảo grid đã tính cellSize trước khi spawn
            if (blockGrid != null && blockGrid.CellSize <= 0f)
            {
                blockGrid.CalculateGridParameters();
            }

            CreateSpawnSlots();
            baselineCaptured = false;
            if (tutorial != null && tutorial.ShouldRun())
            {
                // Chụp mốc HighScore ngay để hand thật đầu tiên tính độ khó với điểm đã có sau tutorial
                CaptureRunBaseline();
                tutorial.Begin();
            }
            else
            {
                SpawnNewHand();
            }
            CheckPlacementsAndGameOver();
        }

        private void HandleShapePlaced()
        {
            if (isGameOver) return;

            if (IsHandEmpty())
            {
                SpawnNewHand();
            }

            CheckPlacementsAndGameOver();
        }

        /// <summary>
        /// Kiểm tra xem cả 3 slot chờ đã đặt hết khối lên grid hay chưa
        /// </summary>
        public bool IsHandEmpty()
        {
            if (spawnSlots == null) return false;
            for (int i = 0; i < spawnSlots.Length; i++)
            {
                if (spawnSlots[i] != null && spawnSlots[i].childCount > 0)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Lấy danh sách toàn bộ các khối BlockShape hiện đang có trong các slot chờ
        /// </summary>
        public List<BlockShape> GetRemainingShapes()
        {
            List<BlockShape> list = new List<BlockShape>();
            if (spawnSlots == null) return list;

            for (int i = 0; i < spawnSlots.Length; i++)
            {
                if (spawnSlots[i] != null && spawnSlots[i].childCount > 0)
                {
                    BlockShape shape = spawnSlots[i].GetComponentInChildren<BlockShape>();
                    if (shape != null)
                    {
                        list.Add(shape);
                    }
                }
            }
            return list;
        }

        /// <summary>
        /// Đánh giá từng khối còn lại trong khay: làm mờ (dim) khối không thể đặt,
        /// và kích hoạt Game Over nếu không còn bất kỳ khối nào có thể đặt được.
        /// </summary>
        public bool CheckPlacementsAndGameOver()
        {
            if (isGameOver) return true;

            List<BlockShape> shapes = GetRemainingShapes();
            if (shapes.Count == 0) return false;

            int placeableCount = 0;
            for (int i = 0; i < shapes.Count; i++)
            {
                BlockShape shape = shapes[i];
                if (shape == null) continue;

                bool canPlace = blockGrid != null && blockGrid.CanShapeBePlacedAnywhere(shape);
                shape.SetDimmed(!canPlace);

                if (canPlace)
                {
                    placeableCount++;
                }
            }

            if (placeableCount == 0)
            {
                isGameOver = true;
                if (gameOverRoutine != null)
                {
                    StopCoroutine(gameOverRoutine);
                }
                gameOverRoutine = StartCoroutine(TriggerGameOverDelayed(gameOverDelay));
                return true;
            }

            return false;
        }

        private System.Collections.IEnumerator TriggerGameOverDelayed(float delay)
        {
            yield return new WaitForSeconds(delay);
            gameOverRoutine = null;
            awaitingRevive = true;
            OnOutOfMoves?.Invoke();
        }

        /// <summary>
        /// Bỏ qua / hết giờ hồi sinh: thua hẳn ván, bắn OnGameOver đúng 1 lần
        /// </summary>
        public void ConfirmGameOver()
        {
            if (!awaitingRevive) return;
            awaitingRevive = false;
            OnGameOver?.Invoke();
        }

        /// <summary>
        /// Hồi sinh: thay khay bằng 3 khối mới đảm bảo phá được hàng/cột rồi chơi tiếp (giữ nguyên điểm)
        /// </summary>
        public void Revive()
        {
            if (!awaitingRevive || reviveUsed) return;

            awaitingRevive = false;
            reviveUsed = true;
            isGameOver = false;

            ClearHand();
            SpawnHand(Generator.GenerateRevive(GetBoard(), SlotCount));

            OnRevived?.Invoke();
            CheckPlacementsAndGameOver();
        }

        /// <summary>
        /// Xóa toàn bộ khối còn sót lại trong các slot
        /// </summary>
        public void ClearHand()
        {
            if (spawnSlots == null) return;
            for (int i = 0; i < spawnSlots.Length; i++)
            {
                if (spawnSlots[i] != null)
                {
                    for (int c = spawnSlots[i].childCount - 1; c >= 0; c--)
                    {
                        Transform child = spawnSlots[i].GetChild(c);
                        child.SetParent(null); // Tách ngay lập tức để childCount của slot trở về 0 đồng bộ
    #if UNITY_EDITOR
                        if (!Application.isPlaying)
                        {
                            DestroyImmediate(child.gameObject);
                            continue;
                        }
    #endif
                        Destroy(child.gameObject);
                    }
                }
            }
        }

        /// <summary>
        /// Chơi lại ván mới: dọn sạch bàn cờ, xóa khay cũ và sinh đủ 3 khối mới
        /// </summary>
        public void RestartGame()
        {
            if (gameOverRoutine != null)
            {
                StopCoroutine(gameOverRoutine);
                gameOverRoutine = null;
            }

            isGameOver = false;
            awaitingRevive = false;
            reviveUsed = false;

            if (tutorial != null)
            {
                tutorial.Cancel();
            }

            if (blockGrid != null)
            {
                blockGrid.ResetBoard();
            }

            ClearHand();
            baselineCaptured = false;
            SpawnNewHand();
            CheckPlacementsAndGameOver();

            OnGameRestarted?.Invoke();
        }

        /// <summary>
        /// Tạo 3 Transform con làm slot, vị trí tính từ viewport Camera.
        /// </summary>
        private void CreateSpawnSlots()
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                Debug.LogError("[BlockSpawner] Không tìm thấy Camera!");
                return;
            }

            spawnSlots = new Transform[SlotCount];

            // Vùng chạm mỗi slot: rộng = khoảng cách 2 slot liền kề (không chồng nhau), cao theo % màn hình
            Vector3 worldMin = cam.ViewportToWorldPoint(new Vector3(0f, 0f, cam.nearClipPlane));
            Vector3 worldMax = cam.ViewportToWorldPoint(new Vector3(1f, 1f, cam.nearClipPlane));
            float worldWidth = worldMax.x - worldMin.x;
            float worldHeight = worldMax.y - worldMin.y;
            touchAreaWorldSize = new Vector2(
                worldWidth * (1f - 2f * sideMarginPercent) / (SlotCount - 1),
                worldHeight * touchAreaHeightPercent
            );

            for (int i = 0; i < SlotCount; i++)
            {
                // Chia đều khoảng từ sideMarginPercent → (1 - sideMarginPercent)
                float viewportX = Mathf.Lerp(sideMarginPercent, 1f - sideMarginPercent, i / (float)(SlotCount - 1));
                float viewportY = bottomOffsetPercent;

                Vector3 worldPos = cam.ViewportToWorldPoint(new Vector3(viewportX, viewportY, cam.nearClipPlane));
                worldPos.z = 0f;

                GameObject slotObj = new GameObject($"SpawnSlot_{i}");
                slotObj.transform.SetParent(transform);
                slotObj.transform.position = worldPos;

                spawnSlots[i] = slotObj.transform;
            }
        }

        public void SpawnNewHand()
        {
            if (spawnSlots == null) return;

            // Khối còn trên tay tham gia chống trùng hình và kiểm tra đặt hết
            List<ShapeVariant> inHand = new List<ShapeVariant>();
            int emptyCount = 0;
            for (int i = 0; i < spawnSlots.Length; i++)
            {
                BlockShape existing = spawnSlots[i].childCount > 0 ? spawnSlots[i].GetComponentInChildren<BlockShape>() : null;
                if (spawnSlots[i].childCount == 0)
                {
                    emptyCount++;
                }
                else if (existing != null && existing.shapeData != null)
                {
                    inHand.Add(new ShapeVariant(existing.shapeData, existing.CurrentRotation));
                }
            }

            if (emptyCount == 0) return;

            EvaluateRunState(out float difficulty, out bool belowRecord);
            List<ShapeVariant> hand = Generator.Generate(GetBoard(), emptyCount, difficulty, inHand, belowRecord);
            if (hand.Count < emptyCount)
            {
                Debug.LogWarning("[BlockSpawner] availableShapes không đủ hình khác nhau để lấp khay.");
            }

            SpawnHand(hand);
        }

        /// <summary>
        /// Đặt lần lượt các variant vào slot trống, chọn skin không trùng màu khối đang có trên tay
        /// </summary>
        private void SpawnHand(List<ShapeVariant> hand)
        {
            if (spawnSlots == null || hand == null) return;

            // Gom màu các khối còn trên tay để khối mới không trùng màu
            usedSkins.Clear();
            for (int i = 0; i < spawnSlots.Length; i++)
            {
                BlockShape existing = spawnSlots[i].childCount > 0 ? spawnSlots[i].GetComponentInChildren<BlockShape>() : null;
                if (existing != null)
                {
                    usedSkins.Add(existing.Skin);
                }
            }

            List<Transform> emptySlots = new List<Transform>();
            for (int i = 0; i < spawnSlots.Length; i++)
            {
                if (spawnSlots[i].childCount == 0)
                {
                    emptySlots.Add(spawnSlots[i]);
                }
            }

            for (int i = 0; i < emptySlots.Count && i < hand.Count; i++)
            {
                SpawnShapeAt(emptySlots[i], hand[i]);
            }
        }

        private BlockBoard GetBoard()
        {
            if (blockGrid != null) return blockGrid.Board;
            return fallbackBoard ??= new BlockBoard(8, 8);
        }

        /// <summary>
        /// Độ khó 0..1 và trạng thái chưa vượt kỷ lục, so với HighScore chụp đầu ván.
        /// Hand đầu tiên của ván tính với điểm 0 (khi Restart, ScoreManager chỉ reset điểm sau khi hand mới đã sinh).
        /// </summary>
        private void EvaluateRunState(out float difficulty, out bool belowRecord)
        {
            difficulty = 0f;
            belowRecord = true;

            IScoreService score = Locator.Score;
            if (score == null) return;

            int currentScore = score.CurrentScore;
            if (!baselineCaptured)
            {
                CaptureRunBaseline();
                currentScore = 0;
            }

            difficulty = DifficultyCurve.Evaluate(currentScore, runBaselineHighScore, Settings);
            belowRecord = DifficultyCurve.IsBelowRecord(currentScore, runBaselineHighScore, Settings);
        }

        /// <summary>
        /// Chụp HighScore đầu ván làm mốc độ khó
        /// </summary>
        private void CaptureRunBaseline()
        {
            IScoreService score = Locator.Score;
            if (score == null) return;
            runBaselineHighScore = score.HighScore;
            baselineCaptured = true;
        }

        /// <summary>
        /// Tutorial: sinh đúng 1 khối vào slot giữa (khay phải đang trống). Trả về khối vừa sinh.
        /// </summary>
        public BlockShape SpawnTutorialShape(BlockShapeData data)
        {
            if (spawnSlots == null || data == null) return null;

            Transform slot = spawnSlots[SlotCount / 2];
            if (slot.childCount > 0) return null;

            usedSkins.Clear();
            return SpawnShapeAt(slot, new ShapeVariant(data, BlockRotation.Rot_0));
        }

        /// <summary>
        /// Skin ngẫu nhiên từ palette (dùng cho block lấp sẵn của tutorial), không trùng skin đang dùng trên tay
        /// </summary>
        public BlockSkin PickRandomSkin()
        {
            return PickSkin(null);
        }

        private BlockShape SpawnShapeAt(Transform slot, ShapeVariant variant)
        {
            BlockShapeData shapeData = variant.Data;

            // Tạo khung chứa hình khối tại vị trí Slot
            GameObject newShapeObj = Instantiate(shapeContainerPrefab, slot.position, Quaternion.identity, slot);
            BlockShape shapeComp = newShapeObj.GetComponent<BlockShape>();

            // Lấy cellSize thật từ grid (giống Block Blast: luôn tạo đúng kích thước grid)
            float gridCellSize = blockGrid != null ? blockGrid.CellSize : 0f;

            // Đồng bộ spacing của BlockShape với grid để khi scale lên khớp hoàn hảo
            if (shapeComp != null && blockGrid != null)
            {
                shapeComp.spacing = blockGrid.Spacing;
            }

            // Khởi tạo các ô gạch 1x1 với kích thước BẰNG grid (cellSize thật)
            if (shapeComp != null)
            {
                BlockSkin skin = PickSkin(shapeData);
                usedSkins.Add(skin);
                shapeComp.Initialize(shapeData, singleBlockPrefab, variant.Rotation, gridCellSize, skin);
            }

            // Thu nhỏ container bằng localScale → hiển thị nhỏ tại slot chờ
            // Khi drag sẽ DOScale về Vector3.one → khớp hoàn hảo với grid
            newShapeObj.transform.localScale = Vector3.one * spawnScaleRatio;

            if (shapeComp != null)
            {
                shapeComp.SetTouchArea(touchAreaWorldSize, spawnScaleRatio);
            }

            // Ghi nhận toạ độ gốc và tỷ lệ gốc (scale nhỏ) cho BlockDragHandler
            // dragScale = 1 vì block đã được tạo đúng kích thước grid,
            // chỉ cần scale container về Vector3.one là khớp
            BlockDragHandler dragHandler = newShapeObj.GetComponent<BlockDragHandler>();
            if (dragHandler != null)
            {
                dragHandler.BlockGrid = blockGrid;
                dragHandler.SetOrigin(newShapeObj.transform.position, newShapeObj.transform.localScale);
                dragHandler.DragScale = 1f;
            }

            return shapeComp;
        }

        /// <summary>
        /// Lấy skin (sprite hoặc màu) random từ palette trong DataManager, không trùng các skin đã dùng trên tay.
        /// Không có palette → dùng màu mặc định của BlockShapeData.
        /// </summary>
        private BlockSkin PickSkin(BlockShapeData data)
        {
            if (colorPalette == null)
            {
                colorPalette = Locator.Data?.GetSOData<BlockColorPaletteSO>();
            }

            if (colorPalette != null && colorPalette.TryGetRandomSkin(usedSkins, out BlockSkin skin))
            {
                return skin;
            }

            if (!paletteWarningLogged)
            {
                paletteWarningLogged = true;
                Debug.LogWarning("[BlockSpawner] Chưa có BlockColorPaletteSO (hoặc list rỗng) trong DataManager, dùng màu của BlockShapeData.");
            }
            return BlockSkin.FromColor(data != null ? data.shapeColor : Color.white);
        }
    }
}
