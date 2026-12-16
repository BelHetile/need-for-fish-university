using UnityEngine;

namespace NeedForFish
{
    public class HullWaterCut : MonoBehaviour
    {
        public float zFirst, zLast;
        public float[] halfWidth = new float[0];
        static readonly int WorldToLocal = Shader.PropertyToID("_BoatWorldToLocal"), Range = Shader.PropertyToID("_BoatHullRange"), Half = Shader.PropertyToID("_BoatHullHalf");
        readonly float[] buf = new float[32];

        void OnEnable()
        {
            for (int i = 0; i < buf.Length; i++) buf[i] = i < halfWidth.Length ? halfWidth[i] : 0f;
            Shader.SetGlobalFloatArray(Half, buf);
            Shader.SetGlobalVector(Range, new Vector4(zFirst, zLast, Mathf.Min(halfWidth.Length, buf.Length), 0f));
        }

        void OnDisable() => Shader.SetGlobalVector(Range, Vector4.zero);

        void LateUpdate() => Shader.SetGlobalMatrix(WorldToLocal, transform.worldToLocalMatrix);
    }
}
