using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace NeedForFish
{
    public class SeatRecenter : MonoBehaviour
    {
        public Transform cameraOffset;
        public Transform head;
        readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();

        void Update()
        {
            var gi = GameInput.I;
            if (gi && gi.RecenterDown) Recenter("button");
        }

        void OnDisable()
        {
            foreach (var s in subsystems) s.trackingOriginUpdated -= OnOriginUpdated;
            subsystems.Clear();
        }

        IEnumerator Start()
        {
            if (!cameraOffset || !head) yield break;

            for (float t = 0; t < 6f && !(XRSettings.isDeviceActive && head.localPosition.sqrMagnitude > 1e-6f); t += Time.unscaledDeltaTime) yield return null;
            if (!XRSettings.isDeviceActive) yield break;
            yield return new WaitForSecondsRealtime(0.4f);
            Recenter("start");
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var s in subsystems) s.trackingOriginUpdated += OnOriginUpdated;
        }

        void OnOriginUpdated(XRInputSubsystem s) => StartCoroutine(Later());
        IEnumerator Later() { yield return null; yield return null; Recenter("runtime re-centre"); }

        public void Recenter(string why)
        {
            if (!cameraOffset || !head) return;

            float yaw = head.localEulerAngles.y;
            var turn = Quaternion.Euler(0f, -yaw, 0f);
            cameraOffset.localRotation = turn;
            cameraOffset.localPosition = -(turn * head.localPosition);
            Debug.Log($"NFF seat: re-centred ({why}) - head was at {head.localPosition:F2} m, {yaw:0} deg from forward");
        }
    }
}
