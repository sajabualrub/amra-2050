using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MB = Amra.EditorTools.CityDresser.MB;

namespace Amra.EditorTools
{
    /// <summary>Puts the real machines and the crew on the construction site and connects them to SiteWork (key C).</summary>
    public static partial class BuildingKit
    {
        const string SiteFx = "Assets/Amra/Site/Materials";

        static Material Puff(string name, Color c)
        {
            string p = SiteFx + "/" + name + ".mat", tp = SiteFx + "/DustPuff.png";
            if (!AssetDatabase.IsValidFolder(SiteFx)) AssetDatabase.CreateFolder("Assets/Amra/Site", "Materials");
            if (!AssetDatabase.LoadAssetAtPath<Texture2D>(tp))
            {
                const int S = 128; var t = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color[S * S];
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float d = new Vector2(x - 63.5f, y - 63.5f).magnitude / 63.5f, n = CityDresser.Fbm(x / 128f, y / 128f, 4, 5, 77); px[y * S + x] = new Color(1, 1, 1, Mathf.Clamp01(1.25f * Mathf.Pow(Mathf.Clamp01(1f - d), 1.3f) * CityDresser.SStep(0.25f, 0.75f, n + 0.25f * (1f - d)))); }
                t.SetPixels(px); System.IO.File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(tp); var ti = (TextureImporter)AssetImporter.GetAtPath(tp); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")); AssetDatabase.CreateAsset(m, p); }
            Transparent(m); m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); m.SetColor("_BaseColor", c); m.SetFloat("_SpecularHighlights", 0f); EditorUtility.SetDirty(m); return m;
        }

        static ParticleSystem Fx(Transform parent, string name, Vector3 local, Material mat, bool dust, Vector3 box)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = local; var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.playOnAwake = true; m.loop = true; m.scalingMode = ParticleSystemScalingMode.Local; m.maxParticles = dust ? 120 : 260; m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startLifetime = dust ? new ParticleSystem.MinMaxCurve(1.6f, 3.2f) : new ParticleSystem.MinMaxCurve(0.7f, 1.1f); m.startSpeed = dust ? new ParticleSystem.MinMaxCurve(0.2f, 0.8f) : new ParticleSystem.MinMaxCurve(0f, 0.6f);
            m.startSize = dust ? new ParticleSystem.MinMaxCurve(0.7f, 1.6f) : new ParticleSystem.MinMaxCurve(0.1f, 0.42f); m.gravityModifier = dust ? -0.012f : 1f;
            var e = ps.emission; e.rateOverTime = 1f; e.rateOverTimeMultiplier = 0f; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = box; s.rotation = dust ? new Vector3(-90, 0, 0) : new Vector3(90, 0, 0);
            var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, dust ? new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.18f), new GradientAlphaKey(0, 1) } : new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) }); c.color = g;
            if (dust) { var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.4f)); }
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.sortingFudge = dust ? 0 : -1; return ps;
        }

        static Amra.Machine PutMachine(Transform parent, string prefab, string name, Material[] SM, Mesh soil, Material dust, Material clod)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amra/Site/Prefabs/" + prefab + ".prefab"), parent); go.name = name; var m = go.GetComponent<Amra.Machine>();
            Transform Load(Transform p, Vector3 l, Vector3 s) { var o = new GameObject("Soil"); o.transform.SetParent(p, false); o.transform.localPosition = l; o.transform.localScale = s; o.AddComponent<MeshFilter>().sharedMesh = soil; o.AddComponent<MeshRenderer>().sharedMaterial = SM[D_DIRT]; o.SetActive(false); return o.transform; }
            m.dust = Fx(go.transform, "Dust", new Vector3(0, 0.25f, m.kind == Amra.MachineKind.Bulldozer ? 2.2f : -1.6f), dust, true, new Vector3(2.4f, 2.6f, 0.2f));
            if (m.bed) { m.bedLoad = Load(m.bed, new Vector3(0, 0.42f, 2.25f), new Vector3(1.12f, 1.75f, 2.35f)); m.spill = Fx(m.bed, "Spill", new Vector3(0, 0.35f, -0.45f), clod, false, new Vector3(1.9f, 0.3f, 0.5f)); }
            if (m.bucket) { m.bucketLoad = Load(m.bucket, new Vector3(0, -0.75f, -0.35f), new Vector3(0.55f, 0.75f, 0.45f)); m.spill = Fx(m.bucket, "Spill", new Vector3(0, -0.9f, -0.2f), clod, false, new Vector3(0.9f, 0.6f, 0.4f)); }
            if (m.shovel) { bool big = m.kind == Amra.MachineKind.Loader; m.bucketLoad = Load(m.shovel, new Vector3(0, big ? -0.55f : -0.2f, big ? 0.95f : 0.45f), big ? new Vector3(1.35f, 1.2f, 0.75f) : new Vector3(1.0f, 0.75f, 0.42f)); m.spill = Fx(m.shovel, "Spill", new Vector3(0, -0.2f, big ? 1.5f : 0.8f), clod, false, new Vector3(big ? 2.4f : 1.8f, 0.3f, 0.4f)); }
            return m;
        }

        /// <summary>Boom, hopper and outriggers of the concrete pump, on the same truck as the mixers.</summary>
        static void DressPump(Amra.Machine pump, Material[] SM)
        {
            var M = Matrix4x4.identity; var mb = NewMB(); LB(mb, D_WHITE, M, new Vector3(0, 1.45f, -1.95f), new Vector3(2.1f, 0.75f, 3.3f)); LB(mb, D_STEEL, M, new Vector3(0, 1.35f, -4.0f), new Vector3(1.5f, 0.7f, 0.8f)); LB(mb, D_SAFETY, M, new Vector3(0, 1.72f, -4.0f), new Vector3(1.7f, 0.08f, 1.0f));
            foreach (var z in new[] { 0.35f, -3.3f }) for (int s = -1; s <= 1; s += 2) { LOBox(mb, D_WHITE, M, new Vector3(s * 0.9f, 1.15f, z), new Vector3(s * 3.0f, 1.15f, z + 0.5f * Mathf.Sign(z)), 0.26f, 0.26f); LB(mb, D_STEEL, M, new Vector3(s * 3.0f, 0.68f, z + 0.5f * Mathf.Sign(z)), new Vector3(0.18f, 1.0f, 0.18f)); LB(mb, D_BOARD, M, new Vector3(s * 3.0f, 0.1f, z + 0.5f * Mathf.Sign(z)), new Vector3(0.8f, 0.1f, 0.8f)); }
            MakeGO(pump.transform, "PumpBody", mb, SM, "PumpBody"); Vector3 t0 = new Vector3(0, 2.75f, -0.35f), target = new Vector3(26.5f, -1.7f, -5f) - t0; mb = NewMB();
            mb.Tube(D_WHITE, new List<Vector3> { Vector3.down * 1.4f, Vector3.zero }, new List<float> { 0.5f, 0.5f }, 14, 1f); Vector3 flat = new Vector3(target.x, 0, target.z); float dist = flat.magnitude; flat /= dist;
            Vector3 j1 = flat * (dist * 0.25f) + Vector3.up * 11f, j2 = flat * (dist * 0.62f) + Vector3.up * 12.5f, j3 = target + Vector3.up * 6f, j4 = target + Vector3.up * 1.2f;
            OBox(mb, D_WHITE, Vector3.zero, j1, 0.45f, 0.55f); OBox(mb, D_WHITE, j1, j2, 0.4f, 0.48f); OBox(mb, D_WHITE, j2, j3, 0.32f, 0.38f); foreach (var p in new[] { j1, j2, j3 }) mb.Box(D_STEEL, p, new Vector3(0.6f, 0.6f, 0.6f), Quaternion.LookRotation(flat), 1f);
            Bar(mb, D_STEEL, Vector3.up * 0.4f, j1 + Vector3.up * 0.35f, 0.07f); Bar(mb, D_STEEL, j1 + Vector3.up * 0.35f, j2 + Vector3.up * 0.3f, 0.07f); Bar(mb, D_STEEL, j2 + Vector3.up * 0.3f, j3 + Vector3.up * 0.25f, 0.07f);
            mb.Tube(D_RUBBER, new List<Vector3> { j3, Vector3.Lerp(j3, j4, 0.5f) + flat * 0.3f, j4 }, new List<float> { 0.07f, 0.065f, 0.065f }, 8, 1f, false);
            var boom = MakeGO(pump.transform, "PumpBoom", mb, SM, "PumpBoom"); boom.transform.localPosition = t0; pump.swing = boom.transform;
        }

        // ------------------------------------------------------------------ crew
        static Mesh vestMesh, hairMesh, helmetMesh, legMesh; static string crewLog; static Vector3 helmetPos;

        static bool Trunk(string b) { b = b.ToLower(); return b.Contains("hips") || b.Contains("spine") || b.Contains("neck"); }

        /// <summary>Cuts a safety vest out of the character's own shirt, trims the hair under the helmet and builds the helmet to fit the head.</summary>
        static void CrewMeshes(GameObject av)
        {
            SkinnedMeshRenderer S(string n) => av.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == n);
            Vector3[] World(SkinnedMeshRenderer r) { var t = new Mesh(); r.BakeMesh(t, false); var M = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one); var v = t.vertices.Select(q => M.MultiplyPoint3x4(q)).ToArray(); Object.DestroyImmediate(t); return v; }
            Mesh Keep(Mesh src, string name, System.Func<int, bool> ok, System.Func<int, Vector3> pos, System.Func<int, Vector2> uv)
            {
                var m = Object.Instantiate(src); m.name = name; var all = new List<int>(); for (int s = 0; s < src.subMeshCount; s++) all.AddRange(src.GetTriangles(s)); var keep = new List<int>(); for (int i = 0; i < all.Count; i += 3) if (ok(all[i]) && ok(all[i + 1]) && ok(all[i + 2])) { keep.Add(all[i]); keep.Add(all[i + 1]); keep.Add(all[i + 2]); }
                if (pos != null) { var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] = pos(i); m.vertices = v; } if (uv != null) m.uv = Enumerable.Range(0, m.vertexCount).Select(uv).ToArray(); m.ClearBlendShapes(); m.subMeshCount = 1; m.SetTriangles(keep, 0); if (uv != null) m.RecalculateTangents();
                string kp = SiteMeshDir + "/" + name + ".asset"; AssetDatabase.DeleteAsset(kp); AssetDatabase.CreateAsset(m, kp); return m;      // written afresh: overwriting a skinned mesh in place scrambles its bone weights
            }
            var top = S("Tops"); var tm = top.sharedMesh; var tw = World(top); var bw = tm.boneWeights; var bones = top.bones.Select(b => Trunk(b.name)).ToArray(); float Tr(int i) { var w = bw[i]; return (bones[w.boneIndex0] ? w.weight0 : 0) + (bones[w.boneIndex1] ? w.weight1 : 0) + (bones[w.boneIndex2] ? w.weight2 : 0) + (bones[w.boneIndex3] ? w.weight3 : 0); }
            float y0 = 9, y1 = -9; for (int i = 0; i < tw.Length; i++) if (Tr(i) > 0.6f) { y0 = Mathf.Min(y0, tw[i].y); y1 = Mathf.Max(y1, tw[i].y); }
            var tv = tm.vertices; var tn = tm.normals; float unit = top.transform.lossyScale.x; Vector3 c = av.transform.position;
            vestMesh = Keep(tm, "CrewVest", i => Tr(i) > 0.35f && tw[i].y < y1 - 0.05f, i => tv[i] + tn[i] * (0.014f / unit), i => new Vector2(Mathf.Atan2(tw[i].x - c.x, tw[i].z - c.z) / 6.2832f + 0.5f, Mathf.InverseLerp(y0, y1, tw[i].y)));
            var body = S("Body"); var bwd = World(body); float topY = bwd.Max(p => p.y); var hs = bwd.Where(p => p.y > topY - 0.10f).ToArray(); float hx0 = hs.Min(p => p.x), hx1 = hs.Max(p => p.x), hz0 = hs.Min(p => p.z), hz1 = hs.Max(p => p.z);
            // long work trousers over the bare legs: the character's own shins and thighs, one size wider, straight down to the boots
            var lb = body.sharedMesh.boneWeights; var leg = body.bones.Select(b => { var q = b.name.ToLower(); return q.Contains("leg"); }).ToArray(); var bv = body.sharedMesh.vertices; var bn = body.sharedMesh.normals; float bu = body.transform.lossyScale.x, ground = av.transform.position.y;
            float Lg(int i) { var w = lb[i]; return (leg[w.boneIndex0] ? w.weight0 : 0) + (leg[w.boneIndex1] ? w.weight1 : 0) + (leg[w.boneIndex2] ? w.weight2 : 0) + (leg[w.boneIndex3] ? w.weight3 : 0); }
            legMesh = Keep(body.sharedMesh, "CrewTrousers", i => Lg(i) > 0.45f && bwd[i].y - ground > 0.07f, i => bv[i] + bn[i] * (Mathf.Lerp(0.034f, 0.016f, Mathf.InverseLerp(0.1f, 0.5f, bwd[i].y - ground)) / bu), i => new Vector2(Mathf.Atan2(bn[i].x, bn[i].z) / 6.2832f + 0.5f, bwd[i].y - ground) * 1.6f);
            crewLog = "head top " + topY.ToString("0.00") + " trousers " + legMesh.triangles.Length / 3 + " vest " + vestMesh.triangles.Length / 3;
            float brim = topY - 0.075f; var hair = S("Hair"); var hw = World(hair); hairMesh = Keep(hair.sharedMesh, "CrewHair", i => hw[i].y < brim + 0.012f, null, null);
            // helmet: ribbed dome, narrow gutter, front peak
            Vector3 hc = new Vector3((hx0 + hx1) / 2, brim, (hz0 + hz1) / 2); float rx = (hx1 - hx0) / 2 + 0.030f, rz = (hz1 - hz0) / 2 + 0.030f, ry = topY - brim + 0.045f; const int SEG = 48, R = 14; var V = new List<Vector3>(); var T = new List<int>();
            for (int j = 0; j <= R; j++) for (int i = 0; i <= SEG; i++) { float a = i * 2 * Mathf.PI / SEG, f = j / (float)R * Mathf.PI / 2, sx = Mathf.Sin(a) * Mathf.Cos(f), cz = Mathf.Cos(a) * Mathf.Cos(f); float rib = 0.007f * Mathf.Max(0, 1 - Mathf.Abs(sx * rx) / 0.016f) * Mathf.Sin(f) + 0.004f * Mathf.Max(0, 1 - Mathf.Abs(Mathf.Abs(sx * rx) - 0.045f) / 0.010f) * Mathf.Sin(f); V.Add(new Vector3(sx * rx, Mathf.Pow(Mathf.Sin(f), 0.86f) * ry + rib, cz * rz)); }
            void Grid(int o, int rows) { for (int j = 0; j < rows; j++) for (int i = 0; i < SEG; i++) { int a = o + j * (SEG + 1) + i, b = a + 1, d = a + SEG + 1, e = d + 1; T.AddRange(new[] { a, b, d, b, e, d }); } }
            Grid(0, R); int o2 = V.Count; for (int j = 0; j <= 3; j++) for (int i = 0; i <= SEG; i++) { float a = i * 2 * Mathf.PI / SEG, peak = Mathf.Pow(Mathf.Max(0, Mathf.Cos(a)), 1.6f) * 0.042f + 0.012f, k = j == 0 || j == 3 ? 0 : 1; V.Add(new Vector3(Mathf.Sin(a) * (rx + peak * k), j == 0 ? 0.004f : j == 1 ? -0.004f - peak * 0.18f : j == 2 ? -0.009f - peak * 0.18f : -0.006f, Mathf.Cos(a) * (rz + peak * k))); }
            Grid(o2, 3); var hm = new Mesh { name = "CrewHelmet" }; hm.SetVertices(V); var T2 = new List<int>(); for (int i = 0; i < T.Count; i += 3) T2.AddRange(new[] { T[i], T[i + 1], T[i + 2] }); hm.SetTriangles(T2, 0); hm.RecalculateNormals(); hm.RecalculateBounds(); if (Vector3.Dot(hm.normals[(SEG + 1) * 5], V[(SEG + 1) * 5]) < 0) { T2.Reverse(); hm.SetTriangles(T2, 0); hm.RecalculateNormals(); }
            helmetMesh = CityDresser.Save(hm, SiteMeshDir + "/CrewHelmet.asset"); helmetPos = hc;
        }

        static Material VestMaterial(string name, Color c)
        {
            string tp = SiteFx + "/" + name + ".png"; const int W = 512, HH = 512; var t = new Texture2D(W, HH, TextureFormat.RGB24, true); var px = new Color[W * HH];
            for (int y = 0; y < HH; y++) for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W, v = y / (float)HH, f = Mathf.Abs(Mathf.Repeat(u, 1f) - 0.5f); float weave = 0.94f + 0.06f * Mathf.Sin(x * 1.6f) * Mathf.Sin(y * 1.6f), dirt = 1f - 0.22f * CityDresser.SStep(0.5f, 0.8f, CityDresser.Fbm(u, v, 5, 4, 9)); Color k = c * weave * dirt;
                    bool band = (v > 0.20f && v < 0.275f) || (v > 0.42f && v < 0.495f), brace = v > 0.495f && ((f > 0.085f && f < 0.125f) || (f > 0.385f && f < 0.425f)); if (band || brace) k = new Color(0.74f, 0.76f, 0.77f) * (0.93f + 0.07f * Mathf.Sin((x + y) * 0.9f)); if (f < 0.004f) k = c * 0.35f;      // zip at the front
                    k.a = 1; px[y * W + x] = k;
                }
            t.SetPixels(px); System.IO.File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(tp); var m = CityDresser.Mat("Crew_" + name, Color.white, 0.18f, 0f, AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); return m;
        }

        static Texture2D ClothTexture()
        {
            string tp = SiteFx + "/WorkCloth.png"; if (!AssetDatabase.LoadAssetAtPath<Texture2D>(tp)) { const int W = 256; var t = new Texture2D(W, W, TextureFormat.RGB24, true); var px = new Color[W * W]; for (int y = 0; y < W; y++) for (int x = 0; x < W; x++) { float k = 0.80f + 0.07f * Mathf.Sin((x + y) * 1.57f) + 0.22f * (CityDresser.Fbm(x / 256f, y / 256f, 4, 5, 31) - 0.5f) * 2f; px[y * W + x] = new Color(k, k, k); } t.SetPixels(px); System.IO.File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(tp); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        }

        /// <summary>Real site cabins in place of the plain blocks: framed steel boxes with ribbed walls, windows, doors, steps and cooling units.</summary>
        static void Cabins(GameObject lm, Transform common, Material[] SM)
        {
            var mb = NewMB(); int n = 0;
            foreach (Transform c in lm.transform)
            {
                if (!c.name.StartsWith("SiteOffice")) continue; var r = c.GetComponent<Renderer>(); if (!r) continue; r.enabled = false; var b = r.bounds; bool ax = b.size.x >= b.size.z; float L = ax ? b.size.x : b.size.z, W = ax ? b.size.z : b.size.x, H = b.size.y; int nl = Mathf.Max(1, Mathf.RoundToInt(H / 2.8f)), nu = Mathf.Max(1, Mathf.RoundToInt(L / 6f)); float h = H / nl, u = L / nu; var q = ax ? Quaternion.identity : Quaternion.Euler(0, 90, 0); Vector3 o = new Vector3(b.center.x, b.min.y, b.center.z);
                Vector3 P(float x, float y, float z) => o + q * new Vector3(x, y, z); void B(int s, float x, float y, float z, float sx, float sy, float sz) => mb.Box(s, P(x, y, z), new Vector3(sx, sy, sz), q, 0.5f);
                for (int k = 0; k < nl; k++) for (int i = 0; i < nu; i++)
                    {
                        float x = -L / 2 + (i + 0.5f) * u, y = k * h; B(D_WHITE, x, y + h / 2, 0, u - 0.06f, h - 0.1f, W - 0.1f); foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) B(D_TUBE, x + sx * (u / 2 - 0.08f), y + h / 2, sz * (W / 2 - 0.07f), 0.14f, h - 0.02f, 0.14f);
                        foreach (int sz in new[] { -1, 1 })
                        {
                            float zf = sz * (W / 2 - 0.05f); B(D_TUBE, x, y + 0.09f, zf, u, 0.16f, 0.12f); B(D_TUBE, x, y + h - 0.08f, zf, u, 0.15f, 0.12f); bool door = sz < 0 && (k == 0 || i == nu - 1) && i % 2 == (k == 0 ? 0 : (nu - 1) % 2); float dx = -u * 0.28f;
                            for (float rx = -u / 2 + 0.3f; rx < u / 2 - 0.2f; rx += 0.24f) { bool win = rx > 0.0f && rx < 1.9f, dr = door && Mathf.Abs(rx - dx) < 0.55f; if (dr) continue; if (win) { B(D_WHITE, x + rx, y + 0.6f, zf, 0.09f, 0.75f, 0.05f); B(D_WHITE, x + rx, y + h - 0.32f, zf, 0.09f, 0.32f, 0.05f); } else B(D_WHITE, x + rx, y + h / 2, zf, 0.09f, h - 0.34f, 0.05f); }
                            B(D_GLASS, x + 0.95f, y + 1.55f, zf + sz * 0.012f, 1.7f, 1.0f, 0.03f); foreach (float fy in new[] { 1.02f, 2.08f }) B(D_STEEL, x + 0.95f, y + fy, zf + sz * 0.02f, 1.84f, 0.07f, 0.07f); foreach (float fx in new[] { 0.07f, 0.95f, 1.83f }) B(D_STEEL, x + fx, y + 1.55f, zf + sz * 0.02f, 0.06f, 1.1f, 0.07f);
                            if (door) { B(D_STEEL, x + dx, y + 1.13f, zf + sz * 0.015f, 0.95f, 2.05f, 0.05f); B(D_WHITE, x + dx, y + 1.13f, zf + sz * 0.03f, 0.85f, 1.95f, 0.05f); B(D_STEEL, x + dx + 0.33f, y + 1.05f, zf + sz * 0.08f, 0.12f, 0.03f, 0.06f); if (k == 0) for (int t = 0; t < 2; t++) B(D_STEEL, x + dx, 0.06f + (1 - t) * 0.0f + 0.05f * (1 - t), zf + sz * (0.2f + t * 0.28f), 1.1f, 0.1f + 0.1f * (1 - t), 0.28f); }
                            else if (sz > 0) { B(D_WHITE, x - 1.3f, y + 1.9f, zf + 0.18f, 0.85f, 0.58f, 0.32f); B(D_SAFETY, x - 1.3f, y + 1.9f, zf + 0.35f, 0.5f, 0.5f, 0.01f); }
                        }
                        B(D_STEEL, x, y + h - 0.01f, 0, u, 0.05f, W);
                    }
                n++;
            }
            if (n > 0) MakeGO(common, "Cabins", mb, SM, "SiteCabins");
        }

        static Amra.SiteWorker[] Crew(Transform parent, Material[] SM)
        {
            var baseM = CharacterSetup.Materials(); var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amra/Characters/Remy/Remy.fbx"); var ctl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("AmraPlayer t:AnimatorController")[0]));
            var vests = new[] { VestMaterial("VestLime", new Color(0.72f, 0.88f, 0.10f)), VestMaterial("VestOrange", new Color(0.96f, 0.36f, 0.06f)) }; var helms = new[] { CityDresser.Mat("Crew_HelmetWhite", new Color(0.88f, 0.88f, 0.86f), 0.62f, 0f), CityDresser.Mat("Crew_HelmetYellow", new Color(0.93f, 0.66f, 0.05f), 0.6f, 0f), CityDresser.Mat("Crew_HelmetBlue", new Color(0.07f, 0.22f, 0.5f), 0.6f, 0f) };
            Material Tint(Material src, string n, Color c) { var m = CityDresser.Mat("Crew_" + n, c, src.GetFloat("_Smoothness"), 0f, src.GetTexture("_BaseMap") as Texture2D); if (src.GetTexture("_BumpMap")) { m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.EnableKeyword("_NORMALMAP"); } return m; }
            var skins = new[] { Tint(baseM.body, "SkinA", Color.white), Tint(baseM.body, "SkinB", new Color(0.86f, 0.77f, 0.70f)), Tint(baseM.body, "SkinC", new Color(0.72f, 0.61f, 0.53f)) }; var tops = new[] { Tint(baseM.top, "ShirtA", new Color(0.55f, 0.62f, 0.72f)), Tint(baseM.top, "ShirtB", new Color(0.62f, 0.60f, 0.55f)), Tint(baseM.top, "ShirtC", new Color(0.36f, 0.40f, 0.48f)) };
            var legs = new[] { Tint(baseM.bottom, "TrouserA", new Color(0.55f, 0.60f, 0.75f)), Tint(baseM.bottom, "TrouserB", new Color(0.9f, 0.8f, 0.62f)), Tint(baseM.bottom, "TrouserC", new Color(0.5f, 0.5f, 0.52f)) }; var hairs = new[] { Tint(baseM.hair, "HairA", new Color(0.35f, 0.3f, 0.28f)), Tint(baseM.hair, "HairB", new Color(0.14f, 0.12f, 0.12f)) };
            var cloth = CityDresser.Mat("Crew_Cloth", Color.white, 0.12f, 0f, ClothTexture()).GetTexture("_BaseMap") as Texture2D; var plain = new[] { CityDresser.Mat("Crew_WorkNavy", new Color(0.13f, 0.17f, 0.27f), 0.12f, 0f, cloth), CityDresser.Mat("Crew_WorkKhaki", new Color(0.50f, 0.42f, 0.30f), 0.12f, 0f, cloth), CityDresser.Mat("Crew_WorkGrey", new Color(0.27f, 0.28f, 0.30f), 0.12f, 0f, cloth) }; var boots = Tint(baseM.shoes, "Boots", new Color(0.36f, 0.25f, 0.16f));
            // thirteen people, each with a trade: two engineers, a surveyor, two signallers, five builders, three carriers
            var E = Amra.SiteWorker.Role.Engineer; var V = Amra.SiteWorker.Role.Surveyor; var G = Amra.SiteWorker.Role.Signal; var B = Amra.SiteWorker.Role.Builder; var K = Amra.SiteWorker.Role.Carrier; var plan = new[] { E, E, V, G, G, B, B, B, B, B, K, K, K };
            var tm = NewMB(); Bar(tm, D_BOARD, new Vector3(0, -0.12f, 0.06f), new Vector3(0, 0.22f, 0.06f), 0.014f, 8); tm.Box(D_STEEL, new Vector3(0, 0.23f, 0.06f), new Vector3(0.035f, 0.04f, 0.13f), Quaternion.identity, 1f); var hammer = CityDresser.Save(tm.Build("ToolHammer"), SiteMeshDir + "/ToolHammer.asset");
            tm = NewMB(); for (int i = 0; i < 3; i++) tm.Box(D_BOARD, new Vector3(0, 0.03f + i * 0.05f, 0), new Vector3(1.25f - i * 0.1f, 0.045f, 0.2f), Quaternion.Euler(0, i * 2f - 2f, 0), 1f); var load = CityDresser.Save(tm.Build("ToolLoad"), SiteMeshDir + "/ToolLoad.asset"); tm = NewMB(); tm.Box(D_STEEL, Vector3.zero, new Vector3(0.24f, 0.012f, 0.32f), Quaternion.identity, 1f); tm.Box(D_WHITE, new Vector3(0, 0.008f, -0.01f), new Vector3(0.21f, 0.006f, 0.28f), Quaternion.identity, 1f); var tablet = CityDresser.Save(tm.Build("ToolPlan"), SiteMeshDir + "/ToolPlan.asset");
            GameObject Tool(Transform p, string n, Mesh m) { var g = new GameObject(n); g.transform.SetParent(p, false); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterials = SM; g.SetActive(false); return g; }
            var pa = Object.FindFirstObjectByType<Amra.PlayerAvatar>(); if (pa) { var o = pa.transform.Find("WorkHammer"); if (o) Object.DestroyImmediate(o.gameObject); pa.hammer = Tool(pa.transform, "WorkHammer", hammer); pa.hammer.transform.localScale = Vector3.one * (1.15f / pa.transform.lossyScale.x); EditorUtility.SetDirty(pa); }
            var root = new GameObject("Crew").transform; root.SetParent(parent, false); var list = new List<Amra.SiteWorker>();
            for (int i = 0; i < plan.Length; i++)
            {
                var h = new GameObject(plan[i] + "_" + i); h.transform.SetParent(root, false); var av = (GameObject)PrefabUtility.InstantiatePrefab(prefab, h.transform); var an = av.GetComponent<Animator>(); if (!an) an = av.AddComponent<Animator>(); an.runtimeAnimatorController = ctl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                var head = an.GetBoneTransform(HumanBodyBones.Head); float size = head.position.y - av.transform.position.y + 0.12f; av.transform.localScale *= 1.78f / size; if (i == 0) CrewMeshes(av);
                foreach (var r in av.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    r.sharedMaterial = r.name == "Tops" ? tops[i % 3] : r.name == "Bottoms" ? legs[(i * 2 + 1) % 3] : r.name == "Hair" ? hairs[i % 2] : r.name == "Shoes" ? boots : r.name == "Eyelashes" ? baseM.lash : skins[(i * 5 + 1) % 3]; if (r.name == "Hair") r.sharedMesh = hairMesh; if (r.name == "Eyelashes") r.shadowCastingMode = ShadowCastingMode.Off;
                }
                var top = av.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Tops"); var vg = new GameObject("Vest"); vg.transform.SetParent(top.transform.parent, false); vg.transform.localPosition = top.transform.localPosition; vg.transform.localRotation = top.transform.localRotation; vg.transform.localScale = top.transform.localScale; var vr = vg.AddComponent<SkinnedMeshRenderer>(); vr.sharedMesh = vestMesh; vr.bones = top.bones; vr.rootBone = top.rootBone; vr.localBounds = top.localBounds; vr.sharedMaterial = vests[plan[i] == E || plan[i] == V ? 0 : i % 2];
                var bd = av.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Body"); var lg = new GameObject("Trousers"); lg.transform.SetParent(bd.transform.parent, false); lg.transform.localPosition = bd.transform.localPosition; lg.transform.localRotation = bd.transform.localRotation; lg.transform.localScale = bd.transform.localScale; var lr = lg.AddComponent<SkinnedMeshRenderer>(); lr.sharedMesh = legMesh; lr.bones = bd.bones; lr.rootBone = bd.rootBone; lr.localBounds = bd.localBounds; lr.sharedMaterial = plain[i % 3]; av.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Bottoms").sharedMaterial = plain[i % 3];
                var hg = new GameObject("Helmet"); hg.AddComponent<MeshFilter>().sharedMesh = helmetMesh; hg.AddComponent<MeshRenderer>().sharedMaterial = helms[plan[i] == E || plan[i] == V ? 0 : plan[i] == G ? 2 : 1]; hg.transform.position = helmetPos; hg.transform.SetParent(head, true);
                var w = h.AddComponent<Amra.SiteWorker>(); w.anim = an; w.role = plan[i]; if (plan[i] == B) w.hammer = Tool(h.transform, "Hammer", hammer); if (plan[i] == K) w.load = Tool(h.transform, "Load", load); if (plan[i] == E || plan[i] == V) w.tablet = Tool(h.transform, "Plan", tablet); float tall = 0.917f + 0.066f * ((i * 37 % 10) / 10f); h.transform.localScale = new Vector3(1f + 0.05f * ((i * 53 % 10) / 10f - 0.3f), 1f, 1f) * tall; list.Add(w);
            }
            // the player is an engineer too: white helmet, vest and work trousers, put on when the work starts
            if (pa)
            {
                foreach (var n in new[] { "SiteVest", "SiteTrousers" }) { var o = pa.transform.Find(n); if (o) Object.DestroyImmediate(o.gameObject); } SkinnedMeshRenderer PS(string n) => pa.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == n);
                GameObject Wear(string n, SkinnedMeshRenderer like, Mesh m, Material mt) { var g = new GameObject(n); g.transform.SetParent(like.transform.parent, false); g.transform.localPosition = like.transform.localPosition; g.transform.localRotation = like.transform.localRotation; g.transform.localScale = like.transform.localScale; var r = g.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = m; r.bones = like.bones; r.rootBone = like.rootBone; r.localBounds = like.localBounds; r.sharedMaterial = mt; g.SetActive(false); return g; }
                var ph = pa.GetComponentsInChildren<Transform>(true).First(t => t.name == list[0].anim.GetBoneTransform(HumanBodyBones.Head).name); var oh = ph.Find("SiteHelmet"); if (oh) Object.DestroyImmediate(oh.gameObject); var src = list[0].GetComponentsInChildren<Transform>(true).First(t => t.name == "Helmet"); var hp = new GameObject("SiteHelmet"); hp.transform.SetParent(ph, false); hp.transform.localPosition = src.localPosition; hp.transform.localRotation = src.localRotation; hp.transform.localScale = src.localScale; hp.AddComponent<MeshFilter>().sharedMesh = helmetMesh; hp.AddComponent<MeshRenderer>().sharedMaterial = helms[0]; hp.SetActive(false);
                pa.gear = new[] { hp, Wear("SiteVest", PS("Tops"), vestMesh, vests[1]), Wear("SiteTrousers", PS("Body"), legMesh, plain[0]) }; pa.hair = PS("Hair"); if (pa.hair.sharedMesh != hairMesh && pa.hair.sharedMesh && pa.hair.sharedMesh.name != "CrewHair") pa.hairFull = pa.hair.sharedMesh; pa.hairTrimmed = hairMesh; pa.shorts = PS("Bottoms"); pa.shortsCasual = pa.shorts.sharedMaterial; pa.shortsWork = plain[0]; EditorUtility.SetDirty(pa);
            }
            return list.ToArray();
        }

        /// <summary>Everything that works on the site: machines, crew and the controller.</summary>
        static void PlaceWork(GameObject lm, List<GameObject> siteOnly, Material[] SM)
        {
            var old = lm.transform.Find("SiteMachines"); if (old) Object.DestroyImmediate(old.gameObject); var root = new GameObject("SiteMachines").transform; root.SetParent(lm.transform, false); siteOnly.Add(root.gameObject);
            var mb = NewMB(); Mound(mb, D_DIRT, Vector3.zero, 1f, 1f, 21); var soil0 = mb.Build("SoilLoad"); var soil = new Mesh { name = "SoilLoad" }; soil.vertices = soil0.vertices; soil.normals = soil0.normals; soil.uv = soil0.vertices.Select(v => new Vector2(v.x, v.z) * 0.35f).ToArray(); soil.triangles = Enumerable.Range(0, soil0.subMeshCount).SelectMany(s => soil0.GetTriangles(s)).ToArray(); soil.RecalculateTangents(); soil.RecalculateBounds(); soil = CityDresser.Save(soil, SiteMeshDir + "/SoilLoad.asset");
            var dust = Puff("DustMat", new Color(0.80f, 0.71f, 0.58f, 0.30f)); var clod = Puff("ClodMat", new Color(0.62f, 0.50f, 0.37f, 1f)); Amra.Machine N(string p, string n) => PutMachine(root, p, n, SM, soil, dust, clod);
            var w = lm.GetComponent<Amra.SiteWork>(); if (!w) w = lm.AddComponent<Amra.SiteWork>();
            w.excavators = new[] { N("Excavator", "Excavator_A"), N("Excavator", "Excavator_B") }; w.tippers = new[] { N("Tipper", "Tipper_A"), N("Tipper", "Tipper_B"), N("Tipper", "Tipper_C") }; w.mixers = new[] { N("Mixer", "Mixer_A"), N("Mixer", "Mixer_B"), N("Mixer", "Mixer_C") };
            w.dozer = N("Bulldozer", "Bulldozer"); w.loader = N("Loader", "Loader"); w.backhoe = N("Backhoe", "Backhoe"); w.pump = N("PumpTruck", "ConcretePump"); DressPump(w.pump, SM);
            w.crew = Crew(root, SM); Debug.Log(crewLog); Cabins(lm, lm.transform.Find("SiteCommon"), SM); w.ringMaterial = CityDresser.Mat("Work_Mark", new Color(1f, 0.72f, 0.1f), 0.2f, 0f); w.ringMaterial.shader = Shader.Find("Universal Render Pipeline/Unlit"); w.ringMaterial.SetColor("_BaseColor", new Color(1.5f, 0.95f, 0.12f)); w.ringMaterial.SetFloat("_Cull", 0f); w.raftY = SG - PitDepth + 1.3f; w.groundY = SG; w.building = new Vector4(FX0, FX1, FZ0, FZ1); EditorUtility.SetDirty(w);
        }
    }
}
