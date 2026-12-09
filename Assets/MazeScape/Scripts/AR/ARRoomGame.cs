using System.Collections.Generic;
using MazeScape.Gameplay;
using MazeScape.Maze;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MazeScape.AR
{
    public sealed class ARRoomGame : MonoBehaviour, IPlacementSource
    {
        private const float MarkRadius = 0.65f;
        private const float FurnitureClearance = 0.15f;
        private readonly List<Vector3> marks = new();
        private readonly HashSet<Collider> scannedColliders = new();
        private ARPlacementController placement;
        private ARTrackingManager tracking;
        private ARMeshManager meshes;
        private GameObject meshTemplate;
        private MazeBuilder builder;
        private GameSession game;
        private MazeHintSystem hints;
        private Transform hintMarker;

        public bool IsTracking => tracking != null && tracking.IsTracking;
        internal RoomMazePlan Preview { get; private set; }
        internal string ObstacleStatus => scannedColliders.Count > 0
            ? $"LiDAR scan active · {marks.Count} manual marks"
            : $"Manual obstacle marks: {marks.Count}";

        private void Awake()
        {
            placement = GetComponent<ARPlacementController>();
            tracking = GetComponent<ARTrackingManager>();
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

        internal RoomMazePlan Scan(ARPlane floor, Pose aim, int seed)
        {
            var boundary = floor.boundary;
            if (!boundary.IsCreated)
                return null;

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

            Quaternion inverse = Quaternion.Inverse(aim.rotation);
            var points = new Vector2[boundary.Length];
            for (int i = 0; i < boundary.Length; i++)
            {
                Vector2 point = boundary[i];
                Vector3 local = inverse * (floor.transform.TransformPoint(new Vector3(point.x, 0f, point.y)) - aim.position);
                points[i] = new Vector2(local.x, local.z);
            }

            Vector3 entry = inverse * (placement.arCamera.transform.position - aim.position);
            return RoomMazePlanner.Create(aim, points, new Vector2(entry.x, entry.z),
                placement.clearance, IsObstructed, seed);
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

        internal void ClearMarks() => marks.Clear();

        private bool IsObstructed(Pose cell)
        {
            float half = MazeSettings.CellSize * 0.5f + FurnitureClearance;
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
            int cells = builder.Layout.CellCount;
            game.BeginPlacedMaze(cells < 12 ? MazeDifficulty.Easy : cells < 20 ? MazeDifficulty.Normal : MazeDifficulty.Hard);
        }

        internal void Clear()
        {
            builder.Clear();
            game.ForgetPlacement();
            hintMarker = null;
            Preview = null;
        }

        private void Update()
        {
            if (game.State == GameState.Unplaced)
                return;

            game.UpdatePlayer(placement.arCamera.transform.position, Time.unscaledDeltaTime);
            if (hintMarker != null && (game.State != GameState.Running ||
                builder.WorldToCell(hintMarker.position) == game.PlayerCell))
            {
                Destroy(hintMarker.gameObject);
                hintMarker = null;
            }
        }

        internal void DrawRunControls()
        {
            GUILayout.Label(game.State switch
            {
                GameState.Ready => "Walk to the cyan start marker.",
                GameState.Running => "Walk through the openings to the green exit.",
                GameState.Recovering => "Return to the last valid cell.",
                GameState.TrackingPaused => "Tracking paused. Stop moving.",
                GameState.Completed => "Maze completed!",
                _ => game.State.ToString()
            });
            GUILayout.Label($"Time {game.Timer.Elapsed:F1}s   Score {game.Scoring.Score}   Hints {game.RemainingHints}");
            GUILayout.BeginHorizontal();
            if (game.State == GameState.TrackingPaused && IsTracking && GUILayout.Button("Resume"))
                game.TryResume(placement.arCamera.transform.position);
            if (game.State == GameState.Running && game.RemainingHints > 0 &&
                GUILayout.Button("Hint") && game.TryRequestHint(out Vector2Int cell))
                ShowHint(cell);
            if (GUILayout.Button("Restart run"))
            {
                if (hintMarker != null)
                    Destroy(hintMarker.gameObject);
                game.Restart();
            }
            GUILayout.EndHorizontal();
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
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_Color", Color.yellow);
                hintMarker.GetComponent<Renderer>().SetPropertyBlock(tint);
            }

            hintMarker.position = builder.CellToWorld(cell) + Vector3.up * 0.12f;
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
