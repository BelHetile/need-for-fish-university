using System.Collections.Generic;
using AKI.Water;
using UnityEngine;

namespace NeedForFish
{
    public class WaterLife : MonoBehaviour
    {
        public FishCatalog catalog;
        public float radius = 90f, ringsPerSecond = 0.7f, jumpsPerMinute = 5f;

        class Ring { public Transform t; public Material m; public float age, life, size; public WaterProbe probe; }
        readonly List<Ring> rings = new List<Ring>();
        Material ringMat; Mesh quad; ParticleSystem splash; Transform boat;
        GameObject jumper; float jumpT = -1f; Vector3 jumpFrom, jumpDir; float jumpH, jumpLen;
        WaterProbe probe;

        void Start()
        {
            var b = FindFirstObjectByType<BoatController>(); boat = b ? b.transform : transform;
            probe = new WaterProbe(); WaterProbe.Register(probe);

            const int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - n / 2 + 0.5f, y - n / 2 + 0.5f).magnitude / (n / 2);
                    float a = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.05f, 2)) + 0.5f * Mathf.Exp(-Mathf.Pow((r - 0.6f) / 0.035f, 2));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            ringMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            ringMat.SetFloat("_Surface", 1); ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ringMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); ringMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            ringMat.SetFloat("_ZWrite", 0); ringMat.renderQueue = 3100; ringMat.SetTexture("_BaseMap", tex);
            var qgo = GameObject.CreatePrimitive(PrimitiveType.Quad); quad = qgo.GetComponent<MeshFilter>().sharedMesh; Destroy(qgo);

            var sgo = new GameObject("Splash"); sgo.transform.SetParent(transform, false);
            splash = sgo.AddComponent<ParticleSystem>();
            var main = splash.main; main.loop = false; main.playOnAwake = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f); main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.gravityModifier = 1f; main.startColor = new Color(0.9f, 0.95f, 1f, 0.85f); main.maxParticles = 400; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = splash.emission; em.enabled = false;
            var sh = splash.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30f; sh.radius = 0.08f; sh.rotation = new Vector3(-90, 0, 0);
            var pr = splash.GetComponent<ParticleSystemRenderer>();
            pr.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); pr.material.SetColor("_BaseColor", new Color(0.92f, 0.96f, 1f, 0.8f));
        }

        void OnDestroy() { if (probe != null) WaterProbe.Unregister(probe); foreach (var r in rings) if (r.probe != null) WaterProbe.Unregister(r.probe); }

        float WaterAt(Vector3 p) { probe.position = p; return probe.HeightOr(0f); }
        FishingController fc;

        Vector3 RandomPoint()
        {
            if (catalog && Random.value < 0.5f)
            {
                if (!fc) fc = FindFirstObjectByType<FishingController>();
                FishSpot pick = null; int seen = 0;
                foreach (var s in catalog.spots)
                {
                    var c = new Vector3(s.position.x, 0, s.position.y);
                    if (Vector3.Distance(c, boat.position) >= radius * 1.5f || (fc && fc.Stock(s) <= 0)) continue;
                    if (Random.Range(0, ++seen) == 0) pick = s;
                }
                if (pick != null) return new Vector3(pick.position.x, 0, pick.position.y) + Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * Random.value * pick.radius;
            }

            for (int k = 0; k < 6; k++)
            {
                var p = boat.position + Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * Random.Range(8f, radius);
                p.y = 0f;
                if (!fc) fc = FindFirstObjectByType<FishingController>();
                if (!fc || !catalog || fc.Stock(catalog.SpotAt(p)) > 0) return p;
            }
            return new Vector3(float.NaN, 0f, float.NaN);
        }

        bool Deep(Vector3 p)
        {
            var t = LakeGround.Ground;
            return !t || t.SampleHeight(p) + t.transform.position.y < -0.5f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Random.value < ringsPerSecond * dt)
            {
                var p = RandomPoint();
                if (!float.IsNaN(p.x) && Deep(p)) { SpawnRing(p, Random.Range(0.6f, 1.6f), Random.Range(1.8f, 3.2f)); if (Random.value < 0.5f) Sfx.At("bobber_plip", p, 0.35f, 35f, 0.8f, 0.2f); }
            }
            if (jumpT < 0f && Random.value < jumpsPerMinute / 60f * dt) StartJump();
            UpdateJump(dt);
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i]; r.age += dt;
                float k = r.age / r.life;
                if (k >= 1f) { r.t.gameObject.SetActive(false); continue; }
                float s = r.size * (0.15f + Mathf.Sqrt(k));
                r.probe.position = r.t.position;
                r.t.position = new Vector3(r.t.position.x, r.probe.HeightOr(0f) + 0.02f, r.t.position.z);
                r.t.localScale = new Vector3(s, s, 1f);
                r.m.SetColor("_BaseColor", new Color(0.85f, 0.9f, 0.95f, 0.55f * (1f - k) * (1f - k)));
            }
        }

        void SpawnRing(Vector3 p, float size, float life)
        {
            var r = rings.Find(x => !x.t.gameObject.activeSelf);
            if (r == null)
            {
                var go = new GameObject("Ring"); go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r = new Ring { t = go.transform, m = new Material(ringMat), probe = new WaterProbe() };
                mr.sharedMaterial = r.m; WaterProbe.Register(r.probe); rings.Add(r);
            }
            r.t.gameObject.SetActive(true); r.age = 0f; r.life = life; r.size = size;
            r.t.SetPositionAndRotation(new Vector3(p.x, WaterAt(p) + 0.02f, p.z), Quaternion.Euler(90f, Random.value * 360f, 0f));
            r.probe.position = p;
        }

        public void Ripple(Vector3 p, float size, float life) => SpawnRing(p, size, life);

        public void JumpAt(Vector3 p) { forced = p; hasForced = true; StartJump(); }
        Vector3 forced; bool hasForced;

        void StartJump()
        {
            var p = hasForced ? forced : RandomPoint(); hasForced = false; if (float.IsNaN(p.x) || !Deep(p)) return;
            if (catalog && catalog.species.Count > 0)
            {
                var sp = catalog.species[Random.Range(0, catalog.species.Count)];
                if (!sp.prefab) return;
                if (jumper) Destroy(jumper);
                jumper = Instantiate(sp.prefab);
                float len = Random.Range(0.18f, 0.4f); jumper.transform.localScale = Vector3.one * (len / Mathf.Max(0.05f, sp.modelLength));
                var anim = jumper.GetComponent<Animator>(); if (!anim) anim = jumper.AddComponent<Animator>();
                if (sp.animator) { anim.runtimeAnimatorController = sp.animator; anim.Play("A_Fish_Jump", 0, 0f); }
                jumpH = Random.Range(0.35f, 0.8f); jumpLen = Random.Range(0.6f, 1.4f);
            }
            jumpFrom = new Vector3(p.x, WaterAt(p), p.z); jumpDir = Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward; jumpT = 0f;
            Splash(jumpFrom, 25);
        }

        void UpdateJump(float dt)
        {
            if (jumpT < 0f) return;
            jumpT += dt / 0.75f;
            if (jumper)
            {
                float k = Mathf.Clamp01(jumpT);
                var pos = jumpFrom + jumpDir * jumpLen * k + Vector3.up * (4f * jumpH * k * (1f - k) - 0.15f);
                var vel = jumpDir * jumpLen + Vector3.up * 4f * jumpH * (1f - 2f * k);
                jumper.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(vel.normalized, Vector3.up));
            }
            if (jumpT >= 1f)
            {
                var end = jumpFrom + jumpDir * jumpLen; end.y = WaterAt(end);
                Splash(end, 40); SpawnRing(end, 2.2f, 3.5f); SpawnRing(end, 1.3f, 2.5f);
                if (jumper) Destroy(jumper); jumpT = -1f;
            }
        }

        void Splash(Vector3 p, int count)
        {
            Sfx.At(count > 30 ? "splash_big" : "splash_small", p, count > 30 ? 0.75f : 0.55f, 70f);
            splash.transform.position = p + Vector3.up * 0.02f;
            splash.Emit(count);
        }
    }
}
