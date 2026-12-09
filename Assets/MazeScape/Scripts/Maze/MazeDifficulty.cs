using System;

namespace MazeScape.Maze
{
    public enum MazeDifficulty
    {
        Easy,
        Normal,
        Hard
    }

    public static class MazeSettings
    {
        public const float CellSize = 0.8f;

        public static int GridSize(MazeDifficulty difficulty)
        {
            switch (difficulty)
            {
                case MazeDifficulty.Easy: return 3;
                case MazeDifficulty.Normal: return 4;
                case MazeDifficulty.Hard: return 5;
                default: throw new ArgumentOutOfRangeException(nameof(difficulty));
            }
        }
    }
}
