using UnityEngine;
using MazeScape.Maze;

namespace MazeScape.Gameplay
{
    public sealed class PlayerTracker
    {
        private const float JitterMetres = 0.015f;
        private const float JumpAllowanceMetres = 0.45f;
        private const float MaxSpeedMetresPerSecond = 4f;
        private const float MaxSampleGapSeconds = 0.35f;

        private bool hasSample;
        private float cellSize = MazeSettings.CellSize;

        public Vector3 WorldPosition { get; private set; }
        public Vector2 GridPosition { get; private set; }
        public Vector2 PreviousGridPosition { get; private set; }
        public Vector2 LastValidGridPosition { get; private set; }
        public Vector2Int CurrentCell => Vector2Int.FloorToInt(GridPosition);
        public float MovementDistance { get; private set; }
        public bool IsInsideMaze { get; private set; }
        public bool IsJump { get; private set; }

        public bool Sample(MazeBuilder builder, Vector3 worldPosition, float seconds)
        {
            Vector2 grid = builder.GridPosition(worldPosition);
            if (!float.IsFinite(grid.x) || !float.IsFinite(grid.y))
                return false;

            PreviousGridPosition = hasSample ? GridPosition : grid;
            WorldPosition = worldPosition;
            GridPosition = grid;
            IsInsideMaze = MazeMovementValidator.IsInside(builder.Layout, grid);
            cellSize = builder.Layout.CellSize;
            MovementDistance = Vector2.Distance(PreviousGridPosition, grid) * cellSize;
            float measuredInterval = Mathf.Min(seconds, MaxSampleGapSeconds);
            IsJump = MovementDistance > JumpAllowanceMetres + measuredInterval * MaxSpeedMetresPerSecond;
            hasSample = true;
            return true;
        }

        public bool IsJitter => MovementDistance < JitterMetres
            && CurrentCell == Vector2Int.FloorToInt(LastValidGridPosition)
            && Vector2.Distance(GridPosition, LastValidGridPosition) * cellSize < JitterMetres;

        public void Accept(Vector2 position) => LastValidGridPosition = position;

        public void Rebase(Vector2 position)
        {
            GridPosition = position;
            PreviousGridPosition = position;
            Accept(position);
            MovementDistance = 0f;
            IsInsideMaze = true;
            IsJump = false;
            hasSample = true;
        }

        public void ResetSample()
        {
            hasSample = false;
            MovementDistance = 0f;
            IsJump = false;
        }
    }
}
