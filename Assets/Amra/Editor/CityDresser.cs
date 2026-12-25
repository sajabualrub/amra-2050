using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Amra.EditorTools
{
    /// <summary>
    /// Procedural "luxury pass" for Downtown Amra: palm boulevards, ornamental trees, designer street lights,
    /// textured asphalt / pavers / granite curbs, raised lit medians, and a signature arch footbridge.
    /// Every Dress* method is idempotent: it rebuilds its own group under AMRA_2050/Dressed and only
    /// disables (never deletes) the old blockout objects it replaces.
    /// </summary>
    public static class CityDresser
    {
        public const int Version = 9;
        const string MeshDir = "Assets/Amra/Meshes/City";
        const string TexDir = "Assets/Amra/Textures/City";
        const string MatDir = "Assets/Amra/Materials/City";

        // ------------------------------------------------------------------ mesh builder
        public class MB
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int>[] t;
            public MB(int subs) { t = new List<int>[subs]; for (int i = 0; i < subs; i++) t[i] = new List<int>(); }
            public int V(Vector3 p, Vector3 nn, Vector2 u) { v.Add(p); n.Add(nn); uv.Add(u); return v.Count - 1; }
            public void Tri(int s, int a, int b, int c) { t[s].Add(a); t[s].Add(b); t[s].Add(c); }
            public void Quad(int s, int a, int b, int c, int d) { Tri(s, a, b, c); Tri(s, a, c, d); }

            /// <summary>Tube along a poly-line. Radii per point. Optional end cap.</summary>
            public void Tube(int s, IList<Vector3> pts, IList<float> rad, int sides, float vScale, bool capEnd = true, float uScale = 1f)
            {
                int start = v.Count;
                float len = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    if (i > 0) len += Vector3.Distance(pts[i], pts[i - 1]);
                    Vector3 tg = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                    Vector3 side = Vector3.Cross(tg, Vector3.up);
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(tg, Vector3.forward);
                    side.Normalize();
                    Vector3 up2 = Vector3.Cross(side, tg);
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = k / (float)sides * Mathf.PI * 2f;
                        Vector3 d = side * Mathf.Cos(a) + up2 * Mathf.Sin(a);
                        V(pts[i] + d * rad[i], d, new Vector2(k / (float)sides * uScale, len * vScale));
                    }
                }
                for (int i = 0; i < pts.Count - 1; i++)
                    for (int k = 0; k < sides; k++)
                    {
                        int a = start + i * (sides + 1) + k, b = a + 1, c = b + sides + 1, d = a + sides + 1;
                        Quad(s, a, b, c, d);
                    }
                if (capEnd)
                {
                    Vector3 tg = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
                    int c0 = V(pts[pts.Count - 1], tg, new Vector2(0.5f, len * vScale));
                    int ring = start + (pts.Count - 1) * (sides + 1);
                    for (int k = 0; k < sides; k++) Tri(s, c0, ring + k, ring + k + 1);
                }
            }

            /// <summary>Axis-aligned (in a frame) box with per-face normals. UVs in metres * uvScale.</summary>
            public void Box(int s, Vector3 c, Vector3 size, Quaternion rot, float uvScale = 1f, int bottomSub = -1)
            {
                Vector3 h = size * 0.5f;
                Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var d in dirs)
                {
                    Vector3 a = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 b = Vector3.Cross(d, a);
                    Vector3 fc = Vector3.Scale(d, h);
                    Vector3 ea = Vector3.Scale(a, h), eb = Vector3.Scale(b, h);
                    float ua = ea.magnitude * 2f * uvScale, ub = eb.magnitude * 2f * uvScale;
                    Vector3 nn = rot * d;
                    int sub = (d == Vector3.down && bottomSub >= 0) ? bottomSub : s;
                    int i0 = V(c + rot * (fc - ea - eb), nn, new Vector2(0, 0));
                    int i1 = V(c + rot * (fc + ea - eb), nn, new Vector2(ua, 0));
                    int i2 = V(c + rot * (fc + ea + eb), nn, new Vector2(ua, ub));
                    int i3 = V(c + rot * (fc - ea + eb), nn, new Vector2(0, ub));
                    Quad(sub, i0, i1, i2, i3);
                }
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
                m.subMeshCount = t.Length;
                for (int s = 0; s < t.Length; s++)
                {
                    // make every triangle face along its vertex normals (Unity front face = Cross(b-a, c-a))
                    var tl = t[s];
                    for (int i = 0; i < tl.Count; i += 3)
                    {
                        Vector3 a = v[tl[i]], b = v[tl[i + 1]], c = v[tl[i + 2]];
                        Vector3 g = Vector3.Cross(b - a, c - a);
                        if (Vector3.Dot(g, n[tl[i]] + n[tl[i + 1]] + n[tl[i + 2]]) < 0f) { int tmp = tl[i + 1]; tl[i + 1] = tl[i + 2]; tl[i + 2] = tmp; }
                    }
                    m.SetTriangles(tl, s, false);
                }
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        // ------------------------------------------------------------------ asset helpers
        internal static void EnsureDir(string path)
        {
            var parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        internal static T Save<T>(T obj, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing)
            {
                if (obj is Mesh src && existing is Mesh dst)
                {
                    dst.Clear();
                    dst.indexFormat = src.indexFormat;
                    dst.SetVertices(src.vertices); dst.SetNormals(src.normals); dst.SetTangents(src.tangents);
                    var uv = new List<Vector2>(); src.GetUVs(0, uv); dst.SetUVs(0, uv);
                    dst.subMeshCount = src.subMeshCount;
                    for (int s = 0; s < src.subMeshCount; s++) dst.SetTriangles(src.GetTriangles(s), s, false);
                    dst.RecalculateBounds(); dst.UploadMeshData(false);
                    EditorUtility.SetDirty(dst);
                    return existing;
                }
                EditorUtility.CopySerialized(obj, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(obj, path);
            return obj;
        }

        internal static Material Mat(string name, Color color, float smooth, float metal, Texture2D albedo = null, Texture2D normal = null, Vector2? tiling = null)
        {
            EnsureDir(MatDir);
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (albedo) m.SetTexture("_BaseMap", albedo);
            if (normal) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            if (tiling.HasValue) { m.SetTextureScale("_BaseMap", tiling.Value); }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static void MakeCutout(Material m, float cutoff)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(m);
        }

        internal static Material Emissive(string name, Color baseCol, Color emit)
        {
            var m = Mat(name, baseCol, 0.6f, 0f);
            m.SetColor("_EmissionColor", emit);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Texture2D SaveTex(Texture2D t, string name)
        {
            EnsureDir(TexDir);
            return Save(t, TexDir + "/" + name + ".asset");
        }

        /// <summary>GLSL-style smoothstep (Mathf.SmoothStep is an interpolation between from/to, not this).</summary>
        internal static float SStep(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

        internal static float Hash(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 982451653; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        internal static float VNoise(float x, float y, int s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        /// <summary>Tileable fbm on a period of `period` cells.</summary>
        internal static float Fbm(float x, float y, int period, int oct, int seed)
        {
            float sum = 0f, amp = 0.5f, f = 1f;
            for (int o = 0; o < oct; o++)
            {
                int p = period * (int)f;
                float xx = x * f, yy = y * f;
                int xi = Mathf.FloorToInt(xx), yi = Mathf.FloorToInt(yy);
                float fx = xx - xi, fy = yy - yi;
                fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                int x0 = ((xi % p) + p) % p, y0 = ((yi % p) + p) % p, x1 = (x0 + 1) % p, y1 = (y0 + 1) % p;
                float a = Hash(x0, y0, seed + o), b = Hash(x1, y0, seed + o), c = Hash(x0, y1, seed + o), d = Hash(x1, y1, seed + o);
                sum += amp * Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
                amp *= 0.5f; f *= 2f;
            }
            return sum;
        }

        /// <summary>Normal map from a height field (RGB normal, A=1; URP unpacks RG-or-AG so this works).</summary>
        internal static Texture2D NormalFromHeight(float[,] h, float strength, string name)
        {
            int w = h.GetLength(0), hh = h.GetLength(1);
            var t = new Texture2D(w, hh, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color[w * hh];
            for (int y = 0; y < hh; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (h[(x + 1) % w, y] - h[(x - 1 + w) % w, y]) * strength;
                    float dy = (h[x, (y + 1) % hh] - h[x, (y - 1 + hh) % hh]) * strength;
                    var nn = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * w + x] = new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        /// <summary>Alpha-tested foliage loses coverage in small mips: boost alpha per mip level.</summary>
        internal static void FixCutoutMips(Texture2D t, float cutoff)
        {
            for (int m = 1; m < t.mipmapCount; m++)
            {
                var px = t.GetPixels(m);
                float k = 1f + 0.55f * m;
                for (int i = 0; i < px.Length; i++) px[i].a = Mathf.Clamp01(px[i].a * k);
                t.SetPixels(px, m);
            }
            t.Apply(false);
        }

        // ------------------------------------------------------------------ textures
        public static Texture2D FrondTexture()
        {
            const int W = 256, H = 512;
            var col = new Color[W * H];
            for (int i = 0; i < col.Length; i++) col[i] = new Color(0.18f, 0.28f, 0.1f, 0f);
            var rnd = new System.Random(7);
            void Plot(int x, int y, Color c) { if (x < 0 || y < 0 || x >= W || y >= H) return; col[y * W + x] = c; }
            // leaflets
            for (int y0 = 4; y0 < H - 6; y0 += 6)
            {
                float v = y0 / (float)H;
                for (int side = -1; side <= 1; side += 2)
                {
                    if (rnd.NextDouble() < 0.07) continue;
                    float len = (W / 2f - 4) * (0.92f + 0.08f * (float)rnd.NextDouble());
                    float slant = 34f + 10f * (float)rnd.NextDouble();
                    float g = (float)rnd.NextDouble();
                    var baseC = Color.Lerp(new Color(0.13f, 0.27f, 0.08f), new Color(0.32f, 0.42f, 0.14f), g * 0.7f + v * 0.3f);
                    if (rnd.NextDouble() < 0.06) baseC = Color.Lerp(baseC, new Color(0.55f, 0.48f, 0.22f), 0.6f);   // a few dry leaflets
                    int steps = (int)len;
                    for (int s = 0; s < steps; s++)
                    {
                        float f = s / (float)steps;
                        float th = Mathf.Lerp(2.6f, 0.7f, f);
                        float x = W / 2f + side * (3 + s);
                        float y = y0 + slant * f + 3f * f * f;
                        var c = Color.Lerp(baseC, baseC * 1.25f, f); c.a = 1f;
                        for (int k = -2; k <= 2; k++)
                            if (Mathf.Abs(k) <= th) Plot(Mathf.RoundToInt(x), Mathf.RoundToInt(y + k), c);
                    }
                }
            }
            // rachis
            for (int y = 0; y < H; y++)
            {
                float th = Mathf.Lerp(5f, 1.5f, y / (float)H);
                for (int x = (int)(W / 2 - th); x <= (int)(W / 2 + th); x++) Plot(x, y, new Color(0.36f, 0.38f, 0.18f, 1f));
            }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "PalmFrond", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            t.SetPixels(col); t.Apply(true);
            FixCutoutMips(t, 0.4f);
            return t;
        }

        public static Texture2D LeafClusterTexture()
        {
            const int S = 512;
            var col = new Color[S * S];
            for (int i = 0; i < col.Length; i++) col[i] = new Color(0.12f, 0.22f, 0.08f, 0f);
            var rnd = new System.Random(11);
            for (int n = 0; n < 900; n++)
            {
                // leaves fill a soft round blob
                float r = Mathf.Sqrt((float)rnd.NextDouble()) * 0.46f;
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float cx = 0.5f + Mathf.Cos(a) * r, cy = 0.5f + Mathf.Sin(a) * r;
                float ang = (float)rnd.NextDouble() * Mathf.PI;
                float L = 16f + 10f * (float)rnd.NextDouble(), Wd = L * 0.42f;
                float shade = 0.55f + 0.45f * (1f - r / 0.46f) * 0.4f + 0.45f * (float)rnd.NextDouble();
                var c = Color.Lerp(new Color(0.09f, 0.2f, 0.06f), new Color(0.3f, 0.46f, 0.15f), shade * 0.85f);
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                int x0 = (int)(cx * S - L), x1 = (int)(cx * S + L), y0 = (int)(cy * S - L), y1 = (int)(cy * S + L);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        if (x < 0 || y < 0 || x >= S || y >= S) continue;
                        float dx = x - cx * S, dy = y - cy * S;
                        float u = (dx * ca + dy * sa) / L, w = (-dx * sa + dy * ca) / Wd;
                        if (u * u + w * w > 1f) continue;
                        float vein = Mathf.Abs(w) < 0.12f ? 0.85f : 1f;
                        var cc = c * (0.85f + 0.3f * (u * 0.5f + 0.5f)) * vein; cc.a = 1f;
                        col[y * S + x] = cc;
                    }
            }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "LeafCluster", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            t.SetPixels(col); t.Apply(true);
            FixCutoutMips(t, 0.45f);
            return t;
        }

        static Texture2D BarkTexture(bool palm)
        {
            const int S = 256;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    float n = Fbm(u * 8, v * 8, 8, 4, palm ? 3 : 5);
                    float c;
                    if (palm)
                    {
                        // diamond leaf-base scars
                        float row = v * 8f, offs = (Mathf.FloorToInt(row) % 2) * 0.5f;
                        float du = Mathf.Abs(Mathf.Repeat(u * 6f + offs, 1f) - 0.5f) * 2f, dv = Mathf.Abs(Mathf.Repeat(row, 1f) - 0.5f) * 2f;
                        float d = du + dv;
                        c = 0.55f + 0.35f * SStep(0.7f, 1.0f, d) * -1f + 0.25f * n;
                        px[y * S + x] = new Color(0.47f, 0.38f, 0.28f) * (0.75f + c * 0.5f);
                    }
                    else
                    {
                        float ridge = Mathf.Abs(Mathf.Sin((u * 14f + n * 2.5f) * Mathf.PI));
                        c = 0.55f + 0.35f * ridge + 0.2f * n;
                        px[y * S + x] = new Color(0.33f, 0.27f, 0.22f) * c;
                    }
                    px[y * S + x].a = 1f;
                }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = palm ? "PalmBark" : "TreeBark", wrapMode = TextureWrapMode.Repeat };
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static void AsphaltTextures(out Texture2D albedo, out Texture2D normal)
        {
            const int S = 512;
            var px = new Color[S * S];
            var h = new float[S, S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    float big = Fbm(u * 4, v * 4, 4, 3, 21);
                    float fine = Hash(x, y, 9);
                    float stone = Hash(x / 2, y / 2, 13) > 0.93f ? 1f : 0f;   // aggregate chips
                    float tone = 0.16f + 0.05f * big + 0.05f * fine + 0.10f * stone;
                    px[y * S + x] = new Color(tone, tone, tone * 1.03f, 1f);
                    h[x, y] = fine * 0.5f + stone * 0.8f + big * 0.3f;
                }
            albedo = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "Asphalt_Albedo", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            albedo.SetPixels(px); albedo.Apply(true);
            normal = NormalFromHeight(h, 2.2f, "Asphalt_Normal");
        }

        static void PaverTextures(out Texture2D albedo, out Texture2D normal)
        {
            // 60x30 cm stone pavers in running bond, two warm tones (Amman/Amra limestone feel). Texture = 1.2 m.
            const int S = 512;
            var px = new Color[S * S];
            var h = new float[S, S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S * 2f, v = y / (float)S * 4f;   // 2 pavers across, 4 rows
                    int row = Mathf.FloorToInt(v);
                    float uu = u + (row % 2) * 0.5f;
                    int colI = Mathf.FloorToInt(uu);
                    float fu = uu - colI, fv = v - row;
                    float edge = Mathf.Min(Mathf.Min(fu, 1 - fu) * 2f, Mathf.Min(fv, 1 - fv)) ;
                    float joint = SStep(0.01f, 0.035f, edge);
                    float tileTone = Hash(colI * 13 + 5, row * 7 + 3, 31);
                    float n = Fbm(x / (float)S * 16, y / (float)S * 16, 16, 3, 33);
                    // calm, uniform Amman limestone: tiny tone shifts only, thin soft joints
                    var stone = Color.Lerp(new Color(0.80f, 0.75f, 0.67f), new Color(0.86f, 0.82f, 0.75f), tileTone) * (0.93f + 0.1f * n);
                    var c = Color.Lerp(new Color(0.62f, 0.59f, 0.54f), stone, joint); c.a = 1f;
                    px[y * S + x] = c;
                    h[x, y] = joint * 0.6f + n * 0.15f;
                }
            albedo = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "Paver_Albedo", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            albedo.SetPixels(px); albedo.Apply(true);
            normal = NormalFromHeight(h, 3f, "Paver_Normal");
        }

        static void HedgeTextures(out Texture2D albedo, out Texture2D normal)
        {
            // dense clipped boxwood: fine leaf speckle, two greens, deep gaps
            const int S = 256;
            var px = new Color[S * S]; var h = new float[S, S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n1 = Fbm(x / (float)S * 24, y / (float)S * 24, 24, 4, 91);
                    float n2 = Fbm(x / (float)S * 64, y / (float)S * 64, 64, 2, 92);
                    float leaf = SStep(0.35f, 0.65f, n2);
                    var c = Color.Lerp(new Color(0.07f, 0.17f, 0.06f), new Color(0.22f, 0.42f, 0.14f), leaf * (0.6f + 0.6f * n1));
                    c.a = 1; px[y * S + x] = c;
                    h[x, y] = leaf * 0.7f + n1 * 0.3f;
                }
            albedo = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "Hedge_Albedo", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            albedo.SetPixels(px); albedo.Apply(true);
            normal = NormalFromHeight(h, 4f, "Hedge_Normal");
        }

        static Texture2D GraniteTexture()
        {
            const int S = 256;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = Fbm(x / (float)S * 8, y / (float)S * 8, 8, 4, 41);
                    float speck = Hash(x, y, 43);
                    float tone = 0.62f + 0.15f * n + (speck > 0.9f ? -0.25f : speck < 0.08f ? 0.12f : 0f);
                    px[y * S + x] = new Color(tone, tone * 0.99f, tone * 0.97f, 1f);
                }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "Granite", wrapMode = TextureWrapMode.Repeat };
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        // ------------------------------------------------------------------ materials
        public class Mats
        {
            public Material hedge, bushes, palmBark, frond, bark, leaves, graphite, glow, asphalt, paver, granite, groundCover, white, glass, line, stoneCurb;
        }

        public static Mats BuildMaterials()
        {
            var m = new Mats();
            var frondTex = SaveTex(FrondTexture(), "PalmFrond");
            var leafTex = SaveTex(LeafClusterTexture(), "LeafCluster");
            var palmBark = SaveTex(BarkTexture(true), "PalmBark");
            var treeBark = SaveTex(BarkTexture(false), "TreeBark");
            AsphaltTextures(out var aAlb, out var aNrm);
            aAlb = SaveTex(aAlb, "Asphalt_Albedo"); aNrm = SaveTex(aNrm, "Asphalt_Normal");
            PaverTextures(out var pAlb, out var pNrm);
            pAlb = SaveTex(pAlb, "Paver_Albedo"); pNrm = SaveTex(pNrm, "Paver_Normal");
            var gran = SaveTex(GraniteTexture(), "Granite");

            m.palmBark = Mat("PalmBark", Color.white, 0.15f, 0f, palmBark);
            m.frond = Mat("PalmFrond", Color.white, 0.35f, 0f, frondTex);
            MakeCutout(m.frond, 0.4f);
            m.bark = Mat("TreeBark", Color.white, 0.12f, 0f, treeBark);
            m.leaves = Mat("TreeLeaves", Color.white, 0.3f, 0f, leafTex);
            MakeCutout(m.leaves, 0.45f);
            m.graphite = Mat("Graphite", new Color(0.13f, 0.14f, 0.15f), 0.72f, 0.85f);
            m.glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/LampGlow.mat");
            m.asphalt = Mat("Asphalt_Luxe", new Color(0.9f, 0.9f, 0.92f), 0.2f, 0f, aAlb, aNrm, new Vector2(103.5f, 103.5f));   // 4 m texture across the 414 m road slab
            m.paver = Mat("Paver", Color.white, 0.25f, 0f, pAlb, pNrm);
            m.granite = Mat("GraniteCurb", Color.white, 0.45f, 0f, gran);
            m.stoneCurb = Mat("GraniteDark", new Color(0.55f, 0.55f, 0.57f), 0.5f, 0f, gran);
            m.groundCover = Mat("GroundCover", Color.white, 0.25f, 0f, leafTex, null, new Vector2(1f, 1f));
            m.white = Mat("BridgeWhite", new Color(0.93f, 0.94f, 0.95f), 0.65f, 0.25f);
            m.glass = Mat("ClearGlass", new Color(0.62f, 0.78f, 0.84f, 0.28f), 0.96f, 0.1f);
            m.glass.SetFloat("_Surface", 1f); m.glass.SetFloat("_Blend", 0f);
            m.glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.glass.SetFloat("_ZWrite", 0f); m.glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.glass.renderQueue = (int)RenderQueue.Transparent; m.glass.SetOverrideTag("RenderType", "Transparent");
            m.glass.SetFloat("_Cull", 0f);
            m.bushes = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/MedianGrass.mat");
            HedgeTextures(out var hAlb, out var hNrm);
            hAlb = SaveTex(hAlb, "Hedge_Albedo"); hNrm = SaveTex(hNrm, "Hedge_Normal");
            m.hedge = Mat("Hedge", Color.white, 0.12f, 0f, hAlb, hNrm);
            m.line = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/RoadMarking.mat");
            return m;
        }

        // ------------------------------------------------------------------ palm
        public static Mesh PalmMesh(int seed, bool uniform = false)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var mb = new MB(2);
            float H = 7.5f + 2.5f * R();
            float bend = 0.4f + 0.6f * R();
            if (uniform) { H = 9f; bend = 0.08f; }   // the city's single street palm: tall, straight, identical
            float leanA = R() * Mathf.PI * 2f;
            var lean = new Vector3(Mathf.Cos(leanA), 0, Mathf.Sin(leanA));
            var pts = new List<Vector3>(); var rad = new List<float>();
            int segs = 36;
            for (int i = 0; i <= segs; i++)
            {
                float f = i / (float)segs, y = f * H;
                pts.Add(new Vector3(0, y, 0) + lean * bend * f * f);
                float r = Mathf.Lerp(0.3f, 0.2f, f) + 0.16f * Mathf.Exp(-y * 2.5f);
                r *= 1f + 0.06f * Mathf.Abs(Mathf.Sin(y * 5.5f * Mathf.PI));
                rad.Add(r);
            }
            mb.Tube(0, pts, rad, 12, 0.5f, false, 2f);
            Vector3 top = pts[pts.Count - 1];
            // crown boot (fibrous swelling below the fronds)
            var bp = new List<Vector3> { top - Vector3.up * 0.9f, top - Vector3.up * 0.45f, top, top + Vector3.up * 0.35f };
            var br = new List<float> { 0.22f, 0.38f, 0.36f, 0.12f };
            mb.Tube(0, bp, br, 12, 0.5f, true, 2f);

            int fronds = 20 + rnd.Next(6);
            for (int fi = 0; fi < fronds; fi++)
            {
                float az = fi / (float)fronds * Mathf.PI * 2f + R() * 0.3f;
                int ring = fi % 3;
                float el = ring == 0 ? 0.75f + 0.2f * R() : ring == 1 ? 0.3f + 0.2f * R() : -0.05f + 0.15f * R();
                float L = 3.4f + 1.2f * R();
                float droop = ring == 0 ? 1.0f : ring == 1 ? 1.8f : 2.4f;
                var d0 = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                var side0 = Vector3.Cross(d0, Vector3.up).normalized;
                float twist = (R() - 0.5f) * 0.6f;
                const int S = 10;
                int baseIdx = mb.v.Count;
                for (int s = 0; s <= S; s++)
                {
                    float t = s / (float)S;
                    Vector3 p = top + Vector3.up * 0.15f + d0 * L * t - Vector3.up * droop * t * t;
                    Vector3 tg = (d0 * L - Vector3.up * droop * 2f * t).normalized;
                    Vector3 side = Quaternion.AngleAxis(twist * t * Mathf.Rad2Deg, tg) * side0;
                    Vector3 nrm = Vector3.Cross(side, tg).normalized; if (nrm.y < 0) nrm = -nrm;
                    float w = 0.75f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 0.9f + 0.08f))), 0.55f) + 0.04f * (1f - 0.25f * t);
                    float fold = 0.35f * w;   // V-fold of the leaflets
                    Vector3 l = p - side * w - nrm * fold, r = p + side * w - nrm * fold;
                    Vector3 nl = (nrm + side * 0.4f).normalized, nr = (nrm - side * 0.4f).normalized;
                    mb.V(l, nl, new Vector2(0f, t));
                    mb.V(p, nrm, new Vector2(0.5f, t));
                    mb.V(r, nr, new Vector2(1f, t));
                }
                for (int s = 0; s < S; s++)
                {
                    int a = baseIdx + s * 3;
                    mb.Quad(1, a, a + 1, a + 4, a + 3);
                    mb.Quad(1, a + 1, a + 2, a + 5, a + 4);
                }
            }
            return mb.Build("Palm_" + seed);
        }

        // ------------------------------------------------------------------ ornamental tree
        public static Mesh TreeMesh(int seed)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var mb = new MB(2);
            float trunkH = 2.4f + 0.6f * R();
            var tp = new List<Vector3>(); var tr = new List<float>();
            for (int i = 0; i <= 6; i++) { float f = i / 6f; tp.Add(new Vector3(0.1f * Mathf.Sin(f * 3f + seed), f * trunkH, 0)); tr.Add(Mathf.Lerp(0.2f, 0.14f, f) + 0.08f * Mathf.Exp(-f * 8f)); }
            mb.Tube(0, tp, tr, 9, 0.6f, false);
            Vector3 fork = tp[tp.Count - 1];
            var crownC = fork + Vector3.up * 2.3f;
            for (int b = 0; b < 4; b++)
            {
                float a = b / 4f * Mathf.PI * 2f + R();
                var dir = new Vector3(Mathf.Cos(a) * 0.6f, 1f, Mathf.Sin(a) * 0.6f).normalized;
                var bp = new List<Vector3> { fork, fork + dir * 1.2f, fork + dir * 2.2f + Vector3.up * 0.3f };
                mb.Tube(0, bp, new List<float> { 0.12f, 0.08f, 0.04f }, 7, 0.6f, true);
            }
            // foliage: leaf-cluster cards on an ellipsoid shell, normals pointing out of the crown (soft round shading)
            float rx = 2.5f + 0.5f * R(), ry = 2.0f + 0.4f * R();
            int cards = 46;
            for (int c = 0; c < cards; c++)
            {
                float u = R(), v = R();
                float th = u * Mathf.PI * 2f, ph = Mathf.Acos(2f * v - 1f);
                var dir = new Vector3(Mathf.Sin(ph) * Mathf.Cos(th), Mathf.Cos(ph) * 0.9f, Mathf.Sin(ph) * Mathf.Sin(th));
                float shell = 0.65f + 0.35f * R();
                var p = crownC + new Vector3(dir.x * rx, dir.y * ry, dir.z * rx) * shell;
                if (p.y < fork.y + 0.6f) p.y = fork.y + 0.6f + R() * 0.4f;
                float size = 1.9f + 0.8f * R();
                var q = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir : Vector3.up) * Quaternion.Euler(0, 0, R() * 360f);
                Vector3 ax = q * Vector3.right * size * 0.5f, ay = q * Vector3.up * size * 0.5f;
                var nrm = (p - crownC).normalized;
                int i0 = mb.V(p - ax - ay, nrm, new Vector2(0, 0));
                int i1 = mb.V(p + ax - ay, nrm, new Vector2(1, 0));
                int i2 = mb.V(p + ax + ay, nrm, new Vector2(1, 1));
                int i3 = mb.V(p - ax + ay, nrm, new Vector2(0, 1));
                mb.Quad(1, i0, i1, i2, i3);
            }
            return mb.Build("Tree_" + seed);
        }

        public static Mesh ShrubMesh(int seed)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var mb = new MB(1);
            var cen = new Vector3(0, 0.35f, 0);
            for (int c = 0; c < 18; c++)
            {
                float th = R() * Mathf.PI * 2f, ph = Mathf.Acos(R());   // upper hemisphere
                var dir = new Vector3(Mathf.Sin(ph) * Mathf.Cos(th), Mathf.Cos(ph), Mathf.Sin(ph) * Mathf.Sin(th));
                var p = cen + new Vector3(dir.x * 0.7f, dir.y * 0.45f, dir.z * 0.7f) * (0.6f + 0.4f * R());
                float size = 0.75f + 0.35f * R();
                var q = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, R() * 360f);
                Vector3 ax = q * Vector3.right * size * 0.5f, ay = q * Vector3.up * size * 0.5f;
                int i0 = mb.V(p - ax - ay, dir, new Vector2(0, 0)), i1 = mb.V(p + ax - ay, dir, new Vector2(1, 0));
                int i2 = mb.V(p + ax + ay, dir, new Vector2(1, 1)), i3 = mb.V(p - ax + ay, dir, new Vector2(0, 1));
                mb.Quad(0, i0, i1, i2, i3);
            }
            return mb.Build("Shrub");
        }

        // ------------------------------------------------------------------ street light
        public static Mesh StreetLightMesh()
        {
            var mb = new MB(2);
            // plinth
            mb.Tube(0, new List<Vector3> { Vector3.zero, new Vector3(0, 0.55f, 0) }, new List<float> { 0.2f, 0.17f }, 16, 1f, true);
            // tapered pole
            var pp = new List<Vector3>(); var pr = new List<float>();
            for (int i = 0; i <= 8; i++) { float f = i / 8f; pp.Add(new Vector3(0, 0.5f + f * 8.3f, 0)); pr.Add(Mathf.Lerp(0.12f, 0.065f, f)); }
            mb.Tube(0, pp, pr, 16, 1f, false);
            // swan-neck arm reaching over the road (+Z)
            var ap = new List<Vector3>(); var ar = new List<float>();
            for (int i = 0; i <= 12; i++)
            {
                float f = i / 12f, a = f * Mathf.PI * 0.5f;
                ap.Add(new Vector3(0, 8.8f + Mathf.Sin(a) * 0.9f, (1 - Mathf.Cos(a)) * 0.9f + f * 1.3f));
                ar.Add(Mathf.Lerp(0.065f, 0.05f, f));
            }
            mb.Tube(0, ap, ar, 12, 1f, true);
            Vector3 end = ap[ap.Count - 1];
            // blade luminaire: graphite top, glowing underside
            var head = end + new Vector3(0, -0.02f, 0.45f);
            mb.Box(0, head, new Vector3(0.36f, 0.07f, 1.05f), Quaternion.Euler(-4f, 0, 0), 1f, 1);
            // vertical LED accent strip on the sidewalk side of the pole
            mb.Box(1, new Vector3(0, 2.6f, -0.11f), new Vector3(0.035f, 3.2f, 0.03f), Quaternion.identity);
            return mb.Build("StreetLight_Luxe");
        }

        // ------------------------------------------------------------------ helpers for placement
        internal static Transform Group(string name)
        {
            var root = GameObject.Find("AMRA_2050").transform;
            var dressed = root.Find("Dressed");
            if (!dressed) { dressed = new GameObject("Dressed").transform; dressed.SetParent(root, false); }
            var old = dressed.Find(name);
            if (old) Object.DestroyImmediate(old.gameObject);
            var g = new GameObject(name).transform;
            g.SetParent(dressed, false);
            return g;
        }

        internal static GameObject Place(Transform parent, string name, Mesh mesh, Material[] mats, Vector3 pos, Quaternion rot, Vector3 scale, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        internal static Bounds CubeBounds(Transform t)
        {
            var sc = t.lossyScale;
            return new Bounds(t.position, new Vector3(Mathf.Abs(sc.x), Mathf.Abs(sc.y), Mathf.Abs(sc.z)));
        }

        internal static float GroundY(Vector3 p, float fallback)
        {
            Physics.SyncTransforms();
            if (Physics.Raycast(new Vector3(p.x, 80f, p.z), Vector3.down, out var hit, 200f)) return hit.point.y;
            return fallback;
        }

        // ------------------------------------------------------------------ dress: vegetation
        // Uniform planting plan: ONE palm model, one size, one orientation, on a strict 12 m rhythm.
        // Median palms and sidewalk palms share the same grid (s = 12k + 6) so every row lines up.
        public const float PalmStep = 12f;
        static readonly float[] RoadLines = { -120.5f, 0f, 120.5f };
        static float RoadHalf(float line) => Mathf.Abs(line) < 1f ? 11.5f : 6f;
        static readonly Vector3[] BridgeSpots = { new Vector3(-62f, 0, 0), new Vector3(0, 0, 62f) };

        static bool NearCrossing(float s, float clearance)
        {
            foreach (var c in RoadLines) if (Mathf.Abs(s - c) < RoadHalf(c) + clearance) return true;
            return false;
        }

        static bool Blocked(Vector3 p, List<Vector3> lamps)
        {
            foreach (var l in lamps) if ((new Vector3(l.x, 0, l.z) - new Vector3(p.x, 0, p.z)).sqrMagnitude < 4.5f * 4.5f) return true;
            foreach (var b in BridgeSpots) if (Mathf.Abs(p.x - b.x) < 22f && Mathf.Abs(p.z - b.z) < 22f) return true;
            foreach (var h in Physics.OverlapSphere(new Vector3(p.x, 3f, p.z), 2.2f))
            {
                if (!h.enabled || !h.gameObject.activeInHierarchy) continue;
                if (h.transform.IsChildOf(GameObject.Find("AMRA_2050/Dressed").transform)) continue;
                return true;   // a building, a wall, a landmark: no tree here
            }
            return false;
        }

        public static string DressVegetation(Mats m)
        {
            EnsureDir(MeshDir);
            var palms = new Mesh[4];
            for (int i = 0; i < palms.Length; i++) palms[i] = Save(PalmMesh(100 + i, i == 0), MeshDir + "/Palm_" + i + ".asset");
            var palm = palms[0];
            var root = GameObject.Find("AMRA_2050").transform;
            foreach (Transform t in root.Find("Vegetation")) t.gameObject.SetActive(false);
            var g = Group("Trees");
            Physics.SyncTransforms();
            var lamps = new List<Vector3>();
            foreach (Transform t in root.Find("StreetFurniture")) if (t.name.StartsWith("LampPole")) lamps.Add(t.position);
            var mats = new[] { m.palmBark, m.frond };
            var rot = Quaternion.identity;
            int nMed = 0, nSide = 0, nPark = 0;
            const float Y = 0.2f + 0.12f;

            void Plant(Vector3 p, ref int counter)
            {
                Place(g, "Palm", palm, mats, new Vector3(p.x, Y, p.z), rot, Vector3.one);
                counter++;
            }

            foreach (float line in RoadLines)
                for (int axis = 0; axis < 2; axis++)
                {
                    bool boulevard = Mathf.Abs(line) < 1f;
                    float half = RoadHalf(line);
                    for (float s = -204f + 6f; s <= 204f; s += PalmStep)
                    {
                        if (NearCrossing(s, 7f)) continue;
                        // centre median (boulevards only)
                        if (boulevard)
                        {
                            var mp = axis == 0 ? new Vector3(s, 0, line) : new Vector3(line, 0, s);
                            if (!Blocked(mp, new List<Vector3>())) Plant(mp, ref nMed);
                        }
                        // both sidewalks, 2.2 m behind the kerb
                        foreach (int side in new[] { -1, 1 })
                        {
                            float off = line + side * (half + 2.2f);
                            var sp = axis == 0 ? new Vector3(s, 0, off) : new Vector3(off, 0, s);
                            if (!Blocked(sp, lamps)) Plant(sp, ref nSide);
                        }
                    }
                }

            // Central Park: a single clean ring of palms just inside the lawn edge
            var park = root.Find("Landmarks/Landmark_CentralPark/Lawn");
            if (park)
            {
                var b = CubeBounds(park);
                float inset = 4f;
                float x0 = b.min.x + inset, x1 = b.max.x - inset, z0 = b.min.z + inset, z1 = b.max.z - inset;
                Vector3 c = b.center;
                for (float x = x0; x <= x1 + 0.1f; x += PalmStep * 0.75f)
                    foreach (float z in new[] { z0, z1 }) TryPark(new Vector3(x, 0, z));
                for (float z = z0 + PalmStep * 0.75f; z < z1 - 0.1f; z += PalmStep * 0.75f)
                    foreach (float x in new[] { x0, x1 }) TryPark(new Vector3(x, 0, z));
                void TryPark(Vector3 p)
                {
                    float dx = p.x - c.x, dz = p.z - c.z;
                    if (Mathf.Abs(dx - dz) < 6f || Mathf.Abs(dx + dz) < 6f) return;   // keep the diagonal paths clear
                    Place(g, "Palm", palm, mats, new Vector3(p.x, b.max.y, p.z), rot, Vector3.one);
                    nPark++;
                }
            }
            return "palms: median " + nMed + ", sidewalk " + nSide + ", park " + nPark;
        }

        // ------------------------------------------------------------------ dress: street lights
        public static string DressStreetLights(Mats m)
        {
            var mesh = Save(StreetLightMesh(), MeshDir + "/StreetLight_Luxe.asset");
            var root = GameObject.Find("AMRA_2050").transform;
            var furn = root.Find("StreetFurniture");
            var lights = root.Find("LampLights").Cast<Transform>().ToList();
            var g = Group("StreetLights");
            int n = 0;
            foreach (Transform t in furn)
            {
                if (t.name.StartsWith("LampHead")) { t.gameObject.SetActive(false); continue; }
                if (!t.name.StartsWith("LampPole")) continue;
                Vector3 p = t.position; p.y = 0f;
                // face the nearest road centre line: roads run along x=0/±120.5 and z=0/±120.5
                float[] lines = { -120.5f, 0f, 120.5f };
                float bx = lines.OrderBy(l => Mathf.Abs(p.x - l)).First(), bz = lines.OrderBy(l => Mathf.Abs(p.z - l)).First();
                Vector3 dir = Mathf.Abs(p.x - bx) < Mathf.Abs(p.z - bz) ? new Vector3(Mathf.Sign(bx - p.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(bz - p.z));
                float gy = 0.2f;   // sidewalk level (old pole colliders would catch a raycast)
                var rot = Quaternion.LookRotation(dir, Vector3.up);
                var go = Place(g, "StreetLight", mesh, new[] { m.graphite, m.glow }, new Vector3(p.x, gy, p.z), rot, Vector3.one);
                var light = lights.OrderBy(l => (new Vector3(l.position.x, 0, l.position.z) - p).sqrMagnitude).FirstOrDefault();
                if (light && (new Vector3(light.position.x, 0, light.position.z) - p).magnitude < 6f)
                {
                    light.position = go.transform.TransformPoint(new Vector3(0, 9.35f, 2.65f));
                    light.rotation = Quaternion.LookRotation(Vector3.down, dir);
                    lights.Remove(light);
                }
                t.gameObject.SetActive(false);
                n++;
            }
            return "street lights " + n;
        }

        // ------------------------------------------------------------------ dress: roads, curbs, medians, pavers
        public static string DressRoads(Mats m)
        {
            var root = GameObject.Find("AMRA_2050").transform;
            var roads = root.Find("Roads");
            var asphalt = roads.Find("Asphalt");
            float roadTop = asphalt ? asphalt.GetComponent<Renderer>().bounds.max.y : 0.1f;
            if (asphalt)
            {
                var r = asphalt.GetComponent<Renderer>();
                r.sharedMaterial = m.asphalt;
                // the asphalt is one 414 m cube: tile the 4 m texture across it
                m.asphalt.SetTextureScale("_BaseMap", new Vector2(asphalt.lossyScale.x / 4f, asphalt.lossyScale.z / 4f));
            }
            var g = Group("Streetscape");
            var curbG = new GameObject("Curbs").transform; curbG.SetParent(g, false);
            var medG = new GameObject("Medians").transform; medG.SetParent(g, false);
            var lineG = new GameObject("Lines").transform; lineG.SetParent(g, false);

            // paver sidewalks with world-scaled UVs + granite curbs around every block plate
            int plates = 0;
            var blocks = root.Find("Blocks");
            var curbMB = new MB(1);
            foreach (Transform t in blocks)
            {
                if (!t.name.StartsWith("BlockPlate")) continue;
                var r = t.GetComponent<Renderer>(); if (!r) continue;
                var b = CubeBounds(t);   // works even after the plate was disabled by an earlier run
                var mb = new MB(1);
                float top = b.max.y + 0.02f;   // ~17 cm curb above the asphalt; lawns and plazas stay on top
                Vector3 c = new Vector3(b.center.x, (b.min.y + top) * 0.5f - 0.05f, b.center.z);
                Vector3 size = new Vector3(b.size.x, top - b.min.y + 0.1f, b.size.z);
                mb.Box(0, Vector3.zero, size, Quaternion.identity, 1f / 1.2f);
                // world-anchored UVs on the top face so pavers line up across plates
                for (int i = 0; i < mb.v.Count; i++) if (mb.n[i].y > 0.5f) mb.uv[i] = new Vector2((mb.v[i].x + c.x) / 1.2f, (mb.v[i].z + c.z) / 1.2f);
                var mesh = Save(mb.Build("Sidewalk_" + t.name), MeshDir + "/Sidewalk_" + t.name + ".asset");
                var go = Place(g, "Sidewalk_" + t.name, mesh, new[] { m.paver }, c, Quaternion.identity, Vector3.one, false);
                go.AddComponent<BoxCollider>().size = size;
                t.gameObject.SetActive(false);
                // curb ring
                float cw = 0.32f, ch = 0.2f, cy = top - ch * 0.5f + 0.02f;
                curbMB.Box(0, new Vector3(b.center.x, cy, b.max.z - cw * 0.5f), new Vector3(b.size.x, ch, cw), Quaternion.identity, 1f);
                curbMB.Box(0, new Vector3(b.center.x, cy, b.min.z + cw * 0.5f), new Vector3(b.size.x, ch, cw), Quaternion.identity, 1f);
                curbMB.Box(0, new Vector3(b.max.x - cw * 0.5f, cy, b.center.z), new Vector3(cw, ch, b.size.z), Quaternion.identity, 1f);
                curbMB.Box(0, new Vector3(b.min.x + cw * 0.5f, cy, b.center.z), new Vector3(cw, ch, b.size.z), Quaternion.identity, 1f);
                plates++;
            }
            var curbMesh = Save(curbMB.Build("Curbs"), MeshDir + "/Curbs.asset");
            Place(curbG, "Curbs", curbMesh, new[] { m.granite }, Vector3.zero, Quaternion.identity, Vector3.one, false);

            // raised planted medians with granite edging and an LED line along each side
            var medMB = new MB(3);
            var hedges = new List<(bool alongX, float mid, float len, float across, float y)>();
            int meds = 0;
            foreach (Transform t in roads)
            {
                if (!t.name.StartsWith("Median")) continue;
                var b = CubeBounds(t);
                bool alongX = b.size.x > b.size.z;
                float L = alongX ? b.size.x : b.size.z, W = 2.4f;
                Vector3 c = new Vector3(b.center.x, b.max.y, b.center.z);
                var rot = alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0);
                // granite planter walls
                medMB.Box(0, c + rot * new Vector3(0, 0.15f, W * 0.5f - 0.15f), new Vector3(L, 0.36f, 0.3f), rot, 1f);
                medMB.Box(0, c + rot * new Vector3(0, 0.15f, -W * 0.5f + 0.15f), new Vector3(L, 0.36f, 0.3f), rot, 1f);
                medMB.Box(0, c + rot * new Vector3(L * 0.5f - 0.15f, 0.15f, 0), new Vector3(0.3f, 0.36f, W), rot, 1f);
                medMB.Box(0, c + rot * new Vector3(-L * 0.5f + 0.15f, 0.15f, 0), new Vector3(0.3f, 0.36f, W), rot, 1f);
                // planting bed
                medMB.Box(1, c + rot * new Vector3(0, 0.12f, 0), new Vector3(L - 0.6f, 0.26f, W - 0.6f), rot, 0.5f);
                // LED lines at the base of the walls (glow in the evening)
                medMB.Box(2, c + rot * new Vector3(0, 0.03f, W * 0.5f + 0.01f), new Vector3(L - 0.4f, 0.04f, 0.03f), rot, 1f);
                medMB.Box(2, c + rot * new Vector3(0, 0.03f, -W * 0.5f - 0.01f), new Vector3(L - 0.4f, 0.04f, 0.03f), rot, 1f);
                // one continuous clipped hedge, opened only around each palm trunk (palms sit on s = 12k + 6)
                {
                    float sMin = (alongX ? c.x : c.z) - L * 0.5f + 0.8f, sMax = (alongX ? c.x : c.z) + L * 0.5f - 0.8f;
                    float a0 = sMin;
                    for (float s = Mathf.Floor((sMin - 6f) / 12f) * 12f + 6f; s <= sMax + 12f; s += 12f)
                    {
                        float g0 = s - 1.3f, g1 = s + 1.3f;
                        float b0 = a0, b1 = Mathf.Min(g0, sMax);
                        if (b1 - b0 > 0.6f) hedges.Add((alongX, (b0 + b1) * 0.5f, b1 - b0, alongX ? c.z : c.x, c.y));
                        a0 = Mathf.Max(a0, g1);
                    }
                    if (sMax - a0 > 0.6f) hedges.Add((alongX, (a0 + sMax) * 0.5f, sMax - a0, alongX ? c.z : c.x, c.y));
                }
                t.gameObject.SetActive(false);
                meds++;
            }
            var medMesh = Save(medMB.Build("Medians"), MeshDir + "/Medians.asset");
            var hedgeMB = new MB(1);
            foreach (var h in hedges)
            {
                Vector3 hc = h.alongX ? new Vector3(h.mid, h.y + 0.55f, h.across) : new Vector3(h.across, h.y + 0.55f, h.mid);
                Vector3 hs = h.alongX ? new Vector3(h.len, 0.7f, 1.3f) : new Vector3(1.3f, 0.7f, h.len);
                hedgeMB.Box(0, hc, hs, Quaternion.identity, 1f / 1.5f);
            }
            var hedgeMesh = Save(hedgeMB.Build("Hedges"), MeshDir + "/Hedges.asset");
            Place(medG, "Hedges", hedgeMesh, new[] { m.hedge }, Vector3.zero, Quaternion.identity, Vector3.one, true);
            Place(medG, "Medians", medMesh, new[] { m.stoneCurb, m.bushes ? m.bushes : m.groundCover, m.glow }, Vector3.zero, Quaternion.identity, Vector3.one, false);

            // solid edge lines along every curb face (0.15 m wide, 0.5 m inside the curb), broken at intersections
            var lineMB = new MB(1);
            float[] edgesMain = { -11.5f + 0.5f, 11.5f - 0.5f };
            float[] edgesSide = { -126.5f + 0.5f, -114.5f - 0.5f, 114.5f + 0.5f, 126.5f - 0.5f };
            float[][] spans = { new[] { -193.5f, -126.5f }, new[] { -114.5f, -11.5f }, new[] { 11.5f, 114.5f }, new[] { 126.5f, 193.5f } };
            void Line(bool alongX, float off, float a, float bb)
            {
                float len = bb - a - 1f, mid = (a + bb) * 0.5f;
                if (len <= 0) return;
                var cc = alongX ? new Vector3(mid, roadTop + 0.006f, off) : new Vector3(off, roadTop + 0.006f, mid);
                var sz = alongX ? new Vector3(len, 0.01f, 0.15f) : new Vector3(0.15f, 0.01f, len);
                lineMB.Box(0, cc, sz, Quaternion.identity, 1f);
            }
            foreach (var sp in spans)
                foreach (var off in edgesMain.Concat(edgesSide).Concat(new[] { -1.45f, 1.45f }))
                {
                    Line(true, off, sp[0], sp[1]);
                    Line(false, off, sp[0], sp[1]);
                }
            // zebra crossings at the 8 outer intersections (the centre one already has them)
            float[] xs = { -120.5f, 0f, 120.5f };
            foreach (var ix in xs)
                foreach (var iz in xs)
                {
                    if (ix == 0f && iz == 0f) continue;
                    float hwX = ix == 0f ? 11.5f : 6f, hwZ = iz == 0f ? 11.5f : 6f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // crossing across the road that runs along z (at x = ix), placed just beyond the junction
                        for (float s = -hwX + 0.6f; s < hwX - 0.4f; s += 1.0f)
                        {
                            lineMB.Box(0, new Vector3(ix + s + 0.25f, roadTop + 0.006f, iz + side * (hwZ + 2.2f)), new Vector3(0.5f, 0.01f, 3f), Quaternion.identity, 1f);
                            lineMB.Box(0, new Vector3(ix + side * (hwX + 2.2f), roadTop + 0.006f, iz + s + 0.25f), new Vector3(3f, 0.01f, 0.5f), Quaternion.identity, 1f);
                        }
                    }
                }
            var lineMesh = Save(lineMB.Build("RoadLines"), MeshDir + "/RoadLines.asset");
            Place(lineG, "RoadLines", lineMesh, new[] { m.line }, Vector3.zero, Quaternion.identity, Vector3.one, false);
            return "road top " + roadTop.ToString("F3") + ", sidewalks " + plates + ", medians " + meds + ", line verts " + lineMesh.vertexCount;
        }

        // ------------------------------------------------------------------ dress: signature arch footbridge
        public static Mesh BridgeMesh(float span, float deckY)
        {
            var mb = new MB(4);   // 0 white steel, 1 glass, 2 glow, 3 graphite
            float hw = 2.4f, half = span * 0.5f;
            // deck: slim box, slight camber
            const int N = 24;
            for (int i = 0; i < N; i++)
            {
                float z0 = -half + span * i / N, z1 = -half + span * (i + 1) / N;
                float y0 = deckY + 0.35f * (1 - Mathf.Pow(z0 / half, 2)), y1 = deckY + 0.35f * (1 - Mathf.Pow(z1 / half, 2));
                var c = new Vector3(0, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
                float ang = -Mathf.Atan2(y1 - y0, z1 - z0) * Mathf.Rad2Deg;
                var rot = Quaternion.Euler(ang, 0, 0);
                mb.Box(0, c, new Vector3(hw * 2f, 0.45f, (z1 - z0) + 0.02f), rot, 0.5f);
                // glass balustrades
                mb.Box(1, c + rot * new Vector3(hw - 0.05f, 0.78f, 0), new Vector3(0.03f, 1.1f, (z1 - z0) + 0.01f), rot, 1f);
                mb.Box(1, c + rot * new Vector3(-hw + 0.05f, 0.78f, 0), new Vector3(0.03f, 1.1f, (z1 - z0) + 0.01f), rot, 1f);
                // LED line under both deck edges
                mb.Box(2, c + rot * new Vector3(hw - 0.08f, -0.24f, 0), new Vector3(0.06f, 0.04f, (z1 - z0) + 0.01f), rot, 1f);
                mb.Box(2, c + rot * new Vector3(-hw + 0.08f, -0.24f, 0), new Vector3(0.06f, 0.04f, (z1 - z0) + 0.01f), rot, 1f);
            }
            // handrails
            for (int s = -1; s <= 1; s += 2)
            {
                var hp = new List<Vector3>(); var hr = new List<float>();
                for (int i = 0; i <= N; i++) { float z = -half + span * i / N; hp.Add(new Vector3(s * (hw - 0.05f), deckY + 0.35f * (1 - Mathf.Pow(z / half, 2)) + 1.36f, z)); hr.Add(0.035f); }
                mb.Tube(3, hp, hr, 8, 1f, true);
            }
            // inclined arch (leans 14 degrees out of plane) with hangers to the deck edge
            var arch = new List<Vector3>(); var ar = new List<float>();
            float rise = 11f;
            var lean = Quaternion.Euler(0, 0, -14f);
            for (int i = 0; i <= 40; i++)
            {
                float f = i / 40f, z = -half - 1.5f + (span + 3f) * f;
                float y = rise * Mathf.Sin(Mathf.PI * f);
                arch.Add(new Vector3(-hw - 0.4f, deckY - 0.4f, 0) + lean * new Vector3(0, y, z));
                ar.Add(0.38f - 0.12f * Mathf.Sin(Mathf.PI * f));
            }
            mb.Tube(0, arch, ar, 16, 0.25f, true);
            // LED line riding on top of the arch (lights up at night)
            var led = new List<Vector3>(); var lr = new List<float>();
            for (int i = 0; i < arch.Count; i++)
            {
                Vector3 tg = (arch[Mathf.Min(i + 1, arch.Count - 1)] - arch[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 outward = Vector3.Cross(tg, lean * Vector3.right).normalized;
                if (outward.y < 0) outward = -outward;
                led.Add(arch[i] + outward * (ar[i] + 0.02f));
                lr.Add(0.06f);
            }
            mb.Tube(2, led, lr, 6, 1f, true);
            for (int i = 4; i <= 36; i += 2)
            {
                var a = arch[i];
                float z = a.z;
                if (Mathf.Abs(z) > half - 0.5f) continue;
                var d = new Vector3(hw - 0.05f, deckY + 0.35f * (1 - Mathf.Pow(z / half, 2)) - 0.1f, z);
                mb.Tube(3, new List<Vector3> { a, d }, new List<float> { 0.025f, 0.025f }, 6, 1f, false);
            }
            // arch footing glows (lit plinths)
            mb.Box(2, new Vector3(-hw - 0.4f, deckY - 0.5f, -half - 1.5f), new Vector3(1.2f, 0.12f, 1.2f), Quaternion.identity, 1f);
            mb.Box(2, new Vector3(-hw - 0.4f, deckY - 0.5f, half + 1.5f), new Vector3(1.2f, 0.12f, 1.2f), Quaternion.identity, 1f);
            return mb.Build("ArchBridge");
        }

        public static Mesh BridgeTowerMesh(float h)
        {
            var mb = new MB(4);
            // glass lift core with a white frame and a glowing crown band
            mb.Box(1, new Vector3(0, h * 0.5f, 0), new Vector3(3.6f, h, 3.6f), Quaternion.identity, 0.5f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    mb.Box(0, new Vector3(sx * 1.8f, h * 0.5f, sz * 1.8f), new Vector3(0.22f, h, 0.22f), Quaternion.identity, 1f);
            mb.Box(0, new Vector3(0, h + 0.25f, 0), new Vector3(4.2f, 0.5f, 4.2f), Quaternion.identity, 1f);
            mb.Box(2, new Vector3(0, h - 0.05f, 0), new Vector3(3.9f, 0.1f, 3.9f), Quaternion.identity, 1f);
            mb.Box(3, new Vector3(0, 0.08f, 0), new Vector3(4.4f, 0.16f, 4.4f), Quaternion.identity, 1f);
            return mb.Build("BridgeTower");
        }

        public static string DressBridges(Mats m)
        {
            var g = Group("Bridges");
            float deckY = 6.6f, span = 34f;
            var bridge = Save(BridgeMesh(span, deckY), MeshDir + "/ArchBridge.asset");
            var tower = Save(BridgeTowerMesh(deckY + 1.6f), MeshDir + "/BridgeTower.asset");
            var mats = new[] { m.white, m.glass ? m.glass : m.white, m.glow, m.graphite };
            // bridge 1 crosses the east-west boulevard (z = 0) west of the centre; bridge 2 crosses the north-south one
            var spots = new[] { (new Vector3(-62f, 0f, 0f), 0f), (new Vector3(0f, 0f, 62f), 90f) };
            int i = 0;
            foreach (var (pos, yaw) in spots)
            {
                var rot = Quaternion.Euler(0, yaw, 0);
                var b = Place(g, "ArchBridge_" + i, bridge, mats, pos + new Vector3(0, 0.1f, 0), rot, Vector3.one);
                var col = b.AddComponent<BoxCollider>(); col.center = new Vector3(0, deckY + 0.2f, 0); col.size = new Vector3(4.8f, 0.5f, span);
                for (int s = -1; s <= 1; s += 2)
                {
                    var tp = pos + rot * new Vector3(0, 0, s * (span * 0.5f + 1.9f));
                    tp.y = 0.2f;
                    Place(g, "BridgeTower_" + i, tower, mats, tp, rot, Vector3.one);
                }
                i++;
            }
            return "bridges " + i;
        }

        // ------------------------------------------------------------------ night lighting
        public static string DressNightLights()
        {
            var lampRoot = GameObject.Find("AMRA_2050/LampLights").transform;
            // brighter, crisper LED street lighting
            int street = 0;
            foreach (Transform t in lampRoot)
            {
                var l = t.GetComponent<Light>(); if (!l) continue;
                l.intensity = 150f; l.range = 32f; l.spotAngle = 135f; l.innerSpotAngle = 80f;
                l.color = new Color(1f, 0.86f, 0.68f);
                street++;
            }
            var old = lampRoot.Find("Accent"); if (old) Object.DestroyImmediate(old.gameObject);
            var acc = new GameObject("Accent").transform; acc.SetParent(lampRoot, false);
            Light Add(string name, LightType type, Vector3 pos, Vector3 dir, Color c, float intensity, float range, float angle)
            {
                var go = new GameObject(name); go.transform.SetParent(acc, false);
                go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up));
                var l = go.AddComponent<Light>();
                l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
                if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.5f; }
                return l;
            }
            int up = 0;
            var trees = GameObject.Find("AMRA_2050/Dressed/Trees");
            if (trees)
                foreach (Transform t in trees.transform)
                    if (t.name == "Palm" && (Mathf.Abs(t.position.x) < 1.6f || Mathf.Abs(t.position.z) < 1.6f))   // uplight the median palms only (keeps the light count low)
                    {
                        Add("PalmUplight", LightType.Spot, t.position + new Vector3(0.6f, 0.3f, 0f), Vector3.up + new Vector3(-0.08f, 0, 0), new Color(1f, 0.78f, 0.5f), 22f, 13f, 55f);
                        up++;
                    }
            int br = 0;
            var bridges = GameObject.Find("AMRA_2050/Dressed/Bridges");
            if (bridges)
                foreach (Transform t in bridges.transform)
                    if (t.name.StartsWith("ArchBridge"))
                    {
                        for (int k = -1; k <= 1; k++)
                            Add("BridgeDownlight", LightType.Spot, t.TransformPoint(new Vector3(0, 6.2f, k * 10f)), Vector3.down, new Color(0.75f, 0.88f, 1f), 30f, 12f, 120f);
                        // wash the arch from its feet
                        Add("ArchWash", LightType.Spot, t.TransformPoint(new Vector3(-3f, 6.3f, -17f)), (t.TransformPoint(new Vector3(-4f, 15f, 0f)) - t.TransformPoint(new Vector3(-3f, 6.3f, -17f))).normalized, new Color(0.85f, 0.92f, 1f), 900f, 40f, 22f);
                        Add("ArchWash", LightType.Spot, t.TransformPoint(new Vector3(-3f, 6.3f, 17f)), (t.TransformPoint(new Vector3(-4f, 15f, 0f)) - t.TransformPoint(new Vector3(-3f, 6.3f, 17f))).normalized, new Color(0.85f, 0.92f, 1f), 900f, 40f, 22f);
                        br++;
                    }
            return "street lights " + street + ", palm uplights " + up + ", bridge light sets " + br;
        }

        // ------------------------------------------------------------------ all
        public static string DressAll()
        {
            var m = BuildMaterials();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(DressVegetation(m));
            sb.AppendLine(DressStreetLights(m));
            sb.AppendLine(DressRoads(m));
            sb.AppendLine(DressBridges(m));
            sb.AppendLine(DressNightLights());
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            return sb.ToString();
        }
    }
}
