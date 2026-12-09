using MazeScape.Maze;
using UnityEngine;
using UnityEngine.UI;

namespace MazeScape.AR
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class RoomMazeMap : MaskableGraphic
    {
        private MazeLayout layout;
        private Vector2 cameraCell;
        private Vector2 forward;
        private bool tracked;
        private Vector2Int first;
        private Vector2Int last;

        internal void Show(ARRoomGame room)
        {
            Vector2 player = room.CameraGrid;
            Quaternion heading = ARPlacementController.LevelRotation(room.CameraForward, room.CameraRight, 0f);
            Vector3 direction = heading * Vector3.forward;
            Vector2 facing = new Vector2(direction.x, direction.z);
            if (layout == room.Layout && tracked == room.IsTracking &&
                Vector2.Distance(cameraCell, player) < 0.02f && Vector2.Dot(forward, facing) > 0.999f)
                return;

            if (layout != room.Layout)
            {
                layout = room.Layout;
                first = new Vector2Int(layout.Size, layout.Size);
                last = Vector2Int.zero;
                for (int z = 0; z < layout.Size; z++)
                for (int x = 0; x < layout.Size; x++)
                {
                    var cell = new Vector2Int(x, z);
                    if (!layout.Inside(cell)) continue;
                    first = Vector2Int.Min(first, cell);
                    last = Vector2Int.Max(last, cell);
                }
            }

            tracked = room.IsTracking;
            cameraCell = player;
            forward = facing;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (layout == null) return;
            Rect rect = rectTransform.rect;
            Vector2 span = (Vector2)(last - first + Vector2Int.one);
            float scale = Mathf.Min((rect.width - 14f) / span.x, (rect.height - 14f) / span.y);
            if (scale <= 0f) return;
            Vector2 origin = rect.center - (span * 0.5f + first) * scale;
            for (int z = first.y; z <= last.y; z++)
            for (int x = first.x; x <= last.x; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!layout.Inside(cell)) continue;
                Vector2 corner = origin + new Vector2(x, z) * scale;
                Color fill = cell == layout.Start ? new Color(0.05f, 0.75f, 0.93f) :
                    cell == layout.Goal ? new Color(0.56f, 0.88f, 0.18f) : new Color(0.12f, 0.25f, 0.31f);
                Quad(mesh, corner, corner + Vector2.one * scale, fill);
            }
            for (int z = first.y; z <= last.y; z++)
            for (int x = first.x; x <= last.x; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!layout.Inside(cell)) continue;
                Vector2 center = origin + (new Vector2(x, z) + Vector2.one * 0.5f) * scale;
                for (var side = MazeDirection.North; side <= MazeDirection.West; side++)
                {
                    if (!layout.HasWall(cell, side)) continue;
                    Vector2 normal = MazeLayout.Offset(side);
                    Vector2 edge = center + normal * (scale * 0.5f);
                    Vector2 half = normal.x == 0f ? new Vector2(scale * 0.5f, 0.7f) : new Vector2(0.7f, scale * 0.5f);
                    Quad(mesh, edge - half, edge + half, new Color(0.7f, 0.84f, 0.86f));
                }
            }
            if (!tracked) return;
            Vector2 point = origin + cameraCell * scale;
            point.x = Mathf.Clamp(point.x, rect.xMin + 6f, rect.xMax - 6f);
            point.y = Mathf.Clamp(point.y, rect.yMin + 6f, rect.yMax - 6f);
            Vector2 right = new Vector2(forward.y, -forward.x);
            int i = mesh.currentVertCount;
            mesh.AddVert(point + forward * 6f, Color.white, Vector2.zero);
            mesh.AddVert(point - forward * 4f + right * 4f, Color.white, Vector2.zero);
            mesh.AddVert(point - forward * 4f - right * 4f, Color.white, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
        }

        private static void Quad(VertexHelper mesh, Vector2 min, Vector2 max, Color color)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(min, color, Vector2.zero);
            mesh.AddVert(new Vector2(min.x, max.y), color, Vector2.zero);
            mesh.AddVert(max, color, Vector2.zero);
            mesh.AddVert(new Vector2(max.x, min.y), color, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
