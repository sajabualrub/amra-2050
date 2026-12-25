using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>Small mesh builder for the water project: boxes, pipes, drums and discs, one submesh per material.</summary>
    public class WaterMesh
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<Material> mats = new List<Material>(); readonly List<List<int>> tris = new List<List<int>>();
        List<int> T(Material m) { int i = mats.IndexOf(m); if (i < 0) { i = mats.Count; mats.Add(m); tris.Add(new List<int>()); } return tris[i]; }
        int V(Vector3 p, Vector3 nn, float a, float b) { v.Add(p); n.Add(nn); uv.Add(new Vector2(a, b)); return v.Count - 1; }
        void Tri(List<int> t, int a, int b, int c) { t.Add(a); if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a] + n[b] + n[c]) < 0f) { t.Add(c); t.Add(b); } else { t.Add(b); t.Add(c); } }
        void Quad(List<int> t, int a, int b, int c, int d) { Tri(t, a, b, c); Tri(t, a, c, d); }

        public WaterMesh Box(Material m, Vector3 c, Vector3 s, Quaternion? rot = null, float k = 0.5f)
        {
            var q = rot ?? Quaternion.identity; var t = T(m); Vector3 h = s / 2f;
            foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 a = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up, b = Vector3.Cross(d, a), f = Vector3.Scale(d, h), ea = Vector3.Scale(a, h), eb = Vector3.Scale(b, h); float ua = ea.magnitude * 2f * k, ub = eb.magnitude * 2f * k; Vector3 nn = q * d;
                Quad(t, V(c + q * (f - ea - eb), nn, 0, 0), V(c + q * (f + ea - eb), nn, 0, ua), V(c + q * (f + ea + eb), nn, ub, ua), V(c + q * (f - ea + eb), nn, ub, 0));
            }
            return this;
        }

        /// <summary>Masonry box: the courses run on from one piece to the next, because the picture is laid by position.</summary>
        public WaterMesh Stone(Material m, float x0, float x1, float y0, float y1, float z0, float z1, float k = 0.45f)
        {
            var t = T(m); Vector3 a = new Vector3(x0, y0, z0), b = new Vector3(x1, y1, z1); int P(float x, float y, float z, Vector3 n) => V(new Vector3(x, y, z), n, (Mathf.Abs(n.x) > 0.5f ? z : x) * k, (Mathf.Abs(n.y) > 0.5f ? z : y) * k);
            foreach (float s in new[] { 0f, 1f }) { float x = s < 0.5f ? a.x : b.x, y = s < 0.5f ? a.y : b.y, z = s < 0.5f ? a.z : b.z, d = s * 2f - 1f; Vector3 nx = new Vector3(d, 0, 0), ny = new Vector3(0, d, 0), nz = new Vector3(0, 0, d); Quad(t, P(x, a.y, a.z, nx), P(x, b.y, a.z, nx), P(x, b.y, b.z, nx), P(x, a.y, b.z, nx)); Quad(t, P(a.x, y, a.z, ny), P(b.x, y, a.z, ny), P(b.x, y, b.z, ny), P(a.x, y, b.z, ny)); Quad(t, P(a.x, a.y, z, nz), P(b.x, a.y, z, nz), P(b.x, b.y, z, nz), P(a.x, b.y, z, nz)); }
            return this;
        }
        /// <summary>The part of a wall over an arch, wall running along x: from the arch line up to y1.</summary>
        public WaterMesh Arch(Material m, Material inner, float x0, float x1, float spring, float rise, float y1, float z0, float z1, float k = 0.45f, int seg = 20)
        {
            var t = T(m); var t2 = T(inner); float c = (x0 + x1) / 2f, h = (x1 - x0) / 2f; float Y(float x) { float q = Mathf.Clamp((x - c) / h, -1f, 1f); return spring + rise * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)); }
            for (int i = 0; i < seg; i++)
            {
                float a = c - h * Mathf.Cos(Mathf.PI * i / seg), b = c - h * Mathf.Cos(Mathf.PI * (i + 1) / seg), ya = Y(a), yb = Y(b);
                foreach (float z in new[] { z0, z1 }) { Vector3 n = z == z0 ? Vector3.back : Vector3.forward; Quad(t, V(new Vector3(a, ya, z), n, a * k, ya * k), V(new Vector3(b, yb, z), n, b * k, yb * k), V(new Vector3(b, y1, z), n, b * k, y1 * k), V(new Vector3(a, y1, z), n, a * k, y1 * k)); }
                Vector3 s = new Vector3(c - (a + b) / 2f, -h * 0.7f, 0).normalized; Quad(t2, V(new Vector3(a, ya, z0), s, a * k, z0 * k), V(new Vector3(b, yb, z0), s, b * k, z0 * k), V(new Vector3(b, yb, z1), s, b * k, z1 * k), V(new Vector3(a, ya, z1), s, a * k, z1 * k));
            }
            return this;
        }
        /// <summary>A flat card (leaves, grilles), seen from both sides when its material is.</summary>
        public WaterMesh Card(Material m, Vector3 c, Vector3 right, Vector3 up, Vector3? normal = null, float u = 1f, float w = 1f, float u0 = 0f, float w0 = 0f)
        {
            var t = T(m); Vector3 n = normal ?? Vector3.Cross(up, right).normalized; int a = V(c - right - up, n, u0, w0), b = V(c + right - up, n, u0 + u, w0), d = V(c + right + up, n, u0 + u, w0 + w), e = V(c - right + up, n, u0, w0 + w); t.Add(a); t.Add(e); t.Add(d); t.Add(a); t.Add(d); t.Add(b); return this;
        }
        /// <summary>The lining of a pipe along a path, seen from within; the picture runs on with the length.</summary>
        public WaterMesh Tunnel(Material m, IList<Vector3> p, float r, int seg = 32, float k = 0.33f)
        {
            var t = T(m); int st = v.Count; float run = 0f; for (int i = 0; i < p.Count; i++)
            {
                Vector3 d = (p[Mathf.Min(i + 1, p.Count - 1)] - p[Mathf.Max(i - 1, 0)]).normalized, s = Vector3.Cross(Vector3.up, d).normalized, u = Vector3.Cross(d, s); if (i > 0) run += (p[i] - p[i - 1]).magnitude;
                for (int j = 0; j <= seg; j++) { float g = j * 2f * Mathf.PI / seg; Vector3 q = s * Mathf.Cos(g) + u * Mathf.Sin(g); V(p[i] + q * r, -q, Mathf.Round(2f * Mathf.PI * r * k) * j / seg, run * k); }
            }
            for (int i = 0; i + 1 < p.Count; i++) for (int j = 0; j < seg; j++) { int a = st + i * (seg + 1) + j; Quad(t, a, a + seg + 1, a + seg + 2, a + 1); } return this;
        }
        /// <summary>One loose four-sided piece with its own normal.</summary>
        public WaterMesh Face(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float k = 0.4f) { var t = T(m); Vector3 r = (b - a).normalized, u = Vector3.Cross(n, r); int I(Vector3 p) => V(p, n, Vector3.Dot(p, r) * k, Vector3.Dot(p, u) * k); Quad(t, I(a), I(b), I(c), I(d)); return this; }

        /// <summary>Round bar, pipe or cone between two points. inside: seen from within.</summary>
        public WaterMesh Pipe(Material m, Vector3 a, Vector3 b, float ra, float rb = -1f, int seg = 20, bool caps = true, bool inside = false, float k = 0.5f)
        {
            if (rb < 0f) rb = ra; var t = T(m); Vector3 d = (b - a).normalized, s = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, u = Vector3.Cross(s, d); int st = v.Count; float L = (b - a).magnitude, sg = inside ? -1f : 1f;
            for (int i = 0; i <= seg; i++) { float g = i * 2f * Mathf.PI / seg; Vector3 r = s * Mathf.Cos(g) + u * Mathf.Sin(g), nn = (r * L + d * (ra - rb)).normalized * sg; float x = i / (float)seg * 2f * Mathf.PI * Mathf.Max(ra, rb) * k; V(a + r * ra, nn, x, 0); V(b + r * rb, nn, x, L * k); }
            for (int i = 0; i < seg; i++) { int j = st + i * 2; Quad(t, j, j + 1, j + 3, j + 2); }
            if (caps) { Cap(t, a, -d * sg, s, u, ra, seg, k); Cap(t, b, d * sg, s, u, rb, seg, k); } return this;
        }
        void Cap(List<int> t, Vector3 c, Vector3 nn, Vector3 s, Vector3 u, float r, int seg, float k) { if (r < 0.002f) return; int o = V(c, nn, 0, 0), st = v.Count; for (int i = 0; i <= seg; i++) { float g = i * 2f * Mathf.PI / seg; Vector3 q = s * Mathf.Cos(g) + u * Mathf.Sin(g); V(c + q * r, nn, Mathf.Cos(g) * r * k, Mathf.Sin(g) * r * k); } for (int i = 0; i < seg; i++) Tri(t, o, st + i, st + i + 1); }

        /// <summary>Upright ring wall (tank, basin rim).</summary>
        public WaterMesh Ring(Material m, Vector3 c, float r, float w, float h, int seg = 48)
        {
            Vector3 top = c + Vector3.up * h; Pipe(m, c, top, r, r, seg, false); Pipe(m, c, top, r - w, r - w, seg, false, true); var t = T(m); int st = v.Count;
            for (int i = 0; i <= seg; i++) { float g = i * 2f * Mathf.PI / seg; var d = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); V(top + d * r, Vector3.up, g * r * 0.5f, 0); V(top + d * (r - w), Vector3.up, g * r * 0.5f, w * 0.5f); }
            for (int i = 0; i < seg; i++) { int j = st + i * 2; Quad(t, j, j + 1, j + 3, j + 2); } return this;
        }
        public WaterMesh Disc(Material m, Vector3 c, float r, int seg = 48) { Cap(T(m), c, Vector3.up, Vector3.right, Vector3.forward, r, seg, 0.5f); return this; }
        /// <summary>Shallow dome.</summary>
        public WaterMesh Dome(Material m, Vector3 c, float r, float h, int seg = 48)
        {
            const int N = 7; for (int i = 0; i < N; i++) { float a = i / (float)N * Mathf.PI / 2f, b = (i + 1) / (float)N * Mathf.PI / 2f; Pipe(m, c + Vector3.up * Mathf.Sin(a) * h, c + Vector3.up * Mathf.Sin(b) * h, r * Mathf.Cos(a), Mathf.Max(0.001f, r * Mathf.Cos(b)), seg, false); } return this;
        }

        public GameObject Make(string name, Transform parent, Vector3 at)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.position = at; var m = new Mesh { name = name }; if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = mats.Count; for (int i = 0; i < mats.Count; i++) m.SetTriangles(tris[i], i, false); m.RecalculateBounds(); m.RecalculateTangents();
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray(); return g;
        }
    }
}
