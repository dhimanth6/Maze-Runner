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

        public static float FloorHeading(Vector2[] floor)
        {
            Vector2 longest = Vector2.zero;
            for (int i = 0; i < floor.Length; i++)
            {
                Vector2 edge = floor[(i + 1) % floor.Length] - floor[i];
                if (edge.sqrMagnitude > longest.sqrMagnitude)
                    longest = edge;
            }

            // Square grids have the same footprint after a quarter turn.
            float angle = Mathf.Atan2(longest.x, longest.y) * Mathf.Rad2Deg;
            return angle - 90f * Mathf.Round(angle / 90f);
        }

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
            if (last.x < first.x || last.y < first.y)
                return null;

            Vector2 start = first;
            Vector2 span = last - first;
            float maxSpan = (MaximumSide - 1) * cellSize;
            start.x = Mathf.Clamp(entranceAim.x - maxSpan * 0.5f, first.x, Mathf.Max(first.x, last.x - maxSpan));
            start.y = Mathf.Clamp(entranceAim.y - maxSpan * 0.5f, first.y, Mathf.Max(first.y, last.y - maxSpan));

            // Try the centred grid first, then shift it to catch narrow sections of an irregular floor.
            // If the bounds impose no slack, a half-cell phase may drop an outside column but save interior cells.
            Vector2 slack = new Vector2(Mathf.Repeat(span.x, cellSize), Mathf.Repeat(span.y, cellSize));
            Vector2 centred = start + new Vector2(span.x > maxSpan ? 0f : slack.x * 0.5f,
                                                  span.y > maxSpan ? 0f : slack.y * 0.5f);
            RoomMazePlan best = null;
            Vector2[] starts =
            {
                centred, start,
                start + Vector2.right * cellSize * 0.5f,
                start + Vector2.up * cellSize * 0.5f,
                start + Vector2.one * cellSize * 0.5f
            };

            foreach (Vector2 origin in starts)
            {
                int width = Mathf.Min(MaximumSide, Mathf.FloorToInt((last.x - origin.x) / cellSize) + 1);
                int depth = Mathf.Min(MaximumSide, Mathf.FloorToInt((last.y - origin.y) / cellSize) + 1);
                if (width < 1 || depth < 1 || width * depth < MinimumCells ||
                    (best != null && width * depth <= best.Layout.CellCount))
                    continue;

                RoomMazePlan plan = TryGrid(reference, floor, entranceAim, obstructed, seed, cellSize, half,
                    origin, width, depth);
                if (plan != null && (best == null || plan.Layout.CellCount > best.Layout.CellCount))
                    best = plan;
            }

            return best;
        }

        private static RoomMazePlan TryGrid(Pose reference, Vector2[] floor, Vector2 entranceAim,
            Func<Pose, bool> obstructed, int seed, float cellSize, float half, Vector2 first, int width, int depth)
        {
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
