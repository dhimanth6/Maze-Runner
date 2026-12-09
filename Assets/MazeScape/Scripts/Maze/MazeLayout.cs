using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    public sealed class MazeLayout
    {
        private static readonly Vector2Int[] Offsets =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        private readonly MazeCell[,] cells;

        public MazeLayout(int size)
        {
            if (size < 2)
                throw new ArgumentOutOfRangeException(nameof(size));

            Size = size;
            cells = new MazeCell[size, size];
            for (int z = 0; z < size; z++)
            {
                for (int x = 0; x < size; x++)
                    cells[x, z] = new MazeCell(new Vector2Int(x, z));
            }
        }

        public const MazeDirection EntranceDirection = MazeDirection.West;
        public const MazeDirection ExitDirection = MazeDirection.East;
        public int Size { get; }
        public int? GenerationSeed { get; internal set; }
        public Vector2Int Start => Vector2Int.zero;
        public Vector2Int Goal => new Vector2Int(Size - 1, Size - 1);

        public bool Inside(Vector2Int cell)
        {
            return cell.x >= 0 && cell.x < Size && cell.y >= 0 && cell.y < Size;
        }

        public MazeCell GetCell(Vector2Int cell)
        {
            if (!Inside(cell))
                throw new ArgumentOutOfRangeException(nameof(cell));

            return cells[cell.x, cell.y];
        }

        public IEnumerable<Vector2Int> GetNeighbours(Vector2Int cell)
        {
            if (!Inside(cell))
                yield break;

            foreach (Vector2Int offset in Offsets)
            {
                Vector2Int neighbour = cell + offset;
                if (Inside(neighbour))
                    yield return neighbour;
            }
        }

        public bool HasWall(Vector2Int cell, MazeDirection direction)
        {
            return GetCell(cell).HasWall(direction);
        }

        public bool CanMove(Vector2Int from, Vector2Int to)
        {
            if (!Inside(from) || !Inside(to))
                return false;

            int direction = Array.IndexOf(Offsets, to - from);
            if (direction < 0)
                return false;

            var edge = (MazeDirection)direction;
            return !HasWall(from, edge) && !HasWall(to, Opposite(edge));
        }

        public void OpenPassage(Vector2Int from, Vector2Int to)
        {
            int direction = Array.IndexOf(Offsets, to - from);
            if (!Inside(from) || !Inside(to) || direction < 0)
                throw new ArgumentException("Passages must connect adjacent cells inside the maze.");

            var edge = (MazeDirection)direction;
            GetCell(from).Open(edge);
            GetCell(to).Open(Opposite(edge));
        }

        internal void CreateEntrance() => GetCell(Start).Open(EntranceDirection);
        internal void CreateExit() => GetCell(Goal).Open(ExitDirection);

        internal static Vector2Int Offset(MazeDirection direction) => Offsets[(int)direction];
        internal static MazeDirection Opposite(MazeDirection direction) => (MazeDirection)(((int)direction + 2) % 4);

        internal static MazeDirection DirectionBetween(Vector2Int from, Vector2Int to)
        {
            int index = Array.IndexOf(Offsets, to - from);
            if (index < 0)
                throw new ArgumentException("Direction requires two adjacent cells.");

            return (MazeDirection)index;
        }
    }
}
