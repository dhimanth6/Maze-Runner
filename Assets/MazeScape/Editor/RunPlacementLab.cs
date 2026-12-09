using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MazeScape.Editor
{
    public static class RunPlacementLab
    {
        const string ScenePath = "Assets/MazeScape/Scenes/PlacementLab.unity";
        const string Request = "Library/MazeScapePlayRequested";

        [InitializeOnLoadMethod]
        static void OnReload()
        {
            EditorApplication.playModeStateChanged += ReportScene;
            if (File.Exists(Request)) EditorApplication.update += StartWhenReady;
        }

        static void StartWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= StartWhenReady;
            File.Delete(Request);
            Run();
        }

        [MenuItem("MazeScape/Run Placement Lab")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
        }

        static void ReportScene(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SceneManager.GetActiveScene().path == ScenePath)
                Debug.Log("MazeScape PlacementLab entered Play mode.");
        }
    }
}
