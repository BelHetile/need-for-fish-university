using AKI.Water;
using UnityEngine;

namespace NeedForFish
{
    public class FloatBob : MonoBehaviour
    {
        public float draft = 0.0f, tilt = 0.6f, smoothing = 6f;
        WaterProbe probe; float yaw;

        void OnEnable()
        {
            probe = new WaterProbe { position = transform.position }; WaterProbe.Register(probe);
            yaw = transform.eulerAngles.y;
        }
        void OnDisable() { if (probe != null) WaterProbe.Unregister(probe); }

        void Update()
        {
            var p = transform.position; probe.position = p;
            float h = probe.HeightOr(0f) - draft;
            p.y = Mathf.Lerp(p.y, h, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
            var up = Vector3.Slerp(Vector3.up, probe.Normal, tilt);
            var rot = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(p, Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-smoothing * Time.deltaTime)));
        }
    }
}
