using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARKit;

namespace MazeScape.AR
{
    public class ARSessionController : MonoBehaviour
    {
        public ARSession session;
        ARPlacementController placement;
        ARTrackingManager tracking;
        ARAnchorController anchors;
        bool resetting;
        bool safe;
        bool recovering;
        Rect panel;
        internal bool Resetting => resetting;
        void Awake()
        {
            placement = GetComponent<ARPlacementController>();
            tracking = GetComponent<ARTrackingManager>();
            anchors = GetComponent<ARAnchorController>();
        }
        void OnEnable() => tracking.OnTrackingChanged += TrackingChanged;
        void OnDisable() => tracking.OnTrackingChanged -= TrackingChanged;
        void Start()
        {
            if (session.subsystem is ARKitSessionSubsystem arkit && arkit.requestedWorldAlignment != ARWorldAlignment.Gravity)
                arkit.requestedWorldAlignment = ARWorldAlignment.Gravity;
        }
        void TrackingChanged(bool active)
        {
            if (active) return;
            safe = false;
            if (placement.Placed) recovering = true;
            if (placement.Busy) placement.ClearPlacement();
        }
        public void ResetExperience()
        {
            if (resetting) return;
            resetting = true;
            placement.enabled = false;
            placement.ClearPlacement();
            StartCoroutine(FinishReset());
        }

        IEnumerator FinishReset()
        {
            // Drain the previous provider request and its trackable changes before restarting the session.
            while (anchors.Pending) yield return null;
            yield return null;
            recovering = safe = false;
            tracking.ResetStatus();
            session.Reset();
            placement.enabled = true;
            resetting = false;
        }
        void Update()
        {
            var touch = Touchscreen.current;
            if (touch == null || !touch.primaryTouch.press.wasPressedThisFrame) return;
            var p = touch.primaryTouch.position.ReadValue();
            bool covered = placement.Room != null ? placement.Room.Covers(p) : panel.Contains(new Vector2(p.x, Screen.height-p.y));
            if (!covered && !resetting)
            {
                safe = false;
                placement.AimAt(p);
            }
        }

        void OnGUI()
        {
            if (placement.Room != null)
                return;

            if (!placement.Placed && !placement.Busy)
            {
                var point = placement.AimPoint;
                var center = new Rect(point.x-7, Screen.height-point.y-12, 18, 24);
                GUI.Label(center, "+");
            }
            float scale = Mathf.Clamp(Screen.width / 520f, 1, 2.5f);
            var original = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float width = Mathf.Min(420, Screen.width / scale - 20);
            var area = new Rect(10, 10, width, 228);
            panel = new Rect(area.x*scale, area.y*scale, width*scale, area.height*scale);
            GUILayout.BeginArea(area, GUI.skin.box);
            GUILayout.Label($"MazeScape AR   |   Tracking: {tracking.Status}");
            GUILayout.Label(resetting ? "Resetting the AR session…" : placement.Feedback ?? "Scanning…");
            if (placement.Placed)
            {
                if (!tracking.IsTracking) GUILayout.Label("Tracking interrupted. Stop moving.");
                else if (recovering && GUILayout.Button("I have returned to a safe position")) recovering = false;
            }
            else
            {
                GUI.enabled = !resetting && !placement.Busy;
                int choice = GUILayout.Toolbar(placement.Size-3, new[]{"Easy · 3×3","Normal · 4×4","Hard · 5×5"});
                if (choice != placement.Size-3) { placement.SelectSize(choice+3); safe = false; }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Rotate 90°")) { placement.preview.RotatePreview(); safe = false; }
                if (GUILayout.Button("Aim at centre")) { placement.AimAt(null); safe = false; }
                GUILayout.EndHorizontal();
                safe = GUILayout.Toggle(safe, "I checked the outlined floor is clear and safe.");
                GUI.enabled = safe && placement.Fits && tracking.IsTracking && !placement.Busy;
                if (GUILayout.Button("Place here")) placement.ConfirmPlacement(safe);
            }
            GUI.enabled = true;
            if (GUILayout.Button("Reset & scan again")) ResetExperience();
            GUILayout.EndArea();
            GUI.matrix = original;
        }
    }
}
