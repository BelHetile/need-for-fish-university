using UnityEngine;

namespace NeedForFish
{
    public class StorkNest : MonoBehaviour
    {
        public Transform sitter, flyer; public Vector3 nest; public float radius = 55f, height = 28f;
        BirdRig rs, rf; float swapAt, ang, clatter; bool landing;

        void Start()
        {
            rs = sitter.GetComponent<BirdRig>(); rf = flyer.GetComponent<BirdRig>();
            swapAt = Time.time + Random.Range(40f, 70f); ang = Random.value * 360f;
            rf.flapHz = 1.6f; rf.flapDeg = 32f; rs.flapHz = 1.6f;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            sitter.position = Vector3.Lerp(sitter.position, nest, dt * 3f);
            rs.wings = BirdRig.Wings.Folded; rs.bodyPitch = 10f; rs.legsDeg = 0f;
            clatter -= dt; if (clatter < -Random.Range(8f, 16f)) clatter = 2.2f;
            rs.neckDeg = clatter > 0f ? -70f * Mathf.Clamp01(Mathf.Sin(clatter / 2.2f * Mathf.PI) * 1.6f) : 0f;

            if (!landing)
            {
                ang += dt * 360f / (2f * Mathf.PI * radius / 9f);
                var target = nest + Quaternion.Euler(0, ang, 0) * Vector3.forward * radius; target.y = nest.y + height + 6f * Mathf.Sin(ang * 0.02f);
                Fly(flyer, target, 9f);
                rf.wings = Mathf.Repeat(ang, 120f) < 12f ? BirdRig.Wings.Flap : BirdRig.Wings.Glide; rf.legsDeg = -80f; rf.bodyPitch = 0f;
                if (Time.time > swapAt) landing = true;
            }
            else
            {
                Fly(flyer, nest + Vector3.up * 0.1f, 7f);
                rf.wings = BirdRig.Wings.Glide; rf.legsDeg = Vector3.Distance(flyer.position, nest) < 8f ? 0f : -80f;
                if (Vector3.Distance(flyer.position, nest) < 0.6f)
                {
                    landing = false; (sitter, flyer) = (flyer, sitter); (rs, rf) = (rf, rs);
                    swapAt = Time.time + Random.Range(50f, 90f);
                    ang = Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(flyer.forward, Vector3.up), Vector3.up) - 90f;
                    flyer.position += Vector3.up * 0.3f;
                }
            }
        }

        static void Fly(Transform t, Vector3 target, float speed)
        {
            var want = (target - t.position); if (want.sqrMagnitude < 1e-4f) return;
            var fwd = Vector3.RotateTowards(t.forward, want.normalized, 50f * Mathf.Deg2Rad * Time.deltaTime, 1f);
            float bank = Vector3.SignedAngle(Vector3.ProjectOnPlane(t.forward, Vector3.up), Vector3.ProjectOnPlane(fwd, Vector3.up), Vector3.up) / Mathf.Max(Time.deltaTime, 1e-4f);
            t.position += fwd * Mathf.Min(speed, want.magnitude / Mathf.Max(Time.deltaTime, 1e-4f)) * Time.deltaTime;
            t.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0, 0, Mathf.Clamp(-bank * 0.5f, -30f, 30f));
        }
    }
}
