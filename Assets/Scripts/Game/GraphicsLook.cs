using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NeedForFish
{
    public class GraphicsLook : MonoBehaviour
    {
        static Volume volume;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            Apply(); SyncShaders();
#if UNITY_EDITOR
            Application.quitting -= AsyncOn; Application.quitting += AsyncOn;
#endif
        }

        static void OnLoaded(Scene s, LoadSceneMode m) { Apply(); SyncShaders(); }

        static void SyncShaders()
        {
#if UNITY_EDITOR
            if (!volume) return;
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
            volume.GetComponent<GraphicsLook>().Invoke(nameof(AsyncAgain), 3f);
#endif
        }
        void AsyncAgain() => AsyncOn();
        static void AsyncOn()
        {
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = true;
#endif
        }

        public static void Apply()
        {
            if (!volume) volume = MakeVolume();
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!cam.CompareTag("MainCamera")) continue;
                var cd = cam.GetUniversalAdditionalCameraData();
                if (!cd) continue;
                cd.renderPostProcessing = true;
                cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cd.antialiasingQuality = AntialiasingQuality.High;
            }
            Distance();
        }

        const float FarLodBias = 2f, FarBias = -0.5f;
        static float lodBias0 = -1f; static bool hookedQuit;
        static readonly System.Collections.Generic.Dictionary<Texture, float> bias0 = new System.Collections.Generic.Dictionary<Texture, float>();

        static void Distance()
        {
            if (lodBias0 < 0f) lodBias0 = QualitySettings.lodBias;
            QualitySettings.lodBias = Mathf.Max(lodBias0, FarLodBias);
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (!t || !t.name.EndsWith("_BaseColor")) continue;
                bool far = t.name.StartsWith("T_Impostor_") || t.name.StartsWith("T_TreeLine"), leaves = t.name.StartsWith("T_Leaves");
                if (!far && !leaves) continue;
                if (!bias0.ContainsKey(t)) bias0[t] = t.mipMapBias;

                t.mipMapBias = far ? bias0[t] + FarBias : Mathf.Min(bias0[t], 0f);
            }
            Water();
            if (!hookedQuit) { hookedQuit = true; Application.quitting += Restore; }
        }

        static void Water()
        {
            foreach (var w in FindObjectsByType<AKI.Water.WaterSurface>(FindObjectsSortMode.None))
            {
                int nd = Mathf.Max(w.clipDensity, 20); float nc = Mathf.Min(w.clipCell, 0.15f);
                if (w.clipDensity == nd && Mathf.Approximately(w.clipCell, nc)) continue;
                w.clipDensity = nd; w.clipCell = nc; w.Refresh();
            }
            var pgo = GameObject.Find("Sky_Reflections"); var probe = pgo ? pgo.GetComponent<ReflectionProbe>() : null;
            if (probe)
            {
                int res = Mathf.Max(probe.resolution, 256);
                if (probe.resolution != res)
                {
                    probe.resolution = res;
                    if (probe.refreshMode == UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting)
                    {
                        var ts = probe.timeSlicingMode; probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                        probe.RenderProbe(); probe.timeSlicingMode = ts;
                    }
                }
            }
        }

        static void Restore()
        {
            if (lodBias0 >= 0f) QualitySettings.lodBias = lodBias0;
            foreach (var kv in bias0) if (kv.Key) kv.Key.mipMapBias = kv.Value;
        }

        static Volume MakeVolume()
        {
            var go = new GameObject("NFF Look (post-processing)");
            DontDestroyOnLoad(go);
            go.AddComponent<GraphicsLook>();
            var v = go.AddComponent<Volume>(); v.isGlobal = true; v.priority = 10f;
            var p = ScriptableObject.CreateInstance<VolumeProfile>(); p.name = "NFF Look";
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.65f);
            bloom.clamp.Override(20f);
            bloom.tint.Override(new Color(1f, 0.95f, 0.85f));
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            var grade = p.Add<ColorAdjustments>(true);
            grade.postExposure.Override(0.1f);
            grade.contrast.Override(16f);
            grade.saturation.Override(18f);
            var wb = p.Add<WhiteBalance>(true);
            wb.temperature.Override(7f);
            var smh = p.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.95f, 1f, 1.06f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 1.01f, 0.95f, 0f));
            v.sharedProfile = p;
            return v;
        }
    }
}
