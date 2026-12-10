using System.Collections.Generic;
using MazeScape.Gameplay;
using MazeScape.Maze;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MazeScape.AR
{
    [DefaultExecutionOrder(50)]
    public sealed class ARRoomGame : MonoBehaviour, IPlacementSource
    {
        private const float MarkRadius = 0.65f;
        private const float FurnitureClearance = 0.15f;
        private readonly List<Vector3> marks = new();
        private readonly HashSet<Collider> scannedColliders = new();
        private ARPlacementController placement;
        private ARTrackingManager tracking;
        private ARSurfaceDetector surfaces;
        private ARMeshManager meshes;
        private GameObject meshTemplate;
        private MazeBuilder builder;
        private GameSession game;
        private MazeHintSystem hints;
        private Transform handheldMaze;
        private Transform playerMarker;
        private Transform hintMarker;
        private Vector2Int hintCell;
        private Vector2 boardMin;
        private Vector2 boardMax;
        private RoomMazeHud hud;
        private float? fittedHeading;
        private RoomMazePlan[] difficultyOptions;
        internal RoomMazePlan ScannedFootprint { get; private set; }
        internal MazeDifficulty SelectedDifficulty { get; private set; }
        internal bool HasDifficulty(MazeDifficulty difficulty) => difficultyOptions?[(int)difficulty] != null;

        public bool IsTracking => tracking != null && tracking.IsTracking;
        internal GameSession Session => game;
        internal MazeLayout Layout => builder.Layout;
        internal Vector2 CameraGrid => builder.GridPosition(placement.arCamera.transform.position);
        internal Vector3 CameraForward => builder.Root.InverseTransformDirection(placement.arCamera.transform.forward);
        internal Vector3 CameraRight => builder.Root.InverseTransformDirection(placement.arCamera.transform.right);
        internal float YawOffset { get; private set; }
        internal float PassageWidth { get; private set; } = 0.8f;
        internal bool HasManualMarks => marks.Count > 0;
        internal bool Covers(Vector2 screenPoint) => hud != null && hud.Covers(screenPoint);
        internal RoomMazePlan Preview { get; private set; }
        internal string ObstacleStatus => scannedColliders.Count > 0
            ? $"LiDAR scan active · {marks.Count} manual marks"
            : $"Manual obstacle marks: {marks.Count}";

        private void Awake()
        {
            placement = GetComponent<ARPlacementController>();
            tracking = GetComponent<ARTrackingManager>();
            surfaces = GetComponent<ARSurfaceDetector>();
            builder = new MazeBuilder();
            hints = new MazeHintSystem(builder);
            game = new GameSession(this, builder, (_, cell) =>
                hints.TryGetHint(cell, out MazeHint hint) ? hint.NextCell : null);

            // The mesh provider only yields geometry on devices that support scene reconstruction.
            if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
                meshTemplate = new GameObject("Scanned Room Mesh Template", typeof(MeshFilter), typeof(MeshCollider));
                meshTemplate.transform.SetParent(transform, false);
                var meshObject = new GameObject("Room LiDAR Meshes");
                meshObject.SetActive(false);
                meshObject.transform.SetParent(transform, false);
                meshes = meshObject.AddComponent<ARMeshManager>();
                meshes.meshPrefab = meshTemplate.GetComponent<MeshFilter>();
                meshObject.SetActive(true);
            }
        }

        private void Start()
        {
            hud = gameObject.AddComponent<RoomMazeHud>();
            hud.Initialize(this, placement, GetComponent<ARSessionController>());
        }

        internal RoomMazePlan Scan(ARPlane floor, Pose aim, int seed)
        {
            RefreshScannedColliders();
            float heading = fittedHeading ?? RoomMazePlanner.FloorHeading(FloorPolygon(floor, aim));
            var aligned = new Pose(aim.position, aim.rotation * Quaternion.Euler(0f, heading + YawOffset, 0f));
            Vector2[] points = FloorPolygon(floor, aligned);
            Vector3 entry = Quaternion.Inverse(aligned.rotation) * (placement.arCamera.transform.position - aligned.position);
            var entrance = new Vector2(entry.x, entry.z);
            RoomMazePlan Fit(float width, int maximumSide, int minimumCells = 4) =>
                RoomMazePlanner.Create(aligned, points, entrance, placement.clearance,
                    cell => IsObstructed(cell, width), seed, width, maximumSide, minimumCells);

            RoomMazePlan plan = Fit(PassageWidth, 4);
            if (plan == null && PassageWidth > 0.95f)
                plan = Fit(0.95f, 4);
            if (plan == null && PassageWidth > 0.8f)
                plan = Fit(0.8f, 4);
            if (plan == null)
                plan = Fit(0.65f, 2, minimumCells: 2);
            if (plan != null)
                fittedHeading = heading;
            return plan;
        }

        private void RefreshScannedColliders()
        {
            scannedColliders.Clear();
            if (meshes != null)
            {
                foreach (MeshFilter mesh in meshes.meshes)
                {
                    if (mesh && mesh.TryGetComponent(out MeshCollider collider) && collider.sharedMesh != null)
                        scannedColliders.Add(collider);
                }
            }
            if (scannedColliders.Count > 0)
                Physics.SyncTransforms();
        }

        private static Vector2[] FloorPolygon(ARPlane floor, Pose aim)
        {
            var boundary = floor.boundary;
            if (!boundary.IsCreated)
                return System.Array.Empty<Vector2>();
            Quaternion inverse = Quaternion.Inverse(aim.rotation);
            var points = new Vector2[boundary.Length];
            for (int i = 0; i < boundary.Length; i++)
            {
                Vector2 point = boundary[i];
                Vector3 local = inverse * (floor.transform.TransformPoint(new Vector3(point.x, 0f, point.y)) - aim.position);
                points[i] = new Vector2(local.x, local.z);
            }

            return points;
        }

        internal bool StillFits(ARPlane floor, RoomMazePlan plan)
        {
            RefreshScannedColliders();
            Vector2[] polygon = FloorPolygon(floor, plan.Pose);
            float half = plan.Layout.CellSize * 0.5f + placement.clearance;
            var corners = new Vector2[4];
            for (int z = 0; z < plan.Layout.Size; z++)
            for (int x = 0; x < plan.Layout.Size; x++)
            {
                if (!plan.Layout.Inside(new Vector2Int(x, z)))
                    continue;
                Vector2 center = new Vector2(x, z) * plan.Layout.CellSize;
                corners[0] = center + new Vector2(-half, -half);
                corners[1] = center + new Vector2(half, -half);
                corners[2] = center + new Vector2(half, half);
                corners[3] = center + new Vector2(-half, half);
                Vector3 world = plan.Pose.position + plan.Pose.rotation * new Vector3(center.x, 0f, center.y);
                if (!MazeFootprintValidator.ContainsFootprint(corners, polygon) ||
                    IsObstructed(new Pose(world, plan.Pose.rotation), plan.Layout.CellSize))
                    return false;
            }
            Vector2Int opening = MazeLayout.Offset(plan.Layout.StartOpening.Value);
            Vector2 approach = ((Vector2)plan.Layout.Start + (Vector2)opening * 0.6f) * plan.Layout.CellSize;
            Vector3 entrance = plan.Pose.position + plan.Pose.rotation * new Vector3(approach.x, 0f, approach.y);
            return !IsObstructed(new Pose(entrance, plan.Pose.rotation), plan.Layout.CellSize);
        }

        internal void ShowPlan(RoomMazePlan plan)
        {
            if (plan == null)
            {
                Preview = null;
                difficultyOptions = null;
                ScannedFootprint = null;
                placement.preview.HidePreview();
                return;
            }

            if (difficultyOptions == null)
            {
                ScannedFootprint = plan;
                difficultyOptions = RoomMazePlanner.CreateDifficultyOptions(plan);
                SelectedDifficulty = MazeDifficulty.Easy;
                plan = difficultyOptions[(int)SelectedDifficulty];
            }
            Preview = plan;
            placement.preview.UpdatePreview(plan.Pose, plan.Layout);
        }

        internal void MarkObstacle(Vector3 floorPosition)
        {
            marks.Add(floorPosition);
        }

        internal void UndoMark()
        {
            if (marks.Count > 0)
                marks.RemoveAt(marks.Count - 1);
        }
        internal void ResetEdits()
        {
            marks.Clear();
            YawOffset = 0f;
            fittedHeading = null;
        }
        internal void SetWidth(float metres)
        {
            PassageWidth = metres;
            placement.RefreshRoom();
        }
        internal void Rotate(float degrees)
        {
            YawOffset = Mathf.Repeat(YawOffset + degrees, 360f);
            placement.RefreshRoom();
        }
        internal void SelectDifficulty(MazeDifficulty difficulty)
        {
            if (placement.Busy || placement.Placed || !placement.Fits || !HasDifficulty(difficulty))
                return;

            SelectedDifficulty = difficulty;
            ShowPlan(difficultyOptions[(int)difficulty]);
        }

        private bool IsObstructed(Pose cell, float cellSize)
        {
            float half = cellSize * 0.5f + FurnitureClearance;
            Quaternion inverse = Quaternion.Inverse(cell.rotation);
            foreach (Vector3 mark in marks)
            {
                Vector3 local = inverse * (mark - cell.position);
                if (Mathf.Abs(local.y) > 0.4f)
                    continue;

                float x = Mathf.Max(0f, Mathf.Abs(local.x) - half);
                float z = Mathf.Max(0f, Mathf.Abs(local.z) - half);
                if (x * x + z * z <= MarkRadius * MarkRadius)
                    return true;
            }

            if (scannedColliders.Count == 0)
                return false;

            var halfExtents = new Vector3(half, 0.8f, half);
            Vector3 center = cell.position + Vector3.up * 0.94f;
            foreach (Collider collider in Physics.OverlapBox(center, halfExtents, cell.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (scannedColliders.Contains(collider))
                    return true;
            }

            return false;
        }

        internal Transform Build(RoomMazePlan plan)
        {
            builder.BuildLayout(plan.Pose.position, plan.Pose.rotation, plan.Layout, placement.seed);
            return builder.Root;
        }

        internal void Begin()
        {
            BuildHandheldMaze();
            if (!game.BeginPlacedMaze(SelectedDifficulty))
                throw new System.InvalidOperationException("Could not start this layout. Tap Place to retry.");
        }

        private void BuildHandheldMaze()
        {
            Transform root = builder.Root;
            MazeLayout layout = builder.Layout;
            handheldMaze = new GameObject("Handheld maze").transform;
            handheldMaze.SetParent(placement.arCamera.transform, false);
            // Keep the physical start marker as a reference for getting into position.
            Transform start = root.Find("StartMarker");
            Instantiate(start.gameObject, start.position, start.rotation, root);
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform part = root.GetChild(i);
                if (part != start)
                    part.SetParent(handheldMaze, false);
            }
            foreach (Collider collider in handheldMaze.GetComponentsInChildren<Collider>())
                collider.enabled = false;

            Vector2 min = Vector2.one * layout.Size;
            Vector2 max = Vector2.zero;
            for (int z = 0; z < layout.Size; z++)
            for (int x = 0; x < layout.Size; x++)
            {
                var cell = new Vector2Int(x, z);
                if (layout.Inside(cell))
                {
                    min = Vector2.Min(min, cell);
                    max = Vector2.Max(max, cell);
                }
            }
            boardMin = (min - Vector2.one * 0.5f) * layout.CellSize;
            boardMax = (max + Vector2.one * 0.5f) * layout.CellSize;
            Vector2 center = (boardMin + boardMax) * 0.5f;
            Vector2 span = boardMax - boardMin;
            Transform board = CreateDisplayPrimitive(PrimitiveType.Cube, "Maze board", new Color(0.07f, 0.15f, 0.21f));
            board.localPosition = new Vector3(center.x, -0.05f, center.y);
            board.localScale = new Vector3(span.x + 0.1f, 0.08f, span.y + 0.1f);

            playerMarker = CreateDisplayPrimitive(PrimitiveType.Sphere, "Handheld player", new Color(1f, 0.85f, 0.25f));
            playerMarker.localScale = Vector3.one * layout.CellSize * 0.35f;
            UpdateHandheldMaze();
        }

        private Transform CreateDisplayPrimitive(PrimitiveType shape, string name, Color color)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(handheldMaze, false);
            if (part.TryGetComponent(out Collider collider))
                collider.enabled = false;
            MazeSurface.Apply(part.GetComponent<Renderer>(), color);
            return part.transform;
        }

        private void UpdateHandheldMaze()
        {
            Camera camera = placement.arCamera;
            const float depth = 0.46f;
            Vector3 left = camera.ViewportToWorldPoint(new Vector3(0.13f, 0.43f, depth));
            Vector3 right = camera.ViewportToWorldPoint(new Vector3(0.87f, 0.43f, depth));
            Vector2 span = boardMax - boardMin + Vector2.one * 0.1f;
            float scale = Mathf.Min(Vector3.Distance(left, right) / Mathf.Max(span.x, span.y), 0.20f / Mathf.Max(span.x, span.y));
            Vector2 center = (boardMin + boardMax) * 0.5f;
            Quaternion tilt = Quaternion.Euler(-57f, 0f, 0f);
            Vector3 centerInView = camera.transform.InverseTransformPoint((left + right) * 0.5f);
            handheldMaze.SetLocalPositionAndRotation(centerInView - tilt * new Vector3(center.x, 0f, center.y) * scale, tilt);
            handheldMaze.localScale = Vector3.one * scale;

            if (IsTracking)
            {
                Vector2 player = (CameraGrid - Vector2.one * 0.5f) * builder.Layout.CellSize;
                player = Vector2.Max(boardMin, Vector2.Min(boardMax, player));
                playerMarker.localPosition = new Vector3(player.x, 0.23f, player.y);
            }
        }

        internal void Clear()
        {
            if (handheldMaze != null)
            {
                handheldMaze.gameObject.SetActive(false);
                Destroy(handheldMaze.gameObject);
            }
            handheldMaze = null;
            playerMarker = null;
            builder.Clear();
            game.ForgetPlacement();
            hintMarker = null;
        }

        private void LateUpdate()
        {
            if (game.State == GameState.Unplaced)
                return;

            Transform root = builder.Root;
            if (root == null)
                return;
            // The spatial anchor owns the pose for the lifetime of this placement.
            root.gameObject.SetActive(IsTracking);
            game.UpdatePlayer(placement.arCamera.transform.position, Time.unscaledDeltaTime);
            UpdateHandheldMaze();
            if (hintMarker != null && (game.State != GameState.Running || hintCell == game.PlayerCell))
            {
                Destroy(hintMarker.gameObject);
                hintMarker = null;
            }
        }

        internal string RunPrompt => game.State switch
        {
            GameState.Ready => "Walk to the cyan floor marker. You are the yellow dot.",
            GameState.Running => "Walk through the openings to the lime exit.",
            GameState.Recovering => "Return to the last valid cell.",
            GameState.TrackingPaused => IsTracking ? "Return to your last valid cell and tap Resume." : "Hold still and point at the scanned floor.",
            GameState.Completed => "Maze completed!",
            _ => game.State.ToString()
        };

        internal void Resume() => game.TryResume(placement.arCamera.transform.position);
        internal void RequestHint()
        {
            if (game.TryRequestHint(out Vector2Int cell))
                ShowHint(cell);
        }

        internal void Restart()
        {
            if (hintMarker != null)
                Destroy(hintMarker.gameObject);
            game.Restart();
        }

        private void ShowHint(Vector2Int cell)
        {
            if (hintMarker == null)
            {
                hintMarker = CreateDisplayPrimitive(PrimitiveType.Sphere, "Hint", new Color(1f, 0.55f, 0.14f));
                hintMarker.localScale = Vector3.one * 0.16f;
            }
            hintCell = cell;
            hintMarker.localPosition = new Vector3(cell.x * builder.Layout.CellSize, 0.12f, cell.y * builder.Layout.CellSize);
        }

        private void OnDestroy()
        {
            if (handheldMaze != null)
                Destroy(handheldMaze.gameObject);
            builder?.Dispose();
        }

        bool IPlacementSource.TryGetPlacement(int size, float cellSize, out Pose pose, out Transform anchor)
        {
            pose = default;
            anchor = null;
            return false;
        }

        void IPlacementSource.ResetPlacement() { }
    }
}
