# Maze-Runner

MazeScape AR is a Unity project for placing a virtual maze on a physical floor and navigating it with a smartphone camera. This scaffold gives the three subsystems a shared grid, a placement contract, and a gameplay lifecycle.

## Project submission

- [Project report and reproduction guide](docs/MazeScape-AR-Project-Report.pdf)
- [Narrated explainer and demo](docs/MazeScape-AR-Explainer.mp4)
- [Explainer captions](docs/MazeScape-AR-Explainer.srt)

## Run in Unity

1. Clone this repository with `git clone https://github.com/dhimanth6/Maze-Runner.git`.
2. In Unity Hub, install **6000.6.12f1** and use **Add project from disk** to open the cloned project root. Let Unity import the pinned packages.
3. For a keyboard-only demo, open `Assets/MazeScape/Scenes/DesktopDemo.unity` and press Play. Use **Enter** to start, **arrow keys** to move, **H** for a hint, **1–3** for difficulty, **N** for a new seed, and **R** to reset.
4. For the integrated AR flow in the editor, use a desktop build target, enable **XR Simulation** in **Project Settings → XR Plug-in Management**, and run **MazeScape → Run room placement simulation**. To move manually, open `Assets/MazeScape/Scenes/RoomMaze.unity` in Play Mode and use right mouse drag to look and WASD to move.

## Build for iPhone

1. On macOS, install **Xcode** and the Unity Hub **iOS Build Support** module for 6000.6.12f1.
2. Open **File → Build Profiles**, switch to iOS, and confirm `Assets/MazeScape/Scenes/RoomMaze.unity` is enabled. In **Edit → Project Settings → XR Plug-in Management**, enable **Apple ARKit** in the iOS tab and check **Project Validation**. The iOS Player settings include a camera usage description. Use a unique bundle identifier if your signing team requires one.
3. Build to a new folder outside `Assets`. Open `Unity-iPhone.xcodeproj`, select the **Unity-iPhone** target, and set your team under **Signing & Capabilities → Automatically manage signing**.
4. Connect and trust your physical iPhone, enable Developer Mode, select the phone in Xcode, and press **Run**. Allow camera access. [Apple’s device setup guide](https://developer.apple.com/documentation/xcode/running-your-app-on-simulated-or-physical-devices)

## Play the room maze

1. Slowly scan a clear floor. After a valid outline appears, **Easy**, **Medium**, and **Hard** all use the same checked area. Higher difficulty adds walkable cells and moves. Smaller scans use narrower cells to fit longer routes.
2. Choose a difficulty, check the outline, and tap **Place**. You can adjust preferred passage width, rotate the preview, or mark obstacles in **Layout options**. On supported LiDAR iPhones, scanned room meshes also help exclude obstacles.
3. Walk to the cyan floor marker. The yellow marker on the handheld 3D board shows your position. Follow the open passages to the lime exit. **Hint** marks the next legal cell, **Restart** replays the maze, and **Edit maze** lets you change difficulty. If tracking pauses, face the scanned floor and hold still. Return to the last valid cell and tap **Resume** when prompted.

## Scene wiring

The shipped `RoomMaze` scene includes these settings. Use the table to recreate its Inspector wiring.

| GameObject | Add these components in this order |
|---|---|
| `AR Session` | **AR Session** set to Position and Rotation, then **AR Input Manager** |
| `XR Origin` | **XR Origin** with camera and camera offset assigned, **AR Plane Manager** set to Horizontal, **AR Raycast Manager**, **AR Anchor Manager**, then `ARSurfaceDetector`, `ARAnchorController`, and `ARTrackingManager` |
| `XR Origin / Camera Offset / Main Camera` | **Camera**, **AR Camera Manager**, **AR Camera Background**, Input System **Tracked Pose Driver**, then `CameraPoseInput` |
| `Placement Outline` | **Line Renderer** initially disabled, then `MazePlacementPreview` |
| `XR Origin` after the camera and outline exist | `ARPlacementController` with **Ar Camera** and **Preview** assigned, **Scan Room** on, clearance 0.15 m, and seed 42. Add `ARSessionController` and assign the root AR Session component. |

`ARPlacementController` adds `ARRoomGame` at runtime. The room game creates the HUD and the handheld board. The planner, maze builder, and game session are called by code. The report includes the complete setup and implementation sequence.

## Dependencies and verification

The [package manifest](Packages/manifest.json) pins AR Foundation, ARKit and ARCore at 6.6.2, Input System at 1.20.1, XR Plug-in Management at 4.7.0, and XR Core Utilities at 2.6.0. The [package lock](Packages/packages-lock.json) records the resolved dependencies. Runtime geometry comes from the project and Unity primitives. [Unity AR Foundation](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@latest) · [Unity ARKit](https://docs.unity3d.com/Packages/com.unity.xr.arkit@6.6/manual/index.html)

From Unity’s **MazeScape** menu, run **Run Room Maze Checks**, **Run room placement simulation**, **Run Maze Engine Checks**, **Run Gameplay Checks**, or **Run footprint checks**. The room checks verify that all three difficulties fit the same scanned area. The simulation verifies anchor placement, the fixed overhead map, and the handheld marker’s movement.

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
