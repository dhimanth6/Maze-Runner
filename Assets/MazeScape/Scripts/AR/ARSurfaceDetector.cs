using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MazeScape.AR
{
    [RequireComponent(typeof(ARPlaneManager))]
    public class ARSurfaceDetector : MonoBehaviour
    {
        [SerializeField] float minimumCameraHeight = 0.65f;
        [SerializeField] float maximumCameraHeight = 2.4f;
        [SerializeField] float minimumArea = 0.25f;
        ARPlaneManager planes;
        void Awake()
        {
            planes = GetComponent<ARPlaneManager>();
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
        }
        public TrackableCollection<ARPlane> GetDetectedSurfaces() => planes.trackables;
        public bool IsHorizontalSurface(ARPlane p) => p && !p.subsumedBy &&
            p.trackingState == TrackingState.Tracking && IsLevelFloor(p.alignment, p.transform.up, p.classifications);

        public static bool IsLevelFloor(PlaneAlignment alignment, Vector3 normal, PlaneClassifications classification)
        {
            const PlaneClassifications rejected = PlaneClassifications.Ceiling | PlaneClassifications.Table |
                PlaneClassifications.SeatOfAnyType | PlaneClassifications.WallFace |
                PlaneClassifications.InnerWallFace | PlaneClassifications.InvisibleWallFace |
                PlaneClassifications.WallArt | PlaneClassifications.DoorFrame | PlaneClassifications.WindowFrame;
            return alignment == PlaneAlignment.HorizontalUp && Vector3.Dot(normal.normalized, Vector3.up) >= 0.985f &&
                (classification & rejected) == 0;
        }

        public static Pose AlignToFloor(Pose pose, Vector3 floorPoint, Vector3 floorNormal)
        {
            floorNormal = floorNormal.normalized;
            if (floorNormal.y < 0.1f)
                return pose;
            var plane = new Plane(floorNormal, floorPoint);
            Vector3 forward = Vector3.ProjectOnPlane(pose.rotation * Vector3.forward, floorNormal);
            // Correct height without dragging the maze sideways as a plane's normal is refined.
            Vector3 position = pose.position - Vector3.up * (plane.GetDistanceToPoint(pose.position) / floorNormal.y);
            return new Pose(position, Quaternion.LookRotation(forward, floorNormal));
        }

        public float GetSurfaceArea(ARPlane p)
        {
            var bounds = p.boundary;
            float twiceArea = 0;
            for (int i = 0, j = bounds.Length-1; i < bounds.Length; j = i++)
                twiceArea += bounds[j].x * bounds[i].y - bounds[i].x * bounds[j].y;
            return Mathf.Abs(twiceArea) / 2;
        }

        public bool IsSuitableSurface(ARPlane p, float cameraY)
        {
            if (!IsHorizontalSurface(p)) return false;
            float height = cameraY - p.transform.position.y;
            return height >= minimumCameraHeight && height <= maximumCameraHeight && GetSurfaceArea(p) >= minimumArea;
        }

        public ARPlane FindLargestSurface(float cameraY)
        {
            ARPlane largest = null;
            float best = 0;
            foreach (var p in GetDetectedSurfaces())
            {
                if (!IsSuitableSurface(p, cameraY)) continue;
                bool isFloor = (p.classifications & PlaneClassifications.Floor) != 0;
                bool bestIsFloor = largest && (largest.classifications & PlaneClassifications.Floor) != 0;
                float area = GetSurfaceArea(p);
                if ((isFloor && !bestIsFloor) || (isFloor == bestIsFloor && area > best))
                {
                    best = area;
                    largest = p;
                }
            }
            return largest;
        }
    }
}
