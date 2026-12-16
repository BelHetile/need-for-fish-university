using UnityEngine;

namespace NeedForFish
{
    public class HeronWade : BirdBrain
    {
        public Vector3[] spots; int spot; float timer, strike; bool flying;
        Terrain terrain;
        protected override void Start() { base.Start(); minAboveWater = 0f; terrain = LakeGround.Ground; rig.flapHz = 2.0f; rig.flapDeg = 42f; spot = Random.Range(0, spots.Length); }
        void Update()
        {
            float dt = Time.deltaTime;
            var s = spots[spot];
            if (!flying)
            {
                rig.wings = BirdRig.Wings.Folded; rig.legsDeg = 0f; rig.bodyPitch = 28f;
                timer += dt; strike -= dt;
                if (strike < -Random.Range(6f, 14f)) strike = 0.6f;
                rig.neckDeg = strike > 0f ? 55f * Mathf.Sin(strike / 0.6f * Mathf.PI) : -8f * Mathf.Sin(timer * 0.4f);
                if (BoatDist < 35f) { var v = GetComponent<Voice>(); if (v) { v.Call(1.4f); v.Flap(); } flying = true; spot = (spot + 1 + Random.Range(0, spots.Length - 1)) % spots.Length; timer = 0f; }
                return;
            }
            var t = spots[spot]; float d = Vector3.Distance(Flat(transform.position), Flat(t));
            rig.neckDeg = -60f; rig.legsDeg = -80f; rig.bodyPitch = 0f;
            rig.wings = d < 15f ? BirdRig.Wings.Glide : BirdRig.Wings.Flap;
            FlyTo(t + Vector3.up * Mathf.Clamp(d * 0.25f, 0f, 22f), 9f, 40f);
            if (d < 1.2f)
            {
                flying = false; rig.legsDeg = 0f;
                transform.SetPositionAndRotation(new Vector3(t.x, t.y, t.z), Quaternion.Euler(0, Random.value * 360f, 0));
            }
        }
    }
}
