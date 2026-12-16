using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeedForFish
{
    public class GameMenu : MonoBehaviour
    {
        public Transform anchor;
        public Camera viewCamera;
        public PlatformController platform;
        public float distance = 1.3f;

        public static bool IsOpen { get; private set; }
        public static bool Started { get; private set; }
        public static bool SkipOnStart;

        public static bool MainMenuMode;
        public static event Action<bool> Toggled;

        enum Page { Main, Settings, Guide }
        enum Kind { Action, Slider, Toggle, Stepper, Header }
        class Item { public string label, hint; public Kind kind; public Func<float> get01; public Func<bool> getOn; public Func<string> value; public Action select, left, right; public bool hidden; }

        Page page; int sel, guidePage;
        readonly List<Item> items = new List<Item>();
        GameObject root; RectTransform content;
        const float W = 1000f, H = 800f;

        static readonly (string title, (string key, string what)[] rows)[] Guide =
        {
            ("На воде", new[]
            {
                ("Руль", "Курс катера. Чем дальше повернул, тем круче поворот."),
                ("Педаль газа", "Ход вперёд: чем глубже, тем быстрее."),
                ("Педаль тормоза", "Тормоз, затем задний ход."),
                ("Правый лепесток", "Взять удочку — только на малом ходу. Рыбу ищи на эхолоте у руля: жёлтые метки — места, дуги на экране — рыба под катером."),
                ("Левый лепесток · Radio", "К магнитоле."),
                ("Home", "Выровнять взгляд: голова снова на месте водителя."),
            }),
            ("Заброс и поклёвка", new[]
            {
                ("РУД влево · вправо", "Направление броска. Отпустил — прицел остаётся, где был."),
                ("Педаль газа", "Сила заброса: дожми до нужной и отпусти. До упора — перебор, снасть улетит дальше и в сторону."),
                ("РУД на себя", "Смотать леску, чтобы перебросить."),
                ("Рывок РУДа на себя · курок", "Подсечка — когда поплавок ушёл под воду или лёг и поехал. Рано — рыба бросит наживку."),
                ("Левый лепесток", "К рулю (пока снасть не в воде)."),
            }),
            ("Вываживание", new[]
            {
                ("РУД против рыбы", "Рыба тянет влево — отклоняй вправо, и наоборот: так она устаёт."),
                ("РУД на себя", "Подмотка. Пока рыба тянет, леска идёт туго."),
                ("Натяжение", "Не держи в красной зоне — леска лопнет. Провиснет надолго — рыба сойдёт."),
                ("Упёрлась на дне", "Держи натяжение и не дёргай — сдвинется сама."),
                ("Прыжок", "Не давай слабину, пока рыба в воздухе."),
            }),
            ("Улов и магнитола", new[]
            {
                ("Правый лепесток", "С рыбой на липгрипе — забросить снова. У магнитолы — включить или выключить."),
                ("Левый лепесток", "К рулю."),
                ("РУД влево · вправо · руль", "Трек назад / вперёд."),
                ("РУД вперёд · назад", "Громкость."),
                ("Курок", "Следующий трек."),
            }),
            ("Меню", new[]
            {
                ("Menu · Start", "Меню и пауза. Левая кнопка на голове РУДа — тоже."),
                ("Крестовина · хатка · РУД", "Ходить по пунктам, влево-вправо — менять значение."),
                ("Правый лепесток", "Выбрать, подтвердить."),
                ("Левый лепесток", "Назад."),
                ("Home", "Выровнять взгляд. Правая кнопка на голове РУДа — тоже."),
            }),
            ("Платформа 4DOF", new[]
            {
                ("Катер", "Качка на волне, крен и поворот в поворотах, толчки при разгоне и торможении, подъём на зыби, дрожь мотора. Всё плавно: у каждой фазы свой набор движений, переход между ними — около секунды."),
                ("Заброс", "Наклон вперёд и за борт."),
                ("Поклёвка", "Лёгкий наклон вниз."),
                ("Подсечка", "Назад и вверх."),
                ("Вываживание", "Крен и поворот в сторону рыбы, толчок при её прыжке, бросок вперёд при обрыве."),
                ("Удар", "Камень или коряга — толчок вперёд."),
                ("Безопасность", "X-DOF запущен, ремень пристёгнут, шлем надет, руки на руле. В меню капсула уходит в нейтраль."),
            }),
            ("Контроллеры Quest и клавиатура", new[]
            {
                ("Левый стик · A D W S", "Руль, газ и тормоз."),
                ("Правый стик · стрелки", "РУД."),
                ("Правый курок · пробел", "Педаль заброса (пробел держать)."),
                ("B · E · Enter", "Правый лепесток: дальше, выбрать."),
                ("Y · Q · Backspace", "Левый лепесток: назад."),
                ("Правый стик (нажать) · F", "Подсечка, следующий трек."),
                ("Кнопка меню · Esc", "Меню и пауза."),
                ("Левый стик (нажать) · R", "Выровнять взгляд."),
            }),
        };

        void Start()
        {
            Build();
            GameSettings.ApplyMaster();
            Started = false; IsOpen = false; GameInput.Blocked = false;
            if (SkipOnStart) { Started = true; SkipOnStart = false; root.SetActive(false); }
            else Open(false);
        }

        void Open(bool pause)
        {
            IsOpen = true; GameInput.Blocked = true;
            if (pause) Time.timeScale = 0f;
            page = Page.Main; sel = 0; Fill();
            var cam = viewCamera ? viewCamera.transform : Camera.main.transform;
            var fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up); if (fwd.sqrMagnitude < 0.01f) fwd = anchor ? anchor.forward : Vector3.forward; fwd.Normalize();
            if (MainMenuMode) fwd = Quaternion.AngleAxis(-30f, Vector3.up) * fwd;
            root.transform.SetParent(null, false);
            root.transform.SetPositionAndRotation(cam.position + fwd * distance + Vector3.down * (MainMenuMode ? 0.08f : 0.02f), Quaternion.LookRotation(fwd, Vector3.up));
            root.transform.localScale = Vector3.one * (MainMenuMode ? 0.0008f : 0.00095f);
            if (anchor) root.transform.SetParent(anchor, true);
            root.SetActive(true); SetHud(false);
            Toggled?.Invoke(true);
        }

        void Close()
        {
            IsOpen = false; GameInput.Blocked = false; Time.timeScale = 1f;
            root.SetActive(false); SetHud(true);
            if (!Started) Started = true;
            Toggled?.Invoke(false);
        }

        static void SetHud(bool on) { var h = GameObject.Find("HUD Canvas"); if (h) h.GetComponent<Canvas>().enabled = on; }

        void Update()
        {
            var gi = GameInput.I; if (!gi) return;
            if (!IsOpen)
            {
                if (gi.MenuDown) { Open(true); Sfx.Ui("ui_switch", 0.5f); }
                return;
            }
            if (gi.MenuDown && Started && !MainMenuMode) { Close(); Sfx.Ui("ui_switch", 0.5f); return; }
            bool changed = false;
            if (page == Page.Guide)
            {
                if (gi.NavLeft || gi.NavUp) { guidePage = (guidePage + Guide.Length - 1) % Guide.Length; changed = true; }
                if (gi.NavRight || gi.NavDown || gi.SelectDown) { guidePage = (guidePage + 1) % Guide.Length; changed = true; }
                if (gi.BackDown) { page = Page.Main; sel = 2; changed = true; }
                if (changed) { Click(); Fill(); }
                return;
            }
            int n = items.Count;
            if (gi.NavDown) { do sel = (sel + 1) % n; while (Skip(items[sel])); changed = true; }
            if (gi.NavUp) { do sel = (sel + n - 1) % n; while (Skip(items[sel])); changed = true; }
            var it = items[sel];
            if (gi.NavLeft && it.left != null) { it.left(); changed = true; }
            if (gi.NavRight && it.right != null) { it.right(); changed = true; }
            if (gi.SelectDown)
            {
                if (it.select != null) { Sfx.Ui("ui_switch", 0.45f); it.select(); return; }
                if (it.right != null) { it.right(); changed = true; }
            }
            if (gi.BackDown)
            {
                if (page != Page.Main) { page = Page.Main; sel = 1; Click(); Fill(); return; }
                if (Started && !MainMenuMode) { Close(); return; }
            }
            if (changed) { Click(); Draw(); }
        }

        static bool Skip(Item it) => it.hidden || it.kind == Kind.Header;
        static void Click() => Sfx.Ui("ui_click", 0.4f);

        public void ShowPage(string name, int guide = 0)
        {
            page = name == "settings" ? Page.Settings : name == "guide" ? Page.Guide : Page.Main; guidePage = guide; sel = 0; Fill();
        }

        void Fill()
        {
            items.Clear();
            if (page == Page.Main)
            {
                if (MainMenuMode) Act("Начать рыбалку", MainMenu.Play, $"{GameSettings.MinutesPhrase(GameSettings.Minutes)} до заката");
                else Act(Started ? "Продолжить" : "Начать рыбалку", Close, Started ? "Вернуться на воду" : $"{GameSettings.MinutesPhrase(GameSettings.Minutes)} до заката");
                Act("Настройки", () => { page = Page.Settings; sel = 0; Fill(); }, "Звук, длительность рыбалки");
                Act("Управление", () => { page = Page.Guide; guidePage = 0; Fill(); }, "Как ловить: руль, РУД, лепестки, платформа");
                Act("Начать заново", Restart, "Новая рыбалка с полным озером").hidden = !Started || MainMenuMode;
                Act("Главное меню", () => { Time.timeScale = 1f; IsOpen = false; GameInput.Blocked = false; MainMenu.Back(); }, "Закончить рыбалку").hidden = !Started || MainMenuMode || !MainMenu.InBuild;
                Act("Выход", Quit, "Закрыть игру");
            }
            else if (page == Page.Settings)
            {
                Header("Звук");
                Slider("Общая громкость", () => GameSettings.Master, v => GameSettings.Master = v);
                Slider("Радио", () => GameSettings.Music, v => GameSettings.Music = v);
                Slider("Эффекты: мотор, снасти, рыба", () => GameSettings.Effects, v => GameSettings.Effects = v);
                Slider("Природа: вода, ветер, птицы", () => GameSettings.Nature, v => GameSettings.Nature = v);
                Header("Игра");
                items.Add(new Item { kind = Kind.Stepper, label = "Длительность рыбалки", value = () => $"{GameSettings.MinutesLabel(GameSettings.Minutes)} мин",
                    left = () => GameSettings.Minutes -= 2.5f, right = () => GameSettings.Minutes += 2.5f });
                Act("Назад", () => { page = Page.Main; sel = 1; Fill(); }, null);
            }
            if (items.Count > 0) { if (sel >= items.Count) sel = 0; while (Skip(items[sel])) sel = (sel + 1) % items.Count; }
            Draw();
        }

        Item Act(string label, Action a, string hint) { var it = new Item { kind = Kind.Action, label = label, select = a, hint = hint }; items.Add(it); return it; }
        void Header(string label) => items.Add(new Item { kind = Kind.Header, label = label });
        void Slider(string label, Func<float> get, Action<float> set) => items.Add(new Item { kind = Kind.Slider, label = label, get01 = get,
            value = () => $"{Mathf.RoundToInt(get() * 100)}%", left = () => set(Mathf.Round((get() - 0.1f) * 10f) / 10f), right = () => set(Mathf.Round((get() + 0.1f) * 10f) / 10f) });
        void Toggle(string label, Func<bool> get, Action<bool> set) => items.Add(new Item { kind = Kind.Toggle, label = label, getOn = get, left = () => set(!get()), right = () => set(!get()) });

        public static void Restart()
        {
            Time.timeScale = 1f; IsOpen = false; GameInput.Blocked = false; SkipOnStart = true;
            var lake = UnityEngine.SceneManagement.SceneManager.GetSceneByName(MainMenu.GameScene);
            int index = lake.IsValid() && lake.buildIndex >= 0 ? lake.buildIndex : UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
            UnityEngine.SceneManagement.SceneManager.LoadScene(index >= 0 ? index : 0);
        }

        void Quit()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Build()
        {
            root = new GameObject("Menu Canvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.sortingOrder = 10;
            var rt = (RectTransform)root.transform; rt.sizeDelta = new Vector2(W, H); root.transform.localScale = Vector3.one * 0.00095f;
            UiKit.Sheet("Back", root.transform, Vector2.zero, new Vector2(W, H));
            content = UiKit.Node("Content", root.transform, Vector2.zero, new Vector2(W, H));
        }

        void Draw()
        {
            for (int i = content.childCount - 1; i >= 0; i--) DestroyImmediate(content.GetChild(i).gameObject);

            if (page == Page.Main)
            {
                UiKit.Label("Brand", content, "LanBes", new Vector2(0, H / 2 - 44), new Vector2(W - 80, 26), 21, TextAnchor.MiddleCenter, UiKit.Brass, true);
                var t = UiKit.Title("Title", content, "Need for Fish", new Vector2(18, H / 2 - 86), new Vector2(W - 80, 64), 58, TextAnchor.MiddleCenter, UiKit.Paper);
                UiKit.Fish("Fish", content, new Vector2(18 - t.preferredWidth / 2f - 52, H / 2 - 84), 76f, UiKit.Brass, true);
            }
            else
            {
                string title = page == Page.Settings ? "Настройки" : Guide[guidePage].title;
                UiKit.Title("Title", content, title, new Vector2(0, H / 2 - 72), new Vector2(W - 80, 64), 48, TextAnchor.MiddleCenter, UiKit.Paper);
            }
            string sub = page == Page.Main ? (Started && !MainMenuMode ? "Пауза" : "Рыбалка на озере  ·  стенд 4DOF") : page == Page.Settings ? "Сохраняются сразу" : $"Управление  ·  {guidePage + 1} из {Guide.Length}";
            UiKit.Label("Sub", content, sub, new Vector2(0, H / 2 - (page == Page.Main ? 138 : 134)), new Vector2(W - 80, 30), 22, TextAnchor.MiddleCenter, UiKit.Dim);
            UiKit.LineRule(content, H / 2 - 172, W - 140, 0f);

            if (page == Page.Guide) DrawGuide();
            else if (page == Page.Main) DrawMain();
            else DrawSettings();

            UiKit.Box("FooterLine", content, new Vector2(0, -H / 2 + 72), new Vector2(W - 140, 1.5f), new Color(1f, 1f, 1f, 0.07f), 0.75f);
            if (page == Page.Guide) UiKit.Hints(content, -H / 2 + 42, ("← →", "листать"), ("Левый лепесток", "назад"));
            else if (page == Page.Settings) UiKit.Hints(content, -H / 2 + 42, ("↑ ↓", "выбор"), ("← →", "изменить"), ("Левый лепесток", "назад"));
            else if (Started && !MainMenuMode) UiKit.Hints(content, -H / 2 + 42, ("↑ ↓", "выбор"), ("Правый лепесток", "выбрать"), ("Menu", "вернуться"));
            else UiKit.Hints(content, -H / 2 + 42, ("↑ ↓", "выбор"), ("Правый лепесток", "выбрать"));
        }

        void DrawMain()
        {
            float y = H / 2 - 236;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i]; if (it.hidden) continue;
                bool on = i == sel;

                if (on)
                {
                    var tag = UiKit.Tag("Row", content, new Vector2(10, y), new Vector2(640, 84), 14f);
                    UiKit.Title("Label", tag.transform, it.label, new Vector2(-10, 12), new Vector2(520, 40), 33, TextAnchor.MiddleLeft, UiKit.Ink);
                    if (it.hint != null) UiKit.Label("Hint", tag.transform, it.hint, new Vector2(-10, -19), new Vector2(520, 26), 19, TextAnchor.MiddleLeft, UiKit.InkDim);
                    UiKit.Label("Chevron", tag.transform, "›", new Vector2(285, 3), new Vector2(40, 60), 46, TextAnchor.MiddleCenter, UiKit.Accent, true);
                    UiKit.Float("Float", content, new Vector2(-352, y + 4), 64f);
                }
                else
                {
                    UiKit.Label("Label", content, it.label, new Vector2(0, y + 12), new Vector2(520, 40), 31, TextAnchor.MiddleLeft, UiKit.Text, true, true);
                    if (it.hint != null) UiKit.Label("Hint", content, it.hint, new Vector2(0, y - 19), new Vector2(520, 26), 19, TextAnchor.MiddleLeft, UiKit.Dim);
                    UiKit.Box("Sep", content, new Vector2(10, y - 42), new Vector2(600, 1.5f), new Color(UiKit.Rim.r, UiKit.Rim.g, UiKit.Rim.b, 0.18f), 0.75f);
                }
                y -= 94;
            }
        }

        void DrawSettings()
        {
            float y = H / 2 - 200, rowH = 48f, step = 58f;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i]; bool on = i == sel;
                if (it.kind == Kind.Header)
                {
                    if (i > 0) y -= 14;
                    UiKit.Label("Section", content, it.label.ToUpperInvariant(), new Vector2(-W / 2 + 60 + 200, y), new Vector2(400, 26), 18, TextAnchor.MiddleLeft, UiKit.Brass, true);
                    UiKit.Box("Line", content, new Vector2(110, y), new Vector2(560, 1.5f), new Color(UiKit.Rim.r, UiKit.Rim.g, UiKit.Rim.b, 0.25f), 0.75f);
                    y -= 40; continue;
                }
                var row = UiKit.Box("Row", content, new Vector2(0, y), new Vector2(W - 100, rowH), on ? new Color(UiKit.Paper.r, UiKit.Paper.g, UiKit.Paper.b, 0.1f) : new Color(0, 0, 0, 0), 10f, on);
                if (on) UiKit.Float("Float", row.transform, new Vector2(-(W - 100) / 2 - 22, 2), 40f);
                UiKit.Label("Label", row.transform, it.label, new Vector2(-150, 0), new Vector2(560, rowH), 28, TextAnchor.MiddleLeft, on ? UiKit.Paper : UiKit.Text, on);
                float vx = (W - 100) / 2 - 30;
                switch (it.kind)
                {
                    case Kind.Slider:

                        float v = Mathf.Clamp01(it.get01());
                        var fill = UiKit.Bar("Slider", row.transform, new Vector2(vx - 210, 0), new Vector2(220, 8), on ? UiKit.Accent : UiKit.Brass, out _);
                        UiKit.SetFill(fill, 220, v);
                        UiKit.Float("Knob", row.transform, new Vector2(vx - 320 + 220 * v, 4), on ? 38f : 32f);
                        UiKit.Label("Value", row.transform, it.value(), new Vector2(vx - 36, 0), new Vector2(72, 36), 23, TextAnchor.MiddleRight, UiKit.Brass, true);
                        break;
                    case Kind.Toggle:
                        bool t = it.getOn();
                        var sw = UiKit.Box("Switch", row.transform, new Vector2(vx - 34, 0), new Vector2(66, 30), t ? (on ? UiKit.Accent : UiKit.Good) : new Color(1f, 1f, 1f, 0.12f), 15f, true);
                        UiKit.Dot("Knob", sw.transform, new Vector2(t ? 18 : -18, 0), 22, UiKit.Paper);
                        UiKit.Label("State", row.transform, t ? "Вкл" : "Выкл", new Vector2(vx - 120, 0), new Vector2(90, 36), 22, TextAnchor.MiddleRight, t ? UiKit.Text : UiKit.Dim);
                        break;
                    case Kind.Stepper:
                        UiKit.Label("Value", row.transform, it.value(), new Vector2(vx - 70, 0), new Vector2(110, 36), 24, TextAnchor.MiddleCenter, UiKit.Brass, true);
                        UiKit.Label("L", row.transform, "‹", new Vector2(vx - 140, 2), new Vector2(30, 40), 34, TextAnchor.MiddleCenter, on ? UiKit.Accent : UiKit.Dim);
                        UiKit.Label("R", row.transform, "›", new Vector2(vx - 2, 2), new Vector2(30, 40), 34, TextAnchor.MiddleCenter, on ? UiKit.Accent : UiKit.Dim);
                        break;
                    default:
                        string val = it.value != null ? it.value() : "";
                        UiKit.Label("Value", row.transform, val.Length > 0 ? val : "›", new Vector2(vx - 60, 0), new Vector2(140, 36), val.Length > 0 ? 22 : 34, TextAnchor.MiddleRight, on ? UiKit.Accent : UiKit.Dim);
                        break;
                }
                y -= step;
            }
        }

        void DrawGuide()
        {
            var g = Guide[guidePage];
            float y = H / 2 - 200, keyCol = -W / 2 + 70;
            foreach (var (key, what) in g.rows)
            {
                var desc = UiKit.Label("What", content, what, Vector2.zero, new Vector2(560, 30), 22, TextAnchor.UpperLeft, UiKit.Text);
                float h = Mathf.Max(30f, desc.preferredHeight);
                desc.rectTransform.sizeDelta = new Vector2(560, h); desc.rectTransform.anchoredPosition = new Vector2(keyCol + 320 + 280, y - h / 2 + 14);

                float kx = keyCol, ky = y;
                foreach (var part in key.Split(new[] { " · " }, StringSplitOptions.None))
                {
                    var probe = UiKit.Label("p", content, part, Vector2.zero, new Vector2(600, 30), 19, TextAnchor.MiddleCenter, Color.white, true);
                    probe.horizontalOverflow = HorizontalWrapMode.Overflow; float pw = probe.preferredWidth + 19; DestroyImmediate(probe.gameObject);
                    if (kx + pw > keyCol + 300 && kx > keyCol) { kx = keyCol; ky -= 34; }
                    kx += UiKit.Chip(content, part, new Vector2(kx, ky), 19, part == "Правый лепесток") + 6;
                }
                h = Mathf.Max(h, y - ky + 30);
                UiKit.Box("Sep", content, new Vector2(0, y - h + 6), new Vector2(W - 140, 1), new Color(UiKit.Rim.r, UiKit.Rim.g, UiKit.Rim.b, 0.14f), 0.5f);
                y -= h + 10;
            }

            for (int i = 0; i < Guide.Length; i++)
            {
                var p = new Vector2((i - (Guide.Length - 1) / 2f) * 26, -H / 2 + 100);
                if (i == guidePage) UiKit.Float("Page", content, p + new Vector2(0, 4), 30f);
                else UiKit.Dot("Page", content, p, 9, new Color(UiKit.Rim.r, UiKit.Rim.g, UiKit.Rim.b, 0.5f));
            }
        }

        void OnDestroy() { if (IsOpen) { Time.timeScale = 1f; GameInput.Blocked = false; IsOpen = false; } }
    }
}
