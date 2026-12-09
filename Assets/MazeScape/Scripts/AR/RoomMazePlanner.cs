using System;
using System.Collections.Generic;
using MazeScape.Maze;
using UnityEngine;

namespace MazeScape.AR
{
    public sealed class RoomMazePlan
    {
        internal RoomMazePlan(Pose pose, MazeLayout layout)
        {
            Pose = pose;
            Layout = layout;
        }

        public Pose Pose { get; }
        public MazeLayout Layout { get; }

        public bool Matches(RoomMazePlan other)
        {
            if (other == null || Layout.Size != other.Layout.Size || Layout.Start != other.Layout.Start ||
                Layout.Goal != other.Layout.Goal || Layout.StartOpening != other.Layout.StartOpening ||
                Layout.CellSize != other.Layout.CellSize ||
                Vector3.Distance(Pose.position, other.Pose.position) > 0.025f ||
                Quaternion.Angle(Pose.rotation, other.Pose.rotation) > 1f)
                return false;

            for (int z = 0; z < Layout.Size; z++)
            for (int x = 0; x < Layout.Size; x++)
            {
                var cell = new Vector2Int(x, z);
                if (Layout.Inside(cell) != other.Layout.Inside(cell))
                    return false;
            }

            return true;
        }
    }

    public static class RoomMazePlanner
    {
        private const int MaximumSide = 14;
        private const int MinimumCells = 4;
        private const float EdgeTolerance = 0.025f;

        public static RoomMazePlan Create(Pose reference, Vector2[] floor, Vector2 entranceAim,
            float clearance, Func<Pose, bool> obstructed, int seed, float cellSize = MazeSettings.CellSize)
        {
            if (floor.Length < 3 || !float.IsFinite(cellSize) || cellSize <= 0f)
                return null;

            Vector2 minimum = floor[0];
            Vector2 maximum = floor[0];
            foreach (Vector2 vertex in floor)
            {
                minimum = Vector2.Min(minimum, vertex);
                maximum = Vector2.Max(maximum, vertex);
            }

            float half = cellSize * 0.5f + clearance;
            float inset = half + EdgeTolerance;
            Vector2 first = minimum + Vector2.one * inset;
            Vector2 last = maximum - Vector2.one * inset;
            int width = Mathf.Min(MaximumSide, Mathf.FloorToInt((last.x - first.x) / cellSize) + 1);
            int depth = Mathf.Min(MaximumSide, Mathf.FloorToInt((last.y - first.y) / cellSize) + 1);
            if (width < 1 || depth < 1)
                return null;

            Vector2 span = new Vector2(width - 1, depth - 1) * cellSize;
            if (width == MaximumSide)
                first.x = Mathf.Clamp(entranceAim.x - span.x * 0.5f, first.x, last.x - span.x);
            if (depth == MaximumSide)
                first.y = Mathf.Clamp(entranceAim.y - span.y * 0.5f, first.y, last.y - span.y);
            var pose = new Pose(ToWorld(reference, first), reference.rotation);
            var free = new HashSet<Vector2Int>();
            var floorCells = new HashSet<Vector2Int>();
            var corners = new Vector2[4];
            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
            {
                var cell = new Vector2Int(x, z);
                Vector2 center = first + (Vector2)cell * cellSize;
                corners[0] = center + new Vector2(-half, -half);
                corners[1] = center + new Vector2(half, -half);
                corners[2] = center + new Vector2(half, half);
                corners[3] = center + new Vector2(-half, half);
                if (!MazeFootprintValidator.ContainsFootprint(corners, floor))
                    continue;

                floorCells.Add(cell);
                if (!obstructed(new Pose(ToWorld(reference, center), reference.rotation)))
                    free.Add(cell);
            }

            Vector2 localAim = (entranceAim - first) / cellSize;
            var visited = new HashSet<Vector2Int>();
            HashSet<Vector2Int> chosen = null;
            Vector2Int start = default;
            MazeDirection entrance = default;
            float best = float.PositiveInfinity;
            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!free.Contains(cell) || !visited.Add(cell))
                    continue;

                HashSet<Vector2Int> component = Flood(cell, free, visited);
                if (component.Count < MinimumCells)
                    continue;

                foreach (Vector2Int member in component)
                {
                    for (var direction = MazeDirection.North; direction <= MazeDirection.West; direction++)
                    {
                        Vector2Int offset = MazeLayout.Offset(direction);
                        // Keep the opening away from cells excluded by an obstacle.
                        if (floorCells.Contains(member + offset) ||
                            obstructed(new Pose(ToWorld(reference, first + (Vector2)member * cellSize +
                                (Vector2)offset * (cellSize * 0.6f)), reference.rotation)))
                            continue;

                        float distance = ((Vector2)member + (Vector2)offset * 0.5f - localAim).sqrMagnitude;
                        if (distance >= best)
                            continue;

                        best = distance;
                        chosen = component;
                        start = member;
                        entrance = direction;
                    }
                }
            }

            if (chosen == null)
                return null;

            var layout = new MazeLayout(Mathf.Max(2, width, depth), chosen, start, cellSize) { GenerationSeed = seed };
            layout.Goal = MazeGenerator.Carve(layout, seed);
            layout.CreateEntrance(entrance);
            return new RoomMazePlan(pose, layout);
        }

        private static HashSet<Vector2Int> Flood(Vector2Int first, HashSet<Vector2Int> free, HashSet<Vector2Int> visited)
        {
            var queue = new Queue<Vector2Int>();
            var component = new HashSet<Vector2Int> { first };
            queue.Enqueue(first);
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                for (var direction = MazeDirection.North; direction <= MazeDirection.West; direction++)
                {
                    Vector2Int next = cell + MazeLayout.Offset(direction);
                    if (free.Contains(next) && visited.Add(next))
                    {
                        component.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }

            return component;
        }

        private static Vector3 ToWorld(Pose reference, Vector2 point)
        {
            return reference.position + reference.rotation * new Vector3(point.x, 0f, point.y);
        }
    }
}
