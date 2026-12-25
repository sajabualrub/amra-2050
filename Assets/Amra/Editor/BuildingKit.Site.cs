using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MB = Amra.EditorTools.CityDresser.MB;

namespace Amra.EditorTools
{
    /// <summary>
    /// Stage 5: the construction site at (63,-63). Builds five complete phase states - excavation, raft foundation,
    /// structural frame, envelope, handover - with real site equipment (lattice tower crane, excavator, tippers,
    /// concrete pump, mixer, scaffolding with debris netting, rebar, formwork, props), and wires up ConstructionSite
    /// and the 2026/2050 EraSwitch.
    /// </summary>
    public static partial class BuildingKit
    {
        const int D_DIRT = 0, D_DAMP = 1, D_CONC = 2, D_REBAR = 3, D_PLY = 4, D_BLOCK = 5, D_TUBE = 6, D_NET = 7, D_YELLOW = 8, D_RUBBER = 9,
                  D_GLASS = 10, D_SAFETY = 11, D_ORANGE = 12, D_STEEL = 13, D_PAVER = 14, D_BOARD = 15, D_WHITE = 16, D_FRESH = 17, D_MESH = 18, D_SHADE = 19, DSUBS = 20;
        const string SiteMeshDir = "Assets/Amra/Meshes/Site";

        // site geometry
        const float SG = 0.35f;                                         // ground level on site
        const float FX0 = 34.5f, FX1 = 82.5f, FZ0 = -83.5f, FZ1 = -45.5f; // building footprint (48 x 38 m)
        const float GFH = 4.6f, TFH = 3.4f, SLAB = 0.28f; const int FLOORS = 8;
        const float PitDepth = 3f, PitToe = 1.5f, PitMargin = PitToe + PitDepth;   // 1:1 batter from a toe 1.5 m outside the building
        static float Lvl(int k) => k == 0 ? SG : SG + GFH + (k - 1) * TFH;
        static IEnumerable<Vector2> ColumnGrid()
        {
            for (int i = 0; i <= 6; i++) for (int j = 0; j <= 5; j++) yield return new Vector2(FX0 + 0.3f + i * (47.4f / 6f), FZ0 + 0.3f + j * (37.4f / 5f));
        }
        static readonly float[] CoreX = { 50.5f, 66.5f };
        const float CoreZ = -64.5f, CoreW = 6f, CoreD = 7f, CoreT = 0.3f;

        // ------------------------------------------------------------------ primitives
        static void OBox(MB mb, int s, Vector3 a, Vector3 b, float w, float h, float uv = 1f)
        {
            Vector3 d = b - a; if (d.sqrMagnitude < 1e-6f) return;
            var up = Mathf.Abs(Vector3.Dot(d.normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            mb.Box(s, (a + b) * 0.5f, new Vector3(w, h, d.magnitude), Quaternion.LookRotation(d, up), uv);
        }
        static void Bar(MB mb, int s, Vector3 a, Vector3 b, float r, int sides = 6) => mb.Tube(s, new List<Vector3> { a, b }, new List<float> { r, r }, sides, 1f, false);
        static void LB(MB mb, int s, Matrix4x4 M, Vector3 c, Vector3 size, float uv = 1f) => mb.Box(s, M.MultiplyPoint3x4(c), size, M.rotation, uv);
        static void LBar(MB mb, int s, Matrix4x4 M, Vector3 a, Vector3 b, float r, int sides = 8) => Bar(mb, s, M.MultiplyPoint3x4(a), M.MultiplyPoint3x4(b), r, sides);
        static void LOBox(MB mb, int s, Matrix4x4 M, Vector3 a, Vector3 b, float w, float h) => OBox(mb, s, M.MultiplyPoint3x4(a), M.MultiplyPoint3x4(b), w, h);
        static void Wheel(MB mb, Matrix4x4 M, float x, float z, float r, float w)
        {
            float s = Mathf.Sign(x);
            LBar(mb, D_RUBBER, M, new Vector3(x - w * 0.5f, r, z), new Vector3(x + w * 0.5f, r, z), r, 16);
            LBar(mb, D_STEEL, M, new Vector3(x + s * (w * 0.5f - 0.02f), r, z), new Vector3(x + s * (w * 0.5f + 0.01f), r, z), r * 0.58f, 12);
        }
        static void Quad(MB mb, int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tile) => QuadF(mb, s, a, b, c, d, tile, Vector3.zero);
        /// <summary>Quad whose front face is turned toward `want` (if given).</summary>
        static void QuadF(MB mb, int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tile, Vector3 want)
        {
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            if (want != Vector3.zero && Vector3.Dot(n, want) < 0f) { var tmp = b; b = d; d = tmp; n = -n; }
            Vector3 t = (b - a).normalized, bt = Vector3.Cross(n, t);
            System.Func<Vector3, Vector2> U = p => new Vector2(Vector3.Dot(p, t), Vector3.Dot(p, bt)) / tile;
            mb.Quad(s, mb.V(a, n, U(a)), mb.V(b, n, U(b)), mb.V(c, n, U(c)), mb.V(d, n, U(d)));
        }
        static void Mound(MB mb, int s, Vector3 c, float R, float H, int seed)
        {
            const int rings = 12, segs = 28;
            int start = mb.v.Count;
            for (int i = 0; i <= rings; i++)
                for (int k = 0; k <= segs; k++)
                {
                    float rr = i / (float)rings, a = k / (float)segs * Mathf.PI * 2f;
                    float nse = 0.82f + 0.36f * CityDresser.VNoise(Mathf.Cos(a) * 2f + seed, Mathf.Sin(a) * 2f + rr * 3f, seed);
                    float r = rr * R * nse;
                    float y = H * Mathf.Pow(Mathf.Max(0f, 1f - rr * rr), 0.75f) * (0.85f + 0.3f * CityDresser.VNoise(rr * 4f + seed, a * 2f, seed + 3));
                    if (i == rings) y = 0f;
                    var p = c + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    mb.V(p, Vector3.up, new Vector2(p.x, p.z) / 6f);
                }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < segs; k++)
                {
                    int a = start + i * (segs + 1) + k, b = a + 1, cc = b + segs + 1, d = a + segs + 1;
                    mb.Quad(s, a, b, cc, d);
                }
            // recompute normals for the mound by face accumulation
            var acc = new Vector3[mb.v.Count - start];
            var tris = mb.t[s];
            for (int i = tris.Count - rings * segs * 6; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], cc = tris[i + 2];
                var fn = Vector3.Cross(mb.v[b] - mb.v[a], mb.v[cc] - mb.v[a]);
                acc[a - start] += fn; acc[b - start] += fn; acc[cc - start] += fn;
            }
            for (int i = 0; i < acc.Length; i++) mb.n[start + i] = acc[i].sqrMagnitude > 0 ? acc[i].normalized : Vector3.up;
        }

        // ------------------------------------------------------------------ materials
        static Material[] siteMats;
        static Material[] SiteMaterials()
        {
            const int S = 1024;
            // dirt: compacted desert soil with gravel
            var px = new Color[S * S]; var h = new float[S, S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float f = CityDresser.Fbm(x / 64f, y / 64f, 16, 5, 71);
                    float g = CityDresser.Hash(x / 3, y / 3, 72);
                    float pebble = g > 0.93f ? (CityDresser.Hash(x / 3, y / 3, 73) - 0.5f) * 0.5f : 0f;
                    var c = Color.Lerp(new Color(0.5f, 0.4f, 0.29f), new Color(0.66f, 0.55f, 0.41f), f) * (1f + pebble);
                    px[y * S + x] = new Color(c.r, c.g, c.b, 1f); h[x, y] = f * 0.6f + (g > 0.93f ? 0.4f : 0f);
                }
            var dirtA = Tex(S, S, false, "Site_Dirt"); dirtA.SetPixels(px); dirtA.Apply(true);
            dirtA = CityDresser.SaveTex(dirtA, "Site_Dirt");
            var dirtN = CityDresser.SaveTex(CityDresser.NormalFromHeight(h, 3f, "Site_Dirt_N"), "Site_Dirt_N");

            // concrete: board-marked, stained, form-tie holes. 512 px = 2.4 m
            const int C = 512; px = new Color[C * C]; h = new float[C, C];
            for (int y = 0; y < C; y++)
                for (int x = 0; x < C; x++)
                {
                    float u = x / (float)C * 2.4f, v = y / (float)C * 2.4f;
                    float f = CityDresser.Fbm(x / 40f, y / 40f, 12, 5, 81);
                    float joint = Mathf.Min(Mathf.Repeat(v, 1.2f), 1.2f - Mathf.Repeat(v, 1.2f)) < 0.006f ? 0.85f : 1f;
                    float tu = Mathf.Repeat(u, 0.6f) - 0.3f, tv = Mathf.Repeat(v, 0.6f) - 0.3f;
                    float tie = tu * tu + tv * tv < 0.0003f ? 0.55f : 1f;
                    float c = (0.56f + 0.12f * f) * joint * tie;
                    px[y * C + x] = new Color(c, c * 0.99f, c * 0.965f, 1f); h[x, y] = joint * tie * (0.9f + 0.1f * f);
                }
            var concA = Tex(C, C, false, "Site_Concrete"); concA.SetPixels(px); concA.Apply(true);
            concA = CityDresser.SaveTex(concA, "Site_Concrete");
            var concN = CityDresser.SaveTex(CityDresser.NormalFromHeight(h, 1.2f, "Site_Concrete_N"), "Site_Concrete_N");

            // concrete block wall 40x20 cm, 512 px = 2.4 m
            px = new Color[C * C]; h = new float[C, C];
            for (int y = 0; y < C; y++)
                for (int x = 0; x < C; x++)
                {
                    float u = x / (float)C * 2.4f, v = y / (float)C * 2.4f;
                    int row = Mathf.FloorToInt(v / 0.2f);
                    float uu = u + (row % 2) * 0.2f;
                    int col = Mathf.FloorToInt(uu / 0.4f);
                    float bu = Mathf.Repeat(uu, 0.4f), bv = Mathf.Repeat(v, 0.2f);
                    bool mortar = bu < 0.01f || bv < 0.01f;
                    float k = 0.5f + 0.08f * CityDresser.Hash(col, row, 91) + 0.06f * CityDresser.Fbm(x / 20f, y / 20f, 25, 3, 92);
                    float c = mortar ? 0.62f : k;
                    px[y * C + x] = new Color(c, c * 0.99f, c * 0.97f, 1f); h[x, y] = mortar ? 0f : 1f;
                }
            var blkA = Tex(C, C, false, "Site_Block"); blkA.SetPixels(px); blkA.Apply(true);
            blkA = CityDresser.SaveTex(blkA, "Site_Block");
            var blkN = CityDresser.SaveTex(CityDresser.NormalFromHeight(h, 1.5f, "Site_Block_N"), "Site_Block_N");

            // debris net: knitted HDPE, 128 px = 0.5 m
            const int N = 128; px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool thread = (x % 8) < 3 || (y % 6) < 2;
                    float c = 0.85f + 0.15f * CityDresser.Hash(x, y, 95);
                    px[y * N + x] = new Color(c, c, c, thread ? 1f : 0.15f);
                }
            var netA = Tex(N, N, false, "Site_Net"); netA.SetPixels(px); netA.Apply(true);
            CityDresser.FixCutoutMips(netA, 0.5f);
            netA = CityDresser.SaveTex(netA, "Site_Net");

            // rebar mesh: two bars per 0.6 m tile each way, 128 px
            const int R = 128; px = new Color[R * R];
            for (int y = 0; y < R; y++)
                for (int x = 0; x < R; x++)
                {
                    int bx = x % 64, by = y % 64;
                    bool bar = bx < 5 || by < 5;
                    float rib = 0.85f + 0.15f * Mathf.Sin((bx < 5 ? y : x) * 1.9f);
                    float rust = 0.8f + 0.4f * CityDresser.Hash(x / 4, y / 4, 97);
                    px[y * R + x] = new Color(0.3f * rust * rib, 0.18f * rust * rib, 0.11f * rust * rib, bar ? 1f : 0f);
                }
            var meshA = Tex(R, R, false, "Site_RebarMesh"); meshA.SetPixels(px); meshA.Apply(true);
            CityDresser.FixCutoutMips(meshA, 0.5f);
            meshA = CityDresser.SaveTex(meshA, "Site_RebarMesh");

            var paver = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/Paver_Luxe.mat");
            if (!paver) foreach (var g in AssetDatabase.FindAssets("Paver t:Material")) { paver = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (paver) break; }

            var m = new Material[DSUBS];
            m[D_DIRT] = CityDresser.Mat("Site_Dirt", Color.white, 0.12f, 0f, dirtA, dirtN);
            m[D_DAMP] = CityDresser.Mat("Site_DirtDamp", new Color(0.72f, 0.66f, 0.6f), 0.22f, 0f, dirtA, dirtN);
            m[D_CONC] = CityDresser.Mat("Site_Concrete", Color.white, 0.2f, 0f, concA, concN);
            m[D_REBAR] = CityDresser.Mat("Site_Rebar", new Color(0.3f, 0.19f, 0.12f), 0.32f, 0.7f);
            m[D_PLY] = CityDresser.Mat("Site_Formwork", new Color(0.55f, 0.3f, 0.14f), 0.55f, 0f);
            m[D_BLOCK] = CityDresser.Mat("Site_Block", Color.white, 0.12f, 0f, blkA, blkN);
            m[D_TUBE] = CityDresser.Mat("Site_ScaffoldTube", new Color(0.62f, 0.64f, 0.65f), 0.55f, 0.9f);
            m[D_NET] = CityDresser.Mat("Site_DebrisNet", new Color(0.12f, 0.38f, 0.2f), 0.2f, 0f, netA);
            CityDresser.MakeCutout(m[D_NET], 0.5f);
            m[D_YELLOW] = CityDresser.Mat("Site_EquipYellow", new Color(0.86f, 0.6f, 0.06f), 0.5f, 0.1f);
            m[D_RUBBER] = CityDresser.Mat("Site_Rubber", new Color(0.04f, 0.04f, 0.045f), 0.2f, 0f);
            m[D_GLASS] = CityDresser.Mat("Site_CabGlass", new Color(0.06f, 0.08f, 0.09f), 0.95f, 0.2f);
            m[D_SAFETY] = CityDresser.Mat("Site_SafetyRail", new Color(0.92f, 0.7f, 0.05f), 0.4f, 0.2f);
            m[D_ORANGE] = CityDresser.Mat("Site_Orange", new Color(0.92f, 0.35f, 0.06f), 0.45f, 0f);
            m[D_STEEL] = CityDresser.Mat("Site_DarkSteel", new Color(0.16f, 0.17f, 0.18f), 0.5f, 0.85f);
            m[D_PAVER] = paver ? paver : CityDresser.Mat("Site_Paver", new Color(0.82f, 0.77f, 0.68f), 0.25f, 0f);
            m[D_BOARD] = CityDresser.Mat("Site_ScaffoldBoard", new Color(0.62f, 0.5f, 0.34f), 0.2f, 0f);
            m[D_WHITE] = CityDresser.Mat("Site_TruckWhite", new Color(0.88f, 0.89f, 0.9f), 0.6f, 0.1f);
            m[D_FRESH] = CityDresser.Mat("Site_FreshConcrete", new Color(0.52f, 0.52f, 0.5f), 0.12f, 0f, concA);
            m[D_FRESH].SetTextureScale("_BaseMap", new Vector2(0.5f, 0.5f));
            m[D_NET].SetTextureScale("_BaseMap", Vector2.one);
            m[D_MESH] = CityDresser.Mat("Site_RebarMesh", Color.white, 0.3f, 0.6f, meshA);
            m[D_SHADE] = CityDresser.Mat("Site_ConcreteSoffit", new Color(0.62f, 0.61f, 0.6f), 0.12f, 0f, concA, concN);
            CityDresser.MakeCutout(m[D_MESH], 0.5f);
            AssetDatabase.SaveAssets();
            siteMats = m;
            return m;
        }

        // ------------------------------------------------------------------ ground
        static void FlatGround(MB mb, int s, float x0, float x1, float z0, float z1, float y, float tile = 6f)
            => QuadF(mb, s, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), tile, Vector3.up);

        // ------------------------------------------------------------------ equipment
        static Vector3 OnSoil(Ground g, float x, float z) => new Vector3(x, SoilY(g, x, z) - 0.02f, z);

        static void Excavator(MB mb, Vector3 pos, float yaw, float swing, float boomUp, float armDown, float bucket)
        {
            var M = Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), Vector3.one);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 1.25f;
                LB(mb, D_RUBBER, M, new Vector3(x, 0.45f, 0), new Vector3(0.6f, 0.9f, 4.4f));
                for (int k = 0; k < 17; k++) LB(mb, D_RUBBER, M, new Vector3(x, 0.92f, -2.08f + k * 0.26f), new Vector3(0.64f, 0.05f, 0.13f));
                LBar(mb, D_STEEL, M, new Vector3(x - 0.33f, 0.45f, 2.0f), new Vector3(x + 0.33f, 0.45f, 2.0f), 0.42f, 12);
                LBar(mb, D_STEEL, M, new Vector3(x - 0.33f, 0.45f, -2.0f), new Vector3(x + 0.33f, 0.45f, -2.0f), 0.42f, 12);
            }
            LB(mb, D_STEEL, M, new Vector3(0, 0.75f, 0), new Vector3(1.9f, 0.5f, 2.6f));
            LBar(mb, D_STEEL, M, new Vector3(0, 1.0f, 0), new Vector3(0, 1.16f, 0), 1.0f, 20);
            var U = M * Matrix4x4.TRS(new Vector3(0, 1.16f, 0), Quaternion.Euler(0, swing, 0), Vector3.one);
            LB(mb, D_YELLOW, U, new Vector3(0.25f, 0.6f, -0.45f), new Vector3(2.6f, 1.2f, 2.9f));
            LB(mb, D_YELLOW, U, new Vector3(0.25f, 0.5f, -2.15f), new Vector3(2.7f, 1.0f, 0.62f));
            LB(mb, D_STEEL, U, new Vector3(0.7f, 1.22f, -1.1f), new Vector3(1.1f, 0.04f, 1.2f));
            LBar(mb, D_STEEL, U, new Vector3(1.0f, 1.2f, -0.9f), new Vector3(1.0f, 1.75f, -0.9f), 0.07f, 8);
            // cab (left front), glass with a frame and roof
            LB(mb, D_YELLOW, U, new Vector3(-0.72f, 0.45f, 0.75f), new Vector3(1.0f, 0.9f, 1.6f));
            LB(mb, D_GLASS, U, new Vector3(-0.72f, 1.35f, 0.75f), new Vector3(0.98f, 0.95f, 1.58f));
            LB(mb, D_YELLOW, U, new Vector3(-0.72f, 1.86f, 0.75f), new Vector3(1.04f, 0.08f, 1.66f));
            foreach (var cz in new[] { -0.05f, 1.55f }) foreach (var cx in new[] { -1.22f, -0.22f })
                    LB(mb, D_YELLOW, U, new Vector3(cx, 1.35f, cz), new Vector3(0.06f, 0.95f, 0.06f));
            // boom, arm, bucket in the local y/z plane
            Vector3 p0 = new Vector3(0.3f, 1.0f, 1.25f);
            float a1 = boomUp * Mathf.Deg2Rad, a2 = a1 - armDown * Mathf.Deg2Rad;
            Vector3 p1 = p0 + new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1)) * 5.6f;
            Vector3 p2 = p1 + new Vector3(0, Mathf.Sin(a2), Mathf.Cos(a2)) * 2.9f;
            LOBox(mb, D_YELLOW, U, p0, p1, 0.5f, 0.7f);
            LOBox(mb, D_YELLOW, U, p1 + (p1 - p0).normalized * 0.4f, p2, 0.36f, 0.5f);
            // hydraulic rams
            LBar(mb, D_STEEL, U, new Vector3(0.3f, 0.6f, 1.45f), Vector3.Lerp(p0, p1, 0.55f) + Vector3.down * 0.3f, 0.1f, 8);
            LBar(mb, D_TUBE, U, Vector3.Lerp(p0, p1, 0.75f) + Vector3.up * 0.4f, p1 + (p1 - p0).normalized * 0.6f + Vector3.up * 0.35f, 0.08f, 8);
            // bucket
            float a3 = a2 - bucket * Mathf.Deg2Rad;
            Vector3 p3 = p2 + new Vector3(0, Mathf.Sin(a3), Mathf.Cos(a3)) * 1.1f;
            LOBox(mb, D_STEEL, U, p2, p3, 1.1f, 0.75f);
            for (int k = 0; k < 5; k++) LOBox(mb, D_STEEL, U, p3 + new Vector3(-0.44f + k * 0.22f, 0, 0), p3 + new Vector3(-0.44f + k * 0.22f, 0, 0) + new Vector3(0, Mathf.Sin(a3), Mathf.Cos(a3)) * 0.22f, 0.07f, 0.1f);
        }

        static Matrix4x4 TruckBase(MB mb, Vector3 pos, float yaw, int cabSub, int axles)
        {
            var M = Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), Vector3.one);
            LB(mb, D_STEEL, M, new Vector3(0, 0.95f, -0.6f), new Vector3(1.0f, 0.3f, 7.8f));
            Wheel(mb, M, -1.02f, 2.7f, 0.52f, 0.42f); Wheel(mb, M, 1.02f, 2.7f, 0.52f, 0.42f);
            for (int k = 0; k < axles; k++) { float z = -1.6f - k * 1.4f; Wheel(mb, M, -0.95f, z, 0.52f, 0.7f); Wheel(mb, M, 0.95f, z, 0.52f, 0.7f); }
            // cab
            LB(mb, cabSub, M, new Vector3(0, 1.95f, 3.05f), new Vector3(2.45f, 1.9f, 1.9f));
            LB(mb, cabSub, M, new Vector3(0, 3.0f, 2.95f), new Vector3(2.4f, 0.2f, 1.7f));
            LB(mb, D_GLASS, M, new Vector3(0, 2.35f, 4.0f), new Vector3(2.2f, 0.95f, 0.04f));
            LB(mb, D_GLASS, M, new Vector3(-1.23f, 2.35f, 3.3f), new Vector3(0.03f, 0.85f, 1.1f));
            LB(mb, D_GLASS, M, new Vector3(1.23f, 2.35f, 3.3f), new Vector3(0.03f, 0.85f, 1.1f));
            LB(mb, D_STEEL, M, new Vector3(0, 1.3f, 4.0f), new Vector3(1.7f, 0.7f, 0.05f));
            LB(mb, D_STEEL, M, new Vector3(0, 0.75f, 4.08f), new Vector3(2.45f, 0.36f, 0.18f));
            LB(mb, D_WHITE, M, new Vector3(-0.95f, 1.12f, 4.04f), new Vector3(0.36f, 0.14f, 0.04f));
            LB(mb, D_WHITE, M, new Vector3(0.95f, 1.12f, 4.04f), new Vector3(0.36f, 0.14f, 0.04f));
            LB(mb, D_STEEL, M, new Vector3(-1.32f, 2.5f, 3.8f), new Vector3(0.05f, 0.35f, 0.2f));
            LB(mb, D_STEEL, M, new Vector3(1.32f, 2.5f, 3.8f), new Vector3(0.05f, 0.35f, 0.2f));
            LB(mb, D_STEEL, M, new Vector3(0, 1.0f, 2.7f), new Vector3(2.5f, 0.12f, 1.2f));   // wheel arches / steps
            return M;
        }

        static void Tipper(MB mb, Vector3 pos, float yaw, bool loaded)
        {
            var M = TruckBase(mb, pos, yaw, D_WHITE, 2);
            float z = -1.3f, L = 5.2f, W = 2.45f, H = 1.25f, y0 = 1.18f;
            LB(mb, D_ORANGE, M, new Vector3(0, y0, z), new Vector3(W, 0.12f, L));
            LB(mb, D_ORANGE, M, new Vector3(-W / 2, y0 + H / 2, z), new Vector3(0.08f, H, L));
            LB(mb, D_ORANGE, M, new Vector3(W / 2, y0 + H / 2, z), new Vector3(0.08f, H, L));
            LB(mb, D_ORANGE, M, new Vector3(0, y0 + H / 2 + 0.15f, z + L / 2), new Vector3(W, H + 0.3f, 0.1f));
            LB(mb, D_ORANGE, M, new Vector3(0, y0 + H / 2, z - L / 2), new Vector3(W, H, 0.1f));
            for (int k = 0; k < 5; k++) { LB(mb, D_ORANGE, M, new Vector3(-W / 2 - 0.05f, y0 + 0.2f + H * 0.5f, z - L / 2 + 0.5f + k * 1.05f), new Vector3(0.06f, H, 0.1f)); LB(mb, D_ORANGE, M, new Vector3(W / 2 + 0.05f, y0 + 0.2f + H * 0.5f, z - L / 2 + 0.5f + k * 1.05f), new Vector3(0.06f, H, 0.1f)); }
            if (loaded) Mound(mb, D_DIRT, M.MultiplyPoint3x4(new Vector3(0, y0 + H - 0.2f, z)), 2.0f, 0.9f, 7);
        }

        static void Mixer(MB mb, Vector3 pos, float yaw)
        {
            var M = TruckBase(mb, pos, yaw, D_WHITE, 2);
            var pts = new List<Vector3>(); var rad = new List<float>();
            Vector3 a = new Vector3(0, 1.75f, -3.9f), b = new Vector3(0, 3.0f, 1.2f);
            float[] rr = { 0.45f, 0.95f, 1.18f, 1.2f, 1.1f, 0.75f, 0.4f };
            for (int i = 0; i < rr.Length; i++) { pts.Add(M.MultiplyPoint3x4(Vector3.Lerp(a, b, i / (rr.Length - 1f)))); rad.Add(rr[i]); }
            mb.Tube(D_WHITE, pts, rad, 20, 0.5f, true);
            // spiral fins as stripes
            for (int k = 0; k < 3; k++) { var p = Vector3.Lerp(a, b, 0.3f + k * 0.18f); LBar(mb, D_ORANGE, M, p - new Vector3(0, 0.02f, 0.06f), p + new Vector3(0, 0.02f, 0.06f), 1.22f, 20); }
            LB(mb, D_STEEL, M, new Vector3(0, 2.6f, -4.3f), new Vector3(0.6f, 0.9f, 0.6f));
            LOBox(mb, D_STEEL, M, new Vector3(0, 2.2f, -4.5f), new Vector3(0.6f, 1.4f, -6.2f), 0.45f, 0.1f);
            LB(mb, D_STEEL, M, new Vector3(0, 1.4f, -4.1f), new Vector3(1.6f, 0.9f, 0.5f));
        }

        static void PumpTruck(MB mb, Vector3 pos, float yaw, Vector3 target)
        {
            var M = TruckBase(mb, pos, yaw, D_WHITE, 3);
            LB(mb, D_WHITE, M, new Vector3(0, 1.65f, -1.6f), new Vector3(2.3f, 1.1f, 5.0f));
            // outriggers on pads
            foreach (var z in new[] { 1.0f, -4.3f })
                for (int s = -1; s <= 1; s += 2)
                {
                    LOBox(mb, D_WHITE, M, new Vector3(s * 1.0f, 1.3f, z), new Vector3(s * 3.4f, 1.3f, z + 0.6f * Mathf.Sign(z)), 0.3f, 0.3f);
                    LB(mb, D_WHITE, M, new Vector3(s * 3.4f, 0.75f, z + 0.6f * Mathf.Sign(z)), new Vector3(0.25f, 1.1f, 0.25f));
                    LB(mb, D_BOARD, M, new Vector3(s * 3.4f, 0.12f, z + 0.6f * Mathf.Sign(z)), new Vector3(0.8f, 0.1f, 0.8f));
                }
            // turret and 4-section boom reaching the target
            Vector3 t0 = M.MultiplyPoint3x4(new Vector3(0, 2.9f, 0.2f));
            mb.Tube(D_WHITE, new List<Vector3> { t0 + Vector3.down * 0.7f, t0 }, new List<float> { 0.55f, 0.55f }, 14, 1f);
            Vector3 flat = new Vector3(target.x - t0.x, 0, target.z - t0.z); float dist = flat.magnitude; flat /= Mathf.Max(0.01f, dist);
            Vector3 j1 = t0 + flat * (dist * 0.25f) + Vector3.up * 11f;
            Vector3 j2 = t0 + flat * (dist * 0.62f) + Vector3.up * 12.5f;
            Vector3 j3 = target + Vector3.up * 6f;
            Vector3 j4 = target + Vector3.up * 1.2f;
            OBox(mb, D_WHITE, t0, j1, 0.45f, 0.55f); OBox(mb, D_WHITE, j1, j2, 0.4f, 0.48f); OBox(mb, D_WHITE, j2, j3, 0.32f, 0.38f);
            foreach (var p in new[] { j1, j2, j3 }) mb.Box(D_STEEL, p, new Vector3(0.6f, 0.6f, 0.6f), Quaternion.LookRotation(flat), 1f);
            Bar(mb, D_STEEL, t0 + Vector3.up * 0.4f, j1 + Vector3.up * 0.35f, 0.07f);
            Bar(mb, D_STEEL, j1 + Vector3.up * 0.35f, j2 + Vector3.up * 0.3f, 0.07f);
            Bar(mb, D_STEEL, j2 + Vector3.up * 0.3f, j3 + Vector3.up * 0.25f, 0.07f);
            mb.Tube(D_RUBBER, new List<Vector3> { j3, Vector3.Lerp(j3, j4, 0.5f) + flat * 0.3f, j4 }, new List<float> { 0.07f, 0.065f, 0.065f }, 8, 1f, false);
        }

        static void SurveyStake(MB mb, Vector3 p, int i)
        {
            mb.Box(D_BOARD, p + Vector3.up * 0.5f, new Vector3(0.04f, 1f, 0.04f), Quaternion.Euler(0, i * 37f, 0), 1f);
            mb.Box(D_ORANGE, p + new Vector3(0.07f, 0.93f, 0), new Vector3(0.14f, 0.08f, 0.005f), Quaternion.Euler(0, i * 37f, 0), 1f);
        }

        static void TotalStation(MB mb, Vector3 p)
        {
            for (int k = 0; k < 3; k++)
            {
                float a = k * 2.094f;
                Bar(mb, D_SAFETY, p + new Vector3(Mathf.Cos(a) * 0.55f, 0, Mathf.Sin(a) * 0.55f), p + Vector3.up * 1.35f, 0.018f, 5);
            }
            mb.Box(D_SAFETY, p + Vector3.up * 1.5f, new Vector3(0.22f, 0.3f, 0.18f), Quaternion.identity, 1f);
            Bar(mb, D_STEEL, p + new Vector3(0, 1.55f, -0.12f), p + new Vector3(0, 1.55f, 0.14f), 0.045f, 10);
        }

        static void RebarStack(MB mb, Vector3 c, float yaw, int seed)
        {
            var M = Matrix4x4.TRS(c, Quaternion.Euler(0, yaw, 0), Vector3.one);
            LB(mb, D_BOARD, M, new Vector3(0, 0.06f, -2.5f), new Vector3(1.4f, 0.12f, 0.12f));
            LB(mb, D_BOARD, M, new Vector3(0, 0.06f, 2.5f), new Vector3(1.4f, 0.12f, 0.12f));
            var r = new System.Random(seed);
            for (int k = 0; k < 40; k++)
            {
                float x = -0.6f + (k % 20) * 0.06f, y = 0.15f + (k / 20) * 0.05f;
                LB(mb, D_REBAR, M, new Vector3(x, y, (float)r.NextDouble() * 0.3f), new Vector3(0.03f, 0.03f, 12f));
            }
        }

        static void Portaloo(MB mb, Vector3 p, float yaw)
        {
            var M = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            LB(mb, D_WHITE, M, new Vector3(0, 1.15f, 0), new Vector3(1.15f, 2.3f, 1.15f));
            LB(mb, D_ORANGE, M, new Vector3(0, 1.1f, 0.58f), new Vector3(0.9f, 2.0f, 0.03f));
            LB(mb, D_WHITE, M, new Vector3(0, 2.36f, 0), new Vector3(1.22f, 0.1f, 1.22f));
        }

        static void GuardRail(MB mb, float y, float x0, float x1, float z0, float z1)
        {
            var c = new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1) };
            for (int s = 0; s < 4; s++)
            {
                Vector3 a = c[s], b = c[(s + 1) % 4]; float L = (b - a).magnitude; int n = Mathf.CeilToInt(L / 2.4f);
                for (int k = 0; k <= n; k++) mb.Box(D_SAFETY, Vector3.Lerp(a, b, k / (float)n) + Vector3.up * 0.55f, new Vector3(0.05f, 1.1f, 0.05f), Quaternion.identity, 1f);
                OBox(mb, D_SAFETY, a + Vector3.up * 1.05f, b + Vector3.up * 1.05f, 0.04f, 0.04f);
                OBox(mb, D_SAFETY, a + Vector3.up * 0.55f, b + Vector3.up * 0.55f, 0.04f, 0.04f);
                OBox(mb, D_BOARD, a + Vector3.up * 0.08f, b + Vector3.up * 0.08f, 0.03f, 0.16f);
            }
        }

        // ------------------------------------------------------------------ structure
        static void Slab(MB mb, int k, int sub = D_CONC)
        {
            float y = Lvl(k);
            mb.Box(sub, new Vector3((FX0 + FX1) * 0.5f, y - SLAB * 0.5f, (FZ0 + FZ1) * 0.5f), new Vector3(FX1 - FX0, SLAB, FZ1 - FZ0), Quaternion.identity, 1f / 2.4f, k == 0 ? -1 : D_SHADE);   // soffits in their own darker concrete
        }
        static void Columns(MB mb, int k, int sub = D_CONC)
        {
            float y0 = Lvl(k - 1), y1 = Lvl(k) - SLAB;
            foreach (var c in ColumnGrid()) mb.Box(sub, new Vector3(c.x, (y0 + y1) * 0.5f, c.y), new Vector3(0.6f, y1 - y0, 0.6f), Quaternion.identity, 1f / 2.4f);
            foreach (var cx in CoreX)
            {
                float x0 = cx - CoreW / 2, x1 = cx + CoreW / 2, z0 = CoreZ - CoreD / 2, z1 = CoreZ + CoreD / 2;
                mb.Box(sub, new Vector3(cx, (y0 + y1) / 2, z0 + CoreT / 2), new Vector3(CoreW, y1 - y0, CoreT), Quaternion.identity, 1f / 2.4f);
                mb.Box(sub, new Vector3(x0 + CoreT / 2, (y0 + y1) / 2, CoreZ), new Vector3(CoreT, y1 - y0, CoreD), Quaternion.identity, 1f / 2.4f);
                mb.Box(sub, new Vector3(x1 - CoreT / 2, (y0 + y1) / 2, CoreZ), new Vector3(CoreT, y1 - y0, CoreD), Quaternion.identity, 1f / 2.4f);
                // north wall with a door opening
                mb.Box(sub, new Vector3(x0 + 1.5f, (y0 + y1) / 2, z1 - CoreT / 2), new Vector3(3f, y1 - y0, CoreT), Quaternion.identity, 1f / 2.4f);
                mb.Box(sub, new Vector3(x1 - 0.9f, (y0 + y1) / 2, z1 - CoreT / 2), new Vector3(1.8f, y1 - y0, CoreT), Quaternion.identity, 1f / 2.4f);
                mb.Box(sub, new Vector3(x0 + 3.6f, y1 - 0.4f, z1 - CoreT / 2), new Vector3(1.2f, 0.8f, CoreT), Quaternion.identity, 1f / 2.4f);
            }
        }
        static void StarterBars(MB mb, float y, float len)
        {
            foreach (var c in ColumnGrid())
            {
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    float ox = Mathf.Clamp(Mathf.Cos(a) * 0.32f, -0.23f, 0.23f), oz = Mathf.Clamp(Mathf.Sin(a) * 0.32f, -0.23f, 0.23f);
                    mb.Box(D_REBAR, new Vector3(c.x + ox, y + len * 0.5f, c.y + oz), new Vector3(0.028f, len, 0.028f), Quaternion.identity, 1f);
                }
                for (int t = 0; t < 3; t++)
                {
                    float ty = y + 0.25f + t * 0.4f;
                    mb.Box(D_REBAR, new Vector3(c.x, ty, c.y - 0.23f), new Vector3(0.48f, 0.012f, 0.012f), Quaternion.identity, 1f);
                    mb.Box(D_REBAR, new Vector3(c.x, ty, c.y + 0.23f), new Vector3(0.48f, 0.012f, 0.012f), Quaternion.identity, 1f);
                    mb.Box(D_REBAR, new Vector3(c.x - 0.23f, ty, c.y), new Vector3(0.012f, 0.012f, 0.48f), Quaternion.identity, 1f);
                    mb.Box(D_REBAR, new Vector3(c.x + 0.23f, ty, c.y), new Vector3(0.012f, 0.012f, 0.48f), Quaternion.identity, 1f);
                }
            }
        }
        static void RebarMat(MB mb, float x0, float x1, float z0, float z1, float y, float pitch)
        {
            // tied mat as a cutout grid texture (0.3 m pitch) - real bars alias into moire at distance
            QuadF(mb, D_MESH, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), 0.6f, Vector3.up);
            // the edge bars and a few laps as geometry, so the mat has thickness where it shows
            mb.Box(D_REBAR, new Vector3(x0 + 0.05f, y, (z0 + z1) * 0.5f), new Vector3(0.03f, 0.03f, z1 - z0), Quaternion.identity, 1f);
            mb.Box(D_REBAR, new Vector3(x1 - 0.05f, y, (z0 + z1) * 0.5f), new Vector3(0.03f, 0.03f, z1 - z0), Quaternion.identity, 1f);
        }
        static void Props(MB mb, float y0, float y1, float x0, float x1, float z0, float z1, float pitch)
        {
            for (float x = x0 + pitch * 0.5f; x < x1; x += pitch)
                for (float z = z0 + pitch * 0.5f; z < z1; z += pitch)
                {
                    Bar(mb, D_TUBE, new Vector3(x, y0, z), new Vector3(x, y1 - 0.2f, z), 0.03f, 5);
                    mb.Box(D_PLY, new Vector3(x, y1 - 0.12f, z), new Vector3(0.1f, 0.2f, pitch), Quaternion.identity, 1f);   // timber bearer
                }
        }
        static void Scaffold(MB mb, Vector3 a, Vector3 b, float y0, float y1, Vector3 outN, float netFrom)
        {
            Vector3 t = (b - a).normalized; float L = (b - a).magnitude;
            int bays = Mathf.CeilToInt(L / 2.5f); int lifts = Mathf.CeilToInt((y1 - y0) / 2f);
            float[] offs = { 0.35f, 1.35f };
            for (int i = 0; i <= bays; i++)
                foreach (var o in offs)
                {
                    Vector3 p = a + t * (L * i / bays) + outN * o;
                    Bar(mb, D_TUBE, new Vector3(p.x, y0, p.z), new Vector3(p.x, y1 + 1f, p.z), 0.024f, 5);
                    mb.Box(D_BOARD, new Vector3(p.x, y0 + 0.03f, p.z), new Vector3(0.22f, 0.06f, 0.22f), Quaternion.identity, 1f);
                }
            for (int l = 0; l <= lifts; l++)
            {
                float y = y0 + l * 2f; if (y > y1 + 0.9f) break;
                foreach (var o in offs) Bar(mb, D_TUBE, a + outN * o + Vector3.up * y, b + outN * o + Vector3.up * y, 0.024f, 5);
                for (int i = 0; i <= bays; i++)
                {
                    Vector3 p = a + t * (L * i / bays);
                    Bar(mb, D_TUBE, p + outN * 0.2f + Vector3.up * y, p + outN * 1.5f + Vector3.up * y, 0.022f, 5);
                }
                if (l > 0)
                {
                    mb.Box(D_BOARD, a + t * (L * 0.5f) + outN * 0.85f + Vector3.up * (y + 0.05f), new Vector3(Mathf.Abs(t.x) > 0.5f ? L : 1.0f, 0.05f, Mathf.Abs(t.z) > 0.5f ? L : 1.0f), Quaternion.identity, 1f);
                    // guard rails on the outer line
                    Bar(mb, D_TUBE, a + outN * 1.35f + Vector3.up * (y + 1.0f), b + outN * 1.35f + Vector3.up * (y + 1.0f), 0.022f, 5);
                }
            }
            // facade bracing: zig-zag diagonals on the outer line
            for (int i = 0; i < bays; i++)
            {
                Vector3 p = a + t * (L * i / bays) + outN * 1.37f, q = a + t * (L * (i + 1) / bays) + outN * 1.37f;
                int l0 = (i % 2) * 2;
                for (int l = l0; l + 2 <= lifts; l += 4) Bar(mb, D_TUBE, p + Vector3.up * (y0 + l * 2f), q + Vector3.up * (y0 + (l + 2) * 2f), 0.022f, 5);
            }
            // debris net over the outer face above netFrom
            float ny0 = Mathf.Max(y0, netFrom);
            Vector3 n0 = a + outN * 1.45f, n1 = b + outN * 1.45f;
            Quad(mb, D_NET, new Vector3(n0.x, ny0, n0.z), new Vector3(n1.x, ny0, n1.z), new Vector3(n1.x, y1 + 1f, n1.z), new Vector3(n0.x, y1 + 1f, n0.z), 2f);
        }

        // ------------------------------------------------------------------ crane
        static Mesh CraneMastMesh(float height)
        {
            var mb = new MB(DSUBS);
            float s = 1.0f; int sec = Mathf.RoundToInt(height / 2.5f);
            mb.Box(D_CONC, new Vector3(0, -0.6f, 0), new Vector3(6f, 1.6f, 6f), Quaternion.identity, 1f / 2.4f);
            var cs = new[] { new Vector3(-s, 0, -s), new Vector3(s, 0, -s), new Vector3(s, 0, s), new Vector3(-s, 0, s) };
            foreach (var c in cs) Bar(mb, D_YELLOW, c + Vector3.up * 0.2f, c + Vector3.up * height, 0.09f, 6);
            for (int i = 0; i <= sec; i++)
            {
                float y = 0.2f + i * (height - 0.2f) / sec;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 a = cs[k] + Vector3.up * y, b = cs[(k + 1) % 4] + Vector3.up * y;
                    Bar(mb, D_YELLOW, a, b, 0.05f, 5);
                    if (i < sec) Bar(mb, D_YELLOW, a, cs[(k + 1) % 4] + Vector3.up * (y + (height - 0.2f) / sec), 0.045f, 5);
                }
            }
            // access ladder platform every 10 m
            for (float y = 10f; y < height; y += 10f) mb.Box(D_STEEL, new Vector3(0, y, 0), new Vector3(1.8f, 0.05f, 1.8f), Quaternion.identity, 1f);
            return CityDresser.Save(mb.Build("CraneMast"), SiteMeshDir + "/CraneMast.asset");
        }

        static Mesh CraneTopMesh()
        {
            var mb = new MB(DSUBS);
            // slewing unit + cab
            mb.Box(D_YELLOW, new Vector3(0, 0.6f, 0), new Vector3(2.6f, 1.2f, 2.6f), Quaternion.identity, 1f);
            mb.Box(D_YELLOW, new Vector3(1.9f, 1.4f, 0.8f), new Vector3(1.4f, 2.2f, 2.0f), Quaternion.identity, 1f);
            mb.Box(D_GLASS, new Vector3(1.9f, 1.6f, 1.82f), new Vector3(1.3f, 1.4f, 0.05f), Quaternion.identity, 1f);
            mb.Box(D_GLASS, new Vector3(2.61f, 1.6f, 0.8f), new Vector3(0.05f, 1.4f, 1.8f), Quaternion.identity, 1f);
            // tower head (apex)
            float apex = 8f;
            var hb = new[] { new Vector3(-1, 1.2f, -1), new Vector3(1, 1.2f, -1), new Vector3(1, 1.2f, 1), new Vector3(-1, 1.2f, 1) };
            foreach (var c in hb) Bar(mb, D_YELLOW, c, new Vector3(0, apex, 0), 0.08f, 6);
            // jib: triangular lattice along +z, 0..68 m
            float L = 68f, w = 0.8f, hgt = 1.6f;
            int n = 34;
            for (int i = 0; i < n; i++)
            {
                float z0 = 1.2f + i * L / n, z1 = 1.2f + (i + 1) * L / n;
                Vector3 l0 = new Vector3(-w, 1.2f, z0), r0 = new Vector3(w, 1.2f, z0), t0 = new Vector3(0, 1.2f + hgt, z0);
                Vector3 l1 = new Vector3(-w, 1.2f, z1), r1 = new Vector3(w, 1.2f, z1), t1 = new Vector3(0, 1.2f + hgt, z1);
                Bar(mb, D_YELLOW, l0, l1, 0.07f, 5); Bar(mb, D_YELLOW, r0, r1, 0.07f, 5); Bar(mb, D_YELLOW, t0, t1, 0.06f, 5);
                Bar(mb, D_YELLOW, l0, r0, 0.035f, 4); Bar(mb, D_YELLOW, l0, t0, 0.035f, 4); Bar(mb, D_YELLOW, r0, t0, 0.035f, 4);
                Bar(mb, D_YELLOW, i % 2 == 0 ? l0 : l1, i % 2 == 0 ? t1 : t0, 0.03f, 4);
                Bar(mb, D_YELLOW, i % 2 == 0 ? r0 : r1, i % 2 == 0 ? t1 : t0, 0.03f, 4);
            }
            // walkway along the jib bottom
            mb.Box(D_STEEL, new Vector3(0, 1.17f, 1.2f + L / 2), new Vector3(0.6f, 0.03f, L), Quaternion.identity, 1f);
            // counter-jib with concrete counterweights
            float cl = 17f;
            Bar(mb, D_YELLOW, new Vector3(-0.9f, 1.2f, 0), new Vector3(-0.9f, 1.2f, -cl), 0.09f, 6);
            Bar(mb, D_YELLOW, new Vector3(0.9f, 1.2f, 0), new Vector3(0.9f, 1.2f, -cl), 0.09f, 6);
            for (float z = -1.5f; z > -cl; z -= 1.5f) Bar(mb, D_YELLOW, new Vector3(-0.9f, 1.2f, z), new Vector3(0.9f, 1.2f, z), 0.04f, 4);
            mb.Box(D_STEEL, new Vector3(0, 1.16f, -cl / 2), new Vector3(1.8f, 0.03f, cl), Quaternion.identity, 1f);
            for (int k = 0; k < 4; k++) mb.Box(D_CONC, new Vector3(0, 0.3f, -cl + 0.6f + k * 0.85f), new Vector3(2.2f, 1.6f, 0.8f), Quaternion.identity, 1f / 2.4f);
            mb.Box(D_STEEL, new Vector3(0, 1.8f, -cl + 6f), new Vector3(1.6f, 1.1f, 2.2f), Quaternion.identity, 1f); // hoist winch
            // pendant ties from the apex
            Bar(mb, D_STEEL, new Vector3(0, apex, 0), new Vector3(0, 1.2f + hgt, 1.2f + L * 0.42f), 0.04f, 4);
            Bar(mb, D_STEEL, new Vector3(0, apex, 0), new Vector3(0, 1.2f + hgt, 1.2f + L * 0.8f), 0.04f, 4);
            Bar(mb, D_STEEL, new Vector3(0, apex, 0), new Vector3(-0.9f, 1.4f, -cl), 0.04f, 4);
            Bar(mb, D_STEEL, new Vector3(0, apex, 0), new Vector3(0.9f, 1.4f, -cl), 0.04f, 4);
            // aviation light
            mb.Box(D_ORANGE, new Vector3(0, apex + 0.2f, 0), new Vector3(0.25f, 0.3f, 0.25f), Quaternion.identity, 1f);
            return CityDresser.Save(mb.Build("CraneTop"), SiteMeshDir + "/CraneTop.asset");
        }

        static GameObject MakeGO(Transform parent, string name, MB mb, Material[] mats, string meshName, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = CityDresser.Save(mb.Build(meshName), SiteMeshDir + "/" + meshName + ".asset");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
        static GameObject MakeMeshGO(Transform parent, string name, Mesh mesh, Material[] mats, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        static MB NewMB() => new MB(DSUBS);

        // ------------------------------------------------------------------ phases
        public static string BuildSite()
        {
            var lm = GameObject.Find("AMRA_2050/Landmarks/Landmark_ConstructionSite");
            if (!lm) return "no site";
            CityDresser.EnsureDir(SiteMeshDir);
            var SM = SiteMaterials();
            var BM = Materials();

            // retire the blockout pieces (keep fences and cabins, they become site-only)
            var siteOnly = new List<GameObject>();
            foreach (Transform c in lm.transform)
            {
                string n = c.name;
                if (n == "Dirt" || n == "Foundation" || n == "Column" || n.StartsWith("Slab_") || n == "CraneMast" || n == "CraneJib" || n == "RebarStack") c.gameObject.SetActive(false);
                else if (n.StartsWith("Fence") || n.StartsWith("SiteOffice")) { siteOnly.Add(c.gameObject); GameObjectUtility.SetStaticEditorFlags(c.gameObject, 0); }
            }
            foreach (var old in new[] { "SitePhases", "SiteCommon" }) { var o = lm.transform.Find(old); if (o) Object.DestroyImmediate(o.gameObject); }
            var phasesRoot = new GameObject("SitePhases").transform; phasesRoot.SetParent(lm.transform, false);
            var common = new GameObject("SiteCommon").transform; common.SetParent(lm.transform, false);
            siteOnly.Add(common.gameObject);

            // ground collider at site level (the old dirt slab carried it)
            // (only for the finished phase now; the working phases stand on their own terrain)
            for (int i = lm.transform.childCount - 1; i >= 0; i--) { var c = lm.transform.GetChild(i); if (c.name == "SiteGroundCollider" || c.name == "SiteHoleColliders") Object.DestroyImmediate(c.gameObject); }
            gPit = Sculpt(true); gFill = Sculpt(false);

            // ---------------- common: lattice tower crane, gate, cabins extras, toilets, stacks
            var craneMast = MakeMeshGO(common, "TowerCrane", CraneMastMesh(57.5f), SM, new Vector3(101f, SG, -101f));
            var craneTop = MakeMeshGO(craneMast.transform, "CraneTop", CraneTopMesh(), SM, new Vector3(101f, SG + 57.5f, -101f));
            var mbT = NewMB();
            mbT.Box(D_YELLOW, new Vector3(0, -0.2f, 0), new Vector3(1.2f, 0.4f, 1.6f), Quaternion.identity, 1f);
            Wheel(mbT, Matrix4x4.identity, -0.35f, 0.5f, 0.12f, 0.06f); // small sheaves
            var trolley = new GameObject("Trolley"); trolley.transform.SetParent(craneTop.transform, false); trolley.transform.localPosition = new Vector3(0, 1.1f, 24f);
            trolley.AddComponent<MeshFilter>().sharedMesh = CityDresser.Save(mbT.Build("CraneTrolley"), SiteMeshDir + "/CraneTrolley.asset");
            trolley.AddComponent<MeshRenderer>().sharedMaterials = SM;
            var mbH = NewMB();
            mbH.Box(D_YELLOW, new Vector3(0, 0, 0), new Vector3(0.7f, 0.9f, 0.4f), Quaternion.identity, 1f);
            mbH.Tube(D_STEEL, new List<Vector3> { new Vector3(0, -0.45f, 0), new Vector3(0, -0.9f, 0.12f), new Vector3(0, -1.0f, 0.3f) }, new List<float> { 0.07f, 0.06f, 0.05f }, 8, 1f);
            var hook = new GameObject("Hook"); hook.transform.SetParent(trolley.transform, false); hook.transform.localPosition = new Vector3(0, -26f, 0);
            hook.AddComponent<MeshFilter>().sharedMesh = CityDresser.Save(mbH.Build("CraneHook"), SiteMeshDir + "/CraneHook.asset");
            hook.AddComponent<MeshRenderer>().sharedMaterials = SM;
            var loads = new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                var ml = NewMB(); float half = i == 0 ? 2.2f : i == 2 ? 0.5f : 0.9f; foreach (int e in new[] { -1, 1 }) Bar(ml, D_STEEL, new Vector3(0, -1.0f, 0), new Vector3(e * half, i == 2 ? -1.9f : -2.6f, 0), 0.015f, 4);
                if (i == 0) for (int k = 0; k < 18; k++) ml.Box(D_REBAR, new Vector3(0, -2.65f - (k / 6) * 0.05f, -0.15f + (k % 6) * 0.05f), new Vector3(6f, 0.03f, 0.03f), Quaternion.identity, 1f);      // steel
                else if (i == 1) { for (int k = 0; k < 9; k++) ml.Box(D_PLY, new Vector3(0, -2.65f - k * 0.05f, 0), new Vector3(2.6f, 0.03f, 1.3f), Quaternion.identity, 1f); ml.Box(D_BOARD, new Vector3(0, -3.15f, 0), new Vector3(2.7f, 0.1f, 0.2f), Quaternion.identity, 1f); }      // panels
                else if (i == 2) { ml.Tube(D_ORANGE, new List<Vector3> { new Vector3(0, -1.9f, 0), new Vector3(0, -2.9f, 0), new Vector3(0, -3.4f, 0) }, new List<float> { 0.62f, 0.62f, 0.22f }, 18, 1f); ml.Tube(D_FRESH, new List<Vector3> { new Vector3(0, -2.0f, 0), new Vector3(0, -1.98f, 0) }, new List<float> { 0.58f, 0.58f }, 18, 1f); ml.Box(D_STEEL, new Vector3(0, -3.5f, 0), new Vector3(0.34f, 0.18f, 0.34f), Quaternion.identity, 1f); }      // concrete bucket
                else { ml.Box(D_BOARD, new Vector3(0, -3.3f, 0), new Vector3(1.3f, 0.14f, 1.1f), Quaternion.identity, 1f); ml.Box(D_BLOCK, new Vector3(0, -2.9f, 0), new Vector3(1.2f, 0.66f, 1f), Quaternion.identity, 1f / 2.4f); foreach (int e in new[] { -1, 1 }) ml.Box(D_STEEL, new Vector3(e * 0.7f, -2.95f, 0), new Vector3(0.05f, 0.75f, 0.05f), Quaternion.identity, 1f); }      // pallet
                loads[i] = MakeGO(hook.transform, "Load_" + i, ml, SM, "CraneLoad" + i); loads[i].SetActive(false);
            }
            var mbC = NewMB();
            mbC.Box(D_STEEL, new Vector3(-0.12f, -0.5f, 0), new Vector3(0.02f, 1f, 0.02f), Quaternion.identity, 1f);
            mbC.Box(D_STEEL, new Vector3(0.12f, -0.5f, 0), new Vector3(0.02f, 1f, 0.02f), Quaternion.identity, 1f);
            var cable = new GameObject("Cable"); cable.transform.SetParent(trolley.transform, false); cable.transform.localPosition = new Vector3(0, -0.3f, 0);
            cable.AddComponent<MeshFilter>().sharedMesh = CityDresser.Save(mbC.Build("CraneCable"), SiteMeshDir + "/CraneCable.asset");
            cable.AddComponent<MeshRenderer>().sharedMaterials = SM;

            var mbX = NewMB();
            // gate in the north fence gap (x 26..38): two mesh panels on a frame
            for (int g = 0; g < 2; g++)
            {
                float gx0 = g == 0 ? 26f : 38f, gx1 = gx0, gz = -16f;
                Bar(mbX, D_TUBE, new Vector3(gx0, SG, gz), new Vector3(gx0, SG + 2.4f, gz), 0.045f); Bar(mbX, D_TUBE, new Vector3(gx0, SG, gz - 5.6f), new Vector3(gx0, SG + 2.4f, gz - 5.6f), 0.045f);
                foreach (float h in new[] { 0.15f, 1.3f, 2.4f }) Bar(mbX, D_TUBE, new Vector3(gx0, SG + h, gz), new Vector3(gx0, SG + h, gz - 5.6f), 0.035f);
                Quad(mbX, D_NET, new Vector3(gx0, SG + 0.15f, gz), new Vector3(gx0, SG + 0.15f, gz - 5.6f), new Vector3(gx0, SG + 2.4f, gz - 5.6f), new Vector3(gx0, SG + 2.4f, gz), 1f);
            }
            Portaloo(mbX, new Vector3(60f, SG, -19f), 180f); Portaloo(mbX, new Vector3(61.4f, SG, -19f), 180f);
            RebarStack(mbX, new Vector3(24f, SG, -98f), 0f, 1); RebarStack(mbX, new Vector3(27f, SG, -98f), 0f, 2);
            // pallets of blocks and a formwork stack near the crane
            for (int k = 0; k < 6; k++)
            {
                var p = new Vector3(88f + (k % 3) * 1.6f, SG, -100f + (k / 3) * 1.6f);
                mbX.Box(D_BOARD, p + Vector3.up * 0.07f, new Vector3(1.2f, 0.14f, 1.2f), Quaternion.identity, 1f);
                mbX.Box(D_BLOCK, p + Vector3.up * 0.64f, new Vector3(1.1f, 1.0f, 1.1f), Quaternion.identity, 1f / 2.4f);
            }
            for (int k = 0; k < 14; k++) mbX.Box(D_PLY, new Vector3(92f, SG + 0.1f + k * 0.03f, -88f), new Vector3(2.44f, 0.022f, 1.22f), Quaternion.Euler(0, k * 0.7f, 0), 1f);
            MakeGO(common, "SiteDressing", mbX, SM, "SiteDressing");
            // hoarding: corrugated steel on posts with world-metre UVs (replaces the plain fence boxes; their colliders stay)
            var hoard = HoardingMaterial();
            var mbF = new MB(2);
            foreach (Transform c in lm.transform)
            {
                if (!c.name.StartsWith("Fence")) continue;
                var r = c.GetComponent<Renderer>(); if (!r) continue;
                var fb = r.bounds; r.enabled = false;
                bool alongX = fb.size.x > fb.size.z; float L = alongX ? fb.size.x : fb.size.z;
                mbF.Box(0, new Vector3(fb.center.x, SG + 1.2f, fb.center.z), new Vector3(alongX ? L : 0.06f, 2.4f, alongX ? 0.06f : L), Quaternion.identity, 1f / 2.4f);
                int np = Mathf.CeilToInt(L / 2.4f);
                for (int k = 0; k <= np; k++)
                {
                    float o = -L / 2 + k * L / np;
                    var pp = fb.center + (alongX ? new Vector3(o, 0, 0) : new Vector3(0, 0, o));
                    mbF.Box(1, new Vector3(pp.x, SG + 1.25f, pp.z), new Vector3(0.1f, 2.5f, 0.1f), Quaternion.identity, 1f);
                    mbF.Box(1, new Vector3(pp.x, SG + 0.05f, pp.z) + (alongX ? new Vector3(0, 0, 0.35f) : new Vector3(0.35f, 0, 0)), new Vector3(0.5f, 0.1f, 0.5f), Quaternion.identity, 1f);
                }
                mbF.Box(1, new Vector3(fb.center.x, SG + 2.42f, fb.center.z), new Vector3(alongX ? L : 0.1f, 0.05f, alongX ? 0.1f : L), Quaternion.identity, 1f);
            }
            var fenceGO = MakeGO(common, "Hoarding", mbF, new[] { hoard, SM[D_STEEL] }, "SiteHoarding");

            // ---------------- phase 0: survey & excavation
            var roots = new GameObject[5];
            for (int i = 0; i < 5; i++) { roots[i] = new GameObject("Phase" + i); roots[i].transform.SetParent(phasesRoot, false); }
            string ground = BuildGround(roots);
            var gc = new GameObject("SiteGroundCollider"); gc.transform.SetParent(roots[4].transform, false);
            var bc = gc.AddComponent<BoxCollider>(); bc.center = new Vector3(62.5f, SG - 0.25f, -62.5f); bc.size = new Vector3(93f, 0.5f, 93f);

            BuildWorks(lm, roots[4].transform, SM, BM, out var hoistCar, out var climbers);
            var mb4 = NewMB(); FlatGround(mb4, D_PAVER, 16f, 109f, -109f, -16f, SG, 3f); MakeGO(roots[4].transform, "Site", mb4, SM, "Phase4");
            var body = roots[4].AddComponent<BoxCollider>(); body.center = new Vector3((FX0 + FX1) / 2, Lvl(FLOORS) / 2, (FZ0 + FZ1) / 2); body.size = new Vector3(FX1 - FX0, Lvl(FLOORS), FZ1 - FZ0);

            // ---------------- component + phase data
            float exc = ((FX1 - FX0 + 2 * PitMargin) * (FZ1 - FZ0 + 2 * PitMargin) + (FX1 - FX0 + 2 * PitMargin - 2 * PitDepth) * (FZ1 - FZ0 + 2 * PitMargin - 2 * PitDepth)) * 0.5f * PitDepth;
            float area = (FX1 - FX0) * (FZ1 - FZ0);
            float raft = area * 1.2f, blind = area * 0.1f;
            float perFloor = area * SLAB + 42 * 0.36f * (TFH - SLAB) + 2 * (2 * (CoreW + CoreD)) * CoreT * TFH;
            float groundSlab = area * SLAB;
            long total = (long)(area * FLOORS * 380f);
            var cs = lm.GetComponent<Amra.ConstructionSite>(); if (!cs) cs = lm.AddComponent<Amra.ConstructionSite>();
            cs.center = new Vector3(58.5f, 0, -64.5f);
            cs.projectName = "Residential Block C  -  8 storeys, " + (area * FLOORS).ToString("#,0") + " m2, 72 apartments + shops";
            PlaceWork(lm, siteOnly, SM); cs.pieces = works; cs.craneLoads = loads; { var sw = lm.GetComponent<Amra.SiteWork>(); sw.pieces = works; sw.hoistCar = hoistCar; sw.climbers = climbers; EditorUtility.SetDirty(sw); }
            cs.siteOnly = siteOnly.ToArray();
            cs.craneTop = craneTop.transform; cs.craneTrolley = trolley.transform; cs.craneHook = hook.transform; cs.craneCable = cable.transform;
            cs.phases = new[]
            {
                new Amra.ConstructionSite.Phase { name = "Survey & excavation", period = "Jan - Mar 2026", days = 80, workers = 18, progressPct = 5, root = roots[0],
                    excavationM3 = exc, costJod = (long)(total * 0.05f),
                    summary = "Surveyors set out the building grid from the city's control points and fix profile boards at every corner. Excavators dig a " + PitDepth.ToString("0") + " m pit with 1:1 side slopes down to firm bearing soil; tippers carry the spoil to the stockpile.",
                    checks = "Soil report: bearing capacity of at least 250 kPa at formation level, confirmed with plate-load tests.\nNo groundwater in the pit; side slopes stable.\nSetting-out checked twice with the total station (tolerance 10 mm)." },
                new Amra.ConstructionSite.Phase { name = "Raft foundation", period = "Apr - Jun 2026", days = 70, workers = 55, progressPct = 15, root = roots[1],
                    concreteM3 = raft + blind, steelT = raft * 0.11f, costJod = (long)(total * 0.17f),
                    summary = "A 1.2 m reinforced concrete raft spreads the weight of the whole building over the footprint. Two steel mats are tied on chairs, inspected, then C40 concrete is pumped in large continuous pours. Starter bars wait for the columns.",
                    checks = "Concrete cover to the steel: 75 mm.\nSummer pours: concrete below 32 C (chilled water, night pours), cured wet for 7 days.\nTest cubes at 7 and 28 days must reach 40 MPa." },
                new Amra.ConstructionSite.Phase { name = "Structural frame", period = "Jul 2026 - Jan 2027", days = 200, workers = 110, progressPct = 40, root = roots[2],
                    concreteM3 = groundSlab + perFloor * 5, steelT = (groundSlab + perFloor * 5) * 0.1f, costJod = (long)(total * 0.42f),
                    summary = "Columns, two lift and stair cores and flat slabs rise about one floor every ten days. The tower crane lifts steel and formwork; props hold each new slab until it is strong enough. Edge rails protect the workers.",
                    checks = "Props stay at least 14 days under each slab.\nColumns plumb within 1/500 of their height.\nDesign loads to the Jordanian building code, including earthquake loads." },
                new Amra.ConstructionSite.Phase { name = "Envelope & services", period = "Feb - Sep 2027", days = 230, workers = 140, progressPct = 75, root = roots[3],
                    concreteM3 = perFloor * 3, steelT = perFloor * 3 * 0.1f, costJod = (long)(total * 0.78f),
                    summary = "The frame is topped out. Block walls close each floor, local limestone is fixed on stainless steel anchors from the bottom up, and plumbing, electrics and air-conditioning are run floor by floor. Scaffolding with debris netting keeps workers and the street safe.",
                    checks = "Wall insulation to Jordan's energy-efficient building code.\nPull-out tests on the stone anchors.\nWindow and roof water-tightness tests." },
                new Amra.ConstructionSite.Phase { name = "Complete", period = "Oct - Nov 2027", days = 55, workers = 25, progressPct = 100, root = roots[4],
                    costJod = total,
                    summary = "Final inspections, the site is cleared and landscaped, and the first families move in. Solar water heaters on the roof cut energy bills; the shops open onto a shaded street.",
                    checks = "Civil Defence fire approval.\nLifts, pumps and electrical systems commissioned.\nAs-built drawings handed to the city." },
            };
            cs.SetPhase(cs.phases.Length - 1, false);
            EditorUtility.SetDirty(cs);
            var holeHost = new GameObject("SiteHoleColliders"); holeHost.transform.SetParent(lm.transform, false);
            string holes = "";
            foreach (var n in new[] { "Environment/DesertGround", "Dressed/Streetscape/Sidewalk_BlockPlate_2_1", "Roads/Asphalt", "Blocks/BlockPlate_2_1" })
            {
                var hg = GameObject.Find("AMRA_2050/" + n); if (!hg) continue;
                holes += CutHole(hg, GX0, GX1, GZ0, GZ1) + ", ";
                if (n.StartsWith("Blocks")) { var pc = hg.GetComponent<BoxCollider>(); if (pc) pc.enabled = false; }   // the sidewalk collider covers it
                else OpenCollider(holeHost.transform, hg);
            }
            holes += ground;
            return holes + " | site built: excavation " + exc.ToString("0") + " m3, raft " + raft.ToString("0") + " m3, per floor " + perFloor.ToString("0") + " m3, total cost " + total;
        }


        // ------------------------------------------------------------------ holes in the ground under the pit
        /// <summary>Replace a flat ground mesh by the same surface with a rectangular hole (world xz). UVs are refit linearly from the original.</summary>
        static string CutHole(GameObject go, float hx0, float hx1, float hz0, float hz1)
        {
            if (!go) return "missing";
            var mf = go.GetComponent<MeshFilter>(); if (!mf) return go.name + " no mesh";
            var src = mf.sharedMesh;
            if (src.name.EndsWith("_Holed"))
            {
                var orig = AssetDatabase.LoadAssetAtPath<Mesh>(SiteMeshDir + "/" + go.name + "_Orig.asset");
                if (orig) src = orig;
            }
            else CityDresser.Save(Object.Instantiate(src), SiteMeshDir + "/" + go.name + "_Orig.asset");
            var mc = go.GetComponent<MeshCollider>(); if (mc && (!mc.sharedMesh || mc.sharedMesh.name.EndsWith("_Holed"))) mc.sharedMesh = src;
            var vs = src.vertices; var uvs = src.uv; var L2W = go.transform.localToWorldMatrix;
            // fit u = a*x + b, v = c*z + d from the extreme vertices; top surface y = max y
            int ix0 = 0, ix1 = 0, iz0 = 0, iz1 = 0; float top = float.MinValue;
            var w = new Vector3[vs.Length];
            var nrm = src.normals;
            for (int i = 0; i < vs.Length; i++) { w[i] = L2W.MultiplyPoint3x4(vs[i]); top = Mathf.Max(top, w[i].y); }
            System.Func<int, bool> Top = i => Mathf.Abs(w[i].y - top) < 0.01f && (nrm.Length == 0 || L2W.MultiplyVector(nrm[i]).normalized.y > 0.9f);
            int first = -1;
            for (int i = 0; i < vs.Length; i++)
            {
                if (!Top(i)) continue;      // top face only (cubes have side faces with other UVs at the same corners)
                if (first < 0) { first = i; ix0 = ix1 = iz0 = iz1 = i; }
                if (w[i].x < w[ix0].x) ix0 = i; if (w[i].x > w[ix1].x) ix1 = i; if (w[i].z < w[iz0].z) iz0 = i; if (w[i].z > w[iz1].z) iz1 = i;
            }
            float x0 = w[ix0].x, x1 = w[ix1].x, z0 = w[iz0].z, z1 = w[iz1].z;
            // fit uv = M * (x, z, 1) exactly through three top corners (handles rotated / mirrored UV layouts)
            int A = first, B = first, C = first;
            for (int i = 0; i < vs.Length; i++)
            {
                if (!Top(i)) continue;
                if (w[i].x + w[i].z < w[A].x + w[A].z) A = i;
                if (w[i].x - w[i].z > w[B].x - w[B].z) B = i;
                if (w[i].z - w[i].x > w[C].z - w[C].x) C = i;
            }
            float det = w[A].x * (w[B].z - w[C].z) - w[A].z * (w[B].x - w[C].x) + (w[B].x * w[C].z - w[C].x * w[B].z);
            System.Func<float, float, float, Vector3> Solve = (fa, fb, fc) => new Vector3(
                (fa * (w[B].z - w[C].z) - w[A].z * (fb - fc) + (fb * w[C].z - fc * w[B].z)) / det,
                (w[A].x * (fb - fc) - fa * (w[B].x - w[C].x) + (w[B].x * fc - w[C].x * fb)) / det,
                (w[A].x * (w[B].z * fc - w[C].z * fb) - w[A].z * (w[B].x * fc - w[C].x * fb) + fa * (w[B].x * w[C].z - w[C].x * w[B].z)) / det);
            Vector3 cu = Solve(uvs[A].x, uvs[B].x, uvs[C].x), cv = Solve(uvs[A].y, uvs[B].y, uvs[C].y);
            System.Func<Vector3, Vector2> UV = q => new Vector2(cu.x * q.x + cu.y * q.z + cu.z, cv.x * q.x + cv.y * q.z + cv.z);
            var mb = new MB(1);
            var W2L = go.transform.worldToLocalMatrix;
            System.Action<float, float, float, float> R = (a0, a1, b0, b1) =>
            {
                if (a1 - a0 < 0.01f || b1 - b0 < 0.01f) return;
                var p = new[] { new Vector3(a0, top, b0), new Vector3(a0, top, b1), new Vector3(a1, top, b1), new Vector3(a1, top, b0) };
                int[] id = new int[4];
                for (int k = 0; k < 4; k++) id[k] = mb.V(W2L.MultiplyPoint3x4(p[k]), W2L.MultiplyVector(Vector3.up).normalized, UV(p[k]));
                mb.Quad(0, id[0], id[1], id[2], id[3]);
            };
            R(x0, x1, z0, hz0); R(x0, x1, hz1, z1); R(x0, hx0, hz0, hz1); R(hx1, x1, hz0, hz1);
            var mesh = CityDresser.Save(mb.Build(go.name + "_Holed"), SiteMeshDir + "/" + go.name + "_Holed.asset");
            mf.sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            return go.name + " holed";
        }

        static Material HoardingMaterial()
        {
            const int S = 512;   // 512 px = 2.4 m: corrugated sheet, 76 mm pitch, dust toward the bottom
            var px = new Color[S * S]; var h = new float[S, S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S * 2.4f, v = y / (float)S * 2.4f;
                    float rib = 0.5f + 0.5f * Mathf.Cos(v / 0.076f * Mathf.PI * 2f);   // the box maps world-vertical to u, so ribs follow v
                    float dirt = 0.5f + 0.5f * CityDresser.Fbm(x / 90f, y / 25f, 6, 4, 101);
                    float c = 0.7f - 0.035f * rib - 0.08f * dirt;
                    px[y * S + x] = new Color(c * 0.93f, c * 0.97f, c, 1f); h[x, y] = rib;
                }
            var a = Tex(S, S, false, "Site_Hoarding"); a.SetPixels(px); a.Apply(true); a = CityDresser.SaveTex(a, "Site_Hoarding");
            var n = CityDresser.SaveTex(CityDresser.NormalFromHeight(h, 2.5f, "Site_Hoarding_N"), "Site_Hoarding_N");
            return CityDresser.Mat("Site_Hoarding", new Color(0.82f, 0.9f, 0.86f), 0.3f, 0.15f, a, n);
        }

        // ------------------------------------------------------------------ 2026 / 2050
        public static string SetupEra()
        {
            var root = GameObject.Find("AMRA_2050").transform;
            var units = new List<Transform>();
            foreach (Transform g in root.Find("Blocks"))
                if (!g.name.StartsWith("BlockPlate")) foreach (Transform b in g) if (b.name.StartsWith("Building_")) units.Add(b);
            var lms = root.Find("Landmarks");
            foreach (Transform t in lms.Find("Landmark_BusinessDistrict")) if (t.name.StartsWith("Tower_")) units.Add(t);
            units.Add(lms.Find("Landmark_Mosque"));
            units.Add(lms.Find("Landmark_GovernmentCenter"));
            var dressed = root.Find("Dressed");
            units.Add(dressed.Find("Stadium"));
            // dynamic: clear static flags so they can move
            foreach (var u in units) foreach (var t in u.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var later = new List<GameObject>();
            foreach (var n in new[] { "Trees", "Bridges" }) { var t = dressed.Find(n); if (t) later.Add(t.gameObject); }
            var park = lms.Find("Landmark_CentralPark"); if (park) later.Add(park.gameObject);
            // in 2026 the plots are still raw desert: no paving, pocket parks or median hedges yet
            foreach (Transform g in root.Find("Blocks"))
            {
                if (g.name.StartsWith("BlockPlate") && g.name != "BlockPlate_2_1") later.Add(g.gameObject);
                else if (!g.name.StartsWith("BlockPlate")) foreach (Transform b in g) if (!b.name.StartsWith("Building_")) later.Add(b.gameObject);
            }
            var scape = dressed.Find("Streetscape");
            foreach (Transform t in scape) if (t.name.StartsWith("Sidewalk_BlockPlate") && t.name != "Sidewalk_BlockPlate_2_1") later.Add(t.gameObject);
            foreach (var n in new[] { "Park", "Government" }) { var t = root.Find("LampLights/" + n); if (t) later.Add(t.gameObject); }
            var hedges = scape.Find("Medians/Hedges"); if (hedges) later.Add(hedges.gameObject);
            foreach (var l in later) GameObjectUtility.SetStaticEditorFlags(l, 0);
            // 2026 cover: a raw desert slab over every plot and its sidewalk (the asphalt base runs underneath)
            var oldCover = root.Find("Era2026_Desert"); if (oldCover) Object.DestroyImmediate(oldCover.gameObject);
            var cover = new GameObject("Era2026_Desert"); cover.transform.SetParent(root, false);
            Material desertMat = null;
            foreach (var g in AssetDatabase.FindAssets("Site_Dirt t:Material")) { var mm = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (mm.name == "Site_Dirt") desertMat = mm; }
            foreach (var l in later)
            {
                if (!l.name.StartsWith("Sidewalk_BlockPlate")) continue;
                var r = l.GetComponent<Renderer>(); if (!r) continue;
                var b = r.bounds;
                var mb = new MB(1);
                float y = b.max.y + 0.02f, x0 = b.min.x, x1 = b.max.x, z0 = b.min.z, z1 = b.max.z;
                // a few soft undulations so it reads as ground, not a plane
                const int N = 12;
                int start = mb.v.Count;
                for (int j = 0; j <= N; j++)
                    for (int i = 0; i <= N; i++)
                    {
                        float x = Mathf.Lerp(x0, x1, i / (float)N), z = Mathf.Lerp(z0, z1, j / (float)N);
                        bool edge = i == 0 || j == 0 || i == N || j == N;
                        float h = edge ? 0f : 0.25f * Mathf.PerlinNoise(x * 0.05f + 3.1f, z * 0.05f + 7.7f);
                        mb.V(new Vector3(x, y + h, z), Vector3.up, new Vector2(x / 6f, z / 6f));
                    }
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                    {
                        int a = start + j * (N + 1) + i, bb = a + 1, c = a + N + 1, d = c + 1;
                        mb.t[0].Add(a); mb.t[0].Add(c); mb.t[0].Add(d);
                        mb.t[0].Add(a); mb.t[0].Add(d); mb.t[0].Add(bb);
                    }
                var mesh = mb.Build("Desert_" + l.name); mesh.RecalculateNormals(); mesh.RecalculateTangents();
                string mp = "Assets/Amra/Meshes/Site/Desert_" + l.name + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
                var go = new GameObject("Desert_" + l.name); go.transform.SetParent(cover.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = desertMat;
            }
            cover.SetActive(false);
            var veg = root.Find("Vegetation"); if (veg) later.Add(veg.gameObject);
            var crowd = Object.FindFirstObjectByType<Amra.StadiumCrowd>();

            var host = GameObject.Find("EraSwitch"); if (!host) host = new GameObject("EraSwitch");
            var es = host.GetComponent<Amra.EraSwitch>(); if (!es) es = host.AddComponent<Amra.EraSwitch>();
            es.units = units.ToArray(); es.later = later.ToArray(); es.earlier = new[] { cover };
            es.stadiumCrowd = crowd ? crowd.gameObject : null;
            es.site = Object.FindFirstObjectByType<Amra.ConstructionSite>();
            EditorUtility.SetDirty(es);
            string names = ""; foreach (var l in later) names += l.name + " ";
            return "era units " + units.Count + ", later " + later.Count + " [" + names + "]" + (crowd ? ", crowd linked" : "");
        }
    }
}
