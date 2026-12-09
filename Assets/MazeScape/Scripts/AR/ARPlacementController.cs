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
        float plannedFloorArea;
        float? roomHeading;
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
        public void AimAt(Vector2? screenPoint)
        {
            if (!Busy && !Placed)
            {
                touchAim = screenPoint;
                RefreshRoom();
            }
        }

        internal void RefreshRoom()
        {
            Fits = false;
            Room?.ShowPlan(null);
            nextScan = 0f;
        }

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
                if (Room != null && plane != null)
                {
                    bool isFloor = (target.classifications & PlaneClassifications.Floor) != 0;
                    bool currentIsFloor = (plane.classifications & PlaneClassifications.Floor) != 0;
                    if ((!isFloor && currentIsFloor) ||
                        (isFloor == currentIsFloor && hit.pose.position.y >= hitPose.position.y))
                        continue;
                }
                hitPose = new Pose(hit.pose.position, Quaternion.identity);
                plane = target;
                if (Room == null)
                    break;
            }
            if (!plane)
                return false;

            float heading = LevelRotation(arCamera.transform.forward, arCamera.transform.right, 0f).eulerAngles.y;
            if (Room != null)
                roomHeading ??= Mathf.Round(heading / 15f) * 15f;
            float adjusted = (roomHeading ?? heading) + 90f * preview.QuarterTurns;
            hitPose = new Pose(hitPose.position, Quaternion.Euler(0f, adjusted, 0f));
            if (Room != null)
                hitPose = ARSurfaceDetector.AlignToFloor(hitPose, plane.transform.position, plane.transform.up);
            return true;
        }

        public static Quaternion LevelRotation(Vector3 forward, Vector3 right, float turn)
        {
            Vector3 level = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (level.sqrMagnitude < 0.0001f)
                level = Vector3.Cross(right, Vector3.up);
            if (level.sqrMagnitude < 0.0001f)
                level = Vector3.forward;
            return Quaternion.LookRotation(level, Vector3.up) * Quaternion.Euler(0f, turn, 0f);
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
            bool hit = TryGetPlacementPose(out Pose nextPose, out ARPlane nextPlane);
            while (candidate && candidate.subsumedBy)
                candidate = candidate.subsumedBy;
            if (Room?.Preview is RoomMazePlan previous && tracking.IsTracking &&
                (!hit || nextPlane == candidate) && surfaces.IsSuitableSurface(candidate, arCamera.transform.position.y))
            {
                Pose grounded = ARSurfaceDetector.AlignToFloor(previous.Pose, candidate.transform.position, candidate.transform.up);
                var retained = new RoomMazePlan(grounded, previous.Layout);
                // Let a growing scan add passages while keeping small boundary refinements stable.
                bool expanded = hit && surfaces.GetSurfaceArea(candidate) >= plannedFloorArea + previous.Layout.CellSize * previous.Layout.CellSize;
                if (!expanded && Room.StillFits(candidate, retained))
                {
                    Room.ShowPlan(retained);
                    Fits = true;
                    Message = "Check the outlined floor, then tap Place.";
                    return;
                }
            }
            pose = nextPose;
            candidate = nextPlane;
            if (!hit)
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
                plannedFloorArea = surfaces.GetSurfaceArea(candidate);
                Room.ShowPlan(Room.Scan(candidate, pose, seed));
                Fits = Room.Preview != null;
                Message = Fits ? $"{Room.Preview.Layout.CellCount} walkable cells. Check the outline before placing." :
                    "No maze fits this scan. Scan more clear floor or try a different spot.";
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
            RefreshRoom();
        }

        internal void UndoRoomObstacle()
        {
            Room.UndoMark();
            RefreshRoom();
        }

        public async void ConfirmPlacement(bool areaChecked)
        {
            if (!isActiveAndEnabled || !areaChecked || Busy || Placed || anchors.Pending) return;
            error = null;
            tracking.Refresh();
            if (Room == null)
                RefreshPreview();
            RoomMazePlan plan = Room?.Preview;
            if (!Fits || !tracking.IsTracking || (Room != null && plan == null))
                return;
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
                while (surface && surface.subsumedBy)
                    surface = surface.subsumedBy;
                if (ARSession.state != ARSessionState.SessionTracking ||
                    !surfaces.IsSuitableSurface(surface, arCamera.transform.position.y))
                    throw new InvalidOperationException("Floor or tracking changed. Recheck placement.");
                if (plan != null)
                {
                    Pose grounded = ARSurfaceDetector.AlignToFloor(plan.Pose, surface.transform.position, surface.transform.up);
                    plan = new RoomMazePlan(grounded, plan.Layout);
                    if (!Room.StillFits(surface, plan))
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
                Room?.Begin(surface);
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
            ClearPlacement(false);
        }
        internal void ClearPlacement(bool keepScan)
        {
            generation++;
            ClearContent();
            anchors.Clear();
            Fits = Busy = Placed = false;
            SelectedPose = default;
            error = null;
            if (!keepScan)
            {
                touchAim = null;
                roomHeading = null;
                Room?.ResetEdits();
                preview.ResetRotation();
            }
            RefreshRoom();
            preview.HidePreview();
        }
    }
}
