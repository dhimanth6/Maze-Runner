using System;
using System.Collections;
using MazeScape.AR;
using Unity.EditorCoroutines.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Simulation;
using Object = UnityEngine.Object;

namespace MazeScape.Editor
{
    public static class SimulationChecks
    {
        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("MazeScape.VerifyRoom", false))
                {
                    SessionState.SetBool("MazeScape.VerifyRoom", false);
                    EditorCoroutineUtility.StartCoroutineOwnerless(VerifyRoom());
                }
                if (state == PlayModeStateChange.EnteredPlayMode &&
                    SessionState.GetBool("MazeScape.VerifyNextPlay", false))
                {
                    SessionState.SetBool("MazeScape.VerifyNextPlay", false);
                    EditorCoroutineUtility.StartCoroutineOwnerless(Verify());
                }
            };
        }

        [MenuItem("MazeScape/Run XR placement checks")]
        public static void Start()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool("MazeScape.VerifyNextPlay", true);
            RunPlacementLab.Run();
        }

        static void Require(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("MazeScape check failed: " + label);
            Debug.Log("MazeScape check passed: " + label);
        }

        static IEnumerator Scan(ARPlacementController placement, SimulationCameraPoseProvider camera)
        {
            var rest = new Vector3(-1f,1.65f,-3f);
            var aim = Quaternion.Euler(32,0,0);
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < 15; i++)
                {
                    float x = -1.5f + (i % 5) * 0.8f;
                    float z = -2.8f + (i / 5) * 1.5f;
                    camera.transform.SetPositionAndRotation(new Vector3(x,1.65f,z), Quaternion.Euler(55,0,0));
                    yield return new EditorWaitForSeconds(0.25f);
                }
                camera.transform.SetPositionAndRotation(rest,aim);
                yield return new EditorWaitForSeconds(0.7f);
                if (placement.Fits) yield break;
                placement.AimAt(null);
                yield return new EditorWaitForSeconds(0.7f);
                if (placement.Fits) yield break;
            }
            var manager = placement.GetComponent<ARPlaneManager>();
            Debug.Log($"Scan diagnostic: {placement.Feedback}; session {ARSession.state}; planes {manager.trackables.count}; camera {placement.arCamera.transform.position}.");
            foreach (var plane in manager.trackables) Debug.Log($"Observed plane {plane.size} {plane.alignment} {plane.trackingState}");
            Require(false,"fitted floor after simulated scan");
        }

        [MenuItem("MazeScape/Run room placement simulation")]
        public static void StartRoom()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetBool("MazeScape.VerifyRoom", true);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/MazeScape/Scenes/RoomMaze.unity");
            EditorApplication.EnterPlaymode();
        }

        static IEnumerator VerifyRoom()
        {
            var check = PlaceRoom();
            while (true)
            {
                bool more;
                try { more = check.MoveNext(); }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    if (Application.isBatchMode) EditorApplication.Exit(1);
                    yield break;
                }
                if (!more) break;
                yield return check.Current;
            }
            Debug.Log("Room placement simulation passed.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static IEnumerator PlaceRoom()
        {
            yield return new EditorWaitForSeconds(1.5f);
            var placement = Object.FindAnyObjectByType<ARPlacementController>();
            var camera = Object.FindAnyObjectByType<SimulationCameraPoseProvider>();
            Require(placement && camera, "room scene and simulation camera available");
            var scan = Scan(placement, camera);
            while (scan.MoveNext()) yield return scan.Current;
            var preview = placement.preview.transform;
            var position = preview.position;
            var heading = preview.rotation;
            camera.transform.rotation = Quaternion.Euler(-50f, 90f, 0f);
            yield return new EditorWaitForSeconds(0.8f);
            Require(placement.Fits && Vector3.Distance(preview.position, position) < 0.03f &&
                Quaternion.Angle(preview.rotation, heading) < 1f, "looking away preserves the fitted floor preview");
            Transform root = null;
            placement.OnMazePlaced += (maze, size, seed) => root = maze;
            var place = GameObject.Find("Place")?.GetComponent<UnityEngine.UI.Button>();
            Require(place && place.IsInteractable(), "Place button stays enabled while looking away");
            var easy = GameObject.Find("Easy")?.GetComponent<UnityEngine.UI.Button>();
            var medium = GameObject.Find("Medium")?.GetComponent<UnityEngine.UI.Button>();
            var hard = GameObject.Find("Hard")?.GetComponent<UnityEngine.UI.Button>();
            Require(easy && easy.IsInteractable() && medium && medium.IsInteractable() && hard && hard.IsInteractable(),
                "a single scan enables Easy, Medium, and Hard before placement");
            bool selectedHard = hard.IsInteractable();
            if (selectedHard)
            {
                hard.onClick.Invoke();
                yield return new EditorWaitForSeconds(0.2f);
                Require(hard.colors.normalColor != easy.colors.normalColor,
                    "selecting Hard highlights it in the difficulty controls");
            }
            var floors = placement.GetComponent<ARPlaneManager>();
            var anchors = placement.GetComponent<ARAnchorController>();
            anchors.SendMessage("DelayNextResult");
            place.onClick.Invoke();
            Require(placement.Busy, "placement starts before the anchor provider returns");
            yield return new EditorWaitForSeconds(0.4f);
            camera.transform.position += Vector3.up * 2f;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (placement.Busy && Time.realtimeSinceStartup < deadline) yield return null;
            Require(placement.Placed && root && root.parent.GetComponent<ARAnchor>() &&
                root.gameObject.activeInHierarchy && Quaternion.Angle(root.rotation, heading) < 1f,
                "visible room maze anchored with the preview heading: " + placement.Feedback);
            Transform handheld = placement.arCamera.transform.Find("Handheld maze");
            Require(handheld && handheld.localScale.x < 0.18f, "the 3D board is miniature and camera-relative");
            var walls = System.Array.FindAll(handheld.GetComponentsInChildren<BoxCollider>(),
                wall => wall.name.StartsWith("Wall_", StringComparison.Ordinal));
            Transform marker = handheld.Find("Handheld player");
            Require(marker, "the miniature shows a 3D player marker");
            Vector3 initialMarker = marker.localPosition;
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var wall in walls)
            {
                bounds.Encapsulate(wall.transform.localPosition + wall.transform.localScale * 0.5f);
                bounds.Encapsulate(wall.transform.localPosition - wall.transform.localScale * 0.5f);
            }
            Require(walls.Length > 0 && bounds.size.x <= 3.201f && bounds.size.z <= 3.201f &&
                bounds.size.y <= 0.123f, "compact maze fits within 3.2 metres with low walls");
            var start = root.Find("StartMarker");
            Require(start, "placed maze has an entrance marker");
            var anchor = root.parent;
            Vector3 localPosition = root.localPosition;
            Quaternion localRotation = root.localRotation;
            // Model a revised ground estimate, then walk to the entrance.
            foreach (var floor in floors.trackables)
                floor.transform.position += Vector3.up * 0.2f;
            camera.transform.position = start.position + Vector3.up * 1.5f;
            yield return new EditorWaitForSeconds(1.2f);
            Require(Vector3.Distance(initialMarker, marker.localPosition) > 0.05f,
                "walking updates the player marker inside the 3D maze");
            var map = GameObject.Find("Maze overview")?.GetComponent<UnityEngine.UI.Graphic>();
            Canvas.ForceUpdateCanvases();
            Require(map && map.canvasRenderer.GetMesh() && map.canvasRenderer.GetMesh().vertexCount > 0, "overhead map is rendered");
            Vector3[] beforeTurn = map.canvasRenderer.GetMesh().vertices;
            camera.transform.rotation *= Quaternion.Euler(0f, 90f, 0f);
            yield return new EditorWaitForSeconds(0.4f);
            Canvas.ForceUpdateCanvases();
            Vector3[] afterTurn = map.canvasRenderer.GetMesh().vertices;
            Require(beforeTurn.Length == afterTurn.Length && beforeTurn.Length > 3,
                "the map stays visible and retains the same geometry");
            bool mapStayedFixed = true;
            for (int i = 0; i < beforeTurn.Length - 3; i++)
                mapStayedFixed &= (beforeTurn[i] - afterTurn[i]).sqrMagnitude < 0.001f;
            Require(mapStayedFixed, "turning the phone leaves the map layout fixed");
            Require((beforeTurn[^1] - afterTurn[^1]).sqrMagnitude > 1f,
                "the player arrow turns independently of the map");
            Require(System.Array.TrueForAll(walls, wall => wall.transform.localScale.y <= 0.123f),
                "the maze keeps its low walls during play");
            Require(root.parent == anchor && Vector3.Distance(root.localPosition, localPosition) < 0.001f &&
                Quaternion.Angle(root.localRotation, localRotation) < 0.05f,
                "walking and floor refinements preserve the original anchor-relative pose");
            Require(GameObject.Find("Hint"), "stepping onto the start activates running controls");
        }
        static IEnumerator Verify()
        {
            yield return new EditorWaitForSeconds(1.5f);
            PlacementChecks.Run();
            var placement = Object.FindAnyObjectByType<ARPlacementController>();
            var camera = Object.FindAnyObjectByType<SimulationCameraPoseProvider>();
            Require(placement && camera, "scene and XR Simulation camera active");
            var anchors = placement.GetComponent<ARAnchorController>();
            var tracking = placement.GetComponent<ARTrackingManager>();
            var session = placement.GetComponent<ARSessionController>();
            Require(tracking.IsTracking, "session tracking active");

            camera.transform.SetPositionAndRotation(new Vector3(-4,1.4f,0),Quaternion.Euler(0,-90,0));
            yield return new EditorWaitForSeconds(0.5f);
            Require(!placement.Fits, "wall aim rejected");
            yield return Scan(placement,camera);
            Require(placement.Fits, "floor, raycast and clearance rectangle valid");
            var initialRotation = placement.preview.transform.rotation;
            placement.preview.RotatePreview();
            yield return new EditorWaitForSeconds(0.2f);
            Require(Mathf.Abs(Quaternion.Angle(initialRotation, placement.preview.transform.rotation) - 90f) < 1f,
                    "preview rotates around the first cell");
            placement.preview.ResetRotation();
            float normalClearance = placement.clearance;
            placement.clearance = 10f;
            placement.SelectSize(5);
            yield return new EditorWaitForSeconds(0.2f);
            Require(!placement.Fits, "oversized clearance rectangle rejected");
            placement.clearance = normalClearance;
            placement.SelectSize(3);
            yield return new EditorWaitForSeconds(0.2f);
            placement.ConfirmPlacement(false);
            Require(!placement.Placed && !placement.Busy, "unchecked physical clearance blocks placement");
            anchors.SendMessage("FailNextRequest");
            placement.ConfirmPlacement(true);
            yield return new EditorWaitForSeconds(0.3f);
            Require(!placement.Placed && !anchors.Anchor && !placement.Busy, "anchor failure allows retry");
            anchors.SendMessage("DelayNextResult");
            placement.ConfirmPlacement(true);
            Require(placement.Busy, "anchor request pending");
            session.ResetExperience();
            yield return new EditorWaitForSeconds(4.5f);
            Require(!placement.Placed && !anchors.Pending && !anchors.Anchor, "reset discards delayed anchor");
            yield return Scan(placement,camera);
            int builds = 0;
            Transform root = null;
            placement.OnMazePlaced += (placedRoot, size, seed) => { builds++; root = placedRoot; };
            placement.ConfirmPlacement(true);
            placement.ConfirmPlacement(true);
            yield return new EditorWaitForSeconds(0.8f);
            Require(builds == 1 && placement.Placed && anchors.Anchor && root.parent == anchors.Anchor.transform,
                    "repeated placement creates one anchored root");
            var position = root.position;
            camera.transform.position += Vector3.right * 0.5f;
            yield return new EditorWaitForSeconds(0.4f);
            Require(Vector3.Distance(position, root.position) < 0.02f, "anchor stays on floor as camera moves");
            tracking.SendMessage("ToggleLoss");
            yield return new EditorWaitForSeconds(0.2f);
            Require(!tracking.IsTracking, "tracking interruption reported");
            tracking.SendMessage("ToggleLoss");
            yield return new EditorWaitForSeconds(0.4f);
            Require(tracking.IsTracking, "tracking restoration reported");
            session.ResetExperience();
            yield return new EditorWaitForSeconds(0.5f);
            Require(!root && !anchors.Anchor && !placement.Placed, "reset removes marker and anchor");
            yield return Scan(placement,camera);
            placement.ConfirmPlacement(true);
            yield return new EditorWaitForSeconds(0.6f);
            Require(builds == 2 && placement.Placed && anchors.Anchor, "second placement completes after reset");
            Debug.Log("MazeScape XR placement checks completed.");
        }
    }
}
