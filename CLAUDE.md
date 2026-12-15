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
Planned assemblies. The `.asmdef` files **do not exist yet**; they are created in the first generation milestone, not before.

| Assembly | Contents | References |
|---|---|---|
| `ProjectProceduralPlaytime.Core` | Pure C#, independent of Unity: hash, coordinate math, ChunkData generation. No MonoBehaviours. | none |
| `ProjectProceduralPlaytime.World` | World MonoBehaviours. Gets the player as a `[SerializeField] private Transform`, so it needs no reference to Player. | Core only |
| `ProjectProceduralPlaytime.Player` | Player code | no project assemblies |
| `ProjectProceduralPlaytime.Tests.EditMode` | EditMode tests | Core |

Tests use the Unity Test Framework (EditMode) and must cover:
- **Determinism:** same seed + coordinate → exactly identical ChunkData.
- **FloorDiv:** including negative values (required cases are in `DESIGN.md`, section 9).
- **Hash distribution.**
- **Chunk borders:** neighbouring chunks agree on the wall decision for their shared edge.

## Folder layout (target)
```
Assets/_Project/
  Scripts/
    Player/
    World/
    Core/
  Prefabs/
  Materials/
  Scenes/
```
Create folders only when a file goes into them; no empty folders. Don't move existing assets without asking.

## Git
- Never push, never force, never rewrite history. The user pushes.
- Work on a branch, not directly on `main`.
