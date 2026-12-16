using UnityEngine;

namespace NeedForFish
{
    public class GullFlight : BirdBrain
    {
        public Vector3 centre; public float radius = 60f, height = 18f;
        float ang, flapUntil, nextFlap, dive = -1f;
        protected override void Start() { base.Start(); ang = Random.value * 360f; nextFlap = Time.time + Random.Range(2f, 6f); }
        void Update()
        {
            ang += Time.deltaTime * 8f * (radius > 0 ? 60f / radius : 1f);
            float h = height + 4f * Mathf.Sin(ang * 0.031f);
            if (dive < 0f && Random.value < Time.deltaTime / 40f) dive = 0f;
            if (dive >= 0f) { dive += Time.deltaTime / 4f; h = Mathf.Lerp(height, 0.6f, Mathf.Sin(Mathf.Clamp01(dive) * Mathf.PI)); if (dive > 1f) dive = -1f; }
            var target = centre + Quaternion.Euler(0, ang + 25f, 0) * Vector3.forward * radius; target.y = h;
            FlyTo(target, 9f, 40f);
            if (Time.time > nextFlap) { flapUntil = Time.time + Random.Range(0.8f, 2f); nextFlap = flapUntil + Random.Range(3f, 9f); }
            rig.wings = Time.time < flapUntil || (dive > 0.5f) ? BirdRig.Wings.Flap : BirdRig.Wings.Glide; rig.flapHz = 2.6f;
        }
    }
}
