using UnityEngine;
using UnityEngine.XR.ARFoundation;
using System;
using Unity.Collections;

namespace MazeScape.AR
{
    public static class MazeFootprintValidator
    {
        public const float CellSize = 0.8f;
        // The clearance rectangle must lie strictly inside the observed boundary.
        const float Epsilon = 0.00001f;

        public static void GetMazeFootprint(int size, float margin, Vector3[] corners)
        {
            float min = -CellSize / 2 - margin;
            float max = (size - 0.5f) * CellSize + margin;
            corners[0] = new Vector3(min, 0, min);
            corners[1] = new Vector3(max, 0, min);
            corners[2] = new Vector3(max, 0, max);
            corners[3] = new Vector3(min, 0, max);
        }

        public static Vector2 WorldToPlaneCoordinates(Transform plane, Vector3 world)
        {
            var p = plane.InverseTransformPoint(world);
            return new Vector2(p.x, p.z);
        }

        static float Cross(Vector2 a, Vector2 b, Vector2 p) =>
            (b.x-a.x)*(p.y-a.y) - (b.y-a.y)*(p.x-a.x);

        static bool OnSegment(Vector2 a, Vector2 b, Vector2 p) =>
            Mathf.Abs(Cross(a, b, p)) <= Epsilon &&
            Vector2.Dot(p-a, p-b) <= Epsilon;

        public static bool DoEdgesIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (OnSegment(a,b,c) || OnSegment(a,b,d) || OnSegment(c,d,a) || OnSegment(c,d,b))
                return true;
            return (Cross(a,b,c) > 0) != (Cross(a,b,d) > 0) &&
                   (Cross(c,d,a) > 0) != (Cross(c,d,b) > 0);
        }

        public static bool IsPointInsidePolygon(Vector2 p, ReadOnlySpan<Vector2> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length-1; i < polygon.Length; j = i++)
            {
                var a = polygon[j];
                var b = polygon[i];
                if (OnSegment(a,b,p)) return false;
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)
                    inside = !inside;
            }
            return inside;
        }

        public static bool ContainsFootprint(Vector2[] corners, ReadOnlySpan<Vector2> polygon)
        {
            if (polygon.Length < 3) return false;
            for (int i = 0; i < 4; i++)
            {
                if (!IsPointInsidePolygon(corners[i], polygon)) return false;
                for (int j = 0; j < polygon.Length; j++)
                    if (DoEdgesIntersect(corners[i], corners[(i+1)%4], polygon[j], polygon[(j+1)%polygon.Length]))
                        return false;
            }
            return true;
        }

        public static bool DoesMazeFit(ARPlane plane, Pose pose, int size, float margin,
                                      Vector3[] localCorners, Vector2[] planeCorners)
        {
            GetMazeFootprint(size, margin, localCorners);
            for (int i = 0; i < 4; i++)
                planeCorners[i] = WorldToPlaneCoordinates(plane.transform, pose.position + pose.rotation * localCorners[i]);
            var boundary = plane.boundary;
            return boundary.IsCreated && ContainsFootprint(planeCorners, boundary.AsReadOnlySpan());
        }

        public static int GetRecommendedDifficulty(ARPlane plane, Pose pose, int selected, float margin,
                                                  Vector3[] localCorners, Vector2[] planeCorners)
        {
            for (int size = selected; size >= 3; size--)
                if (DoesMazeFit(plane, pose, size, margin, localCorners, planeCorners)) return size;
            return 0;
        }
    }
}
