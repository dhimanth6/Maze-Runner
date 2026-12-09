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
        private Transform hintMarker;
        private ARPlane placedFloor;
        private Vector3 anchorOffset;
        private Quaternion mazeHeading;
        private Vector3 lastGroundedOffset;
        private Vector3 floorNormal;
        private float floorHeightOffset;
        private RoomMazeHud hud;

        public bool IsTracking => tracking != null && tracking.IsTracking;
        internal GameSession Session => game;
        internal MazeLayout Layout => builder.Layout;
        internal Vector2 CameraGrid => builder.GridPosition(placement.arCamera.transform.position);
        internal Vector3 CameraForward => builder.Root.InverseTransformDirection(placement.arCamera.transform.forward);
        internal Vector3 CameraRight => builder.Root.InverseTransformDirection(placement.arCamera.transform.right);
        internal float YawOffset { get; private set; }
        internal float PassageWidth { get; private set; } = 0.95f;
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
            float heading = RoomMazePlanner.FloorHeading(FloorPolygon(floor, aim));
            var aligned = new Pose(aim.position, aim.rotation * Quaternion.Euler(0f, heading + YawOffset, 0f));
            Vector2[] points = FloorPolygon(floor, aligned);
            Vector3 entry = Quaternion.Inverse(aligned.rotation) * (placement.arCamera.transform.position - aligned.position);
            var entrance = new Vector2(entry.x, entry.z);
            RoomMazePlan Fit(float width) => RoomMazePlanner.Create(aligned, points, entrance,
                placement.clearance, cell => IsObstructed(cell, width), seed, width);

            RoomMazePlan plan = Fit(PassageWidth);
            if (plan == null && PassageWidth > 0.95f)
                plan = Fit(0.95f);
            if (plan == null && PassageWidth > 0.8f)
                plan = Fit(0.8f);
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
            Preview = plan;
            if (plan == null)
                placement.preview.HidePreview();
            else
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
        internal void NewLayout()
        {
            placement.seed = unchecked(placement.seed + 1);
            if (placement.Placed)
                placement.ClearPlacement(true);
            else
                placement.RefreshRoom();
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

        internal void Begin(ARPlane floor)
        {
            Transform root = builder.Root;
            placedFloor = floor;
            anchorOffset = root.localPosition;
            mazeHeading = root.localRotation;
            lastGroundedOffset = root.position - root.parent.position;
            floorNormal = root.up;
            floorHeightOffset = lastGroundedOffset.y;
            int cells = builder.Layout.CellCount;
            if (!game.BeginPlacedMaze(cells < 12 ? MazeDifficulty.Easy : cells < 20 ? MazeDifficulty.Normal : MazeDifficulty.Hard))
                throw new System.InvalidOperationException("Could not start this layout. Tap Place to retry.");
        }

        internal void Clear()
        {
            builder.Clear();
            game.ForgetPlacement();
            hintMarker = null;
            placedFloor = null;
            Preview = null;
        }

        private void LateUpdate()
        {
            if (game.State == GameState.Unplaced)
                return;

            Transform root = builder.Root;
            if (root == null)
                return;
            if (IsTracking && root.parent != null)
                FollowFloor(root);
            root.gameObject.SetActive(IsTracking);
            game.UpdatePlayer(placement.arCamera.transform.position, Time.unscaledDeltaTime);
            if (hintMarker != null && (game.State != GameState.Running ||
                builder.WorldToCell(hintMarker.position) == game.PlayerCell))
            {
                Destroy(hintMarker.gameObject);
                hintMarker = null;
            }
        }

        private void FollowFloor(Transform root)
        {
            while (placedFloor && placedFloor.subsumedBy)
                placedFloor = placedFloor.subsumedBy;

            Vector3 anchorPosition = root.parent.position;
            Vector3 position = root.parent.TransformPoint(anchorOffset);
            Quaternion heading = root.parent.rotation * mazeHeading;
            Vector3 floorPoint = anchorPosition + lastGroundedOffset;
            if (surfaces.IsHorizontalSurface(placedFloor))
            {
                Vector3 observedNormal = placedFloor.transform.up;
                Pose observed = ARSurfaceDetector.AlignToFloor(new Pose(position, heading),
                    placedFloor.transform.position, observedNormal);
                float observedOffset = observed.position.y - anchorPosition.y;
                bool needsReseat = Mathf.Abs(observedOffset - floorHeightOffset) > 0.025f ||
                    Vector3.Angle(floorNormal, observedNormal) > 2f;
                float blend = needsReseat ? 1f : 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
                floorHeightOffset = Mathf.Lerp(floorHeightOffset, observedOffset, blend);
                floorNormal = Vector3.Slerp(floorNormal, observedNormal, blend);
                floorPoint = new Vector3(position.x, anchorPosition.y + floorHeightOffset, position.z);
            }

            Pose grounded = ARSurfaceDetector.AlignToFloor(new Pose(position, heading), floorPoint, floorNormal);
            lastGroundedOffset = grounded.position - anchorPosition;
            root.SetPositionAndRotation(grounded.position, grounded.rotation);
        }

        internal string RunPrompt => game.State switch
        {
            GameState.Ready => "Walk to the cyan start marker.",
            GameState.Running => "Walk through the openings to the lime exit.",
            GameState.Recovering => "Return to the last valid cell.",
            GameState.TrackingPaused => IsTracking ? "Return to your last valid cell and tap Resume." : "Tracking paused. Stop moving.",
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
                hintMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
                hintMarker.name = "Hint";
                hintMarker.SetParent(builder.Root, false);
                hintMarker.localScale = Vector3.one * 0.16f;
                hintMarker.GetComponent<Collider>().enabled = false;
                MazeSurface.Apply(hintMarker.GetComponent<Renderer>(), new Color(1f, 0.73f, 0.19f));
            }

            hintMarker.position = builder.CellToWorld(cell) + builder.Root.up * 0.12f;
        }

        private void OnDestroy()
        {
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
