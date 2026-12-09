using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    public enum MazeDifficulty
    {
        Easy,
        Normal,
        Hard
    }

    public readonly struct MazeDifficultySettings
    {
        internal MazeDifficultySettings(int gridSize, int suggestedHints, int minimumSolutionLength)
        {
            GridSize = gridSize;
            SuggestedHints = suggestedHints;
            MinimumSolutionLength = minimumSolutionLength;
        }

        public int GridSize { get; }
        public int SuggestedHints { get; }
        public int MinimumSolutionLength { get; }
    }

    public static class MazeSettings
    {
        public const float CellSize = 0.8f;
        public const float WallThickness = 0.04f;

        private static readonly MazeDifficultySettings Easy = new MazeDifficultySettings(3, 3, 4);
        private static readonly MazeDifficultySettings Normal = new MazeDifficultySettings(4, 2, 8);
        private static readonly MazeDifficultySettings Hard = new MazeDifficultySettings(5, 1, 14);

        public static MazeDifficultySettings ForDifficulty(MazeDifficulty difficulty)
        {
            switch (difficulty)
            {
                case MazeDifficulty.Easy: return Easy;
                case MazeDifficulty.Normal: return Normal;
                case MazeDifficulty.Hard: return Hard;
                default: throw new ArgumentOutOfRangeException(nameof(difficulty));
            }
        }

        public static int GridSize(MazeDifficulty difficulty) => ForDifficulty(difficulty).GridSize;

        internal static int MinimumSolutionLength(int size)
        {
            if (size == Easy.GridSize)
                return Easy.MinimumSolutionLength;
            if (size == Normal.GridSize)
                return Normal.MinimumSolutionLength;
            if (size == Hard.GridSize)
                return Hard.MinimumSolutionLength;
            return 0;
        }
    }

    public readonly struct MazeComplexity
    {
        private MazeComplexity(int deadEnds, int shortestSolutionLength, int solutionTurns, int intersections, float solutionCoveragePercent)
        {
            DeadEnds = deadEnds;
            ShortestSolutionLength = shortestSolutionLength;
            SolutionTurns = solutionTurns;
            Intersections = intersections;
            SolutionCoveragePercent = solutionCoveragePercent;
        }

        public int DeadEnds { get; }
        // An unreachable goal has length -1. Coverage includes the start and goal.
        public int ShortestSolutionLength { get; }
        public int SolutionTurns { get; }
        public int Intersections { get; }
        public float SolutionCoveragePercent { get; }

        public static MazeComplexity Evaluate(MazeLayout layout)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));

            List<Vector2Int> path = MazePathfinder.FindPath(layout, layout.Start, layout.Goal);
            int turns = 0;
            for (int i = 2; i < path.Count; i++)
            {
                if (path[i - 1] - path[i - 2] != path[i] - path[i - 1])
                    turns++;
            }

            int deadEnds = 0;
            int intersections = 0;
            for (int z = 0; z < layout.Size; z++)
            {
                for (int x = 0; x < layout.Size; x++)
                {
                    var cell = new Vector2Int(x, z);
                    if (!layout.Inside(cell))
                        continue;
                    int degree = 0;
                    foreach (Vector2Int neighbour in layout.GetNeighbours(cell))
                    {
                        if (layout.CanMove(cell, neighbour))
                            degree++;
                    }

                    if (degree == 1)
                        deadEnds++;
                    if (degree >= 3)
                        intersections++;
                }
            }

            return new MazeComplexity(deadEnds, path.Count - 1, turns, intersections, 100f * path.Count / layout.CellCount);
        }
    }
}
