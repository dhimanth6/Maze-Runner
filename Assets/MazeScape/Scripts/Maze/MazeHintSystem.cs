using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    public readonly struct MazeHint
    {
        internal MazeHint(MazeDirection direction, Vector2Int nextCell, Vector3 worldPosition, int remainingMoves)
        {
            Direction = direction;
            NextCell = nextCell;
            WorldPosition = worldPosition;
            RemainingMoves = remainingMoves;
        }

        public MazeDirection Direction { get; }
        public Vector2Int NextCell { get; }
        public Vector3 WorldPosition { get; }
        public int RemainingMoves { get; }
    }

    public sealed class MazeHintSystem
    {
        private readonly MazeBuilder builder;

        public MazeHintSystem(MazeBuilder builder)
        {
            this.builder = builder ?? throw new ArgumentNullException(nameof(builder));
        }

        public bool TryGetHint(Vector2Int currentCell, out MazeHint hint)
        {
            hint = default;
            if (builder.Root == null || builder.Layout == null)
                return false;

            List<Vector2Int> path = builder.FindPath(currentCell, builder.Layout.Goal);
            if (path.Count < 2)
                return false;

            Vector2Int nextCell = path[1];
            hint = new MazeHint(MazeLayout.DirectionBetween(currentCell, nextCell), nextCell,
                builder.CellToWorld(nextCell), path.Count - 1);
            return true;
        }
    }
}
