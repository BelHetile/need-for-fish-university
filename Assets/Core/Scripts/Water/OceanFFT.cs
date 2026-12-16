using UnityEngine;
using UnityEngine.Rendering;

namespace AKI.Water
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class OceanFFT : MonoBehaviour
    {
        const int Size = 256;

        [Tooltip("OceanFFT.compute")]
        public ComputeShader fftCompute;

        [Header("Wind")]
        [Tooltip("Wind speed, m/s.")]
        [Range(1f, 35f)] public float windSpeed = 24f;
        [Range(0f, 360f)] public float windDirection = 30f;
        [Tooltip("Fetch, km.")]
        [Range(1f, 1000f)] public float fetchKm = 300f;

        [Header("Shape")]
        [Tooltip("Overall wave height multiplier.")]
        [Range(0f, 3f)] public float waveScale = 1f;
        [Tooltip("Crest sharpness.")]
        [Range(0f, 1.6f)] public float choppiness = 1.3f;
        [Tooltip("0 = waves from all directions, 1 = all follow the wind.")]
        [Range(0f, 1f)] public float spreadBlend = 0.85f;
        [Range(0f, 1f)] public float swell = 0.2f;
        [Range(1f, 7f)] public float peakEnhancement = 3.3f;
        [Tooltip("Removes the very shortest waves (metres).")]
        [Range(0f, 0.2f)] public float shortWavesFade = 0.01f;

        [Header("Foam")]
        [Tooltip("How fast foam from breaking crests fades away.")]
        [Range(0.05f, 3f)] public float foamDecay = 0.8f;

        [Header("Cascades (patch size in metres)")]
        public float lengthScale0 = 250f;
        public float lengthScale1 = 17f;
        public float lengthScale2 = 5f;

        static readonly int[] DispIds = { Shader.PropertyToID("_OceanDisp0"), Shader.PropertyToID("_OceanDisp1"), Shader.PropertyToID("_OceanDisp2") };
        static readonly int[] DerivIds = { Shader.PropertyToID("_OceanDeriv0"), Shader.PropertyToID("_OceanDeriv1"), Shader.PropertyToID("_OceanDeriv2") };
        static readonly int LengthScalesId = Shader.PropertyToID("_OceanLengthScales");

        public static OceanFFT Active { get; private set; }

        public Vector4 LengthScales => new Vector4(lengthScale0, lengthScale1, lengthScale2, 0f);

        public float PeakOmega => 22f * Mathf.Pow(9.81f * 9.81f / (Mathf.Max(windSpeed, 0.5f) * fetchKm * 1000f), 1f / 3f);

        public void SetWindDirection(float degrees)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(degrees, windDirection)) < 0.25f) return;
            windDirection = Mathf.Repeat(degrees, 360f);
            spectrumDirty = true;
        }

        public Vector2 WaveDirection => new Vector2(Mathf.Cos(windDirection * Mathf.Deg2Rad), Mathf.Sin(windDirection * Mathf.Deg2Rad));
        public RenderTexture GetDisplacement(int cascade) => cascades != null ? cascades[cascade].displacement : null;
        public RenderTexture GetDerivatives(int cascade) => cascades != null ? cascades[cascade].derivatives : null;

        class Cascade
        {
            public float length;
            public RenderTexture displacement, derivatives;
            public Texture2D noise;
        }

        const int Count = 3;
        static readonly int[] DispWriteIds = { Shader.PropertyToID("_Displacement0"), Shader.PropertyToID("_Displacement1"), Shader.PropertyToID("_Displacement2") };
        static readonly int[] DerivWriteIds = { Shader.PropertyToID("_Derivatives0"), Shader.PropertyToID("_Derivatives1"), Shader.PropertyToID("_Derivatives2") };

        Cascade[] cascades;

        RenderTexture h0k, waveData, h0, spec;
        ComputeBuffer twiddles;
        bool spectrumDirty = true;
        bool resetFoam = true;
        int kInit, kPack, kRows, kColumns;

        public float SimulationTime => Application.isPlaying ? Time.time : (float)EditorTime();

        void OnEnable()
        {
            if (fftCompute == null || !SystemInfo.supportsComputeShaders) return;
            kInit = fftCompute.FindKernel("InitSpectrum");
            kPack = fftCompute.FindKernel("PackConjugate");
            kRows = fftCompute.FindKernel("SpectrumRows");
            kColumns = fftCompute.FindKernel("ColumnsAssemble");

            float[] lengths = { lengthScale0, lengthScale1, lengthScale2 };
            cascades = new Cascade[Count];
            for (int i = 0; i < Count; i++)
            {
                cascades[i] = new Cascade
                {
                    length = lengths[i],
                    displacement = NewRT(RenderTextureFormat.ARGBHalf, true),
                    derivatives = NewRT(RenderTextureFormat.ARGBHalf, true),
                    noise = GaussianNoise(1000 + i * 77)
                };
            }
            h0k = NewArray(RenderTextureFormat.RGFloat, Count);
            waveData = NewArray(RenderTextureFormat.ARGBFloat, Count);
            h0 = NewArray(RenderTextureFormat.ARGBFloat, Count);
            spec = NewArray(RenderTextureFormat.ARGBFloat, Count * 2);
            twiddles = TwiddleTable();
            spectrumDirty = true;
            resetFoam = true;
            Active = this;
        }

        void OnDisable()
        {
            if (cascades != null)
            {
                foreach (var c in cascades)
                {
                    if (c.displacement != null) c.displacement.Release();
                    if (c.derivatives != null) c.derivatives.Release();
                    if (c.noise != null) DestroyImmediate(c.noise);
                }
            }
            foreach (var rt in new[] { h0k, waveData, h0, spec })
                if (rt != null) rt.Release();
            twiddles?.Release();
            twiddles = null;
            cascades = null;
            if (Active == this) Active = null;
        }

        void OnValidate()
        {
            spectrumDirty = true;
            if (cascades != null)
            {
                cascades[0].length = lengthScale0;
                cascades[1].length = lengthScale1;
                cascades[2].length = lengthScale2;
            }
        }

        void Update()
        {
            Simulate(Application.isPlaying ? Time.deltaTime : 1f / 60f);
        }

        void Simulate(float dt)
        {
            if (cascades == null || fftCompute == null) return;
            if (spectrumDirty) InitSpectra();

            fftCompute.SetFloat("_Time", SimulationTime);
            fftCompute.SetFloat("_DeltaTime", dt);
            fftCompute.SetFloat("_Lambda", choppiness);
            fftCompute.SetFloat("_FoamDecay", foamDecay);
            fftCompute.SetFloat("_Reset", resetFoam ? 1f : 0f);
            resetFoam = false;

            fftCompute.SetTexture(kRows, "_WaveData", waveData);
            fftCompute.SetTexture(kRows, "_H0", h0);
            fftCompute.SetTexture(kRows, "_Spec", spec);
            fftCompute.SetBuffer(kRows, "_Twiddles", twiddles);
            fftCompute.Dispatch(kRows, Size, 1, Count);

            fftCompute.SetTexture(kColumns, "_Spec", spec);
            fftCompute.SetBuffer(kColumns, "_Twiddles", twiddles);
            for (int i = 0; i < Count; i++)
            {
                fftCompute.SetTexture(kColumns, DispWriteIds[i], cascades[i].displacement);
                fftCompute.SetTexture(kColumns, DerivWriteIds[i], cascades[i].derivatives);
            }
            fftCompute.Dispatch(kColumns, Size, 1, Count);

            for (int i = 0; i < Count; i++)
            {
                Cascade c = cascades[i];
                c.displacement.GenerateMips();
                c.derivatives.GenerateMips();
                Shader.SetGlobalTexture(DispIds[i], c.displacement);
                Shader.SetGlobalTexture(DerivIds[i], c.derivatives);
            }
            Shader.SetGlobalVector(LengthScalesId, LengthScales);
            Active = this;
        }

        void InitSpectra()
        {
            spectrumDirty = false;
            const float g = 9.81f;
            float fetch = fetchKm * 1000f;
            float u = Mathf.Max(windSpeed, 0.5f);
            float alpha = 0.076f * Mathf.Pow(u * u / (fetch * g), 0.22f);
            float peakOmega = PeakOmega;

            fftCompute.SetInt("_Size", Size);
            fftCompute.SetFloat("_WindSpeed", u);
            fftCompute.SetFloat("_WindAngle", windDirection * Mathf.Deg2Rad);
            fftCompute.SetFloat("_Alpha", alpha);
            fftCompute.SetFloat("_PeakOmega", peakOmega);
            fftCompute.SetFloat("_Gamma", peakEnhancement);
            fftCompute.SetFloat("_SpreadBlend", spreadBlend);
            fftCompute.SetFloat("_Swell", swell);
            fftCompute.SetFloat("_ShortWavesFade", shortWavesFade);
            fftCompute.SetFloat("_Scale", waveScale);

            float boundary1 = 2f * Mathf.PI / lengthScale1 * 6f;
            float boundary2 = 2f * Mathf.PI / lengthScale2 * 6f;
            float[] low = { 0.0001f, boundary1, boundary2 };
            float[] high = { boundary1, boundary2, 9999f };

            int groups = Size / 8;
            fftCompute.SetTexture(kInit, "_H0K", h0k);
            fftCompute.SetTexture(kInit, "_WaveData", waveData);
            fftCompute.SetTexture(kPack, "_H0K", h0k);
            fftCompute.SetTexture(kPack, "_H0", h0);
            for (int i = 0; i < cascades.Length; i++)
            {
                Cascade c = cascades[i];
                fftCompute.SetInt("_Cascade", i);
                fftCompute.SetFloat("_LengthScale", c.length);
                fftCompute.SetFloat("_CutoffLow", low[i]);
                fftCompute.SetFloat("_CutoffHigh", high[i]);
                fftCompute.SetTexture(kInit, "_Noise", c.noise);
                fftCompute.Dispatch(kInit, groups, groups, 1);
                fftCompute.Dispatch(kPack, groups, groups, 1);
            }
        }

        static RenderTexture NewRT(RenderTextureFormat format, bool mips)
        {
            var rt = new RenderTexture(Size, Size, 0, format, RenderTextureReadWrite.Linear)
            {
                enableRandomWrite = true,
                useMipMap = mips,
                autoGenerateMips = false,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = mips ? FilterMode.Trilinear : FilterMode.Point,
                anisoLevel = mips ? 4 : 0,
                hideFlags = HideFlags.HideAndDontSave
            };
            rt.Create();
            return rt;
        }

        static RenderTexture NewArray(RenderTextureFormat format, int slices)
        {
            var rt = new RenderTexture(Size, Size, 0, format, RenderTextureReadWrite.Linear)
            {
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = slices,
                enableRandomWrite = true,
                useMipMap = false,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };
            rt.Create();
            return rt;
        }

        static ComputeBuffer TwiddleTable()
        {
            var table = new Vector2[Size / 2];
            for (int j = 0; j < table.Length; j++)
            {
                double angle = 2.0 * System.Math.PI * j / Size;
                table[j] = new Vector2((float)System.Math.Cos(angle), (float)System.Math.Sin(angle));
            }
            var buffer = new ComputeBuffer(table.Length, 8);
            buffer.SetData(table);
            return buffer;
        }

        static Texture2D GaussianNoise(int seed)
        {
            var rnd = new System.Random(seed);
            var tex = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };
            var data = new Color[Size * Size];
            for (int i = 0; i < data.Length; i++)
                data[i] = new Color(Gauss(rnd), Gauss(rnd), Gauss(rnd), Gauss(rnd));
            tex.SetPixels(data);
            tex.Apply(false, false);
            return tex;
        }

        static float Gauss(System.Random rnd)
        {
            double u1 = 1.0 - rnd.NextDouble();
            double u2 = rnd.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }

        static double EditorTime()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorApplication.timeSinceStartup;
#else
            return Time.realtimeSinceStartup;
#endif
        }
    }
}
