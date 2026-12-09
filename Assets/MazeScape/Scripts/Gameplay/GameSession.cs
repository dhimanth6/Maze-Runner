using UnityEngine;
using MazeScape.AR;
using MazeScape.Maze;

namespace MazeScape.Gameplay
{
    public enum GameState
    {
        Unplaced,
        Ready,
        Running,
        TrackingPaused,
        Completed
    }

    public sealed class GameSession
    {
        private readonly IPlacementSource placement;
        private readonly MazeBuilder builder;

        public GameSession(IPlacementSource placement, MazeBuilder builder)
        {
            this.placement = placement;
            this.builder = builder;
        }

        public GameState State { get; private set; }
        public Vector2Int PlayerCell { get; private set; }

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

            PlayerCell = builder.Layout.Start;
            State = GameState.Ready;
            return true;
        }

        public bool TryStart(Vector2Int currentCell)
        {
            if (State != GameState.Ready || !placement.IsTracking || currentCell != builder.Layout.Start)
                return false;

            State = GameState.Running;
            return true;
        }

        public void UpdateTracking()
        {
            if (State == GameState.Running && !placement.IsTracking)
                State = GameState.TrackingPaused;
        }

        public bool TryResume(Vector2Int currentCell)
        {
            if (State != GameState.TrackingPaused || !placement.IsTracking || currentCell != PlayerCell)
                return false;

            State = GameState.Running;
            return true;
        }

        // The desktop demo submits adjacent cells. Camera tracking needs segment validation.
        public bool TryMove(Vector2Int nextCell)
        {
            UpdateTracking();
            if (State != GameState.Running || !builder.Layout.CanMove(PlayerCell, nextCell))
                return false;

            PlayerCell = nextCell;
            if (PlayerCell == builder.Layout.Goal)
                State = GameState.Completed;

            return true;
        }

        public void Reset()
        {
            builder.Clear();
            placement.ResetPlacement();
            PlayerCell = default;
            State = GameState.Unplaced;
        }
    }
}
