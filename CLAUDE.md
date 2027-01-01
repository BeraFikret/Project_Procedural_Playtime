# ProjectProceduralPlaytime

An infinite, Backrooms-style procedurally generated underground world in Unity. Two pipelines exist: **Structures** (default layout: a facility of sectors and links that grows door by door from a single entrance hall, see `DESIGN.md`, section 18; the older layout, a tree of sites on a 640 m grid with spiral shafts and trunks, stays as `WorldDefinition.ShaftSites`, sections 12 and 16; `ChunkStreamer3D.layout` selects) and **LegacyGrid** (the old cell grid with levels and volumes). Keep the Legacy code and its tests green. The `WorldMode` object in the scene selects which one runs.
**v1.0 goal:** an endless walkable world that is deterministic, hidden behind fog, and stays fast by loading and unloading chunks around the player. See `DESIGN.md` for the design decisions.

Before any content or rule work (rooms, regions, departments, growth rules), read `docs/LORE.md`.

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
- Generation code uses **only our own hash function** (see `DESIGN.md`, section 9). Never use `UnityEngine.Random` or `System.Random` there.
- Structural decisions (kind, count, edge state, sizes) use integers only (1/16 m units). They must never depend on the result of float trigonometry.

## Performance
- No per-frame allocations in generation/streaming code.
- No `Find*` or `GetComponent` inside `Update`; cache references.
- Chunk loading is spread across frames (budget per frame), never all at once.
- Chunk views (merged meshes and colliders) are pooled. No GameObject per wall; an empty 3D chunk has no GameObject at all. In Structures, only cells the player can see (or that sit right behind a closed door) are built.

## Unity safety
- Never hand-edit `.unity`, `.prefab`, `.mat`, `.meta` or `ProjectSettings/*` files.
- For Editor-side work (creating prefabs, assigning references, layers, tags), give the user a step-by-step list instead.
- Facility maps: menu `Tools/ProjectProceduralPlaytime/Yerleşim Haritası Çıkar` (or batchmode `-executeMethod ProjectProceduralPlaytime.EditorTools.FacilityMapMenu.ExportDefaultMaps`) writes PNGs to `Haritalar/` in the project root (gitignored).
- Exception: the streaming scene and its materials are set up by `Assets/_Project/Editor/ProjectSetupMenu.cs` through the Unity API (menu `Tools/ProjectProceduralPlaytime/Setup Streaming Scene`, or batchmode `-executeMethod ProjectProceduralPlaytime.EditorTools.ProjectSetupMenu.SetupStreamingScene`). It must stay idempotent. Whenever the menu changes, run it in batchmode yourself, read the scene diff and commit `SampleScene.unity` (the scene test `SceneSetupTests` checks the ground mask and the required references). The same holds for `ModuleExamplesMenu.cs` (`Tools/ProjectProceduralPlaytime/Create Module Examples`, or `-executeMethod ProjectProceduralPlaytime.EditorTools.ModuleExamplesMenu.CreateExamples`), which writes the three grey example modules and their library to `Assets/_Project/Prefabs/ModuleTest/`, and for `KitSetupMenu.cs` (`Tools/ProjectProceduralPlaytime/Kit Kur`, or `-executeMethod ProjectProceduralPlaytime.EditorTools.KitSetupMenu.SetupKit`), which fills `Assets/_Project/Models/Kit/Koridor_Kiti.asset` from the FBX, creates the materials in `Assets/_Project/Materials/Kit/` and links the kit in the scene (existing materials and area rows are kept), and for `LightingSetupMenu.cs` (`Tools/ProjectProceduralPlaytime/Işık Kur`, or `-executeMethod ProjectProceduralPlaytime.EditorTools.LightingSetupMenu.SetupLighting`), which writes the shadow atlas, SSAO and Volume values to `Assets/Settings/`, and for `AtmosphereSetupMenu.cs` (`Tools/ProjectProceduralPlaytime/Atmosfer Kur`, or `-executeMethod ProjectProceduralPlaytime.EditorTools.AtmosphereSetupMenu.SetupAtmosphere`), which creates `Assets/_Project/Settings/Atmosfer.asset`, adds `Flashlight`, `BodycamView` and `PowerEvent` to the scene and turns on URP screen space reflection (define `URP_SCREEN_SPACE_REFLECTION`).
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

## Assembly and test plan
| Assembly | Status | Contents | References |
|---|---|---|---|
| `ProjectProceduralPlaytime.Core` | exists (`Scripts/Core/`) | Pure C#, independent of Unity (`noEngineReferences`): coordinates, hash, ChunkData generation, LRU cache, wall/floor/ceiling geometry, streaming planners, object pool; prism rooms, cells, portals, door state, visibility, shafts, ramp planner and clipped geometry (`Structures/`); vertical (Y) index `VerticalRuns` (`Structures/`); sockets: `Socket`, data-driven `SocketTypeCatalog`, extra openings per wall and floor/ceiling holes (`RoomOpening`), locked doors, `IDoorLocks`, `DoorPlacement`, `SocketResolver`, door/vent model standard `CoverStandard` (`Structures/`); modules: `ModuleDefinition` with Turkish validation, `ModuleCatalog`, `ModulePlacement` (`Modules/`); site layer pipeline (`ISiteLayer`, `SiteContext`, `WorldDefinition`; shaft, trunk, spawn and landing layers in `Sites/Layers/`), site grid, tree, shaft variants with fixed 28 m sections, trunks with side doors, landing doors on shafts, site cache, structure source with background site generation and growth (`Sites/`); growth on door opening: `WorldLedger` (ordered, text format, spatial index), `GrowthEngine` (rules a-d, warm-up), `IGrowthTemplate` for procedural pieces and baked modules (`GrowthTemplates`, `GrowthCatalog`), data-table rules (`GrowthRuleTable`), skeleton volumes from the seed (`SkeletonVolumes`) (`Growth/`); context and rules: `LoreCatalog` (rule rows), `LoreRule`/`LoreCondition` data rows applied by `LoreGrowthRules` (`Lore/`); facility layout (`Facility/`, `DESIGN.md` section 18): `FacilityCatalog` (areas, size classes, link types, landing rules), `FacilityPlanner` (door roles, parcels, sectors, loops, landings, links), `FacilityState` (built from ledger notes), `FacilityExplorer`, `FacilityMetrics`, `FacilityMap` (per-floor map pixels); corridor and stair kit (`Kit/`, `DESIGN.md` section 20): `KitPlanner` (cell → placements, collider boxes, lamp list), `KitStairPlanner`, `KitHistory` (wear; looks only at earlier ledger pieces), lamp states (`KitLampStates`, `KitLighting`; section 21), second kit and water (`KitDecorPlanner`, `KitClutterPlanner`, `KitWater`, data `KitDecorRule`; section 22; never changes a kit 1 decision). No MonoBehaviours. | none |
| `ProjectProceduralPlaytime.World` | exists (`Scripts/World/`) | Chunk streaming (`ChunkStreamer` = Legacy, `ChunkStreamer3D` = Structures, streams (chunk, cell) parts; `FarRing` = LOD, collider-free far ring out to the 512 m fog; background prefetch of interior bands), sliding doors to the door model standard (frame on both sides, two leaves; `DoorModelSet` models or grey boxes), door requests (`ChunkStreamer3D.RequestOpen(DoorAddress, requester, force)` / `RequestClose`: one entry point for player and later monsters; a set of pending doors, decided at the end of the frame in (frame, door id) order within the frame budget, doors out of view open in state at once) and `DoorInteractor` (sits on the Player object, but its code stays here), mode selector, prefab modules (`ModuleAuthoring`, `ModuleSocket`, `ModuleAiNode`, `ModuleFurnitureSlot`, `ModuleAsset`, `ModuleLibrary`, `ModuleBaker`, pooled `ModuleViewSet`), GameObject pools, background collider baking, fog/light, debug HUD (also the player's region and the rules applied to the last door), facility data `LoreAsset` and `AreaAsset` (ScriptableObjects; rows `LoreRuleData`, `LinkTypeData`, `LandingRuleData`), module role `ModuleRole`, layout selector `WorldLayout`, kit (`KitSet` = parts, materials, area rows; `KitViewSet` = instanced drawing without GameObjects, pooled colliders; K toggles it), lamp lights (`LampLightSet` = distance tiers out to 220 m, blended by distance: 8 + 24 shadowed, unshadowed, one light per 8 m slice; `CellLayers` = rendering layer per cell, never shared within 12 m; `LampPalette`, `LampFlicker`; L toggles the old grey look; section 21), atmosphere (section 22, numbers in `AtmosphereSettings`): `Flashlight` (F), `PowerEvent` (H; `Begin`/`End`/`IsRunning`/`Started`/`Ended` are the entry point for later monsters and sound), `BodycamView` (J; sways the camera only while rendering), `WaterMesh`, `KitMover` (parts recomputed every frame), `FloorPalette` (painted floor per area), `LampSensor` (sensor corridors), `AlarmLightSet` (rotating alarms, only during a power event), `AreaStripes` (door threshold line), gizmo preview, `NoclipController` (V/B/N/wheel; N jumps to the nearest shaft of the next fill type; Editor and Development builds only; sits on the Player object and disables `CharacterMovement` through a `Behaviour` field, so CharacterMovement itself is untouched). Gets the player as a `[SerializeField] private Transform`, so it needs no reference to Player. | Core, URP runtime |
| `ProjectProceduralPlaytime.Tests.EditMode` | exists (`Tests/EditMode/`) | EditMode tests and their helpers (ASCII map, BFS); scene checks and the growth run with the scene's real `ModuleLibrary` | Core, World |
| `ProjectProceduralPlaytime.Tests.PlayMode` | exists (`Tests/PlayMode/`) | PlayMode smoke tests for streaming and atmosphere | Core, World |
| `ProjectProceduralPlaytime.Player` | planned | Player code | no project assemblies |

Player code has no `.asmdef` yet and compiles into the default `Assembly-CSharp`; `Assets/_Project/Editor/` compiles into `Assembly-CSharp-Editor`. Both see Core and World automatically (`autoReferenced`). Reference assemblies by name, not by GUID.

Tests use the Unity Test Framework. PlayMode tests cover the 3x3 start area, the per-frame budget, re-centering, cancelled builds, identical walls after returning, and bounded object counts; for Structures also cell visibility, door blocking/closing/state, windows, headroom, walking the spiral ramp, railings, the landmark stops (`SiteTour`, now a PlayMode test helper; F5 was removed) and the fall reset; for sites a trunk walk from the root to a neighbour shaft, ramps of two diameters, every door of a room, bounded parts on a long trunk and the bottom of a 3000 m shaft; for noclip passing through a wall and getting collision/gravity back, the B mode (all cells vs portal visibility), the N key, and a 300 m/s flight down a 3000 m shaft with and without the far ring (bounded objects, frame budget, intact ramp collider at the bottom); for movement (`StairPhysicsTests`, `PlayerMotor` mirrors `CharacterMovement`) 30° stairs and the wall ramp at 5 and 7.5 m/s, standing still, jumps on railings/parapets/stairs, no jump against a steep wall or in the air, noclip toggle; for growth (`GrowthDoorTests`) an unresolved door decides in the frame of the attempt (main thread < 4 ms), opens only after what is behind it is built with colliders, and leaving 200 m and returning gives the same ledger and rooms; `DoorRequestTests`: 10 requests in one frame (5 out of view) all enter the ledger in door-id order with 0 collisions, out-of-view doors are open with their rooms in place when visited, and another door opens and closes meanwhile; the stair test walks a grown stairwell; `GrowthChainTests` (real `ModuleLibrary`, 3 seeds): standing still in a grown room, doors are opened 5+ rooms deep and each one moves only when what is behind it is Rendered with colliders (also for a rule (a) connection), plus a 4 vs 8 portal-hop cost measurement, and the same check five pieces deep in the facility layout; for sockets (`SocketTestLayer`) two doors in one wall, a floor hatch, unresolved door/vent/hatch (not locked, no "Kilitli" hint before an attempt, vent/hatch do not open yet) and seeing through an opened extra door; for modules a room built from components, baked and put in a library grows behind a door without any engine C# change (`ModuleBakeTests`); for the far ring no holes, no overlap and no one-frame gap while descending a shaft, only portal-visible cells, and a before/after measurement; for the open-ended support leg (`OpenShaftFallTests`) a jump from the lowest door (exactly 4 wraps, then the fall goes on from the top of the leg: two full rounds, nothing visible changes, landing resets the counters; with `returnToLanding` the last landing, speed cap, nothing inside the approached fog before and after each wrap), no wrap or return with noclip on, and N/Shift+N with noclip off; for the kit (`KitWalkTests`) walks in 3x3 and 5x4 corridors and three floors of stairs, doors waiting for the columns behind them, the K toggle, hidden but colliding grey rails, frame time ≤ 0.5 ms and no allocation when still; for the lights (`LampLightTests`) at most 32 shadowed and 64 atlas units in any frame, manager ≤ 0.3 ms without allocation, no light behind a closed door, ambient per area with a 2 s blend, the L toggle; for the support leg (`SupportLightTests`) darkness from position in the gallery, at most 64 atlas units in total on the ramp, every door light on, and in `OpenShaftFallTests` no light or halo inside the fog at a wrap; for long corridors (`LampLodTests`, real scene, brightness checks need graphics) a lit floor at the far end, no brightness jump while walking, lights complete within 0.2 s, no layer shared within 12 m; `LightingFrameTimeTests` measures five scenes only when `PPP_MEASURE` is set. `ScreenshotCapture` (and `KitScreenshots`, subfolder `Kit`, and `LightingScreenshots`, subfolder `Isik`, and `SupportScreenshots`, subfolder `Ayak`, and `LampLodScreenshots`, subfolder `IsikLOD`, and `AtmosphereScreenshots`, subfolder `Atmosfer`, and `BuildingScreenshots`, subfolder `Bina`) writes screenshots to Desktop/PPP-Screenshots only when `PPP_SCREENSHOTS` is set and graphics are on (run without `-nographics`); otherwise it is skipped. EditMode tests cover:
- **Determinism:** same seed + coordinate → exactly identical ChunkData, with and without the cache.
- **FloorDiv / FloorMod:** including negative values (required cases are in `DESIGN.md`, section 9).
- **Hash:** golden values, uniqueness and distribution. If a golden value test fails, fix the hash code; never update the expected values, because that changes every existing world.
- **Chunk borders:** neighbouring chunks agree on the wall decision for their shared edge.
- **Cache:** eviction order, counters, no allocation on a hit.
- **Streaming:** wall/floor/ceiling placement, load/unload plan and its order, object pool.
- **Structures:** room validity and spacing, analytic area and volume of the meshes, watertight shells, clipping conservation across chunk borders, 3D load/unload plan.
- **Cells:** door ids and state delta, visibility on synthetic graphs, point-to-cell lookup, spawn complex alignment, shaft ramp (slope, continuity, railing, area), cell load plan (tiers, grace period).
- **Sites:** tree (chain reaches the root in tier steps, no cycles), symmetric extra links, shaft variant/depth/cap distribution, RampPlanner on random portal sets, trunk door alignment and heights (root trunks ≥ 7 m below spawn, west ≤ -14 m), collision-free rooms inside their site, nothing below -MaxWorldDepth (3000 m; depths are read from `WorldSettings`), full reachability from spawn, determinism with and without the site cache; fixed shaft sections and slots neighbours agree on, landing doors about one per 28 m (giant) / 14 m (medium) vertically with the walking distance reported, the Y index (VerticalRuns against brute force, query cost independent of shaft length), background (prefetched) sites identical to synchronous ones; background (prefetched) interior bands identical to synchronous ones; bands left empty for lack of a landing ≤ 10% per fill type.
- **Growth:** 10 seeds × 500 random openings: nothing behind unopened doors, 0 collisions (also against skeleton generated later without cache), no lock while the smallest piece (alcove) fits, lock ratio reported; same seed + order → identical ledger, ledger text round trip; same door in a different order → same type; C-shape (aligned second end connects, otherwise grows into free space); decision time < 1 ms on average/p95 and not growing after 2000 pieces; skeleton doors unresolved until tried.
- **Engine:** golden digest of the full skeleton output (3 seeds, [-3,3]²; re-taken once for the M8 skeleton at the user's request; never update the expected values), a test-assembly layer adds cells without touching Core, adding/removing a layer leaves the other layers unchanged, stable layer hash channels; sockets match only on exact equality, rooms with several openings per wall and floor/ceiling holes are closed with the expected volume and clip without loss, extra openings become aligned portals, dangling doors are unresolved (not locked), fixed locks never open and hide what is behind, SocketResolver links aligned pairs without overlaps within its limits and writes lock reasons, linked doors have an aligned cell behind and unlinked doors none, generation and door order do not change sockets; the door model standard (part sizes, 0.8 m slide, partner frame) and room for every open leaf in the world.
- **Modules:** Turkish validation errors (off grid, outside the volume, not facing out, does not fit, pivot, overlapping boxes, missing inner partner, unknown type, duplicate id), integer depth curve.
- **Lore and facility:** default areas and neighbours, landing rules as data (20+ room laboratory → square shaft, 20+ room orphanage → stairs, only a data change changes it), rule rows and relaxation, a rule added only as data, `LoreAsset`/`AreaAsset` round trip; facility acceptance (`FacilityAcceptanceTests`, 10 seeds × 500 openings with the scene's library): 0 collisions, 0 errors, locks ≤ 3%, ≥ 75% single-door rooms, 0 small rooms on a main corridor, ≤ 5% empty corridor ends, loop share reported, 0 access increases without a checkpoint, 0 modules in the wrong area/role or over `maxPerSite`, an openable sector link after 2000 openings, the building rules (`FacilityBuildingRules`/`FacilityBuildingMetrics`: stair and shaft doors open only onto floor corridors, niches only off side corridors or rooms, no empty dead end over 15 m, two exits for 7+ room sectors, no narrow corridor feeding a wide one), same seed + order → same ledger, Write/Read → same world, average decision ≤ 0.15 ms and p99 ≤ 2 ms.
- **Kit** (`KitAcceptanceTests`, 10 seeds × 500 openings): nothing in front of openings or outside the cell, a kit rail for every rail solid, same seed + order → same plan (also after Write/Read and 200 more openings), average wear follows the area order, plan time ≤ 0.3 ms per cell.
- **Kit 2 and water** (`KitDecorTests`, 10 seeds × 500 openings): kit 1 decisions identical with and without kit 2, 1.5 m free in front of doors, a 1.4 m walking lane, no overlaps, same seed + order → same plan (also after Write/Read and 200 more openings). In PlayMode: `PowerEventTests`, `BodycamTests`, `LongCorridorTests` (corridor lit to its end, sensor, alarm, growing water), a walk through a furnished corridor on 3 seeds (`KitWalkTests`). Tests must never call `Camera.Render()` without a target texture: in batchmode that crashes Unity.
- **Support leg lamps** (`SupportLampTests`, 10 seeds): same seed → same lamps, a lit lamp every 40 m on the ramp, nothing below 60 m under the lowest door, openings and 2.2 m headroom free, ratios.
- **Diagnostics:** reachable-cell ratio per seed and an ASCII map, written to the test output; for sites an ASCII tree map, site statistics and generation time/memory.

Never change test thresholds or `WorldSettings` defaults just to make a test pass.

### Running the tests (batchmode)
The Unity Editor must be closed. In PowerShell, from the project root:
```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe"
$testArgs = "-batchmode -nographics -projectPath `"$PWD`" -runTests -testPlatform EditMode -testResults `"$env:TEMP\ppp-test-results.xml`" -logFile `"$env:TEMP\ppp-unity.log`""
$process = Start-Process $unity -ArgumentList $testArgs -PassThru -Wait
$process.ExitCode
```
- Run it twice: once with `-testPlatform EditMode`, once with `-testPlatform PlayMode`.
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
    PlayMode/
  Editor/
  Prefabs/
  Materials/
  Scenes/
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
