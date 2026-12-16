using System.Collections.Generic;
using UnityEngine;

namespace AKI.Water
{
    public class WaterCurrentView : MonoBehaviour
    {
        const float MaxCameraSpeed = 15f;
        const float MaxScreenSize = 0.012f;

        [Tooltip("Speck material.")]
        public Material material;
        [Tooltip("Speck sprite (empty = built-in).")]
        public Texture2D texture;

        [Header("Where")]
        [Tooltip("Near distance, m.")]
        [Min(0.05f)] public float nearDistance = 0.45f;
        [Tooltip("Far distance, m.")]
        [Min(1f)] public float viewDistance = 10f;
        [Tooltip("Extra view width.")]
        [Range(0f, 0.6f)] public float margin = 0.2f;
        [Tooltip("Distance fade, 1/m.")]
        [Min(0f)] public float fadeDensity = 0.06f;

        [Header("Specks")]
        [Min(0)] public int count = 1100;
        [Tooltip("Size range, m.")]
        public Vector2 size = new Vector2(0.016f, 0.028f);
        [Tooltip("Small-to-big ratio.")]
        [Min(1f)] public float smallBias = 1.5f;
        [Tooltip("Speck colours.")]
        public Color colorA = new Color(0.8f, 0.95f, 1f, 0.75f);
        public Color colorB = new Color(0.62f, 0.72f, 0.62f, 0.55f);
        [Tooltip("Lifetime, s.")]
        public Vector2 lifetime = new Vector2(5f, 10f);
        [Tooltip("Fade-in time, s.")]
        [Min(0.05f)] public float fadeIn = 0.5f;
        [Tooltip("Brightness flicker.")]
        [Range(0f, 1f)] public float twinkle = 0.1f;

        [Header("Motion")]
        [Tooltip("Speed relative to the current.")]
        [Min(0f)] public float flowSpeed = 2f;
        [Tooltip("Random drift, m/s.")]
        [Min(0f)] public float wobble = 0.05f;
        [Tooltip("Motion stretch, s.")]
        [Min(0f)] public float stretch = 0.05f;

        Transform root;
        Material instance;
        Texture2D builtIn;
        ParticleSystem system;
        ParticleSystem.Particle[] buffer;
        Camera cam;
        Vector3 lastCamPos;
        Vector3 camVelocity;
        bool wasUnder;
        int lastCount = -1;

        void Start()
        {
            if (material == null)
            {
                Debug.LogWarning("WaterCurrentView: no material, the current won't be shown.", this);
                enabled = false;
                return;
            }
            root = new GameObject("Water Current View").transform;
            instance = new Material(material) { name = material.name + " (current)" };
            instance.SetFloat("_FadeDensity", fadeDensity);
            if (texture == null) texture = builtIn = BuildSpeckTexture(64);
            instance.SetTexture("_BaseMap", texture);
            system = Build();
            buffer = new ParticleSystem.Particle[count];
        }

        void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
            if (instance != null) Destroy(instance);
            if (builtIn != null) Destroy(builtIn);
        }

        void OnDisable()
        {
            if (system != null) system.Clear();
            wasUnder = false;
        }

        void LateUpdate()
        {
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null || system == null) return;

            if (buffer == null || buffer.Length < count) buffer = new ParticleSystem.Particle[count];

            float dt = Time.deltaTime;
            Vector3 camPos = cam.transform.position;
            Vector3 moved = camPos - lastCamPos;
            lastCamPos = camPos;

            bool jumped = dt <= 0f || moved.magnitude > MaxCameraSpeed * dt;
            camVelocity = jumped ? Vector3.zero : Vector3.Lerp(camVelocity, moved / dt, 1f - Mathf.Exp(-12f * dt));

            root.position = camPos;

            bool under = WaterSurface.IsPointUnderwater(camPos);
            if (!under)
            {
                if (wasUnder) system.Clear();
                wasUnder = false;
                return;
            }
            if (!wasUnder || jumped || lastCount != count)
            {
                var main = system.main;
                main.maxParticles = Mathf.Max(1,count);
                Fill();
                lastCount = count;
            }
            wasUnder = true;
            Steer(camPos, dt);
        }

        void Fill()
        {
            system.Clear();
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            system.Emit(emit, count);
            int n = system.GetParticles(buffer);
            for (int i = 0; i < n; i++)
            {
                Respawn(ref buffer[i]);

                buffer[i].remainingLifetime = buffer[i].startLifetime * Random.Range(0.1f, 1f);
            }
            system.SetParticles(buffer, n);
        }

        void Steer(Vector3 camPos, float dt)
        {
            int missing = Mathf.Max(0,count) - system.particleCount;
            if (missing > 0) system.Emit(new ParticleSystem.EmitParams { applyShapeToPosition = false },missing);
            int n = system.GetParticles(buffer);
            if (n == 0) return;

            Transform ct = cam.transform;
            Quaternion toCam = Quaternion.Inverse(ct.rotation);
            float tanY = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * (1f + margin);
            float tanX = tanY * cam.aspect;
            float far = viewDistance;
            float t = Time.time;

            for (int i = 0; i < n; i++)
            {
                ParticleSystem.Particle p = buffer[i];
                Vector3 world = camPos + p.position;
                Vector3 local = toCam * p.position;
                if (p.remainingLifetime < 0.1f || local.z < nearDistance * 0.5f || local.z > far * 1.05f
                    || Mathf.Abs(local.x) > local.z * tanX + 0.1f || Mathf.Abs(local.y) > local.z * tanY + 0.1f
                    || !WaterSurface.IsPointUnderwater(world))
                {
                    Respawn(ref p);
                    buffer[i] = p;
                    continue;
                }

                uint seed = p.randomSeed;
                float phase = (seed % 1000u) * 0.0063f;
                Vector3 drift = new Vector3(Mathf.Sin(t * 0.7f + phase * 6.1f),
                                            0.6f * Mathf.Sin(t * 0.9f + phase * 3.7f),
                                            Mathf.Cos(t * 0.8f + phase * 5.3f)) * wobble;
                p.velocity = WaterCurrent.At(world) * flowSpeed + drift - camVelocity;

                float age = p.startLifetime - p.remainingLifetime;
                float alpha = Mathf.Clamp01(age / fadeIn) * Mathf.Clamp01(p.remainingLifetime / 0.8f);
                alpha *= Mathf.Clamp01((local.z - nearDistance) / 0.35f);
                alpha *= Mathf.Clamp01((far - local.z) / (far * 0.3f));
                if (twinkle > 0f) alpha *= 1f - twinkle * (0.5f + 0.5f * Mathf.Sin(t * (1.5f + (seed % 7u) * 0.4f) + phase * 40f));
                Color c = Color.Lerp(colorA, colorB, (seed % 97u) / 96f);
                c.a *= alpha;
                p.startColor = c;
                p.startSize = BaseSize(seed);
                buffer[i] = p;
            }
            system.SetParticles(buffer, n);
        }

        void Respawn(ref ParticleSystem.Particle p)
        {
            Transform ct = cam.transform;
            float tanY = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * (1f + margin);
            float tanX = tanY * cam.aspect;
            float n3 = nearDistance * nearDistance * nearDistance;
            float f3 = viewDistance * viewDistance * viewDistance;
            Vector3 offset = Vector3.zero;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float z = Mathf.Pow(Mathf.Lerp(n3, f3, Random.value), 1f / 3f);
                offset = ct.rotation * new Vector3(Random.Range(-1f, 1f) * z * tanX, Random.Range(-1f, 1f) * z * tanY, z);
                if (WaterSurface.IsPointUnderwater(root.position + offset)) break;
            }

            p.position = offset;
            p.velocity = Vector3.zero;
            p.startLifetime = Random.Range(lifetime.x, lifetime.y);
            p.remainingLifetime = p.startLifetime;
            p.rotation = Random.Range(0f, 360f);
            p.randomSeed = (uint)Random.Range(1, int.MaxValue);
            p.startSize = BaseSize(p.randomSeed);
            Color c = colorA;
            c.a = 0f;
            p.startColor = c;
        }

        float BaseSize(uint seed)
        {
            float u = ((seed * 2654435761u) >> 8) / 16777216f;
            return Mathf.Lerp(size.x, size.y, Mathf.Pow(u, smallBias));
        }

        ParticleSystem Build()
        {
            var go = new GameObject("Specks");
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = Mathf.Max(1, count);
            main.simulationSpace = ParticleSystemSimulationSpace.Custom;
            main.customSimulationSpace = root;
            main.startLifetime = lifetime.y;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = instance;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = stretch;
            r.lengthScale = 1f;
            r.minParticleSize = 0.0007f;
            r.maxParticleSize = MaxScreenSize;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV
            });
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            ps.Play();
            return ps;
        }

        static Texture2D BuildSpeckTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Speck (built-in)", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.42f, r));
                float halo = Mathf.Exp(-r * r * 9f) * 0.35f;
                float a = Mathf.Clamp01(core + halo) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, r)));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }
    }
}
