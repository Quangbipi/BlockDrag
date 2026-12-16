# First-Play Tutorial — Implementation Plan

Ngày: 2026-12-16 · Design: [2026-12-16-first-play-tutorial-design.md](../designs/2026-12-16-first-play-tutorial-design.md) · Trạng thái: đã triển khai (2026-12-16)

Toàn bộ code nằm trong assembly `BlockDrag` (namespace `Gameplay.BlockDrag`), trừ field save nằm trong `Quang.Base` qua asmref. Kế hoạch không thêm `.asmdef` nào và không đổi chiều phụ thuộc giữa các module.

## Bước 1 — Field save

**Sửa** `Assets/_Game/_BlockDrag/Base/GameData.BlockDrag.cs`
- Thêm `public bool tutorialDone;`. Save cũ không có field này nên sẽ đọc ra `false`. Người chơi cũ được loại ra ở Bước 2 bằng điều kiện `highScore`.

## Bước 2 — Logic thuần C# (unit-test được)

**Tạo** `Assets/_Game/_BlockDrag/Tutorial/TutorialBoardLayout.cs`
- `public TutorialBoardLayout(int rows, int columns)`. Ném `ArgumentOutOfRangeException` nếu board nhỏ hơn 2x2.
- `Vector2Int TargetBase`: góc trên-trái của ô mục tiêu, `((rows-2)/2, (columns-2)/2)`. Với bàn 8x8 là `(3,3)`.
- `IReadOnlyList<Vector2Int> TargetCells`: 4 ô mục tiêu.
- `IReadOnlyList<Vector2Int> PrefilledCells`: mọi ô thuộc hàng `TargetBase.x`, `TargetBase.x+1` và cột `TargetBase.y`, `TargetBase.y+1`, trừ 4 ô mục tiêu. Với bàn 8x8 là 24 ô.
- `bool IsTarget(Vector2Int baseCoord)`: `baseCoord == TargetBase`.

**Tạo** `Assets/_Game/_BlockDrag/Tutorial/TutorialGate.cs` (static)
- `static bool ShouldRun(bool tutorialDone, int highScore)`: trả về `!tutorialDone && highScore <= 0`.

## Bước 3 — `BlockGrid`: ô lấp sẵn và bộ lọc vị trí

**Sửa** `Assets/_Game/_BlockDrag/BlockGrid.cs`
- Thêm `public Func<BlockShape, Vector2Int, bool> PlacementFilter { get; set; }`. Để `null` nghĩa là không lọc.
- `CanPlaceShape(shape, baseCoord)` đổi thành `Board.CanPlace(shape, baseCoord) && (PlacementFilter == null || PlacementFilter(shape, baseCoord))`.
  - Indicator, preview và `TryPlaceShape` đều đi qua hàm này, nên tự bị khoá theo.
  - `CanShapeBePlacedAnywhere` giữ nguyên (chỉ dựa vào board). Việc kiểm tra game over không bị ảnh hưởng.
- Thêm `public void PlaceStaticBlocks(IReadOnlyList<Vector2Int> cells, GameObject blockPrefab, Func<BlockSkin> skinPicker)`. Với mỗi ô trong bàn và chưa bị chiếm:
  - Instantiate prefab làm con của grid và đặt tại `GetCellWorldPosition`.
  - Gán sprite/màu theo skin, đúng cách `BlockShape.Initialize` đang làm.
  - Gọi `ApplyScale(obj, cellSize)`, đặt `sortingOrder = 2` và tắt `Collider2D`.
  - Ghi vào `occupiedBlocks[r,c]` và gọi `Board.SetOccupied`.
  - Không bắn event nào.

## Bước 4 — Hand pointer

**Tạo** `Assets/_Game/_BlockDrag/Tutorial/TutorialHandPointer.cs` (`[RequireComponent(typeof(SpriteRenderer))]`)
- Các field serialize:
  - Sprite: `idleSprite` (`hand_drag_white`), `pressSprite` (`hand_drag_white_press`).
  - Kích thước: `heightInCells = 1.6`, chiều cao bàn tay tính theo `cellSize`.
  - Vị trí: `fingerTipOffset` (Vector2, theo tỉ lệ kích thước sprite) để đầu ngón tay nằm đúng vào tâm khối.
  - `sortingOrder = 100`.
  - Thời lượng: `appear 0.25`, `press 0.15`, `move 0.9` (Ease.InOutSine), `release 0.15`, `fade 0.25`, `loopDelay 0.4`.
- `void Play(Vector3 from, Vector3 to, float cellSize)`: tính scale, rồi chạy `DOTween.Sequence` lặp vô hạn (`SetLoops(-1)`):
  1. Fade in tại `from`.
  2. Đổi sang `pressSprite` và scale còn 0.9.
  3. Di chuyển tới `to`.
  4. Đổi về `idleSprite` và scale 1.
  5. Fade out, chờ `loopDelay`.
- `void Pause()`: ẩn tạm và giữ sequence. `void Resume()`: chạy lại từ đầu. `void Stop()`: kill tween và tắt GameObject.
- Kill tween trong `OnDestroy`.

## Bước 5 — Controller

**Tạo** `Assets/_Game/_BlockDrag/Tutorial/TutorialController.cs`
- Field:
  - `[SerializeField] BlockGrid blockGrid`, `BlockSpawner blockSpawner`: tự tìm nếu để trống.
  - `TutorialHandPointer handPointer`.
  - `BlockShapeData tutorialShape`: gán `Block_Square.asset`.
  - `[SerializeField] bool forceTutorialInEditor`: chỉ có tác dụng dưới `#if UNITY_EDITOR`, để test mà không phải xoá save.
- `public event Action OnTutorialCompleted;` và `public bool IsActive { get; private set; }`.
- `public bool ShouldRun()`:
  - Lấy `GameData` qua `Locator.Data?.GetData<GameData>()`. Nếu `null` thì trả về `false` và log warning (trừ khi bật force).
  - Nếu `highScore > 0` và `!tutorialDone` thì đặt `tutorialDone = true` rồi lưu.
  - Trả về `TutorialGate.ShouldRun(...) || force`.
- `public void Begin()`, do `BlockSpawner.Start` gọi:
  1. Tạo `TutorialBoardLayout(blockGrid.MaxRow, blockGrid.MaxColumn)`.
  2. Gọi `blockGrid.PlaceStaticBlocks(layout.PrefilledCells, blockSpawner.singleBlockPrefab, blockSpawner.PickRandomSkin)`.
  3. Đặt `blockGrid.PlacementFilter = (s, c) => layout.IsTarget(c)`.
  4. Gọi `shape = blockSpawner.SpawnTutorialShape(tutorialShape)`. Subscribe `OnBeginDragEvent` (gọi `handPointer.Pause`) và `OnEndDragEvent` (gọi `handPointer.Resume` nếu vẫn `IsActive`) trên `BlockDragHandler` của khối.
  5. Gọi `handPointer.Play(shape.transform.position, tâm 4 ô mục tiêu (CalculateCellsCenterPosition), blockGrid.CellSize)`.
  6. Subscribe `blockGrid.OnShapePlaced` vào `Complete`. Đặt `IsActive = true`.
- `void Complete()`:
  - Bỏ qua nếu `!IsActive`.
  - Đặt `IsActive = false`, `PlacementFilter = null`, gọi `handPointer.Stop()` và unsubscribe.
  - Đặt `tutorialDone = true` rồi `Locator.Data.Save()`.
  - Bắn `OnTutorialCompleted`.
- `public void Cancel()`: dọn giống `Complete` nhưng **không** đánh dấu xong và không bắn event. Dùng khi `RestartGame` (biện pháp an toàn).
- Unsubscribe trong `OnDestroy`.
- Thứ tự subscriber của `OnShapePlaced` không quan trọng, vì `CheckPlacementsAndGameOver` không dùng `PlacementFilter`.

## Bước 6 — `BlockSpawner`

**Sửa** `Assets/_Game/_BlockDrag/BlockSpawner.cs`
- Thêm `[SerializeField] private TutorialController tutorial;`.
- `Start()`: thay `SpawnNewHand();` bằng:
  ```csharp
  if (tutorial != null && tutorial.ShouldRun())
  {
      CaptureRunBaseline();   // chụp HighScore đầu ván ngay, để hand thật đầu tiên tính độ khó với điểm hiện tại
      tutorial.Begin();
  }
  else
  {
      SpawnNewHand();
  }
  ```
- Tách hàm `CaptureRunBaseline()` ra từ `EvaluateRunState`. `EvaluateRunState` vẫn đặt `currentScore = 0` khi chưa có baseline.
- Thêm `public BlockShape SpawnTutorialShape(BlockShapeData data)`: reset `usedSkins`, gọi `SpawnShapeAt(spawnSlots[SlotCount / 2], new ShapeVariant(data, BlockRotation.Rot_0))`, rồi trả về `BlockShape` vừa tạo. Cần sửa `SpawnShapeAt` để trả về `BlockShape`.
- Thêm `public BlockSkin PickRandomSkin() => PickSkin(null)`. `PickSkin` phải chịu được `data == null` (fallback màu trắng).
- `RestartGame()`: gọi `tutorial?.Cancel()` trước `blockGrid.ResetBoard()`.
- Phần sau tutorial không cần sửa: khi khối 2x2 được đặt, `HandleShapePlaced` thấy khay trống và tự gọi `SpawnNewHand()`, sinh 3 khối.

## Bước 7 — Analytics `tutorial_complete`

**Sửa** `Assets/_Game/_BlockDrag/Analytics/BlockDragAnalytics.cs`
- Thêm hằng `TutorialCompleteEvent = "tutorial_complete"`.
- Thêm field `[SerializeField] TutorialController tutorial` (tự tìm nếu để trống).
- Subscribe `OnTutorialCompleted` trong `OnEnable` và unsubscribe trong `OnDisable`.
- Thêm `public static void LogTutorialComplete(IAnalyticsService analytics, int score)`, gửi `LogEvent("tutorial_complete", AnalyticsCategory.Design, { score })`. `score` lấy từ `scoreManager.CurrentScore` (0 nếu chưa có `ScoreManager`).
- Thứ tự event: `ScoreManager` cộng điểm trong `OnLinesCleared`, sự kiện này bắn trước `OnShapePlaced`. Vì vậy `score` gửi đi đã gồm điểm của lần phá tutorial.

## Bước 8 — Scene wiring (`Assets/_Game/_Scenes/Game/GameScene.unity`)

1. Tạo GameObject `Tutorial` ở root, gắn `TutorialController`.
2. Tạo con `TutorialHand` với `SpriteRenderer` + `TutorialHandPointer`:
   - Gán `hand_drag_white` / `hand_drag_white_press`.
   - Để GameObject **inactive** sẵn (pointer tự bật khi `Play`).
3. Gán reference cho `TutorialController`: `blockGrid`, `blockSpawner`, `handPointer`, và `tutorialShape = Block_Square.asset`.
4. Gán `BlockSpawner.tutorial`, `BlockDragAnalytics.tutorial` (component nằm trên GameObject `BlockGrid`).
5. Chỉnh `fingerTipOffset` trong Play mode cho khớp hình, rồi lưu scene.

Sprite `hand_drag_white*.png` đã là Sprite (PPU 100, 512×602), không cần sửa import.

## Bước 9 — Tests (EditMode, `Assets/Tests/EditMode`)

| File | Test |
|---|---|
| `TutorialBoardLayoutTests.cs` (mới) | `Layout_8x8_HasTargetAtCenter`, `Layout_8x8_Prefills24CellsExcludingTarget`, `PlacingSquareOnTarget_ClearsTwoRowsTwoColumns_AndEmptiesBoard` (dùng `BlockBoard` thật), `Layout_OddSize_TargetStaysInside`, `Layout_TooSmall_Throws` |
| `TutorialGateTests.cs` (mới) | `ShouldRun_NewPlayer_True`, `ShouldRun_WhenDone_False`, `ShouldRun_WhenHasHighScore_False` |
| `BlockDragAnalyticsTests.cs` (sửa) | `LogTutorialComplete_SendsDesignEventWithScore`, `LogTutorialComplete_NullAnalytics_DoesNotThrow` |
| `BlockGridPlacementFilterTests.cs` (mới, theo kiểu `BlockGridPlacementCenterTests`) | `CanPlaceShape_FilterRejects_ReturnsFalse`, `CanPlaceShape_NullFilter_UsesBoardOnly`, `PlaceStaticBlocks_MarksBoardOccupied` |

## Bước 10 — Tài liệu

**Sửa** `.agents/rules/architecture.md`:
- Thêm mục `Tutorial/` vào Gameplay Structure: `TutorialController`, `TutorialBoardLayout`, `TutorialGate`, `TutorialHandPointer`, cờ `GameData.tutorialDone`, `BlockGrid.PlacementFilter`.
- Thêm `tutorial_complete` vào mô tả `BlockDragAnalytics`.

## Kiểm tra

1. Unity biên dịch không lỗi; `read_console` không có error.
2. Chạy EditMode tests: toàn bộ pass, kể cả test cũ.
3. Kiểm tra thủ công trong Editor (bật `forceTutorialInEditor`, hoặc xoá save):
   - Bấm Play ở Home. Board có hình dấu cộng, khay chỉ có 1 khối 2x2 ở giữa, bàn tay lặp động tác kéo từ khối tới ô trống.
   - Kéo khối vào một góc trống: không có indicator, thả ra thì khối về khay và bàn tay hiện lại.
   - Kéo vào ô mục tiêu: có indicator và preview phá hàng. Thả ra thì phá 2 hàng + 2 cột, có Perfect Clear, cộng điểm, bàn tay biến mất, khay sinh 3 khối.
   - Console/debug analytics có `tutorial_complete` kèm `score`.
   - Tắt force và chạy lại: không còn tutorial.
4. Mô phỏng người chơi cũ (save có `highScore > 0`, không có `tutorialDone`): không vào tutorial.
5. Kiểm tra trên màn tablet (aspect ≥ 0.6): bàn tay đúng vị trí và đúng kích thước.

## File bị ảnh hưởng

- Mới: `Tutorial/TutorialBoardLayout.cs`, `Tutorial/TutorialGate.cs`, `Tutorial/TutorialHandPointer.cs`, `Tutorial/TutorialController.cs` (+ `.meta`); 3 file test mới.
- Sửa: `Base/GameData.BlockDrag.cs`, `BlockGrid.cs`, `BlockSpawner.cs`, `Analytics/BlockDragAnalytics.cs`, `Tests/EditMode/BlockDragAnalyticsTests.cs`, `GameScene.unity`, `.agents/rules/architecture.md`.
- Migration dữ liệu save: thêm field `tutorialDone` (mặc định `false`, tương thích ngược).

## Ghi chú triển khai (lệch so với plan)

- **`BlockGrid.EnsureGenerated()` / `IsGenerated`**: `BlockGrid.Start` gọi `GenerateGrid()`, hàm này tạo `board` mới và xoá mọi con của grid. Hàm chạy *sau* `BlockSpawner.Start` nên xoá mất ô lấp sẵn. Cách sửa: `Start` chỉ sinh grid khi chưa sinh, và `TutorialController.Begin` gọi `EnsureGenerated()` trước khi lấp ô.
- **Hoàn thành ở `OnShapePlacedWithCount`** thay vì `OnShapePlaced`: `ScoreManager` cộng điểm đặt khối ở event này, mà nó bắn sau `OnShapePlaced`. Như vậy `score` của `tutorial_complete` đã đủ điểm.
- **Thứ tự trong `Begin`**: sinh khối 2x2 trước rồi mới lấp ô, để palette tránh màu của khối 2x2.
- `heightInCells` trong scene = 2.0 (mặc định trong code 1.6), vì 1.6 nhìn nhỏ.
