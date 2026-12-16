# Project Architecture Memory

Use this document as the architectural baseline when analyzing or changing BlockDrag. It records the current intended structure; verify scene and prefab wiring in Unity before assuming runtime availability.

## Module Map

Shared framework code ships as local `com.quang.*` packages (see `Packages/manifest.json`, sourced from `Quang_Packages`). Only game-specific code lives under `Assets/_Game`.

| Assembly | Location | Role |
|----------|----------|------|
| `Quang.DesignPattern` | package `com.quang.designpattern` | Singleton, observer, command, memento, pooling (`SimplePool`, `PoolType`) |
| `Quang.Utilities`, `Quang.Utilities.STimer`, `Quang.Utilities.Json` | package `com.quang.utilities` | Timers, JSON, math, logging, generic helpers |
| `Quang.Persistence` | package `com.quang.persistence` | Save/load backend |
| `Quang.Base` | package `com.quang.base` **+ `Assets/_Game/_BlockDrag/Base` via asmref** | `GameData`, service contracts, `Locator`, init, scene management |
| `Quang.Data` | package `com.quang.data` **+ `Assets/_Game/_BlockDrag/Data` via asmref** | `DataManager`, `GameplayData` and `BlockColorPaletteSO` ScriptableObjects, level loading |
| `Quang.Common` | package `com.quang.data/Common` | `GameEventManager` / `Dispatcher<EventID>` broadcasts |
| `Quang.UI` | package `com.quang.ui` | `UIManager`, `UISCanvas`, UI components, `SafeAreaFitter` (notch-safe layout root, since 0.9.0) |
| `Quang.Audio` | package `com.quang.audio` | `AudioManager` (`Singleton`, implements `IAudioService`, registers `Locator.Audio`; `AudioSourceData` channels `bgm`/`sfx` on child `BGM`/`SFX` sources, `ObjectContainer` SFX pool, DOTween fades, reads mute from `GameData`), `AudioData` (Odin dictionaries `BGM_TYPE`/`SFX_TYPE` → `Audio { clip, multiplier }`). Depends on `Quang.Base`, `Quang.Data`, `Quang.DesignPattern` |
| `Quang.Analytics`, `Quang.Analytics.Integration.Firebase` | package `com.quang.services.analytics` | Installed. `AnalyticsBootstrap` sets `Locator.Analytics`/`Locator.RevenueSink` at `BeforeSceneLoad` (no prefab). Only the Firebase backend is on (`QUANG_ANALYTICS_FIREBASE`, `Assets/Resources/QuangAnalyticsSettings.asset`); it requires Firebase Messaging and Remote Config, so never enable the define without those SDKs. Standard tracking rules send `ftu_open_app` on the first cold start and `open_app` afterwards, with state in save key `analytics-tracking` |
| `Quang.Ads` | package `com.quang.services.ads` (0.8.3) | Installed, neutral assembly only: no `QUANG_ADS_*` define, so no vendor integration assembly (MAX/AdMob/IronSource) compiles. `BlockDrag/Ads/AdsBootstrap` assigns `NullAdsService` to `Locator.Ads` at `BeforeSceneLoad` when it is null (rewarded calls only `hidden`, no reward; interstitial calls the continuation). A real `AdsManager` added later replaces it in `Awake` |
| `Quang.IAP`, `Quang.LiveOps.*` | `com.quang.services.*`, `com.quang.liveops.*` | Feature services; register their contracts with `Locator` |
| `BlockDrag` | `Assets/_Game/_BlockDrag` | Gameplay: board, shapes, spawner, score, combo timer, effects |
| `BlockDrag.UI` | `Assets/_Game/_UI` | Game canvases, popups, combo text, score fly text (`ScoreFly/`), debug UI |
| `EditModeTests` | `Assets/Tests/EditMode` | EditMode tests for gameplay and UI logic |

`Assets/_Game/_Base`, `_Data`, `_Utilities` hold only prefabs, ScriptableObject assets and input actions — no code.

## Layer Model

Dependencies must point downward:

```text
Presentation        BlockDrag.UI
    ↓
Gameplay            BlockDrag
    ↓
Feature services    Quang.UI, Quang.Audio, Quang.Ads, Quang.IAP, Quang.Analytics, Quang.LiveOps.*
    ↓
Coordination/data   Quang.Common, Quang.Data
    ↓
Contracts/models    Quang.Base (Locator, GameData, service interfaces)
    ↓
Foundation          Quang.DesignPattern, Quang.Utilities.*, Quang.Persistence
```

- `BlockDrag` must never reference `BlockDrag.UI`.
- Packages must never reference `BlockDrag` or `BlockDrag.UI`.
- Third-party vendor assemblies with no dependencies (e.g. `MOST_HapticFeedback`) sit at the Foundation layer; both `BlockDrag` and `BlockDrag.UI` may reference them. Every device vibration goes through `Gameplay.BlockDrag.Haptics.Play` (`BlockDrag/Effects/Haptics`), which skips it when `GameData.setting.hapticOff` is set — never call `MOST_HapticFeedback.Generate*` directly.
- `BlockDrag.UI` talks to gameplay through `Locator` contracts (below), not through concrete gameplay singletons.

## Extending Package Assemblies (asmref)

Two folders inject game code into package assemblies. Keep them minimal — only code that **must** live there:

- `_BlockDrag/Base` → `Quang.Base`: `partial class GameData` save fields, and game contracts exposed on `Locator` (`IScoreService`, `IBoardSessionService`, `Locator.BlockDrag.cs`), plus `ScoreGain`/`ScoreSource` carried by `IScoreService.OnScoreGained`.
- `_BlockDrag/Data` → `Quang.Data`: `partial class GameplayData` tunables and the `ITEM` enum it uses (plus Odin type-name bindings for the pre-migration asset).
  - `partial class DataManager` (`DataManager.BlockDrag.cs`): the game's single `TryGetGameSOData<T>` implementation. It serializes and returns `GameplayData` and `BlockColorPaletteSO`. Register any further game ScriptableObject that must be a `DataManager` field here.
  - `BlockColorPaletteSO`: the random block colour set. It lives here, not in `BlockDrag/Config`, because a `DataManager` field must be a type `Quang.Data` can see. Gameplay reads it through `Locator.Data.GetSOData<BlockColorPaletteSO>()`.

Everything else (shape data, score config, level schema, gameplay logic) belongs to the `BlockDrag` assembly.

## Gameplay Structure (`BlockDrag`)

- `Board/BlockBoard` — pure C# board rules: occupancy, placement checks, full-line detection. Unit-tested; no Unity objects.
- `BlockGrid` — presentation of the board: cell GameObjects, indicator, clear animations. Delegates rules to `BlockBoard`.
- `BlockShape` (implements `IShapeFootprint`), `BlockDragHandler`, `BlockSpawner` (implements `IBoardSessionService`).
- Revive flow: when no tray shape fits, `BlockSpawner` raises `OnOutOfMoves` (not `OnGameOver`). `GameplayCanvas` opens `BlockDrag.UI/RevivePopup` if `CanRevive` (once per run, reset by `RestartGame`), otherwise calls `ConfirmGameOver()`. The popup counts down 5s (`Revive/ReviveCountdown`, pure C#, unit-tested; ring = Radial360 fill, red from 2, Skip after 2s). REVIVE → `Revive()` replaces the tray with `HandGenerator.GenerateRevive` (first block always completes a line, via `AssistHandBuilder.BuildRevive`); Skip/timeout/back key → `ConfirmGameOver()`. **`OnGameOver` means the final lose only** — `ScoreManager` (save HighScore) and `BlockDragAnalytics` (`game_lose`) listen to it; `ScoreManager` stops the combo timer on `OnOutOfMoves`. The popup's `TryShowReviveAd` is the hook for a future rewarded ad.
- `ScoreManager` (implements `IScoreService`; raises `OnScoreGained(ScoreGain)` before `OnScoreChanged` so UI can fly `+N` text — `BlockDrag.UI/ScoreFly`: `ScoreFlyManager` pools `TextScoreFly` via `MiniPool`, `GameplayCanvas` counts the score up with `ScoreCountUp`), `Timer/CountdownManager`, `Effects/BlockPlaceEffect`.
- `Spawn/` — pure C# hand generation: `HandGenerator` (weighted, no duplicate shape family, optional line-clear help; routes to assist below the run-start HighScore), `AssistHandBuilder` (builds a hand from a simulated chain of line-clearing placements), `ShapeFamily`, `HandSolver` (hand placeability simulation on a `BlockBoard` copy), `ShapeVariant`, `DifficultyCurve` (difficulty vs. run-start HighScore), `SpawnSettings`, `ShapeWeight`. Unit-tested.
- `Audio/BlockDragAudio` — gameplay sound through `Locator.Audio`: `BLOCK_PLACE` on `BlockGrid.OnShapePlaced`, `LINE_CLEAR` on `OnLinesCleared`, gameplay BGM at `Start`. Clips in `Resource/Audio`, mapping in `_Data/Audio/AudioData.asset`, `_Base/AudioManager.prefab` placed in `LoadStart` (and `GameScene` as an Editor fallback that destroys itself when one already exists).
- `Tutorial/` — first-play tutorial. `TutorialController` (on `Tutorial` in `GameScene`) runs when `TutorialGate.ShouldRun(GameData.tutorialDone, highScore)`; a player who already has a HighScore is marked done. `BlockSpawner.Start` calls `ShouldRun()`/`Begin()` instead of `SpawnNewHand()`. `Begin` calls `BlockGrid.EnsureGenerated()` first, because `BlockGrid.Start` would otherwise regenerate the board after the spawner. It then spawns one `Block_Square` in the middle slot, prefills the "plus" from `TutorialBoardLayout` (pure C#, unit-tested) via `BlockGrid.PlaceStaticBlocks`, and sets `BlockGrid.PlacementFilter` so the shape fits only the centre 2x2. The filter affects `CanPlaceShape` (indicator/placement), never `CanShapeBePlacedAnywhere`. `TutorialHandPointer` (world-space DOTween hand) loops tray → target and hides while dragging. Completion runs on `OnShapePlacedWithCount` (after score is added): it clears the filter, saves `tutorialDone`, and raises `OnTutorialCompleted`. The emptied tray then spawns a normal 3-shape hand. `RestartGame` calls `Cancel()`. `IBoardSessionService.IsTutorialActive` (implemented by `BlockSpawner`) exposes tutorial state to UI; `GameplayCanvas` skips the Perfect Clear background colour change while it is true. The hand runs only while `BlockDragInput` is enabled (`OnInputEnabledChanged`): `GameSceneFlow` disables input while Home/Setting is open, so the hand starts when the player enters gameplay and hides while a popup is open. Dev menu **Tools/BlockDrag/Reset Tutorial** (`Editor/TutorialResetMenu.cs`, `#if UNITY_EDITOR`, compiled into `BlockDrag`) calls `TutorialGate.ResetProgress`, which sets `tutorialDone = false` and `highScore = 0`. In Edit mode it saves through `Database` with `GameData.SaveKey`; in Play mode it saves through `Locator.Data`.
- `Analytics/BlockDragAnalytics` — gameplay events through `Locator.Analytics` (`AnalyticsCategory.Design`): `tutorial_complete` {`score`} on `TutorialController.OnTutorialCompleted`, `game_lose` {`score`, `high_score`} on `BlockSpawner.OnGameOver`, `combo_milestone` {`combo`, `score`} for every multiple of 5 the combo passes (`ComboMilestoneTracker`, pure C#, unit-tested; a combo drop starts a new chain). Sits on the `BlockGrid` GameObject in `GameScene`.
- `Config/` — `BlockShapeData`, `ScoreConfigSO`, `ScoreConfig.asset`, `SpawnConfigSO`, `SpawnConfig.asset`. `Level/` — legacy `LevelData` / `LevelDataSO` schema still read by `HomeCanvas`.
- Namespace: `Gameplay.BlockDrag` for all gameplay types.

## Runtime Rules

- Access cross-feature behavior through interfaces exposed by `Locator`; lower layers never depend on concrete UI or gameplay classes.
- Gameplay services register in `Awake` and clear their `Locator` slot in `OnDestroy` only if it still points to themselves. Consumers bind to the current value and rebind on `Locator.ScoreChanged` / `Locator.BoardSessionChanged` so registration order does not matter.
- Treat `.asmdef` and `.asmref` files as the real module boundaries. Folder names alone do not define assembly ownership.
- Keep static tuning in ScriptableObjects, mutable player state in `GameData`, and level definitions in `Resources/LevelData/Lvl_<index>`.
- Follow the UI lifecycle: `Setup → Open → UpdateUI → Show/Hide → Close`. Load reusable canvases through `UIManager` by component type.
- Use direct service calls for commands and queries. Use `GameEventManager` only for broadcasts where publisher and subscriber should remain decoupled.
- Pair every event subscription with unsubscription, normally in `OnEnable`/`OnDisable` or `Awake`/`OnDestroy`.
- Reuse `SimplePool`, `ParticlePool`, or `MiniPool<T>` for frequently spawned runtime objects.

## Current Repository Caveats

- Concrete implementations for several package service contracts may be absent from the scenes; do not assume every `Locator` property is initialized.
- Build Settings lists only `Assets/_Game/_Scenes/Game/GameScene.unity`; `Home`, `LoadStart`, `CryptoLoader` scenes exist but are not in the build.
- `RemoveAdsPopup` and `ShopCanvas` currently contain mostly commented-out behavior and should be treated as incomplete features.

When new evidence conflicts with this document, update the document in the same change that alters the architecture.
