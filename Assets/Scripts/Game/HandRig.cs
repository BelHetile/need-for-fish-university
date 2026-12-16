using UnityEngine;

namespace NeedForFish
{
    [DefaultExecutionOrder(200)]
    public class HandRig : MonoBehaviour
    {
        public enum Grip { Power, Pinch }

        public bool left;
        public float blendTime = 0.45f, maxWristDeg = 70f;

        public float GripRadius { get; private set; } = 0.016f;

        const float IndexTip = 0.022f, ThumbTip = 0.028f;
        static readonly string[] Fingers = { "Index", "Middle", "Ring", "Little" };

        Animator anim;
        Transform forearm, hand;
        readonly Transform[][] fingers = new Transform[4][];
        readonly Transform[] thumb = new Transform[3];
        Vector3 forearmPos0, handPos0, indexTipDir, thumbTipDir;
        Quaternion forearmRot0, handRot0;

        bool hasTarget; object key; string pose; Grip grip;
        Vector3 tPos, tX, tUp, elbow;
        float blend = 1f; Vector3 fromPos; Quaternion fromRot;

        void Awake()
        {
            anim = GetComponentInChildren<Animator>();
            string s = left ? "_L" : "_R";
            Transform Find(string n)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true)) if (t != transform && t.name == n + s) return t;
                return null;
            }
            forearm = Find("Forearm"); hand = Find("Hand");
            for (int f = 0; f < 4; f++) fingers[f] = new[] { Find(Fingers[f] + "1"), Find(Fingers[f] + "2"), Find(Fingers[f] + "3") };
            for (int i = 0; i < 3; i++) thumb[i] = Find("Thumb" + (i + 1));
            forearmPos0 = forearm.localPosition; forearmRot0 = forearm.localRotation;
            handPos0 = hand.localPosition; handRot0 = hand.localRotation;

            indexTipDir = Quaternion.Inverse(fingers[0][2].rotation) * (fingers[0][2].position - fingers[0][1].position).normalized;
            thumbTipDir = Quaternion.Inverse(thumb[2].rotation) * (thumb[2].position - thumb[1].position).normalized;
        }

        public void Hold(object targetKey, string poseClip, Grip g, Vector3 pos, Vector3 x, Vector3 up, Vector3 elbowHint)
        {
            bool first = !hasTarget;
            if (first || !Equals(targetKey, key))
            {
                if (!first) { blend = 0f; fromPos = transform.position; fromRot = transform.rotation; }
                key = targetKey; hasTarget = true;
            }
            if (poseClip != pose) { pose = poseClip; anim.CrossFadeInFixedTime(poseClip, first ? 0f : 0.15f, 0); }
            grip = g; tPos = pos; tX = x; tUp = up; elbow = elbowHint;
        }

        void LateUpdate()
        {
            if (!hasTarget) return;

            forearm.localPosition = forearmPos0; forearm.localRotation = forearmRot0;
            hand.localPosition = handPos0; hand.localRotation = handRot0;

            Measure(out var o, out var sx, out var sup);
            var sockRot = Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(sx, sup);
            var sockOff = Quaternion.Inverse(transform.rotation) * (o - transform.position);
            var rot = Quaternion.LookRotation(tX, tUp) * Quaternion.Inverse(sockRot);
            var pos = tPos - rot * sockOff;
            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + Time.deltaTime / blendTime);
                float k = blend * blend * (3f - 2f * blend);
                pos = Vector3.Lerp(fromPos, pos, k); rot = Quaternion.Slerp(fromRot, rot, k);
            }
            transform.SetPositionAndRotation(pos, rot);

            Vector3 w = hand.position; Quaternion hr = hand.rotation;
            var swing = Quaternion.FromToRotation((w - forearm.position).normalized, (w - elbow).normalized);
            swing.ToAngleAxis(out float ang, out Vector3 ax);
            if (ang > 180f) ang -= 360f;
            if (ax.sqrMagnitude > 1e-6f)
            {
                swing = Quaternion.AngleAxis(Mathf.Clamp(ang, -maxWristDeg, maxWristDeg), ax);
                forearm.SetPositionAndRotation(w - swing * (w - forearm.position), swing * forearm.rotation);
                hand.SetPositionAndRotation(w, hr);
            }
        }

        public string Error
        {
            get
            {
                if (!hasTarget) return name + ": no target";
                Measure(out var o2, out var x2, out var up2);
                return $"{name} {key}/{pose}: off {(o2 - tPos).magnitude * 100f:0.0} cm, x {Vector3.Angle(x2, tX):0} deg, up {Vector3.Angle(up2, tUp):0} deg";
            }
        }

        void Measure(out Vector3 o, out Vector3 x, out Vector3 up)
        {
            if (grip == Grip.Power)
            {
                var c = new Vector3[4]; o = Vector3.zero; var mcp = Vector3.zero;
                for (int f = 0; f < 4; f++)
                {
                    c[f] = Circumcentre(fingers[f][0].position, fingers[f][1].position, fingers[f][2].position);
                    o += c[f] * 0.25f; mcp += fingers[f][0].position * 0.25f;
                }
                x = (c[0] - c[3]).normalized;
                up = Vector3.ProjectOnPlane(mcp - o, x).normalized;
                float r = 0f;
                for (int f = 0; f < 4; f++) r += Vector3.ProjectOnPlane(fingers[f][1].position - o, x).magnitude * 0.25f;
                GripRadius = Mathf.Max(0.005f, r - 0.009f);
            }
            else
            {
                var tipT = thumb[2].position + thumb[2].rotation * thumbTipDir * ThumbTip;
                var tipI = fingers[0][2].position + fingers[0][2].rotation * indexTipDir * IndexTip;
                o = 0.5f * (tipT + tipI); x = (tipI - tipT).normalized;
                var palm = 0.5f * (hand.position + fingers[1][0].position);
                up = Vector3.ProjectOnPlane(palm - o, x).normalized;
            }
        }

        static Vector3 Circumcentre(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, n = Vector3.Cross(ab, ac);
            float d = 2f * Vector3.Dot(n, n);
            if (d < 1e-12f) return (a + b + c) / 3f;
            return a + (Vector3.Cross(n, ab) * ac.sqrMagnitude + Vector3.Cross(ac, n) * ab.sqrMagnitude) / d;
        }
    }
}
