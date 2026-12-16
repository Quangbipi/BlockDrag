# Bàn tay tutorial chỉ chạy khi đã vào gameplay — Design

Ngày: 2026-12-17 · Trạng thái: đã duyệt (Gate 1, 2026-12-17) · Liên quan: [first-play-tutorial](2026-12-16-first-play-tutorial-design.md)

## 1. Lỗi

`TutorialController.Begin()` được gọi ở `BlockSpawner.Start` và gọi `handPointer.Play(...)` ngay lúc đó. Nhưng `GameSceneFlow` mở `HomeCanvas` đè lên board từ đầu, nên animation bàn tay chạy ngầm dưới UI Home.
Khi người chơi bấm Play, bàn tay đang ở giữa một vòng lặp chứ không bắt đầu từ đầu. Ngoài ra animation chạy vô ích trong lúc Home đang mở.

**Yêu cầu:** bàn tay chỉ bắt đầu chạy khi người chơi đã đóng Home và vào gameplay.

## 2. Tín hiệu "đã vào gameplay"

`GameSceneFlow` (assembly `BlockDrag.UI`) đã bật/tắt `BlockDragInput.enabled` theo trạng thái UI:
- Home đang mở → `enabled = false`.
- Home đóng → `enabled = true`.
- Setting popup mở/đóng → tắt/bật input.
- Chạy thẳng `GameScene` không có `UIManager` → input luôn bật.

Nghĩa là "input kéo khối đang bật" đúng bằng "người chơi đang ở gameplay và chạm được vào bàn". Đây là tín hiệu có sẵn, nằm trong assembly `BlockDrag`, nên gameplay không cần biết gì về UI.

## 3. Thiết kế

| Thành phần | Thay đổi |
|---|---|
| `BlockDragInput` | Thêm `public event Action<bool> OnInputEnabledChanged` (bắn `true` ở `OnEnable`, `false` ở `OnDisable`) và `public bool IsInputEnabled => isActiveAndEnabled` |
| `TutorialController` | Thêm field `[SerializeField] BlockDragInput dragInput` (tự tìm nếu trống). `Begin()` vẫn dựng bàn và sinh khối như cũ, nhưng **chỉ chạy bàn tay khi `dragInput` đang bật**. Nếu không thì chờ. Subscribe `OnInputEnabledChanged`: chuyển sang `true` thì `handPointer.Resume()` (lần đầu thì `Play`), chuyển sang `false` thì `handPointer.Pause()`. Chỉ phản ứng khi `IsActive`. Unsubscribe ở `Finish`/`OnDestroy` |
| `TutorialHandPointer` | Không đổi. `Play`/`Pause`/`Resume` đã có sẵn |
| `GameScene` | Gán `TutorialController.dragInput` (tuỳ chọn, vì có tự tìm) |

Hệ quả có lợi: khi Setting popup mở thì bàn tay cũng tạm ẩn, đóng popup thì chạy lại từ đầu vòng.

Nếu scene không có `BlockDragInput` (không xảy ra trong `GameScene`) thì chạy bàn tay ngay như hành vi cũ.

```mermaid
sequenceDiagram
    participant Flow as GameSceneFlow (UI)
    participant Input as BlockDragInput
    participant Tut as TutorialController
    participant Hand as TutorialHandPointer

    Note over Flow: Home mở
    Flow->>Input: enabled = false
    Input-->>Tut: OnInputEnabledChanged(false)
    Tut->>Tut: Begin(): dựng bàn + khối 2x2
    Tut->>Tut: input tắt → chưa chạy bàn tay
    Note over Flow: Người chơi bấm Play
    Flow->>Input: enabled = true
    Input-->>Tut: OnInputEnabledChanged(true)
    Tut->>Hand: Play(slot → ô mục tiêu) từ đầu vòng
    opt Mở Setting
        Flow->>Input: enabled = false
        Input-->>Tut: false
        Tut->>Hand: Pause()
        Flow->>Input: enabled = true
        Input-->>Tut: true
        Tut->>Hand: Resume()
    end
```

**Thứ tự `Start`:** `GameSceneFlow.Start` và `BlockSpawner.Start` có thể chạy theo bất kỳ thứ tự nào. Thiết kế đúng ở cả hai trường hợp:
- Input tắt trước `Begin` → `Begin` thấy input đang tắt nên chờ.
- `Begin` chạy trước khi input bị tắt → bàn tay bắt đầu chạy, nhưng gần như ngay lập tức nhận `false` và `Pause()`. Khi Home đóng thì `Resume()` chạy lại từ đầu vòng.

## 4. Phương án đã cân nhắc

- **UI gọi tutorial khi Home đóng** (thêm method vào `IBoardSessionService`): phải thêm API mới chỉ để báo trạng thái UI, trong khi input đã phản ánh đúng trạng thái đó. Nên loại.
- **`TutorialController` poll `blockDragInput.enabled` mỗi frame:** chạy được, nhưng dùng event gọn hơn và không tốn `Update`. Nên loại.

## 5. Kiểm thử

- EditMode: `BlockDragInput` bắn `OnInputEnabledChanged(false)` khi tắt component và `(true)` khi bật lại.
- Play từ `LoadStart`, sau khi reset tutorial:
  - Khi Home đang mở, GameObject bàn tay chưa bật (hoặc alpha 0, không có tween).
  - Đóng Home → bàn tay bắt đầu từ khối trong khay.
  - Mở/đóng Setting → bàn tay ẩn rồi chạy lại.
  - Thả khối đúng chỗ → bàn tay tắt hẳn như cũ.
