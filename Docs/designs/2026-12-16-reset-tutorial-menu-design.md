# Reset Tutorial Editor Menu — Design

Ngày: 2026-12-16 · Trạng thái: đã duyệt (Gate 1, 2026-12-16) · Liên quan: [first-play-tutorial](2026-12-16-first-play-tutorial-design.md)

## 1. Yêu cầu

Thêm menu Editor **Tools > BlockDrag > Reset Tutorial** để chơi lại tutorial mà không phải xoá file save bằng tay.

Tutorial chỉ chạy khi `TutorialGate.ShouldRun(tutorialDone, highScore)` đúng, tức là `tutorialDone == false` **và** `highScore == 0`. Vì vậy menu phải đặt lại **cả hai** field này. Mọi dữ liệu khác trong `GameData` (cài đặt âm thanh/rung, item…) giữ nguyên.

## 2. Thiết kế

| Thành phần | Vai trò |
|---|---|
| `TutorialGate.ResetProgress(GameData data)` (thêm vào file có sẵn) | Hàm thuần: đặt `tutorialDone = false`, `highScore = 0`. Unit-test được |
| `Assets/_Game/_BlockDrag/Editor/TutorialResetMenu.cs` (mới) | `[MenuItem("Tools/BlockDrag/Reset Tutorial")]`. Bọc trong `#if UNITY_EDITOR` theo đúng cách của `_UI/Editor/ComboEffectPrefabCreator.cs`, vì file nằm trong assembly `BlockDrag` nhưng không được vào bản build |

Không thêm `.asmdef`, không đổi phụ thuộc giữa các module. File editor chỉ dùng `Quang.Base` (`GameData`, `Database`, `Locator`) và `Quang.Data.Persistence.PersistenceBootstrap`, cả hai `BlockDrag` đều đã tham chiếu sẵn.

### Hai trường hợp

- **Đang ở Edit mode** (cách dùng chính):
  - `DataManager` chưa chạy, nên menu tự gọi `PersistenceBootstrap.InstallDefault()` (chỉ gán factory nếu chưa có).
  - `Database.Load<GameData>(GameData.SaveKey)` → `ResetProgress` → `Database.Save(data, GameData.SaveKey)`.
  - Đây chính là đường mà `DataManager` dùng, nên ghi đúng file `game-data.save` (cả bản `primary` và `backup`, do persistence tự quản lý).
- **Đang Play mode**:
  - `DataManager` đang giữ `GameData` trong bộ nhớ và sẽ ghi đè file khi lưu. Vì vậy phải sửa qua `Locator.Data.GetData<GameData>()` rồi gọi `Locator.Data.Save()`.
  - Ván đang chạy không đổi gì. Tutorial sẽ chạy ở lần Play tiếp theo. Log nói rõ điều này.
  - Nếu chưa có `Locator.Data` (chạy thẳng `GameScene`) thì dùng đường Edit mode như trên.

Xong thì log `[TutorialResetMenu] Đã reset tutorial (tutorialDone=false, highScore=0)`. Nếu save lỗi thì bắt exception và log error.

```mermaid
flowchart TD
    M["Tools > BlockDrag > Reset Tutorial"] --> P{Đang Play mode<br/>và có Locator.Data?}
    P -- Có --> A["data = Locator.Data.GetData&lt;GameData&gt;()"]
    A --> R1["TutorialGate.ResetProgress(data)"]
    R1 --> S1["Locator.Data.Save()"]
    S1 --> L1["Log: có hiệu lực ở lần Play sau"]
    P -- Không --> B["PersistenceBootstrap.InstallDefault()"]
    B --> C["Database.Load&lt;GameData&gt;(GameData.SaveKey)"]
    C --> R2["TutorialGate.ResetProgress(data)"]
    R2 --> S2["Database.Save(data, GameData.SaveKey)"]
    S2 --> L2["Log: đã reset"]
```

## 3. Lưu ý

- Menu đặt `highScore = 0`, nghĩa là **mất HighScore trên máy dev**. Đây là điều bắt buộc, vì tutorial bỏ qua người chơi đã có điểm.
- Đã chốt: menu nằm ở `Tools/BlockDrag/Reset Tutorial` (gom với menu có sẵn), **không** có hộp thoại xác nhận.

## 4. Kiểm thử

- EditMode `TutorialGateTests`: `ResetProgress_ClearsDoneAndHighScore`, `ResetProgress_ThenShouldRun_True`.
- Kiểm tra thủ công:
  - Ở Edit mode: bấm menu, Play từ `LoadStart` (không bật force), tutorial phải chạy.
  - Chơi xong tutorial, bấm menu lần nữa, Play lại: tutorial chạy lại.
