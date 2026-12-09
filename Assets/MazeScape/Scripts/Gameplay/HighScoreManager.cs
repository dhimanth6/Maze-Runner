using System;
using System.Collections.Generic;
using MazeScape.Maze;
using UnityEngine;

namespace MazeScape.Gameplay
{
    [Serializable]
    public sealed class GameResult
    {
        public MazeDifficulty difficulty;
        public int seed;
        public float completionTime;
        public int violations;
        public int hintsUsed;
        public int finalScore;
    }

    public sealed class HighScoreManager
    {
        private readonly string historyKey;

        [Serializable]
        private sealed class History
        {
            public List<GameResult> results = new List<GameResult>();
        }

        public HighScoreManager(string historyKey = "MazeScape.Gameplay.Results")
        {
            this.historyKey = historyKey;
        }

        public void Save(GameResult result)
        {
            History history = Read();
            history.results.Add(result);
            PlayerPrefs.SetString(historyKey, JsonUtility.ToJson(history));
            PlayerPrefs.Save();
        }

        public IReadOnlyList<GameResult> GetHistory() => Read().results;

        public int GetHighScore(MazeDifficulty difficulty)
        {
            int score = 0;
            foreach (GameResult result in Read().results)
            {
                if (result.difficulty == difficulty)
                    score = Math.Max(score, result.finalScore);
            }
            return score;
        }

        public void ClearHistory()
        {
            PlayerPrefs.DeleteKey(historyKey);
            PlayerPrefs.Save();
        }

        private History Read()
        {
            string json = PlayerPrefs.GetString(historyKey, string.Empty);
            if (json.Length == 0)
                return new History();

            try
            {
                History history = JsonUtility.FromJson<History>(json);
                return history?.results != null ? history : new History();
            }
            catch (ArgumentException)
            {
                return new History();
            }
        }
    }
}
