using UnityEngine;

namespace NeedForFish
{
    public class DuckSwim : BirdBrain
    {
        public Vector3 area; public float areaRadius = 30f; public DuckSwim leader; public Vector3 slot;
        enum S { Swim, Dive, Flee, Land }
        S s = S.Swim; float timer; Vector3 goal, fleeTo, home;
        protected override void Start() { base.Start(); minAboveWater = 0f; goal = area; home = area; rig.flapHz = 5.5f; rig.flapDeg = 45f; }

        static bool Open(Vector3 p, float depth, float around)
        {
            if (!LakeGround.IsWet(p, depth)) return false;
            if (around <= 0f) return true;
            for (int a = 0; a < 8; a++) if (!LakeGround.IsWet(p + Quaternion.Euler(0, a * 45f, 0) * Vector3.forward * around, depth * 0.5f)) return false;
            return true;
        }
        void Update()
        {
            float dt = Time.deltaTime;
            var lead = leader ? leader : this;
            switch (s)
            {
                case S.Swim:
                    rig.wings = BirdRig.Wings.Folded;
                    if (lead == this && (Vector3.Distance(Flat(transform.position), Flat(goal)) < 2f || Random.value < dt / 25f))
                    {
                        var c = area + Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * Random.value * areaRadius;
                        if (Open(c, 0.3f, 0f)) goal = c;
                    }
                    var g = lead == this ? goal : lead.transform.position + lead.transform.rotation * slot;
                    var to = Flat(g - transform.position);
                    if (to.magnitude > 0.3f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), dt * 1.5f);
                    var step = transform.forward * Mathf.Min(0.6f, to.magnitude * 0.5f) * dt;

                    if (LakeGround.IsWet(transform.position + step + transform.forward * 0.4f, 0.12f)) transform.position += step;
                    else if (lead == this) goal = area;
                    var p = transform.position; p.y = Water(p) - 0.03f; transform.position = p;
                    if (Random.value < dt / 30f) { s = S.Dive; timer = 0f; }
                    if (BoatDist < 25f || (leader && leader.s == S.Flee)) Flee();
                    break;
                case S.Dive:
                    timer += dt; var q = transform.position; q.y = Water(q) - 0.03f - Mathf.Sin(Mathf.Clamp01(timer / 1.6f) * Mathf.PI) * 0.35f; transform.position = q;
                    if (timer > 1.6f) s = S.Swim;
                    break;
                case S.Flee:
                    timer += dt; rig.wings = BirdRig.Wings.Flap;
                    FlyTo(fleeTo + Vector3.up * (timer < 4f ? 20f : 6f), 12f, 60f);
                    if (Vector3.Distance(Flat(transform.position), Flat(fleeTo)) < 25f) s = S.Land;
                    break;
                case S.Land:
                    rig.wings = BirdRig.Wings.Glide;
                    float w = Water(fleeTo); FlyTo(new Vector3(fleeTo.x, w, fleeTo.z), 7f, 60f);
                    if (transform.position.y < w + 0.15f) { area = fleeTo; goal = fleeTo; s = S.Swim; transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0); }
                    break;
            }
        }
        void Flee()
        {
            if (s == S.Flee) return;
            s = S.Flee; timer = 0f;
            var v = GetComponent<Voice>(); if (v) { v.Flap(); if (Random.value < 0.6f) v.Call(1.3f); }
            var away = Flat(transform.position - (boat ? boat.position : transform.position)).normalized;
            if (leader && leader.s == S.Flee)
            {
                fleeTo = leader.fleeTo + leader.transform.rotation * slot * 2f;
                if (!Open(fleeTo, 0.3f, 0f)) fleeTo = leader.fleeTo;
            }
            else fleeTo = FleeTarget(away);
            fleeTo.y = 0f;
        }

        Vector3 FleeTarget(Vector3 away)
        {
            if (away.sqrMagnitude < 1e-4f) away = transform.forward;
            for (int k = 0; k < 60; k++)
            {
                float spread = k < 20 ? 40f : k < 40 ? 100f : 180f, far = k < 30 ? 1f : 0.45f;
                var c = transform.position + Quaternion.Euler(0, Random.Range(-spread, spread), 0) * away * Random.Range(150f, 260f) * far;
                if (Open(c, 1f, 8f)) return c;
            }
            return Open(home, 0.3f, 0f) ? home : area;
        }
    }
}
