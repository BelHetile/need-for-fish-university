using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NeedForFish
{
    public class SessionDirector : MonoBehaviour
    {
        public float minutes = 12.5f;
        bool announcedStart;
        public FishingController fc;
        public SkyController sky;
        public GameHud hud;

        readonly List<(FishSpecies sp, float kg)> catches = new List<(FishSpecies, float)>();
        int lost, missed, falseBites;
        float elapsed; bool ended; int news; int announced; int minutesStamp;
        static readonly (float at, string text)[] SkyNews = { (0.55f, "Солнце клонится к закату"), (0.86f, "Сгущаются сумерки — последние забросы") };
        static readonly int[] WarnMinutes = { 5, 2, 1 };

        public float Elapsed01 => Mathf.Clamp01(elapsed / (minutes * 60f));
        public float MinutesLeft => Mathf.Max(0f, minutes - elapsed / 60f);

        public void Caught(FishSpecies sp, float kg) => catches.Add((sp, kg));
        public void Lost() => lost++;
        public void Missed() => missed++;
        public void FalseBite() => falseBites++;

        void Start()
        {
            if (!fc) fc = FindFirstObjectByType<FishingController>();
            if (!sky) sky = FindFirstObjectByType<SkyController>();
            if (!hud) hud = FindFirstObjectByType<GameHud>();
            if (fc) fc.session = this;
            minutes = GameSettings.Minutes;
            if (sky) sky.Evaluate(Elapsed01, true);
        }

        void Update()
        {
            if (ended || !fc) return;
            if (!GameMenu.Started || GameMenu.IsOpen) return;
            if (!announcedStart) { announcedStart = true; minutes = GameSettings.Minutes; minutesStamp = GameSettings.MinutesStamp; hud?.Message($"Рыбалка до заката: {GameSettings.MinutesPhrase(minutes)}. В каждом месте рыбы немного — переезжай.", 5f); }
            if (minutesStamp != GameSettings.MinutesStamp) ApplyMinutes();
            elapsed += Time.deltaTime;
            if (sky) sky.Evaluate(Elapsed01);
            for (; news < SkyNews.Length && Elapsed01 >= SkyNews[news].at; news++) hud?.Message(SkyNews[news].text, 3f);
            for (int i = announced; i < WarnMinutes.Length; i++)
                if (MinutesLeft <= WarnMinutes[i]) { announced = i + 1; hud?.Message($"До темноты {WarnMinutes[i]} мин.", 3f); }
            bool calm = fc.State == FishState.Sailing || fc.State == FishState.Aiming || fc.State == FishState.Waiting || fc.State == FishState.Radio;
            if (!calm) return;
            if (elapsed >= minutes * 60f) End("Стемнело — рыбалка окончена");
            else if (fc.StockLeft <= 0) End("Озеро облавлено — вся рыба поймана");
        }

        void ApplyMinutes()
        {
            minutesStamp = GameSettings.MinutesStamp;
            float m = GameSettings.Minutes;
            if (Mathf.Approximately(m, minutes)) return;
            elapsed *= m / minutes; minutes = m;
            announced = 0;
            while (announced < WarnMinutes.Length && MinutesLeft <= WarnMinutes[announced]) announced++;
            hud?.Message($"Время рыбалки изменено: до заката {Mathf.CeilToInt(MinutesLeft)} мин.", 3f);
        }

        public void End(string why)
        {
            if (ended) return;
            ended = true;
            var sb = new StringBuilder();
            float total = 0f; (FishSpecies sp, float kg) best = (null, 0f);
            var bySpecies = new Dictionary<string, (int n, float kg)>();
            foreach (var c in catches)
            {
                total += c.kg; if (c.kg > best.kg) best = c;
                bySpecies.TryGetValue(c.sp.displayName, out var v); bySpecies[c.sp.displayName] = (v.n + 1, v.kg + c.kg);
            }

            sb.AppendLine(why);
            sb.AppendLine(catches.Count > 0 ? $"Поймано: {catches.Count} шт., всего {total:0.00} кг" : "Сегодня без улова");
            foreach (var kv in bySpecies) sb.AppendLine($"— {kv.Key} ×{kv.Value.n}, {kv.Value.kg:0.0} кг");
            if (best.sp) sb.AppendLine($"Самая крупная — {best.sp.displayName.ToLowerInvariant()}, {best.kg:0.00} кг");
            sb.AppendLine($"Сошло {lost}, не подсёк {missed}, пустых поклёвок {falseBites}");
            sb.Append($"В озере осталось {fc.StockLeft} рыб из {fc.StockTotal}");
            Debug.Log("NFF session: " + sb.ToString().Replace("\n", " | "));
            fc.EndSession("Итоги рыбалки", sb.ToString());
            if (fc.StockLeft <= 0 && !FishingController.Demo)
            {
                hud?.NotebookPhoto(Resources.Load<Texture2D>("Trophy/AbsoluteFishing"));
            }
        }
    }
}
