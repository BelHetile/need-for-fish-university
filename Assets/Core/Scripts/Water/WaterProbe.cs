using UnityEngine;

namespace AKI.Water
{
    public sealed class WaterProbe
    {
        public Vector3 position;

        public float Height { get; internal set; }

        public Vector3 Normal { get; internal set; } = Vector3.up;

        public bool HasData { get; internal set; }

        public float HeightRate { get; internal set; }

        public float SampleTime { get; internal set; }

        public float PredictedHeight => Height + HeightRate * Mathf.Clamp(Time.time - SampleTime, -MaxPrediction, MaxPrediction);

        const float MaxPrediction = 0.15f;

        public WaterSurface Water { get; internal set; }

        public static void Register(WaterProbe probe) => WaterSurface.RegisterProbe(probe);

        public static void Unregister(WaterProbe probe) => WaterSurface.UnregisterProbe(probe);

        public float HeightOr(float fallback)
        {
            if (HasData) return PredictedHeight;
            return Water != null ? Water.WaterLevel : fallback;
        }
    }
}
