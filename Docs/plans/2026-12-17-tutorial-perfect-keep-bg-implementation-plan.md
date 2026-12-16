# Giữ màu nền tím khi Perfect Clear trong tutorial — Implementation Plan

Ngày: 2026-12-17 · Design: [2026-12-17-tutorial-perfect-keep-bg-design.md](../designs/2026-12-17-tutorial-perfect-keep-bg-design.md) · Trạng thái: đã triển khai (2026-12-17)

## Bước 1 — Contract

**Sửa** `Assets/_Game/_BlockDrag/Base/IBoardSessionService.cs` (thuộc `Quang.Base` qua asmref). Thêm vào sau `CanRevive`:
```csharp
/// <summary>The first-play tutorial is running (its board and single shape are in play).</summary>
bool IsTutorialActive { get; }
```

## Bước 2 — Gameplay

**Sửa** `Assets/_Game/_BlockDrag/BlockSpawner.cs`. Thêm cạnh `IsGameOver` / `CanRevive`:
```csharp
public bool IsTutorialActive => tutorial != null && tutorial.IsActive;
```

## Bước 3 — UI

**Sửa** `Assets/_Game/_UI/Scripts/GameplayCanvas.cs`:
- Thêm hàm thuần:
  ```csharp
  /// <summary>
  /// Index màu nền sau một lần Perfect Clear: đang tutorial thì giữ nguyên (nền vẫn màu đầu), còn lại thì xoay vòng
  /// </summary>
  public static int NextBgColorIndex(int current, int count, bool tutorialActive)
  {
      if (count <= 0) return 0;
      if (tutorialActive) return current;
      return (current + 1) % count;
  }
  ```
- Sửa `HandlePerfectClear`:
  ```csharp
  Camera cam = Camera.main;
  if (cam == null || _bgColors == null || _bgColors.Length == 0) return;

  bool tutorialActive = boundSession != null && boundSession.IsTutorialActive;
  int next = NextBgColorIndex(bgColorIndex, _bgColors.Length, tutorialActive);
  if (next == bgColorIndex) return; // tutorial: không đổi nền
  bgColorIndex = next;
  bgColorTween?.Kill();
  bgColorTween = cam.DOColor(_bgColors[bgColorIndex], _bgFadeDuration);
  ```
  Trường hợp `_bgColors.Length == 1` thì `next == current` nên cũng bỏ qua tween. Kết quả giống hệt như cũ, vì trước đây tween về đúng màu hiện tại thì cũng không thấy gì đổi.
- Cập nhật comment XML của `HandlePerfectClear`: ghi rõ là tutorial giữ màu nền.

## Bước 4 — Tests (EditMode)

- **Sửa** `Assets/Tests/EditMode/BlockDragLocatorTests.cs`: `FakeBoardSession` thêm `public bool IsTutorialActive => false;` để biên dịch được.
- **Tạo** `Assets/Tests/EditMode/GameplayCanvasBgColorTests.cs` (`using UI;`):
  - `NextBgColorIndex_DuringTutorial_KeepsIndex`: `(0, 5, true)` → 0.
  - `NextBgColorIndex_NormalPlay_Advances`: `(0, 5, false)` → 1.
  - `NextBgColorIndex_AtLast_WrapsToZero`: `(4, 5, false)` → 0.
  - `NextBgColorIndex_NoColors_ReturnsZero`: `(3, 0, false)` → 0.

## Bước 5 — Tài liệu

**Sửa** `.agents/rules/architecture.md`:
- Mục `Tutorial/`: thêm câu "`IBoardSessionService.IsTutorialActive` (implemented by `BlockSpawner`) exposes tutorial state to UI; `GameplayCanvas` skips the Perfect Clear background colour change while it is true."

## Kiểm tra

1. Biên dịch không lỗi (`read_console`).
2. EditMode: 4 test mới pass. Ngoài 6 test có sẵn bị lỗi của `GameOverCheckTests`, không có test nào mới bị lỗi.
3. Play mode (qua Unity MCP):
   - Bấm **Tools > BlockDrag > Reset Tutorial**.
   - Play từ `LoadStart`, đóng Home để mở `GameplayCanvas`.
   - Mô phỏng thả khối vào ô mục tiêu bằng `BlockGrid.TryPlaceShape`. Kỳ vọng: event Perfect Clear có bắn, nhưng sau `_bgFadeDuration` thì `Camera.main.backgroundColor` vẫn là `_bgColors[0]` (tím).
   - Lấp một hàng rồi tạo thêm một Perfect Clear thường. Kỳ vọng: nền tween sang `_bgColors[1]`.
   - Chụp màn hình sau lần thả tutorial để xác nhận nền tím.
4. Việc kiểm tra sẽ chạy hết tutorial trên save của máy dev. Sau khi kiểm tra xong, mình bấm lại **Reset Tutorial** để trả save về trạng thái người chơi mới.

## File bị ảnh hưởng

- Sửa: `Base/IBoardSessionService.cs`, `BlockSpawner.cs`, `_UI/Scripts/GameplayCanvas.cs`, `Tests/EditMode/BlockDragLocatorTests.cs`, `.agents/rules/architecture.md`.
- Mới: `Tests/EditMode/GameplayCanvasBgColorTests.cs` (+ `.meta`).
- Không đổi prefab, scene, package hay dữ liệu save.
