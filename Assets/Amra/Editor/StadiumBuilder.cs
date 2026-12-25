using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MB = Amra.EditorTools.CityDresser.MB;

namespace Amra.EditorTools
{
    /// <summary>
    /// "Amra Arena": a landmark 45,000-seat football stadium at the south end of the main boulevard.
    /// Superellipse two-tier bowl, twisted white facade fins, floating membrane roof with a floodlight
    /// ring, striped pitch with full FIFA markings, LED boards, screens, palm plaza and night lighting.
    /// Rebuilds AMRA_2050/Dressed/Stadium every run (idempotent).
    /// </summary>
    public static class StadiumBuilder
    {
        public const int Version = 8;
        const string MeshDir = "Assets/Amra/Meshes/City";
        public static readonly Vector3 Center = new Vector3(0f, 0f, -330f);

        const float SE_N = 3f;      // superellipse exponent (squarer than an ellipse)
        const float A0 = 68f, B0 = 50f;   // inner edge of the bowl (half axes, x / z)
        const int N = 192;          // segments around the bowl
        const float Ground = 0.2f;  // plaza / pitch level

        // ---------------------------------------------------------------- geometry helpers
        static float SPow(float c, float e) => Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e);

        /// <summary>Point on the bowl ring at angle index k (0..N), offset d metres outward, height y.</summary>
        static Vector3 P(float k, float d, float y)
        {
            float th = k / N * Mathf.PI * 2f;
            float e = 2f / SE_N;
            return new Vector3((A0 + d) * SPow(Mathf.Cos(th), e), y, (B0 + d) * SPow(Mathf.Sin(th), e));
        }

        static Vector3 Out(float k, float d)
        {
            Vector3 t = P(k + 0.05f, d, 0) - P(k - 0.05f, d, 0);
            Vector3 n = new Vector3(t.z, 0, -t.x).normalized;
            if (Vector3.Dot(n, P(k, d, 0)) < 0) n = -n;
            return n;
        }

        static void QuadP(MB mb, int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            mb.Quad(s, mb.V(a, n, ua), mb.V(b, n, ub), mb.V(c, n, uc), mb.V(d, n, ud));
        }

        // ---------------------------------------------------------------- textures
        static Texture2D SeatTexture()
        {
            const int W = 128, H = 64;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "StadiumSeats", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x % 32) / 32f;   // 4 seats per texture repeat
                    float edge = Mathf.Min(u, 1f - u);
                    float gap = CityDresser.SStep(0.03f, 0.09f, edge);
                    float shade = 0.82f + 0.18f * (y / (float)H);
                    float c = Mathf.Lerp(0.12f, shade, gap);
                    px[y * W + x] = new Color(c, c, c, 1);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static Texture2D GrassTexture()
        {
            const int S = 256;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "PitchGrass", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = CityDresser.Fbm(x / (float)S * 32, y / (float)S * 32, 32, 4, 71);
                    float blade = CityDresser.Hash(x, y, 9);
                    float v = 0.82f + 0.22f * n + 0.08f * (blade - 0.5f);
                    px[y * S + x] = new Color(v, v, v, 1);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static Texture2D NetTexture()
        {
            const int S = 64;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "GoalNet", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool line = (x % 16) < 2 || (y % 16) < 2;
                    px[y * S + x] = new Color(1, 1, 1, line ? 1 : 0);
                }
            t.SetPixels(px); t.Apply(true);
            CityDresser.FixCutoutMips(t, 0.4f);
            return t;
        }

        static Texture2D BoardTexture()
        {
            // LED advertising board: alternating teal / white / gold panels with a scanning gradient
            const int W = 512, H = 32;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "LEDBoards", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[W * H];
            var cols = new[] { new Color(0.0f, 0.75f, 0.78f), new Color(0.95f, 0.97f, 1f), new Color(1f, 0.72f, 0.25f), new Color(0.05f, 0.35f, 0.75f) };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int panel = x / 128;
                    float u = (x % 128) / 128f, v = y / (float)H;
                    Color c = cols[panel];
                    // stylised "logo" blocks + chevrons so boards read as content, not flat colour
                    bool block = (u > 0.12f && u < 0.42f && v > 0.3f && v < 0.7f) || (Mathf.Abs(Mathf.Repeat(u * 6f + v, 1f) - 0.5f) < 0.12f && u > 0.55f);
                    Color bg = Color.Lerp(c * 0.25f, c * 0.5f, v);
                    Color o = block ? c : bg;
                    if (y < 2 || y > H - 3) o = c * 0.1f;
                    o.a = 1; px[y * W + x] = o;
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static Texture2D ScreenTexture()
        {
            const int W = 256, H = 108;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "StadiumScreen", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W, v = y / (float)H;
                    Color c = Color.Lerp(new Color(0.02f, 0.18f, 0.35f), new Color(0f, 0.6f, 0.62f), v);
                    // score bar + two "team" blocks + clock
                    if (v > 0.72f && v < 0.9f && u > 0.18f && u < 0.82f) c = new Color(0.03f, 0.05f, 0.08f);
                    if (v > 0.75f && v < 0.87f && ((u > 0.22f && u < 0.36f) || (u > 0.64f && u < 0.78f))) c = new Color(0.95f, 0.97f, 1f);
                    if (v > 0.75f && v < 0.87f && u > 0.45f && u < 0.55f) c = new Color(1f, 0.75f, 0.25f);
                    float ring = Mathf.Abs(new Vector2(u - 0.5f, (v - 0.38f) * 0.42f).magnitude - 0.12f);
                    if (ring < 0.012f) c = new Color(1f, 1f, 1f);
                    if (x < 3 || x > W - 4 || y < 3 || y > H - 4) c = new Color(0.05f, 0.05f, 0.06f);
                    c.a = 1; px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static Texture2D CushionTexture()
        {
            // ETFE cushion skin: diamond pillows (bright, puffy centres) with slim dark seams.
            // RGB = albedo/emission mask; the same texture drives both, the colour comes from the material.
            const int S = 256;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "StadiumCushions", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    float a = u + v, b = u - v;                       // rotate 45 deg -> diamonds
                    float fa = a - Mathf.Floor(a), fb = b - Mathf.Floor(b);
                    float ea = Mathf.Min(fa, 1 - fa), eb = Mathf.Min(fb, 1 - fb);
                    float seam = CityDresser.SStep(0.0f, 0.035f, Mathf.Min(ea, eb));
                    float puff = 1f - Mathf.Pow(Mathf.Max(Mathf.Abs(fa - 0.5f), Mathf.Abs(fb - 0.5f)) * 2f, 2.2f);
                    float c = Mathf.Lerp(0.18f, 0.72f + 0.28f * puff, seam);
                    px[y * S + x] = new Color(c, c, c, 1);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static bool InStar(float x, float y, float R, float r, int points)
        {
            float ang = Mathf.Atan2(y, x) + Mathf.PI / 2f, d = Mathf.Sqrt(x * x + y * y);
            float seg = Mathf.PI * 2f / points;
            float f = Mathf.Abs(Mathf.Repeat(ang, seg) / seg - 0.5f) * 2f;   // 1 at a tip, 0 between tips
            return d < Mathf.Lerp(r, R, f);
        }

        static Texture2D HaloTexture()
        {
            // 360 deg halo screen content: Jordan flag panels alternating with an AMRA 2050 score panel
            const int W = 1024, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "HaloScreen", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[W * H];
            Color black = new Color(0.02f, 0.02f, 0.02f), white = new Color(0.97f, 0.97f, 0.97f), green = new Color(0f, 0.48f, 0.23f), red = new Color(0.81f, 0.07f, 0.15f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int panel = x / 256; float u = (x % 256) / 256f, v = y / (float)H;
                    Color c;
                    if (panel % 2 == 0)
                    {
                        // flag: stripes black / white / green (top to bottom), red chevron at the hoist, white 7-point star
                        float fx = u * 2f, fy = 1f - v;   // flag 2:1 in the panel
                        c = fy < 1f / 3f ? black : fy < 2f / 3f ? white : green;
                        if (fx < 1f - Mathf.Abs(fy - 0.5f) * 2f) c = red;
                        if (InStar(fx - 0.33f, (fy - 0.5f) * 1f, 0.11f, 0.05f, 7)) c = white;
                    }
                    else
                    {
                        c = Color.Lerp(new Color(0.02f, 0.05f, 0.12f), new Color(0.05f, 0.22f, 0.35f), v);
                        if (v > 0.3f && v < 0.7f && u > 0.1f && u < 0.9f) c = new Color(0.01f, 0.02f, 0.04f);
                        if (v > 0.36f && v < 0.64f && ((u > 0.14f && u < 0.36f) || (u > 0.64f && u < 0.86f))) c = (u < 0.5f) ? red : white;
                        if (v > 0.36f && v < 0.64f && u > 0.44f && u < 0.56f) c = new Color(1f, 0.75f, 0.25f);
                    }
                    if (y < 2 || y > H - 3) c = black;
                    c.a = 1; px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        // ---------------------------------------------------------------- materials
        class SM
        {
            public Material shell, shellUnder, halo, facadeGlow, concrete, seatTeal, seatWhite, seatGold, white, graphite, glow, glass, grassA, grassB, line, net, boards, screen, roofTop, roofUnder, paver, palmBark, frond, darkGlass;
        }

        static Material EmissiveTex(string name, Texture2D tex, float strength)
        {
            var m = CityDresser.Mat(name, Color.white, 0.85f, 0f, tex);
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", Color.white * strength);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Faint self-illumination standing in for bounced light under the roof (no baked GI here).</summary>
        static Material Bounce(Material m, Texture2D tex, float k = 0.14f)
        {
            if (tex) m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * k);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        static SM Materials(CityDresser.Mats cm)
        {
            var s = new SM();
            var seat = CityDresser.SaveTex(SeatTexture(), "StadiumSeats");
            var grass = CityDresser.SaveTex(GrassTexture(), "PitchGrass");
            var net = CityDresser.SaveTex(NetTexture(), "GoalNet");
            var boards = CityDresser.SaveTex(BoardTexture(), "LEDBoards");
            var screen = CityDresser.SaveTex(ScreenTexture(), "StadiumScreen");
            s.concrete = CityDresser.Mat("StadiumConcrete", new Color(0.72f, 0.71f, 0.69f), 0.25f, 0f);
            s.seatTeal = Bounce(CityDresser.Mat("SeatRed", new Color(0.72f, 0.06f, 0.09f), 0.55f, 0f, seat), seat);
            s.seatWhite = Bounce(CityDresser.Mat("SeatWhite", new Color(0.93f, 0.94f, 0.95f), 0.55f, 0f, seat), seat);
            s.seatGold = Bounce(CityDresser.Mat("SeatGreen", new Color(0.0f, 0.45f, 0.22f), 0.55f, 0f, seat), seat);
            s.white = cm.white;
            s.graphite = cm.graphite;
            s.glow = cm.glow;
            s.glass = cm.glass;
            var cush = CityDresser.SaveTex(CushionTexture(), "StadiumCushions");
            var haloTex = CityDresser.SaveTex(HaloTexture(), "HaloScreen");
            s.shell = CityDresser.Mat("StadiumShell", new Color(0.93f, 0.93f, 0.95f), 0.88f, 0.05f, cush);
            s.shell.SetTexture("_EmissionMap", cush);
            s.shell.SetColor("_EmissionColor", new Color(0.85f, 0.05f, 0.08f) * 0.7f);
            s.shell.EnableKeyword("_EMISSION");
            s.shell.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            s.shellUnder = Bounce(CityDresser.Mat("StadiumShellUnder", new Color(0.9f, 0.91f, 0.93f), 0.4f, 0f, cush), cush, 0.1f);
            s.halo = EmissiveTex("HaloScreen", haloTex, 1.8f);
            s.darkGlass = CityDresser.Mat("StadiumDarkGlass", new Color(0.08f, 0.12f, 0.15f), 0.93f, 0.4f);
            // the skin behind the fins glows Amra teal, so the white lattice reads as a silhouette at night
            s.facadeGlow = CityDresser.Mat("StadiumFacadeGlow", new Color(0.06f, 0.22f, 0.26f), 0.9f, 0.3f);
            s.facadeGlow.SetColor("_EmissionColor", new Color(0.0f, 0.11f, 0.13f));
            s.facadeGlow.EnableKeyword("_EMISSION");
            s.facadeGlow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            s.grassA = CityDresser.Mat("PitchGrassLight", new Color(0.32f, 0.62f, 0.22f), 0.18f, 0f, grass, null, new Vector2(0.25f, 0.25f));
            s.grassB = CityDresser.Mat("PitchGrassDark", new Color(0.24f, 0.5f, 0.17f), 0.18f, 0f, grass, null, new Vector2(0.25f, 0.25f));
            s.line = CityDresser.Mat("PitchLine", new Color(0.96f, 0.97f, 0.97f), 0.2f, 0f);
            s.net = CityDresser.Mat("GoalNet", Color.white, 0.2f, 0f, net);
            CityDresser.MakeCutout(s.net, 0.4f);
            s.boards = EmissiveTex("LEDBoards", boards, 2.2f);
            s.screen = EmissiveTex("StadiumScreen", screen, 1.6f);
            s.roofTop = CityDresser.Mat("RoofMembrane", new Color(0.95f, 0.96f, 0.97f), 0.6f, 0.1f);
            s.roofUnder = Bounce(CityDresser.Mat("RoofUnderside", new Color(0.88f, 0.9f, 0.92f), 0.35f, 0f), null, 0.12f);
            s.paver = cm.paver;
            s.palmBark = cm.palmBark;
            s.frond = cm.frond;
            return s;
        }

        // ---------------------------------------------------------------- bowl
        // tier profile (offset d outward from the inner edge, height y)
        const int LowRows = 24; const float LowDepth = 0.84f, LowRise = 0.42f, LowStartY = 1.5f;
        const float VipD0 = 20.2f, VipD1 = 23.2f, VipTop = 15.6f;
        const int UpRows = 26; const float UpD0 = 23.2f, UpDepth = 0.84f, UpRise = 0.56f, UpStartY = 16.8f;
        const float BowlBack = UpD0 + UpRows * UpDepth;     // ~45.0
        const float FacadeD = 48f, FacadeTop = 36.5f;
        const float RoofInD = 13f, RoofInY = 40f, RoofOutD = 50f, RoofOutY = 37f;

        /// <summary>World-space seat spots for the crowd: hip point above each seat pan, facing direction (toward pitch), tier (0 low / 1 up), row.</summary>
        public struct Seat { public Vector3 hip; public Vector3 face; public int tier, row; }
        public static System.Collections.Generic.List<Seat> SeatSpots()
        {
            var list = new System.Collections.Generic.List<Seat>();
            for (int k = 0; k < N; k++)
            {
                if (k % 12 == 0) continue;   // aisle
                void Tier(int rows, float d0, float depth, float rise, float y0, int tier)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        float d = d0 + r * depth + 0.36f, y = y0 + r * rise + 0.42f;
                        float arc = (P(k + 1, d, 0) - P(k, d, 0)).magnitude;
                        int n = Mathf.Max(1, Mathf.FloorToInt(arc / 0.52f));
                        for (int i = 0; i < n; i++)
                        {
                            float kk = k + (i + 0.5f) / n;
                            list.Add(new Seat { hip = Center + P(kk, d, y), face = -Out(kk, d), tier = tier, row = r });
                        }
                    }
                }
                Tier(LowRows, 0f, LowDepth, LowRise, LowStartY, 0);
                Tier(UpRows, UpD0, UpDepth, UpRise, UpStartY, 1);
            }
            return list;
        }

        static Material SeatMat(SM s, int k, int row, bool upper)
        {
            // sweeping white & gold ribbons through teal seating (the "Amra wave")
            int w = (k * 2 + row * (upper ? 3 : 2)) % 61;
            if (w < 2) return s.seatWhite;
            if (w == 2) return s.seatGold;
            return s.seatTeal;
        }

        static Mesh BowlMesh(SM s, out Material[] mats)
        {
            // submeshes: 0 concrete, 1 teal, 2 white, 3 gold, 4 dark glass, 5 glow, 6 white trim
            var mb = new MB(8);
            mats = new[] { s.concrete, s.seatTeal, s.seatWhite, s.seatGold, s.darkGlass, s.glow, s.white, s.facadeGlow };
            for (int k = 0; k < N; k++)
            {
                float k0 = k, k1 = k + 1;
                Vector3 o0 = Out(k0, 0), o1 = Out(k1, 0);
                Vector3 on = (o0 + o1).normalized;
                float arc = (P(k1, 10, 0) - P(k0, 10, 0)).magnitude;
                bool aisle = k % 12 == 0;

                // front wall facing the pitch (pitch level -> first row)
                QuadP(mb, 6, P(k0, 0, Ground), P(k1, 0, Ground), P(k1, 0, LowStartY), P(k0, 0, LowStartY), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // glowing rail on top of the front wall
                QuadP(mb, 5, P(k0, -0.02f, LowStartY - 0.12f), P(k1, -0.02f, LowStartY - 0.12f), P(k1, -0.02f, LowStartY - 0.02f), P(k0, -0.02f, LowStartY - 0.02f), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

                void Tier(int rows, float d0, float depth, float rise, float y0, bool upper)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        float d = d0 + r * depth, y = y0 + r * rise;
                        // riser (up from previous tread)
                        float yPrev = r == 0 ? y : y - rise;
                        if (r > 0)
                            QuadP(mb, 0, P(k0, d, yPrev), P(k1, d, yPrev), P(k1, d, y), P(k0, d, y), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        // tread
                        QuadP(mb, 0, P(k0, d, y), P(k1, d, y), P(k1, d + depth, y), P(k0, d + depth, y), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        if (aisle) continue;
                        int sub = SeatMat(s, k, r, upper) == s.seatWhite ? 2 : SeatMat(s, k, r, upper) == s.seatGold ? 3 : 1;
                        float u1 = arc / 0.52f * 0.25f;   // texture holds 4 seats -> one seat every 52 cm
                        // seat pan
                        float sp0 = d + 0.18f, sp1 = d + 0.55f, sy = y + 0.42f;
                        QuadP(mb, sub, P(k0, sp0, sy), P(k1, sp0, sy), P(k1, sp1, sy), P(k0, sp1, sy), Vector3.up,
                              new Vector2(0, 0), new Vector2(u1, 0), new Vector2(u1, 0.4f), new Vector2(0, 0.4f));
                        // seat front skirt
                        QuadP(mb, sub, P(k0, sp0, y + 0.2f), P(k1, sp0, y + 0.2f), P(k1, sp0, sy), P(k0, sp0, sy), -on,
                              new Vector2(0, 0), new Vector2(u1, 0), new Vector2(u1, 0.3f), new Vector2(0, 0.3f));
                        // backrest
                        QuadP(mb, sub, P(k0, sp1, sy), P(k1, sp1, sy), P(k1, sp1 + 0.08f, sy + 0.45f), P(k0, sp1 + 0.08f, sy + 0.45f), -on,
                              new Vector2(0, 0.5f), new Vector2(u1, 0.5f), new Vector2(u1, 1f), new Vector2(0, 1f));
                    }
                }

                Tier(LowRows, 0f, LowDepth, LowRise, LowStartY, false);
                float lowTop = LowStartY + (LowRows - 1) * LowRise;
                // VIP / hospitality level: floor, glass front, glowing band, white fascia above
                QuadP(mb, 0, P(k0, VipD0, lowTop), P(k1, VipD0, lowTop), P(k1, VipD1, lowTop), P(k0, VipD1, lowTop), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                QuadP(mb, 4, P(k0, VipD1, lowTop), P(k1, VipD1, lowTop), P(k1, VipD1, VipTop), P(k0, VipD1, VipTop), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                QuadP(mb, 5, P(k0, VipD1 - 0.03f, VipTop - 0.15f), P(k1, VipD1 - 0.03f, VipTop - 0.15f), P(k1, VipD1 - 0.03f, VipTop), P(k0, VipD1 - 0.03f, VipTop), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                QuadP(mb, 6, P(k0, VipD1, VipTop), P(k1, VipD1, VipTop), P(k1, VipD1, UpStartY), P(k0, VipD1, UpStartY), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                Tier(UpRows, UpD0, UpDepth, UpRise, UpStartY, true);
                float upTop = UpStartY + (UpRows - 1) * UpRise;
                // back wall of the upper tier (inside) and outer bowl wall (outside, behind the fins)
                QuadP(mb, 6, P(k0, BowlBack, upTop), P(k1, BowlBack, upTop), P(k1, BowlBack, upTop + 1.1f), P(k0, BowlBack, upTop + 1.1f), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                QuadP(mb, 7, P(k0, BowlBack, Ground), P(k1, BowlBack, Ground), P(k1, BowlBack, upTop + 1.1f), P(k0, BowlBack, upTop + 1.1f), on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // concourse LED bands on the outer wall (read through the fins at night)
                foreach (float by in new[] { 7.5f, 16.2f, 26.5f })
                    QuadP(mb, 5, P(k0, BowlBack + 0.05f, by), P(k1, BowlBack + 0.05f, by), P(k1, BowlBack + 0.05f, by + 0.35f), P(k0, BowlBack + 0.05f, by + 0.35f), on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // closing slab under the outer bowl edge top
                QuadP(mb, 0, P(k0, BowlBack - UpDepth, upTop + 1.1f), P(k1, BowlBack - UpDepth, upTop + 1.1f), P(k1, BowlBack, upTop + 1.1f), P(k0, BowlBack, upTop + 1.1f), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            return mb.Build("Stadium_Bowl");
        }

        static Mesh FacadeMesh(SM s, out Material[] mats)
        {
            // submeshes: 0 white fins, 1 graphite ring beams
            var mb = new MB(2);
            mats = new[] { s.white, s.graphite };
            const int fins = 96;
            for (int i = 0; i < fins; i++)
            {
                float k = i * (N / (float)fins);
                float twist = 3.2f;        // fins sweep sideways as they rise -> diagonal lattice
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    Vector3 a = P(k, FacadeD, Ground);
                    Vector3 b = P(k + dir * twist, FacadeD + 1.4f, FacadeTop);
                    Vector3 mid = (a + b) * 0.5f, ax = b - a;
                    Vector3 outN = Out(k + dir * twist * 0.5f, FacadeD);
                    var rot = Quaternion.LookRotation(outN, ax.normalized);
                    mb.Box(0, mid, new Vector3(0.55f, ax.magnitude, 1.1f), rot, 0.25f);
                }
            }
            // ring beams at the base and top
            for (int k = 0; k < N; k++)
            {
                foreach (var (d, y, h, w) in new[] { (FacadeD, Ground + 0.6f, 1.2f, 1.4f), (FacadeD + 1.4f, FacadeTop - 0.5f, 1.2f, 1.6f) })
                {
                    Vector3 a = P(k, d, y), b = P(k + 1, d, y);
                    var rot = Quaternion.LookRotation((b - a).normalized, Vector3.up);
                    mb.Box(1, (a + b) * 0.5f, new Vector3(w, h, (b - a).magnitude + 0.05f), rot, 0.25f);
                }
            }
            return mb.Build("Stadium_Facade");
        }

        static Mesh RoofMesh(SM s, out Material[] mats)
        {
            // submeshes: 0 membrane top, 1 underside, 2 glow (floodlight ring), 3 graphite trusses, 4 white fascia
            var mb = new MB(5);
            mats = new[] { s.roofTop, s.roofUnder, s.glow, s.graphite, s.white };
            const int rings = 8;
            for (int k = 0; k < N; k++)
            {
                for (int r = 0; r < rings; r++)
                {
                    float t0 = r / (float)rings, t1 = (r + 1) / (float)rings;
                    float d0 = Mathf.Lerp(RoofOutD, RoofInD, t0), d1 = Mathf.Lerp(RoofOutD, RoofInD, t1);
                    // gentle upward curve toward the pitch
                    float y0 = Mathf.Lerp(RoofOutY, RoofInY, t0) + Mathf.Sin(t0 * Mathf.PI) * 1.2f;
                    float y1 = Mathf.Lerp(RoofOutY, RoofInY, t1) + Mathf.Sin(t1 * Mathf.PI) * 1.2f;
                    Vector2 uv0 = new Vector2(k / 8f, t0), uv1 = new Vector2((k + 1) / 8f, t1);
                    QuadP(mb, 0, P(k, d0, y0), P(k + 1, d0, y0), P(k + 1, d1, y1), P(k, d1, y1), Vector3.up,
                          uv0, new Vector2(uv1.x, uv0.y), uv1, new Vector2(uv0.x, uv1.y));
                    QuadP(mb, 1, P(k, d0, y0 - 1.0f), P(k + 1, d0, y0 - 1.0f), P(k + 1, d1, y1 - 1.0f), P(k, d1, y1 - 1.0f), Vector3.down,
                          uv0, new Vector2(uv1.x, uv0.y), uv1, new Vector2(uv0.x, uv1.y));
                }
                Vector3 on = Out(k + 0.5f, RoofInD);
                // inner fascia + floodlight strip facing the pitch
                QuadP(mb, 4, P(k, RoofInD, RoofInY - 1.0f), P(k + 1, RoofInD, RoofInY - 1.0f), P(k + 1, RoofInD, RoofInY), P(k, RoofInD, RoofInY), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                QuadP(mb, 2, P(k, RoofInD + 0.3f, RoofInY - 1.02f), P(k + 1, RoofInD + 0.3f, RoofInY - 1.02f), P(k + 1, RoofInD + 2.2f, RoofInY - 1.02f), P(k, RoofInD + 2.2f, RoofInY - 1.02f), Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // outer fascia
                Vector3 oo = Out(k + 0.5f, RoofOutD);
                QuadP(mb, 4, P(k, RoofOutD, RoofOutY - 1.0f), P(k + 1, RoofOutD, RoofOutY - 1.0f), P(k + 1, RoofOutD, RoofOutY), P(k, RoofOutD, RoofOutY), oo, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // radial trusses under the membrane
                if (k % 8 == 0)
                {
                    Vector3 a = P(k, RoofOutD - 2f, RoofOutY - 1.6f), b = P(k, RoofInD + 1f, RoofInY - 1.6f);
                    var rot = Quaternion.LookRotation((b - a).normalized, Vector3.up);
                    mb.Box(3, (a + b) * 0.5f, new Vector3(0.5f, 1.1f, (b - a).magnitude), rot, 0.25f);
                }
            }
            return mb.Build("Stadium_Roof");
        }

        // shell profile: (offset d outward from the bowl's inner edge, height y) from the ground to the inner lip
        static readonly Vector2[] Profile =
        {
            new Vector2(47.5f, 0.2f), new Vector2(50.5f, 9f), new Vector2(52.5f, 21f), new Vector2(51f, 32f),
            new Vector2(45f, 40f), new Vector2(32f, 44f), new Vector2(20f, 44.2f), new Vector2(13f, 43f),
        };
        public const float LipD = 13f, LipY = 43f;

        static Vector2 CR(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        static List<Vector2> SampleProfile(int perSeg)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < Profile.Length - 1; i++)
            {
                Vector2 p0 = Profile[Mathf.Max(i - 1, 0)], p1 = Profile[i], p2 = Profile[i + 1], p3 = Profile[Mathf.Min(i + 2, Profile.Length - 1)];
                for (int j = 0; j < perSeg; j++) o.Add(CR(p0, p1, p2, p3, j / (float)perSeg));
            }
            o.Add(Profile[Profile.Length - 1]);
            return o;
        }

        static Mesh ShellMesh(SM s, out Material[] mats)
        {
            // submeshes: 0 cushion skin (outside), 1 underside, 2 floodlight ring under the lip, 3 white lip band
            var mb = new MB(4);
            mats = new[] { s.shell, s.shellUnder, s.glow, s.white };
            var prof = SampleProfile(6);
            // cumulative profile length for v
            var vlen = new float[prof.Count];
            for (int i = 1; i < prof.Count; i++) vlen[i] = vlen[i - 1] + (prof[i] - prof[i - 1]).magnitude;
            const float Cell = 4.5f;   // cushion size in metres
            // arc length around (at the widest ring) for u
            var ulen = new float[N + 1];
            for (int k = 1; k <= N; k++) ulen[k] = ulen[k - 1] + (P(k, 52f, 0) - P(k - 1, 52f, 0)).magnitude;
            float uScale = Mathf.Round(ulen[N] / Cell) / ulen[N];   // whole number of cushions around: seamless
            for (int k = 0; k < N; k++)
                for (int i = 0; i < prof.Count - 1; i++)
                {
                    Vector2 a = prof[i], b = prof[i + 1];
                    Vector2 tg = (b - a).normalized; Vector2 n2 = new Vector2(tg.y, -tg.x);   // outward in (d, y)
                    Vector3 n0 = (Out(k, a.x) * n2.x + Vector3.up * n2.y).normalized, n1 = (Out(k + 1, a.x) * n2.x + Vector3.up * n2.y).normalized;
                    Vector3 nn = (n0 + n1).normalized;
                    Vector2 uvA = new Vector2(ulen[k] * uScale, vlen[i] / Cell), uvB = new Vector2(ulen[k + 1] * uScale, vlen[i] / Cell);
                    Vector2 uvC = new Vector2(ulen[k + 1] * uScale, vlen[i + 1] / Cell), uvD = new Vector2(ulen[k] * uScale, vlen[i + 1] / Cell);
                    QuadP(mb, 0, P(k, a.x, a.y), P(k + 1, a.x, a.y), P(k + 1, b.x, b.y), P(k, b.x, b.y), nn, uvA, uvB, uvC, uvD);
                    // underside, 0.9 m inside
                    Vector3 off = -nn * 0.9f;
                    QuadP(mb, 1, P(k, a.x, a.y) + off, P(k + 1, a.x, a.y) + off, P(k + 1, b.x, b.y) + off, P(k, b.x, b.y) + off, -nn, uvA, uvB, uvC, uvD);
                }
            for (int k = 0; k < N; k++)
            {
                Vector3 on = Out(k + 0.5f, LipD);
                // white lip band facing the pitch, closing the gap between skin and underside
                QuadP(mb, 3, P(k, LipD, LipY - 1.1f), P(k + 1, LipD, LipY - 1.1f), P(k + 1, LipD, LipY + 0.05f), P(k, LipD, LipY + 0.05f), -on, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // continuous LED floodlight ring under the lip
                QuadP(mb, 2, P(k, LipD + 0.4f, LipY - 1.15f), P(k + 1, LipD + 0.4f, LipY - 1.15f), P(k + 1, LipD + 2.6f, LipY - 1.0f), P(k, LipD + 2.6f, LipY - 1.0f), Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            return mb.Build("Stadium_Shell");
        }

        static Vector3 HaloP(float k, float scale, float y)
        {
            float th = k / N * Mathf.PI * 2f, e = 2f / 3.2f;
            return new Vector3(36f * scale * SPow(Mathf.Cos(th), e), y, 23f * scale * SPow(Mathf.Sin(th), e));
        }

        static Mesh HaloMesh(SM s, out Material[] mats)
        {
            // 360 deg double-sided LED halo hanging above the pitch (submeshes: 0 screen, 1 graphite frame/cables)
            var mb = new MB(2);
            mats = new[] { s.halo, s.graphite };
            const float y0 = 27f, y1 = 34f;
            float perim = 0; for (int k = 0; k < N; k++) perim += (HaloP(k + 1, 1, 0) - HaloP(k, 1, 0)).magnitude;
            float uRep = 4f;   // texture repeats 4 times around (8 panels)
            float acc = 0;
            for (int k = 0; k < N; k++)
            {
                float seg = (HaloP(k + 1, 1, 0) - HaloP(k, 1, 0)).magnitude;
                float u0 = acc / perim * uRep, u1 = (acc + seg) / perim * uRep; acc += seg;
                Vector3 mid = HaloP(k + 0.5f, 1, 0); Vector3 outN = new Vector3(mid.x / 36f, 0, mid.z / 23f).normalized;
                // outer face
                QuadP(mb, 0, HaloP(k, 1.0f, y0), HaloP(k + 1, 1.0f, y0), HaloP(k + 1, 1.0f, y1), HaloP(k, 1.0f, y1), outN,
                      new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, 1), new Vector2(u0, 1));
                // inner face (slightly smaller ring), faces the opposite stand
                QuadP(mb, 0, HaloP(k, 0.97f, y0), HaloP(k + 1, 0.97f, y0), HaloP(k + 1, 0.97f, y1), HaloP(k, 0.97f, y1), -outN,
                      new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, 1), new Vector2(u0, 1));
                // bottom + top closing faces
                QuadP(mb, 1, HaloP(k, 0.97f, y0), HaloP(k + 1, 0.97f, y0), HaloP(k + 1, 1.0f, y0), HaloP(k, 1.0f, y0), Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                QuadP(mb, 1, HaloP(k, 0.97f, y1), HaloP(k + 1, 0.97f, y1), HaloP(k + 1, 1.0f, y1), HaloP(k, 1.0f, y1), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // cables up to the shell lip
                if (k % 16 == 0)
                {
                    Vector3 a = HaloP(k, 0.985f, y1), b = P(k, LipD + 1f, LipY - 0.6f);
                    mb.Box(1, (a + b) * 0.5f, new Vector3(0.12f, 0.12f, (b - a).magnitude), Quaternion.LookRotation((b - a).normalized, Vector3.up), 0.25f);
                }
            }
            return mb.Build("Stadium_Halo");
        }

        // ---------------------------------------------------------------- pitch
        static void Ribbon(MB mb, int s, Vector3 a, Vector3 b, float w, float y)
        {
            Vector3 d = (b - a); d.y = 0; d.Normalize();
            Vector3 side = new Vector3(-d.z, 0, d.x) * (w * 0.5f);
            a.y = b.y = y;
            QuadP(mb, s, a - side, b - side, b + side, a + side, Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        static void Arc(MB mb, int s, Vector3 c, float r, float a0, float a1, float w, float y, int seg = 48)
        {
            for (int i = 0; i < seg; i++)
            {
                float t0 = Mathf.Lerp(a0, a1, i / (float)seg) * Mathf.Deg2Rad, t1 = Mathf.Lerp(a0, a1, (i + 1) / (float)seg) * Mathf.Deg2Rad;
                Ribbon(mb, s, c + new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)) * r, c + new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1)) * r, w, y);
            }
        }

        static Mesh PitchMesh(SM s, out Material[] mats)
        {
            // submeshes: 0 light grass, 1 dark grass, 2 lines
            var mb = new MB(3);
            mats = new[] { s.grassA, s.grassB, s.line };
            float gy = Ground + 0.06f, ly = Ground + 0.075f;
            float hx = A0 + 1f, hz = B0 + 1f;
            float stripe = 105f / 18f;
            int first = Mathf.FloorToInt((-hx + 52.5f) / stripe) - 1, last = Mathf.CeilToInt((hx + 52.5f) / stripe) + 1;
            for (int i = first; i <= last; i++)
            {
                float x0 = Mathf.Max(-hx, -52.5f + i * stripe), x1 = Mathf.Min(hx, -52.5f + (i + 1) * stripe);
                if (x1 <= x0) continue;
                int sub = ((i % 2) + 2) % 2;
                QuadP(mb, sub, new Vector3(x0, gy, -hz), new Vector3(x1, gy, -hz), new Vector3(x1, gy, hz), new Vector3(x0, gy, hz), Vector3.up,
                      new Vector2(x0, -hz), new Vector2(x1, -hz), new Vector2(x1, hz), new Vector2(x0, hz));
            }
            const float W = 0.12f, L = 52.5f, H = 34f;
            Ribbon(mb, 2, new Vector3(-L, 0, -H), new Vector3(L, 0, -H), W, ly);
            Ribbon(mb, 2, new Vector3(-L, 0, H), new Vector3(L, 0, H), W, ly);
            Ribbon(mb, 2, new Vector3(-L, 0, -H - W / 2), new Vector3(-L, 0, H + W / 2), W, ly);
            Ribbon(mb, 2, new Vector3(L, 0, -H - W / 2), new Vector3(L, 0, H + W / 2), W, ly);
            Ribbon(mb, 2, new Vector3(0, 0, -H), new Vector3(0, 0, H), W, ly);
            Arc(mb, 2, Vector3.zero, 9.15f, 0, 360, W, ly, 72);
            Arc(mb, 2, Vector3.zero, 0.15f, 0, 360, 0.3f, ly, 12);
            foreach (int sx in new[] { -1, 1 })
            {
                float g = sx * L;
                // penalty area
                Ribbon(mb, 2, new Vector3(g, 0, -20.16f), new Vector3(g - sx * 16.5f, 0, -20.16f), W, ly);
                Ribbon(mb, 2, new Vector3(g, 0, 20.16f), new Vector3(g - sx * 16.5f, 0, 20.16f), W, ly);
                Ribbon(mb, 2, new Vector3(g - sx * 16.5f, 0, -20.16f - W / 2), new Vector3(g - sx * 16.5f, 0, 20.16f + W / 2), W, ly);
                // goal area
                Ribbon(mb, 2, new Vector3(g, 0, -9.16f), new Vector3(g - sx * 5.5f, 0, -9.16f), W, ly);
                Ribbon(mb, 2, new Vector3(g, 0, 9.16f), new Vector3(g - sx * 5.5f, 0, 9.16f), W, ly);
                Ribbon(mb, 2, new Vector3(g - sx * 5.5f, 0, -9.16f - W / 2), new Vector3(g - sx * 5.5f, 0, 9.16f + W / 2), W, ly);
                // penalty spot + arc ("D")
                Vector3 spot = new Vector3(g - sx * 11f, 0, 0);
                Arc(mb, 2, spot, 0.15f, 0, 360, 0.3f, ly, 12);
                float half = Mathf.Acos(5.5f / 9.15f) * Mathf.Rad2Deg;
                float centre = sx > 0 ? 180f : 0f;
                Arc(mb, 2, spot, 9.15f, centre - half, centre + half, W, ly, 32);
                // corner arcs
                foreach (int sz in new[] { -1, 1 })
                {
                    float a0 = sx > 0 ? (sz > 0 ? 180f : 90f) : (sz > 0 ? 270f : 0f);
                    Arc(mb, 2, new Vector3(g, 0, sz * H), 1f, a0, a0 + 90f, W, ly, 12);
                }
            }
            return mb.Build("Stadium_Pitch");
        }

        static Mesh GoalsMesh(SM s, out Material[] mats)
        {
            var mb = new MB(2);
            mats = new[] { s.white, s.net };
            float y0 = Ground + 0.06f;
            foreach (int sx in new[] { -1, 1 })
            {
                float g = sx * 52.5f, back = g + sx * 2.0f;
                var posts = new[] { new Vector3(g, y0, -3.66f), new Vector3(g, y0 + 2.44f, -3.66f), new Vector3(g, y0 + 2.44f, 3.66f), new Vector3(g, y0, 3.66f) };
                var r = new[] { 0.06f, 0.06f, 0.06f, 0.06f };
                mb.Tube(0, posts, r, 10, 1f, true);
                // net: back, top, two sides (cutout grid, UV = metres / 0.96)
                Vector3 n = new Vector3(sx, 0, 0);
                QuadP(mb, 1, new Vector3(back, y0, -3.66f), new Vector3(back, y0, 3.66f), new Vector3(back, y0 + 1.6f, 3.66f), new Vector3(back, y0 + 1.6f, -3.66f), n,
                      new Vector2(0, 0), new Vector2(7.6f, 0), new Vector2(7.6f, 1.7f), new Vector2(0, 1.7f));
                QuadP(mb, 1, new Vector3(back, y0 + 1.6f, -3.66f), new Vector3(back, y0 + 1.6f, 3.66f), new Vector3(g, y0 + 2.44f, 3.66f), new Vector3(g, y0 + 2.44f, -3.66f), (n + Vector3.up).normalized,
                      new Vector2(0, 0), new Vector2(7.6f, 0), new Vector2(7.6f, 2.3f), new Vector2(0, 2.3f));
                foreach (int sz in new[] { -1, 1 })
                {
                    float z = sz * 3.66f;
                    var a = mb.V(new Vector3(g, y0, z), new Vector3(0, 0, sz), new Vector2(0, 0));
                    var b = mb.V(new Vector3(back, y0, z), new Vector3(0, 0, sz), new Vector2(2.1f, 0));
                    var c = mb.V(new Vector3(back, y0 + 1.6f, z), new Vector3(0, 0, sz), new Vector2(2.1f, 1.7f));
                    var d = mb.V(new Vector3(g, y0 + 2.44f, z), new Vector3(0, 0, sz), new Vector2(0, 2.5f));
                    mb.Quad(1, a, b, c, d);
                }
            }
            return mb.Build("Stadium_Goals");
        }

        static Mesh BoardsMesh(SM s, out Material[] mats)
        {
            // LED boards around the pitch + two big screens under the roof at the ends
            var mb = new MB(3);
            mats = new[] { s.boards, s.graphite, s.screen };
            float y = Ground + 0.06f, h = 0.95f;
            void Board(Vector3 a, Vector3 b, Vector3 face)
            {
                float len = (b - a).magnitude;
                QuadP(mb, 0, a + Vector3.up * y, b + Vector3.up * y, b + Vector3.up * (y + h), a + Vector3.up * (y + h), face,
                      new Vector2(0, 0), new Vector2(len / 16f, 0), new Vector2(len / 16f, 1), new Vector2(0, 1));
                Vector3 mid = (a + b) * 0.5f + Vector3.up * (y + h * 0.5f) - face * 0.12f;
                mb.Box(1, mid, new Vector3(len, h, 0.22f), Quaternion.LookRotation(face, Vector3.up), 0.25f);
            }
            float bx = 58f, bz = 39f;
            Board(new Vector3(-bx + 4, 0, bz), new Vector3(bx - 4, 0, bz), Vector3.back);
            Board(new Vector3(bx - 4, 0, -bz), new Vector3(-bx + 4, 0, -bz), Vector3.forward);
            Board(new Vector3(bx, 0, bz - 6), new Vector3(bx, 0, -bz + 6), Vector3.left);
            Board(new Vector3(-bx, 0, -bz + 6), new Vector3(-bx, 0, bz - 6), Vector3.right);
            return mb.Build("Stadium_Boards");
        }

        // ---------------------------------------------------------------- build
        public static string Build()
        {
            var cm = CityDresser.BuildMaterials();
            var s = Materials(cm);
            CityDresser.EnsureDir(MeshDir);
            var g = CityDresser.Group("Stadium");
            g.position = Center;

            GameObject Part(string name, Mesh mesh, Material[] mats, bool collide, bool shadows = true)
            {
                mesh = CityDresser.Save(mesh, MeshDir + "/" + mesh.name + ".asset");
                var go = CityDresser.Place(g, name, mesh, mats, Center, Quaternion.identity, Vector3.one, shadows);
                if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return go;
            }

            var bowl = Part("Bowl", BowlMesh(s, out var bm), bm, true);
            var shellGo = Part("Shell", ShellMesh(s, out var shm), shm, true);
            var haloGo = Part("Halo", HaloMesh(s, out var hm), hm, false);
            var show = g.gameObject.AddComponent<StadiumShow>();
            show.shell = shellGo.GetComponent<MeshRenderer>(); show.shellSubmesh = 0;
            show.halo = haloGo.GetComponent<MeshRenderer>();
            Part("Pitch", PitchMesh(s, out var pm), pm, false, false);
            Part("Goals", GoalsMesh(s, out var gm), gm, false);
            Part("Boards", BoardsMesh(s, out var bom), bom, false);

            // plaza: huge limestone forecourt from the end of the boulevard to beyond the stadium
            float px = 150f, pz0 = -207f, pz1 = -460f;
            var plazaMB = new MB(1);
            Vector3 pc = new Vector3(0, 0.06f, (pz0 + pz1) * 0.5f);
            Vector3 psize = new Vector3(px * 2, 0.16f, pz0 - pz1);
            plazaMB.Box(0, Vector3.zero, psize, Quaternion.identity, 1f / 1.2f);
            for (int i = 0; i < plazaMB.v.Count; i++) if (plazaMB.n[i].y > 0.5f) plazaMB.uv[i] = new Vector2(plazaMB.v[i].x / 1.2f, (plazaMB.v[i].z + pc.z) / 1.2f);
            var plazaMesh = CityDresser.Save(plazaMB.Build("Stadium_Plaza"), MeshDir + "/Stadium_Plaza.asset");
            var plaza = CityDresser.Place(g, "Plaza", plazaMesh, new[] { s.paver }, pc, Quaternion.identity, Vector3.one, false);
            plaza.AddComponent<BoxCollider>().size = psize;
            // pitch collider so the player can walk on the grass
            var pitchCol = new GameObject("PitchCollider"); pitchCol.transform.SetParent(g, false);
            pitchCol.transform.position = Center + new Vector3(0, Ground, 0);
            pitchCol.AddComponent<BoxCollider>().size = new Vector3(A0 * 2, 0.14f, B0 * 2);

            // palm ring + street lights around the stadium
            var palms = new Mesh[4];
            for (int i = 0; i < 4; i++) palms[i] = AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/Palm_" + i + ".asset");
            var lamp = AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/StreetLight_Luxe.asset");
            var rnd = new System.Random(2050);
            int np = 0, nl = 0;
            var lampRoot = GameObject.Find("AMRA_2050/LampLights").transform;
            var oldL = lampRoot.Find("Stadium"); if (oldL) Object.DestroyImmediate(oldL.gameObject);
            var lights = new GameObject("Stadium").transform; lights.SetParent(lampRoot, false);
            for (int k = 0; k < N; k += 6)
            {
                Vector3 p = Center + P(k + 3, FacadeD + 16f, 0.14f);
                if (p.z > Center.z && Mathf.Abs(p.x) < 18f) continue;   // keep the boulevard approach clear
                if (palms[0])
                {
                    var rot = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
                    CityDresser.Place(g, "Palm", palms[0], new[] { s.palmBark, s.frond }, p, Quaternion.identity, Vector3.one);
                    var up = new GameObject("PalmUplight"); up.transform.SetParent(lights, false);
                    up.transform.SetPositionAndRotation(p + new Vector3(0.6f, 0.3f, 0), Quaternion.LookRotation(Vector3.up, Vector3.forward));
                    var ul = up.AddComponent<Light>(); ul.type = LightType.Spot; ul.color = new Color(1f, 0.78f, 0.5f); ul.intensity = 22f; ul.range = 13f; ul.spotAngle = 55f; ul.shadows = LightShadows.None;
                    np++;
                }
                if (lamp && k % 12 == 0)
                {
                    Vector3 lp = Center + P(k, FacadeD + 24f, 0.14f);
                    if (lp.z > Center.z && Mathf.Abs(lp.x) < 18f) continue;
                    var face = -Out(k, FacadeD + 24f);
                    var lgo = CityDresser.Place(g, "StreetLight", lamp, new[] { cm.graphite, cm.glow }, lp, Quaternion.LookRotation(face, Vector3.up), Vector3.one);
                    var l = new GameObject("StadiumLamp"); l.transform.SetParent(lights, false);
                    l.transform.SetPositionAndRotation(lgo.transform.TransformPoint(0, 9.35f, 2.65f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                    var li = l.AddComponent<Light>(); li.type = LightType.Spot; li.color = new Color(1f, 0.86f, 0.68f); li.intensity = 150f; li.range = 32f; li.spotAngle = 135f; li.innerSpotAngle = 80f; li.shadows = LightShadows.None;
                    nl++;
                }
            }
            // floodlights from the roof ring onto the pitch
            int nf = 0;
            for (int k = 0; k < N; k += 12)
            {
                Vector3 fp = Center + P(k, LipD + 1.5f, LipY - 1.5f);
                Vector3 target = Center + P(k, -45f, 0f) * 0.35f;
                var f = new GameObject("Floodlight"); f.transform.SetParent(lights, false);
                f.transform.SetPositionAndRotation(fp, Quaternion.LookRotation((target - fp).normalized, Vector3.up));
                var fl = f.AddComponent<Light>(); fl.type = LightType.Spot; fl.color = new Color(0.92f, 0.96f, 1f);
                fl.intensity = 3200f; fl.range = 140f; fl.spotAngle = 70f; fl.innerSpotAngle = 35f; fl.shadows = LightShadows.None;
                nf++;
            }
            // (the cushion skin is self-lit, so no facade uplights: they only made hotspots)
            // daytime readability: a fill light inside the bowl is not needed; the roof is open in the middle.

            var atmo = Object.FindFirstObjectByType<AmraAtmosphere>();
            if (atmo) atmo.SendMessage("Awake");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(g.gameObject.scene);
            AssetDatabase.SaveAssets();
            var bowlMesh = bowl.GetComponent<MeshFilter>().sharedMesh;
            return "stadium: bowl verts " + bowlMesh.vertexCount + ", palms " + np + ", lamps " + nl + ", floodlights " + nf;
        }
    }
}
