using UnityEngine;

namespace MazeScape.AR
{
    [RequireComponent(typeof(LineRenderer))]
    public class MazePlacementPreview : MonoBehaviour
    {
        readonly Vector3[] corners = new Vector3[4];
        LineRenderer line;
        Material outlineMaterial;
        public int QuarterTurns { get; private set; }
        void Awake()
        {
            line = GetComponent<LineRenderer>();
            outlineMaterial = new Material(Resources.Load<Shader>("Footprint"));
            line.sharedMaterial = outlineMaterial;
            line.useWorldSpace = false;
            line.loop = true;
            line.widthCurve = AnimationCurve.Constant(0, 1, 1);
            line.widthMultiplier = 0.035f;
            line.positionCount = 4;
            line.enabled = false;
        }
        void OnDestroy() => Destroy(outlineMaterial);
        public void RotatePreview() => QuarterTurns = (QuarterTurns + 1) % 4;
        public void ResetRotation() => QuarterTurns = 0;
        public void UpdatePreview(Pose pose, int size, float margin)
        {
            transform.SetPositionAndRotation(pose.position + Vector3.up * 0.015f, pose.rotation);
            MazeFootprintValidator.GetMazeFootprint(size, margin, corners);
            line.SetPositions(corners);
            ShowPreview();
        }
        public void SetPlacementValidity(bool valid) =>
            line.startColor = line.endColor = valid ? Color.green : Color.red;
        public void ShowPreview() => line.enabled = true;
        public void HidePreview() => line.enabled = false;
    }
}
