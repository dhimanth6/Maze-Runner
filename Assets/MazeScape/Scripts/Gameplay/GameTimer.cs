using System;

namespace MazeScape.Gameplay
{
    public sealed class GameTimer
    {
        public float Elapsed { get; private set; }
        public event Action<float> Changed;

        public void Advance(GameState state, float seconds)
        {
            if ((state != GameState.Running && state != GameState.Recovering)
                || !float.IsFinite(seconds) || seconds <= 0f)
                return;

            Elapsed += seconds;
            Changed?.Invoke(Elapsed);
        }

        public void Reset()
        {
            Elapsed = 0f;
            Changed?.Invoke(Elapsed);
        }
    }
}
