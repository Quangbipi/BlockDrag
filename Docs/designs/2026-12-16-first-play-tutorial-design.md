# First-Play Tutorial — Design

Ngày: 2026-12-16 · Trạng thái: đã duyệt (Gate 1, 2026-12-16)

## 1. Yêu cầu

- Người chơi **lần đầu** vào gameplay sẽ chơi một màn tutorial.
- Grid được lấp sẵn sao cho **trống đúng 1 ô 2x2 ở giữa**.
- Khay chỉ sinh **duy nhất 1 khối 2x2** (`Block_Square`), không sinh 3 khối.
- Có **bàn tay động** (hand anim) chỉ người chơi kéo khối 2x2 từ khay vào ô trống.
- Thả khối vào ô trống → phá hàng/cột → hết tutorial → **quay lại sinh 3 khối như bình thường**.
- Tutorial chỉ chạy một lần; đã xong thì lần sau không hiện nữa.

## 2. Bố cục grid (đề xuất)

Grid 8x8, ô trống ở giữa là hàng 3–4 × cột 3–4. Mình đề xuất **chỉ lấp kín "dấu cộng"**: hàng 3, hàng 4, cột 3, cột 4, trừ 4 ô ở giữa (24 ô).
Thả khối 2x2 vào ô trống sẽ phá đủ **2 hàng + 2 cột**. Bàn trống hoàn toàn nên có luôn hiệu ứng **Perfect Clear**, và ván thật bắt đầu trên bàn sạch.

```
   c0 c1 c2 c3 c4 c5 c6 c7
r0  .  .  .  ■  ■  .  .  .
r1  .  .  .  ■  ■  .  .  .
r2  .  .  .  ■  ■  .  .  .
r3  ■  ■  ■  ○  ○  ■  ■  ■      ■ = ô lấp sẵn
r4  ■  ■  ■  ○  ○  ■  ■  ■      ○ = ô trống mục tiêu (2x2)
r5  .  .  .  ■  ■  .  .  .
r6  .  .  .  ■  ■  .  .  .
r7  .  .  .  ■  ■  .  .  .
```

Phương án khác là lấp kín cả bàn trừ ô 2x2. Phương án này bị loại: sau khi phá vẫn còn 36 ô (4 góc 3x3) nên ván thật bắt đầu rất khó, và không có Perfect Clear.

Với bố cục dấu cộng, khối 2x2 vẫn đặt vừa ở 4 góc trống. Vì vậy trong lúc tutorial, grid **chỉ cho đặt ở ô mục tiêu** (bộ lọc vị trí, xem §4). Indicator cũng chỉ hiện khi khối nằm trên ô mục tiêu. Thả sai chỗ thì khối bay về khay như bình thường.

## 3. Kiến trúc

Toàn bộ logic nằm trong assembly `BlockDrag` (namespace `Gameplay.BlockDrag`, thư mục mới `Tutorial/`). Thiết kế không đổi chiều phụ thuộc giữa các module: không cần `BlockDrag.UI`, và không thêm contract nào lên `Locator`.

| Thành phần | Loại | Vai trò |
|---|---|---|
| `GameData.tutorialDone` (`Base/GameData.BlockDrag.cs`) | field save | Cờ "đã xong tutorial", lưu qua `Locator.Data` như `highScore` |
| `Tutorial/TutorialBoardLayout` | pure C#, unit-test | Với kích thước board cho trước, tính 4 ô mục tiêu và danh sách ô lấp sẵn (dấu cộng). Kiểm tra được rằng đặt 2x2 vào mục tiêu sẽ phá sạch bàn |
| `Tutorial/TutorialController` | MonoBehaviour (trên GameObject `BlockGrid`/`BlockSpawner` trong `GameScene`) | Quyết định có chạy tutorial không, dựng board, cấp hand tutorial cho spawner, bật/tắt bộ lọc đặt khối, điều khiển hand pointer, đánh dấu hoàn thành |
| `Tutorial/TutorialHandPointer` | MonoBehaviour + SpriteRenderer (world space) | Animation DOTween lặp: hiện ở khối trong khay → nhấn (scale nhỏ) → trượt tới tâm ô mục tiêu → nhả → mờ dần → lặp lại. Ẩn khi người chơi đang kéo |
| `BlockGrid` (sửa) | | Thêm `PlaceStaticBlocks(cells, prefab, skin)` để sinh ô lấp sẵn (đăng ký vào `occupiedBlocks` + `Board`). Thêm `PlacementFilter` (`Func<Vector2Int, BlockShape, bool>`, null = không lọc), dùng trong `CanPlaceShape` |
| `BlockSpawner` (sửa) | | Ở `Start`, nếu `TutorialController.ShouldRun` thì spawn hand tutorial (1 khối 2x2 ở **slot giữa**) thay cho `SpawnNewHand()`. Sau khi khối được đặt, khay trống nên `HandleShapePlaced` tự gọi `SpawnNewHand()` và sinh 3 khối bình thường |

### Điều kiện chạy tutorial

`ShouldRun = !GameData.tutorialDone && GameData.highScore == 0`.
Điều kiện `highScore == 0` để người chơi cũ cập nhật bản mới (đã có điểm) không bị bắt chơi tutorial. Lúc kiểm tra mà `highScore > 0` thì đặt luôn `tutorialDone = true`.

### Hoàn thành

Khi `BlockGrid.OnShapePlaced` bắn trong lúc tutorial chạy: tắt bộ lọc, ẩn hand, đặt `tutorialDone = true`, lưu dữ liệu, rồi bắn event `OnTutorialCompleted` (để analytics dùng sau này nếu cần).
Nếu người chơi thoát app giữa chừng (chưa thả khối) thì lần mở sau chạy lại tutorial.

## 4. Sơ đồ

### Luồng chạy

```mermaid
sequenceDiagram
    participant Spawner as BlockSpawner
    participant Tut as TutorialController
    participant Grid as BlockGrid
    participant Hand as TutorialHandPointer
    participant Data as GameData
    participant Player

    Spawner->>Tut: Start(): ShouldRun?
    Tut->>Data: tutorialDone? highScore?
    alt Người chơi mới
        Tut->>Grid: PlaceStaticBlocks(dấu cộng)
        Tut->>Grid: PlacementFilter = chỉ ô mục tiêu
        Tut-->>Spawner: hand = [Block_Square]
        Spawner->>Spawner: spawn 2x2 ở slot giữa
        Tut->>Hand: Play(slot giữa → tâm ô mục tiêu)
        Player->>Hand: bắt đầu kéo → ẩn hand
        alt Thả sai chỗ
            Grid-->>Player: khối về khay
            Tut->>Hand: hiện lại
        else Thả đúng ô mục tiêu
            Grid->>Grid: phá 2 hàng + 2 cột (Perfect Clear)
            Grid-->>Tut: OnShapePlaced
            Tut->>Grid: PlacementFilter = null
            Tut->>Hand: Stop
            Tut->>Data: tutorialDone = true, Save
            Grid-->>Spawner: OnShapePlaced → khay trống → SpawnNewHand() (3 khối)
        end
    else Đã chơi rồi
        Spawner->>Spawner: SpawnNewHand() bình thường
    end
```

### Phụ thuộc

```mermaid
flowchart TD
    subgraph BlockDrag["BlockDrag assembly"]
        TC[Tutorial/TutorialController]
        TL[Tutorial/TutorialBoardLayout<br/>pure C#]
        HP[Tutorial/TutorialHandPointer]
        BS[BlockSpawner]
        BG[BlockGrid]
        DH[BlockDragHandler]
    end
    subgraph QuangBase["Quang.Base (+asmref)"]
        GD[GameData.tutorialDone]
        LOC[Locator.Data]
    end
    BS -->|ShouldRun / BuildHand| TC
    TC --> TL
    TC --> HP
    TC -->|PlaceStaticBlocks / PlacementFilter / OnShapePlaced| BG
    TC -->|OnBeginDrag / OnEndDrag ẩn-hiện hand| DH
    TC --> LOC --> GD
```

## 5. Các điểm cần lưu ý

- **Home che gameplay:** `GameSceneFlow` mở `HomeCanvas` đè lên board từ đầu. Tutorial dựng board ngay ở `Start`. Hand pointer là sprite world-space nên nằm dưới canvas Home, tức là đã chạy sẵn và hiện ra khi người chơi bấm Play. Không cần sửa `BlockDrag.UI`.
- **Điểm số:** Thả khối tutorial vẫn được cộng điểm, có combo và Perfect Clear như bình thường (đây là phần thưởng hợp lý cho lần đầu). Mốc HighScore cho độ khó (`EvaluateRunState`) sẽ được chụp ngay khi bắt đầu tutorial, để hand thật đầu tiên tính độ khó đúng với điểm đã có.
- **Màu ô lấp sẵn:** Dùng skin ngẫu nhiên từ `BlockColorPaletteSO`, mỗi ô có thể một màu, khác màu với khối 2x2.
- **Game over / Revive:** Không thể xảy ra trong tutorial vì khối 2x2 luôn đặt được.
- **Asset bàn tay:** Project hiện **chưa có sprite bàn tay**. Cần bạn cung cấp sprite (PNG). Nếu chưa có, mình sẽ dùng sprite tạm và để trống field để bạn thay sau.

## 6. Kiểm thử

- EditMode (`TutorialBoardLayoutTests`): bố cục đúng 24 ô lấp sẵn và 4 ô mục tiêu trống; đặt 2x2 vào mục tiêu thì `ClearFullLines` phá 2 hàng + 2 cột và bàn trống; có thể đổi kích thước board.
- EditMode: logic `ShouldRun` (mới / đã xong / người chơi cũ có highScore).
- Kiểm tra thủ công trong Editor: xoá save → vào game thấy bố cục dấu cộng, 1 khối 2x2, hand chạy; thả sai chỗ thì khối về khay; thả đúng thì có Perfect Clear và sinh 3 khối; mở lại app thì không còn tutorial.

## 7. Quyết định (đã chốt)

1. Bố cục **dấu cộng**.
2. **Khoá vị trí**: chỉ đặt được ở ô mục tiêu trong lúc tutorial.
3. Sprite bàn tay: `Assets/_Game/_BlockDrag/Resource/ComboBlock_UI_assets/hand_drag_assets/hand_drag_white.png`. Bản `hand_drag_white_press.png` dùng cho lúc nhấn giữ.
4. Bắn event analytics **`tutorial_complete`** (`AnalyticsCategory.Design`, param `score`) khi hoàn thành, qua `BlockDragAnalytics`.
5. Không có text hướng dẫn.
