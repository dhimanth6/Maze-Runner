using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    public sealed class MazeBuilder : IDisposable
    {
        private const float WallHeight = 0.4f;
        private const float MarkerHeight = 0.04f;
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
                CreateMarker(maze.transform, layout.Start, "StartMarker", Color.cyan);
                CreateMarker(maze.transform, layout.Goal, "ExitMarker", Color.green);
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
            return new Vector2(local.x, local.z) / MazeSettings.CellSize + Vector2.one * 0.5f;
        }

        public Vector2Int Cell(Vector2 gridPosition) => Vector2Int.FloorToInt(gridPosition);

        public Vector2Int WorldToCell(Vector3 worldPosition) => Cell(GridPosition(worldPosition));

        public Vector3 CellToWorld(Vector2Int cell) => RequireRoot().TransformPoint(LocalCenter(cell));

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

        private static Vector3 LocalCenter(Vector2Int cell)
        {
            return new Vector3(cell.x, 0f, cell.y) * MazeSettings.CellSize;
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

            const float cellSize = MazeSettings.CellSize;
            const float thickness = MazeSettings.WallThickness;
            Vector2Int offset = MazeLayout.Offset(direction);
            bool exterior = !layout.Inside(cell + offset);
            float distance = exterior ? (cellSize - thickness) * 0.5f : cellSize * 0.5f;
            var outward = new Vector3(offset.x, 0f, offset.y);

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = $"Wall_{cell.x}_{cell.y}_{direction}";
            wall.transform.SetParent(root, false);
            wall.transform.localPosition = LocalCenter(cell) + outward * distance + Vector3.up * (WallHeight * 0.5f);
            wall.transform.localScale = offset.x == 0
                ? new Vector3(cellSize, WallHeight, thickness)
                : new Vector3(thickness, WallHeight, cellSize);
        }

        private static void CreateMarker(Transform root, Vector2Int cell, string name, Color color)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = name;
            marker.transform.SetParent(root, false);
            marker.transform.localPosition = LocalCenter(cell) + Vector3.up * (MarkerHeight * 0.5f);
            marker.transform.localScale = new Vector3(0.32f, MarkerHeight, 0.32f);
            marker.GetComponent<Collider>().enabled = false;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Color", color);
            marker.GetComponent<Renderer>().SetPropertyBlock(tint);
        }
    }
}
