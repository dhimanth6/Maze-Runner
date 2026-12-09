using System;
using MazeScape.AR;
using MazeScape.Maze;
using UnityEngine;

namespace MazeScape.Gameplay
{
    public enum GameState
    {
        Unplaced,
        Ready,
        Running,
        TrackingPaused,
        Completed,
        Recovering,
        Paused
    }

    public sealed class GameSession
    {
        private readonly IPlacementSource placement;
        private readonly MazeBuilder builder;
        private readonly Func<MazeLayout, Vector2Int, Vector2Int?> nextHint;
        private readonly GameStateManager states = new GameStateManager();

        public GameSession(IPlacementSource placement, MazeBuilder builder,
            Func<MazeLayout, Vector2Int, Vector2Int?> nextHint = null, HighScoreManager records = null)
        {
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            this.builder = builder ?? throw new ArgumentNullException(nameof(builder));
            this.nextHint = nextHint;
            Records = records ?? new HighScoreManager();
            Timer.Changed += Scoring.Refresh;
        }

        public GameState State => states.State;
        public event Action<GameState> StateChanged
        {
            add => states.Changed += value;
            remove => states.Changed -= value;
        }
        public event Action<GameResult> Completed;
        public GameTimer Timer { get; } = new GameTimer();
        public ScoreManager Scoring { get; } = new ScoreManager();
        public PlayerTracker Tracker { get; } = new PlayerTracker();
        public HighScoreManager Records { get; }
        public GameResult Result { get; private set; }
        public MazeDifficulty Difficulty { get; private set; } = MazeDifficulty.Normal;
        public Vector2Int PlayerCell { get; private set; }
        public int RemainingHints => MazeSettings.ForDifficulty(Difficulty).SuggestedHints - Scoring.HintsUsed;

        public bool TryPlace(MazeDifficulty difficulty, int seed)
        {
            if (State != GameState.Unplaced || !placement.IsTracking)
                return false;

            int size = MazeSettings.GridSize(difficulty);
            if (!placement.TryGetPlacement(size, MazeSettings.CellSize, out Pose pose, out Transform anchor))
                return false;

            try
            {
                builder.Build(pose.position, pose.rotation, size, seed);
                if (anchor != null)
                    builder.Root.SetParent(anchor, true);
            }
            catch
            {
                Reset();
                throw;
            }

            return BeginPlacedMaze(difficulty);
        }

        public bool BeginPlacedMaze(MazeDifficulty difficulty)
        {
            if (State != GameState.Unplaced || builder.Root == null || builder.Layout == null)
                return false;

            Difficulty = difficulty;
            PrepareAttempt();
            states.Change(GameState.Ready);
            return true;
        }

        public bool TryStart(Vector2Int currentCell)
        {
            if (State != GameState.Ready || !placement.IsTracking || currentCell != builder.Layout.Start)
                return false;

            StartAt(CellCenter(currentCell));
            return true;
        }

        public void UpdateTracking()
        {
            if ((State == GameState.Running || State == GameState.Recovering) && !placement.IsTracking)
                PauseForTracking();
        }

        public void Tick(float seconds)
        {
            UpdateTracking();
            Timer.Advance(State, seconds);
        }

        public void UpdatePlayer(Vector3 worldPosition, float seconds)
        {
            UpdateTracking();
            if (State == GameState.Unplaced || State == GameState.Completed || !placement.IsTracking)
                return;

            float frameSeconds = float.IsFinite(seconds) && seconds > 0f ? seconds : 0f;
            if (!Tracker.Sample(builder, worldPosition, frameSeconds) || Tracker.IsJump)
            {
                if (State == GameState.Running || State == GameState.Recovering)
                    PauseForTracking();
                return;
            }

            Timer.Advance(State, frameSeconds);
            switch (State)
            {
                case GameState.Ready:
                    if (Tracker.IsInsideMaze && Tracker.CurrentCell == builder.Layout.Start)
                        StartAt(Tracker.GridPosition);
                    break;
                case GameState.Running:
                    if (!Tracker.IsJitter)
                        ValidatePosition(Tracker.GridPosition);
                    break;
                case GameState.Recovering:
                    if (Tracker.IsInsideMaze && Tracker.CurrentCell == PlayerCell)
                        StartAt(Tracker.GridPosition);
                    break;
            }
        }

        public bool Pause()
        {
            UpdateTracking();
            if (State != GameState.Running && State != GameState.Recovering)
                return false;

            states.Change(GameState.Paused);
            Tracker.ResetSample();
            return true;
        }

        public bool TryResume(Vector2Int currentCell) => ResumeAt(CellCenter(currentCell));

        public bool TryResume(Vector3 worldPosition)
        {
            return builder.Root != null && ResumeAt(builder.GridPosition(worldPosition));
        }

        // Discrete input stays blocked at walls. Camera movement can physically cross them.
        public bool TryMove(Vector2Int nextCell)
        {
            UpdateTracking();
            if (State != GameState.Running || !builder.Layout.CanMove(PlayerCell, nextCell))
                return false;

            Tracker.Rebase(CellCenter(nextCell));
            AcceptPosition(CellCenter(nextCell));
            return true;
        }

        public bool TryRequestHint(out Vector2Int cell)
        {
            UpdateTracking();
            cell = default;
            if (State != GameState.Running || RemainingHints == 0 || nextHint == null)
                return false;

            Vector2Int? hint = nextHint(builder.Layout, PlayerCell);
            if (!hint.HasValue || !builder.Layout.CanMove(PlayerCell, hint.Value))
                return false;

            cell = hint.Value;
            Scoring.RegisterHint(Timer.Elapsed);
            return true;
        }

        public bool Restart()
        {
            if (State == GameState.Unplaced)
                return false;

            PrepareAttempt();
            states.Change(GameState.Ready);
            return true;
        }

        public void Reset()
        {
            builder.Clear();
            placement.ResetPlacement();
            ForgetPlacement();
        }

        public void ForgetPlacement()
        {
            Timer.Reset();
            Scoring.Reset();
            Tracker.ResetSample();
            Result = null;
            PlayerCell = default;
            states.Change(GameState.Unplaced);
        }

        private void PrepareAttempt()
        {
            Timer.Reset();
            Scoring.Reset();
            Tracker.ResetSample();
            Result = null;
            PlayerCell = builder.Layout.Start;
            Tracker.Accept(CellCenter(PlayerCell));
        }

        private void StartAt(Vector2 position)
        {
            Tracker.Rebase(position);
            states.Change(GameState.Running);
        }

        private void PauseForTracking()
        {
            Tracker.ResetSample();
            states.Change(GameState.TrackingPaused);
        }

        private bool ResumeAt(Vector2 position)
        {
            if ((State != GameState.Paused && State != GameState.TrackingPaused) || !placement.IsTracking)
                return false;
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y))
                return false;

            Tracker.ResetSample();
            if (!MazeMovementValidator.IsInside(builder.Layout, position)
                || Vector2Int.FloorToInt(position) != PlayerCell)
            {
                states.Change(GameState.Recovering);
                return false;
            }

            StartAt(position);
            return true;
        }

        private void ValidatePosition(Vector2 position)
        {
            if (!MazeMovementValidator.ValidateSegment(builder.Layout, Tracker.LastValidGridPosition, position))
            {
                Scoring.RegisterViolation(Timer.Elapsed);
                states.Change(GameState.Recovering);
                return;
            }

            AcceptPosition(position);
        }

        private void AcceptPosition(Vector2 position)
        {
            Tracker.Accept(position);
            PlayerCell = Vector2Int.FloorToInt(position);
            if (PlayerCell != builder.Layout.Goal)
                return;

            Result = new GameResult
            {
                difficulty = Difficulty,
                seed = builder.Seed,
                completionTime = Timer.Elapsed,
                violations = Scoring.Violations,
                hintsUsed = Scoring.HintsUsed,
                finalScore = Scoring.Score
            };
            Records.Save(Result);
            states.Change(GameState.Completed);
            Completed?.Invoke(Result);
        }

        private static Vector2 CellCenter(Vector2Int cell) => (Vector2)cell + Vector2.one * 0.5f;
    }
}
