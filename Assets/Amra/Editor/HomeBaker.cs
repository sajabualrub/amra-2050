using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Amra.EditorTools
{
    /// <summary>Turns the downloaded home, washing machine, tank, jug, robot and pipes into light prefabs: real size, standing at y = 0, brand marks painted out.</summary>
    public static class HomeBaker
    {
        const string Src = "Assets/Amra/Home/Source/", Out = "Assets/Amra/Home/Baked/";
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        class Acc { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); }

        /// <summary>One mesh of a whole model, a submesh per material. skip gets each triangle's part name and corners.</summary>
        static GameObject Bake(string model, string name, Matrix4x4 M, Func<string, Vector3, Vector3, Vector3, bool> skip = null, Func<Material, Material> swap = null, bool save = true)
        {
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Src + model + "/scene.gltf")); var by = new Dictionary<Material, Acc>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh; var X = M * r.transform.localToWorldMatrix; var N = X.inverse.transpose; bool flip = X.determinant < 0f; var v = m.vertices; var n = m.normals; var uv = m.uv; for (int i = 0; i < v.Length; i++) v[i] = X.MultiplyPoint3x4(v[i]);
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var mat = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]; if (!by.TryGetValue(mat, out var a)) by[mat] = a = new Acc(); var map = new Dictionary<int, int>(); var t = m.GetTriangles(s);
                    int I(int i) { if (map.TryGetValue(i, out int k)) return k; k = a.v.Count; map[i] = k; a.v.Add(v[i]); a.n.Add(n.Length > 0 ? N.MultiplyVector(n[i]).normalized : Vector3.up); a.uv.Add(uv.Length > 0 ? uv[i] : Vector2.zero); return k; }
                    for (int i = 0; i < t.Length; i += 3) { if (skip != null && skip(r.name, v[t[i]], v[t[i + 1]], v[t[i + 2]])) continue; a.t.Add(I(t[i])); a.t.Add(I(t[i + (flip ? 2 : 1)])); a.t.Add(I(t[i + (flip ? 1 : 2)])); }
                }
            }
            UnityEngine.Object.DestroyImmediate(go); var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; var V_ = new List<Vector3>(); var N_ = new List<Vector3>(); var U_ = new List<Vector2>(); var mats = by.Where(k => k.Value.t.Count > 0).ToList(); var off = new List<int>();
            foreach (var k in mats) { off.Add(V_.Count); V_.AddRange(k.Value.v); N_.AddRange(k.Value.n); U_.AddRange(k.Value.uv); }
            mesh.SetVertices(V_); mesh.SetNormals(N_); mesh.SetUVs(0, U_); mesh.subMeshCount = mats.Count; for (int i = 0; i < mats.Count; i++) mesh.SetTriangles(mats[i].Value.t, i, true, off[i]); mesh.RecalculateTangents(); mesh.RecalculateBounds(); Save(mesh, name);
            var g = new GameObject(name); g.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Out + name + ".asset"); g.AddComponent<MeshRenderer>().sharedMaterials = mats.Select(k => swap != null ? swap(k.Key) : k.Key).ToArray(); if (save) Prefab(g); return g;
        }
        static void Save(Mesh m, string name) { string p = Out + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(p); if (old) { old.Clear(); EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old); UnityEngine.Object.DestroyImmediate(m); } else AssetDatabase.CreateAsset(m, p); }
        static void Prefab(GameObject g) { PrefabUtility.SaveAsPrefabAsset(g, Out + g.name + ".prefab"); UnityEngine.Object.DestroyImmediate(g); }

        static Material Mat(string name, Color c, float smooth, float metal) { string p = Out + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); } m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); EditorUtility.SetDirty(m); return m; }
        static Bounds B(string model, Func<string, bool> use = null) { var go = AssetDatabase.LoadAssetAtPath<GameObject>(Src + model + "/scene.gltf"); var i = UnityEngine.Object.Instantiate(go); bool any = false; var b = new Bounds(); foreach (var r in i.GetComponentsInChildren<MeshRenderer>()) if (use == null || use(r.name)) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); } UnityEngine.Object.DestroyImmediate(i); return b; }
        static bool In(Vector3 p, float x0, float x1, float y0, float y1, float z0, float z1) => p.x > x0 && p.x < x1 && p.y > y0 && p.y < y1 && p.z > z0 && p.z < z1;

        /// <summary>The rust scan as a pipe lining: tiled, with its relief.</summary>
        static Material Rust()
        {
            string p = Out + "PipeLining.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); } const string s = Src + "Pipe/rusty_metal_05_"; string mp = Out + "PipeLining_Mask.png";
            if (!File.Exists(mp)) { var a = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); a.LoadImage(File.ReadAllBytes(s + "arm_2k.jpg")); var px = a.GetPixels32(); for (int i = 0; i < px.Length; i++) px[i] = new Color32(px[i].b, px[i].r, 0, (byte)(255 - px[i].g)); var o = new Texture2D(a.width, a.height, TextureFormat.RGBA32, false, true); o.SetPixels32(px); File.WriteAllBytes(mp, o.EncodeToPNG()); AssetDatabase.ImportAsset(mp); var ti = (TextureImporter)AssetImporter.GetAtPath(mp); ti.sRGBTexture = false; ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
            foreach (var q in new[] { s + "diff_2k.jpg", s + "nor_gl_2k.jpg" }) { var ti = (TextureImporter)AssetImporter.GetAtPath(q); if (ti.anisoLevel != 8) { ti.anisoLevel = 8; ti.SaveAndReimport(); } }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(s + "diff_2k.jpg")); m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(s + "nor_gl_2k.jpg")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1.2f); m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mp)); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 0.85f); m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mp)); m.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(m); return m;
        }

        /// <summary>Boxes on the washing machine's picture to paint with the plain colour beside them: x, y, width, height from the top-left, 0..1.</summary>
        public static Rect[] Brand = { new Rect(0.2515f, 0.246f, 0.030f, 0.050f), new Rect(0.8775f, 0.0145f, 0.036f, 0.028f) };
        static readonly Rect[] Emboss = { new Rect(0.2635f, 0.2965f, 0.0145f, 0.031f) };
        static Texture2D Clean(string src, string name, Rect[] boxes, bool normal)
        {
            string tp = Out + name; var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, normal); t.LoadImage(File.ReadAllBytes(src)); int w = t.width, h = t.height; var px = t.GetPixels32();
            foreach (var r in boxes) { int x0 = (int)(r.x * w), x1 = (int)(r.xMax * w), y1 = (int)((1 - r.y) * h), y0 = (int)((1 - r.yMax) * h); for (int y = y0; y < y1; y++) { Color a = px[y * w + x0 - 2], b = px[y * w + x1 + 2]; for (int x = x0; x < x1; x++) px[y * w + x] = Color.Lerp(a, b, (x - x0) / (float)(x1 - x0)); } }
            t.SetPixels32(px); File.WriteAllBytes(tp, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); AssetDatabase.ImportAsset(tp); var ti = (TextureImporter)AssetImporter.GetAtPath(tp); ti.maxTextureSize = 1024; if (normal) ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        }
        static Material CleanWasher(Material src)
        {
            const string s = Src + "Washer/textures/T_Washing_Machine_1_"; var m = Mat("Washer", Color.white, 0.55f, 0f); m.SetTexture("_BaseMap", Clean(s + "baseColor.png", "Washer_Clean.png", Brand, false)); m.SetTexture("_BumpMap", Clean(s + "normal.png", "Washer_CleanN.png", Emboss, true)); m.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(m); return m;
        }

        /// <summary>The mesh to walk against: no door leaves, and every face twice, so that no wall can be passed from behind.</summary>
        public static string Solid()
        {
            bool Door(Vector3 p) => In(p, 5.59f, 6.72f, 0.01f, 2.125f, -5.2f, -4.9f);
            bool Leaf(Vector3 p) => In(p, 4.45f, 5.06f, -0.02f, 2.3f, -0.86f, 0.07f) || In(p, 4.45f, 5.06f, -0.02f, 2.3f, -2.72f, -1.76f) || In(p, 1f, 3.5f, -0.02f, 1.2f, 1.3f, 1.76f) || In(p, 2.9f, 3.75f, -0.02f, 2.3f, -3.35f, -3.15f) || In(p, 2.9f, 3.75f, -0.02f, 2.3f, -5.1f, -4.9f);
            var solid = Bake("Apartment", "Home_Solid", Matrix4x4.identity, (n, a, b, c) => { var m = (a + b + c) / 3f; return Door(m) || m.y > 0.02f && Leaf(m) && Leaf(a) && Leaf(b) && Leaf(c) || Vector3.Cross(b - a, c - a).magnitude < 0.0004f; }, null, false); UnityEngine.Object.DestroyImmediate(solid);
            var m_ = AssetDatabase.LoadAssetAtPath<Mesh>(Out + "Home_Solid.asset"); var v = m_.vertices; var t = m_.triangles; var nv = new List<Vector3>(v.Length + t.Length); nv.AddRange(v); var nt = new List<int>(t.Length * 2); nt.AddRange(t);
            for (int i = 0; i < t.Length; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], o = Vector3.Cross(b - a, c - a).normalized * -0.002f; int k = nv.Count; nv.Add(a + o); nv.Add(c + o); nv.Add(b + o); nt.Add(k); nt.Add(k + 1); nt.Add(k + 2); }
            var d = new Mesh { name = "Home_Solid", indexFormat = IndexFormat.UInt32 }; d.SetVertices(nv); d.SetTriangles(nt, 0); d.RecalculateBounds(); Save(d, "Home_Solid"); AssetDatabase.SaveAssets(); return "solid " + t.Length / 3 + " faces, now " + nt.Count / 3;
        }

        public static string Run()
        {
            Directory.CreateDirectory(Out); Rust(); var glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/City/ClearGlass.mat");
            // the home: closed front door out (the game has its own), and a second light mesh to walk against, without the open door leaves
            bool Door(Vector3 p) => In(p, 5.59f, 6.72f, 0.01f, 2.125f, -5.2f, -4.9f);
            Bake("Apartment", "Home", Matrix4x4.identity, (n, a, b, c) => Door(a) && Door(b) && Door(c));
            Solid();

            Bake("Washer", "Washer", Matrix4x4.Scale(Vector3.one * 0.84f), null, m => m.name.Contains("Glass") ? glass : CleanWasher(m));
            var tb = B("Tank"); float k = 1.72f / tb.size.y; Bake("Tank", "RoofTank", Matrix4x4.Scale(Vector3.one * k) * Matrix4x4.Translate(-V(tb.center.x, tb.min.y, tb.center.z)), null, m => Mat("TankPlastic", new Color(0.035f, 0.037f, 0.04f), 0.42f, 0f));
            var jb = B("Jug"); Bake("Jug", "Jug", Matrix4x4.Scale(Vector3.one * 0.85f) * Matrix4x4.Translate(-V(jb.center.x, jb.min.y, jb.center.z)));
            // robot: the gun is left out, nose to +Z, one metre wide in the pipe
            bool Gun(string n) => new[] { "Object_9", "Object_10", "Object_18", "Object_19", "Object_20" }.Contains(n); var rb = B("Robot", n => !Gun(n)); float rk = 1f / 2.79f;
            Bake("Robot", "Robot", Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 90, 0), Vector3.one * rk) * Matrix4x4.Translate(-V(rb.center.x, rb.min.y, rb.center.z)), (n, a, b, c) => Gun(n));
            foreach (var (obj, name) in new[] { ("Object_4", "Pipe_Long"), ("Object_16", "Pipe_Tee"), ("Object_36", "Pipe_Short"), ("Object_12", "Pipe_Bend") }) { var pb = B("Pipes", n => n == obj); Bake("Pipes", name, Matrix4x4.Translate(-pb.center), (n, a, b, c) => n != obj); }
            AssetDatabase.SaveAssets(); return string.Join(", ", Directory.GetFiles(Out, "*.prefab").Select(Path.GetFileNameWithoutExtension));
        }

        public static void Look()
        {
            var L = new List<GameObject>(); var views = new List<(Vector3, Vector3, float)>(); int i = 0; var lt = new GameObject("TmpLight").AddComponent<Light>(); lt.type = LightType.Directional; lt.intensity = 2f; lt.transform.rotation = Quaternion.Euler(35, 200, 0); L.Add(lt.gameObject);
            foreach (var n in new[] { "Washer", "RoofTank", "Jug", "Robot", "Pipe_Long", "Pipe_Tee", "Pipe_Short", "Pipe_Bend" }) { var c = V(700 + i++ * 60, 60, 700); var g = (GameObject)UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Out + n + ".prefab")); g.transform.position = c; L.Add(g); var b = g.GetComponent<Renderer>().bounds; views.Add((b.center + V(0.5f, 0.4f, 0.9f).normalized * b.size.magnitude * 1.2f, b.center, 48)); }
            Shots.Sheet("baked", 480, 400, 4, views.ToArray()); foreach (var g in L) UnityEngine.Object.DestroyImmediate(g);
        }
    }
}
