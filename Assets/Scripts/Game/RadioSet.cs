using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NeedForFish
{
    public class RadioSet : MonoBehaviour
    {
        public bool on; public float volume = 0.6f;
        public const float Freq = 101.7f; const string StationName = "МОЯ МУЗЫКА";
        static readonly string[] Exts = { ".mp3", ".ogg", ".wav", ".aif", ".aiff" };

        readonly List<string> files = new List<string>();
        int track, clipTrack = -1; float offset = -1f, leftAt; AudioClip clip; bool loading, started, wasOn;

        public int Count => files.Count;
        public bool UserMusic => files.Count > 0;

        public int Started { get; private set; }
        public string Folder => Path.Combine(Application.streamingAssetsPath, "Radio");

        const int Rate = 22050;
        volatile float volNow, hissNow; volatile bool onNow;
        uint noiseSeed = 22222; float lp1, lp2, hp, hpIn;
        float hiss, titleT; public float OutRms { get; private set; }
        AudioSource src, music;
        readonly float[] spec = new float[512], outBuf = new float[256]; readonly float[] bands = new float[14];

        Transform knob; Quaternion knob0; Vector3 knobAxis;
        readonly Transform[] buttons = new Transform[4]; readonly Vector3[] button0 = new Vector3[4]; readonly float[] pressT = new float[4];
        Vector3 inward;
        Text freqText, nameText, volText; Image backlight, volFill, volBack; readonly Image[] eq = new Image[14];

        void Awake()
        {
            Transform F(string n) { foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
            var front = F("HU_Front"); var screen = F("HU_Screen"); knob = F("HU_Knob");
            string[] bn = { "HU_Btn_Power", "HU_Btn_Prev", "HU_Btn_Play", "HU_Btn_Next" };
            for (int i = 0; i < 4; i++) { buttons[i] = F(bn[i]); if (buttons[i]) button0[i] = buttons[i].localPosition; }
            var body = GetComponent<Renderer>() ? GetComponent<Renderer>() : GetComponentInChildren<Renderer>();
            var outward = front && body ? (front.position - body.bounds.center).normalized : -transform.forward;
            if (screen && screen.GetComponent<MeshFilter>())
            {
                var e = screen.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
                var ax = e.x < e.y && e.x < e.z ? Vector3.right : e.y < e.z ? Vector3.up : Vector3.forward;
                var n = screen.TransformDirection(ax).normalized;
                outward = Vector3.Dot(n, outward) < 0f ? -n : n;
            }
            inward = -outward;
            if (knob) { knob0 = knob.localRotation; knobAxis = knob.parent.InverseTransformDirection(outward); }
            if (screen) BuildScreen(screen, outward);
            ScanFolder();
            on = false; wasOn = false;

            src = GetComponent<AudioSource>(); if (!src) src = gameObject.AddComponent<AudioSource>();
            src.clip = AudioClip.Create("RadioHiss", Rate, 1, Rate, true, OnRead);
            Spatial(src); src.loop = true; src.Play();
            var mg = new GameObject("RadioMusic"); mg.transform.SetParent(transform, false);
            music = mg.AddComponent<AudioSource>(); Spatial(music); music.playOnAwake = false;
            mg.AddComponent<AudioHighPassFilter>().cutoffFrequency = 90f;
            mg.AddComponent<AudioLowPassFilter>().cutoffFrequency = 9000f;
        }

        static void Spatial(AudioSource s) { s.spatialBlend = 0.85f; s.minDistance = 0.8f; s.maxDistance = 15f; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0f; }

        void ScanFolder()
        {
            if (Directory.Exists(Folder))
                foreach (var f in Directory.GetFiles(Folder, "*", SearchOption.AllDirectories))
                    if (System.Array.IndexOf(Exts, Path.GetExtension(f).ToLowerInvariant()) >= 0) files.Add(f);
            for (int i = files.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (files[i], files[j]) = (files[j], files[i]); }
            Debug.Log($"NFF radio: FM {Freq:0.0}, {files.Count} track(s) from {Folder}");
        }

        public void TogglePower() { on = !on; Press(0); if (on) hiss = 0.5f; }
        public void Next() { Press(3); if (on) Skip(1); }
        public void Prev() { Press(1); if (on) Skip(-1); }

        public void NextTrack() { Press(2); if (on) Skip(1); }
        public void Volume(float delta) { volume = Mathf.Clamp01(volume + delta); }
        public string Track => files.Count > 0 ? Path.GetFileNameWithoutExtension(files[track]) : null;
        public string Label => !on ? "Радио выключено"
            : files.Count == 0 ? $"FM {Freq:0.0} — нет треков\nПоложи песни в StreamingAssets/Radio"
            : $"FM {Freq:0.0} — {StationName}" + (Track != null && !loading ? $"\n{Track}" : "");
        void Press(int i) { pressT[i] = 0.18f; Sfx.At("button_press", buttons[i] ? buttons[i].position : transform.position, 0.5f, 6f); }

        void Skip(int dir)
        {
            if (files.Count == 0) return;
            track = (track + dir + files.Count) % files.Count; offset = 0f;
            music.Stop(); started = false; hiss = Mathf.Max(hiss, 0.15f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            hiss = Mathf.Max(0f, hiss - dt);
            UpdateMusic();
            if (!on) OutRms = 0f;
            volNow = volume * GameSettings.Music; onNow = on; hissNow = loading ? Mathf.Max(hiss, 0.25f) : hiss;
            if (files.Count == 0) hissNow = 0f;
            if (knob) knob.localRotation = Quaternion.AngleAxis(volume * 270f, knobAxis) * knob0;
            for (int i = 0; i < 4; i++)
                if (buttons[i])
                {
                    pressT[i] = Mathf.Max(0f, pressT[i] - dt);
                    float depth = Mathf.Sin(Mathf.Clamp01(pressT[i] / 0.18f) * Mathf.PI) * 0.003f;
                    buttons[i].localPosition = button0[i] + buttons[i].parent.InverseTransformDirection(inward) * depth;
                }
            UpdateScreen(dt);
        }

        void UpdateMusic()
        {
            if (on != wasOn)
            {
                if (!on) { if (started && clipTrack == track) offset = music.time; leftAt = Time.time; music.Stop(); }
                else if (offset >= 0f) offset += Time.time - leftAt;
                wasOn = on; started = false;
            }
            if (!on || files.Count == 0) return;
            if (clipTrack != track || !clip)
            {
                if (!loading) StartCoroutine(Load(track));
                return;
            }
            if (!started)
            {
                float len0 = clip.length;
                if (offset < 0f) offset = Random.Range(0f, 0.4f) * len0;
                if (offset >= len0 - 0.5f) { track = (track + 1) % files.Count; offset = 0f; return; }
                music.clip = clip; music.time = offset; music.Play(); started = true; titleT = 5f; Started++;
                Debug.Log($"NFF radio: plays \"{Track}\" from {offset:0.0} s of {len0:0.0} s");
            }
            else if (!music.isPlaying)
            { track = (track + 1) % files.Count; offset = 0f; started = false; return; }
            music.volume = volume * GameSettings.Music * Mathf.Clamp01(1f - hiss / 0.5f);
        }

        IEnumerator Load(int i)
        {
            loading = true;
            var path = files[i];
            var type = Path.GetExtension(path).ToLowerInvariant() switch
            { ".mp3" => AudioType.MPEG, ".ogg" => AudioType.OGGVORBIS, ".wav" => AudioType.WAV, _ => AudioType.AIFF };
            using (var req = UnityWebRequestMultimedia.GetAudioClip(new System.Uri(path).AbsoluteUri, type))
            {
                ((DownloadHandlerAudioClip)req.downloadHandler).compressed = true;
                yield return req.SendWebRequest();
                AudioClip c = null;
                if (req.result == UnityWebRequest.Result.Success) c = DownloadHandlerAudioClip.GetContent(req);
                while (c && c.loadState == AudioDataLoadState.Loading) yield return null;
                if (!c || c.loadState != AudioDataLoadState.Loaded || c.length < 0.5f)
                {
                    Debug.LogWarning($"NFF radio: cannot play {path}: {req.error}");
                    files.RemoveAt(i); loading = false; if (clipTrack > i) clipTrack--;
                    if (files.Count > 0) { track %= files.Count; offset = 0f; }
                    yield break;
                }
                if (clip && clip != c) { if (music.clip == clip) { music.Stop(); music.clip = null; } Destroy(clip); }
                c.name = Path.GetFileNameWithoutExtension(path);
                clip = c; clipTrack = i;
            }
            loading = false;
        }

        void BuildScreen(Transform screen, Vector3 outward)
        {
            var mf = screen.GetComponent<MeshFilter>();
            var lb = mf ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, new Vector3(0.11f, 0f, 0.034f));
            var c = screen.TransformPoint(lb.center);
            var up = Vector3.ProjectOnPlane(Vector3.up, outward).normalized;
            var right = Vector3.Cross(up, outward).normalized;

            float w = 0f, h = 0f;
            foreach (var sx in new[] { -1f, 1f }) foreach (var sy in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f })
            {
                var p = screen.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3(sx, sy, sz))) - c;
                w = Mathf.Max(w, Mathf.Abs(Vector3.Dot(p, right)) * 2f); h = Mathf.Max(h, Mathf.Abs(Vector3.Dot(p, up)) * 2f);
            }
            var go = new GameObject("HU_Canvas", typeof(Canvas)); go.transform.SetParent(screen, true);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(440, 440 * h / Mathf.Max(w, 1e-4f));
            go.transform.SetPositionAndRotation(c + outward * 0.0008f, Quaternion.LookRotation(-outward, up));
            float s = w / 440f; var ls = go.transform.parent.lossyScale;
            go.transform.localScale = new Vector3(s / ls.x, s / ls.y, s / ls.z);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var mat = new Material(Shader.Find("UI/Default"));
            Image Img(string n, Vector2 pos, Vector2 size, Color col, Transform parent = null)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Image)); g.transform.SetParent(parent ? parent : go.transform, false);
                var r = (RectTransform)g.transform; r.anchoredPosition = pos; r.sizeDelta = size;
                var im = g.GetComponent<Image>(); im.color = col; im.material = mat; return im;
            }
            Text Txt(string n, Vector2 pos, Vector2 size, int fs, TextAnchor a)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Text)); g.transform.SetParent(go.transform, false);
                var r = (RectTransform)g.transform; r.anchoredPosition = pos; r.sizeDelta = size;
                var t = g.GetComponent<Text>(); t.font = font; t.fontSize = fs; t.alignment = a; t.color = new Color(0.75f, 0.95f, 1f); t.material = mat;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
            }
            float H = rt.sizeDelta.y;
            backlight = Img("Backlight", Vector2.zero, rt.sizeDelta, new Color(0.04f, 0.2f, 0.28f));

            freqText = Txt("Freq", new Vector2(-75, H * 0.24f), new Vector2(270, H * 0.46f), Mathf.RoundToInt(H * 0.36f), TextAnchor.MiddleLeft);
            nameText = Txt("Name", new Vector2(-75, -H * 0.24f), new Vector2(270, H * 0.42f), Mathf.RoundToInt(H * 0.26f), TextAnchor.MiddleLeft);
            volText = Txt("Vol", new Vector2(160, H * 0.33f), new Vector2(110, H * 0.26f), Mathf.RoundToInt(H * 0.16f), TextAnchor.MiddleCenter);
            volBack = Img("VolBack", new Vector2(160, H * 0.12f), new Vector2(100, 10), new Color(0.1f, 0.3f, 0.4f));
            volFill = Img("VolFill", Vector2.zero, new Vector2(100, 10), new Color(0.75f, 0.95f, 1f), volBack.transform);
            var vr = volFill.rectTransform; vr.anchorMin = vr.anchorMax = new Vector2(0, 0.5f); vr.pivot = new Vector2(0, 0.5f); vr.anchoredPosition = Vector2.zero;
            for (int i = 0; i < eq.Length; i++)
            {
                eq[i] = Img("Eq" + i, new Vector2(108 + i * 8, -H * 0.42f), new Vector2(5, 4), new Color(0.55f, 0.9f, 1f));
                eq[i].rectTransform.pivot = new Vector2(0.5f, 0f);
            }
        }

        void UpdateScreen(float dt)
        {
            if (!backlight) return;
            bool searching = hissNow > 0.05f;
            backlight.color = on ? new Color(0.04f, 0.2f, 0.28f) : new Color(0.01f, 0.015f, 0.02f);
            freqText.text = on ? $"FM {Freq:0.0}" : "";

            titleT -= dt; if (titleT < -6f) titleT = 4f;
            string row = files.Count == 0 ? "нет треков" : searching ? "поиск..." : titleT > 0f && Track != null ? Track : StationName;
            const int fit = 19;
            if (row.Length > fit)
            {
                string loop = row + "   •   "; int k = (int)(Time.time * 4f) % loop.Length;
                row = (loop + loop).Substring(k, fit);
            }
            nameText.text = on ? row : "";
            volText.text = on ? $"VOL {Mathf.RoundToInt(volume * 30)}" : "";
            volBack.enabled = on; volFill.rectTransform.sizeDelta = new Vector2(100 * (on ? volume : 0f), 10);

            bool live = on && !searching && music.isPlaying;
            if (live)
            {
                music.GetSpectrumData(spec, 0, FFTWindow.BlackmanHarris);
                music.GetOutputData(outBuf, 0); double acc = 0; foreach (var x in outBuf) acc += x * x;
                OutRms = (float)System.Math.Sqrt(acc / outBuf.Length);
            }
            float nyq = AudioSettings.outputSampleRate * 0.5f, gain = 1f / Mathf.Max(0.05f, volume);
            float H = ((RectTransform)backlight.transform).sizeDelta.y;
            for (int i = 0; i < eq.Length; i++)
            {
                float target = 0f;
                if (live)
                {
                    float f0 = 60f * Mathf.Pow(10000f / 60f, i / (float)eq.Length), f1 = 60f * Mathf.Pow(10000f / 60f, (i + 1) / (float)eq.Length);
                    int b0 = Mathf.Clamp((int)(f0 / nyq * spec.Length), 0, spec.Length - 1), b1 = Mathf.Clamp((int)(f1 / nyq * spec.Length), b0 + 1, spec.Length);
                    float e = 0f; for (int b = b0; b < b1; b++) e += spec[b];
                    float db = 20f * Mathf.Log10(Mathf.Max(1e-6f, e * gain));
                    target = Mathf.Clamp01((db + 48f) / 42f);
                }
                bands[i] = target > bands[i] ? Mathf.Lerp(bands[i], target, 1f - Mathf.Exp(-30f * dt)) : Mathf.Max(target, bands[i] - dt * 1.6f);
                eq[i].enabled = on; eq[i].rectTransform.sizeDelta = new Vector2(5, 2f + bands[i] * H * 0.35f);
            }
        }

        void OnRead(float[] data)
        {
            float v = onNow ? volNow : 0f, hz = Mathf.Clamp01(hissNow / 0.5f); float acc = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                noiseSeed ^= noiseSeed << 13; noiseSeed ^= noiseSeed >> 17; noiseSeed ^= noiseSeed << 5;
                float x = (noiseSeed / 4294967295f - 0.5f) * 0.3f * hz;
                hp = 0.93f * (hp + x - hpIn); hpIn = x;
                lp1 += 0.5f * (hp - lp1); lp2 += 0.5f * (lp1 - lp2);
                float y = lp2 * 1.6f; y = y / (1f + Mathf.Abs(y));
                data[i] = y * v * 0.9f; acc += data[i] * data[i];
            }
            if (hz > 0f) OutRms = Mathf.Sqrt(acc / Mathf.Max(1, data.Length));
        }
    }
}
