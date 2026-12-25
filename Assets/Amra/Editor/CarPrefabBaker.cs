using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Amra.EditorTools
{
    /// <summary>
    /// Turns downloaded car models (glTF, any scale/orientation) into game-ready prefabs:
    /// brand logos removed, scaled to real length, +Z forward, ground at y=0, all parts merged into
    /// one mesh (one sub-mesh per material), a LOD group with the procedural car for distance,
    /// and optionally four separate spinning wheels for the player car.
    /// </summary>
    public static class CarPrefabBaker
    {
        public const int Version = 6;

        public class Spec
        {
            public string dir, name, credit;
            public float length = 4.8f;
            public bool suv;
            public string[] paintKeys = new string[0];
            public bool flipFront;          // if the front/rear heuristic gets it wrong
            public bool splitWheels;        // player car: separate wheel meshes
            public Vector3[] wheelCenters;  // filled by Bake when splitWheels
            public float wheelRadius;
        }

        const string Src = "Assets/Amra/Cars/Source/";
        const string OutMesh = "Assets/Amra/Cars/Baked/";
        const string OutPrefab = "Assets/Amra/Cars/Prefabs/";

        static readonly string[] LogoKeys = { "logo", "badge", "emblem", "symbol", "sticker", "decal", "svgmat", "lettering", "police", "ambulance", "siren", "lightbar", "frontbadhget" };
        static readonly string[] FrontKeys = { "grill", "headl", "drl", "hallogen", "front_light", "frontlight", "blinkerfront" };
        static readonly string[] RearKeys = { "tail", "rear", "brake", "glassred", "reverse", "redg" };
        static readonly string[] WheelKeys = { "rim", "tire", "tyre", "wheel", "rotor", "disk", "disc", "whee" };

        static bool Has(string s, string[] keys) { s = s.ToLowerInvariant(); return keys.Any(k => s.Contains(k)); }

        static string PathOf(Transform t, Transform root)
        {
            var sb = new StringBuilder();
            for (; t != null && t != root; t = t.parent) sb.Insert(0, t.name + "/");
            return sb.ToString();
        }

        struct Part { public MeshFilter mf; public Renderer r; public string path; }

        static List<Part> Parts(GameObject inst)
        {
            var list = new List<Part>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<Renderer>();
                if (r == null || mf.sharedMesh == null) continue;
                list.Add(new Part { mf = mf, r = r, path = PathOf(mf.transform, inst.transform) });
            }
            return list;
        }

        static bool Degenerate(Bounds b, float total)
        {
            var s = b.size; float mx = Mathf.Max(s.x, s.y, s.z);
            int thin = (s.x < mx * 0.01f ? 1 : 0) + (s.y < mx * 0.01f ? 1 : 0) + (s.z < mx * 0.01f ? 1 : 0);
            return mx > total * 0.3f && thin >= 2;
        }

        /// <summary>Lists each car's materials by surface share, to pick paint keys.</summary>
        public static string Analyze(string dir)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Src + dir + "/scene.gltf");
            var inst = Object.Instantiate(go);
            var area = new Dictionary<string, float>();
            foreach (var p in Parts(inst))
            {
                var m = p.mf.sharedMesh; var mats = p.r.sharedMaterials; var v = m.vertices; var M = p.mf.transform.localToWorldMatrix;
                for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
                {
                    if (m.GetTopology(s) != MeshTopology.Triangles) continue;
                    var t = m.GetTriangles(s); float a = 0f;
                    for (int i = 0; i < t.Length; i += 3)
                        a += Vector3.Cross(M.MultiplyPoint3x4(v[t[i + 1]]) - M.MultiplyPoint3x4(v[t[i]]), M.MultiplyPoint3x4(v[t[i + 2]]) - M.MultiplyPoint3x4(v[t[i]])).magnitude * 0.5f;
                    string n = mats[s] ? mats[s].name : "null";
                    area[n] = (area.TryGetValue(n, out var x) ? x : 0f) + a;
                }
            }
            Object.DestroyImmediate(inst);
            float tot = area.Values.Sum();
            return dir + ": " + string.Join(", ", area.OrderByDescending(k => k.Value).Take(14).Select(k => k.Key + " " + (100f * k.Value / tot).ToString("F0") + "%"));
        }

        public static string Bake(Spec spec)
        {
            var log = new StringBuilder();
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Src + spec.dir + "/scene.gltf");
            if (!src) return spec.dir + ": source not found";
            var inst = Object.Instantiate(src);
            inst.transform.position = Vector3.zero;   // keep the importer's root rotation/scale (glTF scenes are Y-up via it)
            var parts = Parts(inst);

            // raw bounds and size, without degenerate parts
            Bounds raw = parts[0].r.bounds; foreach (var p in parts) raw.Encapsulate(p.r.bounds);
            float rawLen = Mathf.Max(raw.size.x, raw.size.z);
            parts = parts.Where(p => !Degenerate(p.r.bounds, rawLen)).ToList();
            raw = parts[0].r.bounds; foreach (var p in parts) raw.Encapsulate(p.r.bounds);
            rawLen = Mathf.Max(raw.size.x, raw.size.z);

            // logo / police parts
            var trim = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/Car_Trim.mat");
            int hidden = 0, retinted = 0;
            var keep = new List<Part>();
            foreach (var p in parts)
            {
                float ext = p.r.bounds.size.magnitude;
                bool small = ext < rawLen * 0.15f;
                bool pathLogo = Has(p.path, LogoKeys);
                bool allLogo = p.r.sharedMaterials.All(m => m == null || Has(m.name, LogoKeys));
                if (small && (pathLogo || allLogo)) { hidden++; continue; }
                keep.Add(p);
            }

            // long axis and front direction
            bool alongX = raw.size.x > raw.size.z;
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            float front = 0f, rear = 0f; int nf = 0, nr = 0;
            foreach (var p in keep)
                foreach (var m in p.r.sharedMaterials)
                {
                    if (!m) continue;
                    float c = Vector3.Dot(p.r.bounds.center - raw.center, axis);
                    if (Has(m.name, FrontKeys)) { front += c; nf++; }
                    else if (Has(m.name, RearKeys)) { rear += c; nr++; }
                }
            float dir = (nf > 0 && nr > 0) ? Mathf.Sign(front / nf - rear / nr) : (nf > 0 ? Mathf.Sign(front) : (nr > 0 ? -Mathf.Sign(rear) : 1f));
            if (spec.flipFront) dir = -dir;
            // rotation that maps (axis * dir) to +Z
            Quaternion rot = Quaternion.Inverse(Quaternion.LookRotation(axis * dir, Vector3.up));   // yaw only, never rolls the car
            float scale = spec.length / rawLen;
            Matrix4x4 T = Matrix4x4.TRS(Vector3.zero, rot, Vector3.one * scale) * Matrix4x4.Translate(-raw.center);
            float groundY = (raw.min.y - raw.center.y) * scale;
            T = Matrix4x4.Translate(new Vector3(0f, -groundY, 0f)) * T;
            log.AppendFormat("{0}: raw {1} len {2:F2} scale {3:F4} front {4}{5} (f{6}/r{7}) hidden {8}", spec.dir, raw.size.ToString("F2"), rawLen, scale, dir > 0 ? "+" : "-", alongX ? "X" : "Z", nf, nr, hidden);

            // group sub-meshes by material (body) or by wheel corner
            var byMat = new Dictionary<Material, List<CombineInstance>>();
            var wheelInst = new Dictionary<Material, List<CombineInstance>>[4];
            var wheelBounds = new Bounds[4]; var wheelHas = new bool[4];
            for (int i = 0; i < 4; i++) wheelInst[i] = new Dictionary<Material, List<CombineInstance>>();
            var temp = new List<Mesh>();

            foreach (var p in keep)
            {
                var mesh = p.mf.sharedMesh;
                var mats = p.r.sharedMaterials;
                Matrix4x4 M = T * p.mf.transform.localToWorldMatrix;
                bool mirrored = M.determinant < 0f;
                Vector3 c = T.MultiplyPoint3x4(p.r.bounds.center);
                bool isWheel = spec.splitWheels && mats.Any(m => m && Has(m.name, WheelKeys) && !m.name.ToLowerInvariant().Contains("calip"))
                               && Mathf.Abs(c.z) > 0.6f && Mathf.Abs(c.x) > 0.45f && c.y < 0.9f;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;   // SketchUp edge lines
                    var mat = s < mats.Length ? mats[s] : mats.LastOrDefault();
                    if (mat == null) continue;
                    if (Has(mat.name, LogoKeys)) { mat = trim; retinted++; }
                    var ci = new CombineInstance { mesh = mesh, subMeshIndex = s, transform = M };
                    if (mirrored)
                    {
                        var flipped = new Mesh { indexFormat = IndexFormat.UInt32 };
                        flipped.vertices = mesh.vertices; flipped.normals = mesh.normals; flipped.tangents = mesh.tangents; flipped.uv = mesh.uv;
                        var tri = mesh.GetTriangles(s);
                        for (int k = 0; k < tri.Length; k += 3) { int a = tri[k]; tri[k] = tri[k + 1]; tri[k + 1] = a; }
                        flipped.SetTriangles(tri, 0);
                        temp.Add(flipped);
                        ci.mesh = flipped; ci.subMeshIndex = 0;
                    }
                    if (isWheel)
                    {
                        int q = (c.x < 0f ? 0 : 1) + (c.z > 0f ? 0 : 2);       // 0 FL, 1 FR, 2 RL, 3 RR
                        if (!wheelInst[q].TryGetValue(mat, out var wl)) wheelInst[q][mat] = wl = new List<CombineInstance>();
                        wl.Add(ci);
                        if (!wheelHas[q]) { wheelBounds[q] = new Bounds(c, Vector3.zero); wheelHas[q] = true; }
                        wheelBounds[q].Encapsulate(TransformBounds(T, p.r.bounds));
                        continue;
                    }
                    if (!byMat.TryGetValue(mat, out var l)) byMat[mat] = l = new List<CombineInstance>();
                    l.Add(ci);
                }
            }

            var bodyMats = byMat.Keys.ToList();
            var body = MergeByMaterial(bodyMats.Select(m => byMat[m]).ToList(), spec.name);
            int tris = 0; for (int s = 0; s < body.subMeshCount; s++) tris += (int)body.GetIndexCount(s) / 3;
            int badges = StripCenterBadges(body, spec.length);
            log.AppendFormat(" | body {0}k tris, {1} materials, logo slots darkened {2}, emblems removed {3}", tris / 1000, bodyMats.Count, retinted, badges);

            // paint slots
            var paint = new List<int>();
            for (int i = 0; i < bodyMats.Count; i++)
            {
                string n = bodyMats[i].name;
                bool hit = spec.paintKeys.Any(k => k.StartsWith("=") ? n == k.Substring(1) : n.ToLowerInvariant().Contains(k));
                if (hit) paint.Add(i);
            }
            log.AppendFormat(" | paint slots {0}", paint.Count);

            if (!AssetDatabase.IsValidFolder("Assets/Amra/Cars/Baked")) AssetDatabase.CreateFolder("Assets/Amra/Cars", "Baked");
            if (!AssetDatabase.IsValidFolder("Assets/Amra/Cars/Prefabs")) AssetDatabase.CreateFolder("Assets/Amra/Cars", "Prefabs");
            string meshPath = OutMesh + spec.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing) { CopyInto(body, existing); body = existing; }
            else AssetDatabase.CreateAsset(body, meshPath);

            // wheels (player car)
            var wheelMeshes = new Mesh[4]; var wheelCenters = new Vector3[4]; float wheelRadius = 0f;
            var wheelMatsOut = new Material[4][];
            if (spec.splitWheels && wheelHas.All(h => h))
            {
                for (int q = 0; q < 4; q++)
                {
                    wheelCenters[q] = wheelBounds[q].center;
                    wheelRadius = Mathf.Max(wheelRadius, wheelBounds[q].extents.y);
                    // axle is X in car space; the game rotates wheel visuals by Euler(0,0,90), so store the mesh with axle on Y
                    Matrix4x4 W = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -90f)) * Matrix4x4.Translate(-wheelCenters[q]);
                    var mats = wheelInst[q].Keys.ToList();
                    wheelMeshes[q] = MergeByMaterial(mats.Select(m => wheelInst[q][m].Select(ci => { var c2 = ci; c2.transform = W * ci.transform; return c2; }).ToList()).ToList(), spec.name + "_Wheel" + q);
                    wheelMatsOut[q] = mats.ToArray();
                    string wp = OutMesh + spec.name + "_Wheel" + q + ".asset";
                    var ew = AssetDatabase.LoadAssetAtPath<Mesh>(wp);
                    if (ew) { CopyIntoAny(wheelMeshes[q], ew); wheelMeshes[q] = ew; } else AssetDatabase.CreateAsset(wheelMeshes[q], wp);
                }
                spec.wheelCenters = wheelCenters; spec.wheelRadius = wheelRadius;
                log.AppendFormat(" | wheels r={0:F3} FL {1} RR {2}", wheelRadius, wheelCenters[0].ToString("F2"), wheelCenters[3].ToString("F2"));
            }

            Object.DestroyImmediate(inst);
            foreach (var m in temp) Object.DestroyImmediate(m);

            // prefab: LOD0 detail, LOD1 procedural, always-on cheap shadow proxy
            var root = new GameObject(spec.name);
            var lod0 = new GameObject("LOD0_Detail"); lod0.transform.SetParent(root.transform, false);
            lod0.AddComponent<MeshFilter>().sharedMesh = body;
            var r0 = lod0.AddComponent<MeshRenderer>(); r0.sharedMaterials = bodyMats.ToArray();
            r0.shadowCastingMode = ShadowCastingMode.Off;

            var proc = AssetDatabase.LoadAllAssetsAtPath("Assets/Amra/Meshes/Cars.asset").OfType<Mesh>().FirstOrDefault(m => m.name == (spec.suv ? "SUV_Complete" : "Cars"));   // "Cars" = the sedan (main asset)
            var slots = new[] { "CarPaint_White", "Car_Glass", "Car_Trim", "Car_Alloy", "Tyre", "HeadLight", "TailLight", "Car_Plate" }
                        .Select(n => AssetDatabase.LoadAssetAtPath<Material>("Assets/Amra/Materials/" + n + ".mat")).ToArray();
            Renderer r1 = null;
            if (proc)
            {
                // match the detail model's footprint and height so the LOD switch doesn't pop
                var bb = body.bounds; var pb = proc.bounds;
                var sv = new Vector3(bb.size.x / pb.size.x, bb.size.y / pb.size.y, bb.size.z / pb.size.z);
                var lod1 = new GameObject("LOD1_Far"); lod1.transform.SetParent(root.transform, false);
                lod1.transform.localScale = sv;
                lod1.AddComponent<MeshFilter>().sharedMesh = proc;
                r1 = lod1.AddComponent<MeshRenderer>(); r1.sharedMaterials = slots; r1.shadowCastingMode = ShadowCastingMode.Off;
                var sh = new GameObject("ShadowProxy"); sh.transform.SetParent(root.transform, false);
                sh.transform.localScale = sv;
                sh.AddComponent<MeshFilter>().sharedMesh = proc;
                var rs = sh.AddComponent<MeshRenderer>(); rs.sharedMaterials = slots; rs.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                var lg = root.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.18f, new Renderer[] { r0 }), new LOD(0.006f, new Renderer[] { r1 }) });
                lg.RecalculateBounds();
            }
            var cv = root.AddComponent<CarVisual>();
            cv.detailRenderer = r0; cv.lowRenderer = r1; cv.paintSlots = paint.ToArray(); cv.length = spec.length; cv.credit = spec.credit;

            if (spec.splitWheels && wheelMeshes[0])
            {
                string[] names = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
                var wroot = new GameObject("Wheels"); wroot.transform.SetParent(root.transform, false);
                for (int q = 0; q < 4; q++)
                {
                    var w = new GameObject(names[q]); w.transform.SetParent(wroot.transform, false);
                    w.transform.localPosition = wheelCenters[q];
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    w.AddComponent<MeshFilter>().sharedMesh = wheelMeshes[q];
                    w.AddComponent<MeshRenderer>().sharedMaterials = wheelMatsOut[q];
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, OutPrefab + spec.name + ".prefab");
            Object.DestroyImmediate(root);
            return log.ToString();
        }

        /// <summary>
        /// Removes small, roughly round, separate pieces on the car's centre line at the nose and tail
        /// (grille stars, hood/boot roundels, bowties) - the parts that identify the brand.
        /// Pieces are found by welding vertices by position and grouping connected triangles.
        /// </summary>
        static int StripCenterBadges(Mesh mesh, float L)
        {
            var v = mesh.vertices;
            // weld by position (1 mm grid) so UV seams don't split a piece
            var weld = new int[v.Length];
            var map = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 1000f), Mathf.RoundToInt(v[i].y * 1000f), Mathf.RoundToInt(v[i].z * 1000f));
                if (!map.TryGetValue(k, out int w)) map[k] = w = i;
                weld[i] = w;
            }
            var parent = new int[v.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            var subTris = new int[mesh.subMeshCount][];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = subTris[s] = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = Find(weld[t[i]]), b = Find(weld[t[i + 1]]), c = Find(weld[t[i + 2]]);
                    parent[b] = a; parent[Find(c)] = Find(a);
                }
            }
            var bmin = new Dictionary<int, Vector3>(); var bmax = new Dictionary<int, Vector3>();
            for (int i = 0; i < v.Length; i++)
            {
                int r = Find(weld[i]);
                if (!bmin.TryGetValue(r, out var mn)) { bmin[r] = v[i]; bmax[r] = v[i]; continue; }
                bmin[r] = Vector3.Min(mn, v[i]); bmax[r] = Vector3.Max(bmax[r], v[i]);
            }
            var drop = new HashSet<int>();
            foreach (var kv in bmin)
            {
                Vector3 mn = kv.Value, mx = bmax[kv.Key], c = (mn + mx) * 0.5f, e = mx - mn;
                float face = Mathf.Max(e.x, e.y);
                bool centre = Mathf.Abs(c.x) < 0.12f;
                bool atEnd = Mathf.Abs(c.z) > L * 0.5f - 0.75f;
                bool height = c.y > 0.3f && c.y < 1.45f;
                bool size = face > 0.045f && face < 0.30f && e.x > 0.03f && e.y > 0.03f;
                bool round = e.x / Mathf.Max(e.y, 1e-4f) < 2.2f && e.y / Mathf.Max(e.x, 1e-4f) < 2.2f;
                if (centre && atEnd && height && size && round) drop.Add(kv.Key);
            }
            if (drop.Count == 0) return 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = subTris[s]; var keep = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                    if (!drop.Contains(Find(weld[t[i]]))) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                mesh.SetTriangles(keep, s, false);
            }
            mesh.RecalculateBounds();
            return drop.Count;
        }

        /// <summary>Overwrite a saved mesh through the Mesh API, so the GPU copy refreshes too.</summary>
        static void CopyInto(Mesh src, Mesh dst)
        {
            string n = dst.name;
            dst.Clear();
            dst.indexFormat = src.indexFormat;
            dst.SetVertices(src.vertices);
            dst.SetNormals(src.normals);
            if (src.tangents.Length == src.vertexCount) dst.SetTangents(src.tangents);
            if (src.colors.Length == src.vertexCount) dst.SetColors(src.colors);
            var uv = new List<Vector2>();
            for (int c = 0; c < 4; c++) { src.GetUVs(c, uv); if (uv.Count == src.vertexCount) dst.SetUVs(c, uv); }
            dst.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) dst.SetTriangles(src.GetTriangles(s), s, false);
            dst.RecalculateBounds();
            dst.name = n;
            dst.UploadMeshData(false);
            EditorUtility.SetDirty(dst);
        }
        static void CopyIntoAny(UnityEngine.Object src, UnityEngine.Object dst)
        {
            if (src is Mesh a && dst is Mesh b) CopyInto(a, b); else EditorUtility.CopySerialized(src, dst);
        }

        static Bounds TransformBounds(Matrix4x4 T, Bounds b)
        {
            var nb = new Bounds(T.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                nb.Encapsulate(T.MultiplyPoint3x4(p));
            }
            return nb;
        }

        static Mesh MergeByMaterial(List<List<CombineInstance>> groups, string name)
        {
            var subs = new List<CombineInstance>();
            var tmp = new List<Mesh>();
            foreach (var g in groups)
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(g.ToArray(), true, true);
                tmp.Add(m);
                subs.Add(new CombineInstance { mesh = m, subMeshIndex = 0, transform = Matrix4x4.identity });
            }
            var outMesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            outMesh.CombineMeshes(subs.ToArray(), false, false);
            outMesh.RecalculateBounds();
            foreach (var m in tmp) Object.DestroyImmediate(m);
            return outMesh;
        }

        public static Spec LastPlayer;

        public static string BakeAll()
        {
            var sb = new StringBuilder();
            foreach (var sp in DefaultSpecs())
            {
                sb.AppendLine(Bake(sp));
                if (sp.splitWheels) LastPlayer = sp;
            }
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        /// <summary>The 7 downloaded cars. Paint keys were chosen from Analyze() output.</summary>
        public static List<Spec> DefaultSpecs() => new List<Spec>
        {
            new Spec { dir = "Coupe_M4",  name = "Car_Coupe",   length = 4.79f, paintKeys = new[] { "csr2_carpaint" },
                       credit = "\"2021 Bmw M4 Competition\" by Res1n (sketchfab.com/Res1n), CC BY 4.0", splitWheels = true },
            new Spec { dir = "Sedan_M5",  name = "Car_SedanB",  length = 4.97f, paintKeys = new[] { "=Carpaint" },
                       credit = "\"2018 Bmw M5 F90\" by Res1n (sketchfab.com/Res1n), CC BY 4.0" },
            new Spec { dir = "SUV_X5",    name = "Car_SuvB",    length = 4.94f, suv = true, paintKeys = new[] { "marina_bay" },
                       credit = "\"2020 BMW X5 M Competition\" by David_Holiday (sketchfab.com/David_Holiday), CC BY 4.0" },
            new Spec { dir = "Sedan_E63", name = "Car_SedanM",  length = 4.99f, paintKeys = new[] { "=New_Material" }, flipFront = true,
                       credit = "\"Mercedes-AMG E 63 S (W213)\" by Mona x Supercars (sketchfab.com/Car2022), CC BY 4.0" },
            new Spec { dir = "Wagon_E63", name = "Car_WagonM",  length = 4.99f, paintKeys = new[] { "car_paint" },
                       credit = "\"2018 Mercedes Benz E63 AMG S Wagon\" by SINNIK (sketchfab.com/sinnik), CC BY 4.0" },
            new Spec { dir = "SUV_G63",   name = "Car_SuvM",    length = 4.87f, suv = true, paintKeys = new[] { "bodypaint", "smallspecmap__paint_2" },
                       credit = "\"Mersedes-Benz G63 AMG\" by Black Snow (sketchfab.com/BlackSnow02), CC BY 4.0" },
            new Spec { dir = "SUV_Tahoe", name = "Car_SuvC",    length = 5.35f, suv = true, paintKeys = new[] { "paint_1" },
                       credit = "\"2021 Chevrolet Tahoe RST-Police\" by David_Holiday (sketchfab.com/David_Holiday), CC BY 4.0" },
        };

    }
}
