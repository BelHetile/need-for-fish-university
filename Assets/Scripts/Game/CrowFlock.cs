using UnityEngine;

namespace NeedForFish
{
    public class CrowFlock : BirdBrain
    {
        public Vector3[] fields; public int field; public Vector3 offset;
        public static float departAt; static int flockField;
        bool sitting; float peck; Terrain terrain;
        protected override void Start() { base.Start(); terrain = LakeGround.Ground; rig.flapHz = 3.4f; if (departAt == 0f) departAt = Time.time + Random.Range(20f, 40f); }
        float Ground(Vector3 p) => terrain ? terrain.SampleHeight(p) + terrain.transform.position.y : 0f;
        void Update()
        {
            if (Time.time > departAt) { flockField = (flockField + 1 + Random.Range(0, fields.Length - 1)) % fields.Length; departAt = Time.time + Random.Range(30f, 60f); }
            var spot = fields[flockField] + offset; spot.y = Ground(spot);
            float d = Vector3.Distance(Flat(transform.position), Flat(spot));
            if (d > 1.5f)
            {
                if (sitting) { var v = GetComponent<Voice>(); if (v) { v.Flap(); if (Random.value < 0.5f) v.Call(); } }
                sitting = false;
                var target = spot + Vector3.up * Mathf.Clamp(d * 0.3f, 0f, 25f);
                FlyTo(target, 11f, 90f);
                rig.wings = d < 12f ? BirdRig.Wings.Glide : BirdRig.Wings.Flap; rig.legsDeg = 0f;
            }
            else
            {
                if (!sitting) { sitting = true; transform.rotation = Quaternion.Euler(0, Random.value * 360f, 0); }
                transform.position = Vector3.Lerp(transform.position, spot + Vector3.up * 0.0f, Time.deltaTime * 4f);
                rig.wings = BirdRig.Wings.Folded;
                peck += Time.deltaTime; rig.neckDeg = Mathf.Sin(peck * 2.1f + offset.x) > 0.7f ? 35f : 0f;
            }
        }
    }
}
