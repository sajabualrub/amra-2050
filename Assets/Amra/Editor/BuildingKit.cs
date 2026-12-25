using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MB = Amra.EditorTools.CityDresser.MB;

namespace Amra.EditorTools
{
    /// <summary>
    /// Replaces the blockout residential boxes with real facade geometry: recessed windows with frames and sills,
    /// interiors (blinds / curtains / rooms) behind the glass, balconies with glass rails, limestone fins and
    /// mashrabiya screens, shopfronts with canopies, and Jordanian rooftops (black water tanks, solar heaters, AC units).
    /// </summary>
    public static partial class BuildingKit
    {
        public const int Version = 3;
        const string MeshDir = "Assets/Amra/Meshes/Buildings";

        const int S_STONE = 0, S_FRAME = 1, S_WIN = 2, S_SHOP = 3, S_METAL = 4, S_RAIL = 5, S_ROOF = 6, S_TANK = 7, S_SOLAR = 8, S_WHITE = 9, S_MASH = 10, S_SIGN = 11, S_OFFICE = 12, S_SPANDREL = 13, SUBS = 14;
        const float StoneTile = 2.4f;

        // ================================================================== textures
        static Texture2D Tex(int w, int h, bool linear = false, string name = "t") =>
            new Texture2D(w, h, TextureFormat.RGBA32, true, linear) { name = name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };

        /// <summary>Jordanian limestone ashlar, 60x30 cm blocks, running bond. 512 px = 2.4 m.</summary>
        static void StoneTextures(out Texture2D alb, out Texture2D nrm)
        {
            const int S = 512, BW = 128, BH = 64;
            var px = new Color[S * S];
            var h = new float[S, S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int row = y / BH;
                    int xo = (x + (row % 2) * (BW / 2)) % S;
                    int col = xo / BW;
                    int lx = xo % BW, ly = y % BH;
                    float edge = Mathf.Min(Mathf.Min(lx, BW - 1 - lx), Mathf.Min(ly, BH - 1 - ly));
                    float joint = 1f - CityDresser.SStep(0.6f, 2.2f, edge);
                    float u = x / (float)S, v = y / (float)S;
                    float block = (CityDresser.Hash(col, row, 71) - 0.5f) * 0.07f;
                    float fine = (CityDresser.Hash(x, y, 72) - 0.5f) * 0.035f;
                    float mid = (CityDresser.Fbm(u * 8, v * 8, 8, 3, 73) - 0.5f) * 0.06f;
                    float streak = (CityDresser.Fbm(u * 16, v * 2, 16, 2, 74) - 0.5f) * 0.035f;
                    float fossil = CityDresser.Hash(x / 2, y / 2, 75) > 0.985f ? -0.06f : 0f;
                    float tone = 0.9f + block + fine + mid + streak + fossil;
                    tone = Mathf.Lerp(tone, 0.74f, joint);
                    px[y * S + x] = new Color(tone, tone * 0.985f, tone * 0.955f, 1f);
                    h[x, y] = (1f - joint) * 0.6f + fine * 2f + mid;
                }
            alb = Tex(S, S, false, "Bldg_Stone_Albedo"); alb.SetPixels(px); alb.Apply(true);
            nrm = CityDresser.NormalFromHeight(h, 3f, "Bldg_Stone_Normal");
        }

        static float G(float x, float c, float w) => Mathf.Exp(-(x - c) * (x - c) / (w * w));

        /// <summary>4x4 atlas of what you see through a residential window, plus the matching night-lit emission atlas.</summary>
        static void WindowAtlas(out Texture2D alb, out Texture2D emi)
        {
            const int S = 1024, C = 256;
            var pa = new Color[S * S];
            var pe = new Color[S * S];
            Color[] fabric = { new Color(0.86f, 0.82f, 0.74f), new Color(0.55f, 0.18f, 0.16f), new Color(0.46f, 0.48f, 0.36f), new Color(0.5f, 0.56f, 0.62f) };
            Color[] wall = { new Color(0.62f, 0.58f, 0.52f), new Color(0.5f, 0.52f, 0.55f), new Color(0.66f, 0.6f, 0.5f), new Color(0.45f, 0.42f, 0.4f) };
            var lit = new HashSet<int> { 1, 4, 9, 10, 13 };
            Color warm = new Color(1f, 0.78f, 0.5f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int cx = x / C, cy = y / C, cell = cy * 4 + cx;
                    float u = (x % C) / (float)C, v = (y % C) / (float)C;
                    int k = cell % 4;
                    Color room = Color.Lerp(wall[k] * 0.22f, wall[k] * 0.12f, v);
                    if (v < 0.22f) room = wall[(k + 1) % 4] * 0.09f;                              // floor
                    if (v > 0.22f && v < 0.42f && u > 0.18f && u < 0.62f) room = fabric[(k + 2) % 4] * 0.16f;   // sofa
                    if (u > 0.74f && u < 0.78f && v > 0.22f && v < 0.62f) room *= 0.6f;           // lamp stand
                    Color roomLit = Color.Lerp(warm * 0.25f, warm * (0.55f + 0.5f * G(u, 0.5f, 0.35f)), v) * (v < 0.22f ? 0.35f : 1f);
                    Color a, e = Color.black;
                    bool on = lit.Contains(cell);
                    if (cell < 4)
                    {
                        float f = 0.45f + 0.12f * k;                                    // blinds pulled down to f
                        if (v > 1f - f) { float slat = 0.82f + 0.18f * Mathf.Sin(v * 140f); a = fabric[k] * slat; if (on) e = warm * 0.8f * slat; }
                        else { a = room; if (on) e = roomLit; }
                    }
                    else if (cell < 8)
                    {
                        float w = 0.28f + 0.05f * k;
                        bool cur = u < w || u > 1f - w;
                        float fold = 0.72f + 0.28f * Mathf.Sin(u * 70f + k);
                        if (cur) { a = fabric[k] * fold; if (on) e = Color.Lerp(fabric[k], warm, 0.6f) * 0.75f * fold; }
                        else { a = room; if (on) e = roomLit; }
                    }
                    else if (cell < 12)
                    {
                        a = room; if (on) e = roomLit;
                        if (v > 0.9f) a *= 0.7f;
                    }
                    else
                    {
                        float fold = 0.85f + 0.15f * Mathf.Sin(u * 55f + k * 2f);
                        a = new Color(0.86f, 0.86f, 0.84f) * fold * 0.85f;
                        if (on) e = warm * 0.9f * fold;
                    }
                    // cell border = window frame inner shadow
                    float bd = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                    float sh = CityDresser.SStep(0f, 0.04f, bd);
                    a *= 0.55f * (0.6f + 0.4f * sh); e *= sh;
                    a.a = 1f;
                    pa[y * S + x] = a; pe[y * S + x] = new Color(e.r, e.g, e.b, 1f);
                }
            alb = Tex(S, S, false, "Bldg_Window_Albedo"); alb.wrapMode = TextureWrapMode.Clamp; alb.SetPixels(pa); alb.Apply(true);
            emi = Tex(S, S, false, "Bldg_Window_Emission"); emi.wrapMode = TextureWrapMode.Clamp; emi.SetPixels(pe); emi.Apply(true);
        }

        /// <summary>2x2 atlas of shop interiors (grocery, cafe, fashion, pharmacy). Same texture is the emission.</summary>
        static Texture2D ShopAtlas()
        {
            const int S = 1024, C = 512;
            var p = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int cell = (y / C) * 2 + x / C;
                    float u = (x % C) / (float)C, v = (y % C) / (float)C;
                    Color c;
                    float ceil = v > 0.88f ? 1f : 0f;
                    if (cell == 0)            // grocery: aisles of small packs, receding into the store
                    {
                        c = new Color(0.78f, 0.78f, 0.76f);
                        float band = Mathf.Repeat(v * 9f, 1f);
                        if (v > 0.14f && v < 0.8f)
                        {
                            if (band < 0.08f) c = new Color(0.55f, 0.55f, 0.56f);                       // shelf edge
                            else if (band < 0.8f)
                            {
                                int pk = (int)(u * 220f) + (int)(v * 9f) * 197;
                                float hu = CityDresser.Hash(pk, 3, 11);
                                c = Color.HSVToRGB(hu, 0.28f + 0.2f * CityDresser.Hash(pk, 4, 11), 0.45f + 0.35f * CityDresser.Hash(pk, 5, 11));
                                c *= 0.75f + 0.25f * (band - 0.08f) / 0.72f;
                            }
                        }
                    }
                    else if (cell == 1)       // cafe: warm wood, pendant lights, tables
                    {
                        c = Color.Lerp(new Color(0.32f, 0.21f, 0.13f), new Color(0.55f, 0.42f, 0.3f), v);
                        for (int i = 0; i < 5; i++) c += new Color(1f, 0.75f, 0.45f) * 0.7f * G(u, 0.1f + i * 0.2f, 0.022f) * G(v, 0.76f, 0.035f);
                        if (v > 0.2f && v < 0.24f && Mathf.Repeat(u * 5f, 1f) < 0.55f) c = new Color(0.2f, 0.13f, 0.08f);
                        if (v > 0.12f && v < 0.2f && Mathf.Repeat(u * 5f + 0.1f, 1f) < 0.08f) c = new Color(0.18f, 0.12f, 0.08f);
                    }
                    else if (cell == 2)       // fashion: garments on rails, neutral palette
                    {
                        c = new Color(0.86f, 0.84f, 0.8f);
                        if (v > 0.32f && v < 0.7f)
                        {
                            int g = (int)(u * 90f);
                            float hu = CityDresser.Hash(g, 5, 12);
                            if (Mathf.Repeat(u * 90f, 1f) < 0.8f) c = Color.HSVToRGB(hu, 0.18f, 0.2f + 0.55f * CityDresser.Hash(g, 6, 12));
                        }
                        if (v > 0.7f && v < 0.715f) c = new Color(0.3f, 0.3f, 0.3f);                       // rail
                    }
                    else                      // pharmacy: white shelving, green accents
                    {
                        c = new Color(0.9f, 0.92f, 0.91f);
                        float band = Mathf.Repeat(v * 8f, 1f);
                        if (v > 0.15f && v < 0.82f && band < 0.06f) c = new Color(0.16f, 0.48f, 0.34f);
                        else if (v > 0.15f && v < 0.82f && band < 0.75f && CityDresser.Hash((int)(u * 200), (int)(v * 8), 13) > 0.3f)
                            c = new Color(0.93f, 0.93f, 0.91f) * (0.7f + 0.3f * CityDresser.Hash((int)(u * 200), 1, 14));
                    }
                    // depth: the store falls off toward the sides and back
                    c *= 0.6f + 0.4f * G(u, 0.5f, 0.55f);
                    if (v < 0.12f) c = c * 0.45f + new Color(0.35f, 0.34f, 0.33f) * 0.55f;   // floor
                    if (ceil > 0) c = new Color(0.95f, 0.95f, 0.92f) * (Mathf.Repeat(u * 5f, 1f) < 0.5f ? 1f : 0.6f);
                    c.a = 1f;
                    p[y * S + x] = c;
                }
            var t = Tex(S, S, false, "Bldg_Shop_Atlas"); t.wrapMode = TextureWrapMode.Clamp; t.SetPixels(p); t.Apply(true);
            return t;
        }

        /// <summary>Geometric lattice (8-point star grid) for the mashrabiya screens. One tile = 0.5 m.</summary>
        static Texture2D MashrabiyaTexture()
        {
            const int S = 256;
            var p = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S - 0.5f, v = y / (float)S - 0.5f;
                    float d1 = Mathf.Min(Mathf.Abs(u), Mathf.Abs(v));
                    float d2 = Mathf.Min(Mathf.Abs(u + v), Mathf.Abs(u - v)) * 0.7071f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ring = Mathf.Abs(r - 0.28f);
                    float edge = Mathf.Min(Mathf.Abs(Mathf.Abs(u) - 0.5f), Mathf.Abs(Mathf.Abs(v) - 0.5f));
                    float line = Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(ring, edge));
                    float a = line < 0.028f ? 1f : 0f;
                    float tone = 0.86f + 0.06f * CityDresser.Hash(x, y, 31);
                    p[y * S + x] = new Color(tone, tone * 0.97f, tone * 0.92f, a);
                }
            var t = Tex(S, S, false, "Bldg_Mashrabiya"); t.SetPixels(p); t.Apply(true);
            CityDresser.FixCutoutMips(t, 0.5f);
            return t;
        }


        /// <summary>Office floors seen through a curtain wall. 4 rows (variants) x one 12 m strip each, tileable along u.</summary>
        static void OfficeAtlas(out Texture2D alb, out Texture2D emi)
        {
            const int S = 1024, R = 256;
            var pa = new Color[S * S]; var pe = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int row = y / R;
                    float u = x / (float)S, v = (y % R) / (float)R;
                    int bay = (int)(u * 8f);
                    float bu = Mathf.Repeat(u * 8f, 1f);
                    bool on = CityDresser.Hash(bay, row, 41) < 0.58f;
                    bool blinds = CityDresser.Hash(bay, row, 42) < 0.3f;
                    float blindTo = 1f - 0.25f - 0.5f * CityDresser.Hash(bay, row, 43);
                    Color c = new Color(0.32f, 0.34f, 0.37f);                                  // core / back wall
                    if (v < 0.22f) c = new Color(0.22f, 0.22f, 0.24f);                           // carpet
                    float desk = CityDresser.Hash((int)(u * 32f), row, 44);
                    if (v > 0.24f && v < 0.29f && desk > 0.25f) c = new Color(0.78f, 0.76f, 0.72f);   // desk tops
                    if (v > 0.29f && v < 0.37f && desk > 0.45f && Mathf.Repeat(u * 32f, 1f) < 0.35f) c = new Color(0.05f, 0.05f, 0.06f); // monitors
                    if (v > 0.14f && v < 0.24f && desk > 0.6f && Mathf.Repeat(u * 32f + 0.5f, 1f) < 0.2f) c = new Color(0.08f, 0.08f, 0.09f); // chairs
                    if (v > 0.37f && v < 0.55f && CityDresser.Hash((int)(u * 9f), row, 45) < 0.18f) c = new Color(0.62f, 0.66f, 0.7f); // glass partitions
                    bool ceiling = v > 0.86f;
                    bool panel = ceiling && Mathf.Repeat(u * 20f, 1f) < 0.55f && v > 0.9f;
                    if (ceiling) c = panel ? new Color(0.9f, 0.92f, 0.94f) : new Color(0.62f, 0.63f, 0.64f);
                    Color e = Color.black;
                    if (on)
                    {
                        e = Color.Lerp(new Color(0.18f, 0.2f, 0.22f), new Color(0.5f, 0.54f, 0.58f), v) * 0.9f;
                        if (v > 0.24f && v < 0.29f && desk > 0.25f) e = new Color(0.7f, 0.72f, 0.74f);
                        if (panel) e = new Color(1f, 1f, 1f) * 1.4f;
                        if (v > 0.29f && v < 0.37f && desk > 0.45f && Mathf.Repeat(u * 32f, 1f) < 0.35f) e = new Color(0.3f, 0.42f, 0.6f);
                    }
                    if (blinds && v > blindTo) { float sl = 0.82f + 0.18f * Mathf.Sin(v * 300f); c = new Color(0.8f, 0.8f, 0.78f) * sl; e = on ? new Color(0.75f, 0.77f, 0.78f) * sl : Color.black; }
                    float edge = CityDresser.SStep(0f, 0.04f, Mathf.Min(bu, 1f - bu));
                    c *= 0.5f * (0.7f + 0.3f * edge); e *= 0.6f + 0.4f * edge;
                    pa[y * S + x] = new Color(c.r, c.g, c.b, 1f); pe[y * S + x] = new Color(e.r, e.g, e.b, 1f);
                }
            alb = Tex(S, S, false, "Bldg_Office_Albedo"); alb.wrapModeV = TextureWrapMode.Clamp; alb.SetPixels(pa); alb.Apply(true);
            emi = Tex(S, S, false, "Bldg_Office_Emission"); emi.wrapModeV = TextureWrapMode.Clamp; emi.SetPixels(pe); emi.Apply(true);
        }

        // ================================================================== materials
        public class Mats { public Material[] stone; public Material frame, win, shop, metal, rail, roof, tank, solar, white, mash, sign, office, spandrel; }

        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
        }

        static void Emit(Material m, Texture2D map, Color c)
        {
            m.SetTexture("_EmissionMap", map);
            m.SetColor("_EmissionColor", c);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        public static Mats Materials()
        {
            StoneTextures(out var sa, out var sn);
            sa = CityDresser.SaveTex(sa, "Bldg_Stone_Albedo"); sn = CityDresser.SaveTex(sn, "Bldg_Stone_Normal");
            WindowAtlas(out var wa, out var we);
            wa = CityDresser.SaveTex(wa, "Bldg_Window_Albedo"); we = CityDresser.SaveTex(we, "Bldg_Window_Emission");
            var shopT = CityDresser.SaveTex(ShopAtlas(), "Bldg_Shop_Atlas");
            var mashT = CityDresser.SaveTex(MashrabiyaTexture(), "Bldg_Mashrabiya");

            var m = new Mats();
            m.stone = new[]
            {
                CityDresser.Mat("Bldg_Stone_White", new Color(0.97f, 0.95f, 0.91f), 0.18f, 0f, sa, sn),
                CityDresser.Mat("Bldg_Stone_Cream", new Color(0.95f, 0.88f, 0.76f), 0.18f, 0f, sa, sn),
                CityDresser.Mat("Bldg_Stone_Sand", new Color(0.93f, 0.86f, 0.73f), 0.18f, 0f, sa, sn),
            };
            m.frame = CityDresser.Mat("Bldg_Frame", new Color(0.16f, 0.17f, 0.18f), 0.55f, 0.6f);
            m.win = CityDresser.Mat("Bldg_WindowGlass", Color.white, 0.94f, 0f, wa);
            Emit(m.win, we, new Color(1f, 0.85f, 0.65f) * 1.1f);
            m.shop = CityDresser.Mat("Bldg_ShopGlass", Color.white, 0.93f, 0f, shopT);
            Emit(m.shop, shopT, new Color(1f, 0.95f, 0.88f) * 0.9f);
            m.metal = CityDresser.Mat("Bldg_DarkMetal", new Color(0.12f, 0.12f, 0.13f), 0.45f, 0.7f);
            m.rail = CityDresser.Mat("Bldg_RailGlass", new Color(0.62f, 0.74f, 0.78f, 0.28f), 0.95f, 0f);
            Transparent(m.rail);
            m.roof = CityDresser.Mat("Bldg_Roof", new Color(0.62f, 0.6f, 0.57f), 0.12f, 0f, sa, sn);
            m.tank = CityDresser.Mat("Bldg_WaterTank", new Color(0.05f, 0.05f, 0.055f), 0.42f, 0f);
            m.solar = CityDresser.Mat("Bldg_Solar", new Color(0.05f, 0.08f, 0.16f), 0.9f, 0.3f);
            m.white = CityDresser.Mat("Bldg_WhiteMetal", new Color(0.86f, 0.86f, 0.84f), 0.5f, 0.2f);
            m.mash = CityDresser.Mat("Bldg_Mashrabiya", new Color(0.93f, 0.88f, 0.78f), 0.2f, 0f, mashT, null, new Vector2(2f, 2f));
            CityDresser.MakeCutout(m.mash, 0.5f);
            m.sign = CityDresser.Emissive("Bldg_SignStrip", new Color(0.9f, 0.9f, 0.88f), new Color(1f, 0.93f, 0.8f) * 1.6f);
            OfficeAtlas(out var oa, out var oe);
            oa = CityDresser.SaveTex(oa, "Bldg_Office_Albedo"); oe = CityDresser.SaveTex(oe, "Bldg_Office_Emission");
            m.office = CityDresser.Mat("Bldg_OfficeGlass", new Color(0.92f, 0.96f, 1f), 0.95f, 0.1f, oa);
            Emit(m.office, oe, new Color(0.92f, 0.96f, 1f) * 1.1f);
            m.spandrel = CityDresser.Mat("Bldg_Spandrel", new Color(0.07f, 0.09f, 0.1f), 0.92f, 0.4f);
            foreach (var x in new[] { m.frame, m.win, m.shop, m.metal, m.rail, m.roof, m.tank, m.solar, m.white, m.mash, m.sign, m.office, m.spandrel }) EditorUtility.SetDirty(x);
            AssetDatabase.SaveAssets();
            return m;
        }

        // ================================================================== facade geometry
        class F
        {
            public MB mb; public Vector3 a, t, n; public float L, uOff; public System.Random rnd;
            public Vector3 P(float u, float y, float d) => a + t * u + Vector3.up * y - n * d;
            public Quaternion Rot => Quaternion.LookRotation(n, Vector3.up);

            public void Quad(int s, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nn, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
            { mb.Quad(s, mb.V(p0, nn, u0), mb.V(p1, nn, u1), mb.V(p2, nn, u2), mb.V(p3, nn, u3)); }

            /// <summary>Wall rectangle facing out at depth d (stone UVs in metres).</summary>
            public void Wall(int s, float u0, float u1, float y0, float y1, float d = 0f)
            {
                if (u1 - u0 < 0.001f || y1 - y0 < 0.001f) return;
                float k = 1f / StoneTile;
                Quad(s, P(u0, y0, d), P(u1, y0, d), P(u1, y1, d), P(u0, y1, d), n,
                    new Vector2((u0 + uOff) * k, y0 * k), new Vector2((u1 + uOff) * k, y0 * k), new Vector2((u1 + uOff) * k, y1 * k), new Vector2((u0 + uOff) * k, y1 * k));
            }

            public void Box(int s, float u, float y, float d, Vector3 size, float uvScale = 1f / StoneTile)
            { mb.Box(s, P(u, y, d), size, Rot, uvScale); }

            /// <summary>A recessed opening: wall strips around it inside [u0,u1]x[y0,y1], reveals, glass with an atlas cell, frame and sill.</summary>
            public void Opening(float u0, float u1, float y0, float y1, float wx0, float wx1, float sy, float hy, float D, int glassSub, Rect cell, bool mullion, bool sill, int wallSub = S_STONE)
            {
                Wall(wallSub, u0, wx0, y0, y1); Wall(wallSub, wx1, u1, y0, y1);
                Wall(wallSub, wx0, wx1, y0, sy); Wall(wallSub, wx0, wx1, hy, y1);
                float k = 1f / StoneTile;
                // reveals
                Quad(wallSub, P(wx0, sy, 0), P(wx0, sy, D), P(wx0, hy, D), P(wx0, hy, 0), t, new Vector2(0, sy * k), new Vector2(D * k, sy * k), new Vector2(D * k, hy * k), new Vector2(0, hy * k));
                Quad(wallSub, P(wx1, sy, 0), P(wx1, sy, D), P(wx1, hy, D), P(wx1, hy, 0), -t, new Vector2(0, sy * k), new Vector2(D * k, sy * k), new Vector2(D * k, hy * k), new Vector2(0, hy * k));
                Quad(wallSub, P(wx0, sy, 0), P(wx1, sy, 0), P(wx1, sy, D), P(wx0, sy, D), Vector3.up, new Vector2(wx0 * k, 0), new Vector2(wx1 * k, 0), new Vector2(wx1 * k, D * k), new Vector2(wx0 * k, D * k));
                Quad(wallSub, P(wx0, hy, 0), P(wx1, hy, 0), P(wx1, hy, D), P(wx0, hy, D), Vector3.down, new Vector2(wx0 * k, 0), new Vector2(wx1 * k, 0), new Vector2(wx1 * k, D * k), new Vector2(wx0 * k, D * k));
                // glass with the interior cell
                float m = 0.02f;
                Quad(glassSub, P(wx0, sy, D), P(wx1, sy, D), P(wx1, hy, D), P(wx0, hy, D), n,
                    new Vector2(cell.xMin + m * cell.width, cell.yMin + m * cell.height), new Vector2(cell.xMax - m * cell.width, cell.yMin + m * cell.height),
                    new Vector2(cell.xMax - m * cell.width, cell.yMax - m * cell.height), new Vector2(cell.xMin + m * cell.width, cell.yMax - m * cell.height));
                // frame (front faces just in front of the glass)
                float fw = 0.055f, fd = D - 0.012f;
                FrameBar(wx0, wx0 + fw, sy, hy, fd); FrameBar(wx1 - fw, wx1, sy, hy, fd);
                FrameBar(wx0, wx1, sy, sy + fw, fd); FrameBar(wx0, wx1, hy - fw, hy, fd);
                if (mullion) { float mc = (wx0 + wx1) * 0.5f; FrameBar(mc - fw * 0.5f, mc + fw * 0.5f, sy, hy, fd); }
                if (sill) Box(S_STONE, (wx0 + wx1) * 0.5f, sy - 0.035f, -0.03f, new Vector3(wx1 - wx0 + 0.14f, 0.07f, 0.1f + D));
            }

            public void FrameBar(float u0, float u1, float y0, float y1, float d)
            {
                Quad(S_FRAME, P(u0, y0, d), P(u1, y0, d), P(u1, y1, d), P(u0, y1, d), n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // tiny side faces so the frame reads in grazing light
                Quad(S_FRAME, P(u0, y0, d), P(u0, y0, d + 0.012f), P(u0, y1, d + 0.012f), P(u0, y1, d), -t, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                Quad(S_FRAME, P(u1, y0, d), P(u1, y0, d + 0.012f), P(u1, y1, d + 0.012f), P(u1, y1, d), t, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
        }

        static Rect WinCell(System.Random r) { int c = r.Next(16); return new Rect((c % 4) * 0.25f, (c / 4) * 0.25f, 0.25f, 0.25f); }
        static Rect ShopCell(System.Random r) { int c = r.Next(4); return new Rect((c % 2) * 0.5f, (c / 2) * 0.5f, 0.5f, 0.5f); }

        static void GroundFloor(F f, float y0, float y1)
        {
            const float margin = 0.9f, pier = 0.55f, D = 0.38f;
            f.Wall(S_STONE, 0, margin, y0, y1);
            f.Wall(S_STONE, f.L - margin, f.L, y0, y1);
            float span = f.L - 2 * margin;
            int nb = Mathf.Max(1, Mathf.RoundToInt(span / 4.6f));
            float bay = span / nb;
            float gTop = y0 + 3.0f;
            var cell = ShopCell(f.rnd);
            for (int i = 0; i < nb; i++)
            {
                if (i % 3 == 0) cell = ShopCell(f.rnd);   // a shop spans ~3 bays
                float u0 = margin + i * bay, u1 = u0 + bay;
                float wx0 = u0 + pier * 0.5f, wx1 = u1 - pier * 0.5f;
                // per-bay slice of the atlas cell so a shop interior runs continuously across its glass
                int j = i % 3;
                var sub = new Rect(cell.xMin + cell.width * j / 3f, cell.yMin, cell.width / 3f, cell.height);
                f.Opening(u0, u1, y0, gTop, wx0, wx1, y0 + 0.14f, gTop, D, S_SHOP, sub, false, false);
                // storefront mullions + door transom
                float fd = D - 0.012f;
                int mull = Mathf.Max(1, Mathf.RoundToInt((wx1 - wx0) / 1.6f));
                for (int k = 1; k < mull; k++) { float mu = Mathf.Lerp(wx0, wx1, k / (float)mull); f.FrameBar(mu - 0.03f, mu + 0.03f, y0 + 0.14f, gTop, fd); }
                f.FrameBar(wx0, wx1, gTop - 0.55f, gTop - 0.5f, fd);
                f.FrameBar(wx0, wx0 + 0.06f, y0 + 0.14f, gTop, fd); f.FrameBar(wx1 - 0.06f, wx1, y0 + 0.14f, gTop, fd);
                // sign band: dark fascia with a backlit strip, then stone up to the first floor
                f.Wall(S_METAL, u0 + 0.05f, u1 - 0.05f, gTop, gTop + 0.6f, -0.06f);
                f.Box(S_METAL, (u0 + u1) * 0.5f, gTop + 0.3f, -0.03f, new Vector3(bay - 0.1f, 0.6f, 0.06f), 1f);
                f.Box(S_SIGN, (u0 + u1) * 0.5f, gTop + 0.04f, -0.075f, new Vector3(bay - 0.3f, 0.035f, 0.03f), 1f);
                f.Wall(S_STONE, u0, u1, gTop, gTop + 0.6f, 0f);
                f.Wall(S_STONE, u0, u1, gTop + 0.6f, y1);
                if (f.rnd.NextDouble() < 0.45)   // canopy
                    f.Box(S_METAL, (u0 + u1) * 0.5f, gTop - 0.02f, -0.85f, new Vector3(bay - 0.25f, 0.09f, 1.7f), 1f);
            }
            // plinth band
            f.Box(S_STONE, f.L * 0.5f, y1 - 0.12f, -0.05f, new Vector3(f.L, 0.24f, 0.1f));
        }

        static void UpperFloors(F f, float y0, int floors, float fh, int style)
        {
            const float margin = 0.75f;
            f.Wall(S_STONE, 0, margin, y0, y0 + floors * fh);
            f.Wall(S_STONE, f.L - margin, f.L, y0, y0 + floors * fh);
            float span = f.L - 2 * margin;
            float target = style == 2 ? 4.2f : 3.3f;
            int nb = Mathf.Max(1, Mathf.RoundToInt(span / target));
            float bay = span / nb;
            for (int fl = 0; fl < floors; fl++)
            {
                float fy = y0 + fl * fh;
                for (int i = 0; i < nb; i++)
                {
                    float u0 = margin + i * bay, u1 = u0 + bay, mid = (u0 + u1) * 0.5f;
                    bool balcony = style == 0 && (i % 3 == 1) && nb >= 3;
                    float ww, sy, hy;
                    if (balcony) { ww = bay * 0.62f; sy = fy + 0.06f; hy = fy + Mathf.Min(2.55f, fh - 0.55f); }
                    else if (style == 2) { ww = bay * 0.84f; sy = fy + 0.75f; hy = fy + fh - 0.5f; }
                    else { ww = Mathf.Min(1.6f, bay * 0.52f); sy = fy + 0.9f; hy = fy + Mathf.Min(2.7f, fh - 0.6f); }
                    float D = style == 1 ? 0.3f : 0.2f;
                    f.Opening(u0, u1, fy, fy + fh, mid - ww * 0.5f, mid + ww * 0.5f, sy, hy, D, S_WIN, WinCell(f.rnd), ww > 1.25f, !balcony && style != 2);
                    if (balcony) Balcony(f, mid, fy, bay * 0.9f);
                    if (style == 1 && f.rnd.NextDouble() < 0.35)
                    {
                        // mashrabiya screen standing off the window
                        float w = ww + 0.3f, x0 = mid - w * 0.5f, x1 = mid + w * 0.5f, b = sy - 0.1f, tp = hy + 0.1f, d = -0.28f;
                        f.Quad(S_MASH, f.P(x0, b, d), f.P(x1, b, d), f.P(x1, tp, d), f.P(x0, tp, d), f.n, new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, tp - b), new Vector2(0, tp - b));
                        f.Box(S_STONE, mid, b - 0.05f, -0.14f, new Vector3(w + 0.1f, 0.1f, 0.32f));
                        f.Box(S_STONE, mid, tp + 0.05f, -0.14f, new Vector3(w + 0.1f, 0.1f, 0.32f));
                    }
                }
                // floor line
                if (style == 2) f.Box(S_STONE, f.L * 0.5f, fy + 0.22f, -0.09f, new Vector3(f.L + 0.02f, 0.44f, 0.18f));
                else if (fl > 0) f.Box(S_STONE, f.L * 0.5f, fy, -0.03f, new Vector3(f.L, 0.12f, 0.06f));
            }
            if (style == 1)
                for (int i = 0; i <= nb; i++)   // full-height limestone fins between bays
                {
                    float u = margin + i * bay;
                    f.Box(S_STONE, u, y0 + floors * fh * 0.5f, -0.22f, new Vector3(0.28f, floors * fh, 0.44f));
                }
        }

        static void Balcony(F f, float mid, float fy, float w)
        {
            const float depth = 1.35f, rail = 1.05f;
            f.Box(S_STONE, mid, fy - 0.09f, -depth * 0.5f, new Vector3(w, 0.18f, depth));
            float x0 = mid - w * 0.5f + 0.05f, x1 = mid + w * 0.5f - 0.05f, d = -depth + 0.06f, b = fy, tp = fy + rail;
            // glass panes (front + sides), drawn both ways by the transparent material's Cull Off
            f.Quad(S_RAIL, f.P(x0, b, d), f.P(x1, b, d), f.P(x1, tp, d), f.P(x0, tp, d), f.n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            f.Quad(S_RAIL, f.P(x0, b, d), f.P(x0, b, -0.05f), f.P(x0, tp, -0.05f), f.P(x0, tp, d), -f.t, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            f.Quad(S_RAIL, f.P(x1, b, d), f.P(x1, b, -0.05f), f.P(x1, tp, -0.05f), f.P(x1, tp, d), f.t, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            // handrail
            f.Box(S_METAL, mid, tp + 0.02f, d, new Vector3(w - 0.08f, 0.05f, 0.06f), 1f);
            f.Box(S_METAL, x0, tp + 0.02f, (d - 0.05f) * 0.5f, new Vector3(0.05f, 0.05f, depth - 0.1f), 1f);
            f.Box(S_METAL, x1, tp + 0.02f, (d - 0.05f) * 0.5f, new Vector3(0.05f, 0.05f, depth - 0.1f), 1f);
            // an AC unit on some balconies (very local)
            if (f.rnd.NextDouble() < 0.45)
            {
                float ax = f.rnd.NextDouble() < 0.5 ? x0 + 0.55f : x1 - 0.55f;
                f.Box(S_WHITE, ax, fy + 0.33f, -depth + 0.45f, new Vector3(0.85f, 0.62f, 0.32f), 1f);
                f.Quad(S_METAL, f.P(ax - 0.33f, fy + 0.08f, -depth + 0.288f), f.P(ax + 0.2f, fy + 0.08f, -depth + 0.288f), f.P(ax + 0.2f, fy + 0.58f, -depth + 0.288f), f.P(ax - 0.33f, fy + 0.58f, -depth + 0.288f), f.n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
        }

        static void Rooftop(MB mb, Vector3 mn, Vector3 mx, float y, System.Random r, int floors)
        {
            float k = 1f / StoneTile;
            // roof slab
            int a = mb.V(new Vector3(mn.x, y, mn.z), Vector3.up, new Vector2(mn.x * k, mn.z * k));
            int b = mb.V(new Vector3(mx.x, y, mn.z), Vector3.up, new Vector2(mx.x * k, mn.z * k));
            int c = mb.V(new Vector3(mx.x, y, mx.z), Vector3.up, new Vector2(mx.x * k, mx.z * k));
            int d = mb.V(new Vector3(mn.x, y, mx.z), Vector3.up, new Vector2(mn.x * k, mx.z * k));
            mb.Quad(S_ROOF, a, b, c, d);
            // parapet + coping
            float w = mx.x - mn.x, dz = mx.z - mn.z, ph = 1.05f, th = 0.26f;
            var q = Quaternion.identity;
            mb.Box(S_STONE, new Vector3((mn.x + mx.x) * 0.5f, y + ph * 0.5f, mn.z + th * 0.5f), new Vector3(w, ph, th), q, k);
            mb.Box(S_STONE, new Vector3((mn.x + mx.x) * 0.5f, y + ph * 0.5f, mx.z - th * 0.5f), new Vector3(w, ph, th), q, k);
            mb.Box(S_STONE, new Vector3(mn.x + th * 0.5f, y + ph * 0.5f, (mn.z + mx.z) * 0.5f), new Vector3(th, ph, dz), q, k);
            mb.Box(S_STONE, new Vector3(mx.x - th * 0.5f, y + ph * 0.5f, (mn.z + mx.z) * 0.5f), new Vector3(th, ph, dz), q, k);
            mb.Box(S_FRAME, new Vector3((mn.x + mx.x) * 0.5f, y + ph + 0.03f, mn.z + th * 0.5f), new Vector3(w + 0.06f, 0.06f, th + 0.08f), q, 1f);
            mb.Box(S_FRAME, new Vector3((mn.x + mx.x) * 0.5f, y + ph + 0.03f, mx.z - th * 0.5f), new Vector3(w + 0.06f, 0.06f, th + 0.08f), q, 1f);
            mb.Box(S_FRAME, new Vector3(mn.x + th * 0.5f, y + ph + 0.03f, (mn.z + mx.z) * 0.5f), new Vector3(th + 0.08f, 0.06f, dz), q, 1f);
            mb.Box(S_FRAME, new Vector3(mx.x - th * 0.5f, y + ph + 0.03f, (mn.z + mx.z) * 0.5f), new Vector3(th + 0.08f, 0.06f, dz), q, 1f);

            Vector3 ctr = (mn + mx) * 0.5f; ctr.y = y;
            // stair / lift penthouse
            var pc = ctr + new Vector3((float)(r.NextDouble() - 0.5) * w * 0.3f, 1.6f, (float)(r.NextDouble() - 0.5) * dz * 0.3f);
            mb.Box(S_STONE, pc, new Vector3(4.2f, 3.2f, 3.4f), q, k);
            mb.Box(S_FRAME, pc + new Vector3(0, 1.64f, 0), new Vector3(4.4f, 0.08f, 3.6f), q, 1f);
            mb.Box(S_METAL, pc + new Vector3(0.8f, -0.45f, -1.71f), new Vector3(0.95f, 2.1f, 0.03f), q, 1f);

            // Jordanian rooftop: rows of black water tanks on steel stands, flat-plate solar water heaters, AC condensers
            int tanks = Mathf.Clamp(floors * 2, 4, 18);
            float sx = mn.x + 1.6f, sz = mn.z + 1.6f;
            for (int i = 0; i < tanks; i++)
            {
                float x = sx + (i % 6) * 1.35f, z = sz + (i / 6) * 1.5f;
                if (x > mx.x - 1.2f || z > mx.z - 1.2f) break;
                mb.Box(S_METAL, new Vector3(x, y + 0.25f, z), new Vector3(1.2f, 0.06f, 1.2f), q, 1f);
                for (int l = 0; l < 4; l++) mb.Box(S_METAL, new Vector3(x + ((l & 1) == 0 ? -0.55f : 0.55f), y + 0.12f, z + ((l & 2) == 0 ? -0.55f : 0.55f)), new Vector3(0.05f, 0.25f, 0.05f), q, 1f);
                var pts = new List<Vector3> { new Vector3(x, y + 0.28f, z), new Vector3(x, y + 1.45f, z) };
                mb.Tube(S_TANK, pts, new List<float> { 0.52f, 0.52f }, 14, 1f);
            }
            int heaters = Mathf.Clamp(floors, 2, 8);
            for (int i = 0; i < heaters; i++)
            {
                float x = mx.x - 2.2f - (i % 4) * 2.4f, z = mx.z - 2.0f - (i / 4) * 2.6f;
                if (x < mn.x + 2f || z < mn.z + 2f) break;
                var rot = Quaternion.Euler(-32f, 0f, 0f);
                mb.Box(S_SOLAR, new Vector3(x, y + 0.75f, z), new Vector3(2.0f, 0.06f, 1.15f), rot, 1f);
                mb.Box(S_WHITE, new Vector3(x, y + 0.75f, z) + rot * new Vector3(0, -0.06f, 0), new Vector3(2.04f, 0.04f, 1.19f), rot, 1f);
                Vector3 tc = new Vector3(x, y + 1.32f, z + 0.62f);
                mb.Tube(S_WHITE, new List<Vector3> { tc, tc + Vector3.right * 1.0f }, new List<float> { 0.24f, 0.24f }, 12, 1f);
                mb.Tube(S_WHITE, new List<Vector3> { tc, tc - Vector3.right * 1.0f }, new List<float> { 0.24f, 0.24f }, 12, 1f);
                mb.Box(S_METAL, new Vector3(x - 0.9f, y + 0.6f, z + 0.5f), new Vector3(0.05f, 1.2f, 0.05f), q, 1f);
                mb.Box(S_METAL, new Vector3(x + 0.9f, y + 0.6f, z + 0.5f), new Vector3(0.05f, 1.2f, 0.05f), q, 1f);
            }
            int acs = 2 + r.Next(5);
            for (int i = 0; i < acs; i++)
            {
                var p = new Vector3(Mathf.Lerp(mn.x + 2f, mx.x - 2f, (float)r.NextDouble()), y + 0.35f, mn.z + 1.0f + (float)r.NextDouble() * 1.5f);
                mb.Box(S_WHITE, p, new Vector3(0.95f, 0.7f, 0.4f), q, 1f);
                mb.Box(S_METAL, p + new Vector3(-0.1f, 0, -0.205f), new Vector3(0.55f, 0.55f, 0.01f), q, 1f);
            }
            // satellite dishes
            int dishes = r.Next(4);
            for (int i = 0; i < dishes; i++)
            {
                var p = new Vector3(Mathf.Lerp(mn.x + 1f, mx.x - 1f, (float)r.NextDouble()), y + ph + 0.3f, mx.z - 0.15f);
                mb.Tube(S_WHITE, new List<Vector3> { p, p + new Vector3(0, 0.12f, -0.12f) }, new List<float> { 0.42f, 0.38f }, 14, 1f);
            }
        }

        // ================================================================== driver
        static Bounds WBounds(Transform t)
        {
            var mf = t.GetComponent<MeshFilter>();
            var lb = mf && mf.sharedMesh ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            var M = t.localToWorldMatrix;
            var wb = new Bounds(M.MultiplyPoint3x4(lb.min), Vector3.zero);
            for (int i = 0; i < 8; i++)
                wb.Encapsulate(M.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? lb.min.x : lb.max.x, (i & 2) == 0 ? lb.min.y : lb.max.y, (i & 4) == 0 ? lb.min.z : lb.max.z)));
            return wb;
        }

        /// <summary>Adds a material to an atmosphere list with its x1 base emission; records bases for the existing entries too.</summary>
        public static void Register(ref Material[] mats, ref Color[] bases, Material m, Color baseCol)
        {
            var ml = new List<Material>(mats ?? new Material[0]);
            var bl = new List<Color>(bases ?? new Color[0]);
            while (bl.Count < ml.Count) bl.Add(ml[bl.Count] ? ml[bl.Count].GetColor("_EmissionColor") : Color.black);
            int i = ml.IndexOf(m);
            if (i < 0) { ml.Add(m); bl.Add(baseCol); } else bl[i] = baseCol;
            mats = ml.ToArray(); bases = bl.ToArray();
        }

        public static string BuildResidential()
        {
            var M = Materials();
            CityDresser.EnsureDir(MeshDir);
            var blocks = GameObject.Find("AMRA_2050/Blocks").transform;
            int count = 0; long verts = 0;
            foreach (Transform grp in blocks)
            {
                if (!grp.gameObject.activeInHierarchy || grp.name.StartsWith("BlockPlate")) continue;
                foreach (Transform b in grp)
                {
                    if (!b.name.StartsWith("Building_")) continue;
                    var body = b.Find("Body"); var gf = b.Find("GroundFloor");
                    if (!body || !gf) continue;
                    int floors = 3;
                    int.TryParse(b.name.Substring(9).TrimEnd('F'), out floors);
                    var bb = WBounds(body); var gb = WBounds(gf);
                    Vector3 mn = bb.min, mx = bb.max;
                    float y0 = gb.min.y, gTop = gb.max.y, top = bb.max.y;
                    float fh = (top - gTop) / Mathf.Max(1, floors - 1 >= 1 ? floors - 1 : 1);
                    int upper = Mathf.Max(1, floors - 1);
                    fh = (top - gTop) / upper;
                    int seed = Mathf.RoundToInt(mn.x * 7.3f + mn.z * 13.1f);
                    var rnd = new System.Random(seed);
                    int style = ((seed % 3) + 3) % 3;
                    var bodyMat = body.GetComponent<Renderer>().sharedMaterial;
                    int tint = bodyMat && bodyMat.name.Contains("White") ? 0 : bodyMat && bodyMat.name.Contains("Cream") ? 1 : 2;

                    var mb = new MB(SUBS);
                    Vector3[] c = { new Vector3(mn.x, 0, mn.z), new Vector3(mx.x, 0, mn.z), new Vector3(mx.x, 0, mx.z), new Vector3(mn.x, 0, mx.z) };
                    Vector3[] nn = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
                    float uOff = 0f;
                    for (int s = 0; s < 4; s++)
                    {
                        Vector3 a = c[s], e = c[(s + 1) % 4];
                        var f = new F { mb = mb, a = a, t = (e - a).normalized, n = nn[s], L = (e - a).magnitude, uOff = uOff, rnd = rnd };
                        GroundFloor(f, y0, gTop);
                        UpperFloors(f, gTop, upper, fh, style);
                        uOff += f.L;
                    }
                    Rooftop(mb, mn, mx, top, rnd, floors);

                    var mesh = CityDresser.Save(mb.Build("Bldg_" + b.parent.GetSiblingIndex() + "_" + b.GetSiblingIndex()), MeshDir + "/Bldg_" + grp.GetSiblingIndex() + "_" + b.GetSiblingIndex() + ".asset");
                    verts += mesh.vertexCount;

                    foreach (var r in b.GetComponentsInChildren<Renderer>(true)) if (r.name != "Facade3D") r.enabled = false;
                    var go = b.Find("Facade3D") ? b.Find("Facade3D").gameObject : new GameObject("Facade3D");
                    go.transform.SetParent(b, false); go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                    go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
                    var mf = go.GetComponent<MeshFilter>() ? go.GetComponent<MeshFilter>() : go.AddComponent<MeshFilter>();
                    var mr = go.GetComponent<MeshRenderer>() ? go.GetComponent<MeshRenderer>() : go.AddComponent<MeshRenderer>();
                    mf.sharedMesh = mesh;
                    mr.sharedMaterials = new[] { M.stone[tint], M.frame, M.win, M.shop, M.metal, M.rail, M.roof, M.tank, M.solar, M.white, M.mash, M.sign, M.office, M.spandrel };
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    count++;
                }
            }

            // night lighting: register the window/shop glass with the atmosphere
            var atmo = Object.FindFirstObjectByType<Amra.AmraAtmosphere>();
            if (atmo)
            {
                Register(ref atmo.windowMaterials, ref atmo.windowBase, M.win, new Color(1f, 0.84f, 0.62f) * 0.6f);
                Register(ref atmo.shopMaterials, ref atmo.shopBase, M.shop, new Color(1f, 0.95f, 0.88f) * 0.38f);
                Register(ref atmo.shopMaterials, ref atmo.shopBase, M.sign, new Color(1f, 0.93f, 0.8f) * 0.8f);
                EditorUtility.SetDirty(atmo);
                atmo.Apply(atmo.current);
            }
            AssetDatabase.SaveAssets();
            return "buildings " + count + " verts " + verts;
        }
    
        // ================================================================== towers (business district)
        static void CurtainWall(F f, float y0, float y1, float fh)
        {
            int floors = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / fh));
            fh = (y1 - y0) / floors;
            const float D = 0.12f, spand = 0.85f;
            for (int fl = 0; fl < floors; fl++)
            {
                float fy = y0 + fl * fh;
                int row = f.rnd.Next(4);
                float off = (float)f.rnd.NextDouble();
                float vy0 = fy + spand, vy1 = fy + fh;
                // spandrel (opaque) and vision glass with the office strip
                f.Quad(S_SPANDREL, f.P(0, fy, D), f.P(f.L, fy, D), f.P(f.L, vy0, D), f.P(0, vy0, D), f.n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                float r0 = row * 0.25f + 0.004f, r1 = row * 0.25f + 0.246f;
                f.Quad(S_OFFICE, f.P(0, vy0, D), f.P(f.L, vy0, D), f.P(f.L, vy1, D), f.P(0, vy1, D), f.n,
                    new Vector2(off, r0), new Vector2(off + f.L / 12f, r0), new Vector2(off + f.L / 12f, r1), new Vector2(off, r1));
                // transom at each slab
                f.Box(S_FRAME, f.L * 0.5f, fy, 0.02f, new Vector3(f.L, 0.12f, 0.22f), 1f);
            }
            // vertical mullion fins every 1.5 m
            int nm = Mathf.Max(2, Mathf.RoundToInt(f.L / 1.5f));
            for (int i = 0; i <= nm; i++)
            {
                float u = f.L * i / nm;
                bool deep = i % 4 == 0;
                f.Box(S_FRAME, u, (y0 + y1) * 0.5f, deep ? -0.18f : -0.02f, new Vector3(0.07f, y1 - y0, deep ? 0.5f : 0.22f), 1f);
            }
        }

        public static string BuildTowers(Mats M)
        {
            var bd = GameObject.Find("AMRA_2050/Landmarks/Landmark_BusinessDistrict");
            if (!bd) return "no towers";
            int n = 0;
            foreach (Transform tw in bd.transform)
            {
                if (!tw.name.StartsWith("Tower_")) continue;
                var pod = tw.Find("Podium"); var shaft = tw.Find("Shaft");
                if (!pod || !shaft) continue;
                var pb = WBounds(pod); var sb = WBounds(shaft);
                var rnd = new System.Random(tw.GetSiblingIndex() * 911 + 7);
                var mb = new MB(SUBS);
                // podium: shops + a ribbon-glazed first floor
                Vector3 mn = pb.min, mx = pb.max;
                Vector3[] c = { new Vector3(mn.x, 0, mn.z), new Vector3(mx.x, 0, mn.z), new Vector3(mx.x, 0, mx.z), new Vector3(mn.x, 0, mx.z) };
                Vector3[] nn = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
                float uOff = 0;
                for (int s = 0; s < 4; s++)
                {
                    var f = new F { mb = mb, a = c[s], t = (c[(s + 1) % 4] - c[s]).normalized, n = nn[s], L = (c[(s + 1) % 4] - c[s]).magnitude, uOff = uOff, rnd = rnd };
                    GroundFloor(f, mn.y, mn.y + 4.6f);
                    UpperFloors(f, mn.y + 4.6f, 1, mx.y - (mn.y + 4.6f), 2);
                    uOff += f.L;
                }
                // podium roof terrace: slab, glass balustrade, planters
                float py = mx.y;
                int a0 = mb.V(new Vector3(mn.x, py, mn.z), Vector3.up, new Vector2(mn.x / StoneTile, mn.z / StoneTile));
                int a1 = mb.V(new Vector3(mx.x, py, mn.z), Vector3.up, new Vector2(mx.x / StoneTile, mn.z / StoneTile));
                int a2 = mb.V(new Vector3(mx.x, py, mx.z), Vector3.up, new Vector2(mx.x / StoneTile, mx.z / StoneTile));
                int a3 = mb.V(new Vector3(mn.x, py, mx.z), Vector3.up, new Vector2(mn.x / StoneTile, mx.z / StoneTile));
                mb.Quad(S_STONE, a0, a1, a2, a3);
                for (int s = 0; s < 4; s++)
                {
                    Vector3 a = c[s] + Vector3.up * py, b = c[(s + 1) % 4] + Vector3.up * py, t = (b - a).normalized;
                    Vector3 inw = -nn[s] * 0.15f;
                    int g0 = mb.V(a + inw, nn[s], Vector2.zero), g1 = mb.V(b + inw, nn[s], Vector2.right), g2 = mb.V(b + inw + Vector3.up * 1.1f, nn[s], Vector2.one), g3 = mb.V(a + inw + Vector3.up * 1.1f, nn[s], Vector2.up);
                    mb.Quad(S_RAIL, g0, g1, g2, g3);
                    mb.Box(S_FRAME, (a + b) * 0.5f + inw + Vector3.up * 1.12f, new Vector3(Mathf.Abs(t.x) > 0.5f ? (b - a).magnitude : 0.06f, 0.05f, Mathf.Abs(t.z) > 0.5f ? (b - a).magnitude : 0.06f), Quaternion.identity, 1f);
                    for (int k = 1; k < 4; k++)
                    {
                        Vector3 pp = Vector3.Lerp(a, b, k / 4f) - nn[s] * 1.2f + Vector3.up * 0.35f;
                        mb.Box(S_STONE, pp, new Vector3(Mathf.Abs(t.x) > 0.5f ? 3f : 0.9f, 0.7f, Mathf.Abs(t.z) > 0.5f ? 3f : 0.9f), Quaternion.identity, 1f / StoneTile);
                    }
                }
                // shaft: curtain wall on four sides
                mn = sb.min; mx = sb.max;
                c = new[] { new Vector3(mn.x, 0, mn.z), new Vector3(mx.x, 0, mn.z), new Vector3(mx.x, 0, mx.z), new Vector3(mn.x, 0, mx.z) };
                float top = mx.y - 4f;
                for (int s = 0; s < 4; s++)
                {
                    var f = new F { mb = mb, a = c[s], t = (c[(s + 1) % 4] - c[s]).normalized, n = nn[s], L = (c[(s + 1) % 4] - c[s]).magnitude, rnd = rnd };
                    CurtainWall(f, py, top, 3.9f);
                    // crown: open louvred screen hiding the plant
                    f.Quad(S_SPANDREL, f.P(0, top, 0.6f), f.P(f.L, top, 0.6f), f.P(f.L, mx.y + 2f, 0.6f), f.P(0, mx.y + 2f, 0.6f), f.n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    int nl = Mathf.RoundToInt((mx.y + 2f - top) / 0.45f);
                    for (int k = 0; k < nl; k++) f.Box(S_FRAME, f.L * 0.5f, top + 0.25f + k * 0.45f, -0.05f, new Vector3(f.L, 0.06f, 0.35f), 1f);
                }
                mb.Box(S_ROOF, new Vector3((mn.x + mx.x) * 0.5f, top, (mn.z + mx.z) * 0.5f), new Vector3(mx.x - mn.x - 0.4f, 0.3f, mx.z - mn.z - 0.4f), Quaternion.identity, 1f / StoneTile);
                mb.Box(S_SIGN, new Vector3((mn.x + mx.x) * 0.5f, mx.y + 2.15f, (mn.z + mx.z) * 0.5f), new Vector3(mx.x - mn.x + 0.1f, 0.12f, mx.z - mn.z + 0.1f), Quaternion.identity, 1f);

                var mesh = CityDresser.Save(mb.Build("Tower_" + tw.name), MeshDir + "/" + tw.name + ".asset");
                foreach (Transform ch in tw)
                    if (ch.name == "Podium" || ch.name == "Shaft" || ch.name == "Ring" || ch.name == "Crown" || ch.name.StartsWith("Glass") || ch.name.StartsWith("Band"))
                        foreach (var r in ch.GetComponents<Renderer>()) r.enabled = false;
                var go = tw.Find("Facade3D") ? tw.Find("Facade3D").gameObject : new GameObject("Facade3D");
                go.transform.SetParent(tw, false); go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
                var mf = go.GetComponent<MeshFilter>() ? go.GetComponent<MeshFilter>() : go.AddComponent<MeshFilter>();
                var mr = go.GetComponent<MeshRenderer>() ? go.GetComponent<MeshRenderer>() : go.AddComponent<MeshRenderer>();
                mf.sharedMesh = mesh;
                mr.sharedMaterials = new[] { M.stone[0], M.frame, M.win, M.shop, M.metal, M.rail, M.roof, M.tank, M.solar, M.white, M.mash, M.sign, M.office, M.spandrel };
                n++;
            }
            return "towers " + n;
        }


        // ================================================================== mosque
        /// <summary>Two-centred pointed arch outline from left spring point to right spring point (span w, rise r above spring).</summary>
        static List<Vector2> ArchCurve(float w, float spring, float rise, int seg)
        {
            // centres at +-c from the middle so both arcs meet at the apex
            float h = w * 0.5f;
            float c = (rise * rise - h * h) / (2f * h);   // centre offset (negative c = inside span)
            float R = h + c;
            var pts = new List<Vector2>();
            float a0 = Mathf.Atan2(0, -h - c);             // left arc, centred at (+c? ) -> use explicit param below
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                // left half: arc centred at (c, spring) from (-h, spring) up to apex (0, spring+rise)
                float ang0 = Mathf.PI, ang1 = Mathf.Atan2(rise, -c);
                float ang = Mathf.Lerp(ang0, ang1, t);
                pts.Add(new Vector2(c + R * Mathf.Cos(ang), spring + R * Mathf.Sin(ang)));
            }
            for (int i = seg - 1; i >= 0; i--) { var q = pts[i]; pts.Add(new Vector2(-q.x, q.y)); }
            return pts;
        }

        /// <summary>Arch-headed window inlay on a wall: stone moulding band + dark panel (mashrabiya or glass) set just proud of the wall.</summary>
        static void ArchWindow(F f, float u, float y0, float w, float spring, float rise, int panelSub)
        {
            var outer = ArchCurve(w + 0.36f, spring, rise + 0.2f, 10);
            var inner = ArchCurve(w, spring, rise, 10);
            // panel: rectangle + arch fan
            float d = -0.02f;
            int c0 = f.mb.V(f.P(u, (y0 + spring) * 0.5f, d), f.n, new Vector2(0.5f, (spring - y0) * 0.5f / (spring + rise - y0)));
            var ring = new List<Vector2> { new Vector2(-w * 0.5f, y0) };
            ring.AddRange(inner); ring.Add(new Vector2(w * 0.5f, y0));
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % ring.Count];
                int ia = f.mb.V(f.P(u + a.x, a.y, d), f.n, new Vector2(a.x / w + 0.5f, (a.y - y0) / (spring + rise - y0)));
                int ib = f.mb.V(f.P(u + b.x, b.y, d), f.n, new Vector2(b.x / w + 0.5f, (b.y - y0) / (spring + rise - y0)));
                f.mb.Tri(panelSub, c0, ia, ib);
            }
            // moulding: band between outer and inner arch, plus jambs, proud by 0.12
            float md = -0.12f;
            for (int i = 0; i < inner.Count - 1; i++)
            {
                f.Quad(S_STONE, f.P(u + inner[i].x, inner[i].y, md), f.P(u + inner[i + 1].x, inner[i + 1].y, md), f.P(u + outer[i + 1].x, outer[i + 1].y, md), f.P(u + outer[i].x, outer[i].y, md), f.n,
                    new Vector2(inner[i].x, inner[i].y) / StoneTile, new Vector2(inner[i + 1].x, inner[i + 1].y) / StoneTile, new Vector2(outer[i + 1].x, outer[i + 1].y) / StoneTile, new Vector2(outer[i].x, outer[i].y) / StoneTile);
                // soffit of the moulding
                f.Quad(S_STONE, f.P(u + inner[i].x, inner[i].y, md), f.P(u + inner[i + 1].x, inner[i + 1].y, md), f.P(u + inner[i + 1].x, inner[i + 1].y, 0), f.P(u + inner[i].x, inner[i].y, 0), -f.n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            f.Box(S_STONE, u - w * 0.5f - 0.09f, (y0 + spring) * 0.5f, -0.06f, new Vector3(0.18f, spring - y0, 0.12f));
            f.Box(S_STONE, u + w * 0.5f + 0.09f, (y0 + spring) * 0.5f, -0.06f, new Vector3(0.18f, spring - y0, 0.12f));
            f.Box(S_STONE, u, y0 - 0.08f, -0.08f, new Vector3(w + 0.5f, 0.16f, 0.18f));
        }

        static void Revolve(MB mb, int sub, Vector3 c, IList<Vector2> prof, int seg, float uvScale = 1f)
        {
            int start = mb.v.Count;
            for (int i = 0; i < prof.Count; i++)
            {
                Vector2 tg = prof[Mathf.Min(i + 1, prof.Count - 1)] - prof[Mathf.Max(i - 1, 0)];
                Vector2 n2 = new Vector2(tg.y, -tg.x).normalized;
                for (int k = 0; k <= seg; k++)
                {
                    float a = k / (float)seg * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    mb.V(c + dir * prof[i].x + Vector3.up * prof[i].y, (dir * n2.x + Vector3.up * n2.y).normalized, new Vector2(k / (float)seg * uvScale, prof[i].y * 0.25f));
                }
            }
            for (int i = 0; i < prof.Count - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a = start + i * (seg + 1) + k, b = a + 1, cc = b + seg + 1, d = a + seg + 1;
                    mb.Quad(sub, a, b, cc, d);
                }
        }

        static void Crenellations(MB mb, Vector3 a, Vector3 b, float y, Vector3 n)
        {
            // stepped merlons (shurrafat) along the parapet
            float L = (b - a).magnitude; Vector3 t = (b - a).normalized;
            int k = Mathf.FloorToInt(L / 1.2f);
            var rot = Quaternion.LookRotation(n, Vector3.up);
            for (int i = 0; i < k; i++)
            {
                Vector3 p = a + t * ((i + 0.5f) * L / k) + Vector3.up * y;
                mb.Box(S_STONE, p + Vector3.up * 0.25f, new Vector3(0.8f, 0.5f, 0.3f), rot, 1f / StoneTile);
                mb.Box(S_STONE, p + Vector3.up * 0.65f, new Vector3(0.5f, 0.3f, 0.3f), rot, 1f / StoneTile);
                mb.Box(S_STONE, p + Vector3.up * 0.92f, new Vector3(0.22f, 0.24f, 0.3f), rot, 1f / StoneTile);
            }
        }

        static void Finial(MB mb, Vector3 b, float s)
        {
            mb.Tube(S_SIGN + 0, new List<Vector3> { b, b + Vector3.up * 2.2f * s }, new List<float> { 0.06f * s, 0.05f * s }, 8, 1f);
            Revolve(mb, S_SIGN, b + Vector3.up * 0.5f * s, new List<Vector2> { new Vector2(0, -0.28f * s), new Vector2(0.22f * s, -0.18f * s), new Vector2(0.28f * s, 0), new Vector2(0.22f * s, 0.18f * s), new Vector2(0, 0.28f * s) }, 12);
            Revolve(mb, S_SIGN, b + Vector3.up * 1.15f * s, new List<Vector2> { new Vector2(0, -0.2f * s), new Vector2(0.17f * s, -0.12f * s), new Vector2(0.2f * s, 0), new Vector2(0.17f * s, 0.12f * s), new Vector2(0, 0.2f * s) }, 12);
            // crescent: an arc tube opening upward
            var pts = new List<Vector3>(); var rad = new List<float>();
            Vector3 cc = b + Vector3.up * 2.05f * s;
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.Lerp(-0.25f, 1.25f, i / 14f) * Mathf.PI;
                pts.Add(cc + new Vector3(Mathf.Cos(a) * 0.45f * s, -Mathf.Sin(a) * 0.45f * s + 0.45f * s, 0));
                rad.Add(0.07f * s * Mathf.Sin(Mathf.Clamp01(i / 14f) * Mathf.PI) + 0.012f * s);
            }
            mb.Tube(S_SIGN, pts, rad, 8, 1f);
        }

        public static string BuildMosque(Mats M)
        {
            var lm = GameObject.Find("AMRA_2050/Landmarks/Landmark_Mosque");
            if (!lm) return "no mosque";
            var hall = lm.transform.Find("PrayerHall"); var min = lm.transform.Find("Minaret");
            var hb = WBounds(hall); var mnb = WBounds(min);
            var mb = new MB(SUBS);
            var rnd = new System.Random(5);
            Vector3 mn = hb.min, mx = hb.max; mn.y = 0.2f;
            float H = mx.y;
            Vector3[] c = { new Vector3(mn.x, 0, mn.z), new Vector3(mx.x, 0, mn.z), new Vector3(mx.x, 0, mx.z), new Vector3(mn.x, 0, mx.z) };
            Vector3[] nn = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            for (int s = 0; s < 4; s++)
            {
                var f = new F { mb = mb, a = c[s], t = (c[(s + 1) % 4] - c[s]).normalized, n = nn[s], L = (c[(s + 1) % 4] - c[s]).magnitude, rnd = rnd };
                f.Wall(S_STONE, 0, f.L, mn.y, H);
                bool portal = s == 2;   // north face: entrance iwan
                int bays = Mathf.RoundToInt(f.L / 4f);
                for (int i = 0; i < bays; i++)
                {
                    float u = (i + 0.5f) * f.L / bays;
                    if (portal && Mathf.Abs(u - f.L * 0.5f) < 5.5f) continue;
                    ArchWindow(f, u, 2.6f, 1.7f, 7.4f, 1.6f, S_MASH);
                    ArchWindow(f, u, 0.9f, 1.1f, 1.9f, 0.6f, S_WIN);   // low window under it reads as a niche
                }
                // base plinth + cornice band + crenellations
                f.Box(S_STONE, f.L * 0.5f, mn.y + 0.35f, -0.12f, new Vector3(f.L + 0.24f, 0.7f, 0.24f));
                f.Box(S_STONE, f.L * 0.5f, H - 0.5f, -0.15f, new Vector3(f.L + 0.3f, 0.35f, 0.3f));
                f.Box(S_FRAME, f.L * 0.5f, H - 0.95f, -0.05f, new Vector3(f.L, 0.25f, 0.1f), 1f);
                Crenellations(mb, f.P(0, 0, 0.1f), f.P(f.L, 0, 0.1f), H, f.n);
                if (portal)
                {
                    // iwan: projecting block with a tall pointed-arch recess and carved doors
                    float u = f.L * 0.5f, pw = 10f, pd = 1.6f, ph = H + 2.2f;
                    f.Box(S_STONE, u, ph * 0.5f, -pd * 0.5f, new Vector3(pw, ph, pd));
                    var g = new F { mb = mb, a = f.P(u - pw * 0.5f, 0, -pd), t = f.t, n = f.n, L = pw, rnd = rnd };
                    ArchWindow(g, pw * 0.5f, mn.y, 6.4f, 7.6f, 2.8f, S_SPANDREL);
                    // doors
                    g.Box(S_METAL, pw * 0.5f, mn.y + 1.9f, -0.05f, new Vector3(3.2f, 3.8f, 0.12f), 1f);
                    g.Box(S_SIGN, pw * 0.5f, mn.y + 3.95f, -0.12f, new Vector3(3.4f, 0.08f, 0.06f), 1f);
                    // calligraphy-like frieze band above the arch (abstract, no text)
                    g.Box(S_FRAME, pw * 0.5f, ph - 1.1f, -0.06f, new Vector3(pw - 1f, 0.7f, 0.08f), 1f);
                    Crenellations(mb, g.P(0, 0, 0.1f), g.P(pw, 0, 0.1f), ph, f.n);
                }
            }
            // flat roof
            mb.Box(S_ROOF, new Vector3((mn.x + mx.x) * 0.5f, H - 0.1f, (mn.z + mx.z) * 0.5f), new Vector3(mx.x - mn.x - 0.1f, 0.2f, mx.z - mn.z - 0.1f), Quaternion.identity, 1f / StoneTile);

            // dome: square base -> octagonal transition -> drum with arched windows -> pointed dome -> finial
            Vector3 dc = new Vector3((mn.x + mx.x) * 0.5f, H, (mn.z + mx.z) * 0.5f);
            float R = 8.2f;
            mb.Box(S_STONE, dc + Vector3.up * 0.8f, new Vector3(2 * R + 2.4f, 1.6f, 2 * R + 2.4f), Quaternion.identity, 1f / StoneTile);
            mb.Tube(S_STONE, new List<Vector3> { dc + Vector3.up * 1.6f, dc + Vector3.up * 2.6f }, new List<float> { R + 1.2f, R + 1.2f }, 8, 0.25f);
            Revolve(mb, S_STONE, dc, new List<Vector2> { new Vector2(R + 0.3f, 2.6f), new Vector2(R + 0.3f, 5.6f) }, 48, 12f);
            for (int k = 0; k < 16; k++)
            {
                float a = k / 16f * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var f = new F { mb = mb, a = dc + n * (R + 0.31f) - Vector3.Cross(Vector3.up, n) * 0.7f, t = Vector3.Cross(Vector3.up, n), n = n, L = 1.4f, rnd = rnd };
                ArchWindow(f, 0.7f, 3.0f, 0.75f, 4.4f, 0.55f, S_WIN);
            }
            mb.Tube(S_FRAME, new List<Vector3> { dc + Vector3.up * 5.6f, dc + Vector3.up * 5.85f }, new List<float> { R + 0.55f, R + 0.55f }, 48, 0.25f);
            var prof = new List<Vector2>();
            for (int i = 0; i <= 18; i++)
            {
                float t = i / 18f;
                float r = R * Mathf.Cos(t * Mathf.PI * 0.5f) * (1f + 0.06f * Mathf.Sin(t * Mathf.PI));
                float y = 5.85f + 10.5f * Mathf.Pow(Mathf.Sin(t * Mathf.PI * 0.5f), 0.85f);
                if (i == 18) r = 0f;
                prof.Add(new Vector2(r, y));
            }
            Revolve(mb, S_SOLAR, dc, prof, 64, 24f);
            Finial(mb, dc + Vector3.up * 16.2f, 1.6f);

            // minaret
            Vector3 mc = new Vector3(mnb.center.x, 0.2f, mnb.center.z);
            float sq = 4.2f;
            mb.Box(S_STONE, mc + Vector3.up * 5.2f, new Vector3(sq, 10.4f, sq), Quaternion.identity, 1f / StoneTile);
            for (int s = 0; s < 4; s++)
            {
                Vector3 n = nn[s]; Vector3 t = Vector3.Cross(Vector3.up, n);
                var f = new F { mb = mb, a = mc + n * (sq * 0.5f) - t * (sq * 0.5f), t = t, n = n, L = sq, rnd = rnd };
                ArchWindow(f, sq * 0.5f, 6.2f, 0.9f, 8.6f, 0.8f, S_MASH);
            }
            mb.Box(S_STONE, mc + Vector3.up * 10.6f, new Vector3(sq + 0.4f, 0.4f, sq + 0.4f), Quaternion.identity, 1f / StoneTile);
            var oct = new List<Vector3> { mc + Vector3.up * 10.8f, mc + Vector3.up * 30f };
            mb.Tube(S_STONE, oct, new List<float> { 2.05f, 1.8f }, 8, 0.4f, false, 2f);
            // bands on the shaft
            for (int k = 0; k < 3; k++) mb.Tube(S_FRAME, new List<Vector3> { mc + Vector3.up * (16f + k * 5f), mc + Vector3.up * (16.3f + k * 5f) }, new List<float> { 2.0f - k * 0.07f, 2.0f - k * 0.07f }, 8, 1f);
            // balcony: stepped corbels, floor, railing posts
            Revolve(mb, S_STONE, mc, new List<Vector2> { new Vector2(1.8f, 29.6f), new Vector2(2.1f, 30.0f), new Vector2(2.1f, 30.2f), new Vector2(2.45f, 30.6f), new Vector2(2.45f, 30.8f), new Vector2(2.8f, 31.2f), new Vector2(2.8f, 31.45f), new Vector2(0f, 31.45f) }, 24);
            mb.Tube(S_STONE, new List<Vector3> { mc + Vector3.up * 32.35f, mc + Vector3.up * 32.5f }, new List<float> { 2.75f, 2.75f }, 24, 1f, false);
            for (int k = 0; k < 24; k++)
            {
                float a = k / 24f * Mathf.PI * 2f;
                mb.Box(S_STONE, mc + new Vector3(Mathf.Cos(a) * 2.7f, 31.9f, Mathf.Sin(a) * 2.7f), new Vector3(0.12f, 0.9f, 0.12f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), 1f);
            }
            mb.Tube(S_STONE, new List<Vector3> { mc + Vector3.up * 31.45f, mc + Vector3.up * 37f }, new List<float> { 1.45f, 1.35f }, 16, 0.4f, false, 2f);
            // lantern with arched openings + cap dome
            for (int k = 0; k < 8; k++)
            {
                float a = k / 8f * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var f = new F { mb = mb, a = mc + n * 1.36f - Vector3.Cross(Vector3.up, n) * 0.4f, t = Vector3.Cross(Vector3.up, n), n = n, L = 0.8f, rnd = rnd };
                ArchWindow(f, 0.4f, 33f, 0.45f, 35.2f, 0.4f, S_SPANDREL);
            }
            Revolve(mb, S_STONE, mc, new List<Vector2> { new Vector2(1.35f, 37f), new Vector2(1.65f, 37.3f), new Vector2(1.65f, 37.55f), new Vector2(1.25f, 37.6f) }, 24);
            var cap = new List<Vector2>();
            for (int i = 0; i <= 10; i++) { float t = i / 10f; cap.Add(new Vector2(i == 10 ? 0 : 1.25f * Mathf.Cos(t * Mathf.PI * 0.5f), 37.6f + 2.6f * Mathf.Pow(Mathf.Sin(t * Mathf.PI * 0.5f), 0.85f))); }
            Revolve(mb, S_SOLAR, mc, cap, 32, 8f);
            Finial(mb, mc + Vector3.up * 40.1f, 0.9f);

            // courtyard: ablution fountain (octagonal basin) and an arcade (riwaq) along the east and west sides of the hall
            Vector3 fc = new Vector3(dc.x, 0.2f, mx.z + 14f);
            mb.Tube(S_STONE, new List<Vector3> { fc, fc + Vector3.up * 0.7f }, new List<float> { 3.2f, 3.2f }, 8, 0.4f);
            mb.Tube(S_SPANDREL, new List<Vector3> { fc + Vector3.up * 0.6f, fc + Vector3.up * 0.62f }, new List<float> { 2.95f, 2.95f }, 8, 1f);
            mb.Tube(S_STONE, new List<Vector3> { fc + Vector3.up * 0.6f, fc + Vector3.up * 1.6f }, new List<float> { 0.35f, 0.22f }, 8, 1f);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? mn.x - 3.2f : mx.x + 3.2f;
                Vector3 n = side == 0 ? Vector3.left : Vector3.right;
                int bays = 6; float L = mx.z - mn.z, bay = L / bays;
                for (int i = 0; i <= bays; i++)
                {
                    Vector3 cp = new Vector3(x, 0.2f, mn.z + i * bay);
                    mb.Tube(S_STONE, new List<Vector3> { cp, cp + Vector3.up * 4.2f }, new List<float> { 0.32f, 0.28f }, 12, 0.5f);
                    mb.Box(S_STONE, cp + Vector3.up * 4.35f, new Vector3(0.8f, 0.3f, 0.8f), Quaternion.identity, 1f / StoneTile);
                }
                // arch spandrel wall above the columns with pointed arch soffits (as inlays both sides)
                var f = new F { mb = mb, a = new Vector3(x, 0, side == 0 ? mx.z : mn.z), t = side == 0 ? Vector3.back : Vector3.forward, n = n, L = L, rnd = rnd };
                f.Wall(S_STONE, 0, L, 4.5f, 7.0f, -0.0f);
                f.Box(S_STONE, L * 0.5f, 7.15f, -0.1f, new Vector3(L + 0.2f, 0.3f, 0.5f));
                for (int i = 0; i < bays; i++) ArchWindow(f, (i + 0.5f) * bay, 4.5f, bay - 0.8f, 4.5f, 2.0f, S_SPANDREL);
                // roof of the arcade back to the hall
                mb.Box(S_ROOF, new Vector3((x + (side == 0 ? mn.x : mx.x)) * 0.5f, 7.0f, (mn.z + mx.z) * 0.5f), new Vector3(3.4f, 0.3f, L), Quaternion.identity, 1f / StoneTile);
                Crenellations(mb, new Vector3(x, 0, mn.z) + n * 0.1f, new Vector3(x, 0, mx.z) + n * 0.1f, 7.3f, n);
            }

            var mesh = CityDresser.Save(mb.Build("Mosque"), MeshDir + "/Mosque.asset");
            foreach (var r in lm.GetComponentsInChildren<Renderer>(true)) if (r.name != "Facade3D" && r.name != "Courtyard") r.enabled = false;
            var go = lm.transform.Find("Facade3D") ? lm.transform.Find("Facade3D").gameObject : new GameObject("Facade3D");
            go.transform.SetParent(lm.transform, false); go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
            var mf = go.GetComponent<MeshFilter>() ? go.GetComponent<MeshFilter>() : go.AddComponent<MeshFilter>();
            var mr = go.GetComponent<MeshRenderer>() ? go.GetComponent<MeshRenderer>() : go.AddComponent<MeshRenderer>();
            mf.sharedMesh = mesh;
            var gold = CityDresser.Mat("Mosque_Gold", new Color(0.83f, 0.66f, 0.32f), 0.8f, 1f);
            var tile = DomeTileMaterial();
            mr.sharedMaterials = new[] { M.stone[0], gold, M.win, M.shop, CityDresser.Mat("Mosque_Wood", new Color(0.28f, 0.17f, 0.09f), 0.35f, 0f), M.rail, M.roof, M.tank, tile, M.white, M.mash, gold, M.office, M.spandrel };
            return "mosque verts " + mesh.vertexCount;
        }

        /// <summary>Turquoise-blue glazed tile for the dome: small tiles with gold arabesque lines.</summary>
        static Material DomeTileMaterial()
        {
            const int S = 512;
            var p = new Color[S * S]; var h = new float[S, S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    float tu = Mathf.Repeat(u * 16f, 1f), tv = Mathf.Repeat(v * 16f, 1f);
                    float grout = Mathf.Min(Mathf.Min(tu, 1 - tu), Mathf.Min(tv, 1 - tv));
                    float lu = u * 4f, lv = v * 4f;
                    float lat = Mathf.Abs(Mathf.Sin((lu + lv) * Mathf.PI)) * Mathf.Abs(Mathf.Sin((lu - lv) * Mathf.PI));
                    bool line = lat < 0.07f;
                    float var = (CityDresser.Hash(x / 32, y / 32, 61) - 0.5f) * 0.08f;
                    Color c = new Color(0.05f, 0.33f + var, 0.52f + var);
                    if (line) c = new Color(0.78f, 0.62f, 0.3f);
                    if (grout < 0.05f) c *= 0.7f;
                    p[y * S + x] = new Color(c.r, c.g, c.b, 1f);
                    h[x, y] = grout < 0.05f ? 0f : 1f;
                }
            var t = Tex(S, S, false, "Mosque_DomeTile"); t.SetPixels(p); t.Apply(true);
            t = CityDresser.SaveTex(t, "Mosque_DomeTile");
            var n = CityDresser.SaveTex(CityDresser.NormalFromHeight(h, 1.5f, "Mosque_DomeTile_N"), "Mosque_DomeTile_N");
            return CityDresser.Mat("Mosque_DomeTile", Color.white, 0.82f, 0.1f, t, n);
        }

        // ================================================================== side-street lighting
        public static string SideStreetLights()
        {
            var dressed = GameObject.Find("AMRA_2050/Dressed").transform;
            var any = dressed.Find("StreetLights") ? dressed.Find("StreetLights").GetComponentInChildren<MeshRenderer>() : null;
            if (!any) return "no street light template";
            var mesh = any.GetComponent<MeshFilter>().sharedMesh; var mats = any.sharedMaterials;
            var old = dressed.Find("SideStreetLights"); if (old) Object.DestroyImmediate(old.gameObject);
            var g = new GameObject("SideStreetLights").transform; g.SetParent(dressed, false);
            var lampRoot = GameObject.Find("AMRA_2050/LampLights").transform;
            var oldL = lampRoot.Find("SideStreets"); if (oldL) Object.DestroyImmediate(oldL.gameObject);
            var lr = new GameObject("SideStreets").transform; lr.SetParent(lampRoot, false);
            float[] lines = { -120.5f, 120.5f }, cross = { -120.5f, 0f, 120.5f };
            int n = 0;
            foreach (float line in lines)
                for (int axis = 0; axis < 2; axis++)
                {
                    int k = 0;
                    for (float s = -192f; s <= 192f; s += 24f, k++)
                    {
                        bool near = false; foreach (float c in cross) if (Mathf.Abs(s - c) < 15f) near = true;
                        if (near) continue;
                        float side = (k % 2 == 0) ? 1f : -1f;
                        float off = line + side * 7.1f;
                        Vector3 p = axis == 0 ? new Vector3(off, 0.2f, s) : new Vector3(s, 0.2f, off);
                        Vector3 dir = axis == 0 ? new Vector3(-side, 0, 0) : new Vector3(0, 0, -side);
                        if (Physics.CheckSphere(p + Vector3.up * 3f, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            bool hitDressed = true;
                            foreach (var col in Physics.OverlapSphere(p + Vector3.up * 3f, 1.2f)) if (!col.transform.IsChildOf(dressed)) hitDressed = false;
                            if (!hitDressed) continue;
                        }
                        var go = new GameObject("StreetLight"); go.transform.SetParent(g, false);
                        go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir, Vector3.up));
                        go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                        var lg = new GameObject("LampLight"); lg.transform.SetParent(lr, false);
                        lg.transform.position = go.transform.TransformPoint(new Vector3(0, 9.35f, 2.65f));
                        lg.transform.rotation = Quaternion.LookRotation(Vector3.down, dir);
                        var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.intensity = 150f; l.range = 32f; l.spotAngle = 135f; l.innerSpotAngle = 80f;
                        l.color = new Color(1f, 0.86f, 0.68f); l.shadows = LightShadows.None;
                        n++;
                    }
                }
            var atmo = Object.FindFirstObjectByType<Amra.AmraAtmosphere>(); if (atmo) { atmo.SendMessage("Awake"); atmo.Apply(atmo.current); }
            return "side street lights " + n;
        }

        public static string BuildAll()
        {
            string r = BuildResidential();
            var M = Materials();
            r += "\n" + BuildTowers(M);
            r += "\n" + BuildMosque(M);
            var atmo = Object.FindFirstObjectByType<Amra.AmraAtmosphere>();
            if (atmo) { Register(ref atmo.windowMaterials, ref atmo.windowBase, M.office, new Color(0.92f, 0.96f, 1f) * 0.55f); EditorUtility.SetDirty(atmo); atmo.Apply(atmo.current); }
            r += "\n" + SideStreetLights();
            AssetDatabase.SaveAssets();
            return r;
        }
    }
}
