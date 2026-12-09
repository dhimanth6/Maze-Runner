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
            : this(size, null, Vector2Int.zero)
        {
        }

        internal MazeLayout(int size, HashSet<Vector2Int> activeCells, Vector2Int start, float cellSize = MazeSettings.CellSize)
        {
            if (size < 2)
                throw new ArgumentOutOfRangeException(nameof(size));
            if (!float.IsFinite(cellSize) || cellSize <= 0f)
                throw new ArgumentOutOfRangeException(nameof(cellSize));

            Size = size;
            CellSize = cellSize;
            Start = start;
            IsRoomLayout = activeCells != null;
            Goal = new Vector2Int(Size - 1, Size - 1);
            cells = new MazeCell[size, size];
            for (int z = 0; z < size; z++)
            {
                for (int x = 0; x < size; x++)
                {
                    var position = new Vector2Int(x, z);
                    if (activeCells == null || activeCells.Contains(position))
                    {
                        cells[x, z] = new MazeCell(position);
                        CellCount++;
                    }
                }
            }
        }

        public const MazeDirection EntranceDirection = MazeDirection.West;
        public const MazeDirection ExitDirection = MazeDirection.East;
        public int Size { get; }
        public int? GenerationSeed { get; internal set; }
        public int CellCount { get; }
        public float CellSize { get; }
        public bool IsRoomLayout { get; }
        public Vector2Int Start { get; }
        public Vector2Int Goal { get; internal set; }
        public MazeDirection? StartOpening { get; private set; }
        public MazeDirection? GoalOpening { get; private set; }

        public bool Inside(Vector2Int cell)
        {
            return cell.x >= 0 && cell.x < Size && cell.y >= 0 && cell.y < Size && cells[cell.x, cell.y] != null;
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

        internal void CreateEntrance(MazeDirection direction = EntranceDirection)
        {
            StartOpening = direction;
            GetCell(Start).Open(direction);
        }

        internal void CreateExit(MazeDirection direction = ExitDirection)
        {
            GoalOpening = direction;
            GetCell(Goal).Open(direction);
        }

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
