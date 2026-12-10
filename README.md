# Maze-Runner

MazeScape AR is a Unity project for placing a virtual maze on a physical floor and navigating it with a smartphone camera. This scaffold gives the three subsystems a shared grid, a placement contract, and a gameplay lifecycle.

## Run the integrated AR maze

1. Open the repository in Unity **6000.6.12f1**. This integration branch uses AR Foundation and ARKit **6.6.2**.
2. Open `Assets/MazeScape/Scenes/RoomMaze.unity`. On Windows, use Play Mode with XR Simulation enabled for the desktop target. The simulation camera uses right mouse drag to look and WASD to move.
3. Scan a clear patch of floor. When its outline appears, choose **Easy**, **Medium**, or **Hard** and check the preview before tapping **Place**. All three start from the same scanned area. Easy has the shortest route, Medium adds cells and steps, and Hard uses the longest route with room for dead ends. **Layout options** lets you change the preferred passage width, rotate the preview, or mark obstacles.
4. Walk to the cyan floor marker to start. The small handheld 3D board stays in view, and its yellow marker shows your position as you walk to the lime exit. The overhead map also shows your position and heading. Use **Hint** for the next legal cell, **Restart** to replay, **Edit maze** to choose another difficulty using the same scan, or **Rescan room** to start over.

The planner selects a connected area inside the detected floor and checks clearance and obstacles. On supported LiDAR iPhones, it also excludes cells that intersect scanned room geometry. In small areas, it subdivides the available cells to fit longer routes. Keep the physical walking area clear and mark objects the scan missed.

For an iPhone test on a Mac, install iOS Build Support and Xcode, switch to iOS in **File → Build Profiles**, enable ARKit, run **XR Plug-in Management → Project Validation**, and build the included `RoomMaze` scene. Open the generated Xcode project, configure its signing team, select the connected iPhone, and press Run. Grant the app camera access. The phone's tracking drives movement. A device test is still required.

In **MazeScape**, run **Room Maze Checks**, **Maze Engine Checks**, **Gameplay Checks**, and the footprint checks. `PlacementLab.unity` remains available for independent AR placement tests.

## Run the desktop maze demo

1. Open the repository in Unity **6000.6.12f1** and let Unity resolve the packages.
2. Open `Assets/MazeScape/Scenes/DesktopDemo.unity` and press **Play**.
3. Press **Enter** to start at `(0,0)` and use the **arrow keys** to reach the green exit. Press **H** to see the next step on the shortest path.
4. Press **1–3** to select a difficulty, **N** for a new seed, or **R** to reset the current maze. Press **T** to simulate tracking loss and **T** then **Enter** to resume.

The desktop scene uses procedural mazes and simulated placement. In the editor, **MazeScape → Run Maze Engine Checks** verifies 300 seeds and their geometry.

## Contributors

The contributor and integration branch commits are preserved in `main` with their original Git authorship.

| Contributor | Branch | Work |
|---|---|---|
| [Kritheek Reddy](https://github.com/kritheek-reddy) | [Kritheek](https://github.com/dhimanth6/Maze-Runner/tree/Kritheek) | AR placement lab, floor raycasts, footprint validation, previews, and anchoring. [Placement commit](https://github.com/dhimanth6/Maze-Runner/commit/b3e730a30cf9d164731d55ef08ad70a283e844d0) |
| [Dhimanth](https://github.com/dhimanth6) | [Dhimanth-maze-generation](https://github.com/dhimanth6/Maze-Runner/tree/Dhimanth-maze-generation), [integration/mazescape-ar](https://github.com/dhimanth6/Maze-Runner/tree/integration/mazescape-ar) | Procedural maze engine, room fitting, maze geometry and guides, and integration of the placement and gameplay branches. [Maze engine commit](https://github.com/dhimanth6/Maze-Runner/commit/1c419e8), [integration tip](https://github.com/dhimanth6/Maze-Runner/commit/3bae596c4b170543085d6c1395b93b0eb270e415) |
| [Reshwanth Reddy](https://github.com/RESHWANTH-REDDY) | [reshwanth-reddy/gameplay](https://github.com/dhimanth6/Maze-Runner/tree/reshwanth-reddy/gameplay) | Movement validation, recovery, timing and scoring, plus stable placement and the live overhead map. [Gameplay commit](https://github.com/dhimanth6/Maze-Runner/commit/68abc3534723184984ade5aab8702fe811966a69), [overhead map commit](https://github.com/dhimanth6/Maze-Runner/commit/468400965426d7fc3dfebf114421645d654468a9) |

## Integration contracts

- **AR → maze.** In `RoomMaze`, `RoomMazePlanner` selects connected, unobstructed cells from the floor scan. The placement controller checks the footprint, anchors the selected layout, and hands it to `MazeBuilder.BuildLayout`. The AR placement controller owns the anchor and pending requests.
- **Maze → gameplay.** `MazeLayout` owns active cells and passage data. `Inside` excludes holes and blocked areas. `CanMove` handles adjacent transitions, `FindPath` returns the shortest route, and `MazeHintSystem.TryGetHint` provides its next step. Square desktop layouts remain reproducible through `MazeGenerator.GenerateFromSeed`.
- **Tracking and reset.** `ARRoomGame` starts a session with the built, anchored room maze and feeds the tracked camera position into `GameSession.UpdatePlayer`. The movement validator checks every crossed grid edge. The AR controller clears geometry and session state before releasing the anchor on reset.

Unity X and Z are the maze axes, with +Z north and +X east. The root is the center of grid coordinate `(0,0)`. The room maze's start cell is selected near the player and can have different coordinates. Logical cells use `Vector2Int(x,z)`. World-to-grid conversion divides maze-local X and Z by the layout's cell size and adds 0.5 on both axes. Floor each coordinate to get the cell index.
