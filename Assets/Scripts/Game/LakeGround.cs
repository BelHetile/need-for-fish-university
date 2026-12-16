using UnityEngine;

namespace NeedForFish
{
    public static class LakeGround
    {
        public const string Name = "Terrain_Lake", TreesName = "Terrain_Trees";
        static Terrain cached;

        public static Terrain Ground
        {
            get
            {
                if (cached && Application.isPlaying) return cached;
                cached = null;
                foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
                    if (t.name == Name) { cached = t; break; }
                if (!cached) foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
                    if (t.name != TreesName) { cached = t; break; }
                return cached;
            }
        }

        public static float Height(Vector3 p) { var t = Ground; return t ? t.SampleHeight(p) + t.transform.position.y : 0f; }

        public static bool IsWet(Vector3 p, float depth)
        {
            var w = AKI.Water.WaterSurface.FindAt(p); if (w == null) return false;
            var t = Ground; if (!t) return true;
            var td = t.terrainData; var o = t.transform.position;
            float u = (p.x - o.x) / td.size.x, v = (p.z - o.z) / td.size.z;
            if (u < 0f || v < 0f || u >= 1f || v >= 1f) return false;
            int hr = td.holesResolution;
            if (td.IsHole(Mathf.Min(hr - 1, (int)(u * hr)), Mathf.Min(hr - 1, (int)(v * hr)))) return false;
            return t.SampleHeight(p) + o.y < w.WaterLevel - depth;
        }
    }
}
