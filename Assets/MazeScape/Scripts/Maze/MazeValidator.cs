using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    public readonly struct MazeValidation
    {
        internal MazeValidation(int cellCount, int reachableCells, int internalPassages, bool exitReachable, bool wallsSymmetric, bool boundaryValid)
        {
            CellCount = cellCount;
            ReachableCells = reachableCells;
            InternalPassages = internalPassages;
            ExitReachable = exitReachable;
            WallsSymmetric = wallsSymmetric;
            BoundaryValid = boundaryValid;
        }

        public int CellCount { get; }
        public int ReachableCells { get; }
        public int InternalPassages { get; }
        public bool ExitReachable { get; }
        public bool WallsSymmetric { get; }
        public bool BoundaryValid { get; }
        public bool IsPerfect => ExitReachable && WallsSymmetric && BoundaryValid &&
            ReachableCells == CellCount && InternalPassages == CellCount - 1;
    }

    public static class MazeValidator
    {
        public static MazeValidation Validate(MazeLayout layout)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));

            int passages = 0;
            bool symmetric = true;
            bool boundaryValid = true;
            for (int z = 0; z < layout.Size; z++)
            {
                for (int x = 0; x < layout.Size; x++)
                {
                    var cell = new Vector2Int(x, z);
                    if (!layout.Inside(cell))
                        continue;
                    for (var direction = MazeDirection.North; direction <= MazeDirection.West; direction++)
                    {
                        Vector2Int neighbour = cell + MazeLayout.Offset(direction);
                        bool wall = layout.HasWall(cell, direction);
                        if (layout.Inside(neighbour))
                        {
                            symmetric &= wall == layout.HasWall(neighbour, MazeLayout.Opposite(direction));
                            if (!wall && (direction == MazeDirection.North || direction == MazeDirection.East))
                                passages++;
                        }
                        else
                        {
                            bool opening = (cell == layout.Start && direction == layout.StartOpening) ||
                                (cell == layout.Goal && direction == layout.GoalOpening);
                            boundaryValid &= wall != opening;
                        }
                    }
                }
            }

            Dictionary<Vector2Int, Vector2Int> reachable = MazePathfinder.Traverse(layout, layout.Start);
            return new MazeValidation(layout.CellCount, reachable.Count, passages,
                reachable.ContainsKey(layout.Goal), symmetric, boundaryValid);
        }
    }
}
