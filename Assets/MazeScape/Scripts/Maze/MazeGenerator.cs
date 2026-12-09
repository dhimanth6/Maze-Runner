using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeScape.Maze
{
    public sealed class MazeGenerator : IMazeGenerator
    {
        private readonly int maxAttempts;

        public MazeGenerator(int maxAttempts = 32)
        {
            if (maxAttempts < 1)
                throw new ArgumentOutOfRangeException(nameof(maxAttempts));

            this.maxAttempts = maxAttempts;
        }

        public MazeLayout GenerateMaze(int size, int seed)
        {
            int minimumLength = MazeSettings.MinimumSolutionLength(size);
            MazeLayout best = GenerateFromSeed(size, seed);
            int bestLength = SolutionLength(best);

            for (int attempt = 1; attempt < maxAttempts && bestLength < minimumLength; attempt++)
            {
                MazeLayout candidate = GenerateFromSeed(size, unchecked(seed + attempt));
                int length = SolutionLength(candidate);
                if (length > bestLength)
                {
                    best = candidate;
                    bestLength = length;
                }
            }

            return best;
        }

        // Replays exactly the seed stored on a layout, without difficulty retries.
        public MazeLayout GenerateFromSeed(int size, int seed)
        {
            var layout = new MazeLayout(size) { GenerationSeed = seed };
            Carve(layout, seed);
            layout.CreateEntrance();
            layout.CreateExit();
            return layout;
        }

        internal static Vector2Int Carve(MazeLayout layout, int seed)
        {
            var random = new System.Random(seed);
            var stack = new Stack<MazeCell>();
            var candidates = new List<MazeCell>(4);
            MazeCell start = layout.GetCell(layout.Start);
            Vector2Int farthest = layout.Start;
            int greatestDepth = 1;
            start.Visited = true;
            stack.Push(start);

            while (stack.Count > 0)
            {
                MazeCell current = stack.Peek();
                candidates.Clear();
                foreach (Vector2Int position in layout.GetNeighbours(current.Position))
                {
                    MazeCell neighbour = layout.GetCell(position);
                    if (!neighbour.Visited)
                        candidates.Add(neighbour);
                }

                if (candidates.Count == 0)
                {
                    stack.Pop();
                    continue;
                }

                MazeCell next = candidates[random.Next(candidates.Count)];
                layout.OpenPassage(current.Position, next.Position);
                next.Visited = true;
                stack.Push(next);
                if (stack.Count > greatestDepth)
                {
                    greatestDepth = stack.Count;
                    farthest = next.Position;
                }
            }

            return farthest;
        }

        private static int SolutionLength(MazeLayout layout)
        {
            return MazePathfinder.FindPath(layout, layout.Start, layout.Goal).Count - 1;
        }
    }
}
