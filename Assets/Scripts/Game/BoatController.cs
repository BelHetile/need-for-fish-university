using AKI.Water;
using UnityEngine;

namespace NeedForFish
{
    public class BoatController : MonoBehaviour
    {
        [Header("Drive")]
        public float maxSpeed = 7f;
        public float reverseSpeed = 1.8f;
        public float acceleration = 1.6f;
        public float braking = 3.2f;
        public float coastDrag = 0.45f;
        public float turnRateFast = 30f;
        public float turnRateSlow = 9f;
        [Tooltip("Steering scale per fishing phase.")]
        public float throttleScale = 1f, steerScale = 1f;

        [Header("Hull")]
        public float draft = 0.02f;
        public Vector3 bowProbe = new Vector3(0f, 0f, 2.1f);
        public Vector3 portProbe = new Vector3(-0.75f, 0f, -1.7f);
        public Vector3 starboardProbe = new Vector3(0.75f, 0f, -1.7f);
        [Tooltip("Min depth under the bow, m.")]
        public float groundingDepth = -0.35f;

        [Header("Links")]
        public Terrain terrain;
        public Transform helm;
        public Transform throttleLever;

        public float Speed { get; private set; }
        public float YawRate { get; private set; }
        public float Acceleration { get; private set; }
        public float VisualPitch { get; private set; }
        public float VisualRoll { get; private set; }
        public float HeaveAcceleration { get; private set; }
        public float Heading => heading;
        public bool Grounded { get; private set; }

        public event System.Action<float, Obstacle> Bumped;
        readonly Collider[] hits = new Collider[16]; float bumpCooldown;

        WaterProbe bow, port, stb;
        float heading, y, yVel, prevYVel, pitch, pitchVel, roll, rollVel, prevSpeed;
        float helmShown, leverShown;
        Quaternion helmRot0, leverRot0; Vector3 helmPos0, helmCenter, helmAxis, leverAxis;

        void Start()
        {
            heading = transform.eulerAngles.y; y = transform.position.y;
            bow = new WaterProbe(); port = new WaterProbe(); stb = new WaterProbe();
            WaterProbe.Register(bow); WaterProbe.Register(port); WaterProbe.Register(stb);
            if (helm)
            {
                foreach (var n in new[] { "_Spokes", "_Cap" })
                {
                    var part = helm.parent ? helm.parent.Find(helm.name + n) : null;
                    if (part && part.parent != helm) part.SetParent(helm, true);
                }
                helmRot0 = helm.localRotation; helmPos0 = helm.localPosition;
                var b = helm.GetComponent<MeshFilter>().sharedMesh.bounds;
                var e = b.extents;
                helmAxis = e.x < e.y && e.x < e.z ? Vector3.right : e.y < e.z ? Vector3.up : Vector3.forward;
                helmCenter = Vector3.Scale(b.center, helm.localScale);
                if ((helmRot0 * helmAxis).z > 0f) helmAxis = -helmAxis;
            }
            if (throttleLever)
            {
                leverRot0 = throttleLever.localRotation;
                leverAxis = Quaternion.Inverse(leverRot0) * Vector3.right;
            }
        }

        public void Teleport(Vector3 position, float headingDeg)
        {
            heading = headingDeg; y = position.y; Speed = prevSpeed = 0f; YawRate = 0f;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, heading, 0));
        }

        void OnDestroy()
        {
            if (bow != null) { WaterProbe.Unregister(bow); WaterProbe.Unregister(port); WaterProbe.Unregister(stb); }
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var gi = GameInput.I;
            float thr = gi ? gi.Throttle * throttleScale : 0f, brk = gi ? gi.Brake * Mathf.Min(1f, throttleScale * 3f) : 0f, steer = gi ? gi.Steering * steerScale : 0f;

            float target = thr * maxSpeed - brk * reverseSpeed;
            float rate = target > Speed ? acceleration : (brk > 0.05f ? braking : coastDrag);
            Speed = Mathf.MoveTowards(Speed, target, rate * dt);
            Acceleration = Mathf.Lerp(Acceleration, (Speed - prevSpeed) / dt, 0.2f); prevSpeed = Speed;

            float turn = Mathf.Lerp(turnRateSlow, turnRateFast, Mathf.Clamp01(Mathf.Abs(Speed) / 3f)) * (Speed < -0.1f ? -1f : 1f);
            YawRate = Mathf.Lerp(YawRate, steer * turn, 4f * dt);
            heading += YawRate * dt;

            var fwd = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            var pos = transform.position;
            var next = pos + fwd * Speed * dt;
            Grounded = false;
            if (terrain)
            {
                var probe = next + fwd * (Speed >= 0 ? 2.6f : -2.4f);
                float ground = terrain.SampleHeight(probe) + terrain.transform.position.y;
                if (ground > groundingDepth && Mathf.Abs(Speed) > 0.01f)
                {
                    Grounded = true; next = pos; Speed = -Speed * 0.2f;
                }
            }

            bumpCooldown -= dt;
            if (Mathf.Abs(Speed) > 0.05f)
            {
                var hullFwd = Quaternion.Euler(0, heading, 0);
                foreach (float along in new[] { 1.9f, 0.6f, -0.8f, -2.0f })
                {
                    if (Speed > 0f && along < -0.5f || Speed < 0f && along > 0.5f) continue;
                    var c = next + hullFwd * new Vector3(0f, 0.15f, along);
                    var cNow = pos + hullFwd * new Vector3(0f, 0.15f, along);
                    int n = Physics.OverlapSphereNonAlloc(c, along > 1.5f ? 0.55f : 0.85f, hits, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        var ob = hits[i].GetComponentInParent<Obstacle>();
                        if (!ob || hits[i].transform.IsChildOf(transform)) continue;
                        if ((hits[i].ClosestPoint(c) - c).sqrMagnitude >= (hits[i].ClosestPoint(cNow) - cNow).sqrMagnitude - 1e-6f) continue;
                        float impact = Mathf.Abs(Speed);
                        next = pos; Speed = -Speed * 0.25f; YawRate *= 0.3f;
                        if (bumpCooldown <= 0f) { bumpCooldown = 0.6f; Bumped?.Invoke(impact, ob); }
                        break;
                    }
                    if (next == pos) break;
                }
            }

            var rot = Quaternion.Euler(0, heading, 0);
            bow.position = next + rot * bowProbe; port.position = next + rot * portProbe; stb.position = next + rot * starboardProbe;
            float hb = bow.HeightOr(0f), hp = port.HeightOr(0f), hs = stb.HeightOr(0f);
            float targetY = (hb + hp + hs) / 3f + draft;
            float wavePitch = -Mathf.Atan2(hb - (hp + hs) * 0.5f, bowProbe.z - portProbe.z) * Mathf.Rad2Deg;
            float waveRoll = Mathf.Atan2(hs - hp, starboardProbe.x - portProbe.x) * Mathf.Rad2Deg;
            float planing = -Mathf.Clamp(Speed, 0f, maxSpeed) * 0.45f - Mathf.Clamp(Acceleration, -3f, 3f) * 0.9f;
            float lean = -YawRate * Mathf.Abs(Speed) * 0.025f;
            prevYVel = yVel;
            y = Mathf.SmoothDamp(y, targetY, ref yVel, 0.35f);
            pitch = Mathf.SmoothDamp(pitch, wavePitch + planing, ref pitchVel, 0.3f);
            roll = Mathf.SmoothDamp(roll, waveRoll + lean, ref rollVel, 0.3f);
            HeaveAcceleration = (yVel - prevYVel) / dt;
            VisualPitch = pitch; VisualRoll = -roll;
            transform.SetPositionAndRotation(new Vector3(next.x, y, next.z), Quaternion.Euler(pitch, heading, roll));

            if (gi)
            {
                if (steerScale > 0f) helmShown = Mathf.MoveTowards(helmShown, gi.WheelAngle, 720f * dt);
                if (throttleScale > 0f) leverShown = Mathf.MoveTowards(leverShown, gi.Throttle - gi.Brake * 0.5f, 4f * dt);
            }
            if (helm && gi)
            {
                var q = Quaternion.AngleAxis(helmShown, helmAxis);
                helm.localRotation = helmRot0 * q;
                helm.localPosition = helmPos0 + helmRot0 * helmCenter - helmRot0 * (q * helmCenter);
            }
            if (throttleLever && gi)
                throttleLever.localRotation = leverRot0 * Quaternion.AngleAxis(leverShown * 35f, leverAxis);
        }
    }
}
