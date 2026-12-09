using System.Collections.Generic;
using MazeScape.Maze;
using UnityEngine;

namespace MazeScape.AR
{
    [RequireComponent(typeof(LineRenderer))]
    public class MazePlacementPreview : MonoBehaviour
    {
        readonly Vector3[] corners = new Vector3[4];
        readonly List<LineRenderer> roomEdges = new();
        LineRenderer line;
        Material outlineMaterial;
        public int QuarterTurns { get; private set; }
        void Awake()
        {
            line = GetComponent<LineRenderer>();
            outlineMaterial = new Material(Resources.Load<Shader>("Footprint"));
            line.sharedMaterial = outlineMaterial;
            line.useWorldSpace = false;
            line.loop = true;
            line.widthCurve = AnimationCurve.Constant(0, 1, 1);
            line.widthMultiplier = 0.035f;
            line.positionCount = 4;
            line.enabled = false;
        }
        void OnDestroy() => Destroy(outlineMaterial);
        public void RotatePreview() => QuarterTurns = (QuarterTurns + 1) % 4;
        public void ResetRotation() => QuarterTurns = 0;
        public void UpdatePreview(Pose pose, int size, float margin)
        {
            HidePreview();
            transform.SetPositionAndRotation(pose.position + Vector3.up * 0.015f, pose.rotation);
            MazeFootprintValidator.GetMazeFootprint(size, margin, corners);
            line.SetPositions(corners);
            ShowPreview();
        }
        internal void UpdatePreview(Pose pose, MazeLayout layout)
        {
            HidePreview();
            transform.SetPositionAndRotation(pose.position + pose.rotation * Vector3.up * 0.018f, pose.rotation);
            int edgeIndex = 0;
            float half = layout.CellSize * 0.5f;
            for (int z = 0; z < layout.Size; z++)
            for (int x = 0; x < layout.Size; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!layout.Inside(cell))
                    continue;

                for (var direction = MazeDirection.North; direction <= MazeDirection.West; direction++)
                {
                    Vector2Int offset = MazeLayout.Offset(direction);
                    bool interior = layout.Inside(cell + offset);
                    if (!layout.HasWall(cell, direction) ||
                        (interior && (direction == MazeDirection.South || direction == MazeDirection.West)))
                        continue;

                    if (edgeIndex == roomEdges.Count)
                    {
                        var edge = new GameObject("Room footprint edge").AddComponent<LineRenderer>();
                        edge.transform.SetParent(transform, false);
                        edge.sharedMaterial = outlineMaterial;
                        edge.useWorldSpace = false;
                        edge.positionCount = 2;
                        roomEdges.Add(edge);
                    }

                    LineRenderer current = roomEdges[edgeIndex++];
                    current.widthMultiplier = interior ? 0.025f : 0.042f;
                    current.startColor = current.endColor = interior
                        ? new Color(0.47f, 0.95f, 1f)
                        : new Color(0.17f, 0.76f, 1f);
                    Vector3 center = new Vector3(x, 0f, z) * layout.CellSize + new Vector3(offset.x, 0f, offset.y) * half;
                    Vector3 tangent = new Vector3(offset.y, 0f, -offset.x) * half;
                    current.SetPosition(0, center - tangent);
                    current.SetPosition(1, center + tangent);
                    current.enabled = true;
                }
            }
        }
        public void SetPlacementValidity(bool valid) =>
            line.startColor = line.endColor = valid ? Color.green : Color.red;
        public void ShowPreview() => line.enabled = true;
        public void HidePreview()
        {
            line.enabled = false;
            foreach (LineRenderer edge in roomEdges)
                edge.enabled = false;
        }
    }
}
