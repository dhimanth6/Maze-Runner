using System;
using UnityEngine;

namespace MazeScape.Maze
{
    public sealed class MazeBuilder : IDisposable
    {
        private const float WallHeight = 0.4f;
        private const float WallThickness = 0.04f;
        private readonly IMazeGenerator generator;

        public MazeBuilder(IMazeGenerator generator)
        {
            this.generator = generator ?? throw new ArgumentNullException(nameof(generator));
        }

        public MazeLayout Layout { get; private set; }
        public Transform Root { get; private set; }
        public int Seed { get; private set; }

        public void Build(Vector3 position, Quaternion rotation, int size, int seed)
        {
            MazeLayout layout = generator.GenerateMaze(size, seed);
            if (layout == null || layout.Size != size)
                throw new InvalidOperationException("The generator must return a layout of the requested size.");

            Clear();
            Root = new GameObject("Maze").transform;
            Root.SetPositionAndRotation(position, rotation);
            Layout = layout;
            Seed = seed;

            float cellSize = MazeSettings.CellSize;
            float halfCell = cellSize * 0.5f;
            for (int z = 0; z < size; z++)
            {
                for (int x = 0; x < size; x++)
                {
                    var cell = new Vector2Int(x, z);
                    var center = LocalCenter(cell) + Vector3.up * (WallHeight * 0.5f);
                    if (!layout.CanMove(cell, cell + Vector2Int.up))
                        AddWall(center + Vector3.forward * halfCell, true);
                    if (!layout.CanMove(cell, cell + Vector2Int.right))
                        AddWall(center + Vector3.right * halfCell, false);
                    if (z == 0)
                        AddWall(center - Vector3.forward * halfCell, true);
                    if (x == 0)
                        AddWall(center - Vector3.right * halfCell, false);
                }
            }
        }

        public Vector2 GridPosition(Vector3 worldPosition)
        {
            Vector3 local = Root.InverseTransformPoint(worldPosition);
            return new Vector2(local.x, local.z) / MazeSettings.CellSize + Vector2.one * 0.5f;
        }

        public Vector2Int Cell(Vector2 gridPosition)
        {
            return Vector2Int.FloorToInt(gridPosition);
        }

        public Vector3 CellToWorld(Vector2Int cell)
        {
            return Root.TransformPoint(LocalCenter(cell));
        }

        public void Clear()
        {
            if (Root != null)
            {
                Root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(Root.gameObject);
            }

            Root = null;
            Layout = null;
            Seed = default;
        }

        public void Dispose() => Clear();

        private static Vector3 LocalCenter(Vector2Int cell)
        {
            return new Vector3(cell.x, 0f, cell.y) * MazeSettings.CellSize;
        }

        private void AddWall(Vector3 center, bool alongX)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall";
            wall.transform.SetParent(Root, false);
            wall.transform.localPosition = center;
            float length = MazeSettings.CellSize + WallThickness;
            wall.transform.localScale = alongX
                ? new Vector3(length, WallHeight, WallThickness)
                : new Vector3(WallThickness, WallHeight, length);
        }
    }
}
