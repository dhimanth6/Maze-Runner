using System;

namespace MazeScape.Gameplay
{
    public sealed class GameStateManager
    {
        public GameState State { get; private set; }
        public event Action<GameState> Changed;

        public void Change(GameState next)
        {
            if (State == next)
                return;

            bool allowed = next == GameState.Unplaced || next == GameState.Ready || (State switch
            {
                GameState.Unplaced => false,
                GameState.Ready => next == GameState.Running,
                GameState.Running => next == GameState.Recovering || next == GameState.Paused
                    || next == GameState.TrackingPaused || next == GameState.Completed,
                GameState.Recovering => next == GameState.Running || next == GameState.Paused
                    || next == GameState.TrackingPaused,
                GameState.Paused => next == GameState.Running || next == GameState.Recovering,
                GameState.TrackingPaused => next == GameState.Running || next == GameState.Recovering,
                _ => false
            });

            if (!allowed)
                throw new InvalidOperationException($"Cannot transition from {State} to {next}.");

            State = next;
            Changed?.Invoke(State);
        }
    }
}
