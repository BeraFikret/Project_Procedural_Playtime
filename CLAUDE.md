# ProjectProceduralPlaytime

An infinite, single-floor, Backrooms-style procedurally generated world in Unity.
**v1.0 goal:** an endless walkable world that is deterministic, hidden behind fog, and stays fast by loading and unloading chunks around the player. See `DESIGN.md` for the design decisions.

## Tech
- Unity **6000.6.7f1** (Unity 6.6)
- Render pipeline: **URP 17.6.0** (`Assets/Settings/PC_RPAsset`, `Mobile_RPAsset`, assigned per Quality level)
- Input: Active Input Handling = **Both**. The player code uses the legacy `Input` API; the Input System package (1.20.1) is installed.

## C# conventions
- One class per file; file name = class name.
- PascalCase for types and methods; camelCase for private fields.
- Inspector fields: `[SerializeField] private`, never public fields.
- Namespace: `ProjectProceduralPlaytime.*` (e.g. `ProjectProceduralPlaytime.World`).
- Code comments in **Turkish**, short.

## Determinism (hard rule)
- Procedural generation must be a **pure function** of `(worldSeed, chunk/cell coordinate)`. Same input → identical output, always, regardless of load order.
- Generation code uses **only our own hash function** (see `DESIGN.md`, section 9). Never use `UnityEngine.Random` or `System.Random` there.

## Performance
- No per-frame allocations in generation/streaming code.
- No `Find*` or `GetComponent` inside `Update`; cache references.
- Chunk loading is spread across frames (budget per frame), never all at once.
- Object pooling for wall/floor/ceiling pieces.

## Unity safety
- Never hand-edit `.unity`, `.prefab`, `.mat`, `.meta` or `ProjectSettings/*` files.
- For Editor-side work (creating prefabs, assigning references, layers, tags), give the user a step-by-step list instead.
- Never create or delete `.meta` files. If a file is moved, its `.meta` moves with it (prefer moving inside the Editor).

## Working with the user
The user is a beginner learning C# and Unity. At the end of every task, provide:
- **(a)** what you did,
- **(b)** why you did it that way,
- **(c)** what the user must do in the Editor,
- **(d)** how to test it.

Work in small steps. Ask before any large refactor.

## Existing player code
The player (Rigidbody capsule + `Assets/_Project/Scripts/Player/CharacterMovement.cs`) was written by the user. **Do not rewrite it without asking.** `CharacterMovement` is the only current player script; the old `Character_Controller.cs` has been deleted.

## Assembly and test plan
| Assembly | Status | Contents | References |
|---|---|---|---|
| `ProjectProceduralPlaytime.Core` | exists (`Scripts/Core/`) | Pure C#, independent of Unity (`noEngineReferences`): coordinates, hash, ChunkData generation, LRU cache. No MonoBehaviours. | none |
| `ProjectProceduralPlaytime.Tests.EditMode` | exists (`Tests/EditMode/`) | EditMode tests and their helpers (ASCII map, BFS) | Core |
| `ProjectProceduralPlaytime.World` | planned | World MonoBehaviours. Gets the player as a `[SerializeField] private Transform`, so it needs no reference to Player. | Core only |
| `ProjectProceduralPlaytime.Player` | planned | Player code | no project assemblies |

Until the World and Player `.asmdef` files exist, that code compiles into the default `Assembly-CSharp`, which sees Core automatically (`autoReferenced`). Reference assemblies by name, not by GUID.

Tests use the Unity Test Framework (EditMode). They cover:
- **Determinism:** same seed + coordinate → exactly identical ChunkData, with and without the cache.
- **FloorDiv / FloorMod:** including negative values (required cases are in `DESIGN.md`, section 9).
- **Hash:** golden values, uniqueness and distribution. If a golden value test fails, fix the hash code; never update the expected values, because that changes every existing world.
- **Chunk borders:** neighbouring chunks agree on the wall decision for their shared edge.
- **Cache:** eviction order, counters, no allocation on a hit.
- **Diagnostics:** reachable-cell ratio per seed and an ASCII map, written to the test output.

Never change test thresholds or `WorldSettings` defaults just to make a test pass.

### Running the tests (batchmode)
The Unity Editor must be closed. In PowerShell, from the project root:
```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe"
$testArgs = "-batchmode -nographics -projectPath `"$PWD`" -runTests -testPlatform EditMode -testResults `"$env:TEMP\ppp-test-results.xml`" -logFile `"$env:TEMP\ppp-unity.log`""
$process = Start-Process $unity -ArgumentList $testArgs -PassThru -Wait
$process.ExitCode
```
- Exit code 0 = all passed, 2 = test failures; anything else = it did not run properly (read the log).
- Do not add `-quit` to a test run; Unity may exit before the tests finish.
- Compile check only: replace the `-runTests ... -testResults ...` part with `-quit` and search the log for `error CS`.
- Run `git status` afterwards. Only `.meta` files of newly added files may appear; if anything else changed, ask before committing.

## Folder layout (target)
```
Assets/_Project/
  Scripts/
    Player/
    World/
    Core/
  Tests/
    EditMode/
  Prefabs/
  Materials/
  Scenes/
docs/learning/      (Turkish notes for the user)
```
Create folders only when a file goes into them; no empty folders. Don't move existing assets without asking.

## Git workflow
- Each task goes on its own branch (`feature/...`, `fix/...`, `chore/...`, `docs/...`). Never commit directly to `main`.
- Before starting a branch: `git switch main` and `git pull`. If `main` is not clean, stop and ask.
- Before touching anything under `Assets/`, `ProjectSettings/` or `Packages/`, check that the Unity Editor is not running (`tasklist | findstr /i Unity.exe`; Unity Hub is fine). If it is running, STOP and ask the user to close it (Unity rewrites scene/settings files while open).
- When work is done: commit, summarize, give Unity test steps, then WAIT for the user to say the test passed. Exception: if only `.md` files changed, merge without waiting.
- After approval: `git switch main`, `git pull`, `git merge --no-ff <branch>`, `git push origin main`, then delete the branch locally (`git branch -d`) and on the remote if it exists. No pull requests.
- Never: force push, `git reset --hard`, rewrite pushed history, delete unmerged branches, or merge with uncommitted changes. On a merge conflict, stop and show it.
