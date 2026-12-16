using UnityEngine;

namespace NeedForFish
{
    public class FishFlex : MonoBehaviour
    {
        public float degPerDegPerSec = 0.05f, maxDeg = 9f;
        static readonly string[] Chain = { "Spine_02", "Spine_03", "Spine_04", "Spine_05", "Spine_06", "Tail_01", "Tail_02" };
        Transform head; readonly Transform[] chain = new Transform[Chain.Length];
        Quaternion prevRot; float rate, bend;

        void Start()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Spine_01") head = t;
                int i = System.Array.IndexOf(Chain, t.name); if (i >= 0) chain[i] = t;
            }
            prevRot = transform.rotation;
        }

        void OnEnable() { prevRot = transform.rotation; rate = 0f; }

        void LateUpdate()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;

            (transform.rotation * Quaternion.Inverse(prevRot)).ToAngleAxis(out float ang, out Vector3 axis); prevRot = transform.rotation;
            if (ang > 180f) ang -= 360f;
            float turn = float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? 0f : ang * Vector3.Dot(axis, transform.up);
            rate = Mathf.Lerp(rate, turn / dt, 1f - Mathf.Exp(-6f * dt));
            bend = Mathf.Lerp(bend, Mathf.Clamp(rate * degPerDegPerSec, -maxDeg, maxDeg), 1f - Mathf.Exp(-5f * dt));
            var up = transform.up;
            if (head) head.rotation = Quaternion.AngleAxis(bend * 0.8f, up) * head.rotation;
            for (int i = 0; i < chain.Length; i++)
                if (chain[i]) chain[i].rotation = Quaternion.AngleAxis(-bend * (0.35f + 0.1f * i), up) * chain[i].rotation;
        }
    }
}
