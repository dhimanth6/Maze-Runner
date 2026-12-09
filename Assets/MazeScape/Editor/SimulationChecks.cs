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
            }
            var manager = placement.GetComponent<ARPlaneManager>();
            Debug.Log($"Scan diagnostic: {placement.Feedback}; session {ARSession.state}; planes {manager.trackables.count}; camera {placement.arCamera.transform.position}.");
            foreach (var plane in manager.trackables) Debug.Log($"Observed plane {plane.size} {plane.alignment} {plane.trackingState}");
            Require(false,"fitted floor after simulated scan");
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
