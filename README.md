# Maze-Runner

MazeScape AR is a Unity project for placing a virtual maze on a physical floor and navigating it with a smartphone camera. This scaffold gives the three subsystems a shared grid, a placement contract, and a gameplay lifecycle.

## Run the integrated AR maze

1. Open the repository in Unity **6000.6.12f1**. This integration branch uses AR Foundation and ARKit **6.6.2**.
2. Open `Assets/MazeScape/Scenes/RoomMaze.unity`. On Windows, use Play Mode with XR Simulation enabled for the desktop target. The simulation camera uses right mouse drag to look and WASD to move.
3. Scan the floor. Open **Layout options** and use **Compact**, **Standard**, or **Wide** to change the passage width. Rotate the preview or tap **New layout** to change its passages. On a supported LiDAR iPhone, the app excludes cells intersecting the scanned room mesh. Aim at the floor near furniture and use **Mark obstacle** to add exclusions. Check the entire outline before tapping **Place**.
4. Step onto the cyan start marker to start the timer, then follow the passages to the lime exit. The overhead map shows the maze walls, both markers, and your position and heading as a white arrow. Use **Hint** to mark the next legal cell, **Restart** to replay the layout, **Edit maze** to revise it using your existing scan, or **Rescan room** to start over after the floor or furniture changes.

The layout uses square cells at 0.8 m, 0.95 m, or 1.1 m, with extra clearance around the detected floor edge. It supports irregular outlines and holes, and selects one connected region near the player. Shape and obstacle exclusions determine which cells are available. The same seed and scanned grid reproduce the passages. Rounded, narrow, or incompletely scanned areas may leave too little room for a maze. Keep the walking area clear and mark objects the scan missed.

For an iPhone test on a Mac, install iOS Build Support and Xcode, switch to iOS in **File → Build Profiles**, enable ARKit, run **XR Plug-in Management → Project Validation**, and build the included `RoomMaze` scene. Open the generated Xcode project, configure its signing team, select the connected iPhone, and press Run. Grant the app camera access. The phone's tracking drives movement. A device test is still required.

In **MazeScape**, run **Room Maze Checks**, **Maze Engine Checks**, **Gameplay Checks**, and the footprint checks. `PlacementLab.unity` remains available for independent AR placement tests.

## Run the desktop maze demo

1. Open the repository in Unity **6000.6.12f1** and let Unity resolve the packages.
2. Open `Assets/MazeScape/Scenes/DesktopDemo.unity` and press **Play**.
3. Press **Enter** to start at `(0,0)` and use the **arrow keys** to reach the green exit. Press **H** to see the next step on the shortest path.
4. Press **1–3** to select a difficulty, **N** for a new seed, or **R** to reset the current maze. Press **T** to simulate tracking loss and **T** then **Enter** to resume.

The desktop scene uses procedural mazes and simulated placement. In the editor, **MazeScape → Run Maze Engine Checks** verifies 300 seeds and their geometry.

## Team branches

| Subsystem | Branch | Scripts under `Assets/MazeScape/Scripts/` | Implementation |
|---|---|---|---|
| AR and placement | `Kritheek` | `AR/` | Floor raycasts, footprint validation, preview, anchoring, tracking and reset |
| Maze generation | `Dhimanth-maze-generation` | `Maze/` | Seeded DFS, difficulty, geometry, BFS pathfinding and hints |
| Gameplay | `reshwanth-reddy/gameplay` | `Gameplay/` | Camera position, movement segment validation, recovery, timer, scoring and persistence |

Branch from the scaffold and use separate test scenes for each subsystem. Submit pull requests to `main` and coordinate changes to the shared contracts before merging.

## Integration contracts

- **AR → maze.** In `RoomMaze`, `RoomMazePlanner` selects connected, unobstructed cells from the floor scan. The placement controller anchors the plan, rechecks it, and hands its layout to `MazeBuilder.BuildLayout`. The AR placement controller owns the anchor and pending requests.
- **Maze → gameplay.** `MazeLayout` owns active cells and passage data. `Inside` excludes holes and blocked areas. `CanMove` handles adjacent transitions, `FindPath` returns the shortest route, and `MazeHintSystem.TryGetHint` provides its next step. Square desktop layouts remain reproducible through `MazeGenerator.GenerateFromSeed`.
- **Tracking and reset.** `ARRoomGame` starts a session with the built, anchored room maze and feeds the tracked camera position into `GameSession.UpdatePlayer`. The movement validator checks every crossed grid edge. The AR controller clears geometry and session state before releasing the anchor on reset.

Unity X and Z are the maze axes, with +Z north and +X east. The root is the center of grid coordinate `(0,0)`. The room maze's start cell is selected near the player and can have different coordinates. Logical cells use `Vector2Int(x,z)`. World-to-grid conversion divides maze-local X and Z by the layout's cell size and adds 0.5 on both axes. Floor each coordinate to get the cell index.
