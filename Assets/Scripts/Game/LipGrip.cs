using UnityEngine;
using UnityEngine.UI;

namespace NeedForFish
{
    public class LipGrip : MonoBehaviour
    {
        public Transform Jaw { get; private set; }
        Transform screen, front, rightM;
        Text reading; float shown, target, speed;

        void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "LG_Jaw") Jaw = t;
                if (t.name == "LG_Screen") screen = t;
                if (t.name == "LG_Front") front = t;
                if (t.name == "LG_Right") rightM = t;
            }
            if (screen && front && rightM) BuildDisplay();
        }

        public Vector3 Across => (rightM.position - transform.position).normalized;
        public Vector3 Front => (front.position - transform.position).normalized;
        public Vector3 Down => (Jaw.position - transform.position).normalized;

        public float Reach => Vector3.Distance(Jaw.position, transform.position);

        public void Weigh(float kg) { target = kg; shown = 0f; speed = 0f; }

        void Update()
        {
            if (!reading) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            speed += ((target - shown) * 60f - speed * 7f) * dt;
            shown += speed * dt;
            reading.text = target > 0f ? $"{Mathf.Max(0f, shown):0.00} кг" : "";
        }

        void BuildDisplay()
        {
            var outward = Front; var along = -Down; var c = screen.position;
            const float W = 0.042f, H = 0.013f;
            var go = new GameObject("LG_Canvas", typeof(Canvas)); go.transform.SetParent(screen, true);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(420, 420 * H / W);

            go.transform.SetPositionAndRotation(c + outward * 0.0004f, Quaternion.LookRotation(-outward, Vector3.Cross(along, -outward)));
            float s = W / 420f; var ls = go.transform.parent.lossyScale;
            go.transform.localScale = new Vector3(s / ls.x, s / ls.y, s / ls.z);
            var mat = new Material(Shader.Find("UI/Default"));
            var bg = new GameObject("Backlight", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(go.transform, false);
            ((RectTransform)bg.transform).sizeDelta = rt.sizeDelta; var im = bg.GetComponent<Image>(); im.color = new Color(0.32f, 0.42f, 0.3f); im.material = mat;
            var g = new GameObject("Reading", typeof(RectTransform), typeof(Text)); g.transform.SetParent(go.transform, false);
            ((RectTransform)g.transform).sizeDelta = rt.sizeDelta;
            reading = g.GetComponent<Text>(); reading.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            reading.fontSize = Mathf.RoundToInt(rt.sizeDelta.y * 0.72f); reading.alignment = TextAnchor.MiddleCenter; reading.fontStyle = FontStyle.Bold;
            reading.color = new Color(0.06f, 0.08f, 0.05f); reading.material = mat;
            reading.horizontalOverflow = HorizontalWrapMode.Overflow; reading.verticalOverflow = VerticalWrapMode.Overflow;
        }
    }
}
