using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MB = Amra.EditorTools.CityDresser.MB;

namespace Amra.EditorTools
{
    /// <summary>Central Park (lawns, promenade, planting, fountain) and the Government Centre (colonnade, dome, plaza, flag).</summary>
    public static partial class BuildingKit
    {
        const string CivicDir = "Assets/Amra/Meshes/Civic";
        const int C_PAVER = 14, C_GRANITE = 15, C_GRASS = 16, C_GRASS2 = 17, C_WATER = 18, C_WOOD = 19, C_HEDGE = 20, C_GLOW = 21, C_DARK = 22, C_SOIL = 23, C_COPPER = 24, C_GOLD = 25, C_PLAIN = 26, CSUBS = 27;
        static readonly Vector3 PC = new Vector3(-62.5f, 0f, -62.5f);
        const float PH = 46.5f, GY = 0.36f;

        // ================================================================== textures & materials
        /// <summary>Set true to redraw the procedural textures; otherwise the saved ones are reused (much faster rebuilds).</summary>
        public static bool RedrawCivicTextures = false;
        static Texture2D Cached(string name, System.Func<Texture2D> make)
        {
            foreach (var id in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { "Assets/Amra" }))
            { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(id)); if (t && t.name == name && !RedrawCivicTextures) return t; }
            return make();
        }
        static Mats LoadMats()
        {
            Material L(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/City/Bldg_" + n + ".mat");
            return new Mats { stone = new[] { L("Stone_White"), L("Stone_Cream"), L("Stone_Sand") }, frame = L("Frame"), win = L("WindowGlass"), shop = L("ShopGlass"), metal = L("DarkMetal"), rail = L("RailGlass"), roof = L("Roof"),
                tank = L("WaterTank"), solar = L("Solar"), white = L("WhiteMetal"), mash = L("Mashrabiya"), sign = L("SignStrip"), office = L("OfficeGlass"), spandrel = L("Spandrel") };
        }
        /// <summary>Honed limestone without block joints: columns, mouldings, fountain.</summary>
        static Texture2D PlainStone()
        {
            const int S = 512; var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float n = CityDresser.Fbm(x / (float)S * 5, y / (float)S * 5, 5, 5, 511), v = CityDresser.Fbm(x / (float)S * 3, y / (float)S * 12, 12, 4, 512);
                    var c = Color.Lerp(new Color(0.79f, 0.74f, 0.65f), new Color(0.90f, 0.86f, 0.78f), 0.55f * n + 0.45f * v) * (0.97f + 0.05f * CityDresser.Hash(x, y, 513)); c.a = 1; px[y * S + x] = c;
                }
            var t = Tex(S, S, false, "Stone_Honed"); t.SetPixels(px); t.Apply(true); return CityDresser.SaveTex(t, "Stone_Honed");
        }
        static Texture2D GrassTexture(out Texture2D nrm)
        {
            const int S = 1024;   // 4 m
            var px = new Color[S * S]; var h = new float[S, S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float n = CityDresser.Fbm(x / (float)S * 8, y / (float)S * 8, 8, 3, 301);
                    px[y * S + x] = Color.Lerp(new Color(0.10f, 0.17f, 0.05f), new Color(0.15f, 0.23f, 0.07f), n); h[x, y] = 0f;
                }
            var r = new System.Random(77); float R() => (float)r.NextDouble();
            for (int i = 0; i < 75000; i++)   // individual blades, tileable
            {
                float x = R() * S, y = R() * S, a = R() * 6.283f, len = 8 + R() * 16, bend = (R() - 0.5f) * 0.09f, tone = R();
                var c = Color.Lerp(new Color(0.17f, 0.28f, 0.07f), new Color(0.36f, 0.47f, 0.17f), tone);
                if (R() < 0.05f) c = new Color(0.47f, 0.45f, 0.24f);   // dry blade
                for (int k = 0; k < len; k++)
                {
                    float f = k / len; a += bend; x += Mathf.Cos(a); y += Mathf.Sin(a);
                    int ix = ((int)x % S + S) % S, iy = ((int)y % S + S) % S;
                    var cc = c * (0.65f + 0.45f * f); cc.a = 1;
                    px[iy * S + ix] = cc; h[ix, iy] = 0.3f + 0.7f * f;
                    if (f < 0.6f) { int jx = (ix + 1) % S; px[iy * S + jx] = Color.Lerp(px[iy * S + jx], cc, 0.7f); h[jx, iy] = 0.25f + 0.5f * f; }
                }
            }
            for (int i = 0; i < px.Length; i++) px[i].a = 1f;
            var t = Tex(S, S, false, "Park_Grass"); t.SetPixels(px); t.Apply(true);
            nrm = CityDresser.SaveTex(CityDresser.NormalFromHeight(h, 1.3f, "Park_Grass_N"), "Park_Grass_N");
            return CityDresser.SaveTex(t, "Park_Grass");
        }

        /// <summary>4 cells: 0 grass tuft, 1 purple iris, 2 white daisies, 3 red anemones.</summary>
        static Texture2D PlantAtlas()
        {
            const int S = 1024, C = 512;
            var px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.2f, 0.3f, 0.1f, 0f);
            var r = new System.Random(12); float R() => (float)r.NextDouble();
            void Dot(int ox, int oy, float x, float y, float rad, Color c)
            {
                for (int j = (int)(y - rad); j <= y + rad; j++) for (int i = (int)(x - rad); i <= x + rad; i++)
                        if (i >= 2 && j >= 0 && i < C - 2 && j < C - 2 && (i - x) * (i - x) + (j - y) * (j - y) <= rad * rad) { c.a = 1; px[(oy + j) * S + ox + i] = c; }
            }
            void Petal(int ox, int oy, float x, float y, float a, float len, float wid, Color c)
            {
                for (int k = 0; k <= 16; k++) { float f = k / 16f; Dot(ox, oy, x + Mathf.Cos(a) * len * f, y + Mathf.Sin(a) * len * f, Mathf.Max(1f, wid * Mathf.Sin(Mathf.Clamp(f * 0.9f + 0.08f, 0, 1) * Mathf.PI)), c * (0.72f + 0.35f * f)); }
            }
            for (int cell = 0; cell < 4; cell++)
            {
                int ox = (cell % 2) * C, oy = (cell / 2) * C;
                int blades = cell == 0 ? 95 : 60;
                for (int b = 0; b < blades; b++)
                {
                    float x0 = C * (0.12f + 0.76f * R()), lean = (R() - 0.5f) * 170f, H = C * (cell == 0 ? 0.45f + 0.5f * R() : 0.3f + 0.35f * R());
                    var c = Color.Lerp(new Color(0.15f, 0.26f, 0.07f), new Color(0.36f, 0.48f, 0.18f), R());
                    for (int k = 0; k <= 110; k++) { float f = k / 110f; Dot(ox, oy, x0 + lean * f * f, H * f, Mathf.Lerp(cell == 0 ? 6f : 7f, 1f, f), c * (0.55f + 0.6f * f)); }
                }
                if (cell == 0) continue;
                for (int b = 0; b < 13; b++)
                {
                    float x0 = C * (0.2f + 0.6f * R()), x1 = Mathf.Clamp(x0 + (R() - 0.5f) * 150f, 60, C - 60), H = C * (0.5f + 0.36f * R());
                    for (int k = 0; k <= 110; k++) { float f = k / 110f; Dot(ox, oy, Mathf.Lerp(x0, x1, f * f), H * f, 3f, new Color(0.2f, 0.32f, 0.1f)); }
                    if (cell == 1)
                    {
                        var p = Color.Lerp(new Color(0.24f, 0.1f, 0.36f), new Color(0.4f, 0.22f, 0.55f), R());
                        foreach (float a in new[] { 1.57f, 1.1f, 2.05f }) Petal(ox, oy, x1, H, a, 46, 13, p * 1.15f);
                        foreach (float a in new[] { -0.5f, -2.64f, -1.57f }) Petal(ox, oy, x1, H, a, 42, 14, p * 0.8f);
                        Dot(ox, oy, x1, H - 4, 5, new Color(0.85f, 0.65f, 0.15f));
                    }
                    else
                    {
                        var p = cell == 2 ? new Color(0.88f, 0.87f, 0.82f) : Color.Lerp(new Color(0.62f, 0.05f, 0.05f), new Color(0.8f, 0.12f, 0.08f), R());
                        int n = cell == 2 ? 11 : 6; float off = R();
                        for (int k = 0; k < n; k++) Petal(ox, oy, x1, H, off + k * 6.283f / n, cell == 2 ? 30 : 32, cell == 2 ? 6 : 15, p);
                        Dot(ox, oy, x1, H, 9, cell == 2 ? new Color(0.85f, 0.62f, 0.12f) : new Color(0.06f, 0.05f, 0.07f));
                    }
                }
            }
            var t = Tex(S, S, false, "Park_Plants"); t.wrapMode = TextureWrapMode.Clamp; t.SetPixels(px); t.Apply(true);
            CityDresser.FixCutoutMips(t, 0.4f);
            return CityDresser.SaveTex(t, "Park_Plants");
        }

        static Texture2D WaterNormal()
        {
            const int S = 256; var h = new float[S, S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) h[x, y] = CityDresser.Fbm(x / (float)S * 6, y / (float)S * 6, 6, 4, 401);
            return CityDresser.SaveTex(CityDresser.NormalFromHeight(h, 5f, "Water_Normal"), "Water_Normal");
        }

        static Texture2D WoodTexture()
        {
            const int S = 256; var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float n = CityDresser.Fbm(x / (float)S * 3, y / (float)S * 40, 40, 3, 411);
                    px[y * S + x] = Color.Lerp(new Color(0.33f, 0.2f, 0.11f), new Color(0.56f, 0.37f, 0.22f), n); px[y * S + x].a = 1;
                }
            var t = Tex(S, S, false, "Bench_Wood"); t.SetPixels(px); t.Apply(true); return CityDresser.SaveTex(t, "Bench_Wood");
        }

        /// <summary>Jordan national flag, 1:2, with the seven-pointed star.</summary>
        static Texture2D FlagTexture()
        {
            const int W = 1024, H = 512, AA = 3; var px = new Color[W * H];
            Color red = new Color(0.80f, 0.06f, 0.13f), green = new Color(0f, 0.48f, 0.24f), black = new Color(0.03f, 0.03f, 0.03f), white = new Color(0.95f, 0.95f, 0.93f);
            Vector2 sc = new Vector2(W * 0.5f / 3f, H * 0.5f); float ro = W / 28f * 1.35f, ri = ro * 0.45f;
            bool Star(Vector2 p)
            {
                p -= sc; float a = Mathf.Repeat(Mathf.Atan2(p.y, p.x), 6.2832f / 7f), half = 3.14159f / 7f; if (a > half) a = 2 * half - a;
                Vector2 q = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * p.magnitude, A = new Vector2(ro, 0), B = new Vector2(Mathf.Cos(half), Mathf.Sin(half)) * ri, e = B - A, w = q - A;
                return e.x * w.y - e.y * w.x > 0f;
            }
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    Color s = Color.clear;
                    for (int j = 0; j < AA; j++) for (int i = 0; i < AA; i++)
                        {
                            var p = new Vector2(x + (i + 0.5f) / AA, y + (j + 0.5f) / AA); float v = p.y / H;
                            Color c = v > 2f / 3f ? black : v > 1f / 3f ? white : green;
                            if (p.x < W * 0.5f * (1f - Mathf.Abs(v - 0.5f) * 2f)) c = Star(p) ? white : red;
                            s += c;
                        }
                    s /= AA * AA; s.a = 1; px[y * W + x] = s;
                }
            var t = Tex(W, H, false, "Flag_Jordan"); t.wrapMode = TextureWrapMode.Clamp; t.SetPixels(px); t.Apply(true); return CityDresser.SaveTex(t, "Flag_Jordan");
        }

        static Material plantMat, sprayMat;
        static Material[] CivicMaterials(Mats M)
        {
            var a = new Material[CSUBS];
            var b = new[] { M.stone[0], M.frame, M.win, M.shop, M.metal, M.rail, M.roof, M.tank, M.solar, M.white, M.mash, M.sign, M.office, M.spandrel };
            for (int i = 0; i < b.Length; i++) a[i] = b[i];
            Material City(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/City/" + n + ".mat");
            Texture2D gn = null; var g = Cached("Park_Grass", () => GrassTexture(out gn)); if (!gn) gn = Cached("Park_Grass_N", () => null);
            a[C_PLAIN] = CityDresser.Mat("Stone_Honed", Color.white, 0.28f, 0f, Cached("Stone_Honed", PlainStone));
            a[C_PAVER] = City("Paver"); a[C_GRANITE] = City("GraniteCurb"); a[C_DARK] = City("GraniteDark"); a[C_HEDGE] = City("Hedge");
            a[C_GRASS] = CityDresser.Mat("Park_GrassA", Color.white, 0.08f, 0f, g, gn);
            a[C_GRASS2] = CityDresser.Mat("Park_GrassB", new Color(0.88f, 0.92f, 0.86f), 0.08f, 0f, g, gn);
            a[C_WATER] = CityDresser.Mat("Park_Water", new Color(0.05f, 0.17f, 0.19f), 0.96f, 0f, null, Cached("Water_Normal", WaterNormal));
            a[C_WATER].SetFloat("_BumpScale", 0.35f);
            a[C_WOOD] = CityDresser.Mat("Bench_Wood", Color.white, 0.35f, 0f, Cached("Bench_Wood", WoodTexture));
            a[C_GLOW] = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/LampGlow.mat");
            a[C_SOIL] = CityDresser.Mat("Park_Soil", new Color(0.36f, 0.25f, 0.18f), 0.08f, 0f, City("Site_Dirt").GetTexture("_BaseMap") as Texture2D);
            a[C_COPPER] = CityDresser.Mat("Gov_DomeCopper", new Color(0.36f, 0.47f, 0.43f), 0.45f, 0.35f);
            a[C_GOLD] = CityDresser.Mat("Mosque_Gold", new Color(0.83f, 0.66f, 0.32f), 0.8f, 1f);
            plantMat = CityDresser.Mat("Park_Plants", Color.white, 0.1f, 0f, Cached("Park_Plants", PlantAtlas)); CityDresser.MakeCutout(plantMat, 0.4f);

            const int S = 64; var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f; px[y * S + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 1.5f)); }
            var st = Tex(S, S, false, "Spray"); st.SetPixels(px); st.Apply(true); st = CityDresser.SaveTex(st, "Spray");
            string sp = "Assets/Amra/Materials/City/Fountain_Spray.mat";
            sprayMat = AssetDatabase.LoadAssetAtPath<Material>(sp);
            if (!sprayMat) { sprayMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")); AssetDatabase.CreateAsset(sprayMat, sp); }
            Transparent(sprayMat); sprayMat.SetTexture("_BaseMap", st); sprayMat.SetColor("_BaseColor", new Color(0.93f, 0.97f, 1f, 0.42f)); EditorUtility.SetDirty(sprayMat);
            return a;
        }

        // ================================================================== geometry helpers
        static Vector3 Pol(Vector3 c, float r, float deg, float y) { float a = deg * Mathf.Deg2Rad; return new Vector3(c.x + Mathf.Cos(a) * r, y, c.z + Mathf.Sin(a) * r); }
        static int Up(MB mb, Vector3 p, float tile) => mb.V(p, Vector3.up, new Vector2(p.x, p.z) / tile);
        static void Annulus(MB mb, int s, Vector3 c, float r0, float r1, float y, float tile, int seg = 96, System.Func<float, bool> skip = null)
        {
            for (int i = 0; i < seg; i++)
            {
                float a = 360f * i / seg, b = 360f * (i + 1) / seg; if (skip != null && skip((a + b) * 0.5f)) continue;
                mb.Quad(s, Up(mb, Pol(c, r0, a, y), tile), Up(mb, Pol(c, r1, a, y), tile), Up(mb, Pol(c, r1, b, y), tile), Up(mb, Pol(c, r0, b, y), tile));
            }
        }
        static void ArcCurb(MB mb, int s, Vector3 c, float r, float w, float y0, float y1, System.Func<float, bool> skip, int seg = 96, float uv = 1f)
        {
            float len = 2 * Mathf.PI * (r + w * 0.5f) / seg + 0.01f;
            for (int i = 0; i < seg; i++)
            {
                float a = 360f * (i + 0.5f) / seg; if (skip != null && skip(a)) continue;
                mb.Box(s, Pol(c, r, a, (y0 + y1) * 0.5f), new Vector3(len, y1 - y0, w), Quaternion.Euler(0, 90f - a, 0), uv);
            }
        }
        static void UpRect(MB mb, int s, float x0, float x1, float z0, float z1, float y, float tile) =>
            mb.Quad(s, Up(mb, new Vector3(x0, y, z0), tile), Up(mb, new Vector3(x1, y, z0), tile), Up(mb, new Vector3(x1, y, z1), tile), Up(mb, new Vector3(x0, y, z1), tile));
        /// <summary>Profile whose corners stay crisp when revolved.</summary>
        static List<Vector2> Hard(params float[] xy)
        {
            var l = new List<Vector2>();
            for (int i = 0; i < xy.Length; i += 2) { var p = new Vector2(xy[i], xy[i + 1]); l.Add(p); if (i > 0 && i < xy.Length - 2) l.Add(p); }
            return l;
        }
        static bool OnDiag(float deg, float r, float half) { float d = Mathf.Abs(Mathf.Repeat(deg, 90f) - 45f); return r * Mathf.Sin(d * Mathf.Deg2Rad) < half; }

        static void Bench(MB mb, Vector3 p, float yaw)
        {
            var q = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);   // faces +Z
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                LB(mb, S_METAL, q, new Vector3(x, 0.21f, 0.2f), new Vector3(0.05f, 0.42f, 0.05f)); LB(mb, S_METAL, q, new Vector3(x, 0.21f, -0.2f), new Vector3(0.05f, 0.42f, 0.05f));
                LB(mb, S_METAL, q, new Vector3(x, 0.42f, 0f), new Vector3(0.05f, 0.04f, 0.5f)); LOBox(mb, S_METAL, q, new Vector3(x, 0.42f, -0.22f), new Vector3(x, 0.9f, -0.36f), 0.05f, 0.04f);
                LB(mb, S_METAL, q, new Vector3(x, 0.64f, 0.02f), new Vector3(0.05f, 0.03f, 0.5f)); LB(mb, S_METAL, q, new Vector3(x, 0.53f, 0.24f), new Vector3(0.05f, 0.22f, 0.04f));
            }
            for (int i = 0; i < 5; i++) LB(mb, C_WOOD, q, new Vector3(0, 0.455f, 0.21f - i * 0.1f), new Vector3(1.9f, 0.035f, 0.08f));
            for (int i = 0; i < 3; i++) mb.Box(C_WOOD, q.MultiplyPoint3x4(new Vector3(0, 0.58f + i * 0.125f, -0.245f - i * 0.036f)), new Vector3(1.9f, 0.09f, 0.03f), q.rotation * Quaternion.Euler(-16f, 0, 0));
        }
        static void Bin(MB mb, Vector3 p) { Revolve(mb, S_METAL, p, Hard(0.22f, 0, 0.24f, 0.8f, 0.19f, 0.8f, 0.19f, 0.5f, 0, 0.5f), 16); }
        static void ParkLamp(MB mb, Vector3 p)
        {
            Revolve(mb, S_METAL, p, Hard(0.13f, 0, 0.13f, 0.12f, 0.06f, 0.2f, 0.045f, 3.6f, 0.2f, 3.68f, 0.2f, 3.72f, 0f, 3.72f), 14);
            Revolve(mb, C_GLOW, p, Hard(0.16f, 3.72f, 0.16f, 4.05f, 0f, 4.05f), 16);
            Revolve(mb, S_METAL, p, Hard(0.24f, 4.05f, 0.24f, 4.1f, 0f, 4.16f), 16);
        }
        static void PlantCard(MB mb, Vector3 p, float w, float h, int cell, System.Random r)
        {
            float a = (float)r.NextDouble() * 3.14f; float u = (cell % 2) * 0.5f, v = (cell / 2) * 0.5f;
            for (int k = 0; k < 2; k++)
            {
                var d = new Vector3(Mathf.Cos(a + k * 1.57f), 0, Mathf.Sin(a + k * 1.57f)) * w * 0.5f; var top = Vector3.up * h;
                // normals up: foliage picks up the same light as the ground it grows from
                mb.Quad(0, mb.V(p - d, Vector3.up, new Vector2(u + .005f, v + .003f)), mb.V(p + d, Vector3.up, new Vector2(u + .495f, v + .003f)), mb.V(p + d + top, Vector3.up, new Vector2(u + .495f, v + .495f)), mb.V(p - d + top, Vector3.up, new Vector2(u + .005f, v + .495f)));
            }
        }
        static GameObject CivicGO(Transform parent, string name, MB mb, Material[] mats, bool shadows = true, bool collide = false)
        {
            CityDresser.EnsureDir(CivicDir);
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = Vector3.zero;
            var mesh = CityDresser.Save(mb.Build(name), CivicDir + "/" + name + ".asset");
            // keep only the submeshes that are used, so each object costs few draw calls
            var used = new List<int>(); for (int i = 0; i < mb.t.Length; i++) if (mb.t[i].Count > 0) used.Add(i);
            var lists = new List<int[]>(); foreach (int i in used) lists.Add(mesh.GetTriangles(i));
            mesh.subMeshCount = used.Count; for (int i = 0; i < used.Count; i++) mesh.SetTriangles(lists[i], i, false);
            mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
            var mm = new Material[used.Count]; for (int i = 0; i < used.Count; i++) mm[i] = mats[used[i]];
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mm; r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
        static void Jet(Transform parent, string name, Vector3 pos, Vector3 dir, float speed, float rate, float size, float life, float spread, float ring = 0f)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.99f ? Vector3.forward : Vector3.up));
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var m = ps.main; m.loop = true; m.prewarm = true; m.duration = 3f; m.startLifetime = life; m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.96f, speed * 1.03f);
            m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f); m.gravityModifier = 1f; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.maxParticles = 1500; m.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
            var e = ps.emission; e.rateOverTime = rate;
            var s = ps.shape; s.enabled = true;
            if (ring > 0) { s.shapeType = ParticleSystemShapeType.Circle; s.radius = ring; s.radiusThickness = 0f; }
            else { s.shapeType = ParticleSystemShapeType.Cone; s.angle = spread; s.radius = 0.03f; }
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 1.7f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = sprayMat; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.045f; r.lengthScale = 1.3f; r.shadowCastingMode = ShadowCastingMode.Off;
        }
        static void CivicLight(Transform parent, Vector3 p, Vector3 dir, float intensity, float range, float angle, Color c)
        {
            var go = new GameObject("CivicLight"); go.transform.SetParent(parent, false); go.transform.position = p;
            var l = go.AddComponent<Light>(); l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            if (angle > 0) { l.type = LightType.Spot; l.spotAngle = angle; l.innerSpotAngle = angle * 0.5f; go.transform.rotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up); } else l.type = LightType.Point;
        }
        static Transform LightGroup(string n)
        {
            var root = GameObject.Find("AMRA_2050").transform.Find("LampLights"); var o = root.Find(n); if (o) Object.DestroyImmediate(o.gameObject);
            var g = new GameObject(n).transform; g.SetParent(root, false); return g;
        }
        static Transform Retire(Transform lm, string child, params string[] keepColliders)
        {
            var o = lm.Find(child); if (o) Object.DestroyImmediate(o.gameObject);
            foreach (Transform t in lm)
            {
                var r = t.GetComponent<Renderer>(); if (r) r.enabled = false;
                var c = t.GetComponent<Collider>(); if (c) c.enabled = System.Array.IndexOf(keepColliders, t.name) >= 0;
            }
            var g = new GameObject(child).transform; g.SetParent(lm, false); g.position = Vector3.zero; return g;
        }

        // ================================================================== park
        static float LawnY(float x, float z)
        {
            float dx = x - PC.x, dz = z - PC.z, r = Mathf.Sqrt(dx * dx + dz * dz);
            float d = Mathf.Min(PH - Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) - 7f, Mathf.Min(Mathf.Abs(r - 29.5f) - 4f, Mathf.Min(Mathf.Abs(dx - dz), Mathf.Abs(dx + dz)) * 0.7071f - 5f));
            float m = r < 27f ? 0f : CityDresser.SStep(0f, 9f, d);
            return GY + m * (0.7f + 0.7f * Mathf.PerlinNoise(x * 0.07f + 20f, z * 0.07f + 20f));
        }

        public static string BuildPark(Material[] mats)
        {
            var lm = GameObject.Find("AMRA_2050").transform.Find("Landmarks/Landmark_CentralPark");
            var g = Retire(lm, "Park3D"); var rnd = new System.Random(9); float R() => (float)rnd.NextDouble();

            // lawn with soft mounds and faint mowing bands
            var lawn = new MB(CSUBS); const int N = 62; var id = new int[N + 1, N + 1];
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                {
                    float x = PC.x - PH + 2 * PH * i / N, z = PC.z - PH + 2 * PH * j / N, e = 0.4f;
                    var nn = new Vector3(LawnY(x - e, z) - LawnY(x + e, z), 2 * e, LawnY(x, z - e) - LawnY(x, z + e)).normalized;
                    id[i, j] = lawn.V(new Vector3(x, LawnY(x, z), z), nn, new Vector2(x, z) / 4f);
                }
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) lawn.Quad((i / 2) % 2 == 0 ? C_GRASS : C_GRASS2, id[i, j], id[i, j + 1], id[i + 1, j + 1], id[i + 1, j]);
            CivicGO(g, "Park_Lawn", lawn, mats, false, true);

            // paving
            var mb = new MB(CSUBS); const float P = 1.2f, HW = 3.4f; float yd = GY + 0.05f, yp = GY + 0.065f;
            Annulus(mb, C_PAVER, PC, 0f, 17.6f, yp, P); Annulus(mb, C_DARK, PC, 11.2f, 11.8f, yp + 0.006f, 1f); Annulus(mb, C_DARK, PC, 16.4f, 17f, yp + 0.006f, 1f);
            for (int k = 0; k < 16; k++)   // radial granite bands
            { float a = k * 22.5f; var d = Pol(Vector3.zero, 1, a, 0); var t = new Vector3(-d.z, 0, d.x) * 0.2f; var q = PC + Vector3.up * (yp + 0.006f); mb.Quad(C_DARK, Up(mb, q + d * 11.8f - t, 1), Up(mb, q + d * 16.4f - t, 1), Up(mb, q + d * 16.4f + t, 1), Up(mb, q + d * 11.8f + t, 1)); }
            Annulus(mb, C_PAVER, PC, 27f, 32f, yp, P, 128);
            for (int k = 0; k < 4; k++)
            {
                float a = 45f + 90f * k; var d = Pol(Vector3.zero, 1, a, 0); var t = new Vector3(-d.z, 0, d.x);
                void Strip(float r0, float r1) { var q = PC + Vector3.up * yd; mb.Quad(C_PAVER, Up(mb, q + d * r0 - t * HW, P), Up(mb, q + d * r1 - t * HW, P), Up(mb, q + d * r1 + t * HW, P), Up(mb, q + d * r0 + t * HW, P)); }
                float re = PH * 1.41421f - HW; Strip(17.2f, 27.3f); Strip(31.7f, re);
                { var q = PC + Vector3.up * yd; mb.Tri(C_PAVER, Up(mb, q + d * re - t * HW, P), Up(mb, q + d * re + t * HW, P), Up(mb, q + d * PH * 1.41421f, P)); }
                foreach (float s in new[] { -1f, 1f })
                {
                    OBox(mb, C_GRANITE, PC + d * 17.4f + t * s * HW + Vector3.up * (GY + 0.03f), PC + d * 27f + t * s * HW + Vector3.up * (GY + 0.03f), 0.16f, 0.16f);
                    OBox(mb, C_GRANITE, PC + d * 31.8f + t * s * HW + Vector3.up * (GY + 0.03f), PC + d * re + t * s * HW + Vector3.up * (GY + 0.03f), 0.16f, 0.16f);
                }
            }
            ArcCurb(mb, C_GRANITE, PC, 17.6f, 0.2f, GY - 0.05f, GY + 0.2f, a => OnDiag(a, 17.6f, HW), 96); ArcCurb(mb, C_GRANITE, PC, 22f, 0.2f, GY - 0.05f, GY + 0.2f, a => OnDiag(a, 22f, HW), 112);
            ArcCurb(mb, C_GRANITE, PC, 27f, 0.16f, GY - 0.05f, GY + 0.11f, a => OnDiag(a, 27f, HW), 128); ArcCurb(mb, C_GRANITE, PC, 32f, 0.16f, GY - 0.05f, GY + 0.11f, a => OnDiag(a, 32f, HW), 128);
            // planting beds round the plaza, clipped hedge behind the flowers
            Annulus(mb, C_SOIL, PC, 17.7f, 21.9f, GY + 0.13f, 3f, 112, a => OnDiag(a, 20f, HW + 0.5f));
            ArcCurb(mb, C_HEDGE, PC, 21.35f, 0.75f, GY, GY + 0.75f, a => OnDiag(a, 21.35f, HW + 0.6f), 112, 0.8f);
            for (int k = 0; k < 4; k++) foreach (float s in new[] { -1f, 1f }) { float a = 45 + 90 * k; var d = Pol(Vector3.zero, 1, a, 0); var t = new Vector3(-d.z, 0, d.x) * s * HW; OBox(mb, C_GRANITE, PC + d * 17.6f + t + Vector3.up * (GY + 0.075f), PC + d * 22f + t + Vector3.up * (GY + 0.075f), 0.2f, 0.25f); }

            // fountain: stone basin, two bowls
            var fc = PC; float w0 = GY + 0.62f;
            Revolve(mb, C_PLAIN, fc, Hard(9.5f, GY, 9.5f, GY + 0.12f, 9.2f, GY + 0.16f, 9.2f, GY + 0.62f, 9.38f, GY + 0.7f, 9.38f, GY + 0.8f, 8.6f, GY + 0.8f, 8.6f, GY + 0.1f), 96, 24f);
            Annulus(mb, C_WATER, fc, 0f, 8.62f, w0, 3f);
            Revolve(mb, C_PLAIN, fc, Hard(2.2f, GY, 2.2f, w0 + 0.12f, 1.5f, w0 + 0.3f, 0.75f, w0 + 0.6f, 0.62f, w0 + 1.5f, 0.95f, w0 + 1.7f), 48, 6f);
            var bowl = new List<Vector2>(); for (int i = 0; i <= 10; i++) { float t = i / 10f; bowl.Add(new Vector2(Mathf.Lerp(0.8f, 3.7f, Mathf.Sin(t * 1.5708f)), w0 + 1.65f + 0.85f * (1 - Mathf.Cos(t * 1.5708f)))); }
            bowl.Add(bowl[10]); bowl.Add(new Vector2(3.82f, w0 + 2.62f)); bowl.Add(bowl[12]); bowl.Add(new Vector2(3.5f, w0 + 2.62f)); bowl.Add(bowl[14]); bowl.Add(new Vector2(3.3f, w0 + 2.4f)); Revolve(mb, C_PLAIN, fc, bowl, 64, 10f);
            Annulus(mb, C_WATER, fc, 0f, 3.46f, w0 + 2.57f, 3f, 64);
            Revolve(mb, C_PLAIN, fc, Hard(0.6f, w0 + 2.4f, 0.4f, w0 + 2.8f, 0.34f, w0 + 3.7f, 0.6f, w0 + 3.85f), 32, 4f);
            var b2 = new List<Vector2>(); for (int i = 0; i <= 8; i++) { float t = i / 8f; b2.Add(new Vector2(Mathf.Lerp(0.5f, 1.6f, Mathf.Sin(t * 1.5708f)), w0 + 3.82f + 0.45f * (1 - Mathf.Cos(t * 1.5708f)))); }
            b2.Add(b2[8]); b2.Add(new Vector2(1.68f, w0 + 4.35f)); b2.Add(b2[10]); b2.Add(new Vector2(1.45f, w0 + 4.35f)); Revolve(mb, C_PLAIN, fc, b2, 48, 6f);
            Annulus(mb, C_WATER, fc, 0f, 1.5f, w0 + 4.31f, 3f, 48);

            // furniture on the promenade
            var gl = LightGroup("Park"); int benches = 0;
            for (int k = 0; k < 36; k++)
            {
                float a = 5f + k * 10f; if (OnDiag(a, 31f, 5f)) continue;
                if (k % 3 == 1) { ParkLamp(mb, Pol(PC, 32.8f, a, GY)); CivicLight(gl, Pol(PC, 32.8f, a, GY + 4.3f), Vector3.zero, 60f, 17f, 0, new Color(1f, 0.82f, 0.6f)); }
                else { Bench(mb, Pol(PC, 31.3f, a, yp), -90f - a); benches++; if (k % 3 == 2) Bin(mb, Pol(PC, 31.4f, a + 2.8f, yp)); }
            }
            for (int k = 0; k < 4; k++)
            {
                float a = 45 + 90 * k; var d = Pol(Vector3.zero, 1, a, 0); var t = new Vector3(-d.z, 0, d.x);
                foreach (float r in new[] { 40f, 53f }) { var p = PC + d * r + t * (HW + 0.8f) * (r < 45 ? 1 : -1) + Vector3.up * GY; ParkLamp(mb, p); CivicLight(gl, p + Vector3.up * 4.3f, Vector3.zero, 60f, 17f, 0, new Color(1f, 0.82f, 0.6f)); }
            }
            for (int k = 0; k < 8; k++) { var p = Pol(PC, 16f, 22.5f + 45f * k, yp); ParkLamp(mb, p); CivicLight(gl, p + Vector3.up * 4.3f, Vector3.zero, 45f, 15f, 0, new Color(1f, 0.82f, 0.6f)); }
            for (int k = 0; k < 6; k++) CivicLight(gl, Pol(fc, 6f, k * 60f, w0 + 0.1f), (Pol(fc, 1.5f, k * 60f, w0 + 5f) - Pol(fc, 6f, k * 60f, w0)).normalized, 45f, 10f, 60f, new Color(0.75f, 0.9f, 1f));
            var hard = CivicGO(g, "Park_Hardscape", mb, mats, true, true);
            int ws = System.Array.IndexOf(hard.GetComponent<Renderer>().sharedMaterials, mats[C_WATER]);
            var cm = hard.AddComponent<Amra.CivicMotion>(); cm.kind = Amra.CivicMotion.Kind.Water; cm.submesh = ws;

            // flowers: drifts of iris, white and red
            var fl = new MB(1); int nf = 0;
            for (int i = 0; i < 3400; i++)
            {
                float a = R() * 360f, r = Mathf.Lerp(18.1f, 20.7f, R()); if (OnDiag(a, r, HW + 0.45f)) continue;
                float band = (r - 18.1f) / 2.6f + 0.22f * Mathf.Sin(a * 0.35f) + (R() - 0.5f) * 0.12f; int cell = band < 0.33f ? 2 : band < 0.66f ? 3 : 1; if (R() < 0.12f) cell = 0;
                float h = (cell == 1 ? 0.62f : cell == 0 ? 0.35f : 0.42f) * (0.8f + 0.4f * R()); PlantCard(fl, Pol(PC, r, a, GY + 0.12f), h * 1.05f, h, cell, rnd); nf++;
            }
            CivicGO(g, "Park_Flowers", fl, new[] { plantMat });

            // grass blades in distance-culled tiles
            const int G = 6; float cs = 2 * PH / G; int tufts = 0;
            for (int j = 0; j < G; j++) for (int i = 0; i < G; i++)
                {
                    var tm = new MB(1); float x0 = PC.x - PH + i * cs, z0 = PC.z - PH + j * cs;
                    for (int k = 0; k < 1500; k++)
                    {
                        float x = x0 + R() * cs, z = z0 + R() * cs, dx = x - PC.x, dz = z - PC.z, r = Mathf.Sqrt(dx * dx + dz * dz);
                        if (r < 22.3f || Mathf.Abs(r - 29.5f) < 2.8f || Mathf.Min(Mathf.Abs(dx - dz), Mathf.Abs(dx + dz)) * 0.7071f < HW + 0.25f) continue;
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) > PH - 0.2f) continue;
                        float h = 0.09f + 0.09f * R(); PlantCard(tm, new Vector3(x, LawnY(x, z) - 0.01f, z), h * 2.4f, h, 0, rnd); tufts++;
                    }
                    if (tm.v.Count == 0) continue;
                    var go = CivicGO(g, "Park_Grass_" + i + "_" + j, tm, new[] { plantMat }, false);
                    var lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.22f, new[] { go.GetComponent<Renderer>() }) }); lod.RecalculateBounds();
                }

            // water
            var jets = new GameObject("Fountain_Water").transform; jets.SetParent(g, false);
            Jet(jets, "Jet_Centre", fc + Vector3.up * (w0 + 4.3f), Vector3.up, 6.5f, 260, 0.13f, 1.25f, 2.2f);
            for (int k = 0; k < 16; k++)
            { float a = k * 22.5f + 11.25f; var p = Pol(fc, 7.9f, a, w0); var inw = (fc - new Vector3(p.x, 0, p.z)).normalized; Jet(jets, "Jet_" + k, p, (inw * 0.42f + Vector3.up).normalized, 6.3f, 85, 0.085f, 1.16f, 0.7f); }
            Jet(jets, "Curtain_Upper", fc + Vector3.up * (w0 + 4.33f), Vector3.up, 0.25f, 420, 0.08f, 0.58f, 0, 1.68f);
            Jet(jets, "Curtain_Lower", fc + Vector3.up * (w0 + 2.6f), Vector3.up, 0.25f, 900, 0.09f, 0.71f, 0, 3.82f);

            // four palms framing each path, same model as the rest of the city
            var palm = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Amra/Meshes/City/Palm_0.asset"); var any = GameObject.Find("AMRA_2050").transform.Find("Dressed/Trees").GetComponentInChildren<MeshRenderer>(true);
            if (!palm && any) palm = any.GetComponent<MeshFilter>().sharedMesh;
            int np = 0;
            for (int k = 0; k < 4; k++) foreach (float s in new[] { -1f, 1f }) foreach (float r in new[] { 36f, 46.5f })
                    { float a = 45 + 90 * k; var d = Pol(Vector3.zero, 1, a, 0); var t = new Vector3(-d.z, 0, d.x); var p = PC + d * r + t * s * (HW + 2.6f); p.y = LawnY(p.x, p.z) - 0.02f; MakeMeshGO(g, "Palm", palm, any.sharedMaterials, p); np++; }
            return "park: benches " + benches + ", flowers " + nf + ", tufts " + tufts + ", palms " + np;
        }

        // ================================================================== government centre
        static void FlutedColumn(MB mb, Vector3 b, float h, float r)
        {
            mb.Box(C_PLAIN, b + Vector3.up * 0.15f, new Vector3(r * 2.7f, 0.3f, r * 2.7f), Quaternion.identity, 1f / StoneTile);
            Revolve(mb, C_PLAIN, b, new List<Vector2> { new Vector2(r * 1.28f, 0.3f), new Vector2(r * 1.32f, 0.4f), new Vector2(r * 1.26f, 0.52f), new Vector2(r * 1.08f, 0.6f), new Vector2(r * 1.12f, 0.7f), new Vector2(r, 0.8f) }, 32, 3f);
            const int seg = 96; int rows = 6, st = mb.v.Count; float y0 = 0.8f, y1 = h - 1.1f;
            for (int j = 0; j <= rows; j++) for (int i = 0; i <= seg; i++)
                {
                    float t = j / (float)rows, a = i / (float)seg * Mathf.PI * 2, ph = a * 24f, rr = r * Mathf.Lerp(1f, 0.86f, t * t), fl = Mathf.Abs(Mathf.Sin(ph * 0.5f));
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var tn = new Vector3(-d.z, 0, d.x);
                    float dr = 0.055f * r * 24f * 0.5f * Mathf.Cos(ph * 0.5f) * Mathf.Sign(Mathf.Sin(ph * 0.5f)) / r;   // radius slope along the arc
                    mb.V(b + d * (rr - 0.055f * r * fl) + Vector3.up * Mathf.Lerp(y0, y1, t), (d + tn * dr).normalized, new Vector2(a * r, Mathf.Lerp(y0, y1, t)) / StoneTile);
                }
            for (int j = 0; j < rows; j++) for (int i = 0; i < seg; i++) { int a = st + j * (seg + 1) + i; mb.Quad(C_PLAIN, a, a + 1, a + seg + 2, a + seg + 1); }
            // capital: necking, flared leaves simplified to a bell, abacus
            Revolve(mb, C_PLAIN, b, new List<Vector2> { new Vector2(r * 0.86f, h - 1.1f), new Vector2(r * 0.98f, h - 1.02f), new Vector2(r * 0.88f, h - 0.94f), new Vector2(r * 0.95f, h - 0.7f), new Vector2(r * 1.12f, h - 0.45f), new Vector2(r * 1.36f, h - 0.3f) }, 32, 3f);
            mb.Box(C_PLAIN, b + Vector3.up * (h - 0.15f), new Vector3(r * 2.8f, 0.3f, r * 2.8f), Quaternion.identity, 1f / StoneTile);
        }

        public static string BuildGovernment(Material[] mats)
        {
            var lm = GameObject.Find("AMRA_2050").transform.Find("Landmarks/Landmark_GovernmentCenter");
            var g = Retire(lm, "Gov3D", "MainHall", "Flagpole"); var rnd = new System.Random(21);
            const float X0 = -98f, X1 = -34f, Z0 = 54f, Z1 = 90f, CX = -66f, FY = 1.41f, TOP = 22.3f, EB = 14.2f;   // FY podium floor, EB entablature underside
            var mb = new MB(CSUBS);
            Vector3[] c = { new Vector3(X0, 0, Z0), new Vector3(X1, 0, Z0), new Vector3(X1, 0, Z1), new Vector3(X0, 0, Z1) };
            Vector3[] nn = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            for (int s = 0; s < 4; s++)
            {
                var f = new F { mb = mb, a = c[s], t = (c[(s + 1) % 4] - c[s]).normalized, n = nn[s], L = (c[(s + 1) % 4] - c[s]).magnitude, rnd = rnd };
                bool front = s == 0; float m = front ? 2f : 3f; int bays = Mathf.RoundToInt((f.L - 2 * m) / 6f); float bay = (f.L - 2 * m) / bays;
                f.Wall(S_STONE, 0, f.L, 0.2f, 15.6f); f.Wall(S_STONE, 0, m, 15.6f, TOP); f.Wall(S_STONE, f.L - m, f.L, 15.6f, TOP);
                for (int i = 0; i < bays; i++)
                {
                    float u0 = m + i * bay, u = u0 + bay * 0.5f; bool door = front && Mathf.Abs(u - f.L * 0.5f) < 7f;
                    float by = door ? FY : 3f;
                    ArchWindow(f, u, by, 3.4f, 9.3f, 2.5f, S_OFFICE);
                    for (int k = -1; k <= 1; k++) f.Box(S_FRAME, u + k * 0.85f, (by + 9.3f) * 0.5f + (k == 0 ? 1.2f : 0.6f), -0.05f, new Vector3(0.07f, 9.3f - by + (k == 0 ? 2.4f : 1.2f), 0.08f), 1f);
                    for (float ty = by + 2.6f; ty < 9.6f; ty += 2.2f) f.Box(S_FRAME, u, ty, -0.05f, new Vector3(3.4f, 0.09f, 0.08f), 1f);
                    if (door)
                    {   // panelled bronze double doors
                        f.Box(S_METAL, u, by + 1.3f, -0.08f, new Vector3(2.5f, 2.6f, 0.1f), 1f);
                        foreach (float q in new[] { -0.6f, 0.6f }) { for (int k = 0; k < 3; k++) f.Box(S_FRAME, u + q, by + 0.5f + k * 0.8f, -0.14f, new Vector3(0.9f, 0.62f, 0.04f), 1f); f.Box(C_GOLD, u + q * 0.22f, by + 1.2f, -0.2f, new Vector3(0.04f, 0.7f, 0.04f), 1f); }
                    }
                    // attic: paired deep-set office windows, two storeys
                    for (int fl = 0; fl < 2; fl++) for (int h = 0; h < 2; h++)
                        { float a0 = u0 + h * bay * 0.5f, a1 = a0 + bay * 0.5f, y0 = 15.6f + fl * 2.9f; f.Opening(a0, a1, y0, y0 + 2.9f, a0 + 0.7f, a1 - 0.7f, y0 + 0.75f, y0 + 2.45f, 0.35f, S_WIN, WinCell(rnd), true, true); }
                    f.Wall(S_STONE, u0, u0 + bay, 21.4f, TOP);
                    if (i > 0) f.Box(S_STONE, u0, front ? 18.4f : 11f, -0.12f, new Vector3(0.9f, front ? 5.6f : 20.4f, 0.24f));   // pilasters
                }
                foreach (float u in new[] { 0.9f, f.L - 0.9f }) f.Box(S_STONE, u, 11.1f, -0.15f, new Vector3(1.8f, 21.8f, 0.3f));
                f.Box(S_STONE, f.L * 0.5f, 0.85f, -0.2f, new Vector3(f.L + 0.4f, 1.3f, 0.4f));
                f.Box(C_PLAIN, f.L * 0.5f, 15.2f, -0.18f, new Vector3(f.L + 0.36f, 0.5f, 0.36f)); f.Box(C_PLAIN, f.L * 0.5f, 15.52f, -0.3f, new Vector3(f.L + 0.6f, 0.16f, 0.6f));
                // cornice with dentils, then an open balustrade
                f.Box(C_PLAIN, f.L * 0.5f, TOP - 0.45f, -0.2f, new Vector3(f.L + 0.4f, 0.3f, 0.4f)); f.Box(C_PLAIN, f.L * 0.5f, TOP + 0.05f, -0.45f, new Vector3(f.L + 0.9f, 0.28f, 0.9f)); f.Box(C_PLAIN, f.L * 0.5f, TOP + 0.25f, -0.55f, new Vector3(f.L + 1.1f, 0.14f, 1.1f));
                for (float u = 0.3f; u < f.L; u += 0.7f) f.Box(C_PLAIN, u, TOP - 0.2f, -0.42f, new Vector3(0.32f, 0.22f, 0.4f));
                f.Box(C_PLAIN, f.L * 0.5f, TOP + 1.35f, 0f, new Vector3(f.L + 0.3f, 0.16f, 0.36f)); f.Box(C_PLAIN, f.L * 0.5f, TOP + 0.4f, 0f, new Vector3(f.L + 0.3f, 0.2f, 0.36f));
                for (int i = 0; i <= bays; i++) f.Box(C_PLAIN, m + i * bay, TOP + 0.9f, 0f, new Vector3(0.6f, 1.15f, 0.42f));
                for (float u = 0.4f; u < f.L; u += 0.42f) f.Box(C_PLAIN, u, TOP + 0.88f, 0f, new Vector3(0.15f, 0.82f, 0.15f));
            }
            mb.Box(S_ROOF, new Vector3(CX, TOP + 0.1f, 72f), new Vector3(X1 - X0 - 0.2f, 0.2f, Z1 - Z0 - 0.2f), Quaternion.identity, 1f / StoneTile);

            // portico: podium columns carry a deep entablature with a coffered, downlit soffit
            for (int i = 0; i < 11; i++) FlutedColumn(mb, new Vector3(-96f + 6f * i, FY, 47.2f), EB - FY, 0.78f);
            var ent = new Vector3(CX, 0, 50f);
            mb.Box(C_PLAIN, ent + new Vector3(0, EB + 0.35f, 0), new Vector3(64f, 0.7f, 8f), Quaternion.identity, 1f / StoneTile);
            mb.Box(C_PLAIN, ent + new Vector3(0, EB + 1.05f, 0.1f), new Vector3(63.6f, 0.8f, 7.8f), Quaternion.identity, 1f / StoneTile);
            mb.Box(C_PLAIN, ent + new Vector3(0, EB + 1.62f, -0.3f), new Vector3(65.4f, 0.26f, 8.6f), Quaternion.identity, 1f / StoneTile); mb.Box(C_PLAIN, ent + new Vector3(0, EB + 1.82f, -0.4f), new Vector3(65.8f, 0.14f, 8.8f), Quaternion.identity, 1f / StoneTile);
            for (float x = X0 + 0.3f; x < X1; x += 0.7f) mb.Box(C_PLAIN, new Vector3(x, EB + 1.37f, 45.95f), new Vector3(0.32f, 0.22f, 0.36f), Quaternion.identity, 1f / StoneTile);
            for (int i = 0; i < 10; i++)
            {
                float x = -93f + 6f * i;
                foreach (float zz in new[] { 48.9f, 53.3f }) mb.Box(C_PLAIN, new Vector3(x, EB - 0.12f, zz), new Vector3(4.6f, 0.24f, 0.25f), Quaternion.identity, 1f / StoneTile);
                foreach (float xx in new[] { -2.3f, 2.3f }) mb.Box(C_PLAIN, new Vector3(x + xx, EB - 0.12f, 51.1f), new Vector3(0.25f, 0.24f, 4.6f), Quaternion.identity, 1f / StoneTile);
                Revolve(mb, C_GLOW, new Vector3(x, 0, 51.1f), new List<Vector2> { new Vector2(0.22f, EB - 0.03f), new Vector2(0f, EB - 0.05f) }, 16);
            }

            // dome: square plinth, drum with arched windows between pilasters, ribbed copper shell, lantern
            var dc = new Vector3(CX, TOP, 72f); const float RD = 11f;
            mb.Box(S_STONE, dc + Vector3.up * 0.9f, new Vector3(27f, 1.8f, 27f), Quaternion.identity, 1f / StoneTile); mb.Box(S_STONE, dc + Vector3.up * 1.85f, new Vector3(27.6f, 0.25f, 27.6f), Quaternion.identity, 1f / StoneTile);
            Revolve(mb, C_PLAIN, dc, Hard(RD + 1f, 1.9f, RD + 1f, 2.5f, RD, 2.6f, RD, 7f, RD + 0.5f, 7.1f, RD + 0.5f, 7.4f, RD + 0.9f, 7.6f, RD + 0.9f, 7.8f, RD - 0.1f, 7.9f), 72, 28f);
            for (int k = 0; k < 20; k++)
            {
                float a = k * 18f; var n = Pol(Vector3.zero, 1, a, 0); var t = Vector3.Cross(Vector3.up, n);
                ArchWindow(new F { mb = mb, a = dc + n * (RD + 0.02f) - t * 0.9f, t = t, n = n, L = 1.8f, rnd = rnd }, 0.9f, TOP - TOP + 3.2f, 1.3f, 5.3f, 0.9f, S_SPANDREL);
                var n2 = Pol(Vector3.zero, 1, a + 9f, 0); mb.Box(C_PLAIN, dc + n2 * (RD + 0.1f) + Vector3.up * 4.8f, new Vector3(0.6f, 4.4f, 0.5f), Quaternion.LookRotation(n2), 1f / StoneTile);
            }
            var prof = new List<Vector2>(); for (int i = 0; i <= 24; i++) { float t = i / 24f * 1.45f; prof.Add(new Vector2((RD - 0.2f) * Mathf.Cos(t), 7.85f + 9.4f * Mathf.Sin(t))); }
            Revolve(mb, C_COPPER, dc, prof, 80, 1f);
            for (int k = 0; k < 20; k++)
            { var pts = new List<Vector3>(); var rad = new List<float>(); float a = k * 18f + 9f; foreach (var p in prof) { pts.Add(Pol(dc, p.x + 0.03f, a, dc.y + p.y)); rad.Add(0.05f + 0.1f * p.x / RD); } mb.Tube(C_COPPER, pts, rad, 6, 1f); }
            float lt = 7.85f + 9.4f * Mathf.Sin(1.45f);
            Revolve(mb, C_PLAIN, dc, Hard(1.7f, lt - 0.3f, 1.7f, lt + 0.2f, 1.2f, lt + 0.25f), 32, 3f); Revolve(mb, S_SPANDREL, dc, Hard(1f, lt + 0.2f, 1f, lt + 2.2f), 24);
            for (int k = 0; k < 8; k++) Bar(mb, C_PLAIN, Pol(dc, 1.25f, k * 45, dc.y + lt + 0.2f), Pol(dc, 1.25f, k * 45, dc.y + lt + 2.2f), 0.13f, 10);
            Revolve(mb, C_PLAIN, dc, Hard(1.5f, lt + 2.2f, 1.6f, lt + 2.45f, 1.3f, lt + 2.5f), 32, 3f); Revolve(mb, C_COPPER, dc, new List<Vector2> { new Vector2(1.3f, lt + 2.5f), new Vector2(1.15f, lt + 3.1f), new Vector2(0.7f, lt + 3.6f), new Vector2(0.1f, lt + 3.85f) }, 24);
            Bar(mb, C_GOLD, dc + Vector3.up * (lt + 3.8f), dc + Vector3.up * (lt + 5.6f), 0.05f, 8);
            Revolve(mb, C_GOLD, dc + Vector3.up * (lt + 4.2f), new List<Vector2> { new Vector2(0.02f, -0.3f), new Vector2(0.24f, -0.2f), new Vector2(0.3f, 0), new Vector2(0.24f, 0.2f), new Vector2(0.02f, 0.3f) }, 16);
            CivicGO(g, "Gov_Building", mb, mats);

            // ---- plaza
            var pz = new MB(CSUBS); const float P = 1.2f; float x0 = PC.x - PH, x1 = PC.x + PH, z0 = 16f, z1 = 109f, y = GY + 0.01f;
            UpRect(pz, C_PAVER, x0, x1, z0, z1, y, P);
            for (float x = -96f; x <= -20f; x += 12f) UpRect(pz, C_DARK, x - 0.2f, x + 0.2f, z0, 41.6f, y + 0.006f, 1f);
            for (float z = 20f; z < 41f; z += 10f) UpRect(pz, C_DARK, x0, x1, z - 0.2f, z + 0.2f, y + 0.007f, 1f);
            // podium and full-width steps
            pz.Box(C_GRANITE, new Vector3(CX, (FY + 0.2f) * 0.5f, 49.6f), new Vector3(66f, FY - 0.2f, 9.2f), Quaternion.identity, 1f);
            UpRect(pz, C_PAVER, CX - 32.9f, CX + 32.9f, 45.1f, 54f, FY + 0.008f, P);
            for (int i = 0; i < 6; i++) { float h = (FY - y) * (i + 1) / 7f; pz.Box(C_GRANITE, new Vector3(CX, y + h * 0.5f, 42.8f + i * 0.4f + (45f - 42.6f - i * 0.4f) * 0.5f - 0.2f), new Vector3(60f, h, 45f - 42.6f - i * 0.4f), Quaternion.identity, 1f); }
            foreach (float s in new[] { -1f, 1f })
            {
                pz.Box(S_STONE, new Vector3(CX + s * 31.4f, 0.95f, 43.6f), new Vector3(2.6f, 1.5f, 3.2f), Quaternion.identity, 1f / StoneTile); pz.Box(C_GRANITE, new Vector3(CX + s * 31.4f, 1.76f, 43.6f), new Vector3(2.8f, 0.12f, 3.4f), Quaternion.identity);
                foreach (float h in new[] { 10f, 20f }) for (float q = 0; q < 1; q += 1) { float x = CX + s * h; foreach (int k in new[] { 0, 5 }) Bar(pz, S_FRAME, new Vector3(x, y + k * 0.2f, 42.6f + k * 0.45f), new Vector3(x, y + k * 0.2f + 0.95f, 42.6f + k * 0.45f), 0.025f, 8); Bar(pz, S_FRAME, new Vector3(x, y + 0.95f, 42.6f), new Vector3(x, y + 1.95f, 44.85f), 0.03f, 8); }
            }
            // twin reflecting pools either side of the entrance axis, hedges and benches round them
            var jets = new GameObject("Pool_Water").transform; jets.SetParent(g, false); var gl = LightGroup("Government");
            foreach (float s in new[] { -1f, 1f })
            {
                float cx = CX + s * 17f, hw = 10f; if (s > 0) { }
                float a0 = cx - hw, a1 = cx + hw, b0 = 26f, b1 = 36f; float t = 0.5f;
                pz.Box(C_DARK, new Vector3(cx, y + 0.2f, b0 + t * .5f), new Vector3(2 * hw, 0.4f, t), Quaternion.identity); pz.Box(C_DARK, new Vector3(cx, y + 0.2f, b1 - t * .5f), new Vector3(2 * hw, 0.4f, t), Quaternion.identity);
                pz.Box(C_DARK, new Vector3(a0 + t * .5f, y + 0.2f, 31f), new Vector3(t, 0.4f, 9f), Quaternion.identity); pz.Box(C_DARK, new Vector3(a1 - t * .5f, y + 0.2f, 31f), new Vector3(t, 0.4f, 9f), Quaternion.identity);
                UpRect(pz, C_WATER, a0 + t, a1 - t, b0 + t, b1 - t, y + 0.3f, 3f);
                for (int k = 0; k < 6; k++) Jet(jets, "Jet", new Vector3(a0 + 2.5f + k * 3f, y + 0.3f, 31f), Vector3.up, 4.6f, 70, 0.09f, 0.93f, 1.2f);
                for (int k = 0; k < 3; k++) Bench(pz, new Vector3(a0 + 3.5f + k * 6.5f, y, b0 - 1.8f), 180f);
                foreach (float hx in new[] { a0 + 4.6f, a1 - 4.6f }) { pz.Box(C_GRANITE, new Vector3(hx, y + 0.12f, 38.4f), new Vector3(8.4f, 0.24f, 1.5f), Quaternion.identity); pz.Box(C_HEDGE, new Vector3(hx, y + 0.55f, 38.4f), new Vector3(8f, 0.8f, 1.1f), Quaternion.identity, 0.8f); }
                foreach (float lx in new[] { a0 - 1.5f, a1 + 1.5f }) { ParkLamp(pz, new Vector3(lx, y, 24.6f)); CivicLight(gl, new Vector3(lx, y + 4.3f, 24.6f), Vector3.zero, 60f, 17f, 0, new Color(1f, 0.82f, 0.6f)); }
            }
            Revolve(pz, C_GRANITE, new Vector3(-24f, 0, 24f), Hard(1.6f, y, 1.6f, y + 0.25f, 1.1f, y + 0.25f, 1.1f, y + 0.5f, 0.2f, y + 0.5f), 40, 4f);
            Revolve(pz, S_WHITE, new Vector3(-24f, 0, 24f), new List<Vector2> { new Vector2(0.24f, y + 0.5f), new Vector2(0.1f, 28.4f) }, 20);
            Revolve(pz, C_GOLD, new Vector3(-24f, 28.55f, 24f), new List<Vector2> { new Vector2(0.02f, -0.24f), new Vector2(0.17f, -0.17f), new Vector2(0.24f, 0), new Vector2(0.17f, 0.17f), new Vector2(0.01f, 0.24f) }, 16);
            var plaza = CivicGO(g, "Gov_Plaza", pz, mats, true, true);
            var cm = plaza.AddComponent<Amra.CivicMotion>(); cm.kind = Amra.CivicMotion.Kind.Water; cm.submesh = System.Array.IndexOf(plaza.GetComponent<Renderer>().sharedMaterials, mats[C_WATER]);
            for (int i = 0; i < 11; i++) { var go = new GameObject("ColumnCollider"); go.transform.SetParent(g, false); go.transform.position = new Vector3(-96f + 6f * i, FY + 3f, 47.2f); var cc = go.AddComponent<CapsuleCollider>(); cc.radius = 1f; cc.height = 8f; }

            // flag
            var fm = new MB(1); const int FXN = 40, FYN = 16; const float FL = 9f, FH = 4.5f; int fs = fm.v.Count;
            for (int j = 0; j <= FYN; j++) for (int i = 0; i <= FXN; i++) { float u = i / (float)FXN, v = j / (float)FYN; fm.V(new Vector3(u * FL, (v - 1f) * FH, 0), Vector3.back, new Vector2(u, v)); }
            for (int j = 0; j < FYN; j++) for (int i = 0; i < FXN; i++) { int a = fs + j * (FXN + 1) + i; fm.Quad(0, a, a + FXN + 1, a + FXN + 2, a + 1); }
            var flagM = CityDresser.Mat("Flag_Jordan", Color.white, 0.15f, 0f, Cached("Flag_Jordan", FlagTexture)); flagM.SetFloat("_Cull", 0f); flagM.doubleSidedGI = true;
            var flag = CivicGO(g, "Flag_Jordan", fm, new[] { flagM }); flag.transform.position = new Vector3(-23.88f, 28f, 24f); flag.transform.rotation = Quaternion.Euler(0, 25f, 0);
            flag.AddComponent<Amra.CivicMotion>().kind = Amra.CivicMotion.Kind.Flag;

            // night: warm wash up the colonnade, cool light on the dome, flag spot
            for (int i = 0; i < 5; i++) CivicLight(gl, new Vector3(-90f + 12f * i, FY + 0.4f, 50.5f), Vector3.up, 60f, 16f, 100f, new Color(1f, 0.78f, 0.52f));
            foreach (float s in new[] { -1f, 1f }) CivicLight(gl, new Vector3(CX + s * 20f, TOP + 1f, 55.5f), (dc + Vector3.up * 11f - new Vector3(CX + s * 20f, TOP + 1f, 55.5f)).normalized, 700f, 45f, 55f, new Color(1f, 0.88f, 0.7f));
            CivicLight(gl, new Vector3(-20f, 1f, 20f), (new Vector3(-20f, 26f, 23f) - new Vector3(-20f, 1f, 20f)).normalized, 900f, 40f, 30f, Color.white);
            return "government centre built";
        }

        public static string BuildCivic()
        {
            var mats = CivicMaterials(LoadMats());
            string r = BuildPark(mats) + " | " + BuildGovernment(mats);
            var atmo = Object.FindFirstObjectByType<Amra.AmraAtmosphere>(); if (atmo) { atmo.SendMessage("Awake"); atmo.Apply(atmo.current); }
            AssetDatabase.SaveAssets();
            return r + " | " + SetupEra();
        }
    }
}
