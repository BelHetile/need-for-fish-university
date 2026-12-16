using System.Collections.Generic;
using UnityEngine;

namespace NeedForFish
{
    public class SkyController : MonoBehaviour
    {
        [System.Serializable]
        public class Preset
        {
            public string name;
            public Texture panorama;
            public float exposure = 1f, rotation;
            public float at = -1f;
            public float sunYaw, sunElevation;
            public Color sunColor = Color.white;
            public float sunIntensity = 1.4f;
            public Color fogColor = Color.gray;
            public float fogDensity = 0.00011f, ambient = 1f;
            public float cloudBright = 1.25f;
            public Color backdrop = Color.white;
            public float[] ambientSH;
        }

        public Light sun;
        public Material sky;

        public Material[] backdrops;
        public Preset[] presets;

        public float environmentEvery = 8f;

        public ReflectionProbe probe;
        public float sunDiscBright = 8f;

        List<Preset> path;
        float envAt = -1f, envTime = -100f, lastKey = -1f;

        void Start() { if (lastKey < 0f) Evaluate(0f, true); }

        List<Preset> Path()
        {
            if (path == null || path.Count == 0)
            {
                path = new List<Preset>();
                if (presets != null) foreach (var p in presets) if (p.at >= 0f) path.Add(p);
                path.Sort((a, b) => a.at.CompareTo(b.at));
            }
            return path;
        }

        public void Evaluate(float t, bool force = false)
        {
            var p = Path(); if (p.Count == 0) return;
            int i = 0; while (i < p.Count - 1 && p[i + 1].at <= t) i++;
            int j = Mathf.Min(i + 1, p.Count - 1);
            float w = j == i ? 0f : Mathf.Clamp01(Mathf.InverseLerp(p[i].at, p[j].at, t));
            Set(p[i], p[j], w, i + w, force);
        }

        void Set(Preset a, Preset b, float w, float key, bool force)
        {
            lastKey = key;
            if (sky)
            {
                sky.SetTexture("_TexA", a.panorama); sky.SetTexture("_TexB", b.panorama);
                sky.SetFloat("_ExposureA", a.exposure); sky.SetFloat("_ExposureB", b.exposure);
                sky.SetFloat("_RotationA", Mathf.Repeat(a.rotation, 360f)); sky.SetFloat("_RotationB", Mathf.Repeat(b.rotation, 360f));
                sky.SetFloat("_Blend", w); sky.SetFloat("_CloudBright", Mathf.Lerp(a.cloudBright, b.cloudBright, w));
                if (RenderSettings.skybox != sky) RenderSettings.skybox = sky;
            }

            float el = Mathf.Lerp(a.sunElevation, b.sunElevation, w), yaw = Mathf.LerpAngle(a.sunYaw, b.sunYaw, w);
            var toSun = Quaternion.Euler(-el, yaw, 0f) * Vector3.forward;
            var sunCol = Color.Lerp(a.sunColor, b.sunColor, w);
            if (sky) { sky.SetVector("_SunDir", toSun); sky.SetColor("_SunColor", sunCol * sunDiscBright); }
            if (sun)
            {
                var lightDir = Quaternion.Euler(-Mathf.Max(el, 1.5f), yaw, 0f) * Vector3.forward;
                sun.transform.rotation = Quaternion.LookRotation(-lightDir);
                sun.color = sunCol; sun.intensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, w);
                RenderSettings.sun = sun;
            }
            if (backdrops != null) { var bc = Color.Lerp(a.backdrop, b.backdrop, w); foreach (var m in backdrops) if (m) m.SetColor("_BaseColor", bc); }
            RenderSettings.fogColor = Color.Lerp(a.fogColor, b.fogColor, w); RenderSettings.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, w);
            float now = Application.isPlaying ? Time.unscaledTime : 0f;
            if (a.ambientSH != null && a.ambientSH.Length == 27 && b.ambientSH != null && b.ambientSH.Length == 27 && Application.isPlaying)
            {
                var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
                for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) sh[c, k] = Mathf.Lerp(a.ambientSH[c * 9 + k], b.ambientSH[c * 9 + k], w);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom; RenderSettings.ambientProbe = sh;
                if (probe && (force || (Mathf.Abs(key - envAt) > 0.01f && now - envTime >= environmentEvery))) { probe.RenderProbe(); envAt = key; envTime = now; }
                return;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox; RenderSettings.ambientIntensity = Mathf.Lerp(a.ambient, b.ambient, w);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            if (force || (Mathf.Abs(key - envAt) > 0.01f && now - envTime >= environmentEvery))
            {
                DynamicGI.UpdateEnvironment(); envAt = key; envTime = now;
            }
        }
    }
}
