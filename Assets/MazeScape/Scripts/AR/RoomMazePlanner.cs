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
        private const int DefaultMaximumSide = 14;
        private const int DefaultMinimumCells = 4;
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
            float clearance, Func<Pose, bool> obstructed, int seed, float cellSize = MazeSettings.CellSize,
            int maximumSide = DefaultMaximumSide, int minimumCells = DefaultMinimumCells)
        {
            if (maximumSide < 2 || floor.Length < 3 || !float.IsFinite(cellSize) || cellSize <= 0f)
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
            float maxSpan = (maximumSide - 1) * cellSize;
            start.x = Mathf.Clamp(-maxSpan * 0.5f, first.x, Mathf.Max(first.x, last.x - maxSpan));
            start.y = Mathf.Clamp(-maxSpan * 0.5f, first.y, Mathf.Max(first.y, last.y - maxSpan));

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

            foreach (Vector2 gridStart in starts)
            {
                best = BestAt(gridStart, best);
                if (best != null && best.Layout.CellCount == maximumSide * maximumSide)
                    return best;
            }

            // If the aimed patch is too close to an edge or obstacle, check its immediate neighbours.
            if (best == null && maximumSide <= 3)
            {
                foreach (Vector2 shift in new[] { Vector2.right, -Vector2.right, Vector2.up, -Vector2.up })
                {
                    Vector2 nearby = centred + shift * cellSize;
                    nearby = Vector2.Max(first, Vector2.Min(last, nearby));
                    best = BestAt(nearby, best);
                }
            }
            return best;

            RoomMazePlan BestAt(Vector2 origin, RoomMazePlan current)
            {
                int width = Mathf.Min(maximumSide, Mathf.FloorToInt((last.x - origin.x) / cellSize) + 1);
                int depth = Mathf.Min(maximumSide, Mathf.FloorToInt((last.y - origin.y) / cellSize) + 1);
                if (width < 1 || depth < 1 || width * depth < minimumCells ||
                    (current != null && width * depth <= current.Layout.CellCount))
                    return current;

                RoomMazePlan plan = TryGrid(reference, floor, entranceAim, obstructed, seed, cellSize, half,
                    origin, width, depth, minimumCells);
                return plan != null && (current == null || plan.Layout.CellCount > current.Layout.CellCount)
                    ? plan : current;
            }
        }

        private static RoomMazePlan TryGrid(Pose reference, Vector2[] floor, Vector2 entranceAim,
            Func<Pose, bool> obstructed, int seed, float cellSize, float half, Vector2 first, int width, int depth, int minimumCells)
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
                if (component.Count < minimumCells)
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

            MazeLayout layout = GenerateRoute(Mathf.Max(2, width, depth), chosen, start, entrance, cellSize, seed);
            return new RoomMazePlan(pose, layout);
        }

        public static RoomMazePlan[] CreateDifficultyOptions(RoomMazePlan plan)
        {
            MazeLayout layout = plan.Layout;
            var cells = new HashSet<Vector2Int>();
            for (int z = 0; z < layout.Size; z++)
            for (int x = 0; x < layout.Size; x++)
            {
                var cell = new Vector2Int(x, z);
                if (layout.Inside(cell))
                    cells.Add(cell);
            }

            var entrance = layout.StartOpening.Value;
            int seed = layout.GenerationSeed.Value;
            var baseRoute = LongRoute(layout.Size, cells, layout.Start, entrance, layout.CellSize, seed);
            if (baseRoute.Count >= 10)
            {
                return new[]
                {
                    BuildDifficulty(plan.Pose, layout.Size, cells, baseRoute, entrance, layout.CellSize, seed, 4, 0),
                    BuildDifficulty(plan.Pose, layout.Size, cells, baseRoute, entrance, layout.CellSize, seed, 7, 1),
                    BuildDifficulty(plan.Pose, layout.Size, cells, baseRoute, entrance, layout.CellSize, seed, 11, 3)
                };
            }

            // A denser grid adds turns within the same checked floor, even in a two-cell aisle.
            var smallerCells = new HashSet<Vector2Int>();
            foreach (Vector2Int cell in cells)
            for (int z = 0; z < 2; z++)
            for (int x = 0; x < 2; x++)
                smallerCells.Add(2 * cell + new Vector2Int(x, z));

            float width = layout.CellSize * 0.5f;
            int size = layout.Size * 2;
            var smallerPose = new Pose(ToWorld(plan.Pose, -Vector2.one * width * 0.5f), plan.Pose.rotation);
            Vector2Int outward = MazeLayout.Offset(entrance);
            Vector2Int start = 2 * layout.Start + new Vector2Int(Mathf.Max(0, outward.x), Mathf.Max(0, outward.y));
            var longerRoute = LongRoute(size, smallerCells, start, entrance, width, seed);
            if (longerRoute.Count <= 5)
                longerRoute = RouteAroundTwoCells(layout.Start, baseRoute[1], start);
            return new[]
            {
                BuildDifficulty(plan.Pose, layout.Size, cells, baseRoute, entrance, layout.CellSize, seed, 3, 0),
                BuildDifficulty(smallerPose, size, smallerCells, longerRoute, entrance, width, seed, 5, 0),
                BuildDifficulty(smallerPose, size, smallerCells, longerRoute, entrance, width, seed, 10, 2)
            };
        }

        private static List<Vector2Int> RouteAroundTwoCells(Vector2Int first, Vector2Int second, Vector2Int start)
        {
            // Two adjacent scanned cells subdivide into a two-by-four rectangle.
            Vector2Int low = 2 * Vector2Int.Min(first, second);
            Vector2Int high = 2 * Vector2Int.Max(first, second) + Vector2Int.one;
            var perimeter = new List<Vector2Int>(8);
            for (int x = low.x; x < high.x; x++) perimeter.Add(new Vector2Int(x, low.y));
            for (int z = low.y; z < high.y; z++) perimeter.Add(new Vector2Int(high.x, z));
            for (int x = high.x; x > low.x; x--) perimeter.Add(new Vector2Int(x, high.y));
            for (int z = high.y; z > low.y; z--) perimeter.Add(new Vector2Int(low.x, z));
            int firstIndex = perimeter.IndexOf(start);
            var route = new List<Vector2Int>(perimeter.Count);
            for (int i = 0; i < perimeter.Count; i++)
                route.Add(perimeter[(firstIndex + i) % perimeter.Count]);
            return route;
        }

        private static List<Vector2Int> LongRoute(int size, HashSet<Vector2Int> cells, Vector2Int start,
            MazeDirection entrance, float width, int seed)
        {
            List<Vector2Int> best = new();
            for (int i = 0; i < 32; i++)
            {
                MazeLayout layout = BuildRoute(size, cells, start, entrance, width, unchecked(seed + i));
                var route = MazePathfinder.FindPath(layout, start, layout.Goal);
                if (route.Count > best.Count)
                    best = route;
            }
            return best;
        }

        private static RoomMazePlan BuildDifficulty(Pose pose, int size, HashSet<Vector2Int> scannedCells,
            List<Vector2Int> route, MazeDirection entrance, float width, int seed, int routeCells, int branchCount)
        {
            int length = Math.Min(route.Count, routeCells);
            var activeCells = new HashSet<Vector2Int>();
            for (int i = 0; i < length; i++)
                activeCells.Add(route[i]);

            var branches = new List<(Vector2Int From, Vector2Int To)>();
            for (int i = 1; i < length - 1 && branches.Count < branchCount; i++)
            {
                for (var direction = MazeDirection.North; direction <= MazeDirection.West; direction++)
                {
                    Vector2Int next = route[i] + MazeLayout.Offset(direction);
                    if (!scannedCells.Contains(next) || !activeCells.Add(next))
                        continue;
                    branches.Add((route[i], next));
                    break;
                }
            }

            var layout = new MazeLayout(size, activeCells, route[0], width) { GenerationSeed = seed, Goal = route[length - 1] };
            for (int i = 1; i < length; i++)
                layout.OpenPassage(route[i - 1], route[i]);
            foreach (var branch in branches)
                layout.OpenPassage(branch.From, branch.To);
            layout.CreateEntrance(entrance);
            return new RoomMazePlan(pose, layout);
        }

        private static int RouteScore(MazeLayout layout)
        {
            MazeComplexity complexity = MazeComplexity.Evaluate(layout);
            return 2 * complexity.ShortestSolutionLength + 2 * complexity.SolutionTurns + complexity.Intersections;
        }

        private static MazeLayout BuildRoute(int size, HashSet<Vector2Int> cells, Vector2Int start,
            MazeDirection entrance, float width, int seed)
        {
            var layout = new MazeLayout(size, cells, start, width) { GenerationSeed = seed };
            layout.Goal = MazeGenerator.Carve(layout, seed);
            layout.CreateEntrance(entrance);
            return layout;
        }

        private static MazeLayout GenerateRoute(int size, HashSet<Vector2Int> cells, Vector2Int start,
            MazeDirection entrance, float width, int seed)
        {
            MazeLayout best = null;
            int bestScore = -1;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                MazeLayout layout = BuildRoute(size, cells, start, entrance, width, unchecked(seed + attempt));
                int score = RouteScore(layout);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = layout;
                }
            }
            return best;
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
