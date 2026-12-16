using System.Collections.Generic;
using UnityEngine;

namespace NeedForFish
{
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, int> variants = new Dictionary<string, int>();

        public static AudioClip Get(string name)
        {
            if (!cache.TryGetValue(name, out var c)) { c = Resources.Load<AudioClip>("Sfx/" + name); cache[name] = c; }
            return c;
        }

        public static AudioClip Pick(string prefix)
        {
            if (!variants.TryGetValue(prefix, out int n)) { n = 0; while (Get($"{prefix}_{n}")) n++; variants[prefix] = n; }
            return n > 0 ? Get($"{prefix}_{Random.Range(0, n)}") : Get(prefix);
        }

        public static AudioSource At(string name, Vector3 pos, float volume = 1f, float maxDistance = 60f, float pitch = 1f, float spread = 0.06f)
        {
            var clip = name.EndsWith("*") ? Pick(name.TrimEnd('*')) : Get(name);
            if (!clip) return null;
            var go = new GameObject("Sfx_" + clip.name); go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            Setup(s, 1f, 1f, maxDistance);
            s.clip = clip; s.volume = volume * GameSettings.VolumeFor(clip.name); s.pitch = pitch * (1f + Random.Range(-spread, spread));
            s.Play(); Object.Destroy(go, clip.length / Mathf.Max(0.1f, s.pitch) + 0.1f);
            return s;
        }

        public static void Ui(string name, float volume = 0.6f)
        {
            var l = Object.FindFirstObjectByType<AudioListener>();
            var s = At(name, l ? l.transform.position : Vector3.zero, volume, 10f, 1f, 0.02f);
            if (s) s.spatialBlend = 0f;
        }

        public static AudioSource Loop(GameObject host, string name, float spatial = 1f, float minDistance = 1f, float maxDistance = 40f)
        {
            var s = host.AddComponent<AudioSource>();
            Setup(s, spatial, minDistance, maxDistance);
            s.clip = Get(name); s.loop = true; s.volume = 0f;
            if (s.clip) { s.time = Random.Range(0f, s.clip.length * 0.9f); s.Play(); }
            return s;
        }

        static void Setup(AudioSource s, float spatial, float minDistance, float maxDistance)
        {
            s.playOnAwake = false; s.spatialBlend = spatial; s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = minDistance; s.maxDistance = maxDistance;
        }
    }
}
