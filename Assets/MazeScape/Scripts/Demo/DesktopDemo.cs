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
        private const float WalkSpeed = 0.8f;

        private readonly DesktopPlacement placement = new DesktopPlacement();
        private MazeBuilder builder;
        private GameSession session;
        private Transform player;
        private Transform hintMarker;
        private int bestScore;

        private void Start()
        {
            builder = new MazeBuilder(new DemoGenerator());
            session = new GameSession(placement, builder, DemoHint);
            bestScore = session.Records.GetHighScore(Difficulty);
            session.Completed += result => bestScore = Mathf.Max(bestScore, result.finalScore);
            CreateView();
            PlaceMaze();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                if (session.Restart())
                {
                    player.position = PlayerPosition();
                    ClearHint();
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.T))
                placement.IsTracking = !placement.IsTracking;
            session.UpdateTracking();

            if (Input.GetKeyDown(KeyCode.P))
                session.Pause();
            if (Input.GetKeyDown(KeyCode.H) && session.TryRequestHint(out Vector2Int hint))
                ShowHint(hint);

            if (Input.GetKeyDown(KeyCode.Return))
            {
                Vector2Int actualCell = builder.Cell(builder.GridPosition(player.position));
                session.TryStart(actualCell);
                session.TryResume(player.position);
            }

            if (Input.GetKeyDown(KeyCode.UpArrow))
                Move(Vector2Int.up);
            else if (Input.GetKeyDown(KeyCode.RightArrow))
                Move(Vector2Int.right);
            else if (Input.GetKeyDown(KeyCode.DownArrow))
                Move(Vector2Int.down);
            else if (Input.GetKeyDown(KeyCode.LeftArrow))
                Move(Vector2Int.left);

            if (session.State == GameState.Running || session.State == GameState.Recovering)
                SimulateWalking(Time.unscaledDeltaTime);
        }

        private void OnGUI()
        {
            if (session == null)
                return;

            GUI.Box(new Rect(12, 12, 410, 160), "MazeScape AR — Desktop Demo");
            GUI.Label(new Rect(24, 38, 365, 20), $"State {session.State}   |   Cell {session.PlayerCell}");
            GUI.Label(new Rect(24, 58, 365, 20),
                $"Time {session.Timer.Elapsed:F1}s   |   Score {session.Scoring.Score}   |   Hints {session.RemainingHints}");
            GUI.Label(new Rect(24, 78, 365, 20), "Enter to start or resume · Arrow keys to step");
            GUI.Label(new Rect(24, 98, 365, 20), "P to pause · H for a hint · R to restart");
            GUI.Label(new Rect(24, 118, 365, 20),
                $"T to toggle tracking ({placement.IsTracking})   |   Best {bestScore}");
            string walkingHelp = session.State == GameState.Recovering
                ? $"Return to cell {session.PlayerCell} with WASD"
                : "WASD to walk continuously and test walls";
            GUI.Label(new Rect(24, 138, 365, 20), walkingHelp);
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
            player.position = PlayerPosition();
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
            {
                player.position = PlayerPosition();
                ClearHint();
            }
        }

        private void SimulateWalking(float seconds)
        {
            var direction = new Vector3(
                (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f),
                0f,
                (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f));
            player.position += direction.normalized * (WalkSpeed * Mathf.Min(seconds, 0.1f));
            Vector2Int previousCell = session.PlayerCell;
            session.UpdatePlayer(player.position, seconds);
            if (session.PlayerCell != previousCell || session.State == GameState.Recovering)
                ClearHint();
        }

        private Vector3 PlayerPosition() => builder.CellToWorld(session.PlayerCell) + Vector3.up * 0.16f;

        private static Vector2Int? DemoHint(MazeLayout layout, Vector2Int cell)
        {
            if (cell == layout.Goal)
                return null;

            return cell + (cell.y < layout.Goal.y ? Vector2Int.up : Vector2Int.right);
        }

        private void ShowHint(Vector2Int cell)
        {
            if (hintMarker == null)
                hintMarker = CreateMarker("Hint", PrimitiveType.Cube, new Vector3(0.18f, 0.04f, 0.18f), Color.yellow);

            hintMarker.position = builder.CellToWorld(cell) + Vector3.up * 0.04f;
            hintMarker.gameObject.SetActive(true);
        }

        private void ClearHint()
        {
            if (hintMarker != null)
                hintMarker.gameObject.SetActive(false);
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
