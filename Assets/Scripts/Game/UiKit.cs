using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeedForFish
{
    public static class UiKit
    {
        public static readonly Color Panel = new Color(0.05f, 0.085f, 0.075f, 0.94f);
        public static readonly Color PanelSoft = new Color(0.05f, 0.085f, 0.075f, 0.78f);
        public static readonly Color Rim = new Color(0.78f, 0.66f, 0.45f, 0.55f);
        public static readonly Color Track = new Color(0.95f, 0.91f, 0.8f, 0.12f);
        public static readonly Color Accent = new Color(0.94f, 0.36f, 0.2f);
        public static readonly Color Brass = new Color(0.93f, 0.77f, 0.45f);
        public static readonly Color Paper = new Color(0.94f, 0.9f, 0.8f);
        public static readonly Color Ink = new Color(0.17f, 0.14f, 0.1f);
        public static readonly Color InkDim = new Color(0.4f, 0.35f, 0.28f);
        public static readonly Color Text = new Color(0.95f, 0.93f, 0.86f);
        public static readonly Color Dim = new Color(0.66f, 0.7f, 0.62f);
        public static readonly Color Good = new Color(0.55f, 0.78f, 0.38f);
        public static readonly Color Blue = new Color(0.4f, 0.68f, 0.82f);
        public static readonly Color Danger = new Color(0.92f, 0.27f, 0.2f);

        static Font font, titleFont, handFont; static Material mat; static Sprite round, rim, disc, gloss, stitch, bobber, fish;
        static readonly Dictionary<long, Texture2D> charts = new Dictionary<long, Texture2D>();
        public static Font Font => font ? font : (font = OsFont("Segoe UI", "Arial"));
        public static Font TitleFont => titleFont ? titleFont : (titleFont = OsFont("Georgia", "Cambria", "Segoe UI"));

        public static Font HandFont => handFont ? handFont : (handFont = OsFont("Segoe Print", "Segoe Script", "Comic Sans MS", "Georgia"));
        static Font OsFont(params string[] names)
        {
            Font f = null;
            try { f = Font.CreateDynamicFontFromOSFont(names, 32); } catch { f = null; }
            return f ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static Material Mat
        {
            get
            {
                if (mat) return mat;
                mat = new Material(Shader.Find("UI/Default")) { renderQueue = 4050 };
                return mat;
            }
        }

        const int S = 64, R = 24;
        static float Cover(float d) => Mathf.Clamp01(0.5f - d);

        static Texture2D Tex(int w, int h, System.Func<float, float, Color> px, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = wrap };
            var c = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[y * w + x] = px(x + 0.5f, y + 0.5f);
            t.SetPixels32(c); t.Apply(); return t;
        }
        static float RoundBox(float x, float y, float w, float h, float r)
        {
            float qx = Mathf.Abs(x - w / 2f) - (w / 2f - r), qy = Mathf.Abs(y - h / 2f) - (h / 2f - r);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }
        static Sprite Sliced(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(R + 2, R + 2, R + 2, R + 2));

        static Sprite Round => round ? round : (round = Sliced(Tex(S, S, (x, y) => new Color(1, 1, 1, Cover(RoundBox(x, y, S, S, R))))));
        static Sprite RimSprite => rim ? rim : (rim = Sliced(Tex(S, S, (x, y) => { float d = RoundBox(x, y, S, S, R); return new Color(1, 1, 1, Cover(d) * Cover(-d - 2.5f)); })));
        static Sprite Gloss => gloss ? gloss : (gloss = Sliced(Tex(S, S, (x, y) => { float k = Mathf.Lerp(0.8f, 1f, y / S); return new Color(k, k, k, Cover(RoundBox(x, y, S, S, R))); })));
        public static Sprite Disc => disc ? disc : (disc = MakeDisc());
        static Sprite MakeDisc()
        {
            var t = Tex(S, S, (x, y) => new Color(1, 1, 1, Cover(Vector2.Distance(new Vector2(x, y), new Vector2(S / 2f, S / 2f)) - (S / 2f - 1f))));
            return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite StitchSprite => stitch ? stitch : (stitch = Sliced(Tex(S, S, (x, y) =>
        {
            float d = RoundBox(x, y, S, S, R);
            float along = Mathf.Abs(x - S / 2f) < S / 2f - R ? x : Mathf.Abs(y - S / 2f) < S / 2f - R ? y : Mathf.Atan2(y - S / 2f, x - S / 2f) * R;
            float dash = Mathf.Repeat(along, 8f) < 4.5f ? 1f : 0f;
            return new Color(1, 1, 1, Cover(Mathf.Abs(d + 1.2f) - 0.9f) * dash);
        })));

        public static Sprite Bobber => bobber ? bobber : (bobber = Sprite.Create(Tex(64, 128, (x, y) =>
        {
            var red = new Color(0.9f, 0.22f, 0.14f); var white = new Color(0.97f, 0.95f, 0.9f); var dark = new Color(0.12f, 0.1f, 0.08f);
            float body = (new Vector2((x - 32f) / 22f, (y - 60f) / 34f).magnitude - 1f) * 22f;
            float antenna = Mathf.Max(Mathf.Abs(x - 32f) - 2.2f, Mathf.Abs(y - 106f) - 18f);
            float keel = Mathf.Max(Mathf.Abs(x - 32f) - 1.8f, Mathf.Abs(y - 19f) - 10f);
            Color c = y > 63f ? red : y < 57f ? white : dark;
            float a = Cover(body);
            if (a < 1f && Cover(antenna) > 0f) { c = y > 112f ? red : dark; a = Mathf.Max(a, Cover(antenna)); }
            if (a < 1f && Cover(keel) > 0f) { c = dark; a = Mathf.Max(a, Cover(keel)); }
            float shade = Mathf.Lerp(0.78f, 1f, Mathf.Clamp01(1f - Mathf.Abs(x - 26f) / 26f));
            return new Color(c.r * shade, c.g * shade, c.b * shade, a);
        }), new Rect(0, 0, 64, 128), new Vector2(0.5f, 0.5f), 100f));

        public static Sprite FishSprite => fish ? fish : (fish = Sprite.Create(Tex(128, 64, (x, y) =>
        {
            float body = (new Vector2((x - 70f) / 46f, (y - 32f) / 19f).magnitude - 1f) * 19f;
            float tx = x - 12f, half = 4f + tx * 0.75f;
            float tail = Mathf.Max(Mathf.Max(-tx, tx - 22f), Mathf.Abs(y - 32f) - half);
            tail = Mathf.Max(tail, -(Mathf.Abs(y - 32f) - (12f - tx * 0.55f)));
            float fin = Mathf.Max(Mathf.Abs(x - 66f) - 10f + (y - 50f) * 0.8f, Mathf.Max(48f - y, y - 58f));
            float eye = Vector2.Distance(new Vector2(x, y), new Vector2(98f, 36f)) - 3.6f;
            float d = Mathf.Min(body, Mathf.Min(tail, fin));
            return new Color(1, 1, 1, Cover(d) * Mathf.Clamp01(eye + 0.5f));
        }), new Rect(0, 0, 128, 64), new Vector2(0.5f, 0.5f), 100f));

        static Texture2D Chart(int w, int h, float radius)
        {
            long key = ((long)w << 20) | (long)h;
            if (charts.TryGetValue(key, out var have) && have) return have;
            int tw = Mathf.Max(8, w / 4), th = Mathf.Max(8, h / 4); float r = radius / 4f;
            const float sc = 0.012f, levels = 9f;
            float F(float x, float y) => Mathf.PerlinNoise(x * sc + 13.1f, y * sc + 7.7f) * 0.7f + Mathf.PerlinNoise(x * sc * 2.3f + 3.3f, y * sc * 2.3f + 21f) * 0.3f;
            var t = Tex(tw, th, (x, y) =>
            {
                float f = F(x, y) * levels, gx = (F(x + 1, y) - F(x - 1, y)) * 0.5f * levels, gy = (F(x, y + 1) - F(x, y - 1)) * 0.5f * levels;
                float dl = Mathf.Abs(Mathf.Repeat(f + 0.5f, 1f) - 0.5f) / Mathf.Max(new Vector2(gx, gy).magnitude, 1e-4f);
                bool major = Mathf.RoundToInt(f) % 5 == 0;
                float a = Mathf.Clamp01((major ? 1.3f : 0.9f) - dl) * (major ? 1f : 0.6f);
                float edge = -RoundBox(x, y, tw, th, r);
                return new Color(1, 1, 1, a * Mathf.Clamp01((edge - 3f) / 9f));
            });
            charts[key] = t; return t;
        }

        public static RectTransform Node(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.sizeDelta = size; rt.anchoredPosition = pos; return rt;
        }

        static RectTransform Fit(RectTransform r, float inset)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.one * inset; r.offsetMax = -Vector2.one * inset; return r;
        }

        public static Image Box(string name, Transform parent, Vector2 pos, Vector2 size, Color color, float radius = 18f, bool withRim = false, bool glossy = false)
        {
            var rt = Node(name, parent, pos, size);
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = glossy ? Gloss : Round; img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = R / Mathf.Max(1f, radius); img.color = color; img.material = Mat; img.raycastTarget = false;
            if (withRim)
            {
                var ri = Fit(Node("Rim", rt, Vector2.zero, Vector2.zero), 0f).gameObject.AddComponent<Image>(); ri.sprite = RimSprite; ri.type = Image.Type.Sliced;
                ri.pixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier; ri.color = Rim; ri.material = Mat; ri.raycastTarget = false;
            }
            return img;
        }

        public static Image Sheet(string name, Transform parent, Vector2 pos, Vector2 size, float radius = 34f, Color? color = null)
        {
            Box(name + " Shadow", parent, pos + new Vector2(0, -8), size + new Vector2(24, 24), new Color(0, 0, 0, 0.35f), radius + 6f);
            var b = Box(name, parent, pos, size, color ?? Panel, radius, true);
            var chart = Fit(Node("Chart", b.transform, Vector2.zero, Vector2.zero), 0f).gameObject.AddComponent<RawImage>();
            chart.texture = Chart((int)size.x, (int)size.y, radius); chart.color = new Color(0.75f, 0.9f, 0.85f, 0.07f); chart.material = Mat; chart.raycastTarget = false;
            Stitch(b.transform, 11f, radius - 9f);
            return b;
        }

        public static Image Stitch(Transform panel, float inset, float radius, Color? color = null)
        {
            var s = Fit(Node("Stitch", panel, Vector2.zero, Vector2.zero), inset).gameObject.AddComponent<Image>();
            s.sprite = StitchSprite; s.type = Image.Type.Tiled; s.pixelsPerUnitMultiplier = R / Mathf.Max(1f, radius);
            s.color = color ?? new Color(Rim.r, Rim.g, Rim.b, 0.32f); s.material = Mat; s.raycastTarget = false; return s;
        }

        public static Image Tag(string name, Transform parent, Vector2 pos, Vector2 size, float radius = 16f, bool hole = true)
        {
            Box(name + " Shadow", parent, pos + new Vector2(3, -5), size, new Color(0, 0, 0, 0.3f), radius);
            var b = Box(name, parent, pos, size, Paper, radius, false, true);
            Stitch(b.transform, 7f, Mathf.Max(4f, radius - 6f), new Color(Ink.r, Ink.g, Ink.b, 0.18f));
            if (hole)
            {
                Dot("Hole Ring", b.transform, new Vector2(-size.x / 2f + 22f, 0f), 18f, new Color(0.75f, 0.68f, 0.55f));
                Dot("Hole", b.transform, new Vector2(-size.x / 2f + 22f, 0f), 11f, new Color(0.05f, 0.08f, 0.07f));
            }
            return b;
        }

        public static Image Dot(string name, Transform parent, Vector2 pos, float d, Color color)
        {
            var rt = Node(name, parent, pos, new Vector2(d, d));
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = Disc; img.color = color; img.material = Mat; img.raycastTarget = false; return img;
        }

        public static Image Float(string name, Transform parent, Vector2 pos, float height)
        {
            var rt = Node(name, parent, pos, new Vector2(height * 0.5f, height));
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = Bobber; img.color = Color.white; img.material = Mat; img.raycastTarget = false; return img;
        }

        public static Image Fish(string name, Transform parent, Vector2 pos, float length, Color color, bool flip = false)
        {
            var rt = Node(name, parent, pos, new Vector2(length, length * 0.5f)); if (flip) rt.localScale = new Vector3(-1f, 1f, 1f);
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = FishSprite; img.color = color; img.material = Mat; img.raycastTarget = false; return img;
        }

        public static void LineRule(Transform parent, float y, float width, float floatX = 0f, Color? line = null)
        {
            Box("Line", parent, new Vector2(0, y), new Vector2(width, 2f), line ?? new Color(Text.r, Text.g, Text.b, 0.22f), 1f);
            Float("Float", parent, new Vector2(floatX, y + 6f), 34f);
        }

        public static Text Label(string name, Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color, bool bold = false, bool title = false)
        {
            var rt = Node(name, parent, pos, size);
            var t = rt.gameObject.AddComponent<Text>(); t.font = title ? TitleFont : Font; t.material = Mat; t.fontSize = fontSize; t.alignment = align; t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = 1.08f; t.text = text;
            return t;
        }

        public static Text Title(string name, Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color) =>
            Label(name, parent, text, pos, size, fontSize, align, color, true, true);

        public static float Chip(Transform parent, string key, Vector2 leftCentre, int fontSize = 22, bool accent = false)
        {
            var probe = Label("Probe", parent, key, Vector2.zero, new Vector2(1000, 40), fontSize, TextAnchor.MiddleCenter, Color.white, true);
            probe.horizontalOverflow = HorizontalWrapMode.Overflow;
            float w = probe.preferredWidth + fontSize * 1.0f; Object.DestroyImmediate(probe.gameObject);
            float h = fontSize * 1.5f;
            var box = Box("Key " + key, parent, leftCentre + new Vector2(w / 2f, 0), new Vector2(w, h), accent ? Accent : Paper, h * 0.22f, false, true);
            Box("Edge", box.transform, new Vector2(0, -h / 2f + 1.5f), new Vector2(w - h * 0.3f, 3f), new Color(0, 0, 0, 0.18f), 1.5f);
            Label("Text", box.transform, key, new Vector2(0, 1), new Vector2(w, h), fontSize, TextAnchor.MiddleCenter, accent ? Paper : Ink, true);
            return w;
        }

        public static void Hints(Transform parent, float y, params (string key, string what)[] items)
        {
            var row = Node("Hints", parent, new Vector2(0, y), new Vector2(10, 40));
            float x = 0f; const int fs = 21;
            foreach (var (key, what) in items)
            {
                x += Chip(row, key, new Vector2(x, 0), fs) + 8f;
                var l = Label("What", row, what, Vector2.zero, new Vector2(400, 34), fs, TextAnchor.MiddleLeft, Dim);
                l.horizontalOverflow = HorizontalWrapMode.Overflow; float w = l.preferredWidth;
                l.rectTransform.sizeDelta = new Vector2(w, 34); l.rectTransform.anchoredPosition = new Vector2(x + w / 2f, 0);
                x += w + 26f;
            }
            foreach (RectTransform c in row) c.anchoredPosition -= new Vector2((x - 26f) / 2f, 0);
        }

        public static RectTransform Bar(string name, Transform parent, Vector2 pos, Vector2 size, Color fill, out Image fillImage, float radius = -1f)
        {
            if (radius < 0f) radius = size.y / 2f;
            var track = Box(name, parent, pos, size, new Color(0f, 0f, 0f, 0.35f), radius, true);
            fillImage = Box("Fill", track.transform, Vector2.zero, size, fill, radius, false, true);
            var f = fillImage.rectTransform; f.anchorMin = f.anchorMax = new Vector2(0, 0.5f); f.pivot = new Vector2(0, 0.5f); f.anchoredPosition = Vector2.zero;
            return f;
        }

        public static void SetFill(RectTransform fill, float full, float v)
        {
            float h = fill.sizeDelta.y; float w = Mathf.Clamp01(v) * full;
            fill.sizeDelta = new Vector2(w < 1f ? 0f : Mathf.Max(h, w), h);
            fill.gameObject.SetActive(w >= 1f);
        }
    }
}
