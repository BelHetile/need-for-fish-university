using System.Collections.Generic;
using UnityEngine;

namespace NeedForFish
{
    public class PlatformController : MonoBehaviour
    {
        public BoatController boat;
        public FishingController fishing;
        [Tooltip("Send to X-DOF (Windows only). Off = mock.")]
        public bool sendToPlatform = true;
        [Header("Limits (at strength 1)")]
        public float maxPitch = 8f, maxRoll = 8f;
        public float maxYawRate = 15f;
        public float maxAccel = 3f;
        public float maxRate = 14f;
        [Tooltip("Smoothing time per stage, s.")]
        public float smoothTime = 0.22f;
        [Tooltip("State blend time, s.")]
        public float moodTime = 0.9f;
        [Header("Gains")]
        public float waveGain = 1f, turnLean = 1f, yawGain = 0.4f, surgeGain = 0.5f, swayGain = 0.4f, heaveGain = 0.6f;
        public float rumble = 0.12f;
        [Tooltip("Extra swell when the boat is stopped.")]
        public float stillSwell = 0.25f;

        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public float Yaw { get; private set; }
        public float Surge { get; private set; }
        public float Sway { get; private set; }
        public float Heave { get; private set; }
        public float Strength => GameSettings.Motion;


        struct Mood
        {
            public float waves, lean, yaw, push, rumble, fish, pitch, roll;
            public static Mood Lerp(Mood a, Mood b, float t) => new Mood
            {
                waves = Mathf.Lerp(a.waves, b.waves, t), lean = Mathf.Lerp(a.lean, b.lean, t), yaw = Mathf.Lerp(a.yaw, b.yaw, t),
                push = Mathf.Lerp(a.push, b.push, t), rumble = Mathf.Lerp(a.rumble, b.rumble, t), fish = Mathf.Lerp(a.fish, b.fish, t),
                pitch = Mathf.Lerp(a.pitch, b.pitch, t), roll = Mathf.Lerp(a.roll, b.roll, t)
            };
        }

        static Mood MoodFor(FishState s, bool calm)
        {
            if (calm) return default;
            return s switch
            {
                FishState.Sailing => new Mood { waves = 1f, lean = 1f, yaw = 1f, push = 1f, rumble = 1f },

                FishState.Radio => new Mood { waves = 0.8f, lean = 0.5f, yaw = 0.5f, push = 0.5f, rumble = 0.3f },

                FishState.Aiming or FishState.Casting or FishState.Waiting or FishState.Bite =>
                    new Mood { waves = 0.75f, lean = 0.4f, yaw = 0.35f, push = 0.4f, rumble = 0.2f, roll = 0.6f },

                FishState.Fighting => new Mood { waves = 0.6f, lean = 0.3f, yaw = 0.3f, push = 0.3f, rumble = 0.15f, fish = 1.2f, pitch = -1f, roll = 0.45f },

                FishState.Caught => new Mood { waves = 0.7f, lean = 0.3f, yaw = 0.3f, push = 0.3f, rumble = 0.15f },
                _ => default
            };
        }

        Mood mood;
        struct Move { public float pitch, roll, heave, yaw, surge, t, dur; }
        readonly List<Move> moves = new List<Move>();
        float susP, susR, susY, susPv, susRv, susYv, susTP, susTR, susTY;
        float p1, r1, y1, p1v, r1v, y1v, pVel, rVel, yVel, sVel, wVel, hVel;
        float heaveLp, surgeLp;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        _4DOF.MotionTelemetrySender sender;
#endif

        void OnEnable() => StartSender();
        void OnDisable() => Neutral();
        void OnApplicationQuit() => Neutral();

        void StartSender()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (sendToPlatform && sender == null) { sender = new _4DOF.MotionTelemetrySender(); sender.Start(); }
#endif
        }

        void Neutral()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (sender != null) { sender.Data.Reset(); sender.Stop(); sender = null; }
#endif
        }

        public void Pulse(float pitch, float roll, float duration, float heave = 0f, float yaw = 0f, float surge = 0f)
        {
            if (moves.Count >= 6) moves.RemoveAt(0);
            moves.Add(new Move { pitch = pitch, roll = roll, heave = heave, yaw = yaw, surge = surge, dur = Mathf.Max(0.5f, duration) });
        }

        public void Sustain(float pitch, float roll, float yaw = 0f) { susTP = pitch; susTR = roll; susTY = yaw; }

        void Update()
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            bool calm = GameMenu.IsOpen || !fishing || fishing.State == FishState.Finished;
            mood = Mood.Lerp(mood, MoodFor(fishing ? fishing.State : FishState.Sailing, calm), 1f - Mathf.Exp(-dt / moodTime));

            float p = mood.pitch, r = mood.roll, yaw = 0f, surge = 0f, sway = 0f, heave = 0f;
            if (boat)
            {
                float speed01 = Mathf.Clamp01(Mathf.Abs(boat.Speed) / boat.maxSpeed);

                float still = 1f + stillSwell * (1f - Mathf.Clamp01(speed01 * 4f));
                p += boat.VisualPitch * waveGain * mood.waves * still; r += boat.VisualRoll * waveGain * turnLean * Mathf.Lerp(mood.waves, 1f, mood.lean * speed01) * still;
                yaw = boat.YawRate * yawGain * mood.yaw;
                surgeLp = Mathf.Lerp(surgeLp, boat.Acceleration, 1f - Mathf.Exp(-3f * dt)); surge = surgeLp * surgeGain * mood.push;
                sway = boat.YawRate * Mathf.Deg2Rad * boat.Speed * swayGain * mood.push;
                heaveLp = Mathf.Lerp(heaveLp, boat.HeaveAcceleration, 1f - Mathf.Exp(-4f * dt)); heave = heaveLp * heaveGain * mood.waves * still;
            }

            for (int i = moves.Count - 1; i >= 0; i--)
            {
                var m = moves[i]; m.t += dt;
                if (m.t >= m.dur) { moves.RemoveAt(i); continue; }
                moves[i] = m;
                if (calm) continue;
                float k = Mathf.Sin(m.t / m.dur * Mathf.PI); k *= k;
                p += m.pitch * k; r += m.roll * k; heave += m.heave * k; yaw += m.yaw * k; surge += m.surge * k;
            }

            susP = Mathf.SmoothDamp(susP, susTP, ref susPv, 0.45f, 12f, dt);
            susR = Mathf.SmoothDamp(susR, susTR, ref susRv, 0.45f, 12f, dt);
            susY = Mathf.SmoothDamp(susY, susTY, ref susYv, 0.45f, 20f, dt);
            p += susP * mood.fish; r += susR * mood.fish; yaw += susY * mood.fish;

            float st = calm ? 0f : Strength;
            p *= st; r *= st;
            yaw *= st; surge *= st; sway *= st; heave *= st;
            p = Mathf.Clamp(p, -maxPitch, maxPitch); r = Mathf.Clamp(r, -maxRoll, maxRoll);
            yaw = Mathf.Clamp(yaw, -maxYawRate, maxYawRate);
            surge = Mathf.Clamp(surge, -maxAccel, maxAccel); sway = Mathf.Clamp(sway, -maxAccel, maxAccel); heave = Mathf.Clamp(heave, -maxAccel, maxAccel);

            float slow = calm ? 3f : 1f;
            float sm = smoothTime * slow, rate = maxRate / slow;
            p1 = Mathf.SmoothDamp(p1, p, ref p1v, sm, rate, dt); Pitch = Mathf.SmoothDamp(Pitch, p1, ref pVel, sm, rate, dt);
            r1 = Mathf.SmoothDamp(r1, r, ref r1v, sm, rate, dt); Roll = Mathf.SmoothDamp(Roll, r1, ref rVel, sm, rate, dt);
            y1 = Mathf.SmoothDamp(y1, yaw, ref y1v, sm, 30f / slow, dt); Yaw = Mathf.SmoothDamp(Yaw, y1, ref yVel, sm, 30f / slow, dt);
            Surge = Mathf.SmoothDamp(Surge, surge, ref sVel, 0.15f * slow, 20f, dt);
            Sway = Mathf.SmoothDamp(Sway, sway, ref wVel, 0.15f * slow, 20f, dt);
            Heave = Mathf.SmoothDamp(Heave, heave, ref hVel, 0.12f * slow, 30f, dt);
            if (boat && !calm)
            {
                var gi = GameInput.I; float thr = gi ? gi.Throttle * boat.throttleScale : 0f;
                float speed01 = Mathf.Clamp01(Mathf.Abs(boat.Speed) / boat.maxSpeed);
                Heave += Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI * (5f + 3f * thr)) * rumble * mood.rumble * st * (0.25f + 0.75f * thr) * (0.3f + 0.7f * speed01);
            }
            Track(dt);
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (sendToPlatform) StartSender();
            if (sender != null) sender.Data.Set(Pitch, Roll, Yaw, Surge, Sway, Heave);
#endif
        }

        readonly Dictionary<string, Vector2> peak = new Dictionary<string, Vector2>();
        float lastP, lastR, rateLp, lastRate; bool tracked;

        void Track(float dt)
        {
            float rateNow = Mathf.Max(Mathf.Abs(Pitch - lastP), Mathf.Abs(Roll - lastR)) / dt;
            rateLp = Mathf.Lerp(rateLp, rateNow, 1f - Mathf.Exp(-dt / 0.05f));
            if (tracked && dt < 0.1f)
            {
                string key = GameMenu.IsOpen ? "Menu" : fishing ? fishing.State.ToString() : "-";
                peak.TryGetValue(key, out var v);
                peak[key] = new Vector2(Mathf.Max(v.x, rateLp), Mathf.Max(v.y, Mathf.Abs(rateLp - lastRate) / dt));
            }
            lastP = Pitch; lastR = Roll; lastRate = rateLp; tracked = true;
        }

        public string Report()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in peak) sb.Append($"{kv.Key} {kv.Value.x:0.0} deg/s, {kv.Value.y:0} deg/s2; ");
            return sb.ToString();
        }
    }
}
