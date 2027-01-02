# ProjectProceduralPlaytime

An infinite, Backrooms-style procedurally generated underground world in Unity. Two pipelines exist: **Structures** (default layout: a facility of sectors and links that grows door by door from a single entrance hall, see `DESIGN.md`, section 18; the older layout, a tree of sites on a 640 m grid with spiral shafts and trunks, stays as `WorldDefinition.ShaftSites`, sections 12 and 16; `ChunkStreamer3D.layout` selects) and **LegacyGrid** (the old cell grid with levels and volumes). Keep the Legacy code and its tests green. The `WorldMode` object in the scene selects which one runs.
**v1.0 goal:** an endless walkable world that is deterministic, hidden behind fog, and stays fast by loading and unloading chunks around the player. `DESIGN.md` is the index of the design decisions; the sections live in `docs/design/`.

Before any content or rule work (rooms, regions, departments, growth rules), read `docs/LORE.md`.

## Token kuralları
- `docs/arsiv/` okunmaz (terminalle de: `cat`, `grep`, `sed` yok). Gerekirse kullanıcıya sorulur.
- `DESIGN.md` dizinden ibarettir; yalnızca işle ilgili bölümün dosyası okunur.
- 500 satırdan uzun dosyada önce ara, sonra yalnızca gereken satır aralığını oku.
- Ara adımlarda `-testFilter` ile yalnızca ilgili testler koşulur; EditMode ve PlayMode tam koşusu iş sonunda birer kez.
- Test logunun tamamı okunmaz; yalnızca başarısız testler ve `error CS` satırları.

## Görsel denetim
- Ekran görüntüsü alınmaz, çekim testi çalıştırılmaz, PNG okunmaz; yalnızca kullanıcı açıkça isterse. Doğruluk kod, sayı ve testle denetlenir.
- `docs/hedef/` içinden promptta adı geçen resim iş başına bir kez okunabilir.
- İş sonunda en fazla 10 maddelik "oyunda şuna bak" listesi verilir.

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
- The **skeleton** (shafts, ramps, interior bridges, trunks, spawn, skeleton doors) must be a **pure function** of `(worldSeed, chunk/cell coordinate)`. Same input → identical output, always, regardless of load order.
- **Behind doors** (M8, `DESIGN.md` section 16): nothing exists until the player tries to open the door. Then `GrowthEngine` decides once, in that frame, and writes the decision to the ordered `WorldLedger`. The decision is permanent. Same seed + same opening order → identical ledger. The piece type comes from hash(seed, socket id), so it does not depend on the order. Socket ids are derived from the path, never from the opening order. Never precompute or store anything behind an unopened door.
- Generation code uses **only our own hash function** (`docs/design/09-kesin-kararlar.md`). Never use `UnityEngine.Random` or `System.Random` there.
- Structural decisions (kind, count, edge state, sizes) use integers only (1/16 m units). They must never depend on the result of float trigonometry.

## Performance
- No per-frame allocations in generation/streaming code.
- No `Find*` or `GetComponent` inside `Update`; cache references.
- Chunk loading is spread across frames (budget per frame), never all at once.
- Chunk views (merged meshes and colliders) are pooled. No GameObject per wall; an empty 3D chunk has no GameObject at all. In Structures, only cells the player can see (or that sit right behind a closed door) are built.

## Unity safety
- Never hand-edit `.unity`, `.prefab`, `.mat`, `.meta` or `ProjectSettings/*` files.
- For Editor-side work (creating prefabs, assigning references, layers, tags), give the user a step-by-step list instead.
- Exception: the scene, its materials and the settings assets are written by the setup menus in `Assets/_Project/Editor/` through the Unity API (menu or batchmode `-executeMethod`). They must stay idempotent. Whenever a menu changes, run it in batchmode yourself, read the scene diff and commit `SampleScene.unity`. Names, methods and what each one writes: `docs/derlemeler-ve-menuler.md`.
- Never create or delete `.meta` files. If a file is moved, its `.meta` moves with it (prefer moving inside the Editor).

## Working with the user
The user is a beginner learning C# and Unity. At the end of every task, provide:
- **(a)** what you did,
- **(b)** why you did it that way,
- **(c)** what the user must do in the Editor,
- **(d)** how to test it.

Work in small steps. Ask before any large refactor.

## Existing player code
The player (Rigidbody capsule + `Assets/_Project/Scripts/Player/CharacterMovement.cs`) was written by the user. **Do not rewrite it without asking.** Mouse look lives separately in `PlayerLook.cs`. The old `Character_Controller.cs` has been deleted.

## Assemblies
`Core` (pure C#, `noEngineReferences`, no MonoBehaviours) ← `World` ← `Tests.EditMode`, `Tests.PlayMode`. All names start with `ProjectProceduralPlaytime.`; reference assemblies by name, not by GUID. Player code has no `.asmdef` (`Assembly-CSharp`); World gets the player as a `[SerializeField] private Transform` and never references Player. Contents per assembly and key entry points: `docs/derlemeler-ve-menuler.md`.

## Tests
What each test covers, and how to run them: `docs/testler.md` (read it before writing or changing a test).
- Never change test thresholds or `WorldSettings` defaults just to make a test pass.
- Golden values and digests (hash, skeleton) are never updated; fix the code, because a new value changes every existing world.
- Tests must never call `Camera.Render()` without a target texture: in batchmode that crashes Unity.
- Run in batchmode with the Unity Editor closed: `Unity.exe -batchmode -nographics -projectPath <root> -runTests -testPlatform EditMode|PlayMode [-testFilter <names>] -testResults <xml> -logFile <log>`. Never add `-quit` to a test run.
- Exit code 0 = all passed, 2 = test failures; anything else = it did not run properly.
- Compile check only: `-quit` instead of the test arguments, then search the log for `error CS`.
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
    PlayMode/
  Editor/
  Prefabs/
  Materials/
  Scenes/
docs/design/         (design sections, one file each; index: DESIGN.md)
docs/arsiv/          (never read, see Token kuralları)
docs/testler.md, docs/derlemeler-ve-menuler.md
docs/LORE.md        (story context, regions and rule rationales; open questions)
docs/ILERIDE.md      (later: cable car, train, freight elevator links; role prefabs)
docs/learning/      (Turkish notes for the user; 10-kendi-odam.md: adding your own room; 11-kapi-acilinca.md: growth on door opening; 12-bolgeler-ve-kurallar.md: regions and rule rows)
```
Create folders only when a file goes into them; no empty folders. Don't move existing assets without asking.

## Git workflow
- Each task goes on its own branch (`feature/...`, `fix/...`, `chore/...`, `docs/...`). Never commit directly to `main`.
- Before starting a branch: `git switch main` and `git pull`. If `main` is not clean, stop and ask.
- Before touching anything under `Assets/`, `ProjectSettings/` or `Packages/`, check that the Unity Editor is not running (`tasklist | findstr /i Unity.exe`; Unity Hub is fine). If it is running, STOP and ask the user to close it (Unity rewrites scene/settings files while open).
- When work is done: commit, summarize, give Unity test steps, then WAIT for the user to say the test passed. Exception: if only `.md` files changed, merge without waiting.
- After approval: `git switch main`, `git pull`, `git merge --no-ff <branch>`, `git push origin main`, then delete the branch locally (`git branch -d`) and on the remote if it exists. No pull requests.
- Never: force push, `git reset --hard`, rewrite pushed history, delete unmerged branches, or merge with uncommitted changes. On a merge conflict, stop and show it.
