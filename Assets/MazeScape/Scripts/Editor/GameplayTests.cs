using System;
using MazeScape.AR;
using MazeScape.Gameplay;
using MazeScape.Maze;
using UnityEditor;
using UnityEngine;

namespace MazeScape.Tests
{
    public static class GameplayTests
    {
        [MenuItem("MazeScape/Run Gameplay Checks")]
        public static void Run()
        {
            CheckSegments();
            CheckSession();
            Debug.Log("MazeScape gameplay checks passed.");
        }

        private static void CheckSegments()
        {
            MazeLayout maze = new TestGenerator().GenerateMaze(3, 0);
            Check(MazeMovementValidator.ValidateSegment(maze, Grid(0, 0), Grid(0, 0)), "Same cell");
            Check(MazeMovementValidator.ValidateSegment(maze, Grid(0, 0), Grid(0, 2)), "Open multi-cell path");
            Check(MazeMovementValidator.ValidateSegment(maze, Grid(0, 2), Grid(0, 0)), "Reverse multi-cell path");
            Check(!MazeMovementValidator.ValidateSegment(maze, Grid(2, 0), Grid(0, 0)), "Closed intermediate edge");
            Check(!MazeMovementValidator.ValidateSegment(maze, Grid(0, 1), Grid(1, 2)), "Exact corner");
            Check(MazeMovementValidator.ValidateSegment(maze, Grid(0, 1), new Vector2(1.4f, 2.6f)),
                "Nearly diagonal open path");
            Check(!MazeMovementValidator.ValidateSegment(maze, Grid(0, 0), Grid(-1, 0)), "Outer boundary");
            Check(!MazeMovementValidator.ValidateSegment(maze, Grid(0, 0), new Vector2(float.NaN, 0)), "Invalid sample");
            Check(MazeMovementValidator.ValidateSegment(maze, new Vector2(0.5f, 1f), Grid(0, 0)), "Reverse boundary start");
        }

        private static void CheckSession()
        {
            string storageKey = $"MazeScape.Gameplay.Tests.{Guid.NewGuid():N}";
            var records = new HighScoreManager(storageKey);
            var placement = new TestPlacement();
            var builder = new MazeBuilder(new TestGenerator());
            var session = new GameSession(placement, builder, (_, cell) => cell + Vector2Int.up, records);
            int completions = 0;
            session.Completed += _ => completions++;

            try
            {
                Check(!session.TryStart(Vector2Int.zero), "Cannot start unplaced");
                Check(session.TryPlace(MazeDifficulty.Easy, 17), "Placement");
                Sample(session, builder, 1, 0);
                Check(session.State == GameState.Ready && session.Timer.Elapsed == 0f, "Wait for start cell");
                Sample(session, builder, 0, 0);
                Check(session.State == GameState.Running && session.Timer.Elapsed == 0f, "Start on entry");
                Sample(session, builder, 0, 0);
                Check(session.Scoring.Violations == 0, "Stationary sample");
                Check(session.TryRequestHint(out Vector2Int hint) && hint == Vector2Int.up
                    && session.Scoring.Score == 950, "Valid hint charges once");

                Sample(session, builder, 1, 0);
                Check(session.State == GameState.Recovering && session.Scoring.Violations == 1, "Wall violation");
                float recoveringTime = session.Timer.Elapsed;
                Sample(session, builder, 1, 0);
                Check(session.Scoring.Violations == 1 && session.Timer.Elapsed > recoveringTime,
                    "Recovery keeps time without repeated penalty");
                Sample(session, builder, 0, 0);
                Check(session.State == GameState.Running, "Return to last valid cell");

                placement.IsTracking = false;
                float pausedTime = session.Timer.Elapsed;
                Sample(session, builder, 0, 1);
                Check(session.State == GameState.TrackingPaused && session.Timer.Elapsed == pausedTime, "Tracking loss");
                placement.IsTracking = true;
                Check(!session.TryResume(builder.CellToWorld(builder.Layout.Goal))
                    && session.State == GameState.Recovering, "Cannot resume at the goal");
                Sample(session, builder, 0, 0);
                session.UpdatePlayer(builder.CellToWorld(builder.Layout.Goal), 0.01f);
                Check(session.State == GameState.TrackingPaused && session.Scoring.Violations == 1, "Tracking jump");
                Check(session.TryResume(builder.CellToWorld(Vector2Int.zero)), "Resume at last valid cell");
                Check(session.Pause(), "Manual pause");
                pausedTime = session.Timer.Elapsed;
                session.Tick(2f);
                Check(session.Timer.Elapsed == pausedTime && !session.TryRequestHint(out _), "Pause freezes time and hints");
                Check(session.TryResume(Vector2Int.zero), "Manual resume");

                Sample(session, builder, 0, 1);
                Sample(session, builder, 0, 2);
                Sample(session, builder, 1, 2);
                Sample(session, builder, 2, 2);
                Check(session.State == GameState.Completed && completions == 1, "Legal finish");
                float finishTime = session.Timer.Elapsed;
                Sample(session, builder, 2, 2);
                Check(completions == 1 && session.Timer.Elapsed == finishTime, "Results freeze on completion");
                var reopenedRecords = new HighScoreManager(storageKey);
                Check(reopenedRecords.GetHighScore(MazeDifficulty.Easy) == session.Result.finalScore
                    && reopenedRecords.GetHighScore(MazeDifficulty.Hard) == 0
                    && reopenedRecords.GetHistory().Count == 1, "Persist results by difficulty");

                Check(session.Restart() && session.State == GameState.Ready && session.Scoring.Score == 1000
                    && session.Timer.Elapsed == 0f && session.Result == null, "Restart current attempt");
                Sample(session, builder, 0, 0);
                Sample(session, builder, 0, 1);
                Sample(session, builder, 1, 1);
                Sample(session, builder, 2, 1);
                Sample(session, builder, 2, 2);
                Check(session.State == GameState.Recovering && completions == 1 && session.Result == null,
                    "Closed wall into the goal cannot finish");
                session.Tick(600f);
                Check(session.Scoring.Score == 0, "Score clamps at zero");
            }
            finally
            {
                if (builder.Root != null)
                    UnityEngine.Object.DestroyImmediate(builder.Root.gameObject);
                session.Reset();
                records.ClearHistory();
            }
        }

        private static Vector2 Grid(int x, int z) => new Vector2(x + 0.5f, z + 0.5f);

        private static void Sample(GameSession session, MazeBuilder builder, int x, int z)
        {
            session.UpdatePlayer(builder.CellToWorld(new Vector2Int(x, z)), 0.25f);
        }

        private static void Check(bool passed, string rule)
        {
            if (!passed)
                throw new InvalidOperationException($"Gameplay check failed: {rule}");
        }

        private sealed class TestPlacement : IPlacementSource
        {
            public bool IsTracking { get; set; } = true;

            public bool TryGetPlacement(int gridSize, float cellSize, out Pose pose, out Transform anchor)
            {
                pose = new Pose(new Vector3(3f, 0f, -5f), Quaternion.Euler(0f, 40f, 0f));
                anchor = null;
                return IsTracking;
            }

            public void ResetPlacement() { }
        }

        private sealed class TestGenerator : IMazeGenerator
        {
            public MazeLayout GenerateMaze(int size, int seed)
            {
                var maze = new MazeLayout(size);
                maze.OpenPassage(new Vector2Int(0, 0), new Vector2Int(0, 1));
                maze.OpenPassage(new Vector2Int(0, 1), new Vector2Int(0, 2));
                maze.OpenPassage(new Vector2Int(0, 2), new Vector2Int(1, 2));
                maze.OpenPassage(new Vector2Int(1, 2), new Vector2Int(2, 2));
                maze.OpenPassage(new Vector2Int(1, 0), new Vector2Int(2, 0));
                maze.OpenPassage(new Vector2Int(0, 1), new Vector2Int(1, 1));
                maze.OpenPassage(new Vector2Int(1, 1), new Vector2Int(2, 1));
                return maze;
            }
        }
    }
}
