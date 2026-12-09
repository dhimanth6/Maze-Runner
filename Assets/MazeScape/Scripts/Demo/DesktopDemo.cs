using MazeScape.AR;
using MazeScape.Gameplay;
using MazeScape.Maze;
using UnityEngine;

namespace MazeScape.Demo
{
    public sealed class DesktopDemo : MonoBehaviour
    {
        private const MazeDifficulty Difficulty = MazeDifficulty.Normal;
        private const int Seed = 42;

        private readonly DesktopPlacement placement = new DesktopPlacement();
        private MazeBuilder builder;
        private GameSession session;
        private Transform player;

        private void Start()
        {
            builder = new MazeBuilder(new DemoGenerator());
            session = new GameSession(placement, builder);
            CreateView();
            PlaceMaze();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                session.Reset();
                PlaceMaze();
                return;
            }

            if (Input.GetKeyDown(KeyCode.T))
                placement.IsTracking = !placement.IsTracking;
            session.UpdateTracking();

            if (Input.GetKeyDown(KeyCode.Return))
            {
                Vector2Int actualCell = builder.Cell(builder.GridPosition(player.position));
                session.TryStart(actualCell);
                session.TryResume(actualCell);
            }

            if (Input.GetKeyDown(KeyCode.UpArrow))
                Move(Vector2Int.up);
            else if (Input.GetKeyDown(KeyCode.RightArrow))
                Move(Vector2Int.right);
            else if (Input.GetKeyDown(KeyCode.DownArrow))
                Move(Vector2Int.down);
            else if (Input.GetKeyDown(KeyCode.LeftArrow))
                Move(Vector2Int.left);
        }

        private void OnGUI()
        {
            if (session == null)
                return;

            GUI.Box(new Rect(12, 12, 350, 98), "MazeScape AR — Desktop Demo");
            GUI.Label(new Rect(24, 38, 325, 20), $"State {session.State}   |   Cell {session.PlayerCell}");
            GUI.Label(new Rect(24, 58, 325, 20), "Enter to start or resume · Arrow keys to move");
            GUI.Label(new Rect(24, 78, 325, 20), $"R to reset · T to toggle tracking ({placement.IsTracking})");
        }

        private void OnDestroy()
        {
            session?.Reset();
        }

        private void PlaceMaze()
        {
            placement.IsTracking = true;
            if (!session.TryPlace(Difficulty, Seed))
                return;

            player = CreateMarker("Player", PrimitiveType.Sphere, Vector3.one * 0.28f, Color.cyan);
            player.position = builder.CellToWorld(session.PlayerCell) + Vector3.up * 0.16f;
            Transform goal = CreateMarker("Goal", PrimitiveType.Cube, new Vector3(0.35f, 0.05f, 0.35f), Color.green);
            goal.position = builder.CellToWorld(builder.Layout.Goal);

            int size = builder.Layout.Size;
            float span = MazeSettings.CellSize * size;
            Transform floor = CreateMarker("Floor", PrimitiveType.Cube, new Vector3(span, 0.05f, span), Color.gray);
            floor.position = builder.CellToWorld(builder.Layout.Goal) * 0.5f - Vector3.up * 0.05f;
        }

        private Transform CreateMarker(string name, PrimitiveType shape, Vector3 scale, Color color)
        {
            GameObject marker = GameObject.CreatePrimitive(shape);
            marker.name = name;
            marker.transform.SetParent(builder.Root, false);
            marker.transform.localScale = scale;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Color", color);
            marker.GetComponent<Renderer>().SetPropertyBlock(tint);
            return marker.transform;
        }

        private void Move(Vector2Int delta)
        {
            if (session.TryMove(session.PlayerCell + delta))
                player.position = builder.CellToWorld(session.PlayerCell) + Vector3.up * 0.16f;
        }

        private void CreateView()
        {
            float center = (MazeSettings.GridSize(Difficulty) - 1) * MazeSettings.CellSize * 0.5f;
            var camera = new GameObject("Demo Camera").AddComponent<Camera>();
            camera.transform.SetParent(transform);
            camera.transform.SetPositionAndRotation(new Vector3(center, 6f, center), Quaternion.Euler(90f, 0f, 0f));
            camera.orthographic = true;
            camera.orthographicSize = 2.3f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.14f, 0.17f);

            var light = new GameObject("Demo Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.SetParent(transform);
            light.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        }

        private sealed class DesktopPlacement : IPlacementSource
        {
            public bool IsTracking { get; set; } = true;

            public bool TryGetPlacement(int gridSize, float cellSize, out Pose pose, out Transform anchor)
            {
                pose = new Pose(Vector3.zero, Quaternion.identity);
                anchor = null;
                return IsTracking;
            }

            public void ResetPlacement() => IsTracking = true;
        }

        private sealed class DemoGenerator : IMazeGenerator
        {
            // Fixed layout with one route between any two cells and a known path to the goal.
            public MazeLayout GenerateMaze(int size, int seed)
            {
                var layout = new MazeLayout(size);
                for (int x = 0; x < size; x++)
                {
                    for (int z = 0; z < size - 1; z++)
                        layout.OpenPassage(new Vector2Int(x, z), new Vector2Int(x, z + 1));
                }
                for (int x = 0; x < size - 1; x++)
                    layout.OpenPassage(new Vector2Int(x, size - 1), new Vector2Int(x + 1, size - 1));
                return layout;
            }
        }
    }
}
