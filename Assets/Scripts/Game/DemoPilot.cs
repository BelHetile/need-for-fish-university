using System.Collections;
using UnityEngine;

namespace NeedForFish
{
    public class DemoPilot : MonoBehaviour
    {
        public FishingController fc;
        public BoatController boat;

        public enum Control { Wheel, Gas, Brake, PaddleRight, PaddleLeft, StickSide, StickPull, Trigger }
        public string Phase { get; private set; } = "";
        public string Hint { get; private set; } = "";
        readonly float[] used = new float[8];
        const float CourseDepth = 1.3f;

        public bool Uses(Control c) => Time.time - used[(int)c] < (c == Control.PaddleRight || c == Control.PaddleLeft || c == Control.Trigger ? 1.2f : 0.25f);
        void Use(Control c) => used[(int)c] = Time.time;
        void Say(string phase, string hint) { Phase = phase; Hint = hint; }

        public int Step => Phase switch
        {
            "К удочке" or "Прицел" or "Заброс" => 1,
            "Ожидание" or "Подсечка!" => 2,
            "Вываживание" => 3,
            "Улов" => 4,
            _ => 0,
        };

        void OnEnable() { GameInput.OverrideActive = true; Neutral(); }
        void OnDisable() { Neutral(); GameInput.OverrideActive = false; }
        static void Neutral() { GameInput.OSteer = GameInput.OThrottle = GameInput.OBrake = GameInput.OPedal = 0f; GameInput.OStick = Vector2.zero; }

        IEnumerator Start()
        {
            for (int i = 0; i < used.Length; i++) used[i] = -10f;
            var spots = fc.catalog.spots;
            int si = Random.Range(0, spots.Count);
            yield return null;
            while (true)
            {
                var spot = spots[si % spots.Count]; si++;
                var centre = new Vector3(spot.position.x, 0f, spot.position.y);
                boat.Teleport(centre + new Vector3(22f, 0f, 22f), 180f);
                yield return new WaitForSeconds(1f);
                yield return Sail(centre);
                yield return Fish();
                yield return new WaitForSeconds(1f);
            }
        }

        IEnumerator Sail(Vector3 centre)
        {
            Say("Ход к месту", "Руль — курс. Педаль газа — ход: чем глубже, тем быстрее.");
            float a = Mathf.Atan2(boat.transform.position.z - centre.z, boat.transform.position.x - centre.x);
            for (float t = 0f; t < 14f; t += Time.deltaTime)
            {
                a -= Time.deltaTime * 0.22f;
                var target = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 26f;
                var want = SafeCourse(boat.transform.position, Vector3.ProjectOnPlane(target - boat.transform.position, Vector3.up));
                float ang = Vector3.SignedAngle(Vector3.ProjectOnPlane(boat.transform.forward, Vector3.up), want, Vector3.up);
                GameInput.OSteer = Mathf.MoveTowards(GameInput.OSteer, Mathf.Clamp(ang / 40f, -0.8f, 0.8f), Time.deltaTime * 1.5f);
                GameInput.OThrottle = Mathf.MoveTowards(GameInput.OThrottle, 0.55f, Time.deltaTime * 0.4f);
                Use(Control.Gas); if (Mathf.Abs(GameInput.OSteer) > 0.08f) Use(Control.Wheel);
                yield return null;
            }
            Say("Остановка", "Педаль тормоза: катер встаёт, дальше — задний ход.");
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { GameInput.OThrottle = Mathf.MoveTowards(GameInput.OThrottle, 0f, Time.deltaTime); GameInput.OSteer = Mathf.MoveTowards(GameInput.OSteer, 0f, Time.deltaTime); yield return null; }
            for (float t = 0f; t < 6f && Mathf.Abs(boat.Speed) > 0.25f; t += Time.deltaTime) { GameInput.OBrake = 0.6f; Use(Control.Brake); yield return null; }
            GameInput.OBrake = 0f; yield return new WaitForSeconds(0.6f);
        }

        public static Vector3 SafeCourse(Vector3 from, Vector3 want)
        {
            for (int k = 0; k <= 6; k++)
                for (int s = k == 0 ? 1 : -1; s <= 1; s += 2)
                {
                    var d = Quaternion.Euler(0f, s * k * 20f, 0f) * want.normalized;
                    if (LakeGround.Height(from + d * 6f) < -CourseDepth && LakeGround.Height(from + d * 12f) < -CourseDepth && LakeGround.Height(from + d * 18f) < -CourseDepth) return d;
                }
            return want;
        }

        IEnumerator Fish()
        {
            Say("К удочке", "Правый лепесток — взять удочку (на малом ходу).");
            yield return new WaitForSeconds(0.8f);
            GameInput.ORight = true; Use(Control.PaddleRight); yield return new WaitForSeconds(1.6f);
            if (fc.State != FishState.Aiming) { Back(); yield break; }

            Say("Прицел", "РУД влево-вправо — направление броска. Отпустил — прицел остаётся.");
            yield return Hold(new Vector2(0.7f, 0f), 0.5f, Control.StickSide); yield return new WaitForSeconds(0.5f);
            yield return Hold(new Vector2(-0.7f, 0f), 0.7f, Control.StickSide); yield return new WaitForSeconds(0.5f);
            yield return Hold(new Vector2(0.7f, 0f), 0.2f, Control.StickSide); yield return new WaitForSeconds(0.6f);

            Say("Заброс", "Педаль газа — сила броска: дожми до нужной и отпусти.");
            for (float t = 0f; t < 1.1f; t += Time.deltaTime) { GameInput.OPedal = Mathf.Lerp(0.1f, 0.55f, t / 1.1f); Use(Control.Gas); yield return null; }
            GameInput.OPedal = 0f;
            for (float t = 0f; t < 6f && fc.State != FishState.Waiting; t += Time.deltaTime) yield return null;
            if (fc.State != FishState.Waiting) { Back(); yield break; }

            Say("Ожидание", "Следи за поплавком. Нырнул или лёг и поехал — подсекай.");
            float waitStart = Time.time;
            while (fc.State != FishState.Fighting && Time.time - waitStart < 40f)
            {
                if (fc.State != FishState.Waiting && fc.State != FishState.Bite) break;
                if (fc.BiteTaken)
                {
                    Say("Подсечка!", "Рывок РУДа на себя или курок — сразу, как поплавок ушёл.");
                    yield return new WaitForSeconds(Random.Range(0.25f, 0.5f));
                    GameInput.OStrike = true; Use(Control.Trigger); Use(Control.StickPull);
                    yield return new WaitForSeconds(0.6f);
                    if (fc.State != FishState.Fighting) Say("Ожидание", "Пустая поклёвка. Ждём следующую.");
                }
                yield return null;
            }
            if (fc.State != FishState.Fighting) { Back(); yield break; }

            Say("Вываживание", "Рыба тянет в сторону — РУД в противоположную. На себя — подкачивай, следи за натяжением.");
            float fightStart = Time.time;
            while (fc.State == FishState.Fighting && Time.time - fightStart < 90f)
            {
                var want = new Vector2(-fc.PullDir * 0.85f, fc.Tension < 0.72f ? -0.8f : -0.1f);
                GameInput.OStick = Vector2.MoveTowards(GameInput.OStick, want, Time.deltaTime * 4f);
                Use(Control.StickSide); if (want.y < -0.3f) Use(Control.StickPull);
                yield return null;
            }
            GameInput.OStick = Vector2.zero;
            if (fc.State == FishState.Caught)
            {
                Say("Улов", "Рыба на липгрипе, на дисплее вес. Правый лепесток — забросить снова.");
                yield return new WaitForSeconds(6f);
                GameInput.ORight = true; Use(Control.PaddleRight); yield return new WaitForSeconds(1.5f);
            }
            Back();
            yield return new WaitForSeconds(1.5f);
        }

        IEnumerator Hold(Vector2 stick, float seconds, Control c)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { GameInput.OStick = stick; Use(c); yield return null; }
            GameInput.OStick = Vector2.zero;
        }

        void Back()
        {
            Say("К рулю", "Левый лепесток — назад к рулю.");
            Neutral();
            if (fc.State != FishState.Sailing) { GameInput.OLeft = true; Use(Control.PaddleLeft); }
        }
    }
}
