using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace MazeScape.AR
{
    [RequireComponent(typeof(TrackedPoseDriver))]
    public class CameraPoseInput : MonoBehaviour
    {
        void Awake()
        {
            var driver = GetComponent<TrackedPoseDriver>();
            driver.positionInput = Binding("Position", "Vector3", "centerEyePosition", "devicePosition");
            driver.rotationInput = Binding("Rotation", "Quaternion", "centerEyeRotation", "deviceRotation");
            driver.trackingStateInput = Binding("Tracking State", "Integer", "trackingState", "trackingState");
        }
        static InputActionProperty Binding(string name, string control, string hmd, string handheld)
        {
            var action = new InputAction(name, binding: "<XRHMD>/" + hmd, expectedControlType: control);
            action.AddBinding("<HandheldARInputDevice>/" + handheld);
            return new InputActionProperty(action);
        }
    }
}
