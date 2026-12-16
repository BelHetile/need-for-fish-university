using UnityEngine;

namespace NeedForFish
{
    public class SwallowFlight : BirdBrain
    {
        public Vector3 home; float t, seed;
        protected override void Start() { base.Start(); seed = Random.value * 100f; rig.flapHz = 9f; rig.flapDeg = 30f; }
        void Update()
        {
            t += Time.deltaTime;
            var c = boat && BoatDist < 150f ? boat.position : home;
            var loop = new Vector3(Mathf.Sin(t * 0.7f + seed) * 18f + Mathf.Sin(t * 1.9f + seed * 2) * 6f, 0f, Mathf.Cos(t * 0.53f + seed) * 18f);
            if (loop.magnitude < 10f) loop = (loop.sqrMagnitude > 1e-4f ? loop.normalized : Vector3.forward) * 10f;
            var target = c + loop;
            target.y = Water(target) + 0.6f + 1.2f * (0.5f + 0.5f * Mathf.Sin(t * 1.3f + seed));
            FlyTo(target, 13f, 220f);
            rig.wings = Mathf.Sin(t * 3f + seed) > -0.2f ? BirdRig.Wings.Flap : BirdRig.Wings.Glide;
        }
    }
}
