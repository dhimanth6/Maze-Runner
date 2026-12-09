using MazeScape.AR;
using MazeScape.Gameplay;
using MazeScape.Maze;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MazeScape.Demo
{
    public sealed class DesktopDemo : MonoBehaviour
    {
        private readonly DesktopPlacement placement = new DesktopPlacement();
        private MazeDifficulty difficulty = MazeDifficulty.Normal;
        private int requestedSeed = 42;
        private MazeBuilder builder;
        private MazeHintSystem hintSystem;
        private GameSession session;
        private Transform player;
        private Camera view;
        private MazeHint? hint;

        private void Start()
        {
            builder = new MazeBuilder();
            hintSystem = new MazeHintSystem(builder);
            session = new GameSession(placement, builder);
            CreateView();
            PlaceMaze();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.digit1Key.wasPressedThisFrame)
                difficulty = MazeDifficulty.Easy;
            else if (keyboard.digit2Key.wasPressedThisFrame)
                difficulty = MazeDifficulty.Normal;
            else if (keyboard.digit3Key.wasPressedThisFrame)
                difficulty = MazeDifficulty.Hard;
            else if (keyboard.nKey.wasPressedThisFrame)
                requestedSeed = unchecked(builder.Seed + 1);
            else if (!keyboard.rKey.wasPressedThisFrame)
            {
                UpdateRun(keyboard);
                return;
            }

            session.Reset();
            PlaceMaze();
        }

        private void UpdateRun(Keyboard keyboard)
        {
            if (keyboard.tKey.wasPressedThisFrame)
                placement.IsTracking = !placement.IsTracking;
            session.UpdateTracking();

            if (keyboard.enterKey.wasPressedThisFrame)
            {
                Vector2Int actualCell = builder.WorldToCell(player.position);
                session.TryStart(actualCell);
                session.TryResume(actualCell);
            }

            if (keyboard.upArrowKey.wasPressedThisFrame)
                Move(Vector2Int.up);
            else if (keyboard.rightArrowKey.wasPressedThisFrame)
                Move(Vector2Int.right);
            else if (keyboard.downArrowKey.wasPressedThisFrame)
                Move(Vector2Int.down);
            else if (keyboard.leftArrowKey.wasPressedThisFrame)
                Move(Vector2Int.left);

            if (keyboard.hKey.wasPressedThisFrame)
                hint = hintSystem.TryGetHint(session.PlayerCell, out MazeHint next) ? next : (MazeHint?)null;
        }

        private void OnGUI()
        {
            if (session == null || builder.Layout == null)
                return;

            GUI.Box(new Rect(12, 12, 440, 142), "MazeScape AR — Desktop Demo");
            GUI.Label(new Rect(24, 38, 410, 20),
                $"{difficulty}   |   Seed {builder.Seed}   |   Solution {builder.Complexity.ShortestSolutionLength} moves");
            GUI.Label(new Rect(24, 58, 410, 20), $"{session.State}   |   Cell {session.PlayerCell}   |   Tracking {placement.IsTracking}");
            GUI.Label(new Rect(24, 78, 410, 20), "Enter to start or resume · Arrow keys to move · T for tracking");
            GUI.Label(new Rect(24, 98, 410, 20), "1–3 for difficulty · N for a new seed · R to reset · H for a hint");
            if (hint.HasValue)
            {
                MazeHint next = hint.Value;
                GUI.Label(new Rect(24, 118, 410, 20),
                    $"Hint {next.Direction} to {next.NextCell}   |   {next.RemainingMoves} moves remaining");
            }
        }

        private void OnDestroy()
        {
            session?.Reset();
        }

        private void PlaceMaze()
        {
            hint = null;
            placement.IsTracking = true;
            if (!session.TryPlace(difficulty, requestedSeed))
                return;

            player = CreatePrimitive("Player", PrimitiveType.Sphere, Vector3.one * 0.28f, Color.yellow);
            player.position = builder.CellToWorld(session.PlayerCell) + Vector3.up * 0.16f;

            float span = MazeSettings.CellSize * builder.Layout.Size;
            Vector3 center = (builder.CellToWorld(builder.Layout.Start) + builder.CellToWorld(builder.Layout.Goal)) * 0.5f;
            Transform floor = CreatePrimitive("Floor", PrimitiveType.Cube, new Vector3(span, 0.05f, span), Color.gray);
            floor.position = center - Vector3.up * 0.025f;
            view.transform.position = center + Vector3.up * 6f;
            view.orthographicSize = span * 0.5f + 0.7f;
        }

        private Transform CreatePrimitive(string name, PrimitiveType shape, Vector3 scale, Color color)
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
                player.position = builder.CellToWorld(session.PlayerCell) + Vector3.up * 0.16f;
                hint = null;
            }
        }

        private void CreateView()
        {
            view = new GameObject("Demo Camera").AddComponent<Camera>();
            view.transform.SetParent(transform, false);
            view.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            view.orthographic = true;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.12f, 0.14f, 0.17f);

            var light = new GameObject("Demo Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.SetParent(transform, false);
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
    }
}
