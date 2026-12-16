# Reset Tutorial Editor Menu — Implementation Plan

Ngày: 2026-12-16 · Design: [2026-12-16-reset-tutorial-menu-design.md](../designs/2026-12-16-reset-tutorial-menu-design.md) · Trạng thái: đã triển khai (2026-12-16)

## Bước 1 — Hàm reset thuần

**Sửa** `Assets/_Game/_BlockDrag/Tutorial/TutorialGate.cs`
- Thêm `using Quang.Base;`.
- Thêm hàm:
  ```csharp
  /// Đặt lại tiến trình để tutorial chạy lại: tutorialDone = false, highScore = 0
  public static void ResetProgress(GameData data)
  {
      if (data == null) return;
      data.tutorialDone = false;
      data.highScore = 0;
  }
  ```

## Bước 2 — Menu Editor

**Tạo** `Assets/_Game/_BlockDrag/Editor/TutorialResetMenu.cs` (+ `.meta`, do Unity sinh). Toàn bộ file bọc trong `#if UNITY_EDITOR`. File thuộc assembly `BlockDrag` (thư mục `Editor` nằm dưới `BlockDrag.asmdef` nên không phải Editor assembly riêng), và `BlockDrag` đã tham chiếu `Quang.Data`.

```csharp
namespace Gameplay.BlockDrag.EditorTools
{
    public static class TutorialResetMenu
    {
        [MenuItem("Tools/BlockDrag/Reset Tutorial")]
        public static void ResetTutorial()
        {
            try
            {
                if (Application.isPlaying && Locator.Data != null)
                {
                    TutorialGate.ResetProgress(Locator.Data.GetData<GameData>());
                    Locator.Data.Save();
                    Debug.Log("[TutorialResetMenu] Đã reset tutorial (tutorialDone=false, highScore=0). Có hiệu lực ở lần Play sau.");
                    return;
                }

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
```

- Không có dialog xác nhận, theo quyết định ở design.
- Ở Edit mode dùng `Database.Load/Save(…, GameData.SaveKey)`, đúng như `DataManager.Load/Save`, nên ghi vào cùng file `game-data.save`.

## Bước 3 — Tests

**Sửa** `Assets/Tests/EditMode/TutorialGateTests.cs`. Thêm `using Quang.Base;` và 3 test:
- `ResetProgress_ClearsDoneAndHighScore`: tạo `new GameData { tutorialDone = true, highScore = 500 }`, gọi reset, kiểm tra `false` / `0`.
- `ResetProgress_ThenShouldRun_True`: sau khi reset, `ShouldRun(data.tutorialDone, data.highScore)` phải trả về true.
- `ResetProgress_Null_DoesNotThrow`.

Kiểm tra trước khi code: `GameData` phải tạo được bằng `new` (không cần `InitData`) để set 2 field. Nếu constructor có phụ thuộc thì test dùng `new GameData()` rồi gán field.

## Bước 4 — Tài liệu

**Sửa** `.agents/rules/architecture.md`, mục `Tutorial/`: thêm một câu về menu Editor `Tools/BlockDrag/Reset Tutorial` (`Editor/TutorialResetMenu.cs`, `#if UNITY_EDITOR`), menu này đặt `tutorialDone = false` và `highScore = 0`.

## Kiểm tra

1. Biên dịch không lỗi (`read_console`). Menu **Tools > BlockDrag > Reset Tutorial** xuất hiện.
2. EditMode tests: test mới pass. Ngoài 6 test có sẵn bị lỗi của `GameOverCheckTests`, không có test nào mới bị lỗi.
3. Bản build không có code editor: file nằm trong `#if UNITY_EDITOR`.
4. Kiểm tra thủ công (mình làm qua Unity MCP):
   - Ở Edit mode: bấm menu, thấy log thành công. Đọc lại save bằng `Database.Load<GameData>` thì `tutorialDone == false` và `highScore == 0`.
   - Play từ `LoadStart` (không bật force), bấm Play ở Home: tutorial chạy.
   - Bấm menu trong lúc đang Play: có log "lần Play sau". Thoát Play rồi Play lại: tutorial chạy.

## File bị ảnh hưởng

- Mới: `Assets/_Game/_BlockDrag/Editor/TutorialResetMenu.cs` (+ `.meta`, và `Editor.meta` cho thư mục).
- Sửa: `Tutorial/TutorialGate.cs`, `Assets/Tests/EditMode/TutorialGateTests.cs`, `.agents/rules/architecture.md`.
- Không đổi scene, prefab, package hay cấu trúc save.
- Khi kiểm tra, save trên máy dev sẽ bị reset: mất HighScore.
