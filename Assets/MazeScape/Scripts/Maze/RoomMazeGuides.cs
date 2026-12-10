using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    internal sealed class RoomMazeGuides : MonoBehaviour
    {
        private const float FloorOffset = 0.004f;
        private Mesh guideMesh;

        internal void Build(MazeLayout layout)
        {
            float size = layout.CellSize;
            float node = size * 0.075f;
            float stripe = size * 0.025f;
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            for (int z = 0; z < layout.Size; z++)
            for (int x = 0; x < layout.Size; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!layout.Inside(cell))
                    continue;

                float left = x * size;
                float back = z * size;
                Quad(left - node, back - node, left + node, back + node, vertices, indices);
                if (layout.CanMove(cell, cell + Vector2Int.right))
                    Quad(left + node, back - stripe, left + size - node, back + stripe, vertices, indices);
                if (layout.CanMove(cell, cell + Vector2Int.up))
                    Quad(left - stripe, back + node, left + stripe, back + size - node, vertices, indices);
            }

            var guides = new GameObject("Open passage floor guides", typeof(MeshFilter), typeof(MeshRenderer));
            guides.transform.SetParent(transform, false);
            guideMesh = new Mesh { name = "Room Maze Open Passages" };
            guideMesh.SetVertices(vertices);
            guideMesh.SetTriangles(indices, 0);
            guideMesh.RecalculateNormals();
            guides.GetComponent<MeshFilter>().sharedMesh = guideMesh;
            MazeSurface.Apply(guides.GetComponent<MeshRenderer>(), new Color(0.37f, 0.87f, 0.83f));

            AddBeacon("Start beacon", layout.Start, size, new Color(0.13f, 0.84f, 1f));
            AddBeacon("Exit beacon", layout.Goal, size, new Color(0.57f, 1f, 0.34f));
        }

        private static void Quad(float left, float back, float right, float front, List<Vector3> vertices, List<int> indices)
        {
            int first = vertices.Count;
            vertices.Add(new Vector3(left, FloorOffset, back));
            vertices.Add(new Vector3(left, FloorOffset, front));
            vertices.Add(new Vector3(right, FloorOffset, front));
            vertices.Add(new Vector3(right, FloorOffset, back));
            indices.Add(first);
            indices.Add(first + 1);
            indices.Add(first + 2);
            indices.Add(first);
            indices.Add(first + 2);
            indices.Add(first + 3);
        }

        private void AddBeacon(string name, Vector2Int cell, float size, Color color)
        {
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = name;
            beacon.transform.SetParent(transform, false);
            beacon.transform.localPosition = new Vector3(cell.x * size, 0.15f, cell.y * size);
            beacon.transform.localScale = new Vector3(0.17f, 0.22f, 0.17f);
            if (beacon.TryGetComponent(out SphereCollider collider))
                collider.enabled = false;
            MazeSurface.Apply(beacon.GetComponent<Renderer>(), color);
        }

        private void OnDestroy()
        {
            if (Application.isPlaying)
                Destroy(guideMesh);
            else
                DestroyImmediate(guideMesh);
        }
    }
}
