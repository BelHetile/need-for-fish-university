using UnityEngine;
using UnityEngine.Serialization;

namespace NeedForFish
{
    [CreateAssetMenu(menuName = "Need for Fish/Fish Species")]
    public class FishSpecies : ScriptableObject
    {
        public string key;
        public string displayName;
        public GameObject prefab;
        public RuntimeAnimatorController animator;
        [Tooltip("Length of the model at scale 1, m.")]
        public float modelLength = 0.25f;
        [Tooltip("Usual and big weight, kg.")]
        [FormerlySerializedAs("minKg")] public float smallKg = 0.1f;
        [FormerlySerializedAs("maxKg")] public float bigKg = 1f;
        [Tooltip("Weight = k * length^3.")]
        public float condition = 11f;
        [Range(0f, 1f)] public float pull = 0.3f;
        public float stamina = 6f;
        public float biteWindow = 1.8f;
        [Range(0f, 1f)] public float jumpiness = 0.1f;

        public float LengthFor(float kg) => Mathf.Pow(kg / condition, 1f / 3f);
    }
}
