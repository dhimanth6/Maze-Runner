using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    public sealed class MazeBuilder : IDisposable
    {
        private const float WallHeight = 0.4f;
        private const float MarkerHeight = 0.04f;
        private const float RoomWallHeight = 0.12f;
        private readonly IMazeGenerator generator;

        public MazeBuilder() : this(new MazeGenerator())
        {
        }

        public MazeBuilder(IMazeGenerator generator)
        {
            this.generator = generator ?? throw new ArgumentNullException(nameof(generator));
        }

        public MazeLayout Layout { get; private set; }
        public Transform Root { get; private set; }
        public int Seed { get; private set; }
        public MazeComplexity Complexity { get; private set; }

        public void Build(Vector3 position, Quaternion rotation, MazeDifficulty difficulty, int seed)
        {
            Build(position, rotation, MazeSettings.GridSize(difficulty), seed);
        }

        public void Build(Vector3 position, Quaternion rotation, int size, int seed)
        {
            MazeLayout layout = generator.GenerateMaze(size, seed);
            if (layout == null || layout.Size != size)
                throw new InvalidOperationException("The generator must return a layout of the requested size.");

            BuildLayout(position, rotation, layout, seed);
        }

        public void BuildLayout(Vector3 position, Quaternion rotation, MazeLayout layout, int seed)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));

            MazeComplexity complexity = MazeComplexity.Evaluate(layout);
            var maze = new GameObject("GeneratedMaze");
            maze.SetActive(false);
            maze.transform.SetPositionAndRotation(position, rotation);
            try
            {
                BuildWalls(maze.transform, layout);
                CreateMarker(maze.transform, layout, layout.Start, "StartMarker", new Color(0.09f, 0.80f, 0.98f));
                CreateMarker(maze.transform, layout, layout.Goal, "ExitMarker", new Color(0.43f, 0.98f, 0.32f));
                if (layout.IsRoomLayout)
                    maze.AddComponent<RoomMazeGuides>().Build(layout);
            }
            catch
            {
                RemoveRoot(maze.transform);
                throw;
            }

            Clear();
            Root = maze.transform;
            Layout = layout;
            Seed = layout.GenerationSeed ?? seed;
            Complexity = complexity;
            maze.SetActive(true);
        }

        public void RebuildMaze(int seed)
        {
            Transform root = RequireRoot();
            if (Layout.IsRoomLayout)
                throw new InvalidOperationException("Scan the room again before rebuilding a room maze.");

            Transform parent = root.parent;
            Build(root.position, root.rotation, Layout.Size, seed);
            if (parent != null)
                Root.SetParent(parent, true);
        }

        public Vector2 GridPosition(Vector3 worldPosition)
        {
            Vector3 local = RequireRoot().InverseTransformPoint(worldPosition);
            return new Vector2(local.x, local.z) / Layout.CellSize + Vector2.one * 0.5f;
        }

        public Vector2Int Cell(Vector2 gridPosition) => Vector2Int.FloorToInt(gridPosition);

        public Vector2Int WorldToCell(Vector3 worldPosition) => Cell(GridPosition(worldPosition));

        public Vector3 CellToWorld(Vector2Int cell) => RequireRoot().TransformPoint(LocalCenter(cell, Layout.CellSize));

        public List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal)
        {
            return Layout == null ? new List<Vector2Int>() : MazePathfinder.FindPath(Layout, start, goal);
        }

        public void Clear()
        {
            if (Root != null)
                RemoveRoot(Root);

            Root = null;
            Layout = null;
            Seed = default;
            Complexity = default;
        }

        public void Dispose() => Clear();

        private Transform RequireRoot()
        {
            if (Root == null)
                throw new InvalidOperationException("Build a maze before converting coordinates or rebuilding.");

            return Root;
        }

        private static void RemoveRoot(Transform root)
        {
            root.gameObject.SetActive(false);
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(root.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(root.gameObject);
        }

        private static Vector3 LocalCenter(Vector2Int cell, float cellSize)
        {
            return new Vector3(cell.x, 0f, cell.y) * cellSize;
        }

        private static void BuildWalls(Transform root, MazeLayout layout)
        {
            for (int z = 0; z < layout.Size; z++)
            {
                for (int x = 0; x < layout.Size; x++)
                {
                    var cell = new Vector2Int(x, z);
                    if (!layout.Inside(cell))
                        continue;
                    CreateWallIfClosed(root, layout, cell, MazeDirection.North);
                    CreateWallIfClosed(root, layout, cell, MazeDirection.East);
                    if (!layout.Inside(cell + Vector2Int.down))
                        CreateWallIfClosed(root, layout, cell, MazeDirection.South);
                    if (!layout.Inside(cell + Vector2Int.left))
                        CreateWallIfClosed(root, layout, cell, MazeDirection.West);
                }
            }
        }

        private static void CreateWallIfClosed(Transform root, MazeLayout layout, Vector2Int cell, MazeDirection direction)
        {
            if (!layout.HasWall(cell, direction))
                return;

            float cellSize = layout.CellSize;
            float thickness = layout.IsRoomLayout ? Mathf.Min(0.075f, cellSize * 0.14f) : MazeSettings.WallThickness;
            Vector2Int offset = MazeLayout.Offset(direction);
            // Perpendicular caps overlap at joints. Separate their top faces while keeping both bases on the floor.
            float height = layout.IsRoomLayout ? (offset.x == 0 ? RoomWallHeight + 0.002f : RoomWallHeight) : WallHeight;
            bool exterior = !layout.Inside(cell + offset);
            float distance = exterior ? (cellSize - thickness) * 0.5f : cellSize * 0.5f;
            var outward = new Vector3(offset.x, 0f, offset.y);

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = $"Wall_{cell.x}_{cell.y}_{direction}";
            wall.transform.SetParent(root, false);
            wall.transform.localPosition = LocalCenter(cell, cellSize) + outward * distance + Vector3.up * (height * 0.5f);
            wall.transform.localScale = offset.x == 0
                ? new Vector3(cellSize, height, thickness)
                : new Vector3(thickness, height, cellSize);
            if (layout.IsRoomLayout)
                MazeSurface.Apply(wall.GetComponent<Renderer>(),
                    exterior ? new Color(0.09f, 0.38f, 0.57f) : new Color(0.09f, 0.59f, 0.66f),
                    wallBands: true);
        }

        private static void CreateMarker(Transform root, MazeLayout layout, Vector2Int cell, string name, Color color)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = name;
            marker.transform.SetParent(root, false);
            float side = layout.CellSize * (layout.IsRoomLayout ? 0.65f : 0.4f);
            marker.transform.localPosition = LocalCenter(cell, layout.CellSize) + Vector3.up * (MarkerHeight * 0.5f);
            marker.transform.localScale = new Vector3(side, MarkerHeight, side);
            if (marker.TryGetComponent(out BoxCollider collider))
                collider.enabled = false;
            MazeSurface.Apply(marker.GetComponent<Renderer>(), color);
        }
    }
}
