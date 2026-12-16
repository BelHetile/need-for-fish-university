using UnityEngine;
using UnityEngine.UI;
using C = NeedForFish.DemoPilot.Control;

namespace NeedForFish
{
    public class StandGuide : MonoBehaviour
    {
        public DemoPilot pilot;
        public Transform anchor;
        public float distance = 1.3f;
        const float W = 1000f, H = 800f;
        static readonly string[] Stations = { "На ходу", "Заброс", "Поклёвка", "Вываживание", "Улов" };

        GameObject root;
        RectTransform wheel, stickDot, stepFloat;
        Image wheelRing, paddleL, paddleR, gasFill, brakeFill, gasBox, brakeBox, stickBase, trigger;
        Text phase, hint, wheelLabel, gasLabel, brakeLabel, stickLabel, paddleLText, paddleRText, triggerText;
        Image[] stepDots; Text[] stepLabels;
        RectTransform gasFillRt, brakeFillRt;
        bool placed;

        void Start() => Build();

        void Build()
        {
            root = new GameObject("Stand Guide Canvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.sortingOrder = 10;
            ((RectTransform)root.transform).sizeDelta = new Vector2(W, H); root.transform.localScale = Vector3.one * 0.0008f;
            var t = root.transform;
            UiKit.Sheet("Back", t, Vector2.zero, new Vector2(W, H));
            UiKit.Title("Title", t, "Как играть на стенде", new Vector2(0, H / 2 - 72), new Vector2(W - 80, 64), 46, TextAnchor.MiddleCenter, UiKit.Paper);
            UiKit.Label("Sub", t, "Демо играет само — подсвечено то, чем оно сейчас управляет", new Vector2(0, H / 2 - 128), new Vector2(W - 80, 30), 22, TextAnchor.MiddleCenter, UiKit.Dim);

            float ly = H / 2 - 196, lw = W - 200;
            UiKit.Box("TripLine", t, new Vector2(0, ly), new Vector2(lw, 2f), new Color(UiKit.Text.r, UiKit.Text.g, UiKit.Text.b, 0.3f), 1f);
            stepDots = new Image[Stations.Length]; stepLabels = new Text[Stations.Length];
            for (int i = 0; i < Stations.Length; i++)
            {
                float x = -lw / 2f + lw * i / (Stations.Length - 1f);
                stepDots[i] = UiKit.Dot("Station", t, new Vector2(x, ly), 14f, UiKit.Rim);
                stepLabels[i] = UiKit.Label("StationLabel", t, Stations[i], new Vector2(x, ly - 40), new Vector2(190, 30), 20, TextAnchor.MiddleCenter, UiKit.Dim, true);
            }
            stepFloat = UiKit.Float("StepFloat", t, new Vector2(-lw / 2f, ly + 8), 52f).rectTransform;

            var wc = new Vector2(-280, -40);
            paddleL = UiKit.Box("PaddleL", t, wc + new Vector2(-152, 46), new Vector2(42, 104), UiKit.Track, 13f, true);
            paddleR = UiKit.Box("PaddleR", t, wc + new Vector2(152, 46), new Vector2(42, 104), UiKit.Track, 13f, true);
            paddleLText = UiKit.Label("L", paddleL.transform, "Л", Vector2.zero, new Vector2(42, 60), 24, TextAnchor.MiddleCenter, UiKit.Dim, true);
            paddleRText = UiKit.Label("R", paddleR.transform, "П", Vector2.zero, new Vector2(42, 60), 24, TextAnchor.MiddleCenter, UiKit.Accent, true);
            UiKit.Label("Back", t, "назад", wc + new Vector2(-152, -24), new Vector2(110, 26), 18, TextAnchor.MiddleCenter, UiKit.Dim);
            UiKit.Label("Next", t, "дальше", wc + new Vector2(156, -24), new Vector2(110, 26), 18, TextAnchor.MiddleCenter, UiKit.Accent, true);
            wheel = UiKit.Node("Wheel", t, wc, new Vector2(220, 220));
            wheelRing = UiKit.Dot("Ring", wheel, Vector2.zero, 220, UiKit.Dim);
            UiKit.Dot("Inner", wheel, Vector2.zero, 186, UiKit.Panel);
            foreach (var ang in new[] { 90f, 210f, 330f })
            {
                var sp = UiKit.Box("Spoke", wheel, Vector2.zero, new Vector2(95, 14), UiKit.Dim, 7f);
                sp.rectTransform.pivot = new Vector2(0f, 0.5f); sp.rectTransform.localRotation = Quaternion.Euler(0, 0, ang - 90f);
            }
            UiKit.Dot("Hub", wheel, Vector2.zero, 56, new Color(0.16f, 0.2f, 0.18f));
            UiKit.Box("Top", wheel, new Vector2(0, 101), new Vector2(9, 20), UiKit.Accent, 4f);
            wheelLabel = UiKit.Label("WheelLabel", t, "Руль", wc + new Vector2(0, -140), new Vector2(300, 32), 24, TextAnchor.MiddleCenter, UiKit.Dim, true);

            var pc = new Vector2(40, -40);
            brakeBox = UiKit.Box("Brake", t, pc + new Vector2(-58, 0), new Vector2(84, 116), UiKit.Track, 14f, true);
            gasBox = UiKit.Box("Gas", t, pc + new Vector2(58, 0), new Vector2(84, 116), UiKit.Track, 14f, true);
            brakeFillRt = Fill(brakeBox.transform, out brakeFill); gasFillRt = Fill(gasBox.transform, out gasFill);
            brakeLabel = UiKit.Label("BrakeLabel", t, "Тормоз", pc + new Vector2(-58, -140), new Vector2(140, 32), 22, TextAnchor.MiddleCenter, UiKit.Dim, true);
            gasLabel = UiKit.Label("GasLabel", t, "Газ · заброс", pc + new Vector2(66, -140), new Vector2(160, 32), 22, TextAnchor.MiddleCenter, UiKit.Dim, true);

            var sc = new Vector2(300, -52);
            stickBase = UiKit.Box("StickBase", t, sc, new Vector2(196, 196), UiKit.Track, 22f, true);
            UiKit.Box("CrossH", stickBase.transform, Vector2.zero, new Vector2(160, 2), new Color(1, 1, 1, 0.12f), 1f);
            UiKit.Box("CrossV", stickBase.transform, Vector2.zero, new Vector2(2, 160), new Color(1, 1, 1, 0.12f), 1f);
            UiKit.Label("Fwd", stickBase.transform, "от себя", new Vector2(0, 84), new Vector2(180, 22), 16, TextAnchor.MiddleCenter, UiKit.Dim);
            UiKit.Label("Pull", stickBase.transform, "на себя", new Vector2(0, -84), new Vector2(180, 22), 16, TextAnchor.MiddleCenter, UiKit.Dim);
            stickDot = UiKit.Dot("Stick", stickBase.transform, Vector2.zero, 34, UiKit.Dim).rectTransform;
            trigger = UiKit.Box("Trigger", t, sc + new Vector2(0, 128), new Vector2(130, 36), UiKit.Track, 12f, true);
            triggerText = UiKit.Label("TriggerText", trigger.transform, "Курок", Vector2.zero, new Vector2(130, 36), 20, TextAnchor.MiddleCenter, UiKit.Dim, true);
            stickLabel = UiKit.Label("StickLabel", t, "РУД", sc + new Vector2(0, -128), new Vector2(300, 32), 24, TextAnchor.MiddleCenter, UiKit.Dim, true);

            var tag = UiKit.Tag("Now", t, new Vector2(0, -305), new Vector2(W - 120, 128), 16f);
            phase = UiKit.Title("Phase", tag.transform, "", new Vector2(30, 30), new Vector2(W - 220, 40), 32, TextAnchor.MiddleLeft, UiKit.Ink);
            hint = UiKit.Label("Hint", tag.transform, "", new Vector2(30, -20), new Vector2(W - 220, 60), 22, TextAnchor.UpperLeft, UiKit.Ink);
            root.SetActive(false);
        }

        static RectTransform Fill(Transform box, out Image img)
        {
            img = UiKit.Box("Fill", box, Vector2.zero, new Vector2(64, 0), UiKit.Brass, 10f);
            var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0, 10);
            return rt;
        }

        void Place()
        {
            var cam = Camera.main ? Camera.main.transform : null; if (!cam) return;
            var fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up); if (fwd.sqrMagnitude < 0.01f) fwd = anchor ? anchor.forward : Vector3.forward; fwd.Normalize();
            fwd = Quaternion.AngleAxis(30f, Vector3.up) * fwd;
            root.transform.SetPositionAndRotation(cam.position + fwd * distance + Vector3.down * 0.08f, Quaternion.LookRotation(fwd, Vector3.up));
            if (anchor) root.transform.SetParent(anchor, true);
            root.SetActive(true); placed = true;
        }

        void LateUpdate()
        {
            if (!root) return;
            if (!placed) { if (GameMenu.IsOpen) Place(); return; }
            var gi = GameInput.I; if (!gi || !pilot) return;
            wheel.localRotation = Quaternion.Euler(0, 0, -gi.WheelAngle);
            float gas = Mathf.Max(gi.Throttle, gi.Pedal);
            gasFillRt.sizeDelta = new Vector2(64, 96f * gas); brakeFillRt.sizeDelta = new Vector2(64, 96f * gi.Brake);
            stickDot.anchoredPosition = gi.Stick * 78f;

            Light(wheelRing, wheelLabel, pilot.Uses(C.Wheel));
            Light(gasBox, gasLabel, pilot.Uses(C.Gas)); Light(brakeBox, brakeLabel, pilot.Uses(C.Brake));
            Light(paddleL, paddleLText, pilot.Uses(C.PaddleLeft)); Light(paddleR, null, pilot.Uses(C.PaddleRight), true);
            Light(trigger, triggerText, pilot.Uses(C.Trigger));
            bool stick = pilot.Uses(C.StickSide) || pilot.Uses(C.StickPull);
            Light(stickBase, stickLabel, stick);
            stickDot.GetComponent<Image>().color = stick ? UiKit.Brass : UiKit.Dim;
            phase.text = pilot.Phase; hint.text = pilot.Hint;

            int step = pilot.Step;
            var target = stepDots[step].rectTransform.anchoredPosition + new Vector2(0, 8);
            stepFloat.anchoredPosition = Vector2.Lerp(stepFloat.anchoredPosition, target, 1f - Mathf.Exp(-6f * Time.deltaTime));
            for (int i = 0; i < stepDots.Length; i++)
            {
                stepDots[i].color = i < step ? UiKit.Brass : UiKit.Rim;
                stepLabels[i].color = i == step ? UiKit.Paper : i < step ? UiKit.Brass : UiKit.Dim;
            }
        }

        static readonly Color Lit = new Color(0.93f, 0.77f, 0.45f, 0.32f);
        static readonly Color LitRed = new Color(0.94f, 0.36f, 0.2f, 0.45f);

        static void Light(Image box, Text label, bool on, bool red = false)
        {
            box.color = on ? (box.name == "Ring" ? UiKit.Brass : red ? LitRed : Lit) : (box.name == "Ring" ? UiKit.Dim : UiKit.Track);
            if (label) label.color = on ? UiKit.Brass : UiKit.Dim;
        }

        void OnDestroy() { if (root) Destroy(root); }
    }
}
