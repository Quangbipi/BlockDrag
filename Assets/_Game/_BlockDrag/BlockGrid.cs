using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Gameplay.BlockDrag
{
    public class BlockGrid : MonoBehaviour
    {
        [Header("Grid Dimensions")]
        [Tooltip("Số lượng cột")]
        [SerializeField] protected int maxColumn = 8;
        [Tooltip("Số lượng hàng")]
        [SerializeField] protected int maxRow = 8;

        [Header("Spacing & Margins")]
        [Tooltip("Khoảng cách giữa các phần tử trong grid (World Units)")]
        [SerializeField] protected float spacing = 0.05f;
        [Tooltip("Tỷ lệ cách đều lề trái/phải màn hình (mặc định 0.1 tương ứng 10%)")]
        [Range(0f, 0.4f)]
        [SerializeField] protected float marginPercent = 0.1f;
        [Tooltip("Lề trái/phải khi chạy trên tablet / iPad")]
        [Range(0f, 0.4f)]
        [SerializeField] protected float tabletMarginPercent = 0.2f;
        [Tooltip("Tỷ lệ cạnh ngắn/cạnh dài màn hình từ ngưỡng này trở lên được coi là tablet (điện thoại ≤ 0.56, iPad ≈ 0.75)")]
        [Range(0.5f, 1f)]
        [SerializeField] protected float tabletAspectThreshold = 0.6f;
        [Header("Positioning & Offset")]
        [Tooltip("Nếu bật, tự động căn vị trí Grid theo tỷ lệ màn hình Camera. Nếu tắt, giữ nguyên transform.position")]
        [SerializeField] protected bool centerOnCamera = true;
        [Tooltip("Tỷ lệ vị trí tâm Grid theo chiều ngang màn hình (0: Mép trái, 0.5: Giữa, 1: Mép phải)")]
        [Range(0f, 1f)]
        [SerializeField] protected float screenPositionX = 0.5f;
        [Tooltip("Tỷ lệ vị trí tâm Grid theo chiều dọc màn hình (0: Mép dưới, 0.5: Giữa, 0.6: Cách đáy 60%, 1: Mép trên)")]
        [Range(0f, 1f)]
        [SerializeField] protected float screenPositionY = 0.5f;

        [Header("Prefabs & References")]
        [Tooltip("Prefab ô nền vuông 1x1")]
        [SerializeField] protected GameObject cellPrefab;
        [Tooltip("Prefab ghost khi kéo khối. Để trống => dùng cellPrefab")]
        [SerializeField] protected GameObject indicatorCellPrefab;
        [Tooltip("Prefab khung board (SpriteRenderer Draw Mode = Sliced). Để trống => không vẽ khung")]
        [SerializeField] protected GameObject boardFramePrefab;
        [Tooltip("Độ dày viền khung mỗi cạnh, tính theo tỉ lệ cellSize")]
        [Range(0f, 1f)]
        [SerializeField] protected float framePaddingRatio = 0.12f;
        [Tooltip("Camera chính dùng để đo kích thước màn hình (nếu để trống sẽ tự lấy Camera.main)")]
        [SerializeField] protected Camera targetCamera;

        [Header("Indicator Settings")]
        [Tooltip("Độ trong suốt của Indicator khi kéo khối hợp lệ")]
        [Range(0f, 1f)]
        [SerializeField] protected float indicatorAlpha = 0.4f;
        [Tooltip("Sorting Order của Indicator (nên lớn hơn cell nền nhưng nhỏ hơn khối đang kéo)")]
        [SerializeField] protected int indicatorSortingOrder = 5;
        [Tooltip("Độ trong suốt của Indicator ở các ô nằm trong hàng/cột sắp bị phá")]
        [Range(0f, 1f)]
        [SerializeField] protected float clearPreviewGhostAlpha = 1f;

        [Header("Line Clearing Settings")]
        [Tooltip("Thời gian animation thu nhỏ khi phá hàng (giây)")]
        [SerializeField] protected float clearDuration = 0.25f;
        [Tooltip("Kiểu ease animation khi thu nhỏ phá hàng")]
        [SerializeField] protected Ease clearEase = Ease.InBack;

        // Events
        public event System.Action OnShapePlaced;
        public event System.Action<int> OnShapePlacedWithCount;
        public event System.Action<int, int, int> OnLinesCleared; // (rowsCleared, colsCleared, totalCellsCleared)
        public event System.Action<int, int, int, Vector3> OnLinesClearedWithPos; // (rowsCleared, colsCleared, totalCellsCleared, placedCenterPos)
        public event System.Action<Vector3> OnBoardCleared; // (boardCenterWorldPos) phá hàng xong bàn trống hoàn toàn (Perfect Clear)
        public event System.Action<IReadOnlyList<Vector2Int>> OnShapePlacedCells; // (placedCellCoords) toạ độ (row, col) các ô khối vừa chiếm
        public event System.Action<LineClearResult, BlockSkin> OnClearPreviewChanged; // (result, shapeSkin) result.HasLines == false => tắt preview

        public Vector3 LastPlacedCenterPosition { get; private set; }

        /// <summary>
        /// Bộ lọc vị trí đặt thêm vào luật board (vd. tutorial chỉ cho đặt ở ô mục tiêu). null = không lọc.
        /// Không ảnh hưởng CanShapeBePlacedAnywhere (kiểm tra game over).
        /// </summary>
        public System.Func<BlockShape, Vector2Int, bool> PlacementFilter { get; set; }

        // Runtime variables
        protected GameObject[,] gridCells;
        protected GameObject[,] occupiedBlocks; // GameObject hiển thị tại mỗi ô; luật chiếm ô nằm ở board
        protected BlockBoard board;
        protected Transform indicatorRoot;
        protected GameObject boardFrame;
        protected readonly List<GameObject> indicatorPool = new List<GameObject>();
        protected LineClearResult clearPreview = LineClearResult.None;
        protected BlockSkin clearPreviewSkin;
        protected Sprite defaultIndicatorSprite; // sprite gốc của indicator, dùng lại khi khối ở chế độ màu
        // Cache vị trí đặt lần trước để không tính lại preview mỗi frame khi khối vẫn ở cùng ô
        protected BlockShape previewShape;
        protected Vector2Int previewBaseCoord;
        protected bool hasPreviewCache;
        protected float cellSize;
        protected float gridWidth;
        protected float gridHeight;

        public float CellSize => cellSize;
        public float GridWidth => gridWidth;
        public float GridHeight => gridHeight;
        public int MaxColumn => maxColumn;
        public int MaxRow => maxRow;
        public float Spacing => spacing;

        /// <summary>
        /// Các hàng/cột sẽ bị phá nếu thả khối đang kéo tại vị trí indicator hiện tại
        /// </summary>
        public LineClearResult ClearPreview => clearPreview;

        /// <summary>
        /// Luật bàn cờ (trạng thái ô, kiểm tra đặt khối, phá hàng). Tự tạo bàn trống nếu grid chưa sinh.
        /// </summary>
        public BlockBoard Board => board ??= new BlockBoard(Mathf.Max(1, maxRow), Mathf.Max(1, maxColumn));
        public Vector3 CellScale { get; protected set; } = Vector3.one;
        public bool CenterOnCamera
        {
            get => centerOnCamera;
            set
            {
                centerOnCamera = value;
                UpdateGridPosition();
            }
        }
        public float ScreenPositionX
        {
            get => screenPositionX;
            set
            {
                screenPositionX = Mathf.Clamp01(value);
                UpdateGridPosition();
            }
        }
        public float ScreenPositionY
        {
            get => screenPositionY;
            set
            {
                screenPositionY = Mathf.Clamp01(value);
                UpdateGridPosition();
            }
        }

        protected virtual void Awake()
        {
            int cols = Mathf.Max(1, maxColumn);
            int rows = Mathf.Max(1, maxRow);
            if (occupiedBlocks == null)
            {
                occupiedBlocks = new GameObject[rows, cols];
            }
            board ??= new BlockBoard(rows, cols);
        }

        protected virtual void Start()
        {
            EnsureGenerated();
        }

        /// <summary>
        /// Grid đã được sinh (ô nền + board) trong lần chạy này
        /// </summary>
        public bool IsGenerated { get; private set; }

        /// <summary>
        /// Sinh grid nếu chưa sinh. Dùng khi cần board sẵn sàng trước Start của grid (vd. tutorial lấp ô ở Start của spawner),
        /// tránh GenerateGrid ở Start xoá mất block đã đặt.
        /// </summary>
        public void EnsureGenerated()
        {
            if (!IsGenerated)
            {
                GenerateGrid();
            }
        }

        /// <summary>
        /// Tính toán các thông số kích thước ô và kích thước toàn grid dựa trên Camera
        /// </summary>
        public void CalculateGridParameters()
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[BlockGrid] Không tìm thấy Camera để tính kích thước màn hình! Sử dụng kích thước mặc định.");
                cellSize = 1f;
                gridWidth = maxColumn * cellSize + (maxColumn - 1) * spacing;
                gridHeight = maxRow * cellSize + (maxRow - 1) * spacing;
                return;
            }

            // Đo kích thước màn hình trong World Space
            float screenWorldHeight;
            float screenWorldWidth;

            if (cam.orthographic)
            {
                screenWorldHeight = cam.orthographicSize * 2f;
                screenWorldWidth = screenWorldHeight * cam.aspect;
            }
            else
            {
                float distance = Mathf.Abs(cam.transform.position.z - transform.position.z);
                screenWorldHeight = 2.0f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                screenWorldWidth = screenWorldHeight * cam.aspect;
            }

            // Vùng chiều ngang khả dụng sau khi trừ đi lề 2 bên (ví dụ 10% mỗi bên => khả dụng = 80%)
            float usableWidth = screenWorldWidth * Mathf.Clamp01(1f - 2f * GetEffectiveMarginPercent());

            int cols = Mathf.Max(1, maxColumn);
            int rows = Mathf.Max(1, maxRow);

            // Trừ tổng khoảng cách spacing giữa các cột để grid luôn nằm gọn trong 80% chiều ngang
            float totalSpacingX = (cols - 1) * spacing;
            cellSize = Mathf.Max(0.01f, (usableWidth - totalSpacingX) / cols);

            // Tổng kích thước của toàn bộ Grid
            gridWidth = cols * cellSize + totalSpacingX;
            gridHeight = rows * cellSize + (rows - 1) * spacing;

            // Cập nhật vị trí grid theo tỷ lệ màn hình Camera nếu được bật
            UpdateGridPosition();
        }

        /// <summary>
        /// True nếu tỷ lệ cạnh ngắn/cạnh dài của màn hình đạt ngưỡng tablet (không phụ thuộc hướng xoay)
        /// </summary>
        public static bool IsTabletAspect(float width, float height, float threshold)
        {
            float longSide = Mathf.Max(width, height);
            if (longSide <= 0f)
            {
                return false;
            }
            return Mathf.Min(width, height) / longSide >= threshold;
        }

        /// <summary>
        /// Margin thực tế: tablet dùng tabletMarginPercent, thiết bị khác dùng marginPercent
        /// </summary>
        protected float GetEffectiveMarginPercent()
        {
            return IsTabletAspect(Screen.width, Screen.height, tabletAspectThreshold) ? tabletMarginPercent : marginPercent;
        }

        /// <summary>
        /// Xoá và tái tạo toàn bộ lưới các ô
        /// </summary>
        [ContextMenu("Generate Grid")]
        public void GenerateGrid()
        {
            ClearGrid();
            CalculateGridParameters();

            int cols = Mathf.Max(1, maxColumn);
            int rows = Mathf.Max(1, maxRow);
            gridCells = new GameObject[rows, cols];
            occupiedBlocks = new GameObject[rows, cols];
            board = new BlockBoard(rows, cols);
            IsGenerated = true;
            EnsureIndicatorRoot();

            float step = cellSize + spacing;
            float startX = -gridWidth * 0.5f + cellSize * 0.5f;
            float startY = gridHeight * 0.5f - cellSize * 0.5f;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    // Tọa độ cục bộ: Hàng 0 ở trên cùng, cột 0 ở ngoài cùng bên trái
                    Vector3 localPos = new Vector3(startX + c * step, startY - r * step, 0f);

                    GameObject cellObj;
                    if (cellPrefab != null)
                    {
                        cellObj = Instantiate(cellPrefab, transform);
                    }
                    else
                    {
                        // Fallback tạo GameObject rỗng nếu chưa gán prefab
                        cellObj = new GameObject($"Cell_{r}_{c}");
                        cellObj.transform.SetParent(transform);
                    }

                    cellObj.name = $"Cell_{r}_{c}";
                    cellObj.transform.localPosition = localPos;

                    // Tự động scale ô theo kích thước cellSize đã tính
                    ApplyCellScale(cellObj, cellSize);

                    gridCells[r, c] = cellObj;
                }
            }

            CreateBoardFrame();
        }

        /// <summary>
        /// Kích thước khung board = kích thước grid + viền (cellSize * paddingRatio) mỗi cạnh
        /// </summary>
        public static Vector2 ComputeFrameSize(float gridWidth, float gridHeight, float cellSize, float paddingRatio)
        {
            float padding = 2f * cellSize * Mathf.Max(0f, paddingRatio);
            return new Vector2(gridWidth + padding, gridHeight + padding);
        }

        /// <summary>
        /// Tạo khung bo góc nằm sau các ô nền, co giãn theo kích thước grid
        /// </summary>
        private void CreateBoardFrame()
        {
            if (boardFramePrefab == null) return;

            boardFrame = Instantiate(boardFramePrefab, transform);
            boardFrame.name = "BoardFrame";
            boardFrame.transform.localPosition = Vector3.zero;
            boardFrame.transform.localScale = Vector3.one;

            var sr = boardFrame.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = ComputeFrameSize(gridWidth, gridHeight, cellSize, framePaddingRatio);
            }
        }

        /// <summary>
        /// Căn chỉnh scale của ô dựa vào sprite.bounds.size của SpriteRenderer
        /// </summary>
        public void ApplyCellScale(GameObject cellObj, float targetSize)
        {
            ApplyScale(cellObj, targetSize);
            if (cellObj != null)
            {
                CellScale = cellObj.transform.localScale;
            }
        }

        /// <summary>
        /// Hàm tiện ích căn chỉnh scale của một GameObject chứa SpriteRenderer theo targetSize
        /// </summary>
        public static void ApplyScale(GameObject targetObj, float targetSize)
        {
            if (targetObj == null || targetSize <= 0f) return;

            var spriteRenderer = targetObj.GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && spriteRenderer.sprite != null)
            {
                Vector2 spriteSize = spriteRenderer.sprite.bounds.size;
                float scaleX = spriteSize.x > 0f ? (targetSize / spriteSize.x) : 1f;
                float scaleY = spriteSize.y > 0f ? (targetSize / spriteSize.y) : 1f;
                targetObj.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            }
            else
            {
                targetObj.transform.localScale = new Vector3(targetSize, targetSize, 1f);
            }
        }

        /// <summary>
        /// Xóa toàn bộ các ô trong grid
        /// </summary>
        [ContextMenu("Clear Grid")]
        public void ClearGrid()
        {
            SetClearPreview(LineClearResult.None, default);

            if (occupiedBlocks != null)
            {
                for (int r = 0; r < occupiedBlocks.GetLength(0); r++)
                {
                    for (int c = 0; c < occupiedBlocks.GetLength(1); c++)
                    {
                        if (occupiedBlocks[r, c] != null)
                        {
                            DestroySafely(occupiedBlocks[r, c]);
                        }
                    }
                }
                occupiedBlocks = null;
            }
            board = null;

            if (gridCells != null)
            {
                for (int r = 0; r < gridCells.GetLength(0); r++)
                {
                    for (int c = 0; c < gridCells.GetLength(1); c++)
                    {
                        if (gridCells[r, c] != null)
                        {
                            DestroySafely(gridCells[r, c]);
                        }
                    }
                }
                gridCells = null;
            }

            if (indicatorPool != null)
            {
                for (int i = 0; i < indicatorPool.Count; i++)
                {
                    if (indicatorPool[i] != null)
                    {
                        DestroySafely(indicatorPool[i]);
                    }
                }
                indicatorPool.Clear();
            }

            // Khung board là child của grid nên được xoá cùng các child còn sót bên dưới
            boardFrame = null;

            // Xóa bất kỳ child nào còn sót lại
            List<GameObject> toDestroy = new List<GameObject>();
            foreach (Transform child in transform)
            {
                toDestroy.Add(child.gameObject);
            }

            for (int i = toDestroy.Count - 1; i >= 0; i--)
            {
                DestroySafely(toDestroy[i]);
            }
        }

        /// <summary>
        /// Xóa toàn bộ các khối gạch đang chiếm chỗ trên Grid khi chơi lại (Replay), giữ nguyên các ô nền Grid
        /// </summary>
        [ContextMenu("Reset Board")]
        public void ResetBoard()
        {
            HideIndicator();
            board?.Clear();

            if (occupiedBlocks != null)
            {
                int rows = occupiedBlocks.GetLength(0);
                int cols = occupiedBlocks.GetLength(1);
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        if (occupiedBlocks[r, c] != null)
                        {
                            DestroySafely(occupiedBlocks[r, c]);
                            occupiedBlocks[r, c] = null;
                        }
                    }
                }
            }
        }

        private void DestroySafely(GameObject obj)
        {
            if (obj == null) return;
    #if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                DestroyImmediate(obj);
                return;
            }
    #endif
            Destroy(obj);
        }

        /// <summary>
        /// Kiểm tra ô (row, col) đã có block gạch hay chưa
        /// </summary>
        public bool IsCellOccupied(int row, int col)
        {
            return board != null && board.IsOccupied(row, col);
        }

        /// <summary>
        /// Tính toán toạ độ gốc (baseRow, baseCol) của khối shape trên grid dựa trên vị trí con trỏ chuột / khối đang kéo
        /// </summary>
        public bool TryGetPlacementCoordinate(BlockShape shape, Vector3 shapeWorldPos, out Vector2Int baseCoord)
        {
            baseCoord = Vector2Int.zero;
            if (shape == null || gridWidth <= 0f || gridHeight <= 0f) return false;

            int shapeRows = shape.RowsCount;
            int shapeCols = shape.ColumnsCount;
            if (shapeRows <= 0 || shapeCols <= 0) return false;

            float step = cellSize + spacing;
            float startX = -gridWidth * 0.5f + cellSize * 0.5f;
            float startY = gridHeight * 0.5f - cellSize * 0.5f;

            Vector3 shapeLocalPos = transform.InverseTransformPoint(shapeWorldPos);

            float continuousCol = (shapeLocalPos.x - startX) / step - (shapeCols - 1) * 0.5f;
            float continuousRow = (startY - shapeLocalPos.y) / step - (shapeRows - 1) * 0.5f;

            int baseCol = Mathf.RoundToInt(continuousCol);
            int baseRow = Mathf.RoundToInt(continuousRow);

            baseCoord = new Vector2Int(baseRow, baseCol);
            return true;
        }

        /// <summary>
        /// Kiểm tra xem toàn bộ các ô của shape khi đặt tại baseCoord có hợp lệ (trong bounds & không bị trùng ô đã có)
        /// </summary>
        public bool CanPlaceShape(BlockShape shape, Vector2Int baseCoord)
        {
            return Board.CanPlace(shape, baseCoord)
                && (PlacementFilter == null || PlacementFilter(shape, baseCoord));
        }

        /// <summary>
        /// Lấp sẵn các ô bằng block tĩnh (vd. bàn tutorial): đăng ký vào board, không bắn event, không phá hàng.
        /// Bỏ qua ô ngoài bàn hoặc đã bị chiếm.
        /// </summary>
        public void PlaceStaticBlocks(IReadOnlyList<Vector2Int> cells, GameObject blockPrefab, System.Func<BlockSkin> skinPicker)
        {
            if (cells == null || blockPrefab == null) return;

            if (occupiedBlocks == null)
            {
                occupiedBlocks = new GameObject[Mathf.Max(1, maxRow), Mathf.Max(1, maxColumn)];
            }

            for (int i = 0; i < cells.Count; i++)
            {
                int r = cells[i].x;
                int c = cells[i].y;
                if (!Board.IsInside(r, c) || Board.IsOccupied(r, c)) continue;

                GameObject blockObj = Instantiate(blockPrefab, transform);
                blockObj.transform.position = GetCellWorldPosition(r, c);

                var sr = blockObj.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    // Đổi sprite trước khi scale vì scale tính theo sprite.bounds
                    BlockSkin skin = skinPicker != null ? skinPicker() : BlockSkin.FromColor(Color.white);
                    if (skin.HasSprite)
                    {
                        sr.sprite = skin.sprite;
                        sr.color = Color.white;
                    }
                    else
                    {
                        sr.color = skin.color;
                    }
                    sr.sortingOrder = 2;
                }

                ApplyScale(blockObj, cellSize);

                var col = blockObj.GetComponent<Collider2D>();
                if (col != null)
                {
                    col.enabled = false;
                }

                occupiedBlocks[r, c] = blockObj;
                Board.SetOccupied(r, c, true);
            }
        }

        /// <summary>
        /// Kiểm tra xem khối shape này có thể đặt vào bất kỳ vị trí nào trên grid hay không (dùng check GameOver)
        /// </summary>
        public bool CanShapeBePlacedAnywhere(BlockShape shape)
        {
            return Board.CanPlaceAnywhere(shape);
        }

        /// <summary>
        /// Cập nhật hiển thị indicator khi kéo khối gạch.
        /// Nếu vị trí hợp lệ: hiện preview indicator mờ.
        /// Nếu vị trí không hợp lệ (ngoài grid hoặc trùng ô đã có gạch): ẩn hoàn toàn indicator.
        /// Bỏ qua khi shape và ô đặt không đổi so với lần gọi trước (không tính lại, không sinh rác GC).
        /// </summary>
        public void UpdateDragIndicator(BlockShape shape, Vector3 shapeWorldPos)
        {
            if (shape == null)
            {
                HideIndicator();
                return;
            }

            if (TryGetPlacementCoordinate(shape, shapeWorldPos, out Vector2Int baseCoord))
            {
                if (CanPlaceShape(shape, baseCoord))
                {
                    if (hasPreviewCache && previewShape == shape && previewBaseCoord == baseCoord) return;

                    SetClearPreview(Board.FindLinesCompletedBy(shape, baseCoord), GetShapeSkin(shape));
                    ShowIndicator(shape, baseCoord);
                    previewShape = shape;
                    previewBaseCoord = baseCoord;
                    hasPreviewCache = true;
                    return;
                }
            }

            // Ngoài grid hoặc đã có block chiếm chỗ -> Không hiện indicator
            HideIndicator();
        }

        /// <summary>
        /// Hiển thị ghost indicator tại các ô mục tiêu
        /// </summary>
        public void ShowIndicator(BlockShape shape, Vector2Int baseCoord)
        {
            // Gọi trực tiếp từ ngoài có thể đổi ghost => lần UpdateDragIndicator kế tiếp phải vẽ lại
            hasPreviewCache = false;

            if (shape == null)
            {
                HideIndicator();
                return;
            }

            EnsureIndicatorRoot();

            int rows = shape.RowsCount;
            int cols = shape.ColumnsCount;
            int neededCount = 0;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (shape.HasBlockAt(r, c))
                    {
                        neededCount++;
                    }
                }
            }

            while (indicatorPool.Count < neededCount)
            {
                indicatorPool.Add(CreateIndicatorCell());
            }

            BlockSkin skin = GetShapeSkin(shape);
            // Chế độ sprite: ghost dùng sprite của khối (tint trắng), chế độ màu: tint sprite gốc
            Sprite ghostSprite = skin.HasSprite ? skin.sprite : defaultIndicatorSprite;
            Color ghostColor = skin.HasSprite ? Color.white : skin.color;
            ghostColor.a = indicatorAlpha;
            Color previewGhostColor = ghostColor;
            previewGhostColor.a = clearPreviewGhostAlpha;
            bool hasPreview = clearPreview.HasLines;

            int indicatorIdx = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (shape.HasBlockAt(r, c))
                    {
                        int targetR = baseCoord.x + r;
                        int targetC = baseCoord.y + c;

                        GameObject indObj = indicatorPool[indicatorIdx];
                        indObj.transform.position = GetCellWorldPosition(targetR, targetC);

                        var sr = indObj.GetComponent<SpriteRenderer>();
                        if (sr != null)
                        {
                            sr.sprite = ghostSprite;
                            bool inPreviewLine = hasPreview && IsInClearPreview(targetR, targetC);
                            sr.color = inPreviewLine ? previewGhostColor : ghostColor;
                            sr.sortingOrder = indicatorSortingOrder;
                        }
                        // Scale theo sprite đang gán (sprite khối có thể khác kích thước sprite ô)
                        ApplyScale(indObj, cellSize);

                        indObj.SetActive(true);
                        indicatorIdx++;
                    }
                }
            }

            for (int i = indicatorIdx; i < indicatorPool.Count; i++)
            {
                indicatorPool[i].SetActive(false);
            }
        }

        /// <summary>
        /// Ẩn toàn bộ indicator preview
        /// </summary>
        public void HideIndicator()
        {
            SetClearPreview(LineClearResult.None, default);
            HideIndicatorCells();
        }

        private void HideIndicatorCells()
        {
            hasPreviewCache = false;
            previewShape = null;

            if (indicatorPool == null) return;
            for (int i = 0; i < indicatorPool.Count; i++)
            {
                if (indicatorPool[i] != null)
                {
                    indicatorPool[i].SetActive(false);
                }
            }
        }

        private static BlockSkin GetShapeSkin(BlockShape shape)
        {
            return shape != null ? shape.Skin : BlockSkin.FromColor(Color.white);
        }

        private bool IsInClearPreview(int row, int col)
        {
            for (int i = 0; i < clearPreview.Rows.Count; i++)
            {
                if (clearPreview.Rows[i] == row) return true;
            }
            for (int i = 0; i < clearPreview.Columns.Count; i++)
            {
                if (clearPreview.Columns[i] == col) return true;
            }
            return false;
        }

        /// <summary>
        /// Cập nhật preview hàng/cột sắp phá, chỉ phát OnClearPreviewChanged khi tập hàng/cột hoặc skin thay đổi
        /// </summary>
        protected void SetClearPreview(LineClearResult result, BlockSkin skin)
        {
            if (!result.HasLines && !clearPreview.HasLines) return;

            if (result.HasLines && clearPreview.HasLines
                && skin.SameAs(clearPreviewSkin)
                && skin.color == clearPreviewSkin.color
                && SameIndices(result.Rows, clearPreview.Rows)
                && SameIndices(result.Columns, clearPreview.Columns))
            {
                return;
            }

            clearPreview = result.HasLines ? result : LineClearResult.None;
            clearPreviewSkin = skin;
            OnClearPreviewChanged?.Invoke(clearPreview, skin);
        }

        private static bool SameIndices(IReadOnlyList<int> a, IReadOnlyList<int> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private void EnsureIndicatorRoot()
        {
            if (indicatorRoot == null)
            {
                var existing = transform.Find("IndicatorRoot");
                if (existing != null)
                {
                    indicatorRoot = existing;
                }
                else
                {
                    GameObject rootObj = new GameObject("IndicatorRoot");
                    rootObj.transform.SetParent(transform);
                    rootObj.transform.localPosition = Vector3.zero;
                    rootObj.transform.localScale = Vector3.one;
                    indicatorRoot = rootObj.transform;
                }
            }
        }

        private GameObject CreateIndicatorCell()
        {
            GameObject obj;
            GameObject prefab = indicatorCellPrefab != null ? indicatorCellPrefab : cellPrefab;
            if (prefab != null)
            {
                obj = Instantiate(prefab, indicatorRoot);
            }
            else
            {
                obj = new GameObject("IndicatorCell");
                obj.transform.SetParent(indicatorRoot);
                obj.AddComponent<SpriteRenderer>();
            }

            obj.name = "IndicatorCell";

            // Tắt mọi collider trên indicator cell để tránh chặn raycast
            var colliders = obj.GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }

            var indicatorRenderer = obj.GetComponent<SpriteRenderer>();
            if (defaultIndicatorSprite == null && indicatorRenderer != null)
            {
                defaultIndicatorSprite = indicatorRenderer.sprite;
            }

            ApplyCellScale(obj, cellSize);
            obj.SetActive(false);
            return obj;
        }

        /// <summary>
        /// Thử xếp khối shape lên grid tại toạ độ world chuột thả ra.
        /// Trả về true nếu đặt thành công, false nếu không thể đặt.
        /// </summary>
        public bool TryPlaceShape(BlockShape shape, Vector3 shapeWorldPos)
        {
            // Giữ preview (màu hàng sắp phá) tới sau khi phá hàng để block vỡ ra đúng màu khối vừa thả
            HideIndicatorCells();

            if (shape == null
                || !TryGetPlacementCoordinate(shape, shapeWorldPos, out Vector2Int baseCoord)
                || !CanPlaceShape(shape, baseCoord))
            {
                SetClearPreview(LineClearResult.None, default);
                return false;
            }

            if (occupiedBlocks == null)
            {
                occupiedBlocks = new GameObject[maxRow, maxColumn];
            }

            int rows = shape.RowsCount;
            int cols = shape.ColumnsCount;

            int placedBlockCount = 0;
            List<Vector2Int> placedCells = new List<Vector2Int>();
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (shape.HasBlockAt(r, c))
                    {
                        placedBlockCount++;
                        int targetR = baseCoord.x + r;
                        int targetC = baseCoord.y + c;
                        placedCells.Add(new Vector2Int(targetR, targetC));

                        GameObject blockObj = shape.GetBlockAt(r, c);
                        if (blockObj != null)
                        {
                            // Chuyển block sang làm con của Grid
                            blockObj.transform.SetParent(transform);
                            blockObj.transform.position = GetCellWorldPosition(targetR, targetC);
                            // Scale theo sprite của chính block (sprite khối có thể khác kích thước sprite ô)
                            ApplyScale(blockObj, cellSize);

                            var sr = blockObj.GetComponent<SpriteRenderer>();
                            if (sr != null)
                            {
                                sr.sortingOrder = 2; // Nằm trên ô nền background
                            }

                            // Vô hiệu hóa collider để không còn bị raycast kéo lại
                            var col = blockObj.GetComponent<Collider2D>();
                            if (col != null)
                            {
                                col.enabled = false;
                            }

                            occupiedBlocks[targetR, targetC] = blockObj;
                            Board.SetOccupied(targetR, targetC, true);
                        }
                    }
                }
            }

            // Hủy khối shape cha và tách khỏi slot ngay lập tức
            shape.transform.SetParent(null);
            Destroy(shape.gameObject);

            // Lưu tâm hình học của khối vừa đặt
            LastPlacedCenterPosition = CalculateCellsCenterPosition(placedCells);

            // Báo danh sách ô vừa đặt (trước khi phá hàng để toạ độ ô vẫn hợp lệ)
            OnShapePlacedCells?.Invoke(placedCells);

            // Kiểm tra và phá hủy các hàng ngang / cột dọc đã lấp đầy
            CheckAndClearLines();
            SetClearPreview(LineClearResult.None, default);

            // Bắn sự kiện đặt khối thành công
            OnShapePlaced?.Invoke();
            OnShapePlacedWithCount?.Invoke(placedBlockCount);

            return true;
        }

        /// <summary>
        /// Quét và phá hủy các hàng ngang hoặc cột dọc đã được lấp đầy (Block Blast Line Clear)
        /// </summary>
        public void CheckAndClearLines()
        {
            LineClearResult result = Board.ClearFullLines();
            if (!result.HasLines) return;

            foreach (Vector2Int cell in result.Cells)
            {
                if (occupiedBlocks == null) break;

                GameObject blockObj = occupiedBlocks[cell.x, cell.y];
                occupiedBlocks[cell.x, cell.y] = null; // Trả cell về rỗng ngay lập tức

                if (blockObj != null)
                {
                    AnimateAndDestroyBlock(blockObj);
                }
            }

            OnLinesCleared?.Invoke(result.Rows.Count, result.Columns.Count, result.Cells.Count);
            OnLinesClearedWithPos?.Invoke(result.Rows.Count, result.Columns.Count, result.Cells.Count, LastPlacedCenterPosition);

            if (Board.OccupiedCount == 0)
            {
                OnBoardCleared?.Invoke(BoardCenterPosition);
            }
        }

        /// <summary>
        /// Tâm bàn cờ trong world space
        /// </summary>
        public Vector3 BoardCenterPosition =>
            (GetCellWorldPosition(0, 0) + GetCellWorldPosition(Board.Rows - 1, Board.Columns - 1)) * 0.5f;

        /// <summary>
        /// Tính tâm hình học thế giới từ danh sách toạ độ các ô trên Grid
        /// </summary>
        public Vector3 CalculateCellsCenterPosition(IReadOnlyList<Vector2Int> cellCoords)
        {
            if (cellCoords == null || cellCoords.Count == 0) return transform.position;
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < cellCoords.Count; i++)
            {
                sum += GetCellWorldPosition(cellCoords[i].x, cellCoords[i].y);
            }
            return sum / cellCoords.Count;
        }

        private void AnimateAndDestroyBlock(GameObject blockObj)
        {
            if (blockObj == null) return;

            var sr = blockObj.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.DOFade(0f, clearDuration).SetEase(Ease.InQuad);
            }

            blockObj.transform.DOScale(Vector3.zero, clearDuration)
                .SetEase(clearEase)
                .OnComplete(() =>
                {
                    if (blockObj != null)
                    {
                        Destroy(blockObj);
                    }
                });
        }

        /// <summary>
        /// Lấy GameObject ô tại vị trí (hàng, cột)
        /// </summary>
        public GameObject GetCell(int row, int col)
        {
            if (gridCells == null) return null;
            if (row < 0 || row >= gridCells.GetLength(0) || col < 0 || col >= gridCells.GetLength(1))
                return null;

            return gridCells[row, col];
        }

        /// <summary>
        /// Lấy GameObject block đang chiếm ô (hàng, cột), null nếu ô trống hoặc ngoài grid
        /// </summary>
        public GameObject GetOccupiedBlock(int row, int col)
        {
            if (occupiedBlocks == null) return null;
            if (row < 0 || row >= occupiedBlocks.GetLength(0) || col < 0 || col >= occupiedBlocks.GetLength(1))
                return null;

            return occupiedBlocks[row, col];
        }

        /// <summary>
        /// Lấy toạ độ World Space của tâm ô tại vị trí (hàng, cột)
        /// </summary>
        public Vector3 GetCellWorldPosition(int row, int col)
        {
            GameObject cell = GetCell(row, col);
            if (cell != null)
            {
                return cell.transform.position;
            }

            // Nếu chưa sinh GameObject, tính toán toạ độ lý thuyết
            float step = cellSize + spacing;
            float startX = -gridWidth * 0.5f + cellSize * 0.5f;
            float startY = gridHeight * 0.5f - cellSize * 0.5f;
            Vector3 localPos = new Vector3(startX + col * step, startY - row * step, 0f);
            return transform.TransformPoint(localPos);
        }

        /// <summary>
        /// Chuyển đổi từ toạ độ World Space sang chỉ số ô (hàng, cột) gần nhất trong Grid
        /// </summary>
        public Vector2Int? GetGridCoordinateFromWorldPos(Vector3 worldPos)
        {
            if (gridWidth <= 0f || gridHeight <= 0f) return null;

            Vector3 localPos = transform.InverseTransformPoint(worldPos);

            float halfW = gridWidth * 0.5f;
            float halfH = gridHeight * 0.5f;

            // Nằm ngoài phạm vi bao của Grid
            if (localPos.x < -halfW || localPos.x > halfW || localPos.y < -halfH || localPos.y > halfH)
            {
                return null;
            }

            float step = cellSize + spacing;
            float startX = -gridWidth * 0.5f;
            float startY = gridHeight * 0.5f;

            int col = Mathf.FloorToInt((localPos.x - startX) / step);
            int row = Mathf.FloorToInt((startY - localPos.y) / step);

            col = Mathf.Clamp(col, 0, maxColumn - 1);
            row = Mathf.Clamp(row, 0, maxRow - 1);

            return new Vector2Int(row, col);
        }

        /// <summary>
        /// Cập nhật vị trí của Grid trên màn hình Camera dựa trên tỷ lệ Viewport (screenPositionX, screenPositionY)
        /// </summary>
        public void UpdateGridPosition()
        {
            if (!centerOnCamera) return;

            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null) return;

            Vector3 targetPos = cam.ViewportToWorldPoint(new Vector3(screenPositionX, screenPositionY, cam.nearClipPlane));
            targetPos.z = transform.position.z;
            transform.position = targetPos;
        }

    #if UNITY_EDITOR
        protected virtual void OnValidate()
        {
            screenPositionX = Mathf.Clamp01(screenPositionX);
            screenPositionY = Mathf.Clamp01(screenPositionY);
            marginPercent = Mathf.Clamp(marginPercent, 0f, 0.4f);
            tabletMarginPercent = Mathf.Clamp(tabletMarginPercent, 0f, 0.4f);
            tabletAspectThreshold = Mathf.Clamp(tabletAspectThreshold, 0.5f, 1f);

            if (centerOnCamera)
            {
                UpdateGridPosition();
            }
        }
    #endif

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(transform.position, new Vector3(gridWidth, gridHeight, 0.1f));
        }
    }
}
