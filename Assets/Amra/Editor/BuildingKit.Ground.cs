using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MB = Amra.EditorTools.CityDresser.MB;

namespace Amra.EditorTools
{
    /// <summary>
    /// The earth of the construction site: two sculpted terrains at 9 cm resolution (open excavation, and backfilled),
    /// textured with scanned CC0 soils (Poly Haven). Battered pit walls with bucket marks, a haul ramp, spoil heaps at the
    /// angle of repose, wheel and crawler ruts with tread imprints, and loose stones.
    /// </summary>
    public static partial class BuildingKit
    {
        const float GX0 = 16f, GX1 = 109f, GZ0 = -109f, GZ1 = -16f, GSize = 93f;
        const int GRes = 1025;
        const float GBase = SG - 5f, GHeight = 14f;
        const string ScanDir = "Assets/Amra/Textures/SiteScan";

        class Path { public Vector2[] pts; public float gauge, width, depth; public bool crawler; }
        class Ground { public float[,] h, rut, loose, damp, road; public List<Path> paths; public bool pit; }
        static Ground gPit, gFill;

        static float PN(float x, float z, float s) => Mathf.PerlinNoise(x * s + 131.7f, z * s + 57.3f);
        static float Fb(float x, float z, float s) => PN(x, z, s) * 0.55f + PN(x + 17f, z - 9f, s * 2.1f) * 0.28f + PN(x - 31f, z + 23f, s * 4.3f) * 0.17f;
        static float RectD(float x, float z, float x0, float x1, float z0, float z1)
        {
            float dx = Mathf.Max(x0 - x, 0f, x - x1), dz = Mathf.Max(z0 - z, 0f, z - z1);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
        static float SMax(float a, float b, float k) { float t = Mathf.Clamp01(0.5f + 0.5f * (a - b) / k); return Mathf.Lerp(b, a, t) + k * t * (1f - t); }

        /// <summary>Ground height at a world point.</summary>
        static float SoilY(Ground g, float x, float z)
        {
            float fx = Mathf.Clamp((x - GX0) / GSize * (GRes - 1), 0, GRes - 1.001f), fz = Mathf.Clamp((z - GZ0) / GSize * (GRes - 1), 0, GRes - 1.001f);
            int i = (int)fx, j = (int)fz; fx -= i; fz -= j;
            return Mathf.Lerp(Mathf.Lerp(g.h[j, i], g.h[j, i + 1], fx), Mathf.Lerp(g.h[j + 1, i], g.h[j + 1, i + 1], fx), fz);
        }

        static Vector2[] Smooth(params float[] c)
        {
            var p = new List<Vector2>(); for (int i = 0; i < c.Length; i += 2) p.Add(new Vector2(c[i], c[i + 1]));
            var o = new List<Vector2>();
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector2 a = p[Mathf.Max(0, i - 1)], b = p[i], d = p[i + 1], e = p[Mathf.Min(p.Count - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt((d - b).magnitude / 0.12f));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    o.Add(0.5f * (2f * b + (d - a) * t + (2f * a - 5f * b + 4f * d - e) * t2 + (3f * b - a - 3f * d + e) * t3));
                }
            }
            o.Add(p[p.Count - 1]);
            return o.ToArray();
        }

        static Ground Sculpt(bool pit)
        {
            var g = new Ground { pit = pit, h = new float[GRes, GRes], rut = new float[GRes, GRes], loose = new float[GRes, GRes], damp = new float[GRes, GRes], road = new float[GRes, GRes] };
            var P = g.paths = new List<Path>();
            System.Action<float, float, float, bool, Vector2[]> Add = (ga, w, d, cr, pts) => P.Add(new Path { gauge = ga, width = w, depth = d, crawler = cr, pts = pts });
            if (pit)
            {
                Add(2.0f, 0.56f, 0.085f, false, Smooth(32, -17, 30.5f, -24, 25.6f, -32, 25, -42, 25, -58, 28, -63.6f, 36, -64.5f, 50, -66, 64, -60, 72, -57));
                Add(2.0f, 0.56f, 0.07f, false, Smooth(33, -17, 32, -23, 26.2f, -31, 24.5f, -44, 24.8f, -60, 30, -65, 42, -70, 58, -76, 74, -72));
                Add(2.0f, 0.56f, 0.08f, false, Smooth(31.5f, -17, 36, -25, 46, -28, 60, -31, 76, -31, 88, -33, 91, -40, 90.5f, -52, 93, -64));
                Add(2.0f, 0.56f, 0.065f, false, Smooth(33.5f, -17, 38, -24, 50, -26, 66, -28.5f, 80, -29, 87, -27));
                Add(2.0f, 0.56f, 0.06f, false, Smooth(93, -64, 97, -80, 92, -92, 74, -96, 50, -95, 34, -93.5f));
                Add(2.4f, 0.6f, 0.055f, true, Smooth(40, -35, 52, -36, 66, -35, 80, -36.5f, 90, -44, 94, -56, 95, -70));
                Add(2.4f, 0.6f, 0.06f, true, Smooth(38, -76, 46, -70, 52, -60, 60, -54, 70, -52, 76, -58, 74, -68, 64, -74, 52, -77));
                Add(2.4f, 0.6f, 0.05f, true, Smooth(44, -52, 56, -50.5f, 68, -49, 78, -50));
            }
            else
            {
                Add(2.0f, 0.56f, 0.075f, false, Smooth(32, -17, 29, -25, 25, -36, 23, -56, 23.5f, -78, 28, -92, 46, -96, 70, -95.5f, 86, -92, 93, -80, 95, -60, 92, -42, 80, -34, 60, -31, 44, -28.5f, 34, -23, 31, -17));
                Add(2.0f, 0.56f, 0.06f, false, Smooth(33.5f, -17, 40, -25, 54, -27.5f, 70, -30, 86, -31.5f, 95, -37, 98, -52));
                Add(2.4f, 0.6f, 0.05f, true, Smooth(40, -36, 56, -37, 74, -37.5f, 88, -42, 91, -56, 90, -74, 86, -88));
            }
            // stamp the ruts: x = rut depth, y = squeezed-up berm
            var berm = new float[GRes, GRes]; float cell = GSize / (GRes - 1);
            foreach (var p in P)
                for (int k = 0; k < p.pts.Length; k++)
                {
                    if (k % 5 == 0)
                    {
                        Vector2 m = p.pts[k]; const float W = 3.4f;
                        for (int j = Mathf.Max(0, (int)((m.y - W - GZ0) / cell)); j <= Mathf.Min(GRes - 1, (int)((m.y + W - GZ0) / cell)); j++)
                            for (int i = Mathf.Max(0, (int)((m.x - W - GX0) / cell)); i <= Mathf.Min(GRes - 1, (int)((m.x + W - GX0) / cell)); i++)
                                g.road[j, i] = Mathf.Max(g.road[j, i], (p.crawler ? 0.6f : 1f) * (1f - CityDresser.SStep(1.1f, W, new Vector2(GX0 + i * cell - m.x, GZ0 + j * cell - m.y).magnitude)));
                    }
                    Vector2 t = (p.pts[Mathf.Min(k + 1, p.pts.Length - 1)] - p.pts[Mathf.Max(k - 1, 0)]).normalized, n = new Vector2(-t.y, t.x);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 c = p.pts[k] + n * (s * p.gauge * 0.5f);
                        float D = p.depth * 0.62f * (0.35f + 0.9f * PN(c.x, c.y, 0.35f)) * CityDresser.SStep(0f, 25f, Mathf.Min(k, p.pts.Length - 1 - k)), R = p.width * 0.5f + 0.4f;
                        int i0 = Mathf.Max(0, (int)((c.x - R - GX0) / cell)), i1 = Mathf.Min(GRes - 1, (int)((c.x + R - GX0) / cell) + 1);
                        int j0 = Mathf.Max(0, (int)((c.y - R - GZ0) / cell)), j1 = Mathf.Min(GRes - 1, (int)((c.y + R - GZ0) / cell) + 1);
                        for (int j = j0; j <= j1; j++)
                            for (int i = i0; i <= i1; i++)
                            {
                                float d = new Vector2(GX0 + i * cell - c.x, GZ0 + j * cell - c.y).magnitude;
                                g.rut[j, i] = Mathf.Max(g.rut[j, i], D * (1f - CityDresser.SStep(p.width * 0.5f - 0.1f, p.width * 0.5f + 0.08f, d)));
                                float q = (d - p.width * 0.5f - 0.13f) / 0.12f;
                                berm[j, i] = Mathf.Max(berm[j, i], D * 0.6f * Mathf.Exp(-q * q));
                            }
                    }
                }

            Vector3[] piles = pit
                ? new[] { new Vector3(98, -38, 4.1f), new Vector3(101.5f, -31.5f, 3.5f), new Vector3(96, -26.5f, 2.9f), new Vector3(103, -46, 2.7f), new Vector3(101, -54, 1.6f),
                          new Vector3(70, -23.4f, 1.2f), new Vector3(73.4f, -22.8f, 1.05f), new Vector3(76.9f, -23.5f, 1.25f), new Vector3(80.4f, -22.9f, 1.1f), new Vector3(105, -66, 1.3f) }
                : new[] { new Vector3(102, -30, 2.3f), new Vector3(104, -37, 1.7f), new Vector3(100.5f, -24, 1.5f), new Vector3(74, -22.5f, 1.0f) };

            float fy = SG - PitDepth;
            for (int j = 0; j < GRes; j++)
                for (int i = 0; i < GRes; i++)
                {
                    float x = GX0 + i * cell, z = GZ0 + j * cell;
                    float edge = CityDresser.SStep(0.2f, 3f, Mathf.Min(Mathf.Min(x - GX0, GX1 - x), Mathf.Min(z - GZ0, GZ1 - z)));
                    // graded pads stay level: cabins, toilets, crane base, storage, and the strip round the building
                    float pad = Mathf.Min(Mathf.Min(RectD(x, z, 41, 63, -22.5f, -17.5f), RectD(x, z, 97, 105, -105, -97)), Mathf.Min(RectD(x, z, 20, 29, -106, -90.5f), RectD(x, z, 86.5f, 94, -102.5f, -86)));
                    if (!pit) pad = Mathf.Min(pad, RectD(x, z, FX0 - 1.6f, FX1 + 1.6f, FZ0 - 1.6f, FZ1 + 3f));
                    float free = CityDresser.SStep(0f, 2.5f, pad);
                    float broad = (Fb(x, z, 0.09f) - 0.5f) * 0.34f, fine = (Fb(x, z, 1.4f) - 0.5f) * 0.05f + (PN(x, z, 4.6f) - 0.5f) * 0.022f;
                    float h = SG + (broad + fine) * free * edge;
                    float loose = 0f, damp = 0f;

                    foreach (var p in piles)
                    {
                        float dx = x - p.x, dz = z - p.y, d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d > p.z * 2.1f) continue;
                        // angle of repose about 35 deg, rounded crest, tipped lumps and slide gullies
                        float wob = (Fb(x + p.x, z, 0.3f) - 0.5f) * p.z * 0.62f + (Fb(x, z + p.y, 1.5f) - 0.5f) * 0.2f + (Fb(x, z, 5f) - 0.5f) * 0.09f;
                        float c = SG + p.z - 0.7f * (Mathf.Sqrt(d * d + p.z * p.z * 0.09f) - p.z * 0.3f) + wob;
                        float hh = SMax(h, c, 0.18f);
                        loose = Mathf.Max(loose, CityDresser.SStep(0.02f, 0.3f, hh - h));
                        h = hh;
                    }

                    if (pit)
                    {
                        // toe of the 1:1 batter lies 1.5 m outside the raft
                        float wander = (Fb(x, z, 0.28f) - 0.5f) * 0.9f;
                        float dPit = RectD(x, z, FX0 - PitToe, FX1 + PitToe, FZ0 - PitToe, FZ1 + PitToe);
                        // haul ramp 1:9 down the west side, with a landing that opens into the pit
                        float rz = Mathf.Lerp(SG, fy, Mathf.Clamp01((-34f - z) / 27f));
                        float dRamp = RectD(x, z, 22f, 28f, -67f, -30f), dLand = RectD(x, z, 25f, 36f, -67f, -61.5f);
                        float outside = dPit - PitDepth;
                        float rampNear = CityDresser.SStep(0f, 2f, Mathf.Min(dRamp, dLand) - 1f);
                        float bank = 0.55f * Mathf.Exp(-Mathf.Pow((outside - 1.7f) / 0.75f, 2f)) * (0.35f + 0.95f * PN(x, z, 0.4f)) * rampNear * free;
                        h += bank; loose = Mathf.Max(loose, Mathf.Clamp01(bank * 3f));
                        float slopeMask = CityDresser.SStep(0.1f, 0.7f, dPit);
                        // bucket teeth rake the face down the slope
                        bool ns = z > FZ1 + PitToe || z < FZ0 - PitToe; float along = ns ? x : z;
                        float teeth = (Mathf.PerlinNoise(along * 2.9f, 3.3f + Mathf.Floor(along / 1.3f) * 7.1f) - 0.5f) * 0.16f + (Mathf.Repeat(along + 0.25f * PN(x, z, 0.8f), 1.3f) < 0.12f ? -0.05f : 0f);
                        float floorN = (Fb(x, z, 0.12f) - 0.5f) * 0.09f + (Fb(x, z, 1.8f) - 0.5f) * 0.03f + (PN(x, z, 5f) - 0.5f) * 0.015f;
                        // keep the floor under the raft just below formation level
                        float under = RectD(x, z, FX0 - 0.6f, FX1 + 0.6f, FZ0 - 0.6f, FZ1 + 0.6f) < 0.01f ? 1f : 0f;
                        float hp = fy + Mathf.Lerp(floorN * (under > 0f ? 0.7f : 1f), 0f, slopeMask) + Mathf.Max(0f, dPit + wander * slopeMask) + teeth * slopeMask;
                        // slumped material at the toe
                        float inner = Mathf.Min(Mathf.Min(x - FX0 + PitToe, FX1 + PitToe - x), Mathf.Min(z - FZ0 + PitToe, FZ1 + PitToe - z)), toe = inner > 0f ? -inner : dPit;
                        hp += 0.38f * Mathf.Exp(-Mathf.Pow((toe - 0.25f) / 0.45f, 2f)) * Mathf.Clamp01(PN(x, z, 0.55f) * 2.2f - 0.75f) * rampNear;
                        float hr = Mathf.Min(rz + Mathf.Max(0f, dRamp * 1.05f + wander * 0.4f * CityDresser.SStep(0f, 1f, dRamp)), fy + Mathf.Max(0f, dLand * 1.05f)) + fine;
                        float cut = Mathf.Min(hp, hr);
                        float below = h - cut;
                        if (below > 0f)
                        {
                            damp = CityDresser.SStep(0.1f, 1.6f, below);
                            loose = Mathf.Max(loose * (1f - CityDresser.SStep(0f, 0.3f, below)), Mathf.Max(0f, slopeMask * rampNear) * 0.85f);
                        }
                        h = Mathf.Min(h, cut) - 0.06f * Mathf.Exp(-Mathf.Abs(below) * 5f);        // broken, rounded edge
                    }
                    else if (RectD(x, z, FX0 + 0.25f, FX1 - 0.25f, FZ0 + 0.25f, FZ1 - 0.25f) < 0.001f) h = SG - 0.45f;   // under the ground slab

                    float r = g.rut[j, i] * CityDresser.SStep(0f, 0.6f, Mathf.Min(Mathf.Min(x - GX0, GX1 - x), Mathf.Min(z - GZ0, GZ1 - z)));
                    h += berm[j, i] * edge * (1f - Mathf.Clamp01(r / 0.03f)) - r;
                    g.h[j, i] = h; g.loose[j, i] = loose; g.damp[j, i] = damp;
                }
            return g;
        }

        static TerrainLayer ScanLayer(string scan, float size, Color target, float bump, float smooth)
        {
            // the source maps are only read once, to pack the mask; afterwards they go back to small and compressed (4 GB graphics cards)
            string mp = ScanDir + "/" + scan + "_Mask.png"; bool pack = !System.IO.File.Exists(mp);
            foreach (var k in new[] { "Diffuse", "nor_gl", "arm", "Displacement" })
            {
                string p = ScanDir + "/" + scan + "_" + k + ".jpg";
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                bool nrm = k == "nor_gl", raw = k == "arm" || k == "Displacement", dirty = false;
                if (nrm && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (raw && (ti.sRGBTexture || ti.isReadable != pack)) { ti.sRGBTexture = false; ti.isReadable = pack; ti.maxTextureSize = pack ? 2048 : 256; ti.textureCompression = pack ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed; dirty = true; }
                if (ti.anisoLevel != 8) { ti.anisoLevel = 8; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            // Unity terrain mask: R metallic, G occlusion, B height, A smoothness
            if (pack)
            {
                var arm = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanDir + "/" + scan + "_arm.jpg").GetPixels32();
                var dt = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanDir + "/" + scan + "_Displacement.jpg"); var dp = dt.GetPixels32();
                int lo = 255, hi = 0; foreach (var c in dp) { if (c.r < lo) lo = c.r; if (c.r > hi) hi = c.r; }
                for (int i = 0; i < arm.Length; i++) arm[i] = new Color32(0, arm[i].r, (byte)((dp[i].r - lo) * 255 / Mathf.Max(1, hi - lo)), (byte)(255 - arm[i].g));
                var m = new Texture2D(dt.width, dt.height, TextureFormat.RGBA32, false, true); m.SetPixels32(arm);
                System.IO.File.WriteAllBytes(mp, m.EncodeToPNG()); Object.DestroyImmediate(m);
                AssetDatabase.ImportAsset(mp);
                var ti = (TextureImporter)AssetImporter.GetAtPath(mp); ti.sRGBTexture = false; ti.alphaIsTransparency = false; ti.anisoLevel = 8; ti.SaveAndReimport();
            }
            var probe = new Texture2D(2, 2); probe.LoadImage(System.IO.File.ReadAllBytes(ScanDir + "/" + scan + "_Diffuse.jpg"));
            var pp = probe.GetPixels32(); Object.DestroyImmediate(probe); Color sum = Color.black; int cnt = 0;
            for (int i = 0; i < pp.Length; i += 997) { sum += ((Color)pp[i]).linear; cnt++; }
            var tl = target.linear; var tint = new Vector3(tl.r / (sum.r / cnt), tl.g / (sum.g / cnt), tl.b / (sum.b / cnt));
            string lp = SiteMeshDir + "/Layer_" + scan + ".terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(lp);
            if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, lp); }
            l.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanDir + "/" + scan + "_Diffuse.jpg");
            l.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanDir + "/" + scan + "_nor_gl.jpg");
            l.maskMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(mp);
            l.tileSize = Vector2.one * size; l.normalScale = bump;
            l.diffuseRemapMin = Vector4.zero; l.diffuseRemapMax = new Vector4(tint.x, tint.y, tint.z, 1f);
            l.maskMapRemapMin = Vector4.zero; l.maskMapRemapMax = new Vector4(0f, 1f, 1f, smooth);
            EditorUtility.SetDirty(l);
            return l;
        }

        static TerrainData GroundData(Ground g, string name)
        {
            string path = SiteMeshDir + "/" + name + ".asset";
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if (!td) { td = new TerrainData(); AssetDatabase.CreateAsset(td, path); }
            td.heightmapResolution = GRes; td.size = new Vector3(GSize, GHeight, GSize);
            td.alphamapResolution = 1024; td.baseMapResolution = 1024;
            td.terrainLayers = new[]
            {
                ScanLayer("dry_ground_rocks", 4f, new Color(0.56f, 0.49f, 0.405f), 1.1f, 0.6f),
                ScanLayer("sandy_gravel_02", 2.53f, new Color(0.63f, 0.56f, 0.465f), 1f, 0.6f),
                ScanLayer("brown_mud_dry", 1.9f, new Color(0.55f, 0.465f, 0.37f), 1.3f, 0.6f),
                ScanLayer("dirt_aerial_02", 17f, new Color(0.50f, 0.43f, 0.35f), 1f, 0.7f),
            };
            var hm = new float[GRes, GRes];
            for (int j = 0; j < GRes; j++) for (int i = 0; i < GRes; i++) hm[j, i] = Mathf.Clamp01((g.h[j, i] - GBase) / GHeight);
            td.SetHeights(0, 0, hm);
            var a = new float[1024, 1024, 4];
            for (int j = 0; j < 1024; j++)
                for (int i = 0; i < 1024; i++)
                {
                    float x = GX0 + (i + 0.5f) / 1024f * GSize, z = GZ0 + (j + 0.5f) / 1024f * GSize;
                    float n1 = Fb(x, z, 0.12f), n2 = Fb(x + 40f, z, 0.7f), r = Mathf.Clamp01(g.rut[j, i] / 0.035f), lo = g.loose[j, i], dm = g.damp[j, i];
                    float haul = Mathf.Clamp01(g.road[j, i] * (0.45f + 0.8f * n2) + r * 0.25f);
                    float w2 = Mathf.Max(lo, CityDresser.SStep(0.56f, 0.7f, n2) * 0.55f);                          // fresh, lumpy spoil
                    float w1 = Mathf.Max(haul, CityDresser.SStep(0.52f, 0.68f, n1) * 0.7f);                           // fine compacted sand
                    float w3 = Mathf.Max(dm * (0.55f + 0.45f * n1), CityDresser.SStep(0.5f, 0.35f, n1) * 0.5f) * (1f - lo * 0.8f);   // stained, tracked floor
                    w1 *= 1f - lo * 0.7f;
                    float w0 = Mathf.Max(0.05f, 1f - Mathf.Max(w1, Mathf.Max(w2, w3)));
                    float s = w0 + w1 + w2 + w3;
                    a[j, i, 0] = w0 / s; a[j, i, 1] = w1 / s; a[j, i, 2] = w2 / s; a[j, i, 3] = w3 / s;
                }
            td.SetAlphamaps(0, 0, a);
            EditorUtility.SetDirty(td);
            return td;
        }

        static void PlaceGround(Transform parent, TerrainData td)
        {
            var go = Terrain.CreateTerrainGameObject(td); go.name = "Ground";
            go.transform.SetParent(parent, false); go.transform.position = new Vector3(GX0, GBase, GZ0);
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            string mp = SiteMeshDir + "/Site_Terrain.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetFloat("_EnableHeightBlend", 1f); m.EnableKeyword("_TERRAIN_BLEND_HEIGHT"); m.SetFloat("_HeightTransition", 0.22f);
            m.SetFloat("_EnableInstancedPerPixelNormal", 1f); m.EnableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");
            EditorUtility.SetDirty(m);
            var t = go.GetComponent<Terrain>();
            t.materialTemplate = m; t.drawInstanced = true; t.heightmapPixelError = 2f; t.basemapDistance = 400f;
            t.shadowCastingMode = ShadowCastingMode.TwoSided; t.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes; t.allowAutoConnect = false;
        }

        // ------------------------------------------------------------------ tread imprints
        static Material TreadMaterial(bool crawler)
        {
            const int W = 256, H = 512;                      // across the tread x 1.2 m along it
            string nm = crawler ? "Site_TreadCrawler" : "Site_TreadTyre";
            var h = new float[H, H]; var px = new Color[H * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < H; x++)
                {
                    float u = x / (float)H, v = y / (float)H * 1.2f, lug;
                    if (crawler) { float q = Mathf.Repeat(v, 0.2f) / 0.2f; lug = CityDresser.SStep(0.08f, 0.14f, q) * (1f - CityDresser.SStep(0.26f, 0.34f, q)); }
                    else
                    {
                        float side = Mathf.Abs(u - 0.5f) * 2f; float q = Mathf.Repeat(v + (u < 0.5f ? 0f : 0.075f) + side * 0.1f, 0.15f) / 0.15f;
                        lug = CityDresser.SStep(0.1f, 0.18f, q) * (1f - CityDresser.SStep(0.5f, 0.6f, q)) * CityDresser.SStep(0.06f, 0.14f, side);
                    }
                    float wear = CityDresser.Fbm(x / 64f, y / 64f, 8, 4, crawler ? 311 : 312);
                    lug *= CityDresser.SStep(0.28f, 0.55f, wear);
                    float edge = CityDresser.SStep(0f, 0.13f, u) * CityDresser.SStep(0f, 0.13f, 1f - u);
                    h[x, y] = -lug * edge;
                    float c = Mathf.Lerp(0.5f, 0.4f, lug) * (0.88f + 0.24f * wear);
                    px[y * H + x] = new Color(c, c * 0.83f, c * 0.67f, edge * Mathf.Lerp(0.12f, 0.6f, lug) * CityDresser.SStep(0.2f, 0.45f, wear));
                }
            var a = Tex(H, H, false, nm); a.SetPixels(px); a.Apply(true); a.wrapMode = TextureWrapMode.Repeat; a = CityDresser.SaveTex(a, nm);
            var n = CityDresser.SaveTex(CityDresser.NormalFromHeight(h, 5f, nm + "_N"), nm + "_N");
            var m = CityDresser.Mat(nm, new Color(0.92f, 0.92f, 0.92f), 0.08f, 0f, a, n);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 2900;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Treads(Transform parent, Ground g, string meshName)
        {
            var mb = new MB(2);
            foreach (var p in g.paths)
                for (int s = -1; s <= 1; s += 2)
                {
                    float len = 0f; int prev = -1; Vector2 last = p.pts[0];
                    for (int k = 0; k < p.pts.Length; k += 2)
                    {
                        Vector2 t = (p.pts[Mathf.Min(k + 1, p.pts.Length - 1)] - p.pts[Mathf.Max(k - 1, 0)]).normalized, n = new Vector2(-t.y, t.x), c = p.pts[k] + n * (s * p.gauge * 0.5f);
                        len += (c - last).magnitude; last = c;
                        int row = -1;
                        for (int q = 0; q <= 4; q++)
                        {
                            float o = (q / 4f - 0.5f) * (p.width - 0.02f); Vector2 w = c + n * o; float e = 0.12f;
                            float y = SoilY(g, w.x, w.y);
                            var nn = new Vector3(SoilY(g, w.x - e, w.y) - SoilY(g, w.x + e, w.y), 2f * e, SoilY(g, w.x, w.y - e) - SoilY(g, w.x, w.y + e)).normalized;
                            int id = mb.V(new Vector3(w.x, y + 0.018f, w.y), nn, new Vector2(q / 4f, len / 1.2f)); if (q == 0) row = id;
                        }
                        if (prev >= 0) for (int q = 0; q < 4; q++) mb.Quad(p.crawler ? 1 : 0, prev + q, row + q, row + q + 1, prev + q + 1);
                        prev = row;
                    }
                }
            var go = MakeGO(parent, "Treads", mb, new[] { TreadMaterial(false), TreadMaterial(true) }, meshName, false);
            go.GetComponent<MeshFilter>().sharedMesh.RecalculateTangents();
        }

        // ------------------------------------------------------------------ loose stones and clods
        static void Stones(Transform parent, Ground g, string meshName, int count, int seed)
        {
            // icosphere (80 faces)
            float f = 1.618034f;
            var bv = new List<Vector3> { new Vector3(-1, f, 0), new Vector3(1, f, 0), new Vector3(-1, -f, 0), new Vector3(1, -f, 0), new Vector3(0, -1, f), new Vector3(0, 1, f), new Vector3(0, -1, -f), new Vector3(0, 1, -f), new Vector3(f, 0, -1), new Vector3(f, 0, 1), new Vector3(-f, 0, -1), new Vector3(-f, 0, 1) };
            for (int i = 0; i < bv.Count; i++) bv[i] = bv[i].normalized;
            int[] bt = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var tri = new List<int>(); var mid = new Dictionary<long, int>();
            System.Func<int, int, int> Mid = (a, b) => { long key = a < b ? ((long)a << 20) | (uint)b : ((long)b << 20) | (uint)a; if (!mid.TryGetValue(key, out int m)) { m = bv.Count; bv.Add(((bv[a] + bv[b]) * 0.5f).normalized); mid[key] = m; } return m; };
            for (int i = 0; i < bt.Length; i += 3) { int a = bt[i], b = bt[i + 1], c = bt[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a); tri.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }); }
            var rnd = new System.Random(seed); System.Func<float> R = () => (float)rnd.NextDouble();
            var mb = new MB(2); int placed = 0, tries = 0; float cell = GSize / (GRes - 1);
            while (placed < count && tries++ < count * 60)
            {
                float x = GX0 + 1f + R() * (GSize - 2f), z = GZ0 + 1f + R() * (GSize - 2f);
                int i = (int)((x - GX0) / cell), j = (int)((z - GZ0) / cell);
                if (g.rut[j, i] > 0.012f) continue;
                if (!g.pit && RectD(x, z, FX0 - 1.8f, FX1 + 1.8f, FZ0 - 1.8f, FZ1 + 1.8f) < 0.01f) continue;
                if (g.pit && RectD(x, z, FX0 - 0.8f, FX1 + 0.8f, FZ0 - 0.8f, FZ1 + 0.8f) < 0.01f && R() > 0.12f) continue;
                float lo = g.loose[j, i];
                if (R() > 0.12f + 0.88f * lo) continue;
                float sz = 0.025f + 0.15f * Mathf.Pow(R(), 4.5f) + (lo > 0.4f && R() > 0.93f ? 0.1f : 0f);
                var sc = new Vector3(sz * (0.8f + 0.7f * R()), sz * (0.55f + 0.4f * R()), sz * (0.8f + 0.7f * R())); var q = Quaternion.Euler(R() * 50 - 25, R() * 360, R() * 50 - 25);
                float y = SoilY(g, x, z) + sc.y * 0.25f; float ox = R() * 90f; int start = mb.v.Count; bool lime = R() > 0.62f;
                var pv = new Vector3[bv.Count];
                for (int k = 0; k < bv.Count; k++) { var b = bv[k]; float d = 0.6f + 0.85f * Mathf.PerlinNoise(b.x * 1.7f + ox, b.y * 1.7f + b.z * 1.5f + 9f); pv[k] = Vector3.Scale(b * d, sc); }
                for (int k = 0; k < tri.Count; k += 3)
                {
                    // flat facets, like broken rock
                    Vector3 a = q * pv[tri[k]], b = q * pv[tri[k + 1]], c = q * pv[tri[k + 2]], nn = Vector3.Cross(b - a, c - a).normalized;
                    Vector3 sm = (a + b + c).normalized; if (Vector3.Dot(nn, sm) < 0f) { var sw = b; b = c; c = sw; nn = -nn; } nn = (nn + sm * 0.25f).normalized; var o = new Vector3(x, y, z);
                    System.Func<Vector3, Vector2> U = p => new Vector2(p.x + p.y * 0.6f + ox, p.z - p.y * 0.5f) * 1.4f;
                    mb.Tri(lime ? 1 : 0, mb.V(o + a, nn, U(a)), mb.V(o + b, nn, U(b)), mb.V(o + c, nn, U(c)));
                }
                placed++;
            }
            var dry = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanDir + "/sandy_gravel_02_Diffuse.jpg");
            var k0 = AssetDatabase.LoadAssetAtPath<TerrainLayer>(SiteMeshDir + "/Layer_sandy_gravel_02.terrainlayer").diffuseRemapMax;   // same correction as the ground
            System.Func<float, Color> Tint = m => { var c = new Color(k0.x * m, k0.y * m, k0.z * m, 1f).gamma; c.a = 1f; return c; };
            var mats = new[] { CityDresser.Mat("Site_Clod", Tint(0.72f), 0.08f, 0f, dry), CityDresser.Mat("Site_LimeStone", Tint(1.15f), 0.15f, 0f, dry) };
            MakeGO(parent, "Stones", mb, mats, meshName);
        }

        /// <summary>Sculpts both grounds and puts them under the four working phases.</summary>
        static string BuildGround(GameObject[] roots)
        {
            var tdP = GroundData(gPit, "GroundPit"); var tdF = GroundData(gFill, "GroundFilled");
            for (int i = 0; i < 4; i++) PlaceGround(roots[i].transform, i < 2 ? tdP : tdF);
            for (int i = 0; i < 4; i++) { Treads(roots[i].transform, i < 2 ? gPit : gFill, i < 2 ? "TreadsPit" : "TreadsFilled"); Stones(roots[i].transform, i < 2 ? gPit : gFill, i < 2 ? "StonesPit" : "StonesFilled", i < 2 ? 2600 : 1300, i < 2 ? 5 : 6); }
            return "ground ok";
        }

        /// <summary>Resculpts the ground only (heights, soils, treads, stones) in the existing scene.</summary>
        public static string RebuildGround()
        {
            var cs = Object.FindFirstObjectByType<Amra.ConstructionSite>(); var roots = new GameObject[4];
            for (int i = 0; i < 4; i++) { roots[i] = cs.phases[i].root; foreach (var n in new[] { "Ground", "Treads", "Stones" }) { var o = roots[i].transform.Find(n); if (o) Object.DestroyImmediate(o.gameObject); } }
            gPit = Sculpt(true); gFill = Sculpt(false);
            return BuildGround(roots);
        }

        /// <summary>The flat city colliders must not bridge the open pit: replace each by a frame around the site.</summary>
        static void OpenCollider(Transform host, GameObject go)
        {
            if (!go) return;
            var mc = go.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            var bc = go.GetComponent<BoxCollider>(); if (!bc) return;
            var M = go.transform.localToWorldMatrix; Vector3 a = M.MultiplyPoint3x4(bc.center - bc.size * 0.5f), b = M.MultiplyPoint3x4(bc.center + bc.size * 0.5f), lo = Vector3.Min(a, b), hi = Vector3.Max(a, b);
            bc.enabled = false;
            System.Action<float, float, float, float> F = (x0, x1, z0, z1) =>
            {
                if (x1 - x0 < 0.01f || z1 - z0 < 0.01f) return;
                var c = host.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3((x0 + x1) / 2, (lo.y + hi.y) / 2, (z0 + z1) / 2); c.size = new Vector3(x1 - x0, hi.y - lo.y, z1 - z0);
            };
            F(lo.x, hi.x, lo.z, GZ0); F(lo.x, hi.x, GZ1, hi.z); F(lo.x, GX0, GZ0, GZ1); F(GX1, hi.x, GZ0, GZ1);
        }
    }
}
