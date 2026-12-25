using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Amra.EditorTools
{
    /// <summary>
    /// Turns the six downloaded construction machines (glTF) into rigged prefabs: real size, +Z forward, ground at y=0,
    /// moving parts split off with their real hinge points, brand lettering painted out, Mesh LODs generated.
    /// </summary>
    public static class MachineBaker
    {
        const string Src = "Assets/Amra/Site/Source/", OutMesh = "Assets/Amra/Site/Baked/", OutPrefab = "Assets/Amra/Site/Prefabs/";

        /// <summary>One triangle as the rules see it (machine space, metres).</summary>
        public struct Tri { public string path, mat; public Vector3 c; public Bounds comp; }

        public class Part
        {
            public string name, parent; public Vector3 pivot; public Quaternion rot = Quaternion.identity; public Func<Tri, bool> rule;
            public Part(string n, string p, Vector3 piv, Func<Tri, bool> r) { name = n; parent = p; pivot = piv; rule = r; }
        }

        public class Erase { public string mat; public Bounds box; public Func<Color, bool> letter; public Vector4 rect; }   // rect: x0,x1,y0,y1 on the picture (from its top-left), 0..1

        public class Spec
        {
            public string name, credit; public float length, yaw, shiftZ; public bool components; public MachineKind kind;
            public Func<Tri, bool> skip; public List<Part> parts = new List<Part>(); public List<Erase> erase = new List<Erase>();
            public float wheelRadius; public string outName;
        }

        static bool H(string s, params string[] k) { foreach (var x in k) if (s.Contains(x)) return true; return false; }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Bounds Box(float x0, float x1, float y0, float y1, float z0, float z1) { var b = new Bounds(); b.SetMinMax(V(x0, y0, z0), V(x1, y1, z1)); return b; }

        /// <summary>A loose piece that lies wholly inside a wheel.</summary>
        static Func<Tri, bool> WheelComp(int side, float z, float y, float r, float xMin) => t =>
        {
            var b = t.comp; if (b.center.x * side < xMin) return false;
            return b.min.z > z - r - 0.03f && b.max.z < z + r + 0.03f && b.max.y < y + r + 0.03f && b.min.x * side > -0.2f && b.size.y < r * 2.1f && Mathf.Abs(b.center.y - y) < r * 0.35f && Mathf.Abs(b.center.z - z) < r * 0.35f;
        };
        /// <summary>Cuts a wheel out of a one-piece scan.</summary>
        static Func<Tri, bool> WheelCut(int side, float z, float y, float r, float xMin) => t => t.c.x * side > xMin && new Vector2(t.c.z - z, t.c.y - y).magnitude < r;

        public static List<Spec> Specs()
        {
            var L = new List<Spec>();

            // ---- excavator: origin on the slewing axis
            var s = new Spec { name = "Excavator", length = 9.8f, shiftZ = 1.485f, kind = MachineKind.Excavator, credit = "\"Excavator (CAT)\" by sarvesh12 (sketchfab.com/sarvesh903), CC BY 4.0" };
            float o = 1.485f;
            Vector3 boom = V(0.31f, 1.8f, -1.62f + o), stick = V(0.3f, 3.66f, 3.70f + o), bucket = V(0.29f, 1.685f, 3.77f + o);
            Vector3 ramFoot = V(0, 1.3f, -0.85f + o), ramHead = V(0, 3.415f, 0.47f + o);
            s.parts.Add(new Part("Chassis", "", Vector3.zero, t => H(t.path, "tire1_pCylinder2", "pCube95")));
            s.parts.Add(new Part("Swing", "", V(0, 1f, 0), t => false));
            s.parts.Add(new Part("Boom", "Swing", boom, t => false));
            s.parts.Add(new Part("Stick", "Boom", stick, t => false));
            s.parts.Add(new Part("Bucket", "Stick", bucket, t => false));
            s.parts.Add(new Part("Barrel_BoomL", "Swing", V(0f, 0, 0) + ramFoot, t => H(t.path, "polySurface817")));
            s.parts.Add(new Part("Barrel_BoomR", "Swing", V(0.62f, 0, 0) + ramFoot, t => H(t.path, "polySurface818")));
            s.parts.Add(new Part("Rod_BoomL", "Boom", V(0f, 0, 0) + ramHead, t => H(t.path, "polySurface813")));
            s.parts.Add(new Part("Rod_BoomR", "Boom", V(0.62f, 0, 0) + ramHead, t => H(t.path, "polySurface814")));
            s.parts.Add(new Part("Barrel_Stick", "Boom", V(0.31f, 3.835f, 1.05f + o), t => H(t.path, "polySurface819")));
            s.parts.Add(new Part("Rod_Stick", "Stick", V(0.31f, 4.29f, 4.02f + o), t => H(t.path, "polySurface815")));
            s.parts.Add(new Part("Barrel_Bucket", "Stick", V(0.31f, 3.96f, 4.43f + o), t => H(t.path, "polySurface820")));
            s.parts.Add(new Part("Rod_Bucket", "Bucket", V(0.31f, 1.555f, 4.335f + o), t => H(t.path, "polySurface816")));
            s.parts.Add(new Part("=Bucket", "", Vector3.zero, t => H(t.path, "plough")));
            s.parts.Add(new Part("=Stick", "", Vector3.zero, t => H(t.path, "polySurface834", "pCylinder118", "pCylinder117", "polySurface797", "polySurface796")));
            s.parts.Add(new Part("=Boom", "", Vector3.zero, t => H(t.path, "whole_arm")));
            s.parts.Add(new Part("=Swing", "", Vector3.zero, t => true));
            L.Add(s);

            // ---- bulldozer: blade with push arms, lift rams
            s = new Spec { name = "Bulldozer", length = 6.1f, yaw = -90f, kind = MachineKind.Bulldozer, credit = "\"Bulldozer\" by semyon.kan (sketchfab.com/semyon.kan), CC BY 4.0" };
            s.parts.Add(new Part("Blade", "", V(0, 0.57f, -1.2f), t => H(t.path, "/dump1/", "/dump2/", "polySurface4140")));
            s.parts.Add(new Part("Ram_Blade", "", V(0, 2.05f, 0.75f), t => H(t.path, "polySurface2531")));
            L.Add(s);

            // ---- wheel loader (scan): wheels, lift arms and bucket are cut out of the scan
            s = new Spec { name = "Loader", length = 9.4f, wheelRadius = 0.8f, kind = MachineKind.Loader, credit = "\"Hyundai HL975A Wheel loader\" by Lassi Kaukonen (sketchfab.com/thesidekick), CC BY 4.0" };
            foreach (int sd in new[] { -1, 1 }) { string q = sd < 0 ? "L" : "R"; s.parts.Add(new Part("Wheel_F" + q, "", V(0, 0.8f, 1.06f), WheelCut(sd, 1.06f, 0.8f, 0.83f, 0.74f))); s.parts.Add(new Part("Wheel_R" + q, "", V(0, 0.79f, -2.30f), WheelCut(sd, -2.30f, 0.79f, 0.83f, 0.74f))); }
            s.parts.Add(new Part("Arm", "", V(0, 2.0f, 0.62f), t => false));
            s.parts.Add(new Part("Shovel", "Arm", V(0, 1.05f, 3.05f), t => t.c.z > 2.95f));
            s.parts.Add(new Part("=Arm", "", Vector3.zero, t => t.c.z > 1.95f || (t.c.z > 0.65f && t.c.y > 1.55f && Mathf.Abs(t.c.x) < 0.8f)));
            L.Add(s);

            // ---- backhoe loader (one mesh, many loose pieces)
            s = new Spec { name = "Backhoe", length = 6.93f, wheelRadius = 0.67f, components = true, kind = MachineKind.Backhoe, credit = "\"JCB Backhoe Loader 3CX Tractor\" by Kyle Burton (sketchfab.com/chimeracreations), CC BY 4.0" };
            foreach (int sd in new[] { -1, 1 }) { string q = sd < 0 ? "L" : "R"; s.parts.Add(new Part("Wheel_F" + q, "", V(0, 0.485f, 1.235f), WheelComp(sd, 1.235f, 0.485f, 0.49f, 0.72f))); s.parts.Add(new Part("Wheel_R" + q, "", V(0, 0.67f, -0.765f), WheelComp(sd, -0.765f, 0.67f, 0.67f, 0.62f))); }
            s.parts.Add(new Part("Arm", "", V(0, 1.6f, 0.25f), t => false));
            s.parts.Add(new Part("Shovel", "Arm", V(0, 0.5f, 2.42f), t => t.comp.min.z > 2.25f));
            s.parts.Add(new Part("=Arm", "", Vector3.zero, t => t.comp.max.z > 1.76f && t.comp.min.z > 0.1f));
            s.parts.Add(new Part("RearBoom", "", V(0, 0.8f, -1.95f), t => t.comp.center.z < -1.98f && t.comp.max.z < -1.75f));
            L.Add(s);

            // ---- dump truck
            s = new Spec { name = "Tipper", length = 7.9f, wheelRadius = 0.575f, components = true, kind = MachineKind.Tipper, credit = "\"Dump Truck\" by ElectroNick (sketchfab.com/ElectroNick), CC BY 4.0" };
            float[] tz = { 2.535f, -0.86f, -2.46f };
            for (int i = 0; i < 3; i++) foreach (int sd in new[] { -1, 1 }) s.parts.Add(new Part("Wheel_" + i + (sd < 0 ? "L" : "R"), "", V(0, 0.575f, tz[i]), WheelComp(sd, tz[i], 0.575f, 0.6f, 0.6f)));
            s.parts.Add(new Part("Bed", "", V(0, 1.2f, -3.3f), t => t.mat.Contains("truck_A_01")));
            L.Add(s);

            // ---- concrete mixer, and the pump that uses the same chassis
            foreach (bool pump in new[] { false, true })
            {
                bool pu = pump;
                s = new Spec { name = "Mixer", outName = pump ? "PumpTruck" : "Mixer", length = 7.6f, wheelRadius = 0.56f, kind = pump ? MachineKind.Pump : MachineKind.Mixer, credit = "\"Magirus D serie mixer truck\" by Randonavt (sketchfab.com/Randonavt), CC BY 4.0" };
                s.skip = t => H(t.path, "arrow", "switch", "handle", "starter", "pedal", "tray", "sandwich", "aluminium", "opener", "license", "indicator", "tahometer", "level", "temprature", "speedometer", "multimedia_") || (pu && H(t.path, "/mixer/", "mixer_tank", "unloading"));
                string[] wn = { "left_front_wheel", "right_front_wheel", "left_middle_wheel", "right_middle_wheel", "left_rear_wheel", "right_rear_wheel" }; float[] wz = { 2.17f, 2.17f, -0.72f, -0.72f, -2.21f, -2.21f };
                for (int i = 0; i < 6; i++) { string w = wn[i]; s.parts.Add(new Part("Wheel_" + i, "", V(0, 0.56f, wz[i]), t => t.path.Contains(w))); }
                if (!pump) s.parts.Add(new Part("Drum", "", V(0, 2.28f, -0.92f), t => t.path.Contains("mixer_tank")) { rot = Quaternion.LookRotation(V(0, -0.26f, 0.97f)) });
                L.Add(s);
            }

            // ---- brand lettering to paint out (machine space boxes, measured on the models)
            Func<Color, bool> light = c => { Color.RGBToHSV(c, out _, out float sa, out float v); return v > 0.42f && sa < 0.42f; };
            Func<Color, bool> notYellow = c => { Color.RGBToHSV(c, out float h, out float sa, out float v); return sa < 0.72f || v < 0.5f || h < 0.07f || h > 0.17f; };
            void Rc(int i, string m, Func<Color, bool> f, params float[] r) { for (int k = 0; k < r.Length; k += 4) L[i].erase.Add(new Erase { mat = m, letter = f, rect = new Vector4(r[k], r[k + 1], r[k + 2], r[k + 3]) }); }
            Rc(0, "Surface124", notYellow, 0.180f, 0.236f, 0.590f, 0.655f, 0.365f, 0.425f, 0.575f, 0.642f);
            Rc(0, "Surface130", notYellow, 0.104f, 0.176f, 0.024f, 0.146f);
            Rc(1, "blinn15", c => c.maxColorComponent > 0.2f, 0.500f, 0.534f, 0.075f, 0.388f, 0.564f, 0.597f, 0.045f, 0.388f, 0.018f, 0.044f, 0.436f, 0.552f, 0.105f, 0.222f, 0.466f, 0.508f);
            Rc(3, "lambert1", notYellow, 0.728f, 0.776f, 0.218f, 0.282f, 0.733f, 0.780f, 0.383f, 0.442f, 0.388f, 0.434f, 0.590f, 0.622f, 0.576f, 0.619f, 0.626f, 0.668f);
            Rc(2, "=Hyundai_Front_Loader3", light, 0.600f, 0.695f, 0.380f, 0.420f);
            foreach (var m in new[] { "Loader", "Loader1", "Loader2", "Loader3" })
            {
                L[2].erase.Add(new Erase { mat = "=Hyundai_Front_" + m, box = Box(-0.95f, 0.95f, 1.15f, 2.05f, 1.15f, 2.55f), letter = c => { Color.RGBToHSV(c, out float h, out float sa, out float v); return (v > 0.47f && sa < 0.35f) || (v > 0.5f && h > 0.1f && h < 0.2f); } });
                L[2].erase.Add(new Erase { mat = "=Hyundai_Front_" + m, box = Box(-1.6f, 1.6f, 2.2f, 2.56f, -3.0f, -1.95f), letter = c => { Color.RGBToHSV(c, out _, out float sa, out float v); return v > 0.5f && sa < 0.3f; } });
            }
            return L;
        }

        // ------------------------------------------------------------------ geometry
        class Raw { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<Vector4> tan = new List<Vector4>(); public List<(Material m, string path, int[] t)> subs = new List<(Material, string, int[])>(); }

        static string PathOf(Transform t, Transform root) { string s = ""; for (; t != null && t != root; t = t.parent) s = "/" + t.name + s; return s + "/"; }

        static Raw Load(Spec sp)
        {
            var g = AssetDatabase.LoadAssetAtPath<GameObject>(Src + sp.name + "/scene.gltf"); if (!g) throw new Exception("missing model " + sp.name);
            var inst = UnityEngine.Object.Instantiate(g); var R = new Raw(); var Y = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.Euler(0, sp.yaw, 0)));
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<Renderer>(); var me = mf.sharedMesh; if (!r || !me) continue;
                var M = Y * mf.transform.localToWorldMatrix; var N = M.inverse.transpose; bool mir = M.determinant < 0f; int o = R.v.Count;
                var vs = me.vertices; var ns = me.normals; var us = me.uv; var ts = me.tangents;
                for (int i = 0; i < vs.Length; i++)
                {
                    R.v.Add(M.MultiplyPoint3x4(vs[i])); R.n.Add(ns.Length > i ? N.MultiplyVector(ns[i]).normalized : Vector3.up); R.uv.Add(us.Length > i ? us[i] : Vector2.zero);
                    if (ts.Length > i) { Vector3 q = M.MultiplyVector(ts[i]).normalized; R.tan.Add(new Vector4(q.x, q.y, q.z, mir ? -ts[i].w : ts[i].w)); } else R.tan.Add(new Vector4(1, 0, 0, 1));
                }
                var mats = r.sharedMaterials; string path = PathOf(mf.transform, inst.transform);
                for (int s = 0; s < me.subMeshCount; s++)
                {
                    if (me.GetTopology(s) != MeshTopology.Triangles) continue;
                    var t = me.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) { int a = t[i] + o, b = t[i + 1] + o, c = t[i + 2] + o; t[i] = a; t[i + 1] = mir ? c : b; t[i + 2] = mir ? b : c; }
                    R.subs.Add((mats[Mathf.Min(s, mats.Length - 1)], path, t));
                }
            }
            UnityEngine.Object.DestroyImmediate(inst);
            Vector3 lo = Vector3.one * 1e9f, hi = -lo; foreach (var p in R.v) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            float k = sp.length / (hi.z - lo.z); Vector3 off = V((lo.x + hi.x) / 2, lo.y, (lo.z + hi.z) / 2);
            for (int i = 0; i < R.v.Count; i++) R.v[i] = (R.v[i] - off) * k + V(0, 0, sp.shiftZ);
            return R;
        }

        static int Root(int[] p, int a) { while (p[a] != a) { p[a] = p[p[a]]; a = p[a]; } return a; }

        static Bounds[] Components(Raw R, out int[] of)
        {
            var map = new Dictionary<Vector3Int, int>(); var weld = new int[R.v.Count]; var par = new int[R.v.Count];
            for (int i = 0; i < weld.Length; i++) { par[i] = i; var p = R.v[i] * 2000f; var k = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z)); if (!map.TryGetValue(k, out int w)) map[k] = w = i; weld[i] = w; }
            foreach (var s in R.subs) for (int i = 0; i < s.t.Length; i += 3) { int a = Root(par, weld[s.t[i]]); par[Root(par, weld[s.t[i + 1]])] = a; par[Root(par, weld[s.t[i + 2]])] = a; }
            of = new int[weld.Length]; var b = new Bounds[weld.Length]; var has = new bool[weld.Length];
            for (int i = 0; i < weld.Length; i++) { int r = of[i] = Root(par, weld[i]); if (!has[r]) { b[r] = new Bounds(R.v[i], Vector3.zero); has[r] = true; } else b[r].Encapsulate(R.v[i]); }
            return b;
        }

        // ------------------------------------------------------------------ lettering
        /// <summary>Finds the texels that lie inside the box on the model and look like lettering, and fills them from the paint around them.</summary>
        static string EraseLetters(Spec sp, Raw R)
        {
            string log = "";
            foreach (var grp in sp.erase.GroupBy(e => e.mat))
            {
                var hit = R.subs.Where(s => s.m && (grp.Key[0] == '=' ? s.m.name == grp.Key.Substring(1) : s.m.name.Contains(grp.Key))).ToList(); if (hit.Count == 0) { log += " no material " + grp.Key; continue; }
                var tex = hit[0].m.GetTexture("baseColorTexture") as Texture2D; if (!tex) { log += " no texture " + grp.Key; continue; }
                string p = AssetDatabase.GetAssetPath(tex), orig = p + ".orig~";           // the untouched copy; Unity ignores names that end in ~
                if (!System.IO.File.Exists(orig)) System.IO.File.Copy(p, orig);
                var t = new Texture2D(2, 2); t.LoadImage(System.IO.File.ReadAllBytes(orig)); int W = t.width, Hh = t.height; var px = t.GetPixels32(); var mask = new bool[px.Length]; int n = 0;
                foreach (var e in grp) if (e.rect.y > 0f)
                        for (int y = (int)(e.rect.z * Hh); y < e.rect.w * Hh; y++) for (int x = (int)(e.rect.x * W); x < e.rect.y * W; x++) { int id = (Hh - 1 - y) * W + x; if (!mask[id] && e.letter(px[id])) { mask[id] = true; n++; } }
                foreach (var s in hit)
                    for (int i = 0; i < s.t.Length; i += 3)
                    {
                        Vector3 a = R.v[s.t[i]], b = R.v[s.t[i + 1]], c = R.v[s.t[i + 2]]; Vector2 ua = R.uv[s.t[i]], ub = R.uv[s.t[i + 1]], uc = R.uv[s.t[i + 2]];
                        var tb = new Bounds(a, Vector3.zero); tb.Encapsulate(b); tb.Encapsulate(c);
                        foreach (var e in grp)
                        {
                            if (e.rect.y > 0f || !tb.Intersects(e.box)) continue;
                            // glTFast already turned the UVs to Unity's bottom-left origin, the same as GetPixels32
                            Vector2 A = new Vector2(ua.x * W, ua.y * Hh), B = new Vector2(ub.x * W, ub.y * Hh), C = new Vector2(uc.x * W, uc.y * Hh);
                            int x0 = Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x))), x1 = Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x))), y0 = Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y))), y1 = Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y)));
                            float den = (B.y - C.y) * (A.x - C.x) + (C.x - B.x) * (A.y - C.y); if (Mathf.Abs(den) < 1e-6f || x1 - x0 > W * 2 || y1 - y0 > Hh * 2) continue;
                            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                                {
                                    float l0 = ((B.y - C.y) * (x + 0.5f - C.x) + (C.x - B.x) * (y + 0.5f - C.y)) / den, l1 = ((C.y - A.y) * (x + 0.5f - C.x) + (A.x - C.x) * (y + 0.5f - C.y)) / den, l2 = 1 - l0 - l1;
                                    if (l0 < -0.01f || l1 < -0.01f || l2 < -0.01f || !e.box.Contains(a * l0 + b * l1 + c * l2)) continue;
                                    int id = ((y % Hh + Hh) % Hh) * W + (x % W + W) % W; if (!mask[id] && e.letter(px[id])) { mask[id] = true; n++; }
                                }
                        }
                    }
                // grow the mask, then fill it from its edge inwards
                int gr = Mathf.Max(2, W / 700); for (int g = 0; g < gr; g++) { var m2 = (bool[])mask.Clone(); for (int y = 1; y < Hh - 1; y++) for (int x = 1; x < W - 1; x++) { int id = y * W + x; if (!mask[id] && (mask[id - 1] || mask[id + 1] || mask[id - W] || mask[id + W])) m2[id] = true; } mask = m2; }
                var todo = new List<int>(); for (int i = 0; i < mask.Length; i++) if (mask[i]) todo.Add(i);
                for (int it = 0; it < 600 && todo.Count > 0; it++)
                {
                    var next = new List<int>(); var set = new List<(int, Color32)>();
                    foreach (int id in todo)
                    {
                        int x = id % W, y = id / W, r = 0, gg = 0, b = 0, k = 0;
                        for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= W || yy >= Hh) continue; int q = yy * W + xx; if (mask[q]) continue; r += px[q].r; gg += px[q].g; b += px[q].b; k++; }
                        if (k == 0) next.Add(id); else set.Add((id, new Color32((byte)(r / k), (byte)(gg / k), (byte)(b / k), px[id].a)));
                    }
                    foreach (var (id, c) in set) { px[id] = c; mask[id] = false; }
                    if (set.Count == 0) break; todo = next;
                }
                t.SetPixels32(px); System.IO.File.WriteAllBytes(p, p.EndsWith(".png") ? t.EncodeToPNG() : t.EncodeToJPG(93)); UnityEngine.Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p);
                log += " " + grp.Key + " erased " + n + "px";
            }
            return log;
        }

        // ------------------------------------------------------------------ materials
        /// <summary>
        /// The source files mark paint, rubber and dirt as bare metal, which turns black in the shade.
        /// Paint is not a metal: this keeps the textures and gives the surface a believable response.
        /// </summary>
        static Material Paint(Spec sp, Material src)
        {
            if (!src) return null; string dir = "Assets/Amra/Site/Materials/Machines"; if (!AssetDatabase.IsValidFolder("Assets/Amra/Site/Materials")) AssetDatabase.CreateFolder("Assets/Amra/Site", "Materials"); if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Amra/Site/Materials", "Machines");
            string path = dir + "/" + sp.name + "_" + string.Concat(src.name.Select(c => char.IsLetterOrDigit(c) ? c : '_')) + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (!m) { m = new Material(src); AssetDatabase.CreateAsset(m, path); } else { m.shader = src.shader; m.CopyPropertiesFromMaterial(src); }
            string n = src.name; bool glass = m.renderQueue >= 2900;
            if (glass && sp.name == "Backhoe")
            {   // the whole machine came as one see-through material: solid instead, on the loader's opaque setup
                var solid = ((GameObject)AssetDatabase.LoadAssetAtPath<GameObject>(Src + "Loader/scene.gltf")).GetComponentInChildren<Renderer>(true).sharedMaterial; m.shader = solid.shader; m.CopyPropertiesFromMaterial(solid);
                foreach (var q in new[] { "baseColorTexture", "metallicRoughnessTexture", "normalTexture", "occlusionTexture" }) if (src.HasProperty(q) && m.HasProperty(q)) { m.SetTexture(q, src.GetTexture(q)); m.SetTextureScale(q, src.GetTextureScale(q)); m.SetTextureOffset(q, src.GetTextureOffset(q)); }
                foreach (var k in src.shaderKeywords) if (k.Contains("NORMAL") || k.Contains("METALLIC") || k.Contains("OCCLUSION")) m.EnableKeyword(k);
                m.SetFloat("metallicFactor", 1f); m.SetFloat("roughnessFactor", 1f); glass = false;
            }
            if (glass) { m.SetColor("baseColorFactor", new Color(0.30f, 0.36f, 0.38f, 0.38f)); m.SetFloat("metallicFactor", 0f); m.SetFloat("roughnessFactor", 0.08f); if (sp.name == "Tipper") { m.SetTexture("baseColorTexture", null); if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", Color.black); m.DisableKeyword("_EMISSIVE"); } }
            else
            {
                m.SetFloat("metallicFactor", m.GetFloat("metallicFactor") * 0.12f);
                if (sp.name == "Tipper") { m.SetColor("baseColorFactor", n.Contains("_D_") ? new Color(2.1f, 2.1f, 2.05f, 1f) : n.Contains("_A_") ? new Color(1.35f, 1.3f, 1.25f, 1f) : new Color(1.4f, 1.38f, 1.35f, 1f)); }
                if (sp.name == "Excavator" && m.GetTexture("baseColorTexture")) m.SetColor("baseColorFactor", new Color(1.75f, 1.7f, 1.6f, 1f));
                if (sp.name == "Bulldozer") m.SetColor("baseColorFactor", new Color(1.5f, 1.45f, 1.4f, 1f));
                if (sp.name == "Backhoe") m.SetColor("baseColorFactor", new Color(1.1f, 1.1f, 1.1f, 1f));
            }
            m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }

        // ------------------------------------------------------------------ bake
        public static string Bake(Spec sp)
        {
            var R = Load(sp); string outName = sp.outName ?? sp.name; string log = outName + ":";
            if (sp.erase.Count > 0) log += EraseLetters(sp, R);
            int[] of = null; Bounds[] comp = sp.components ? Components(R, out of) : null;
            var real = sp.parts.Where(p => p.name[0] != '=').ToList(); real.Add(new Part("Body", "", Vector3.zero, t => true));
            var idx = new Dictionary<string, int>(); for (int i = 0; i < real.Count; i++) idx[real[i].name] = i;
            var bags = new Dictionary<Material, List<int>>[real.Count]; for (int i = 0; i < bags.Length; i++) bags[i] = new Dictionary<Material, List<int>>();
            foreach (var s in R.subs)
            {
                string mn = s.m ? s.m.name : "";
                for (int i = 0; i < s.t.Length; i += 3)
                {
                    var tr = new Tri { path = s.path, mat = mn, c = (R.v[s.t[i]] + R.v[s.t[i + 1]] + R.v[s.t[i + 2]]) / 3f }; if (comp != null) tr.comp = comp[of[s.t[i]]];
                    if (sp.skip != null && sp.skip(tr)) continue;
                    int k = idx["Body"]; foreach (var p in sp.parts) if (p.rule(tr)) { k = idx[p.name.TrimStart('=')]; break; }
                    if (!bags[k].TryGetValue(s.m, out var l)) bags[k][s.m] = l = new List<int>(); l.Add(s.t[i]); l.Add(s.t[i + 1]); l.Add(s.t[i + 2]);
                }
            }
            foreach (var d in new[] { "Baked", "Prefabs" }) if (!AssetDatabase.IsValidFolder("Assets/Amra/Site/" + d)) AssetDatabase.CreateFolder("Assets/Amra/Site", d);
            var root = new GameObject(outName); var mc = root.AddComponent<Machine>(); mc.kind = sp.kind; mc.credit = sp.credit; mc.wheelRadius = sp.wheelRadius;
            var tf = new Dictionary<string, Transform>(); var wheels = new List<Transform>(); int total = 0; var all = new Bounds(); bool first = true;
            foreach (var p in real)
            {
                var go = new GameObject(p.name); var par = p.parent == "" ? root.transform : tf[p.parent]; go.transform.SetParent(par, false);
                go.transform.position = p.pivot; go.transform.rotation = p.rot; tf[p.name] = go.transform; if (p.name.StartsWith("Wheel_")) wheels.Add(go.transform);
                var bag = bags[idx[p.name]]; if (bag.Count == 0) { if (p.rule(new Tri { path = "", mat = "" }) || p.name.StartsWith("Wheel") || p.name.Contains("Ram") || p.name.Contains("Rod_") || p.name.Contains("Barrel")) log += " EMPTY " + p.name; continue; }
                var inv = Quaternion.Inverse(p.rot); var map = new Dictionary<int, int>(); var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var ta = new List<Vector4>(); var tl = new List<List<int>>();
                foreach (var kv in bag) { var o = new List<int>(kv.Value.Count); foreach (int i in kv.Value) { if (!map.TryGetValue(i, out int j)) { map[i] = j = v.Count; v.Add(inv * (R.v[i] - p.pivot)); n.Add(inv * R.n[i]); uv.Add(R.uv[i]); Vector3 q = inv * (Vector3)R.tan[i]; ta.Add(new Vector4(q.x, q.y, q.z, R.tan[i].w)); if (first) { all = new Bounds(R.v[i], Vector3.zero); first = false; } else all.Encapsulate(R.v[i]); } o.Add(j); } tl.Add(o); }
                var me = new Mesh { name = outName + "_" + p.name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                me.SetVertices(v); me.SetNormals(n); me.SetUVs(0, uv); me.SetTangents(ta); me.subMeshCount = tl.Count; for (int s = 0; s < tl.Count; s++) { me.SetTriangles(tl[s], s); total += tl[s].Count / 3; }
                me.RecalculateBounds();
                int tc = tl.Sum(x => x.Count) / 3; if (tc > 1500) MeshLodUtility.GenerateMeshLods(me, -1);
                string mp = OutMesh + outName + "_" + p.name + ".asset"; var had = AssetDatabase.LoadAssetAtPath<Mesh>(mp); if (had) { EditorUtility.CopySerialized(me, had); EditorUtility.SetDirty(had); UnityEngine.Object.DestroyImmediate(me); me = had; } else AssetDatabase.CreateAsset(me, mp);   // same asset, so prefabs keep their link
                go.AddComponent<MeshFilter>().sharedMesh = me; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = bag.Keys.Select(m => Paint(sp, m)).ToArray(); if (tc < 400) mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            Transform T(string q) => tf.TryGetValue(q, out var x) ? x : null;
            mc.wheels = wheels.ToArray(); mc.swing = T("Swing"); mc.boom = T("Boom"); mc.stick = T("Stick"); mc.bucket = T("Bucket"); mc.arm = T("Arm"); mc.shovel = T("Shovel"); mc.blade = T("Blade"); mc.bed = T("Bed"); mc.drum = T("Drum"); mc.rearBoom = T("RearBoom");
            var rams = new List<Machine.Ram>();
            foreach (var q in new[] { "BoomL", "BoomR", "Stick", "Bucket" }) if (T("Barrel_" + q)) rams.Add(new Machine.Ram { barrel = T("Barrel_" + q), rod = T("Rod_" + q) });
            if (T("Ram_Blade")) { var end = new GameObject("RamEnd").transform; end.SetParent(T("Blade"), false); end.position = V(0, 0.6f, 2.15f); rams.Add(new Machine.Ram { barrel = T("Ram_Blade"), rod = end }); }
            mc.rams = rams.ToArray();
            // the player bumps into the body; the arm above stays free
            var bc = root.AddComponent<BoxCollider>(); float zl = sp.kind == MachineKind.Excavator ? 3.6f : all.max.z, zb = sp.kind == MachineKind.Excavator ? -3.4f : all.min.z;
            bc.center = V(0, 1.5f, (zl + zb) / 2); bc.size = V(Mathf.Min(3f, all.size.x), 2.6f, zl - zb); mc.length = zl - zb;
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            PrefabUtility.SaveAsPrefabAsset(root, OutPrefab + outName + ".prefab"); UnityEngine.Object.DestroyImmediate(root);
            return log + " tris " + total / 1000 + "k size " + all.size.ToString("F2") + " parts " + string.Join(" ", real.Select(p => p.name + ":" + bags[idx[p.name]].Values.Sum(x => x.Count) / 3));
        }

        public static string BakeAll(string only = null)
        {
            var sb = new StringBuilder(); foreach (var s in Specs()) if (only == null || only == (s.outName ?? s.name)) sb.AppendLine(Bake(s)); AssetDatabase.SaveAssets(); return sb.ToString();
        }
    }
}
