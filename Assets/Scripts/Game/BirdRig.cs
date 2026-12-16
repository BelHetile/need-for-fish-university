using UnityEngine;

namespace NeedForFish
{
    public class BirdRig : MonoBehaviour
    {
        public enum Wings { Folded, Flap, Glide }
        public Wings wings = Wings.Glide;
        public float flapHz = 3f, flapDeg = 38f, neckDeg, legsDeg, bodyPitch;
        float phase, fold, flapBlend;
        Transform root, neck, head, w1L, w2L, w1R, w2R, legs, foldL, foldR;
        Quaternion r1L, r2L, r1R, r2R, rNeck, rLegs, rRoot; Vector3 sideRoot;
        Vector3 fwdP, upP, fwd1L, fwd1R, up1L, up1R;
        float sL = 1f, sR = 1f, sweepL = 1f, sweepR = 1f;

        void Awake()
        {
            Transform F(string n) { foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
            root = F("Root"); neck = F("Neck"); head = F("Head"); w1L = F("Wing1_L"); w2L = F("Wing2_L"); w1R = F("Wing1_R"); w2R = F("Wing2_R"); legs = F("Legs");
            foldL = F("WingFold_L"); foldR = F("WingFold_R");
            r1L = w1L.localRotation; r2L = w2L.localRotation; r1R = w1R.localRotation; r2R = w2R.localRotation;
            rNeck = neck.localRotation; rLegs = legs ? legs.localRotation : Quaternion.identity; rRoot = root.localRotation;
            var fwd = (neck.position - root.position).normalized;
            var side = (w2R.position - w2L.position).normalized;
            var up = Vector3.Cross(fwd, side).normalized;
            if (Vector3.Dot(up, head.position - root.position) < 0f) up = -up;
            fwdP = root.InverseTransformDirection(fwd); upP = root.InverseTransformDirection(up);
            sideRoot = root.parent ? root.parent.InverseTransformDirection(Vector3.Cross(up, fwd)) : Vector3.Cross(up, fwd);
            fwd1L = w1L.InverseTransformDirection(fwd); fwd1R = w1R.InverseTransformDirection(fwd);
            up1L = w1L.InverseTransformDirection(up); up1R = w1R.InverseTransformDirection(up);

            Vector3 dl = (w2L.position - w1L.position), dr = (w2R.position - w1R.position);
            sL = Vector3.Dot(Quaternion.AngleAxis(10f, fwd) * dl, up) > Vector3.Dot(dl, up) ? 1f : -1f;
            sR = Vector3.Dot(Quaternion.AngleAxis(10f, fwd) * dr, up) > Vector3.Dot(dr, up) ? 1f : -1f;

            sweepL = Vector3.Dot(Quaternion.AngleAxis(30f, up) * dl, fwd) < Vector3.Dot(dl, fwd) ? 1f : -1f;
            sweepR = Vector3.Dot(Quaternion.AngleAxis(30f, up) * dr, fwd) < Vector3.Dot(dr, fwd) ? 1f : -1f;
            phase = Random.value * 6.28f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            fold = Mathf.MoveTowards(fold, wings == Wings.Folded ? 1f : 0f, dt * 2.5f);
            flapBlend = Mathf.MoveTowards(flapBlend, wings == Wings.Flap ? 1f : 0f, dt * 4f);
            phase += dt * flapHz * Mathf.PI * 2f;
            float lift = Mathf.Lerp(8f, Mathf.Sin(phase) * flapDeg + 6f, flapBlend);
            float hand = Mathf.Lerp(4f, Mathf.Sin(phase - 0.9f) * flapDeg * 0.6f, flapBlend);
            Pose(w1L, w2L, r1L, r2L, fwdP, upP, fwd1L, up1L, sL, lift, hand, sweepL);
            Pose(w1R, w2R, r1R, r2R, fwdP, upP, fwd1R, up1R, sR, lift, hand, sweepR);

            var fs = Vector3.one * Mathf.Lerp(0.02f, 1f, Mathf.SmoothStep(0f, 1f, (fold - 0.35f) / 0.65f));
            if (foldL) foldL.localScale = fs;
            if (foldR) foldR.localScale = fs;
            root.localRotation = Quaternion.AngleAxis(-bodyPitch, sideRoot) * rRoot;
            neck.localRotation = Quaternion.AngleAxis(neckDeg, Vector3.Cross(upP, fwdP)) * rNeck;
            if (legs) legs.localRotation = Quaternion.AngleAxis(legsDeg + bodyPitch, Vector3.Cross(upP, fwdP)) * rLegs;
        }

        void Pose(Transform a, Transform b, Quaternion ra, Quaternion rb, Vector3 fwdParent, Vector3 upParent, Vector3 fwdA, Vector3 upA, float s, float lift, float hand, float sweep)
        {
            a.localRotation = Quaternion.AngleAxis(lift * s * (1f - fold), fwdParent) * ra;
            a.localScale = Vector3.one * Mathf.Lerp(1f, 0.06f, fold);
            b.localRotation = Quaternion.AngleAxis(hand * s * (1f - fold), fwdA) * rb;
        }
    }
}
