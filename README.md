# Maze-Runner

MazeScape AR is a Unity project for placing a virtual maze on a physical floor and navigating it with a smartphone camera. This scaffold gives the three subsystems a shared grid, a placement contract, and a gameplay lifecycle.

## Open and run the scaffold

1. Clone this repository and add its root folder to Unity Hub. Open it with Unity **6000.0.85f2** and let Unity resolve the packages.
2. Open `Assets/MazeScape/Scenes/DesktopDemo.unity` and press **Play**.
3. Press **Enter** to start at `(0,0)` and use the **arrow keys** to reach the green exit. Press **H** to see the next step on the shortest path.
4. Press **1–3** to select a difficulty, **N** for a new seed, or **R** to reset the current maze. Press **T** to simulate tracking loss and **T** then **Enter** to resume.

The desktop scene uses procedural mazes and simulated placement. In the editor, **MazeScape → Run Maze Engine Checks** verifies 300 seeds and their geometry. The AR scene, platform XR providers, and camera tracking are part of the AR workstream.

## Team branches

| Subsystem | Branch | Scripts under `Assets/MazeScape/Scripts/` | Implementation |
|---|---|---|---|
| AR and placement | `ar-development` | `AR/` | Floor raycasts, footprint validation, preview, anchoring, tracking and reset |
| Maze generation | `Dhimanth-maze-generation` | `Maze/` | Seeded DFS, difficulty, geometry, BFS pathfinding and hints |
| Gameplay | `gameplay` | `Gameplay/` | Camera position, movement segment validation, recovery, timer, scoring and persistence |

Branch from the scaffold and use separate test scenes for each subsystem. Submit pull requests to `main` and coordinate changes to the shared contracts before merging.

## Integration contracts

- **AR → maze.** Implement `IPlacementSource`. Return a confirmed world-space pose after validating the footprint and resolving any anchor request. `GameSession` calls `MazeBuilder.Build(position, rotation, size, seed)`, then parents the root to the optional anchor while preserving its world pose. The placement source owns the anchor and cancels pending work when reset.
- **Maze → gameplay.** `MazeBuilder` defaults to seeded DFS and accepts custom `IMazeGenerator` implementations. `MazeLayout` owns passage data. Use `Inside` and `CanMove` for adjacent transitions and `FindPath` for the shortest route. `MazeHintSystem.TryGetHint` exposes its next step. Use `WorldToCell` and `CellToWorld` for positions on the placed maze. The builder's `Seed` is the actual seed selected after difficulty retries. `MazeGenerator.GenerateFromSeed` replays it exactly.
- **Tracking and reset.** The session reads `IPlacementSource.IsTracking` before placement or start and during gameplay. Resume requires tracking and a return to the last valid cell. `GameSession.Reset()` clears geometry before asking the placement source to release its anchor. Desktop movement checks one neighboring cell per input. Camera-driven gameplay needs to check every edge crossed by a sampled movement segment.

Unity X and Z are the maze axes, with +Z north and +X east. The root is the center of cell `(0,0)`. Logical cells use `Vector2Int(x,z)`. The world-to-grid transform divides maze-local X and Z by the shared 0.8 m cell size and adds 0.5 on both axes. Floor each coordinate to get the cell index. Easy, Normal, and Hard use 3×3, 4×4, and 5×5 grids.
