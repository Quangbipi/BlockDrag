# Giữ màu nền tím khi Perfect Clear trong tutorial — Design

Ngày: 2026-12-17 · Trạng thái: đã duyệt (Gate 1, 2026-12-17) · Liên quan: [first-play-tutorial](2026-12-16-first-play-tutorial-design.md), [perfect-clear-bg-color](2026-10-14-perfect-clear-bg-color-design.md)

## 1. Yêu cầu

Ở tutorial, thả khối 2x2 sẽ phá sạch bàn nên kích hoạt Perfect Clear. Hiện `GameplayCanvas` sẽ đổi màu nền camera từ màu đầu tiên (tím `#6236E0`, `_bgColors[0]`) sang màu kế tiếp. Người chơi mới vào game sẽ thấy nền đổi màu ngay lần đầu.

Yêu cầu: **Perfect Clear trong tutorial không đổi màu nền**, nền vẫn tím. Các hiệu ứng Perfect khác vẫn giữ nguyên: chữ Perfect, điểm thưởng, combo, haptic. Sau tutorial, Perfect Clear thật đầu tiên đổi màu như bình thường, sang `_bgColors[1]`.

## 2. Hiện trạng

- `GameplayCanvas.HandlePerfectClear` (assembly `BlockDrag.UI`) nghe `IScoreService.OnPerfectClear`, tăng `bgColorIndex` rồi tween `Camera.main.backgroundColor`.
- Thứ tự event khi thả khối tutorial (cùng 1 frame):
  `CheckAndClearLines` → `OnBoardCleared` → `ScoreManager.HandlePerfectClear` → **`OnPerfectClear`** → `OnShapePlaced` → **`OnShapePlacedWithCount`** (lúc này `TutorialController` mới kết thúc).
  Vậy lúc `OnPerfectClear` bắn thì `TutorialController.IsActive` **vẫn là `true`**.
- Theo `architecture.md`, UI không được dùng trực tiếp class gameplay cụ thể (`TutorialController`), mà phải đi qua contract trên `Locator`.

## 3. Thiết kế

Đưa trạng thái tutorial ra contract phiên chơi có sẵn là `IBoardSessionService`, mà `GameplayCanvas` đã bind sẵn (`boundSession`).

| Thành phần | Thay đổi |
|---|---|
| `Base/IBoardSessionService.cs` (`Quang.Base` qua asmref) | Thêm `bool IsTutorialActive { get; }`: "tutorial lần đầu đang chạy" |
| `BlockSpawner` | Implement: `public bool IsTutorialActive => tutorial != null && tutorial.IsActive;` |
| `GameplayCanvas` (`BlockDrag.UI`) | Đầu `HandlePerfectClear`: nếu `boundSession != null && boundSession.IsTutorialActive` thì `return`. Không tăng `bgColorIndex`, không tween, nền giữ màu tím. Phần xoay vòng index tách ra hàm static thuần `NextBgColorIndex(int current, int count, bool tutorialActive)` để unit-test |
| `Tests/EditMode/BlockDragLocatorTests.cs` | `FakeBoardSession` thêm `IsTutorialActive => false` để vẫn biên dịch được |

Chiều phụ thuộc không đổi: UI → contract `Quang.Base` ← `BlockDrag`. Không có tham chiếu mới tới `TutorialController` từ UI.

```mermaid
sequenceDiagram
    participant Grid as BlockGrid
    participant Score as ScoreManager (IScoreService)
    participant Canvas as GameplayCanvas (UI)
    participant Session as BlockSpawner (IBoardSessionService)
    participant Tut as TutorialController
    participant Cam as Camera.main

    Grid->>Score: OnBoardCleared
    Score->>Canvas: OnPerfectClear(bonus, pos)
    Canvas->>Session: IsTutorialActive?
    Session->>Tut: IsActive
    alt Đang tutorial
        Canvas-->>Cam: (không đổi, giữ _bgColors[0] tím)
    else Chơi thường
        Canvas->>Cam: DOColor(_bgColors[next])
    end
    Grid->>Tut: OnShapePlacedWithCount → Complete (IsActive = false)
```

## 4. Phương án đã cân nhắc

- **UI tham chiếu thẳng `TutorialController`:** vi phạm quy tắc "UI chỉ dùng contract qua `Locator`", nên loại.
- **Thêm cờ vào `OnPerfectClear` / `ScoreGain`:** phải sửa signature event mà nhiều nơi đang dùng (`ComboEffectManager`, `ScoreFlyManager`), trong khi trạng thái tutorial là chuyện của phiên chơi chứ không phải của điểm. Nên loại.
- **Thêm vào `IBoardSessionService`** (chọn): chỉ thêm 1 property, đúng chỗ, và UI đã bind sẵn contract này.

## 5. Kiểm thử

- EditMode: `NextBgColorIndex` khi đang tutorial thì giữ nguyên index; khi chơi thường thì tăng và xoay vòng (0→1, 4→0 với 5 màu); `count == 0` thì trả về 0.
- Kiểm tra thủ công: reset tutorial (menu), Play từ `LoadStart`, thả khối vào ô giữa. Kỳ vọng có chữ Perfect và điểm thưởng nhưng nền vẫn tím (`Camera.main.backgroundColor == _bgColors[0]`). Chơi tiếp tới Perfect Clear thật thì nền đổi sang `_bgColors[1]`.
