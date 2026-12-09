# Maze-Runner

MazeScape AR is a Unity project for placing a virtual maze on a physical floor and navigating it with a smartphone camera. This scaffold gives the three subsystems a shared grid, a placement contract, and a gameplay lifecycle.

## Open and run the scaffold

1. Clone this repository and add its root folder to Unity Hub. Open it with Unity **6000.0.85f2** and let Unity resolve the packages.
2. Open `Assets/MazeScape/Scenes/DesktopDemo.unity` and press **Play**.
3. Press **Enter** to start. The cyan marker starts at `(0,0)`. Right is blocked. Use Up three times and Right three times to reach the green goal.
4. Press **R** to restart the same maze, **P** to pause, or **H** for a hint. In a running game, press **T** to simulate lost tracking. Movement pauses. Press **T** again and **Enter** to resume from the last valid cell.

The desktop scene uses a fixed route and simulated placement. Use **WASD** to test continuous movement. Walking through a wall applies a penalty and requires returning to the last valid cell. Run **MazeScape → Run Gameplay Checks** in the Unity menu for automated checks of camera movement, recovery, scoring, and saved results. The AR scene and platform XR providers are part of the AR workstream.

For camera-driven play, initialize `GameInputController` with the tracked camera transform, an `IPlacementSource`, and an `IMazeGenerator`. Pass an optional next-cell hint callback backed by the maze pathfinder. The controller samples the camera every frame and starts the timer when the player enters the start cell after placement.

## Team branches

| Subsystem | Branch | Scripts under `Assets/MazeScape/Scripts/` | Implementation |
|---|---|---|---|
| AR and placement | `ar-development` | `AR/` | Floor raycasts, footprint validation, preview, anchoring, tracking and reset |
| Maze generation | `maze-generation` | `Maze/` | Seeded DFS, difficulty, geometry, BFS pathfinding and hints |
| Gameplay | `gameplay` | `Gameplay/` | Camera position, movement segment validation, recovery, timer, scoring and persistence |

Branch from the scaffold and use separate test scenes for each subsystem. Submit pull requests to `main` and coordinate changes to the shared contracts before merging.

## Integration contracts

- **AR → maze.** Implement `IPlacementSource`. Return a confirmed world-space pose after validating the footprint and resolving any anchor request. `GameSession` calls `MazeBuilder.Build(position, rotation, size, seed)`, then parents the root to the optional anchor while preserving its world pose. The placement source owns the anchor and cancels pending work when reset.
- **Maze → gameplay.** Implement `IMazeGenerator.GenerateMaze(size, seed)` and inject it into `MazeBuilder`. `MazeLayout` owns passage data. Use `Inside` and `CanMove` for in-bounds, adjacent transitions. Add the planned BFS path API on the maze side. Use `GridPosition`, `Cell`, and `CellToWorld` to handle the maze root's rotation and translation.
- **Tracking and reset.** The session reads `IPlacementSource.IsTracking` before placement or start and during gameplay. Resume requires tracking and a return to the last valid cell. `GameSession.Reset()` clears geometry before asking the placement source to release its anchor. Desktop movement checks one neighboring cell per input. Camera-driven gameplay needs to check every edge crossed by a sampled movement segment.

Unity X and Z are the maze axes, with +Z north and +X east. The root is the center of cell `(0,0)`. Logical cells use `Vector2Int(x,z)`. The world-to-grid transform divides maze-local X and Z by the shared 0.8 m cell size and adds 0.5 on both axes. Floor each coordinate to get the cell index. Easy, Normal, and Hard use 3×3, 4×4, and 5×5 grids.
