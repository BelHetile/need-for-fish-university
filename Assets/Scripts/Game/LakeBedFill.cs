using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedForFish
{
    public static class LakeBedFill
    {
        public const float MaxHeight = 2.5f;
        public const float ShoreReach = 24f;

        public static bool[,] Zone(TerrainData td, float y0)
        {
            int n = td.holesResolution; var h = new float[n, n]; float cell = td.size.x / n;
            int sx = 0, sz = 0; float low = float.MaxValue;
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
            {
                h[z, x] = td.GetInterpolatedHeight((x + 0.5f) / n, (z + 0.5f) / n) + y0;
                if (h[z, x] < low) { low = h[z, x]; sx = x; sz = z; }
            }
            var dist = new int[n, n]; for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) dist[z, x] = int.MaxValue;
            var q = new System.Collections.Generic.Queue<Vector2Int>();

            var water = new System.Collections.Generic.Queue<Vector2Int>(); dist[sz, sx] = 0; water.Enqueue(new Vector2Int(sx, sz));
            while (water.Count > 0)
            {
                var c = water.Dequeue(); q.Enqueue(c);
                for (int k = 0; k < 4; k++)
                {
                    int x = c.x + (k == 0 ? 1 : k == 1 ? -1 : 0), z = c.y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (x < 0 || z < 0 || x >= n || z >= n || dist[z, x] == 0 || h[z, x] >= 0f) continue;
                    dist[z, x] = 0; water.Enqueue(new Vector2Int(x, z));
                }
            }

            int reach = Mathf.CeilToInt(ShoreReach / cell);
            while (q.Count > 0)
            {
                var c = q.Dequeue(); int d = dist[c.y, c.x]; if (d >= reach) continue;
                for (int k = 0; k < 4; k++)
                {
                    int x = c.x + (k == 0 ? 1 : k == 1 ? -1 : 0), z = c.y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (x < 0 || z < 0 || x >= n || z >= n || dist[z, x] <= d + 1 || h[z, x] >= MaxHeight) continue;
                    dist[z, x] = d + 1; q.Enqueue(new Vector2Int(x, z));
                }
            }
            var zone = new bool[n, n];
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) zone[z, x] = dist[z, x] != int.MaxValue;
            return zone;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            Fill();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Fill();

        static void Fill()
        {
            var t = LakeGround.Ground; if (!t || !t.terrainData) return;
            var td = t.terrainData;
            int n = td.holesResolution; if (n <= 0) return;
            var holes = td.GetHoles(0, 0, n, n);
            var need = Zone(td, t.transform.position.y);
            int filled = 0;
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                    if (!holes[z, x] && need[z, x]) { holes[z, x] = true; filled++; }
            if (filled == 0) return;
            if (!td.name.EndsWith("(lake bed filled)"))
            {
                td = Object.Instantiate(td); td.name = t.terrainData.name + " (lake bed filled)";
                t.terrainData = td;
                var col = t.GetComponent<TerrainCollider>(); if (col) col.terrainData = td;
            }
            td.SetHoles(0, 0, holes);
            Debug.Log($"NFF: lake bed - {filled} hole cell(s) under the water and along the shore filled");
        }
    }
}
