using System;
using MazeScape.Maze;
using UnityEngine;

namespace MazeScape.Gameplay
{
    public static class MazeMovementValidator
    {
        public static bool ValidateSegment(MazeLayout layout, Vector2 from, Vector2 to)
        {
            if (!IsInside(layout, from) || !IsInside(layout, to))
                return false;

            Vector2Int cell = Vector2Int.FloorToInt(from);
            Vector2Int target = Vector2Int.FloorToInt(to);
            double dx = (double)to.x - from.x;
            double dz = (double)to.y - from.y;
            int stepX = Math.Sign(dx);
            int stepZ = Math.Sign(dz);

            while (cell != target)
            {
                double nextX = cell.x == target.x ? double.PositiveInfinity
                    : (cell.x + (stepX > 0 ? 1 : 0) - (double)from.x) / dx;
                double nextZ = cell.y == target.y ? double.PositiveInfinity
                    : (cell.y + (stepZ > 0 ? 1 : 0) - (double)from.y) / dz;

                // A corner is not a doorway. Require a segment with an unambiguous crossing order.
                if (Math.Abs(nextX - nextZ) <= 1e-9)
                    return false;

                Vector2Int next = nextX < nextZ
                    ? cell + new Vector2Int(stepX, 0)
                    : cell + new Vector2Int(0, stepZ);
                if (!layout.CanMove(cell, next))
                    return false;

                cell = next;
            }

            return true;
        }

        public static bool IsInside(MazeLayout layout, Vector2 position)
        {
            return position.x >= 0f && position.x < layout.Size
                && position.y >= 0f && position.y < layout.Size
                && layout.Inside(Vector2Int.FloorToInt(position));
        }
    }
}
