using System.Collections.Generic;
using UnityEngine;

namespace AKI.Water
{
    public class WaterCurrent : MonoBehaviour
    {
        const float G = 9.81f;

        [Header("Waves (push and pull)")]
        [Tooltip("Swing speed at the surface, m/s.")]
        [Min(0f)] public float surge = 0.15f;
        [Tooltip("Vertical share of the swing.")]
        [Range(0f, 1f)] public float surgeVertical = 0.4f;
        [Tooltip("Fallback wave direction and period.")]
        [Range(0f, 360f)] public float fallbackWaveDirection = 30f;
        [Min(1f)] public float fallbackWavePeriod = 8f;

        [Header("Steady drift")]
        [Tooltip("Drift direction without Wind, degrees.")]
        [Range(0f, 360f)] public float direction = 60f;
        [Tooltip("Drift speed right under the surface (m/s).")]
        [Min(0f)] public float speed = 0.9f;
        [Tooltip("Drift direction spread, degrees.")]
        [Range(0f, 90f)] public float directionVariation = 10f;
        [Tooltip("Drift patch size, m.")]
        [Min(1f)] public float variationScale = 30f;
        [Tooltip("Drift change rate, 1/s.")]
        [Min(0f)] public float variationSpeed = 0.04f;

        [Header("Depth and gusts")]
        [Tooltip("Drift fade depth, m.")]
        [Min(0.1f)] public float depthFalloff = 25f;
        [Range(0f, 1f)] public float deepShare = 0.85f;
        [Tooltip("Current variation.")]
        [Range(0f, 1f)] public float gusts = 0.2f;
        [Tooltip("Gust length, s.")]
        [Min(1f)] public float gustPeriod = 20f;

        [Header("Rigidbodies")]
        [Tooltip("Rigidbody drag by the water, 1/s.")]
        [Min(0f)] public float bodyDrag = 1.2f;

        static WaterCurrent active;
        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        float nextBodyScan;

        public static WaterCurrent Active => active;

        public static Vector3 At(Vector3 worldPoint) => active != null ? active.Sample(worldPoint) : Vector3.zero;

        void OnEnable()
        {
            active = this;
        }

        void OnDisable()
        {
            if (active == this) active = null;
        }

        public Vector3 Sample(Vector3 p)
        {
            if (!TryDepth(p, out float depth)) return Vector3.zero;
            float t = Time.time;
            float gust = 1f + gusts * (Mathf.PerlinNoise(t / gustPeriod, 7.3f) * 2f - 1f);
            return (Drift(p, depth, t) + Swell(p, depth, t)) * Mathf.Max(0f, gust);
        }

        Vector3 Drift(Vector3 p, float depth, float t)
        {
            if (speed <= 0f) return Vector3.zero;
            float tv = t * variationSpeed;
            float u = p.x / variationScale, v = p.z / variationScale;
            float swing = Mathf.PerlinNoise(u + tv, v - 0.7f * tv) * 2f - 1f;
            float surgeNoise = Mathf.PerlinNoise(v + 37.1f - 0.5f * tv, u + 11.3f + 0.3f * tv);
            float heading = Wind.Active != null ? Wind.Active.heading : direction;
            float angle = (heading + swing * directionVariation) * Mathf.Deg2Rad;
            float strength = speed * (0.6f + 0.8f * surgeNoise) * Mathf.Lerp(deepShare, 1f, Mathf.Exp(-depth / depthFalloff));
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * strength;
        }

        Vector3 Swell(Vector3 p, float depth, float t)
        {
            if (surge <= 0f) return Vector3.zero;
            OceanFFT ocean = OceanFFT.Active;
            float omega, scale;
            Vector2 dir;
            if (ocean != null)
            {
                omega = ocean.PeakOmega;
                dir = ocean.WaveDirection;
                scale = ocean.waveScale;
            }
            else
            {
                omega = 2f * Mathf.PI / fallbackWavePeriod;
                float a = fallbackWaveDirection * Mathf.Deg2Rad;
                dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                scale = 1f;
            }

            Vector3 v = Orbit(p, depth, t, dir, omega, 1f, 0f);
            Vector2 dir2 = Rotate(dir, 25f * Mathf.Deg2Rad);
            v += Orbit(p, depth, t, dir2, omega * 1.6f, 0.45f, 1.7f);
            return v * (surge * scale);
        }

        Vector3 Orbit(Vector3 p, float depth, float t, Vector2 dir, float omega, float amplitude, float phase0)
        {
            float k = omega * omega / G;
            float phase = k * (p.x * dir.x + p.z * dir.y) - omega * t + phase0;
            float decay = Mathf.Exp(-k * depth) * amplitude;
            float c = Mathf.Cos(phase), s = Mathf.Sin(phase);
            return new Vector3(dir.x * c, s * surgeVertical, dir.y * c) * decay;
        }

        static Vector2 Rotate(Vector2 v, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        public Vector3 MainDirection => Quaternion.Euler(0f, Wind.Active != null ? Wind.Active.heading : direction, 0f) * Vector3.forward;

        void FixedUpdate()
        {
            if (bodyDrag <= 0f) return;
            if (Time.time >= nextBodyScan)
            {
                bodies.Clear();
                bodies.AddRange(FindObjectsByType<Rigidbody>(FindObjectsSortMode.None));
                nextBodyScan = Time.time + 1f;
            }
            foreach (Rigidbody body in bodies)
            {
                if (body == null || body.isKinematic) continue;
                Vector3 flow = Sample(body.worldCenterOfMass);
                if (flow == Vector3.zero) continue;
                body.AddForce((flow - body.linearVelocity) * bodyDrag, ForceMode.Acceleration);
            }
        }

        static bool TryDepth(Vector3 p, out float depth)
        {
            var waters = WaterSurface.Instances;
            for (int i = 0; i < waters.Count; i++)
            {
                if (!waters[i].ContainsPoint(p)) continue;
                depth = waters[i].WaterLevel - p.y;
                return true;
            }
            depth = 0f;
            return false;
        }

        public static void Drift(ParticleSystem ps, Vector3 where, float amount = 1f)
        {
            if (ps == null) return;
            Vector3 flow = At(where) * amount;
            var velocity = ps.velocityOverLifetime;
            if (flow.sqrMagnitude < 1e-6f && !velocity.enabled) return;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = flow.x;
            velocity.y = flow.y;
            velocity.z = flow.z;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 1f);
            Vector3 o = transform.position + Vector3.down;
            Vector3 d = MainDirection * (2f + speed * 6f);
            Gizmos.DrawLine(o, o + d);
            Gizmos.DrawLine(o + d, o + d - Quaternion.Euler(0f, 25f, 0f) * d * 0.25f);
            Gizmos.DrawLine(o + d, o + d - Quaternion.Euler(0f, -25f, 0f) * d * 0.25f);
        }
    }
}
