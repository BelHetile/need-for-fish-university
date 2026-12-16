using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeedForFish
{
    [DefaultExecutionOrder(200)]
    public class GameHud : MonoBehaviour
    {
        public Transform anchor;
        public Camera viewCamera;
        public float distance = 1.4f, drop = 0.05f;

        const float PowerW = 380f, FightW = 300f, Top = 250f, Gap = 12f;

        static readonly Vector2[] CardSpots = { new Vector2(-330f, -10f), new Vector2(330f, -10f), new Vector2(-330f, -190f), new Vector2(330f, -190f), new Vector2(0f, -190f) };
        Text hint, message, cardTitle, cardBody, powerValue, tensionValue, staminaValue;
        Image hintBox, messageBox, cardBox, powerFillImg, tensionFillImg;
        CanvasGroup messageGroup;
        RectTransform powerFill, tensionFill, staminaFill, powerRt, fightRt, cardFish, cardShadow;
        GameObject powerBar, fightBars, card;
        Transform panel;
        Material fadeMat;
        float messageUntil, messageShown, fade, fadeTarget, yaw;

        readonly List<(Vector3 a, Vector3 b)> clearSegs = new List<(Vector3, Vector3)>();
        readonly List<Bounds> clearBoxes = new List<Bounds>();
        readonly List<(Vector2 a, Vector2 b)> segsPx = new List<(Vector2, Vector2)>();
        readonly List<Rect> boxesPx = new List<Rect>();
        SkinnedMeshRenderer[] handRenderers;
        float colX, colTarget, colVel, centreFreeFor; int cardSpot; bool cardBig;

        void Awake()
        {
            var go = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
            panel = go.transform; panel.SetParent(anchor, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)panel; rt.sizeDelta = new Vector2(900, 560); panel.localScale = Vector3.one * 0.0014f;

            hintBox = UiKit.Box("HintBox", panel, new Vector2(0, Top - 40), new Vector2(860, 80), UiKit.PanelSoft, 20f, true);
            hint = UiKit.Label("Hint", hintBox.transform, "", Vector2.zero, new Vector2(820, 80), 27, TextAnchor.MiddleCenter, UiKit.Text);

            messageBox = UiKit.Box("Toast", panel, new Vector2(0, 0), new Vector2(500, 76), UiKit.Panel, 24f, true);
            messageGroup = messageBox.gameObject.AddComponent<CanvasGroup>();
            UiKit.Box("Line", messageBox.transform, new Vector2(0, -36), new Vector2(120, 4), UiKit.Accent, 2f);
            UiKit.Float("Float", messageBox.transform, Vector2.zero, 52f);
            message = UiKit.Label("Message", messageBox.transform, "", new Vector2(0, 2), new Vector2(820, 70), 42, TextAnchor.MiddleCenter, UiKit.Paper, true, true);

            powerBar = UiKit.Node("Power", panel, Vector2.zero, new Vector2(PowerW + 40, 78)).gameObject; powerRt = (RectTransform)powerBar.transform;
            UiKit.Box("Back", powerBar.transform, Vector2.zero, new Vector2(PowerW + 40, 78), UiKit.PanelSoft, 20f, true);
            powerFill = UiKit.Bar("Bar", powerBar.transform, new Vector2(0, -12), new Vector2(PowerW, 18), UiKit.Good, out powerFillImg);
            UiKit.Box("Over", powerFill.parent, new Vector2(PowerW * 0.45f, 0), new Vector2(PowerW * 0.1f, 18), new Color(0.92f, 0.27f, 0.2f, 0.4f), 9f);
            UiKit.Box("Under", powerFill.parent, new Vector2(-PowerW * (0.5f - FishingController.MinPower / 2f), 0), new Vector2(PowerW * FishingController.MinPower, 18), new Color(0.92f, 0.27f, 0.2f, 0.4f), 9f);
            UiKit.Label("Label", powerBar.transform, "Сила заброса", new Vector2(-PowerW / 2 + 90, 16), new Vector2(180, 30), 21, TextAnchor.MiddleLeft, UiKit.Dim);
            powerValue = UiKit.Label("Value", powerBar.transform, "", new Vector2(PowerW / 2 - 50, 16), new Vector2(100, 30), 22, TextAnchor.MiddleRight, UiKit.Brass, true);

            fightBars = UiKit.Node("FightBars", panel, Vector2.zero, new Vector2(FightW * 2 + 110, 78)).gameObject; fightRt = (RectTransform)fightBars.transform;
            UiKit.Box("Back", fightBars.transform, Vector2.zero, new Vector2(FightW * 2 + 110, 78), UiKit.PanelSoft, 20f, true);
            tensionFill = FightBar("Tension", new Vector2(-FightW / 2 - 25, 0), "Натяжение лески", UiKit.Brass, out tensionFillImg, out tensionValue);
            UiKit.Box("Danger", tensionFill.parent, new Vector2(FightW * 0.425f, 0), new Vector2(FightW * 0.15f, 16), new Color(0.92f, 0.27f, 0.2f, 0.4f), 8f);
            staminaFill = FightBar("Stamina", new Vector2(FightW / 2 + 25, 0), "Силы рыбы", UiKit.Blue, out _, out staminaValue);
            UiKit.Fish("Fish", fightBars.transform, new Vector2(FightW / 2 + 25 - FightW / 2 + 128, 16), 34f, UiKit.Blue);

            cardBox = UiKit.Tag("Card", panel, CardSpots[0], new Vector2(480, 260), 18f, false);
            card = cardBox.gameObject; cardShadow = (RectTransform)panel.Find("Card Shadow");
            cardFish = UiKit.Fish("Fish", card.transform, Vector2.zero, 64f, new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, 0.85f)).rectTransform;
            UiKit.Box("Head", card.transform, new Vector2(0, 0), new Vector2(10, 4), UiKit.Accent, 2f);
            cardTitle = UiKit.Title("Title", card.transform, "", Vector2.zero, new Vector2(460, 56), 40, TextAnchor.MiddleCenter, UiKit.Ink);
            cardBody = UiKit.Label("Body", card.transform, "", Vector2.zero, new Vector2(460, 150), 26, TextAnchor.UpperCenter, UiKit.Ink);
            messageBox.transform.SetAsLastSibling();
            powerBar.SetActive(false); fightBars.SetActive(false); card.SetActive(false); cardShadow.gameObject.SetActive(false); messageGroup.alpha = 0f;

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Fade"; Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(viewCamera.transform, false); q.transform.localPosition = new Vector3(0, 0, viewCamera.nearClipPlane + 0.02f); q.transform.localScale = Vector3.one * 0.5f;
            fadeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            fadeMat.SetFloat("_Surface", 1); fadeMat.SetFloat("_Blend", 0); fadeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            fadeMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); fadeMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            fadeMat.SetFloat("_ZWrite", 0); fadeMat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always); fadeMat.renderQueue = 4100;
            fadeMat.SetColor("_BaseColor", new Color(0, 0, 0, 0));
            q.GetComponent<MeshRenderer>().sharedMaterial = fadeMat;
        }

        RectTransform FightBar(string name, Vector2 pos, string label, Color color, out Image fill, out Text value)
        {
            var g = UiKit.Node(name, fightBars.transform, pos, new Vector2(FightW, 60));
            var f = UiKit.Bar("Bar", g, new Vector2(0, -12), new Vector2(FightW, 16), color, out fill);
            UiKit.Label("Label", g, label, new Vector2(-FightW / 2 + 95, 16), new Vector2(190, 30), 21, TextAnchor.MiddleLeft, UiKit.Dim);
            value = UiKit.Label("Value", g, "", new Vector2(FightW / 2 - 45, 16), new Vector2(90, 30), 22, TextAnchor.MiddleRight, UiKit.Brass, true);
            return f;
        }

        public void SetView(float yawDeg) => yaw = yawDeg;

        public void Hint(string s)
        {
            if (hint.text == s) return;
            hint.text = s;
            hintBox.gameObject.SetActive(!string.IsNullOrEmpty(s));
            hint.horizontalOverflow = HorizontalWrapMode.Overflow; float w = Mathf.Min(820f, hint.preferredWidth); hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            hint.rectTransform.sizeDelta = new Vector2(w, 80);
            float h = hint.preferredHeight;
            hint.rectTransform.sizeDelta = new Vector2(w, h);
            hintBox.rectTransform.sizeDelta = new Vector2(w + 52f, h + 26f);
            hintBox.rectTransform.anchoredPosition = new Vector2(colX, Top - (h + 26f) / 2f);
        }

        public void Message(string s, float seconds = 2.5f)
        {
            if (notebook) return;
            message.text = s; messageUntil = Time.time + seconds; messageShown = Time.time;
            message.fontSize = s.Length > 60 ? 27 : s.Length > 30 ? 32 : 40;
            message.horizontalOverflow = HorizontalWrapMode.Overflow; float w = Mathf.Min(760f, message.preferredWidth); message.horizontalOverflow = HorizontalWrapMode.Wrap;
            message.rectTransform.sizeDelta = new Vector2(w, 70); float h = Mathf.Max(56f, message.preferredHeight);
            message.rectTransform.sizeDelta = new Vector2(w, h); message.rectTransform.anchoredPosition = new Vector2(22f, 2f);
            messageBox.rectTransform.sizeDelta = new Vector2(w + 110f, h + 24f);
            messageBox.transform.Find("Line").GetComponent<RectTransform>().anchoredPosition = new Vector2(22f, -(h + 24f) / 2f + 2f);
            messageBox.transform.Find("Float").GetComponent<RectTransform>().anchoredPosition = new Vector2(-(w + 110f) / 2f + 32f, 0f);
        }

        public void Power(float v, bool visible)
        {
            powerBar.SetActive(visible); if (!visible) return;
            UiKit.SetFill(powerFill, PowerW, v);
            powerFillImg.color = v < FishingController.MinPower ? UiKit.Danger : v < 0.6f ? Color.Lerp(UiKit.Good, UiKit.Brass, v / 0.6f) : Color.Lerp(UiKit.Brass, UiKit.Danger, Mathf.InverseLerp(0.85f, 1f, v));
            powerValue.text = $"{Mathf.RoundToInt(Mathf.Clamp01(v) * 100)}%";
        }

        public void Fight(float tension, float stamina, bool visible)
        {
            fightBars.SetActive(visible); if (!visible) return;
            UiKit.SetFill(tensionFill, FightW, tension);
            tensionFillImg.color = Color.Lerp(UiKit.Brass, UiKit.Danger, Mathf.InverseLerp(0.6f, 0.95f, tension));
            UiKit.SetFill(staminaFill, FightW, stamina);
            tensionValue.text = $"{Mathf.RoundToInt(Mathf.Clamp01(tension) * 100)}%"; tensionValue.color = tension > 0.85f ? UiKit.Danger : UiKit.Brass;
            staminaValue.text = $"{Mathf.RoundToInt(Mathf.Clamp01(stamina) * 100)}%";
        }

        public void Results(string title, string body)
        {
            Card(null, null);
            Notebook(title, body ?? "");
        }

        public void Card(string title, string body)
        {
            bool big = title != null && body != null && body.Split('\n').Length > 4;
            if (notebook) Destroy(notebook);
            card.SetActive(title != null); cardShadow.gameObject.SetActive(title != null);
            if (title == null) return;
            cardTitle.text = title; cardBody.text = body;
            cardBig = big;
            float w = big ? 640f : 480f;
            cardBody.rectTransform.sizeDelta = new Vector2(w - 60f, 100f);
            float bh = cardBody.preferredHeight, h = 30f + 56f + 14f + bh + 30f;
            cardBox.rectTransform.sizeDelta = new Vector2(w, h);
            cardBox.rectTransform.anchoredPosition = big ? new Vector2(0, -20) : CardSpots[cardSpot];
            cardShadow.sizeDelta = new Vector2(w, h); cardShadow.anchoredPosition = cardBox.rectTransform.anchoredPosition + new Vector2(3f, -5f);
            cardFish.anchoredPosition = new Vector2(0, h / 2f - 34f);
            cardTitle.rectTransform.sizeDelta = new Vector2(w - 40f, 56f); cardTitle.rectTransform.anchoredPosition = new Vector2(0, h / 2f - 30f - 40f);
            var head = card.transform.Find("Head") as RectTransform; head.sizeDelta = new Vector2(90f, 4f); head.anchoredPosition = new Vector2(0, h / 2f - 30f - 72f);
            cardBody.rectTransform.sizeDelta = new Vector2(w - 60f, bh); cardBody.rectTransform.anchoredPosition = new Vector2(0, h / 2f - 30f - 86f - bh / 2f);
        }

        GameObject notebook;
        static readonly Color NbPaper = new Color(0.97f, 0.95f, 0.88f), NbRule = new Color(0.45f, 0.6f, 0.82f, 0.45f),
            NbMargin = new Color(0.86f, 0.3f, 0.28f, 0.65f), NbInk = new Color(0.12f, 0.2f, 0.48f), NbCover = new Color(0.22f, 0.15f, 0.1f),
            NbWire = new Color(0.72f, 0.74f, 0.77f);

        void Notebook(string title, string body)
        {
            if (notebook) Destroy(notebook);

            var rows = new List<(string a, string b, bool sub)>();
            var lines = body.Replace("\r", "").Split('\n');
            for (int k = 0; k < lines.Length; k++)
            {
                var ln = lines[k].Trim(); if (ln.Length == 0) continue;
                if (ln.StartsWith("—"))
                {
                    string next = k + 1 < lines.Length && lines[k + 1].Trim().StartsWith("—") ? lines[++k].Trim() : null;
                    rows.Add((ln, next, true));
                }
                else rows.Add((ln, null, false));
            }
            const float W = 640f, RuleH = 32f, TopPad = 92f, BottomPad = 24f;
            float H = TopPad + RuleH * rows.Count + BottomPad;
            var root = UiKit.Node("Notebook", panel, Vector2.zero, new Vector2(W, H));
            root.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            notebook = root.gameObject; cardBig = true;
            UiKit.Box("Shadow", root, new Vector2(5f, -9f), new Vector2(W + 14f, H + 10f), new Color(0f, 0f, 0f, 0.35f), 10f);
            UiKit.Box("Cover", root, new Vector2(4f, -5f), new Vector2(W + 12f, H + 8f), NbCover, 10f);
            UiKit.Box("Page", root, Vector2.zero, new Vector2(W, H), NbPaper, 5f);

            for (int r = 0; r <= rows.Count; r++)
                UiKit.Box("Rule", root, new Vector2(0f, H / 2f - TopPad - RuleH * r), new Vector2(W - 8f, 1.6f), NbRule, 0.8f);
            UiKit.Box("Margin", root, new Vector2(-W / 2f + 66f, -14f), new Vector2(2.2f, H - 28f), NbMargin, 1f);

            for (float x = -W / 2f + 34f; x <= W / 2f - 30f; x += 38f)
            {
                UiKit.Dot("Hole", root, new Vector2(x, H / 2f - 20f), 11f, new Color(0.12f, 0.1f, 0.08f));
                UiKit.Box("Wire", root, new Vector2(x + 2f, H / 2f - 6f), new Vector2(6f, 34f), NbWire, 3f);
            }

            var t = Write(root, title, new Vector2(-W / 2f + 80f, H / 2f - 58f), W - 110f, 30, true);
            t.resizeTextForBestFit = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x, 48f);
            UiKit.Box("Underline", root, new Vector2(-W / 2f + 80f + t.preferredWidth / 2f, H / 2f - 78f), new Vector2(t.preferredWidth + 10f, 2.4f), NbInk, 1f);

            float left = -W / 2f + 80f, full = W - left - W / 2f - 24f, col = (full - 16f) / 2f;
            for (int r = 0; r < rows.Count; r++)
            {
                float y = H / 2f - TopPad - RuleH * r - RuleH / 2f + 1f;
                var (a, b, sub) = rows[r];
                if (!sub) { Write(root, a, new Vector2(left, y), full, 21, false); continue; }
                Write(root, a.TrimStart('—', ' '), new Vector2(left + 8f, y), col - 8f, 20, false);
                if (b != null) Write(root, b.TrimStart('—', ' '), new Vector2(left + 8f + col + 16f, y), col - 8f, 20, false);
            }
            messageBox.transform.SetAsLastSibling();
            notebookH = H + 10f;
        }
        float notebookH;
        CanvasGroup photo; float photoAt;

        public void NotebookPhoto(Texture tex)
        {
            if (!notebook || !tex) return;
            var root = (RectTransform)notebook.transform; var size = root.sizeDelta;
            float pw = 230f, ph = pw * tex.height / Mathf.Max(1f, tex.width);

            var frame = UiKit.Node("Photo", root, new Vector2(size.x / 2f + (pw + 24f) / 2f - 16f, size.y / 2f - ph / 2f - 70f), new Vector2(pw + 24f, ph + 24f));
            frame.localRotation = Quaternion.Euler(0f, 0f, 6f);
            UiKit.Box("Shadow", frame, new Vector2(4f, -7f), new Vector2(pw + 24f, ph + 24f), new Color(0f, 0f, 0f, 0.35f), 4f);
            UiKit.Box("Border", frame, Vector2.zero, new Vector2(pw + 24f, ph + 24f), new Color(0.97f, 0.96f, 0.93f), 3f);
            var pic = UiKit.Node("Picture", frame, Vector2.zero, new Vector2(pw, ph)).gameObject.AddComponent<RawImage>();
            pic.texture = tex; pic.material = UiKit.Mat; pic.raycastTarget = false;

            UiKit.Box("Tape", frame, new Vector2(-(pw + 24f) / 2f + 14f, (ph + 24f) / 2f - 14f), new Vector2(92f, 26f), new Color(0.93f, 0.88f, 0.7f, 0.78f), 2f)
                .rectTransform.localRotation = Quaternion.Euler(0f, 0f, 40f);
            var cap = Write(frame, "Озеро облавлено подчистую!", new Vector2(-pw / 2f - 6f, -ph / 2f - 34f), pw + 40f, 22, true);
            cap.color = NbInk;
            photo = frame.gameObject.AddComponent<CanvasGroup>(); photo.alpha = 0f; photoAt = Time.time + 1f;
            messageBox.transform.SetAsLastSibling();
        }

        const float NotebookMinBottom = -245f;

        Text Write(Transform parent, string s, Vector2 leftMid, float w, int size, bool bold)
        {
            var rt = UiKit.Node("Entry", parent, Vector2.zero, new Vector2(w, 30f));
            rt.pivot = new Vector2(0f, 0.5f); rt.anchoredPosition = leftMid;
            var t = rt.gameObject.AddComponent<Text>(); t.font = UiKit.HandFont; t.material = UiKit.Mat; t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; t.alignment = TextAnchor.MiddleLeft; t.color = NbInk;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(11, size - 8); t.resizeTextMaxSize = size;
            t.text = s;
            return t;
        }

        public void FadeTo(float a) => fadeTarget = a;
        public bool Faded => fade > 0.97f;

        public void KeepClear(Vector3 a, Vector3 b) => clearSegs.Add((a, b));
        public void KeepClear(Bounds b) => clearBoxes.Add(b);

        void Arrange(float w, float bottom)
        {
            if (handRenderers == null)
            {
                var list = new List<SkinnedMeshRenderer>();
                foreach (var h in FindObjectsByType<HandRig>(FindObjectsSortMode.None)) list.AddRange(h.GetComponentsInChildren<SkinnedMeshRenderer>());
                handRenderers = list.ToArray();
            }
            foreach (var r in handRenderers)
                if (r && r.enabled && r.gameObject.activeInHierarchy)
                    foreach (var bone in r.bones) if (bone) clearBoxes.Add(new Bounds(bone.position, Vector3.one * 0.07f));
            Project();
            const float M = 28f;
            bool Free(Rect r)
            {
                r = new Rect(r.xMin - M, r.yMin - M, r.width + 2f * M, r.height + 2f * M);
                foreach (var b in boxesPx) if (b.Overlaps(r)) return false;
                foreach (var (a, b) in segsPx) if (SegHitsRect(a, b, r)) return false;
                return true;
            }
            Rect Col(float x) => new Rect(x - w / 2f, bottom, w, Top - bottom);
            if (w > 0f)
            {
                float best = colTarget; bool found = Free(Col(colTarget));
                if (!found)
                    for (int i = 1; i <= 9 && !found; i++)
                        foreach (float x in new[] { -60f * i, 60f * i })
                            if (Free(Col(x))) { best = x; found = true; break; }
                if (found) colTarget = best;

                centreFreeFor = colTarget != 0f && Free(Col(0f)) ? centreFreeFor + Time.deltaTime : 0f;
                if (centreFreeFor > 0.8f) { colTarget = 0f; centreFreeFor = 0f; }
            }
            colX = fade > 0.5f ? colTarget : Mathf.SmoothDamp(colX, colTarget, ref colVel, 0.18f);
            if (card.activeSelf && !cardBig)
            {
                var cs = cardBox.rectTransform.sizeDelta; var column = w > 0f ? Col(colTarget) : new Rect(0, 0, 0, 0);
                Rect CardRect(int i) => new Rect(CardSpots[i].x - cs.x / 2f, CardSpots[i].y - cs.y / 2f, cs.x, cs.y);
                bool CardFree(int i) => Free(CardRect(i)) && !(w > 0f && CardRect(i).Overlaps(column));
                if (!CardFree(cardSpot))
                    for (int i = 0; i < CardSpots.Length; i++) if (CardFree(i)) { cardSpot = i; break; }
                if (cardBox.rectTransform.anchoredPosition != CardSpots[cardSpot])
                {
                    cardBox.rectTransform.anchoredPosition = CardSpots[cardSpot];
                    cardShadow.anchoredPosition = CardSpots[cardSpot] + new Vector2(3f, -5f);
                }
            }
            clearSegs.Clear(); clearBoxes.Clear();
        }

        void Project()
        {
            segsPx.Clear(); boxesPx.Clear();
            var eye = viewCamera.transform.position; var n = panel.forward; float plane = Vector3.Dot(panel.position - eye, n);
            bool On(Vector3 p, out Vector2 px)
            {
                px = default; var d = p - eye; float dn = Vector3.Dot(d, n);
                if (dn < 0.02f || dn >= plane) return false;
                var hit = eye + d * (plane / dn); var l = panel.InverseTransformPoint(hit); px = new Vector2(l.x, l.y); return true;
            }
            foreach (var (a, b) in clearSegs)
            {
                const int N = 24; bool had = false; Vector2 prev = default;
                for (int i = 0; i <= N; i++)
                {
                    bool ok = On(Vector3.Lerp(a, b, i / (float)N), out var px);
                    if (ok && had) segsPx.Add((prev, px));
                    had = ok; prev = px;
                }
            }
            foreach (var bx in clearBoxes)
            {
                bool any = false; Vector2 mn = Vector2.positiveInfinity, mx = Vector2.negativeInfinity;
                for (int i = 0; i < 8; i++)
                {
                    var c = bx.center + Vector3.Scale(bx.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    if (!On(c, out var px)) continue;
                    any = true; mn = Vector2.Min(mn, px); mx = Vector2.Max(mx, px);
                }
                if (any) boxesPx.Add(Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y));
            }
        }

        static bool SegHitsRect(Vector2 a, Vector2 b, Rect r)
        {
            float t0 = 0f, t1 = 1f, dx = b.x - a.x, dy = b.y - a.y;
            bool Clip(float p, float q)
            {
                if (Mathf.Approximately(p, 0f)) return q >= 0f;
                float t = q / p;
                if (p < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
                return true;
            }
            return Clip(-dx, a.x - r.xMin) && Clip(dx, r.xMax - a.x) && Clip(-dy, a.y - r.yMin) && Clip(dy, r.yMax - a.y);
        }

        void LateUpdate()
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            panel.localPosition = rot * new Vector3(0, -drop, distance);
            panel.localRotation = rot * Quaternion.Euler(3f, 0, 0);

            float a = Time.time < messageUntil ? Mathf.Clamp01((Time.time - messageShown) / 0.15f) : Mathf.Clamp01(1f - (Time.time - messageUntil) / 0.35f);
            messageGroup.alpha = string.IsNullOrEmpty(message.text) || notebook ? 0f : a;

            var hb = hintBox.rectTransform; float y = hintBox.gameObject.activeSelf ? hb.anchoredPosition.y - hb.sizeDelta.y / 2f - Gap : Top;
            float w = hintBox.gameObject.activeSelf ? hb.sizeDelta.x : 0f;
            foreach (var rt in new[] { powerRt, fightRt })
                if (rt.gameObject.activeSelf) { rt.anchoredPosition = new Vector2(colX, y - rt.sizeDelta.y / 2f); y -= rt.sizeDelta.y + Gap; w = Mathf.Max(w, rt.sizeDelta.x); }
            var mb = messageBox.rectTransform; mb.anchoredPosition = new Vector2(colX, y - mb.sizeDelta.y / 2f);
            if (messageGroup.alpha > 0f) { y -= mb.sizeDelta.y; w = Mathf.Max(w, mb.sizeDelta.x); } else y += Gap;
            if (notebook)
            {
                var nr = (RectTransform)notebook.transform; y -= Gap;
                float k = Mathf.Clamp((y - NotebookMinBottom) / notebookH, 0.5f, 1f);
                nr.localScale = Vector3.one * k;
                nr.anchoredPosition = new Vector2(colX, y - notebookH * k / 2f);
                y -= notebookH * k; w = Mathf.Max(w, (nr.sizeDelta.x + (photo ? 420f : 20f)) * k);
            }
            hb.anchoredPosition = new Vector2(colX, hb.anchoredPosition.y);
            Arrange(w, y);
            if (a <= 0f && Time.time > messageUntil) message.text = "";
            if (photo)
            {
                float pk = Mathf.Clamp01((Time.time - photoAt) / 0.5f); photo.alpha = pk;
                photo.transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, pk * pk * (3f - 2f * pk));
            }
            fade = Mathf.MoveTowards(fade, fadeTarget, Time.unscaledDeltaTime / (fadeTarget > fade ? 0.28f : 0.4f));
            fadeMat.SetColor("_BaseColor", new Color(0, 0, 0, fade * fade * (3f - 2f * fade)));
        }
    }
}
