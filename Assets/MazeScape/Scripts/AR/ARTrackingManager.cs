using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MazeScape.AR
{
    public enum TrackingStatus { Initializing, Tracking, Limited, Lost }

    [DefaultExecutionOrder(-50)]
    public class ARTrackingManager : MonoBehaviour
    {
        ARAnchorController anchors;
        bool previouslyTracked;
        public bool IsTracking => Status == TrackingStatus.Tracking;
        public TrackingStatus Status { get; private set; }
        public event Action<bool> OnTrackingChanged;
        void Awake() => anchors = GetComponent<ARAnchorController>();
        void Update() => Refresh();
        #if UNITY_EDITOR
        bool simulateLoss;
        [ContextMenu("Test - toggle tracking interruption")]
        void ToggleLoss() => simulateLoss = !simulateLoss;
#endif
        public void Refresh()
        {
            #if UNITY_EDITOR
            if (simulateLoss) { SetStatus(TrackingStatus.Lost); return; }
#endif
            var next = TrackingStatus.Initializing;
            if (ARSession.state == ARSessionState.SessionTracking)
            {
                previouslyTracked = true;
                var state = anchors.Anchor ? anchors.Anchor.trackingState :
                    anchors.ExpectsAnchor ? TrackingState.None : TrackingState.Tracking;
                next = state == TrackingState.Tracking ? TrackingStatus.Tracking :
                       state == TrackingState.Limited ? TrackingStatus.Limited : TrackingStatus.Lost;
            }
            else if (ARSession.state == ARSessionState.Unsupported || previouslyTracked)
                next = ARSession.state == ARSessionState.SessionInitializing ? TrackingStatus.Limited : TrackingStatus.Lost;
            SetStatus(next);
        }
        void SetStatus(TrackingStatus next)
        {
            bool before = IsTracking;
            Status = next;
            if (before != IsTracking) OnTrackingChanged?.Invoke(IsTracking);
        }
        public void ResetStatus()
        {
            previouslyTracked = false;
            SetStatus(TrackingStatus.Initializing);
        }
        void OnDisable() => SetStatus(TrackingStatus.Lost);
    }
}
