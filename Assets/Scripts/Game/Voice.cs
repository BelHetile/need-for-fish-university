using UnityEngine;

namespace NeedForFish
{
    public class Voice : MonoBehaviour
    {
        public string prefix = "gull";
        public Vector2 interval = new Vector2(6f, 20f);
        public float volume = 0.8f, maxDistance = 120f;
        float next;
        static AudioListener listener;

        void Start() { next = Time.time + Random.Range(0f, interval.y); }

        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Random.Range(interval.x, interval.y);
            if (!listener) listener = FindFirstObjectByType<AudioListener>();
            if (listener && Vector3.Distance(listener.transform.position, transform.position) > maxDistance) return;
            Call();
        }

        public void Call(float louder = 1f)
        {
            Sfx.At(prefix + "*", transform.position + Vector3.up * 0.3f, volume * louder, maxDistance, 1f, 0.08f);
        }

        public void Flap() => Sfx.At("wings_flap", transform.position, 0.7f, 40f, Random.Range(0.85f, 1.15f));
    }
}
