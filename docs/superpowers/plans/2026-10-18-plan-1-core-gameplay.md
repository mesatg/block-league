# Block League — Plan 1: Core Gameplay Prototype

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Unity 6 project where the All-Star mode is fully playable in the Editor (drag-drop, clears, combo, sport bonus, assisted generation, tutorial tray, game over, snapshot), with the whole rules core covered by EditMode tests.

**Architecture:** Pure C# `BlockLeague.Core` assembly (`noEngineReferences`) holds every rule; `BlockLeague.Data` maps ScriptableObjects to Core config; `BlockLeague.Game` is a thin SpriteRenderer/Input System view layer driving a `GameSession`. Placeholder square sprites only — real art is Plan 5.

**Tech Stack:** Unity 6000.3.26f1 (template `com.unity.template.2d-cross-platform`, URP 2D), C#, Input System, uGUI + TextMeshPro, Unity Test Framework (NUnit).

**Spec:** `docs/specs/2026-10-18-block-league-v1-design.md` (§3 and §6 are implemented here).

**Plan series (each its own plan, written after the previous one ships):**
1. Core gameplay prototype ← this plan
2. Economy core + save system (Wallet, Inventory, Shop, DailyReward, Offers, AdPolicy, encrypted save, migration)
3. Screens and flow (Boot/splash, Home, Results, Shop, Daily Reward, Settings, Pause, tutorial overlays, Starter Pack popup)
4. Services (LevelPlay ads, Unity IAP, UMP/ATT consent, Firebase Analytics, haptics)
5. Art and juice (procedural sprite generator, skins, field themes, effects, audio, app icon)
6. Build and release (Android/iOS modules, GitHub Actions + GameCI + fastlane, store listings, privacy policy)

## Global Constraints

- Unity editor: `C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe`; project root = `DreamNinja\BlockLeague` (this repo).
- Portrait only; grid 8x8; tray of 3; no rotation.
- Sports (in this order, index 0–4): Football "GOAL!", Basketball "SWISH!", Tennis "ACE!", Volleyball "SPIKE!", Baseball "HOME RUN!".
- Scoring defaults: 1 pt/placed cell; 10 pt/cleared cell × simultaneous line count × combo multiplier; combo multiplier `1 + 0.5 × (combo − 1)`; combo resets after 3 consecutive non-clearing moves; sport bonus ≥6/8 same sport ×1.5, 8/8 "PERFECT" ×2; Clean Sheet +300.
- Assist defaults: game 1 → 1.0, games 2–5 taper (0.8, 0.6, 0.4, 0.2), then base 0.1; mercy when fill > 70%.
- All randomness through `IRandom`; same seed ⇒ same game.
- `BlockLeague.Core` must not reference UnityEngine.
- All code identifiers and in-game text in English.
- Every commit message ends with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Test command (Editor must be closed for this project):
  `powershell -File tools/run-tests.ps1 -Platform EditMode` (or `PlayMode`); passes when it prints `Failed: 0` and exits 0.

## Review Focus

1. **Dropping a piece partly off the board** (finger near the edge): must be rejected and snap back to the tray, never throw. → Task 9 test `Drop_PartlyOutsideBoard_ReturnsToTray`.
2. **Revive on a board where nothing fits, not even 1x1** (64/64 full): session goes to `Ended`, no exception. → Task 7 test `Revive_FullBoard_Ends`.
3. **App killed and restored mid-game:** the restored session must produce the exact same next tray as the uninterrupted one (RNG state saved). → Task 7 test `Snapshot_Restore_ContinuesSameRandomSequence`.
4. **Last tray piece clears lines, the refilled tray fits nowhere:** game over is detected after the refill, not before. → Task 7 test `Place_RefillThatFitsNowhere_TriggersGameOver`.
5. **Second finger touching during a drag:** ignored; only the first pointer drives the piece. → Task 9 test `SecondPointer_DuringDrag_IsIgnored`.

---

### Task 1: Project scaffold and test runner

**Files:**
- Create: Unity project files at repo root (`Assets/`, `Packages/`, `ProjectSettings/`)
- Create: `.gitignore`, `.gitattributes`, `tools/run-tests.ps1`
- Create: `Assets/_Project/Scripts/Core/BlockLeague.Core.asmdef`
- Create: `Assets/_Project/Tests/EditMode/BlockLeague.Core.Tests.asmdef`, `Assets/_Project/Tests/EditMode/SmokeTests.cs`

**Interfaces:**
- Produces: assembly `BlockLeague.Core` (namespace `BlockLeague.Core`, `noEngineReferences: true`, `autoReferenced: true`); test assembly `BlockLeague.Core.Tests` (EditMode only, references `BlockLeague.Core`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `nunit.framework.dll` precompiled, `defineConstraints: ["UNITY_INCLUDE_TESTS"]`); `tools/run-tests.ps1 -Platform <EditMode|PlayMode>`.

- [ ] **Step 1: Create the project from the 2D cross-platform template in a temp folder, then move its contents into the repo root** (the repo already has `docs/` and `.git`):

```powershell
$u = "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe"
$tpl = "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Data\Resources\PackageManager\ProjectTemplates\com.unity.template.2d-cross-platform-2d-6.1.6.tgz"
& $u -batchmode -quit -createProject "$env:TEMP\BlockLeagueNew" -cloneFromTemplate $tpl -logFile -
```
Move `Assets`, `Packages`, `ProjectSettings` (and any `.vsconfig`) into the repo root. Delete the template's sample scenes/content under `Assets` except `Settings/` (URP assets).

- [ ] **Step 2: Set Player settings** via a one-off batch command or by editing `ProjectSettings/ProjectSettings.asset`: company `Dream Ninja`, product `Block League`, bundle id `com.dreamninja.blockleague` (Android + iOS), default orientation Portrait, Active Input Handling = Input System Package.

- [ ] **Step 3: Add `.gitignore`** (standard Unity: `Library/ Temp/ Obj/ Build/ Builds/ Logs/ UserSettings/ MemoryCaptures/ *.csproj *.sln .vs/ .idea/ TestResults*.xml`) **and `.gitattributes`** (LFS for `*.png *.psd *.wav *.mp3 *.ogg *.ttf *.otf *.fbx`; `*.unity *.prefab *.asset *.meta merge=unityyamlmerge eol=lf`). Run `git lfs install`.

- [ ] **Step 4: Write `tools/run-tests.ps1`**: runs `Unity.exe -batchmode -projectPath <repo> -runTests -testPlatform $Platform -testResults TestResults-$Platform.xml -logFile Logs/test-$Platform.log` (no `-quit`), waits, parses the NUnit XML `test-run` element, prints `Passed: N Failed: M`, exits 1 if failed > 0 or the XML is missing.

- [ ] **Step 5: Create the two asmdefs and a smoke test** `SmokeTests.Core_assembly_is_loadable` asserting `typeof(BlockLeague.Core.CoreAssemblyMarker).Assembly != null` (add an empty `public static class CoreAssemblyMarker` in Core).

- [ ] **Step 6: Run** `powershell -File tools/run-tests.ps1 -Platform EditMode` — Expected: `Passed: 1 Failed: 0`.

- [ ] **Step 7: Commit** `chore: scaffold Unity 6 project with Core assembly and test runner`.

---

### Task 2: Cells, shapes and the standard shape library

**Files:**
- Create: `Assets/_Project/Scripts/Core/Pieces/CellPos.cs`, `PieceShape.cs`, `PieceShapeLibrary.cs`, `Piece.cs`
- Test: `Assets/_Project/Tests/EditMode/PieceShapeTests.cs`

**Interfaces:**
- Produces:
  - `public readonly struct CellPos : IEquatable<CellPos> { int X; int Y; CellPos(int x, int y); }` — X = column left→right, Y = row bottom→top.
  - `public sealed class PieceShape { string Id; IReadOnlyList<CellPos> Cells; int Width; int Height; int CellCount; int Weight; PieceShape(string id, int weight, params CellPos[] cells); }` — constructor normalizes cells so min X and min Y are 0.
  - `public static class PieceShapeLibrary { IReadOnlyList<PieceShape> Standard; PieceShape ById(string id); }` — `ById` throws `KeyNotFoundException` for unknown ids.
  - `public readonly struct Piece { PieceShape Shape; int Sport; Piece(PieceShape shape, int sport); }`

- [ ] **Step 1: Write failing tests**
  - `Constructor_NormalizesCellsToOrigin`: `new PieceShape("t", 1, new CellPos(2,3), new CellPos(3,3))` → cells `(0,0),(1,0)`, Width 2, Height 1.
  - `Standard_ContainsSpecShapes`: ids present: `1x1`, `I2h I2v I3h I3v I4h I4v I5h I5v`, `O2`, `O3`, `R2x3`, `R3x2`, `L0 L90 L180 L270`, `J0 J90 J180 J270`, `T0 T90 T180 T270`, `S_h S_v Z_h Z_v`, `C2_0 C2_90 C2_180 C2_270` (3-cell corner), `C3_0 C3_90 C3_180 C3_270` (5-cell corner).
  - `Standard_CellCounts`: `O3`→9, `I5h`→5, `C2_0`→3, `C3_0`→5, `T0`→4, `L0`→4.
  - `Standard_IdsAreUnique` and `ById_Unknown_Throws`.
  - `Standard_SmallShapesWeighMore`: weight(`1x1`) > weight(`O3`) and weight(`I2h`) > weight(`I5h`).

- [ ] **Step 2: Run** EditMode tests — Expected: FAIL (types missing).

- [ ] **Step 3: Implement the four types.** Weights (relative): 1–2 cells 10, 3 cells 9, 4 cells 8, 5 cells 6, `R2x3/R3x2` 4, `O3` 3.

- [ ] **Step 4: Run** EditMode tests — Expected: all PASS.

- [ ] **Step 5: Commit** `feat(core): add cell, shape and standard shape library`.

---

### Task 3: Board, placement and line clearing

**Files:**
- Create: `Assets/_Project/Scripts/Core/Board/Board.cs`, `Line.cs`, `ClearResult.cs`
- Test: `Assets/_Project/Tests/EditMode/BoardTests.cs`

**Interfaces:**
- Consumes: `CellPos`, `PieceShape`, `Piece` (Task 2).
- Produces:
  - `public readonly struct Line { bool IsRow; int Index; }`
  - `public sealed class LineInfo { Line Line; int DominantSport; int DominantCount; int Length; }`
  - `public sealed class ClearResult { IReadOnlyList<LineInfo> Lines; int UniqueCellsCleared; static ClearResult None; }`
  - `public sealed class Board` with `const int Empty = -1`; `Board(int width, int height)`; `int Width, Height`; `int Get(CellPos p)`; `bool InBounds(CellPos p)`; `bool CanPlace(PieceShape s, CellPos origin)`; `void Place(Piece p, CellPos origin)` (throws `InvalidOperationException` when `!CanPlace`); `ClearResult ClearFullLines()` (finds every full row and column, records each line's dominant sport/count **before** removing, then empties the union of cells); `bool CanPlaceAnywhere(PieceShape s)`; `IEnumerable<CellPos> ValidOrigins(PieceShape s)`; `int FilledCount`; `float FillRatio`; `bool IsEmpty`; `Board Clone()`; `int[] ToArray()` (index `y * Width + x`); `static Board FromArray(int w, int h, int[] cells)`.

- [ ] **Step 1: Write failing tests**
  - `CanPlace_InsideEmpty_True`; `CanPlace_Overlap_False`; `CanPlace_PartlyOutOfBounds_False` (`I3h` at `(6,0)` on 8x8); `CanPlace_NegativeOrigin_False`.
  - `Place_WritesSportIntoCells`; `Place_Invalid_Throws`.
  - `ClearFullLines_SingleRow_ClearsEightCells`: fill row 0 → `UniqueCellsCleared == 8`, `Lines.Count == 1`, row 0 empty afterwards, other rows untouched (no gravity).
  - `ClearFullLines_RowAndColumn_IntersectionCountedOnce`: full row 0 and full column 0 → `UniqueCellsCleared == 15`, `Lines.Count == 2`.
  - `ClearFullLines_ReportsDominantSport`: row 0 = six sport 2 + two sport 4 → `DominantSport == 2`, `DominantCount == 6`.
  - `ClearFullLines_NoFullLines_ReturnsNone`.
  - `CanPlaceAnywhere_FullBoardExceptOneCell`: only `1x1` fits; `I2h` does not.
  - `FromArray_ToArray_RoundTrips`; `Clone_IsIndependent`.

- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement** `Board` backed by `int[]`.
- [ ] **Step 4: Run** — Expected: PASS.
- [ ] **Step 5: Commit** `feat(core): add board with placement and line clearing`.

---

### Task 4: Combo and scoring

**Files:**
- Create: `Assets/_Project/Scripts/Core/Scoring/ScoringConfig.cs`, `ComboTracker.cs`, `ScoreCalculator.cs`, `MoveScore.cs`
- Test: `Assets/_Project/Tests/EditMode/ScoringTests.cs`

**Interfaces:**
- Consumes: `ClearResult`, `LineInfo` (Task 3).
- Produces:
  - `public sealed class ScoringConfig { int PointsPerPlacedCell = 1; int PointsPerClearedCell = 10; float ComboStep = 0.5f; int ComboResetAfterMoves = 3; int SportBonusThreshold = 6; float SportBonusMultiplier = 1.5f; float PerfectMultiplier = 2f; int CleanSheetBonus = 300; }`
  - `public sealed class ComboTracker { ComboTracker(ScoringConfig c); int Combo; int MovesSinceClear; void Register(bool cleared); float Multiplier; void Restore(int combo, int movesSinceClear); }` — `Register(true)`: `Combo++`, `MovesSinceClear = 0`. `Register(false)`: `MovesSinceClear++`; when it reaches `ComboResetAfterMoves`, `Combo = 0`. `Multiplier = Combo <= 1 ? 1 : 1 + ComboStep × (Combo − 1)`.
  - `public readonly struct SportBonus { Line Line; int Sport; bool Perfect; }`
  - `public sealed class MoveScore { int PlacementPoints; int ClearPoints; int CleanSheetPoints; int Total; IReadOnlyList<SportBonus> Bonuses; }`
  - `public static class ScoreCalculator { MoveScore Score(int placedCells, ClearResult clear, float comboMultiplier, bool boardEmptyAfter, ScoringConfig c); }`
- Formula (decided here, spec §3.2): line bonus `b_i` = `PerfectMultiplier` if `DominantCount == Length`, else `SportBonusMultiplier` if `DominantCount >= SportBonusThreshold`, else 1. `ClearPoints = floor(PointsPerClearedCell × UniqueCellsCleared × lineCount × comboMultiplier × mean(b_i))`. `CleanSheetPoints = CleanSheetBonus` only when `lineCount > 0 && boardEmptyAfter`.

- [ ] **Step 1: Write failing tests**
  - `Placement_OnePointPerCell`: 4 cells, no clear → Total 4.
  - `TwoRows_NoBonus_Combo1_Is320`: 16 unique cells, 2 lines, multiplier 1 → ClearPoints 320.
  - `SixOfEight_SingleRow_Is120`: 8 cells, 1 line, dominant 6 → 120; one `SportBonus` with `Perfect == false`.
  - `EightOfEight_SingleRow_Is160_Perfect`.
  - `TwoRows_OneBonus_UsesMean_Is400`: 16 cells, lines b = 1.5 and 1 → 400.
  - `CleanSheet_AddsThreeHundred`; `CleanSheet_NotAwardedWithoutClear`.
  - `Combo_Sequence`: Register(true)→1.0, (true)→1.5, (true)→2.0; then (false),(false) → Combo still 3; (false) → Combo 0, Multiplier 1.
  - `Combo_ClearWithinWindow_Continues`: true, false, false, true → Combo 2.

- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(core): add combo tracking and score calculation`.

---

### Task 5: Deterministic random and the piece generator

**Files:**
- Create: `Assets/_Project/Scripts/Core/Random/IRandom.cs`, `XorShiftRandom.cs`; `Assets/_Project/Scripts/Core/Generation/PieceGenerator.cs`, `ITraySource.cs`
- Test: `Assets/_Project/Tests/EditMode/GeneratorTests.cs`

**Interfaces:**
- Consumes: `PieceShape`, `Piece`, `PieceShapeLibrary` (Task 2), `Board` (Task 3).
- Produces:
  - `public interface IRandom { int Next(int maxExclusive); double NextDouble(); uint State { get; set; } }`
  - `public sealed class XorShiftRandom : IRandom { XorShiftRandom(uint seed); }` — xorshift32; seed 0 is replaced by a fixed non-zero constant. Do **not** use `System.Random` (not stable across runtimes).
  - `public interface ITraySource { Piece[] NextTray(Board board, bool guaranteedFit); uint RngState { get; set; } }`
  - `public sealed class PieceGenerator : ITraySource { PieceGenerator(IReadOnlyList<PieceShape> shapes, int sportCount, IRandom rng, int fairnessRetries = 20); Piece NextPiece(); }`
- `NextTray(board, false)`: 3 weighted pieces; if none fits and retries remain, redraw the whole tray; after retries, replace slot 0 with the largest shape that fits (any sport). `NextTray(board, true)`: every piece must fit on its own; per slot redraw up to retries, then fall back to `1x1`; if even `1x1` does not fit, return the tray anyway (caller handles game over).

- [ ] **Step 1: Write failing tests**
  - `XorShift_SameSeed_SameSequence` (1,000 values); `XorShift_StateRoundTrip_ContinuesSequence`; `XorShift_NextIsInRange`.
  - `NextPiece_SportsRoughlyUniform`: 10,000 draws, 5 sports, each within 20% ± 2%.
  - `NextPiece_RespectsWeights`: 20,000 draws, count(`1x1`) > count(`O3`) × 2.
  - `NextTray_SameSeed_SameTray`.
  - `NextTray_AtLeastOneFits_WhenPossible`: board full except a 2x2 hole; 200 trays, every tray has ≥1 piece that `CanPlaceAnywhere`.
  - `NextTray_GuaranteedFit_EveryPieceFits`: board with a single empty 1x3 strip; every piece fits.
  - `NextTray_GuaranteedFit_FullBoard_ReturnsTrayWithoutThrowing`.

- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(core): add deterministic random and fair piece generator`.

---

### Task 6: Assisted generation and the tutorial scenario

**Files:**
- Create: `Assets/_Project/Scripts/Core/Generation/AssistConfig.cs`, `AssistEvaluator.cs`, `AssistedTraySource.cs`, `TutorialScenario.cs`, `TutorialTraySource.cs`
- Test: `Assets/_Project/Tests/EditMode/AssistTests.cs`, `TutorialTests.cs`

**Interfaces:**
- Consumes: `ITraySource`, `PieceGenerator`, `IRandom` (Task 5); `Board` (Task 3); `ScoringConfig`, `ComboTracker`, `ScoreCalculator` (Task 4).
- Produces:
  - `public sealed class AssistConfig { float[] CurveByGame = {1.0f, 0.8f, 0.6f, 0.4f, 0.2f}; float BaseLevel = 0.1f; int Candidates = 8; float MercyFillThreshold = 0.7f; float MercyLevel = 0.5f; float LevelForGame(int gamesPlayedBefore); }` — index = games played before this one; beyond the array → `BaseLevel`.
  - `public readonly struct TrayEvaluation { bool AllFit; int LinesCleared; int SportBonusLines; float Score; }`
  - `public static class AssistEvaluator { TrayEvaluation Evaluate(Board board, Piece[] tray, ScoringConfig c); }` — for each of the 6 orderings, greedily place each piece at the origin that clears the most lines (tie → lowest Y then X) on a cloned board, then clear; keep the best ordering. `Score = (AllFit ? 100 : 0) + 30 × LinesCleared + 20 × SportBonusLines`.
  - `public sealed class AssistedTraySource : ITraySource { AssistedTraySource(PieceGenerator gen, AssistConfig cfg, ScoringConfig scoring, IRandom rng, float assistLevel); }` — effective level = `max(assistLevel, board.FillRatio > MercyFillThreshold ? MercyLevel : 0)`; with probability = effective level, draw `Candidates` trays and return the best by `Score` (tie → first); otherwise return one plain `gen.NextTray`. `guaranteedFit` delegates straight to the generator. `RngState` covers both its own rng and the generator's (pack as the generator's rng — use a single shared `IRandom` instance for both).
  - `public sealed class TutorialScenario { int[] InitialBoard; Piece[] FirstTray; CellPos[] HintOrigins; int[] HintTrayIndices; static TutorialScenario Default(); }`
  - `public sealed class TutorialTraySource : ITraySource { TutorialTraySource(TutorialScenario s, ITraySource next); }` — first call returns `FirstTray`, later calls delegate to `next`; `RngState` delegates to `next`. A session restored from a snapshot is always built with the plain `AssistedTraySource`, never the tutorial source (the tutorial tray, if still pending, is already inside the snapshot).
- `TutorialScenario.Default()` layout (8x8, sports by index): row 0 = sports `1,2,3,4,1,2` at x0–5, empty x6–7; row 1 = sport 0 at x0–5, empty x6–7; rest empty. `FirstTray = [I2h sport 1, I2h sport 0, O2 sport 2]`; hints: tray 0 → `(6,0)`, tray 1 → `(6,1)`.

- [ ] **Step 1: Write failing tests**
  - `LevelForGame_FollowsCurve`: 0→1.0, 1→0.8, 4→0.2, 5→0.1, 50→0.1.
  - `Evaluate_TrayThatCompletesRow_CountsLine`: row 0 missing x6–7, tray contains `I2h` → `LinesCleared >= 1`, `AllFit`.
  - `Evaluate_TrayThatCannotFit_AllFitFalse`.
  - `Assisted_LevelOne_PicksBestOfCandidates`: with a fixed seed, the returned tray's score ≥ the score of every candidate drawn from an identically-seeded generator.
  - `Assisted_LevelZero_EqualsPlainGenerator` (same seed, same tray).
  - `Assisted_Mercy_RaisesLevelWhenCrowded`: fill 0.8 with level 0 behaves like level 0.5 — over 400 trays, mean evaluation score is higher than the level-0 baseline on the same board.
  - `Evaluate_EightCandidates_Under50ms` (Stopwatch, warm-up first).
  - `Tutorial_HintMoves_ClearThenComboThenPerfect`: apply hint 0 → 1 line cleared, combo 1; apply hint 1 → 1 line cleared, combo 2, one `SportBonus` with `Perfect == true` and sport 0.
  - `TutorialTraySource_SecondCallDelegates`.

- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(core): add assisted tray generation and tutorial scenario`.

---

### Task 7: Game session, game over, revive and snapshots

**Files:**
- Create: `Assets/_Project/Scripts/Core/Session/GameSession.cs`, `SessionState.cs`, `PlaceOutcome.cs`, `GameSnapshot.cs`
- Test: `Assets/_Project/Tests/EditMode/GameSessionTests.cs`

**Interfaces:**
- Consumes: everything from Tasks 2–6.
- Produces:
  - `public enum SessionState { Playing, AwaitingRevive, Ended }`
  - `public sealed class PlaceOutcome { Piece Piece; CellPos Origin; ClearResult Clear; MoveScore Score; int Combo; bool TrayRefilled; bool GameOver; }`
  - `[Serializable] public sealed class GameSnapshot { int Width; int Height; int[] Cells; string[] TrayShapeIds; int[] TraySports; int Score; int Combo; int MovesSinceClear; bool ReviveUsed; int MovesMade; uint RngState; SessionState State; }` — empty tray slot: id `null`, sport `-1`. Public fields so `JsonUtility` can serialize it in Plan 2.
  - `public sealed class GameSession { GameSession(Board board, ITraySource source, ScoringConfig scoring); Board Board; IReadOnlyList<Piece?> Tray; int Score; int Combo; SessionState State; bool ReviveUsed; int MovesMade; bool CanRevive; event Action<PlaceOutcome> Placed; event Action<SessionState> StateChanged; bool TryPlace(int trayIndex, CellPos origin, out PlaceOutcome outcome); void Revive(); void DeclineRevive(); GameSnapshot ToSnapshot(); static GameSession FromSnapshot(GameSnapshot s, ITraySource source, ScoringConfig scoring); }`
- Constructor draws the first tray (`guaranteedFit: false`). `TryPlace` returns false (no state change) when not `Playing`, the index is out of range, the slot is empty or `!CanPlace`. On success: place → `ClearFullLines` → `Combo.Register(cleared)` → `ScoreCalculator.Score` → refill when all 3 slots are empty → game-over check (no remaining piece `CanPlaceAnywhere`) → state `AwaitingRevive` if `!ReviveUsed` else `Ended`. `Revive()` (only when `CanRevive`): `ReviveUsed = true`, tray = `source.NextTray(board, true)`, state `Playing`, then re-run the game-over check (→ `Ended` if still stuck). `DeclineRevive()` → `Ended`.

- [ ] **Step 1: Write failing tests**
  - `TryPlace_Valid_UpdatesBoardScoreAndEmptiesSlot`.
  - `TryPlace_Invalid_ReturnsFalseAndChangesNothing` (occupied, out of bounds, empty slot, bad index).
  - `TryPlace_ThirdPiece_RefillsTray`.
  - `TryPlace_ClearsLine_RaisesPlacedWithClear`.
  - `Place_RefillThatFitsNowhere_TriggersGameOver` (stub `ITraySource` returning `O3`s on a board with no 3x3 space after the last placement).
  - `GameOver_FirstTime_AwaitsRevive`; `Revive_GivesFittingTrayAndResumes`; `Revive_SecondGameOver_Ends`; `DeclineRevive_Ends`.
  - `Revive_FullBoard_Ends` (stub source returns `1x1`s, board 64/64 full).
  - `Snapshot_RoundTrip_RestoresBoardTrayScoreCombo`.
  - `Snapshot_Restore_ContinuesSameRandomSequence`: session A plays 5 fixed moves, snapshot, restore into B with a fresh `PieceGenerator` built from the same shapes; the next tray A draws equals the next tray B draws.

- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(core): add game session with revive and snapshots`.

---

### Task 8: Data assets (sports, mode, config)

**Files:**
- Create: `Assets/_Project/Scripts/Data/BlockLeague.Data.asmdef` (refs `BlockLeague.Core`), `SportDefinition.cs`, `ModeDefinition.cs`, `GameConfigAsset.cs`
- Create: `Assets/_Project/Scripts/Editor/BlockLeague.Editor.asmdef` (Editor only), `DefaultDataBuilder.cs`
- Create (generated): `Assets/_Project/Data/Sports/{Football,Basketball,Tennis,Volleyball,Baseball}.asset`, `Assets/_Project/Data/Modes/AllStar.asset`, `Assets/_Project/Data/GameConfig.asset`
- Test: `Assets/_Project/Tests/EditMode/DataTests.cs` (test asmdef also references `BlockLeague.Data`)

**Interfaces:**
- Produces:
  - `[CreateAssetMenu] public sealed class SportDefinition : ScriptableObject { string id; string displayName; Color color; string celebration; }`
  - `public sealed class ModeDefinition : ScriptableObject { string id; string displayName; SportDefinition[] sports; int width = 8; int height = 8; }`
  - `public sealed class GameConfigAsset : ScriptableObject` with serialized fields mirroring every `ScoringConfig` and `AssistConfig` default; `ScoringConfig ToScoring()`; `AssistConfig ToAssist()`.
  - `DefaultDataBuilder.Build()` (menu `Block League/Build Default Data`, also callable with `-executeMethod BlockLeague.Editor.DefaultDataBuilder.Build`) — creates or overwrites the assets above.
- Sport colors: Football `#3FAE4A`, Basketball `#F28C28`, Tennis `#D4E34A`, Volleyball `#2F7DE1`, Baseball `#E23B3B`. AllStar: id `allstar`, displayName `All-Star`, sports in the Global Constraints order.

- [ ] **Step 1: Write failing tests**
  - `GameConfigAsset_Defaults_MatchCoreDefaults`: every field of `ToScoring()` / `ToAssist()` on a fresh instance equals `new ScoringConfig()` / `new AssistConfig()`.
  - `AllStar_HasFiveSportsInOrder`: load via `AssetDatabase.LoadAssetAtPath`, ids `football, basketball, tennis, volleyball, baseball`, celebrations per Global Constraints, size 8x8.

- [ ] **Step 2: Run** — FAIL. **Step 3: Implement**, then run `Unity.exe -batchmode -quit -projectPath . -executeMethod BlockLeague.Editor.DefaultDataBuilder.Build -logFile -` to generate the assets. **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(data): add sport, mode and config assets for All-Star`.

---

### Task 9: Playable prototype scene

**Files:**
- Create: `Assets/_Project/Scripts/Game/BlockLeague.Game.asmdef` (refs Core, Data, `Unity.InputSystem`, `Unity.TextMeshPro`, `UnityEngine.UI`)
- Create: `Assets/_Project/Scripts/Game/PlaceholderSprites.cs`, `BoardView.cs`, `PieceView.cs`, `TrayView.cs`, `DragController.cs`, `GameController.cs`
- Create: `Assets/_Project/Scripts/Editor/PrototypeSceneBuilder.cs`; generated `Assets/_Project/Scenes/Main.unity` (added to Build Settings)
- Test: `Assets/_Project/Tests/PlayMode/BlockLeague.Game.Tests.asmdef`, `GameplayPlayModeTests.cs`

**Interfaces:**
- Consumes: `GameSession`, `PlaceOutcome`, `SessionState` (Task 7); `AssistedTraySource`, `TutorialTraySource`, `TutorialScenario` (Task 6); `ModeDefinition`, `GameConfigAsset` (Task 8).
- Produces:
  - `PlaceholderSprites.Square` (1x1-unit white sprite, created once at runtime).
  - `BoardView : MonoBehaviour { void Bind(Board board, IReadOnlyList<Color> sportColors); void Refresh(); Vector3 CellToWorld(CellPos p); bool TryWorldToCell(Vector3 world, out CellPos p); void ShowPreview(PieceShape s, CellPos origin, bool valid); void ClearPreview(); Color GetCellColor(CellPos p); }` — preview tints target cells (valid: sport color at 50% alpha; invalid: none) and highlights rows/columns that would complete.
  - `TrayView : MonoBehaviour { void Show(IReadOnlyList<Piece?> tray, IReadOnlyList<Color> colors); PieceView Get(int index); }` — pieces shown at 0.6 scale, scale to 1.0 while dragged.
  - `DragController : MonoBehaviour` — Input System pointer; tracks only the first pressed pointer id (others ignored); lifted piece is offset +1.5 cells upward; on release computes the origin from the piece's (0,0) cell world position; calls `GameController.TryPlaceFromTray`; on failure tweens the piece back to its tray slot.
  - `GameController : MonoBehaviour { GameSession Session; bool TryPlaceFromTray(int trayIndex, CellPos origin); void Restart(); }` — builds `ScoringConfig`/`AssistConfig` from `GameConfigAsset`; seed from `Environment.TickCount`; games-played counter kept in memory for now (persistence is Plan 2); first game uses `TutorialTraySource`; HUD shows `Score` and `COMBO xN` (TextMeshPro); sport bonus shows the sport's celebration text for 1 s; on `AwaitingRevive` the prototype immediately calls `DeclineRevive()` (real revive UI is Plan 3/4); on `Ended` shows "GAME OVER — tap to restart".
  - Camera: orthographic, sized so the 8x8 board fills 90% of screen width, tray below it.

- [ ] **Step 1: Write failing PlayMode tests** (load `Main` scene, wait one frame, find `GameController`)
  - `Scene_Loads_WithSessionPlaying`.
  - `TryPlaceFromTray_UpdatesBoardView`: place tray 0 at its tutorial hint `(6,0)`; row 0 is cleared, so `BoardView.GetCellColor(new CellPos(0,0))` equals the empty-cell color, `GetCellColor(new CellPos(0,1))` equals the Football color, and `Session.Score > 0`.
  - `Drop_PartlyOutsideBoard_ReturnsToTray`: simulate drag of a piece with Input System test fixture (`InputTestFixture`, mouse) released over a world point that puts the piece at `(7,7)` for `O2`; board unchanged, tray slot still filled.
  - `SecondPointer_DuringDrag_IsIgnored`: start drag with touch 1, press touch 2 elsewhere and release it; the piece is still held by touch 1.
  - `Restart_AfterEnded_StartsNewSession`.

- [ ] **Step 2: Run** `tools/run-tests.ps1 -Platform PlayMode` — FAIL.
- [ ] **Step 3: Implement** the view scripts and `PrototypeSceneBuilder.Build()` (creates camera, `BoardView`, `TrayView`, `DragController`, `GameController`, HUD canvas, wires references and assets, saves `Main.unity`, adds it to Build Settings); run it with `-executeMethod BlockLeague.Editor.PrototypeSceneBuilder.Build`.
- [ ] **Step 4: Run** PlayMode and EditMode tests — Expected: both `Failed: 0`.
- [ ] **Step 5: Manual check in the Editor:** open `Main`, press Play in a 1080x1920 Game view, play the tutorial tray (clear, combo, "GOAL!"), play to game over, restart. Take a screenshot for the user.
- [ ] **Step 6: Commit** `feat(game): add playable All-Star prototype scene`.
