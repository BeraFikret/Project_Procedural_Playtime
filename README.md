# Project Procedural Playtime

An endless, procedurally generated **underground laboratory** in Unity: brutalist, liminal, and deep. Spiral shafts up to **3 km deep**, corridors, chambers and rooms are generated around the player as they walk, and nothing is stored in advance. The same seed always produces the same world.

> 🚧 **Work in progress.** Everything is flat grey placeholder geometry on purpose. Right now the focus is the world generator itself. Textures (my own pixel art), models and creatures come later.

## ✨ Features

- **Infinite, deterministic world:** every structure is a pure function of `(seed, coordinate)` using a custom 64-bit hash. Walk away and come back, and the exact same walls are there.
- **Sites on a 640 m grid:** each site has a spiral shaft (64 / 128 / 256 m wide, 300–3000 m deep), trunk corridors to neighbouring sites and rooms branching off. Together the sites form a tree, so every part of the world can be reached from spawn.
- **Chunk streaming:** 3D chunks (64 × 32 × 64 m) load and unload around the player within a per-frame time budget, with pooled merged meshes and no GameObject per wall.
- **Portal-based visibility:** only rooms the player can actually see (or that sit right behind a closed door) are built and drawn. Closed doors hide everything behind them, so the world never looks like floating islands.
- **Sliding doors** whose state is remembered as a small delta on top of the generated world.
- **Noclip debug flight** (up to 1200 m/s) for exploring deep shafts.
- **443 automated tests** (EditMode + PlayMode): determinism, hash golden values, chunk borders, reachability, streaming budgets, a 300 m/s flight down a 3000 m shaft, and more.

## 🎮 Controls

| Key | Action |
|---|---|
| `W A S D` | Move |
| `Space` | Jump |
| `Left Shift` | Sprint (uses stamina) |
| `E` | Open / close a door |
| `V` | Toggle noclip (Editor and development builds only) |
| `B` | Noclip: switch between "all cells" and portal visibility |
| Mouse wheel | Noclip: change flight speed |
| `F3` | Debug HUD |

## 🛠️ Tech

- **Unity 6.6** (6000.6.7f1), **URP 17.6**, **C#**
- Pure C# core assembly with no engine dependencies (hash, generation, planners), plus a separate Unity layer for streaming and rendering
- Unity Test Framework for EditMode and PlayMode tests

## ▶️ Running it

1. Open the project in **Unity 6000.6.7f1**.
2. Run `Tools > ProjectProceduralPlaytime > Setup Streaming Scene` once.
3. Press **Play**.

## 📚 Docs

- [`DESIGN.md`](DESIGN.md): all design decisions (Turkish)
- [`docs/learning/`](docs/learning): my own learning notes for each system (Turkish)

## 🗺️ Roadmap

- [x] Player movement (WASD, jump, sprint, stamina)
- [x] Infinite chunk-based world with streaming
- [x] Shafts, corridors, rooms, doors and visibility
- [x] Kilometre-deep shafts and noclip
- [ ] Catwalks and stairs filling the big shafts, more lab rooms and test chambers
- [ ] Pixel-art textures and lighting
- [ ] Hand-made models (Blender)
- [ ] Creatures

---

Made by [Bera Fikret](https://github.com/BeraFikret) · Bursa Uludağ University, Computer Engineering
