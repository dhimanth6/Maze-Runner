using UnityEngine;

namespace MazeScape.AR
{
    public interface IPlacementSource
    {
        bool IsTracking { get; }

        // Reports a confirmed pose. The optional parent is an anchor owned by this source.
        bool TryGetPlacement(int gridSize, float cellSize, out Pose pose, out Transform anchor);

        void ResetPlacement();
    }
}
