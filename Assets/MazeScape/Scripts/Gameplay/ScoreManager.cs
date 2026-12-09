using System;
using UnityEngine;

namespace MazeScape.Gameplay
{
    public sealed class ScoreManager
    {
        public const int StartingScore = 1000;
        public int Score { get; private set; } = StartingScore;
        public int Violations { get; private set; }
        public int HintsUsed { get; private set; }
        public event Action<int> ScoreChanged;
        public event Action<int> ViolationsChanged;

        public void RegisterViolation(float elapsed)
        {
            Violations++;
            Refresh(elapsed);
            ViolationsChanged?.Invoke(Violations);
        }

        public void RegisterHint(float elapsed)
        {
            HintsUsed++;
            Refresh(elapsed);
        }

        public void Refresh(float elapsed)
        {
            int timePenalty = Mathf.FloorToInt(Mathf.Min(elapsed, StartingScore / 2f)) * 2;
            int next = (int)Math.Max(0L, StartingScore - timePenalty - 100L * Violations - 50L * HintsUsed);
            if (next == Score)
                return;

            Score = next;
            ScoreChanged?.Invoke(Score);
        }

        public void Reset()
        {
            Violations = 0;
            HintsUsed = 0;
            Refresh(0f);
            ViolationsChanged?.Invoke(0);
        }
    }
}
