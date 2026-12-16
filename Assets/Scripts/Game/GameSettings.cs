using UnityEngine;

namespace NeedForFish
{
    public static class GameSettings
    {
        public static float Master { get => Get01("vol_master", 0.9f); set => SetF("vol_master", value); }
        public static float Music { get => Get01("vol_music", 0.8f); set => SetF("vol_music", value); }
        public static float Effects { get => Get01("vol_sfx", 0.9f); set => SetF("vol_sfx", value); }
        public static float Nature { get => Get01("vol_nature", 0.8f); set => SetF("vol_nature", value); }

        public const float Motion = 1f;


        public static float Minutes { get => Snap(Get("session_minutes", 12.5f)); set { PlayerPrefs.SetFloat("session_minutes", Snap(value)); Save(); MinutesStamp++; } }
        public static int MinutesStamp { get; private set; }
        static float Snap(float m) => Mathf.Clamp(Mathf.Round(m / 2.5f) * 2.5f, 10f, 15f);

        public static string MinutesLabel(float m) => (m % 1f == 0f ? $"{m:0}" : $"{m:0.0}").Replace('.', ',');

        public static string MinutesPhrase(float m) => MinutesLabel(m) + (m % 1f != 0f ? " минуты" : " минут");

        static readonly string[] NatureSounds = { "gull", "duck", "crow", "heron", "stork", "swallow", "wings", "water", "wind", "wake" };

        public static float VolumeFor(string clip)
        {
            if (string.IsNullOrEmpty(clip)) return Effects;
            foreach (var n in NatureSounds) if (clip.StartsWith(n)) return Nature;
            return Effects;
        }

        public static void ApplyMaster() => AudioListener.volume = Master;

        static float Get(string k, float d) { float v = PlayerPrefs.GetFloat(k, d); return float.IsNaN(v) || float.IsInfinity(v) ? d : v; }
        static float Get01(string k, float d) => Mathf.Clamp01(Get(k, d));
        static void SetF(string k, float v) { PlayerPrefs.SetFloat(k, Mathf.Clamp01(v)); Save(); if (k == "vol_master") ApplyMaster(); }
        static void Save() => PlayerPrefs.Save();
    }
}
