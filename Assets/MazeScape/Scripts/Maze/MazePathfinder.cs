using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    public static class MazePathfinder
    {
        // Includes both endpoints. Invalid or unreachable endpoints return an empty list.
        public static List<Vector2Int> FindPath(MazeLayout layout, Vector2Int start, Vector2Int goal)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));

            var path = new List<Vector2Int>();
            if (!layout.Inside(start) || !layout.Inside(goal))
                return path;

            Dictionary<Vector2Int, Vector2Int> parents = Traverse(layout, start, goal);
            if (!parents.ContainsKey(goal))
                return path;

            Vector2Int current = goal;
            path.Add(current);
            while (current != start)
            {
                current = parents[current];
                path.Add(current);
            }

            path.Reverse();
            return path;
        }

        internal static Dictionary<Vector2Int, Vector2Int> Traverse(MazeLayout layout, Vector2Int start, Vector2Int? goal = null)
        {
            var parents = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                if (current == goal)
                    break;

                foreach (Vector2Int neighbour in layout.GetNeighbours(current))
                {
                    if (!layout.CanMove(current, neighbour) || parents.ContainsKey(neighbour))
                        continue;

                    parents.Add(neighbour, current);
                    queue.Enqueue(neighbour);
                }
            }

            return parents;
        }
    }
}
