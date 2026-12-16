# Bàn tay tutorial chỉ chạy khi đã vào gameplay — Implementation Plan

Ngày: 2026-12-17 · Design: [2026-12-17-tutorial-hand-wait-for-gameplay-design.md](../designs/2026-12-17-tutorial-hand-wait-for-gameplay-design.md) · Trạng thái: đã triển khai (2026-12-17)

## Bước 1 — `BlockDragInput`: event bật/tắt

**Sửa** `Assets/_Game/_BlockDrag/BlockDragInput.cs`
- Thêm:
  ```csharp
  /// <summary>Input kéo khối được bật (true) / tắt (false), vd. GameSceneFlow tắt khi Home/Setting đang mở</summary>
  public event System.Action<bool> OnInputEnabledChanged;

  public bool IsInputEnabled => isActiveAndEnabled;

  private void OnEnable()
  {
      OnInputEnabledChanged?.Invoke(true);
  }
  ```
- `OnDisable()` có sẵn: thêm `OnInputEnabledChanged?.Invoke(false);` ở **cuối hàm**, sau `CancelDrag()` / `ClearActive()`.
  Lý do: `CancelDrag` bắn `OnEndDragEvent`, và handler của tutorial sẽ `Resume` bàn tay. Event `false` phải đến sau để bàn tay cuối cùng bị ẩn.

## Bước 2 — `TutorialController`: chỉ chạy bàn tay khi input bật

**Sửa** `Assets/_Game/_BlockDrag/Tutorial/TutorialController.cs`
- Field mới: `[SerializeField] private BlockDragInput dragInput;`. Trong `Awake`, nếu trống thì `FindObjectOfType<BlockDragInput>()`.
- Field private `bool handStarted`.
- Property `private bool CanShowHand => dragInput == null || dragInput.IsInputEnabled;`. Không có input thì giữ hành vi cũ.
- Trong `Begin()`:
  - Subscribe `dragInput.OnInputEnabledChanged += HandleInputEnabledChanged` (nếu có `dragInput`), cùng chỗ các subscribe khác.
  - Thay khối `handPointer.Play(...)` cuối hàm bằng `TryShowHand();`.
- Hàm mới:
  ```csharp
  // Chạy (lần đầu Play, các lần sau Resume) bàn tay khi người chơi đang ở gameplay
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
  ```
- `HandleEndDrag`: đổi `handPointer.Resume()` thành `TryShowHand()`, để không hiện bàn tay khi drag bị huỷ do input tắt.
- `Finish()`: đặt `handStarted = false`. `Unbind()`: unsubscribe `dragInput.OnInputEnabledChanged`.
- Comment XML của `Begin` đổi thành "…, bàn tay chạy khi người chơi vào gameplay (input kéo khối bật)".

## Bước 3 — Scene

**Sửa** `Assets/_Game/_Scenes/Game/GameScene.unity`: gán `TutorialController.dragInput` = component `BlockDragInput` trong scene, làm qua Unity MCP rồi lưu scene. Field có tự tìm, nhưng gán trực tiếp cho rõ ràng.

## Bước 4 — Tests (EditMode)

**Tạo** `Assets/Tests/EditMode/BlockDragInputEnabledTests.cs`:
- `Disable_RaisesInputEnabledChangedFalse`: tạo GameObject + `BlockDragInput`, subscribe, rồi `enabled = false` → nhận `false`.
- `Enable_RaisesInputEnabledChangedTrue`: tắt rồi bật lại → nhận `true`.
- `IsInputEnabled_ReflectsComponentState`.

Ghi chú: `OnEnable` / `OnDisable` có chạy trong EditMode khi đổi `enabled`, vì GameObject đang active. Nếu thực tế không chạy thì đánh dấu `[ExecuteAlways]` là không phù hợp. Khi đó test sẽ gọi qua `SetActive(false/true)`, vẫn bắn `OnDisable`/`OnEnable`.

## Bước 5 — Tài liệu

**Sửa** `.agents/rules/architecture.md`, mục `Tutorial/`: thêm câu "The hand runs only while `BlockDragInput` is enabled (`OnInputEnabledChanged`): `GameSceneFlow` disables input while Home/Setting is open, so the hand starts when the player enters gameplay and hides while a popup is open."

## Kiểm tra

1. Biên dịch sạch. EditMode: test mới pass, không có test lỗi mới (ngoài 6 test lỗi có sẵn của `GameOverCheckTests`).
2. Play mode (Unity MCP):
   - Bấm **Reset Tutorial**, rồi Play `LoadStart`, đợi Home hiện.
   - Khi Home đang mở: `TutorialHand` có `activeSelf == false` và không có tween nào trên bàn tay. Nếu `Begin` chạy trước khi input bị tắt thì chấp nhận bàn tay đang active nhưng alpha = 0.
   - Đóng Home (`HomeCanvas.Close()`): bàn tay active, ở vị trí khối trong khay, bắt đầu từ đầu vòng (chụp màn hình).
   - Tắt rồi bật `BlockDragInput` (giống Setting mở/đóng): bàn tay ẩn rồi chạy lại.
   - Thả khối vào ô mục tiêu: bàn tay tắt hẳn, tutorial xong.
3. Xong thì bấm **Reset Tutorial** lần nữa để trả save về trạng thái người chơi mới.

## File bị ảnh hưởng

- Sửa: `BlockDragInput.cs`, `Tutorial/TutorialController.cs`, `GameScene.unity`, `.agents/rules/architecture.md`.
- Mới: `Tests/EditMode/BlockDragInputEnabledTests.cs` (+ `.meta`).

## Ghi chú triển khai

- Ở EditMode, `OnEnable`/`OnDisable` của MonoBehaviour thường không chạy, kể cả khi gọi `SetActive`. Vì vậy `BlockDragInputEnabledTests` gọi 2 hàm này qua reflection. Vòng đời thật đã được kiểm tra trong Play mode: Home mở thì bàn tay tắt; đóng Home thì bàn tay chạy từ khối trong khay; tắt/bật input thì bàn tay ẩn rồi chạy lại; thả khối thì tutorial xong và bàn tay không hiện lại.
