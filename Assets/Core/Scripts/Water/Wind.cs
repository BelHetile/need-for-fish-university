using UnityEngine;

namespace AKI.Water
{
    public class Wind : MonoBehaviour
    {
        [Tooltip("Wind direction, degrees.")]
        [Range(0f, 360f)] public float heading = 60f;
        [Tooltip("Wind turn speed, deg/min.")]
        public float turnRate = 36f;

        static Wind active;

        public static Wind Active => active;

        void OnEnable()
        {
            active = this;
        }

        void OnDisable()
        {
            if (active == this) active = null;
        }

        void Start()
        {
            Apply();
        }

        void Update()
        {
            heading = Mathf.Repeat(heading + turnRate / 60f * Time.deltaTime, 360f);
            Apply();
        }

        void Apply()
        {
            OceanFFT ocean = GetComponent<OceanFFT>();
            if (ocean == null) ocean = OceanFFT.Active;
            if (ocean != null) ocean.SetWindDirection(90f - heading);
        }
    }
}
