using UnityEngine;

namespace NeedForFish
{
    public class BoatAudio : MonoBehaviour
    {
        public BoatController boat;
        public Transform motor;
        AudioSource idle, run, hull, wakeS, wind;
        float load;

        void Start()
        {
            if (!boat) boat = GetComponent<BoatController>();
            var m = motor ? motor.gameObject : gameObject;
            idle = Sfx.Loop(m, "motor_idle_loop", 1f, 2f, 120f);
            run = Sfx.Loop(m, "motor_run_loop", 1f, 3f, 250f);
            hull = Sfx.Loop(gameObject, "water_hull_loop", 1f, 1.5f, 20f);
            var bow = new GameObject("BowAudio"); bow.transform.SetParent(transform, false); bow.transform.localPosition = new Vector3(0f, 0.2f, 1.6f);
            wakeS = Sfx.Loop(bow, "wake_loop", 1f, 1.5f, 40f);
            var cam = Camera.main; if (cam) { wind = Sfx.Loop(cam.gameObject, "wind_loop", 0f); }
            Sfx.At("motor_start", m.transform.position, 0.8f, 80f);
            boat.Bumped += (speed, ob) => Sfx.At("hull_bump", transform.position + transform.forward * 1.5f, Mathf.Clamp(speed / 2.5f, 0.3f, 1f), 60f);
        }

        void Update()
        {
            if (!boat) return;
            var gi = GameInput.I;
            float thr = gi ? gi.Throttle * boat.throttleScale : 0f;
            float speed01 = Mathf.Clamp01(Mathf.Abs(boat.Speed) / boat.maxSpeed);
            load = Mathf.MoveTowards(load, Mathf.Clamp01(thr * 0.75f + speed01 * 0.5f), Time.deltaTime * 0.9f);
            float fx = GameSettings.Effects, nat = GameSettings.Nature;
            idle.volume = Mathf.Lerp(0.55f, 0.0f, Mathf.SmoothStep(0f, 1f, load * 1.6f)) * fx;
            idle.pitch = 0.92f + 0.35f * load;
            run.volume = Mathf.Lerp(0.0f, 0.75f, Mathf.SmoothStep(0f, 1f, load * 1.3f)) * fx;
            run.pitch = 0.55f + 0.55f * load + 0.1f * speed01;
            hull.volume = (0.35f + 0.2f * (1f - speed01) + Mathf.Clamp01(Mathf.Abs(boat.YawRate) / 30f) * 0.1f) * nat;
            wakeS.volume = Mathf.SmoothStep(0f, 0.7f, speed01 * 1.4f) * nat;
            wakeS.pitch = 0.8f + 0.4f * speed01;
            if (wind) { wind.volume = (0.16f + 0.18f * speed01) * nat; wind.pitch = 0.95f + 0.2f * speed01; }
        }
    }
}
