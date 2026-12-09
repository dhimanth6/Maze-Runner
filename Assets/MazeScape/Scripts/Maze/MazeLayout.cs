using System;
using UnityEngine;

namespace MazeScape.Maze
{
    public sealed class MazeLayout
    {
        // North, East, South, West. Each open edge is recorded on both cells.
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        private readonly bool[,,] passages;

        public MazeLayout(int size)
        {
            if (size < 2)
                throw new ArgumentOutOfRangeException(nameof(size));

            Size = size;
            passages = new bool[size, size, Directions.Length];
        }

        public int Size { get; }
        public Vector2Int Start => Vector2Int.zero;
        public Vector2Int Goal => new Vector2Int(Size - 1, Size - 1);

        public bool Inside(Vector2Int cell)
        {
            return cell.x >= 0 && cell.x < Size && cell.y >= 0 && cell.y < Size;
        }

        public bool CanMove(Vector2Int from, Vector2Int to)
        {
            if (!Inside(from) || !Inside(to))
                return false;

            int direction = Array.IndexOf(Directions, to - from);
            return direction >= 0 && passages[from.x, from.y, direction];
        }

        public void OpenPassage(Vector2Int from, Vector2Int to)
        {
            int direction = Array.IndexOf(Directions, to - from);
            if (direction < 0 || !Inside(from) || !Inside(to))
                throw new ArgumentException("Passages must connect adjacent cells inside the maze.");

            passages[from.x, from.y, direction] = true;
            passages[to.x, to.y, (direction + 2) % Directions.Length] = true;
        }
    }
}
