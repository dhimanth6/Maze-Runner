using System;
using System.Collections.Generic;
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
                var forward = Vector3.ProjectOnPlane(arCamera.transform.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.0001f)
                    forward = Vector3.Cross(arCamera.transform.right, Vector3.up);
                var yaw = Quaternion.LookRotation(forward) * Quaternion.Euler(0, 90 * preview.QuarterTurns, 0);
                hitPose = new Pose(hit.pose.position, yaw);
                plane = target;
                return true;
            }
            return false;
        }

        void Update()
        {
            if (!Busy && !Placed) RefreshPreview();
        }

        void RefreshPreview()
        {
            Fits = false;
            if (!TryGetPlacementPose(out pose, out candidate))
            {
                preview.HidePreview();
                Message = !tracking.IsTracking ? "Scan slowly until tracking is active." :
                    planes.trackables.count == 0 ? "Scanning for surfaces…" : "Aim at a tracked floor below the camera.";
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
        public async void ConfirmPlacement(bool areaChecked)
        {
            if (!isActiveAndEnabled || !areaChecked || Busy || Placed || anchors.Pending) return;
            error = null;
            tracking.Refresh();
            RefreshPreview();
            if (!Fits) return;
            var selected = pose;
            var surface = candidate;
            int request = generation;
            Busy = true;
            preview.HidePreview();
            Message = "Creating spatial anchor…";
            try
            {
                var anchor = await anchors.Request(selected);
                if (!this || request != generation) return;
                if (!anchor) throw new InvalidOperationException("Anchor unavailable. Check the XR provider and retry.");
                if (ARSession.state != ARSessionState.SessionTracking ||
                    !surfaces.IsSuitableSurface(surface, arCamera.transform.position.y) ||
                    !MazeFootprintValidator.DoesMazeFit(surface, selected, Size, Margin, corners, planeCorners))
                    throw new InvalidOperationException("Floor or tracking changed. Recheck placement.");
                if (builderComponent)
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
                SelectedPose = selected;
                Placed = true;
                Fits = false;
                Message = "Placed. Move the camera to check the anchored position.";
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
                OnMazePlaced?.Invoke(root, Size, seed);
            }
        }
        void ClearContent()
        {
            if (Builder != null) Builder.Clear();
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
            preview.ResetRotation();
            preview.HidePreview();
        }
    }
}
