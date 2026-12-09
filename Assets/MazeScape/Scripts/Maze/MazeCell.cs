using UnityEngine;

namespace MazeScape.Maze
{
    public enum MazeDirection
    {
        North,
        East,
        South,
        West
    }

    public sealed class MazeCell
    {
        private int walls = 0b1111;

        internal MazeCell(Vector2Int position)
        {
            Position = position;
        }

        public Vector2Int Position { get; }
        public int X => Position.x;
        public int Z => Position.y;

        // Generation marks each cell when it enters the DFS stack.
        public bool Visited { get; internal set; }

        public bool HasWall(MazeDirection direction)
        {
            if ((uint)direction > (uint)MazeDirection.West)
                throw new System.ArgumentOutOfRangeException(nameof(direction));

            return (walls & (1 << (int)direction)) != 0;
        }

        internal void Open(MazeDirection direction)
        {
            walls &= ~(1 << (int)direction);
        }
    }
}
