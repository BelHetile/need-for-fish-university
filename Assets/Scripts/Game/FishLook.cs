using UnityEngine;

namespace NeedForFish
{
    public class FishLook : MonoBehaviour
    {
        public float wetSmoothness = 0.4f;
        Renderer[] renderers; Material[][] dry, wet; bool isWet;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            dry = new Material[renderers.Length][]; wet = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++)
            {
                dry[i] = renderers[i].sharedMaterials;
                wet[i] = new Material[dry[i].Length];
                for (int k = 0; k < dry[i].Length; k++)
                {
                    var src = dry[i][k]; if (!src) continue;
                    var m = new Material(src) { name = src.name + " (in water)" };
                    m.DisableKeyword("_METALLICSPECGLOSSMAP");
                    if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", null);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", wetSmoothness);
                    if (m.HasProperty("_SmoothnessTextureChannel")) m.SetFloat("_SmoothnessTextureChannel", 0f);
                    wet[i][k] = m;
                }
            }
        }

        public void SetWet(bool on)
        {
            if (on == isWet || renderers == null) return;
            isWet = on;
            for (int i = 0; i < renderers.Length; i++) if (renderers[i]) renderers[i].sharedMaterials = on ? wet[i] : dry[i];
        }

        void OnDestroy()
        {
            if (wet == null) return;
            foreach (var row in wet) foreach (var m in row) if (m) Destroy(m);
        }
    }
}
