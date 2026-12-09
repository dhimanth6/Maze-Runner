using System;
using MazeScape.AR;
using MazeScape.Maze;
using UnityEngine;

namespace MazeScape.Gameplay
{
    public sealed class GameInputController : MonoBehaviour
    {
        [SerializeField] private Transform trackedPlayer;
        [SerializeField] private MazeDifficulty difficulty = MazeDifficulty.Normal;
        [SerializeField] private int seed = 42;

        public GameSession Session { get; private set; }
        public event Action<Vector2Int> HintAvailable;

        // The scene bootstrap passes the AR camera, placement source and maze engine.
        public void Initialize(Transform player, IPlacementSource placement, IMazeGenerator generator,
            Func<MazeLayout, Vector2Int, Vector2Int?> nextHint = null)
        {
            if (player == null)
                throw new ArgumentNullException(nameof(player));

            Session?.Reset();
            trackedPlayer = player;
            Session = new GameSession(placement, new MazeBuilder(generator), nextHint);
        }

        private void Update()
        {
            if (trackedPlayer != null)
                Session?.UpdatePlayer(trackedPlayer.position, Time.unscaledDeltaTime);
        }

        public void StartGame() => Session?.TryPlace(difficulty, seed);
        public void PauseGame() => Session?.Pause();
        public void RestartGame() => Session?.Restart();
        public int GetHighScore() => Session?.Records.GetHighScore(difficulty) ?? 0;
        public void ClearHistory() => Session?.Records.ClearHistory();

        public void ResumeGame()
        {
            if (trackedPlayer != null)
                Session?.TryResume(trackedPlayer.position);
        }

        public void RequestHint()
        {
            if (Session != null && Session.TryRequestHint(out Vector2Int cell))
                HintAvailable?.Invoke(cell);
        }

        public void NewMaze()
        {
            seed = unchecked(seed + 1);
            Session?.Reset();
            StartGame();
        }

        public void ChangeDifficulty(MazeDifficulty value)
        {
            if (difficulty == value)
                return;

            difficulty = value;
            Session?.Reset();
            StartGame();
        }

        private void OnDestroy() => Session?.Reset();
    }
}
