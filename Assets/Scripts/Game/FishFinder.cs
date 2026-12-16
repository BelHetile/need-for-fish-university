using System.Collections.Generic;
using UnityEngine;

namespace NeedForFish
{
    public class FishFinder : MonoBehaviour
    {
        public BoatController boat;
        public FishCatalog catalog;
        public Terrain terrain;
        public Renderer screen;
        [Tooltip("Mirror screens.")]
        public Renderer[] mirrors;
        public Material screenMaterial;
        public int fontScale = 3;
        public float chartRange = 160f;
        public float maxDepth = 8f;
        public float refreshRate = 8f;

        const int W = 384, H = 240, Half = 192;
        Texture2D tex;
        Color32[] px;
        readonly List<Vector3> echoes = new List<Vector3>();
        float timer;
        readonly System.Random rng = new System.Random(5);
        float[] depths = { 5f, 5f, 5f, 5f }; int depthW = 2, depthH = 2; float depthX, depthZ, depthInv;
        readonly Color32[] waterShades = new Color32[64];

        static readonly Color32 Bg = new Color32(6, 14, 24, 255), Water = new Color32(10, 40, 70, 255), Land = new Color32(38, 52, 30, 255),
            Shore = new Color32(120, 140, 90, 255), Boat = new Color32(255, 255, 255, 255), Spot = new Color32(255, 200, 40, 255),
            Text = new Color32(220, 235, 255, 255), Grid = new Color32(30, 60, 90, 255), Bottom = new Color32(230, 90, 30, 255),
            BottomCore = new Color32(255, 220, 80, 255), Mud = new Color32(70, 40, 25, 255), Fish = new Color32(255, 240, 120, 255);

        void Start()
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "FishFinder" };
            px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++) px[i] = Bg;
            var m = screenMaterial ? new Material(screenMaterial) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetTexture("_BaseMap", tex); m.mainTexture = tex;
            if (screen) { FlattenScreenUVs(screen); screen.sharedMaterial = m; }
            if (mirrors != null) foreach (var r in mirrors) if (r) { FlattenScreenUVs(r); r.sharedMaterial = m; }
            for (int i = 0; i < waterShades.Length; i++) waterShades[i] = Lerp(Water, new Color32(4, 18, 40, 255), i / (waterShades.Length - 1f));
            CacheDepths();
        }

        void CacheDepths()
        {
            if (!terrain || !terrain.terrainData) return;
            var td = terrain.terrainData; var o = terrain.transform.position; int res = td.heightmapResolution;
            var hs = td.GetHeights(0, 0, res, res);
            float cell = chartRange / (H * 0.5f);
            depthInv = 1f / cell; depthX = o.x; depthZ = o.z;
            depthW = Mathf.CeilToInt(td.size.x * depthInv) + 1; depthH = Mathf.CeilToInt(td.size.z * depthInv) + 1;
            depths = new float[depthW * depthH];
            float ix = cell / td.size.x * (res - 1), iz = cell / td.size.z * (res - 1);
            for (int z = 0; z < depthH; z++)
            {
                int hz = Mathf.Min(res - 1, Mathf.RoundToInt(z * iz));
                for (int x = 0; x < depthW; x++)
                    depths[z * depthW + x] = -(hs[hz, Mathf.Min(res - 1, Mathf.RoundToInt(x * ix))] * td.size.y + o.y);
            }
        }

        public string Dump(string path)
        {
            if (tex) System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            var mf = screen ? screen.GetComponent<MeshFilter>() : null;
            if (!mf || !mf.sharedMesh) return "no screen mesh";
            var m = mf.sharedMesh; var uv = m.uv; Vector2 lo = Vector2.one * 9, hi = -lo;
            foreach (var u in uv) { lo = Vector2.Min(lo, u); hi = Vector2.Max(hi, u); }
            return $"mesh {m.name} verts {m.vertexCount} subMeshes {m.subMeshCount} uv {lo}..{hi} mat {screen.sharedMaterial?.shader.name} tex {screen.sharedMaterial?.GetTexture("_BaseMap")?.name}";
        }

        void FlattenScreenUVs(Renderer screen)
        {
            var mf = screen.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return;
            var mesh = Instantiate(mf.sharedMesh); mesh.name = "FishFinderScreen";
            var v = mesh.vertices; var nrm = mesh.normals; var uv = new Vector2[v.Length];
            var boatT = boat ? boat.transform : screen.transform.root;
            var p = new Vector3[v.Length]; var n = Vector3.zero;
            for (int i = 0; i < v.Length; i++)
            {
                p[i] = boatT.InverseTransformPoint(screen.transform.TransformPoint(v[i]));
                if (i < nrm.Length) n += boatT.InverseTransformDirection(screen.transform.TransformDirection(nrm[i]));
            }
            if (n.sqrMagnitude < 1e-8f) n = Vector3.back;
            n.Normalize(); if (n.z > 0f) n = -n;
            var ax = Vector3.Cross(Vector3.up, n); if (ax.sqrMagnitude < 1e-6f) ax = Vector3.right;
            ax.Normalize(); if (ax.x < 0f) ax = -ax;
            var ay = Vector3.Cross(n, ax); if (ay.y < 0f) ay = -ay;
            for (int i = 0; i < v.Length; i++) p[i] = new Vector3(Vector3.Dot(p[i], ax), Vector3.Dot(p[i], ay), 0f);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var q in p) { x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); y0 = Mathf.Min(y0, q.y); y1 = Mathf.Max(y1, q.y); }
            for (int i = 0; i < v.Length; i++) uv[i] = new Vector2((p[i].x - x0) / Mathf.Max(1e-4f, x1 - x0), (p[i].y - y0) / Mathf.Max(1e-4f, y1 - y0));
            mesh.uv = uv; mf.sharedMesh = mesh;
        }

        void Update()
        {
            timer += Time.deltaTime;
            if (timer < 1f / refreshRate || !boat) return;
            timer = 0f;
            DrawChart();
            DrawSonar();
            tex.SetPixels32(px); tex.Apply(false);
        }

        float DepthAt(Vector3 p) => DepthAt(p.x, p.z);

        float DepthAt(float wx, float wz)
        {
            float fx = Mathf.Clamp((wx - depthX) * depthInv, 0f, depthW - 1.001f), fz = Mathf.Clamp((wz - depthZ) * depthInv, 0f, depthH - 1.001f);
            int ix = (int)fx, iz = (int)fz, i = iz * depthW + ix; fx -= ix; fz -= iz;
            float a = depths[i] + (depths[i + 1] - depths[i]) * fx, b = depths[i + depthW] + (depths[i + depthW + 1] - depths[i + depthW]) * fx;
            return a + (b - a) * fz;
        }

        void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < W && y < H) px[y * W + x] = c; }

        void DrawChart()
        {
            var bp = boat.transform.position; float hd = boat.Heading * Mathf.Deg2Rad;
            float s = chartRange / (H * 0.5f);
            float c = Mathf.Cos(hd), sn = Mathf.Sin(hd);
            int cx = Half / 2, cy = H / 2 - 30;
            float stepX = s * c * depthInv, stepZ = -s * sn * depthInv, shade = (waterShades.Length - 1) / maxDepth;
            int lastX = depthW - 1, lastZ = depthH - 1, lastShade = waterShades.Length - 1;
            for (int y = 0; y < H; y++)
            {
                float ry = (y - cy) * s, rx0 = -cx * s;
                float fx = (bp.x + rx0 * c + ry * sn - depthX) * depthInv, fz = (bp.z - rx0 * sn + ry * c - depthZ) * depthInv;
                bool gridRow = (y - cy) % 48 == 0; int row = y * W;
                for (int x = 0; x < Half; x++, fx += stepX, fz += stepZ)
                {
                    int ix = (int)fx, iz = (int)fz;
                    if (ix < 0) ix = 0; else if (ix > lastX) ix = lastX;
                    if (iz < 0) iz = 0; else if (iz > lastZ) iz = lastZ;
                    float d = depths[iz * depthW + ix];
                    if (d <= 0.3f) px[row + x] = d > -0.4f ? Shore : Land;
                    else if (gridRow || (x - cx) % 48 == 0) px[row + x] = Grid;
                    else { int k = (int)(d * shade); px[row + x] = waterShades[k > lastShade ? lastShade : k]; }
                }
            }

            float nd = float.MaxValue;
            var nearest = catalog ? catalog.Nearest(bp, out nd, sp => Left(sp) > 0) : null;
            if (catalog && nearest == null) nearest = catalog.Nearest(bp, out nd);
            Target = nearest; TargetDistance = nd; TargetTime = Time.time;
            if (catalog)
                foreach (var sp in catalog.spots)
                {
                    float rx = sp.position.x - bp.x, rz = sp.position.y - bp.z;
                    float lx = rx * c - rz * sn, ly = rx * sn + rz * c;
                    int sx = cx + Mathf.RoundToInt(lx / s), sy = cy + Mathf.RoundToInt(ly / s);
                    if (sx < 4 || sx > Half - 5 || sy < 4 || sy > H - 5) continue;
                    bool empty = Left(sp) <= 0;
                    Circle(sx, sy, Mathf.Max(4, Mathf.RoundToInt(sp.radius / s)), empty ? Bottom : Spot);
                    if (!empty) FishIcon(sx, sy, Spot, 2);
                }
            if (nearest != null)
            {
                float rx = nearest.position.x - bp.x, rz = nearest.position.y - bp.z;
                float lx = rx * c - rz * sn, ly = rx * sn + rz * c;
                bool inside = nd < nearest.radius;
                if (Mathf.Abs(lx / s) > cx - 6 || ly / s > H - cy - 6 || ly / s < -cy + 6)
                {
                    var dir = new Vector2(lx, ly).normalized;
                    float k = Mathf.Min((cx - 8) / Mathf.Max(0.01f, Mathf.Abs(dir.x)), (dir.y > 0 ? H - cy - 8 : cy - 8) / Mathf.Max(0.01f, Mathf.Abs(dir.y)));
                    Arrow(cx + Mathf.RoundToInt(dir.x * k), cy + Mathf.RoundToInt(dir.y * k), dir, Spot, 2);
                }
                DrawText(inside ? "FISH " + Left(nearest) : Mathf.RoundToInt(nd) + "M", 6, H - 6 - 5 * fontScale, inside ? Fish : Spot);
            }
            BoatIcon(cx, cy);
            for (int y = 0; y < H; y++) px[y * W + Half] = Grid;
        }

        void DrawSonar()
        {
            for (int y = 0; y < H; y++)
                for (int x = Half + 1; x < W - 1; x++) px[y * W + x] = px[y * W + x + 1];
            var bp = boat.transform.position;
            float depth = Mathf.Max(0.2f, DepthAt(bp));
            int top = H - 8 - 5 * fontScale;
            float ppm = (top - 4) / maxDepth;
            int bottomY = top - Mathf.RoundToInt(depth * ppm);
            int x0 = W - 1;
            for (int y = 0; y < H; y++)
            {
                Color32 col = Bg;
                if (y < top)
                {
                    if (y > bottomY) col = Lerp(new Color32(8, 22, 38, 255), new Color32(12, 34, 58, 255), (float)(y - bottomY) / (top - bottomY + 1));
                    else if (y > bottomY - 3) col = BottomCore;
                    else if (y > bottomY - 8) col = Lerp(Bottom, Mud, (bottomY - 3 - y) / 5f);
                    else col = Lerp(Mud, Bg, Mathf.Clamp01((bottomY - 8 - y) / 20f));
                    if ((top - y) % Mathf.RoundToInt(ppm) == 0 && y > bottomY) col = Grid;
                }
                px[y * W + x0] = col;
            }

            var spot = catalog ? catalog.SpotAt(bp) : null;
            float chance = spot != null ? 0.16f * Mathf.Clamp01(Left(spot) / Mathf.Max(1f, fc ? fc.spotStock : 3f)) + 0.01f : Left(null) > 0 ? 0.02f : 0f;
            if (rng.NextDouble() < chance)
            {
                float fd = (float)(0.6 + rng.NextDouble() * Mathf.Max(0.5f, depth - 1.0f));
                echoes.Add(new Vector3(0, fd, spot != null && rng.NextDouble() < 0.25 ? 1 : 0));
            }
            for (int i = echoes.Count - 1; i >= 0; i--)
            {
                var e = echoes[i]; e.x += 1; echoes[i] = e;
                float t = e.x / 9f;
                if (t > 1f) { echoes.RemoveAt(i); continue; }
                int y = top - Mathf.RoundToInt((e.y + 0.35f * (1f - 4f * (t - 0.5f) * (t - 0.5f))) * ppm);
                for (int k = 0; k < (int)e.z + 1; k++) Set(x0, y - k, k == 0 ? Fish : Bottom);
            }
            for (int y = top; y < H; y++) for (int x = Half + 1; x < W; x++) px[y * W + x] = Bg;
            DrawText(depth.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "M", W - 6 - 6 * 4 * fontScale, H - 6 - 5 * fontScale, Text);
            if (spot != null) DrawText("FISH " + Left(spot), Half + 6, H - 6 - 5 * fontScale, Fish);
        }

        static Color32 Lerp(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, Mathf.Clamp01(t));

        void Circle(int cx, int cy, int r, Color32 c)
        {
            for (int a = 0; a < 48; a++)
            {
                float ang = a / 48f * Mathf.PI * 2;
                int x = cx + Mathf.RoundToInt(Mathf.Cos(ang) * r), y = cy + Mathf.RoundToInt(Mathf.Sin(ang) * r);
                if (x < Half) Set(x, y, Lerp(px[Mathf.Clamp(y, 0, H - 1) * W + Mathf.Clamp(x, 0, W - 1)], c, 0.5f));
            }
        }

        void FishIcon(int x, int y, Color32 c, int k)
        {
            string[] g = { ".XX.X", "XXXXX", ".XX.X" };
            for (int j = 0; j < 3; j++) for (int i = 0; i < 5; i++) if (g[j][i] == 'X')
                for (int a = 0; a < k; a++) for (int b = 0; b < k; b++) Set(x + (i - 2) * k + a, y + (1 - j) * k + b, c);
        }

        void BoatIcon(int x, int y)
        {
            for (int j = 0; j < 14; j++)
            {
                int w = j < 5 ? j * 3 / 5 : 3;
                for (int i = -w; i <= w; i++) Set(x + i, y + 7 - j, Boat);
            }
        }

        void Arrow(int x, int y, Vector2 d, Color32 c, int scale)
        {
            var n = new Vector2(-d.y, d.x);
            for (int k = 0; k < 6 * scale; k++)
                for (int w = -k / 2; w <= k / 2; w++)
                    Set(x - Mathf.RoundToInt(d.x * k) + Mathf.RoundToInt(n.x * w), y - Mathf.RoundToInt(d.y * k) + Mathf.RoundToInt(n.y * w), c);
        }

        static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            ['0'] = "XXXX.XX.XX.XXXX", ['1'] = ".X.XX..X..X.XXX", ['2'] = "XXX..XXXXX..XXX", ['3'] = "XXX..XXXX..XXXX", ['4'] = "X.XX.XXXX..X..X",
            ['5'] = "XXXX..XXX..XXXX", ['6'] = "XXXX..XXXX.XXXX", ['7'] = "XXX..X..X..X..X", ['8'] = "XXXX.XXXXX.XXXX", ['9'] = "XXXX.XXXX..XXXX",
            ['.'] = "............X..", ['M'] = "X.XXXXX.XX.XX.X", ['F'] = "XXXX..XX.X..X..", ['I'] = "XXX.X..X..X.XXX", ['S'] = "XXXX..XXX..XXXX",
            ['H'] = "X.XX.XXXXX.XX.X", ['-'] = "......XXX......",
        };

        FishingController fc;

        public FishSpot Target { get; private set; }
        public float TargetDistance { get; private set; }
        public float TargetTime { get; private set; } = -1f;
        int Left(FishSpot spot) { if (!fc) fc = FindFirstObjectByType<FishingController>(); return fc ? fc.Stock(spot) : 9; }

        void DrawText(string s, int x, int y, Color32 c)
        {
            foreach (var ch in s)
            {
                if (Glyphs.TryGetValue(ch, out var g))
                    for (int j = 0; j < 5; j++)
                        for (int i = 0; i < 3; i++)
                            if (g[j * 3 + i] == 'X')
                                for (int a = 0; a < fontScale; a++) for (int b = 0; b < fontScale; b++) Set(x + i * fontScale + a, y + (4 - j) * fontScale + b, c);
                x += 4 * fontScale;
            }
        }
    }
}
