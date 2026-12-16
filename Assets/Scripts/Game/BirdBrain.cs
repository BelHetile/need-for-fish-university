using AKI.Water;
using UnityEngine;

namespace NeedForFish
{
    public abstract class BirdBrain : MonoBehaviour
    {
        const float KeepAway = 6f, Personal = 3.5f;
        protected BirdRig rig; protected Transform boat;
        protected WaterProbe probe, floorProbe;
        protected Vector3 vel;
        protected float minAboveWater = 0.3f;

        protected virtual void Start()
        {
            rig = GetComponent<BirdRig>();
            var b = FindFirstObjectByType<BoatController>(); boat = b ? b.transform : null;
        }
        protected float Water(Vector3 p)
        {
            if (probe == null) { probe = new WaterProbe(); WaterProbe.Register(probe); }
            probe.position = p; return probe.HeightOr(0f);
        }
        protected virtual void OnDestroy() { if (probe != null) WaterProbe.Unregister(probe); if (floorProbe != null) WaterProbe.Unregister(floorProbe); }

        float Floor(Vector3 p)
        {
            if (floorProbe == null) { floorProbe = new WaterProbe(); WaterProbe.Register(floorProbe); }
            floorProbe.position = p; return Mathf.Max(floorProbe.HeightOr(0f), LakeGround.Height(p) + GroundClear);
        }
        const float GroundClear = 0.3f;
        protected float BoatDist => boat ? Vector3.Distance(Flat(boat.position), Flat(transform.position)) : 1e9f;
        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        protected void FlyTo(Vector3 target, float speed, float turnDeg)
        {
            var head = Camera.main ? Camera.main.transform.position : (Vector3?)null;
            if (head.HasValue)
            {
                var off = Flat(target - head.Value);
                if (off.magnitude < KeepAway)
                {
                    var away = off.sqrMagnitude > 1e-4f ? off.normalized : Flat(transform.position - head.Value).normalized;
                    if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
                    target = head.Value + away * KeepAway + Vector3.up * Mathf.Max(target.y - head.Value.y, 2f);
                }
            }
            var want = (target - transform.position).normalized;
            var fwd = Vector3.RotateTowards(transform.forward, want, turnDeg * Mathf.Deg2Rad * Time.deltaTime, 1f);
            float bank = Vector3.SignedAngle(Flat(transform.forward), Flat(fwd), Vector3.up) / Mathf.Max(Time.deltaTime, 1e-4f);
            var p = transform.position + fwd * speed * Time.deltaTime;
            if (head.HasValue)
            {
                var d = p - head.Value;
                if (d.magnitude < Personal) p = head.Value + (d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up) * Personal;
            }
            float floor = Floor(p) + minAboveWater;
            if (p.y < floor) { p.y = floor; if (fwd.y < 0f) { fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : transform.forward; } }
            transform.position = p;
            transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0, 0, Mathf.Clamp(-bank * 0.6f, -40f, 40f));
        }
    }
}
