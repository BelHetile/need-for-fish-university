using UnityEngine;

namespace NeedForFish
{
    [DefaultExecutionOrder(150)]
    public class HandsController : MonoBehaviour
    {
        public FishingController fishing;
        public BoatController boat;
        public HandRig left, right;
        public Transform head;

        Transform helm; Vector3 helmC, helmA, helmUp, helmRight; float rimR;

        readonly float[] gripAt = new float[2], regripT = new float[2]; readonly int[] regrips = new int[2]; int wheelFrame = -10;
        const float FollowDeg = 40f, MaxFollowDeg = 60f;
        Transform rod, reelHandle, reelBody; Vector3 crankLocal, axleLocal;

        const string Grip = "A_Hand{0}_Grip", Pinch = "A_Hand{0}_Pinch";

        void Start()
        {
            if (!head && Camera.main) head = Camera.main.transform;
            helm = boat ? boat.helm : null;
            if (helm)
            {
                var b = helm.GetComponent<MeshFilter>().sharedMesh.bounds; var e = b.extents;
                helmC = b.center;
                helmA = e.x < e.y && e.x < e.z ? Vector3.right : e.y < e.z ? Vector3.up : Vector3.forward;
                rimR = Mathf.Max(e.x, Mathf.Max(e.y, e.z)) - 0.013f;
                var c = helm.TransformPoint(helmC); var a = helm.TransformDirection(helmA);
                if (head && Vector3.Dot(a, head.position - c) < 0f) helmA = -helmA;
                var up = Vector3.ProjectOnPlane(boat.transform.up, helm.TransformDirection(helmA)).normalized;
                helmUp = helm.InverseTransformDirection(up);
                helmRight = helm.InverseTransformDirection(Vector3.ProjectOnPlane(boat.transform.right, helm.TransformDirection(helmA)).normalized);
            }
            rod = fishing ? fishing.rod : null;
            if (rod)
            {
                foreach (var t in rod.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Reel_Handle") reelHandle = t;
                    if (t.name == "Reel_Body") reelBody = t;
                }
                if (reelHandle && reelBody)
                {
                    var axle = reelHandle.rotation * FishingController.CrankAxis(rod, reelHandle);
                    if (Vector3.Dot(axle, reelHandle.position - reelBody.position) < 0f) axle = -axle;
                    axleLocal = Quaternion.Inverse(reelHandle.rotation) * axle;
                    crankLocal = Quaternion.Inverse(reelHandle.rotation) * -RodUp();
                }
            }
        }

        Vector3 RodUp()
        {
            var up = rod.up;
            if (reelBody && Vector3.Dot(reelBody.position - rod.position, up) > 0f) up = -up;
            return up;
        }

        Vector3 Elbow(bool isLeft)
        {
            var o = fishing.xrOrigin; float s = isLeft ? -1f : 1f;
            var shoulder = head.position - o.up * 0.24f + o.right * (0.19f * s) - o.forward * 0.04f;
            return shoulder - o.up * 0.26f + o.forward * 0.08f + o.right * (0.05f * s);
        }

        void LateUpdate()
        {
            if (!fishing || !head || !left || !right) return;
            var st = fishing.State;
            if (fishing.HeldFish && fishing.lipGrip) { OnLipGrip(fishing.lipGrip); return; }
            if (st == FishState.Sailing || st == FishState.Radio || st == FishState.Finished || !rod) Wheel();
            else
            {
                RodSeat();
                if (st == FishState.Aiming || st == FishState.Casting) RodButt(); else Knob();
            }
        }

        void Wheel(int from = 0)
        {
            if (!helm) return;
            var c = helm.TransformPoint(helmC); var a = helm.TransformDirection(helmA).normalized;
            var up0 = Vector3.ProjectOnPlane(boat.transform.up, a).normalized;
            var rt0 = Vector3.ProjectOnPlane(boat.transform.right, a).normalized;
            float turn = Vector3.SignedAngle(up0, helm.TransformDirection(helmUp), a);
            if (Time.frameCount - wheelFrame > 2) { gripAt[0] = gripAt[1] = turn; regripT[0] = regripT[1] = 1f; }
            wheelFrame = Time.frameCount;
            float r = rimR * helm.lossyScale.x;
            for (int i = from; i < 2; i++)
            {
                var h = i == 0 ? right : left; float s = i == 0 ? 1f : -1f;
                regripT[i] += Time.deltaTime;
                float with = Mathf.DeltaAngle(gripAt[i], turn);

                if (Mathf.Abs(with) > FollowDeg && regripT[1 - i] > h.blendTime && Mathf.Abs(with) >= Mathf.Abs(Mathf.DeltaAngle(gripAt[1 - i], turn)) - 0.01f)
                { gripAt[i] = turn; with = 0f; regripT[i] = 0f; regrips[i]++; }
                var q = Quaternion.AngleAxis(Mathf.Clamp(with, -MaxFollowDeg, MaxFollowDeg), a);
                var up = q * up0; var rt = q * rt0;
                float phi = 60f * Mathf.Deg2Rad * s;
                var radial = Mathf.Sin(phi) * rt + Mathf.Cos(phi) * up;
                var toward12 = (-Mathf.Cos(phi) * rt * s + Mathf.Sin(phi) * s * up).normalized;
                var back = Vector3.ProjectOnPlane(0.75f * a + 0.66f * radial, toward12).normalized;
                h.Hold(("wheel", regrips[i]), string.Format(Grip, s > 0 ? "R" : "L"), HandRig.Grip.Power, c + radial * r, toward12, back, Elbow(s < 0));
            }
        }

        void RodSeat()
        {
            var tip = rod.forward; var up = RodUp(); var rt = Vector3.Cross(up, tip).normalized;

            var back = (rt * Mathf.Cos(30f * Mathf.Deg2Rad) + up * Mathf.Sin(30f * Mathf.Deg2Rad)).normalized;
            right.Hold("seat", string.Format(Grip, "R"), HandRig.Grip.Power, rod.position - tip * 0.02f, tip, back, Elbow(false));
        }

        void RodButt()
        {
            var tip = rod.forward; var up = RodUp(); var rt = Vector3.Cross(up, tip).normalized;
            var back = (up * Mathf.Cos(20f * Mathf.Deg2Rad) - rt * Mathf.Sin(20f * Mathf.Deg2Rad)).normalized;
            left.Hold("butt", string.Format(Grip, "L"), HandRig.Grip.Power, rod.position - tip * 0.19f, tip, back, Elbow(true));
        }

        void Knob()
        {
            if (!reelHandle) { RodButt(); return; }
            var axle = reelHandle.rotation * axleLocal; var crank = reelHandle.rotation * crankLocal;
            var knob = reelHandle.position + axle * 0.033f + crank * 0.055f;
            var pinch = Vector3.ProjectOnPlane(rod.forward, axle).normalized;
            left.Hold("knob", string.Format(Pinch, "L"), HandRig.Grip.Pinch, knob, pinch, axle, Elbow(true));
        }

        void OnLipGrip(LipGrip grip)
        {
            var o = fishing.xrOrigin;
            var back = Quaternion.AngleAxis(-135f, grip.Across) * Vector3.ProjectOnPlane(o.forward, grip.Across).normalized;
            right.Hold("lipgrip", string.Format(Grip, "R"), HandRig.Grip.Power, grip.transform.position, -grip.Across, back, Elbow(false));
            Wheel(1);
        }
    }
}
