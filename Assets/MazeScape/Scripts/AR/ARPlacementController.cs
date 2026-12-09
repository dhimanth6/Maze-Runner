using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MazeScape.AR
{
    public interface IMazeBuilder
    {
        Transform Root { get; }
        void Build(Vector3 position, Quaternion rotation, int size, int seed);
        void Clear();
    }

    public class ARPlacementController : MonoBehaviour
    {
        public Camera arCamera;
        public MazePlacementPreview preview;
        [SerializeField] bool scanRoom;
        [Tooltip("Optional Person 2 component implementing IMazeBuilder.")]
        public MonoBehaviour builderComponent;
        [Min(0)] public float wallThickness = 0.10f;
        [Min(0)] public float clearance = 0.15f;
        public int seed = 42;
        public int Size { get; private set; } = 3;
        public bool Fits { get; private set; }
        public bool Placed { get; private set; }
        public bool Busy { get; private set; }
        public string Message { get; private set; }
        public Pose SelectedPose { get; private set; }
        public event Action<Transform, int, int> OnMazePlaced;
        ARSurfaceDetector surfaces;
        ARPlaneManager planes;
        ARRaycastManager rays;
        ARAnchorController anchors;
        ARTrackingManager tracking;
        readonly List<ARRaycastHit> hits = new();
        readonly Vector3[] corners = new Vector3[4];
        readonly Vector2[] planeCorners = new Vector2[4];
        ARPlane candidate;
        Pose pose;
        Transform root;
        Vector2? touchAim;
        int generation;
        string error;
        float nextScan;
        internal ARRoomGame Room { get; private set; }
        IMazeBuilder Builder => builderComponent as IMazeBuilder;
        public Vector2 AimPoint => touchAim ?? arCamera.pixelRect.center;
        float Margin => clearance + wallThickness / 2;
        void Awake()
        {
            surfaces = GetComponent<ARSurfaceDetector>();
            planes = GetComponent<ARPlaneManager>();
            rays = GetComponent<ARRaycastManager>();
            anchors = GetComponent<ARAnchorController>();
            tracking = GetComponent<ARTrackingManager>();
            if (scanRoom)
                Room = gameObject.AddComponent<ARRoomGame>();
        }

        public void SelectSize(int size) { if (!Busy && !Placed) Size = Mathf.Clamp(size, 3, 5); }
        public void AimAt(Vector2? screenPoint) { if (!Busy && !Placed) touchAim = screenPoint; }

        public bool TryGetPlacementPose(out Pose hitPose, out ARPlane plane)
        {
            plane = null;
            hitPose = default;
            Vector2 aim = AimPoint;
            if (!tracking.IsTracking || !rays.Raycast(aim, hits, TrackableType.PlaneWithinPolygon)) return false;
            foreach (var hit in hits)
            {
                var target = planes.GetPlane(hit.trackableId);
                if (!surfaces.IsSuitableSurface(target, arCamera.transform.position.y)) continue;
                if (Room != null && plane != null && hit.pose.position.y >= hitPose.position.y)
                    continue;
                var forward = Vector3.ProjectOnPlane(arCamera.transform.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.0001f)
                    forward = Vector3.Cross(arCamera.transform.right, Vector3.up);
                float heading = Quaternion.LookRotation(forward).eulerAngles.y;
                if (Room != null)
                    heading = Mathf.Round(heading / 15f) * 15f;
                var yaw = Quaternion.Euler(0f, heading + 90f * preview.QuarterTurns, 0f);
                hitPose = new Pose(hit.pose.position, yaw);
                plane = target;
                if (Room == null)
                    return true;
            }
            return plane != null;
        }

        void Update()
        {
            if (!Busy && !Placed && (Room == null || Time.unscaledTime >= nextScan))
                RefreshPreview();
        }

        void RefreshPreview()
        {
            nextScan = Time.unscaledTime + 0.35f;
            Fits = false;
            if (!TryGetPlacementPose(out pose, out candidate))
            {
                if (Room != null)
                    Room.ShowPlan(null);
                else
                    preview.HidePreview();
                Message = !tracking.IsTracking ? "Scan slowly until tracking is active." :
                    planes.trackables.count == 0 ? "Scanning for surfaces…" : "Aim at a tracked floor below the camera.";
                return;
            }
            if (Room != null)
            {
                Room.ShowPlan(Room.Scan(candidate, pose, seed));
                Fits = Room.Preview != null;
                Message = Fits ? $"Room fit · {Room.Preview.Layout.CellCount} walkable cells." :
                    "Scan more floor or aim at a larger connected clear area.";
                return;
            }
            int fit = MazeFootprintValidator.GetRecommendedDifficulty(candidate, pose, Size, Margin, corners, planeCorners);
            Fits = fit == Size;
            preview.UpdatePreview(pose, Size, Margin);
            preview.SetPlacementValidity(Fits);
            Message = Fits ? "Footprint fits. Check the entire outlined area." :
                fit > 0 ? $"Insufficient space here. Try {(fit == 3 ? "Easy" : "Normal")}." : "Insufficient space. Scan more floor or move the aim point.";
        }

        public string Feedback => error == null ? Message : error + " " + Message;
        internal void MarkRoomObstacle()
        {
            if (Room == null || Busy || Placed || !tracking.IsTracking)
                return;

            var floor = surfaces.FindLargestSurface(arCamera.transform.position.y);
            if (floor == null)
                return;

            var plane = new Plane(floor.transform.up, floor.transform.position);
            Ray ray = arCamera.ScreenPointToRay(AimPoint);
            if (!plane.Raycast(ray, out float distance))
                return;

            Vector3 position = ray.GetPoint(distance);
            var boundary = floor.boundary;
            if (!boundary.IsCreated || !MazeFootprintValidator.IsPointInsidePolygon(
                MazeFootprintValidator.WorldToPlaneCoordinates(floor.transform, position), boundary.AsReadOnlySpan()))
                return;

            Room.MarkObstacle(position);
            RefreshPreview();
        }

        internal void ClearRoomObstacles()
        {
            Room.ClearMarks();
            RefreshPreview();
        }

        public async void ConfirmPlacement(bool areaChecked)
        {
            if (!isActiveAndEnabled || !areaChecked || Busy || Placed || anchors.Pending) return;
            error = null;
            tracking.Refresh();
            RoomMazePlan previous = Room?.Preview;
            RefreshPreview();
            if (!Fits) return;
            RoomMazePlan plan = Room?.Preview;
            if (plan != null && !plan.Matches(previous))
            {
                error = "The scan updated. Check the new outline and tap Place again.";
                return;
            }
            var selected = pose;
            var surface = candidate;
            int request = generation;
            Busy = true;
            preview.HidePreview();
            Message = "Creating spatial anchor…";
            try
            {
                var anchor = await anchors.Request(plan?.Pose ?? selected);
                if (!this || request != generation) return;
                if (!anchor) throw new InvalidOperationException("Anchor unavailable. Check the XR provider and retry.");
                if (ARSession.state != ARSessionState.SessionTracking ||
                    !surfaces.IsSuitableSurface(surface, arCamera.transform.position.y))
                    throw new InvalidOperationException("Floor or tracking changed. Recheck placement.");
                if (plan != null)
                {
                    if (!plan.Matches(Room.Scan(surface, selected, seed)))
                        throw new InvalidOperationException("The scanned space changed. Check the outline and place again.");
                    root = Room.Build(plan);
                }
                else if (!MazeFootprintValidator.DoesMazeFit(surface, selected, Size, Margin, corners, planeCorners))
                {
                    throw new InvalidOperationException("Floor or tracking changed. Recheck placement.");
                }
                else if (builderComponent)
                {
                    if (Builder == null) throw new InvalidOperationException("Assigned builder must implement IMazeBuilder.");
                    Builder.Build(selected.position, selected.rotation, Size, seed);
                    root = Builder.Root;
                    if (!root) throw new InvalidOperationException("Builder returned an empty Root.");
                }
                else
                {
                    root = new GameObject("Maze origin (cell 0,0)").transform;
                    root.SetPositionAndRotation(selected.position, selected.rotation);
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                    cube.SetParent(root, false);
                    cube.localScale = new Vector3(0.3f, 0.2f, 0.3f);
                    cube.localPosition = Vector3.up * 0.1f;
                }
                root.SetParent(anchor.transform, true);
                SelectedPose = plan?.Pose ?? selected;
                Placed = true;
                Fits = false;
                Message = plan == null ? "Placed. Move the camera to check the anchored position." : "Maze anchored to the floor.";
            }
            catch (Exception ex)
            {
                ClearContent();
                anchors.Clear();
                error = ex.Message;
                Debug.LogWarning(error);
            }
            finally { if (request == generation) Busy = false; }
            if (Placed)
            {
                tracking.Refresh();
                Room?.Begin();
                OnMazePlaced?.Invoke(root, Size, seed);
            }
        }
        void ClearContent()
        {
            if (Room != null) Room.Clear();
            else if (Builder != null) Builder.Clear();
            else if (root) Destroy(root.gameObject);
            root = null;
        }
        public void ClearPlacement()
        {
            generation++;
            ClearContent();
            anchors.Clear();
            Fits = Busy = Placed = false;
            SelectedPose = default;
            error = null;
            touchAim = null;
            Room?.ClearMarks();
            preview.ResetRotation();
            preview.HidePreview();
        }
    }
}
