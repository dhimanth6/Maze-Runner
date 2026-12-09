using System;
using System.Collections.Generic;
using MazeScape.Maze;
using UnityEditor;
using UnityEngine;

namespace MazeScape.Tests
{
    public static class MazeEngineChecks
    {
        [MenuItem("MazeScape/Run Maze Engine Checks")]
        public static void Run()
        {
            var generator = new MazeGenerator();
            var position = new Vector3(4f, 1f, -2f);
            Quaternion rotation = Quaternion.Euler(0f, 37f, 0f);
            CheckPathEdgeCases();
            CheckRetryFallback(generator);

            var anchor = new GameObject("Geometry test anchor");
            try
            {
                using (var builder = new MazeBuilder(generator))
                {
                    foreach (MazeDifficulty difficulty in Enum.GetValues(typeof(MazeDifficulty)))
                    {
                        MazeDifficultySettings settings = MazeSettings.ForDifficulty(difficulty);
                        int[] completions = CheckPreset(builder, generator, settings, position, rotation);
                        Require(completions[0] > 1, $"{difficulty} should produce distinct layouts.");
                        Require(completions[1] > 0, $"{difficulty} should have layouts meeting the minimum length.");
                        Debug.Log($"{difficulty}: {completions[1]}/100 seeds met the {settings.MinimumSolutionLength}-move target.");
                    }

                    builder.Root.SetParent(anchor.transform, true);
                    Transform previous = builder.Root;
                    builder.RebuildMaze(987);
                    Require(previous == null && builder.Root.parent == anchor.transform, "Rebuild must remove the old root and keep its anchor.");
                    Require(Vector3.Distance(builder.Root.position, position) < 0.0001f &&
                        Quaternion.Angle(builder.Root.rotation, rotation) < 0.01f, "Rebuild changed the world pose.");
                    builder.Clear();
                    builder.Clear();
                    var hints = new MazeHintSystem(builder);
                    Require(builder.Layout == null && anchor.transform.childCount == 0 &&
                        !hints.TryGetHint(Vector2Int.zero, out _), "Clear must remove geometry and disable hints.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(anchor);
            }

            Debug.Log("Maze engine checks passed for 300 seeded layouts, including geometry and hints.");
        }

        private static int[] CheckPreset(MazeBuilder builder, MazeGenerator generator, MazeDifficultySettings settings,
            Vector3 position, Quaternion rotation)
        {
            var signatures = new HashSet<string>();
            var hints = new MazeHintSystem(builder);
            int targetsMet = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                int size = settings.GridSize;
                builder.Build(position, rotation, size, seed);
                MazeLayout layout = builder.Layout;
                MazeValidation validation = MazeValidator.Validate(layout);
                string label = $"{size}x{size}, requested seed {seed}, actual seed {builder.Seed}";
                Require(validation.IsPerfect && validation.ReachableCells == size * size, $"Invalid maze for {label}.");

                string signature = Signature(layout);
                Require(signature == Signature(generator.GenerateMaze(size, seed)), $"Non-reproducible request for {label}.");
                Require(signature == Signature(generator.GenerateFromSeed(size, builder.Seed)), $"Actual seed did not replay {label}.");
                signatures.Add(signature);

                List<Vector2Int> path = builder.FindPath(layout.Start, layout.Goal);
                Require(path[0] == layout.Start && path[path.Count - 1] == layout.Goal, $"Wrong path endpoints for {label}.");
                for (int i = 1; i < path.Count; i++)
                    Require(layout.CanMove(path[i - 1], path[i]), $"Path crosses a wall for {label}.");

                MazeComplexity complexity = builder.Complexity;
                Require(complexity.ShortestSolutionLength == path.Count - 1 && complexity.DeadEnds >= 2 &&
                    complexity.SolutionTurns > 0 &&
                    Mathf.Approximately(complexity.SolutionCoveragePercent, 100f * path.Count / (size * size)),
                    $"Invalid complexity for {label}.");
                if (complexity.ShortestSolutionLength >= settings.MinimumSolutionLength)
                    targetsMet++;

                foreach (Vector2Int cell in Cells(size))
                {
                    Require(layout.GetCell(cell).Visited, $"DFS left an unvisited cell for {label}.");
                    Require(builder.WorldToCell(builder.CellToWorld(cell)) == cell, $"Coordinate round trip failed for {label}.");
                }

                Require(hints.TryGetHint(layout.Start, out MazeHint hint) && hint.NextCell == path[1] &&
                    hint.RemainingMoves == path.Count - 1 && builder.WorldToCell(hint.WorldPosition) == hint.NextCell,
                    $"Invalid hint for {label}.");
                Vector2Int next = hint.NextCell - layout.Start;
                Require(hint.Direction == (next.x == 1 ? MazeDirection.East : MazeDirection.North), $"Wrong hint direction for {label}.");
                Require(!hints.TryGetHint(layout.Goal, out _) && !hints.TryGetHint(Vector2Int.left, out _),
                    $"Unexpected hint at goal or outside the grid for {label}.");
                CheckGeometry(builder, validation, label);
            }

            return new[] { signatures.Count, targetsMet };
        }

        private static void CheckGeometry(MazeBuilder builder, MazeValidation validation, string label)
        {
            int size = builder.Layout.Size;
            float minimum = -MazeSettings.CellSize * 0.5f - 0.0001f;
            float maximum = (size - 0.5f) * MazeSettings.CellSize + 0.0001f;
            var wallCenters = new HashSet<Vector3>();
            foreach (Transform child in builder.Root)
            {
                Vector3 halfScale = child.localScale * 0.5f;
                Vector3 low = child.localPosition - halfScale;
                Vector3 high = child.localPosition + halfScale;
                Require(low.x >= minimum && low.z >= minimum && high.x <= maximum && high.z <= maximum,
                    $"Geometry exceeds the footprint for {label}.");

                if (child.name.StartsWith("Wall_", StringComparison.Ordinal))
                    Require(wallCenters.Add(child.localPosition), $"Duplicate wall for {label}.");
            }

            int expectedWalls = 2 * size * (size - 1) - validation.InternalPassages + 4 * size - 2;
            Require(wallCenters.Count == expectedWalls && builder.Root.childCount == expectedWalls + 2,
                $"Wrong wall or marker count for {label}.");
            Transform start = builder.Root.Find("StartMarker");
            Transform exit = builder.Root.Find("ExitMarker");
            Require(start != null && exit != null && builder.WorldToCell(start.position) == builder.Layout.Start &&
                builder.WorldToCell(exit.position) == builder.Layout.Goal, $"Wrong marker position for {label}.");
            Require(builder.Root.Find("Wall_0_0_West") == null &&
                builder.Root.Find($"Wall_{size - 1}_{size - 1}_East") == null, $"An opening is walled off for {label}.");
        }

        private static void CheckPathEdgeCases()
        {
            var square = new MazeLayout(3);
            Vector2Int origin = square.Start;
            Vector2Int east = Vector2Int.right;
            Vector2Int north = Vector2Int.up;
            Vector2Int corner = east + north;
            square.OpenPassage(origin, north);
            square.OpenPassage(north, corner);
            square.OpenPassage(corner, east);
            square.OpenPassage(origin, east);

            Require(MazePathfinder.FindPath(square, origin, east).Count == 2, "BFS must choose the shortest of two routes.");
            Require(MazePathfinder.FindPath(square, origin, origin).Count == 1, "A path to the current cell should contain one cell.");
            Require(MazePathfinder.FindPath(square, origin, square.Goal).Count == 0, "An unreachable goal should return an empty path.");
            Require(MazePathfinder.FindPath(square, Vector2Int.left, east).Count == 0 &&
                !square.CanMove(origin, Vector2Int.left) && !square.CanMove(origin, corner), "Out-of-bounds and diagonal moves must be rejected.");
            Require(!MazeValidator.Validate(square).IsPerfect, "Validation should reject a disconnected layout with a cycle.");
        }

        private static void CheckRetryFallback(MazeGenerator generator)
        {
            const int size = 5;
            const int attempts = 4;
            int threshold = MazeSettings.ForDifficulty(MazeDifficulty.Hard).MinimumSolutionLength;
            int failures = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                MazeLayout first = generator.GenerateFromSeed(size, seed);
                int firstLength = MazeComplexity.Evaluate(first).ShortestSolutionLength;
                if (firstLength >= threshold)
                    continue;

                failures++;
                var noRetry = new MazeGenerator(1);
                var bounded = new MazeGenerator(attempts);
                Require(MazeComplexity.Evaluate(noRetry.GenerateMaze(size, seed)).ShortestSolutionLength == firstLength,
                    "A one-attempt generator must return its valid fallback.");

                int expectedSeed = seed;
                int bestLength = firstLength;
                for (int attempt = 1; attempt < attempts && bestLength < threshold; attempt++)
                {
                    MazeLayout next = generator.GenerateFromSeed(size, seed + attempt);
                    int length = MazeComplexity.Evaluate(next).ShortestSolutionLength;
                    if (length > bestLength)
                    {
                        bestLength = length;
                        expectedSeed = seed + attempt;
                    }
                }

                MazeLayout chosen = bounded.GenerateMaze(size, seed);
                Require(chosen.GenerationSeed == expectedSeed && MazeValidator.Validate(chosen).IsPerfect,
                    "Retries must keep the best valid layout found within the attempt limit.");
            }

            Require(failures > 0, "Retry tests must exercise seeds below the difficulty target.");
        }

        private static IEnumerable<Vector2Int> Cells(int size)
        {
            for (int z = 0; z < size; z++)
            {
                for (int x = 0; x < size; x++)
                    yield return new Vector2Int(x, z);
            }
        }

        private static string Signature(MazeLayout layout)
        {
            var signature = new System.Text.StringBuilder();
            foreach (Vector2Int cell in Cells(layout.Size))
            {
                for (var direction = MazeDirection.North; direction <= MazeDirection.West; direction++)
                    signature.Append(layout.HasWall(cell, direction) ? '1' : '0');
            }

            return signature.ToString();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
