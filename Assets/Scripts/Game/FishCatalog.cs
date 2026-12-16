using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NeedForFish
{
    [Serializable]
    public class FishSpot
    {
        public string name;
        public Vector2 position;
        public float radius = 30f;
        public string[] species;
    }

    [CreateAssetMenu(menuName = "Need for Fish/Fish Catalog")]
    public class FishCatalog : ScriptableObject
    {
        public List<FishSpecies> species = new List<FishSpecies>();
        public List<FishSpot> spots = new List<FishSpot>();
        public string[] openWater = { "Roach", "Roach", "Perch", "Rudd", "Crucian" };

        public FishSpecies Get(string key) => species.Find(s => s.key == key);

        public FishSpot SpotAt(Vector3 p)
        {
            FishSpot best = null; float bd = float.MaxValue;
            foreach (var s in spots)
            {
                float d = Vector2.Distance(new Vector2(p.x, p.z), s.position);
                if (d < s.radius && d < bd) { bd = d; best = s; }
            }
            return best;
        }

        public FishSpot Nearest(Vector3 p, out float distance) => Nearest(p, out distance, null);

        public FishSpot Nearest(Vector3 p, out float distance, Func<FishSpot, bool> ok)
        {
            FishSpot best = null; distance = float.MaxValue;
            foreach (var s in spots)
            {
                if (ok != null && !ok(s)) continue;
                float d = Vector2.Distance(new Vector2(p.x, p.z), s.position);
                if (d < distance) { distance = d; best = s; }
            }
            return best;
        }
    }

    public static class CatchLog
    {
        [Serializable] class Entry { public string key; public int count; public float bestKg; }
        [Serializable] class Data { public List<Entry> entries = new List<Entry>(); }

        static Data data;
        static string PathJson => Path.Combine(Application.persistentDataPath, "catch_log.json");

        static Data D
        {
            get
            {
                if (data != null) return data;
                try { data = File.Exists(PathJson) ? JsonUtility.FromJson<Data>(File.ReadAllText(PathJson)) : new Data(); }
                catch { data = new Data(); }
                return data ??= new Data();
            }
        }

        public static int Count(string key) => D.entries.Find(e => e.key == key)?.count ?? 0;
        public static int SpeciesCaught => D.entries.Count;

        public static bool Add(string key, float kg, out bool record)
        {
            var e = D.entries.Find(x => x.key == key);
            bool first = e == null;
            if (first) { e = new Entry { key = key }; D.entries.Add(e); }
            record = kg > e.bestKg && !first;
            e.count++; e.bestKg = Mathf.Max(e.bestKg, kg);
            try { File.WriteAllText(PathJson, JsonUtility.ToJson(D, true)); } catch (Exception ex) { Debug.LogWarning("Catch log not saved: " + ex.Message); }
            return first;
        }
    }
}
