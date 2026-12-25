using UnityEngine;

namespace Amra
{
    /// <summary>The raised ground of the water project. The trench and the pond are redrawn while they are dug and filled.</summary>
    public class WaterGround : MonoBehaviour
    {
        public const float H = 2.6f, X0 = 210f, X1 = 318f, Z0 = -54f, Z1 = 54f, TrenchZ = -6f, Depth = 2.2f; const float S = 0.5f;
        public float dig = 298f, fill = 230f, pond, hole; public float holeX = 265f;      // dig: open east of this x; fill: closed west of this x
        public MeshCollider floor, trench, basin; class Patch { public Rect r; public Mesh m; public MeshCollider c; public Vector3[] v, n; public int nx, nz; } Patch tp, bp; float drawn = -1f, baked = -1f, nextDraw, nextBake;

        static float K(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        static float Bumps(float x, float z) => (Mathf.PerlinNoise(x * 0.11f + 31f, z * 0.11f + 7f) - 0.5f) * 0.16f + (Mathf.PerlinNoise(x * 0.6f, z * 0.6f) - 0.5f) * 0.045f;
        static float Base(float x, float z)
        {
            float e = Mathf.Min(Mathf.Min(x - X0, X1 - x), Mathf.Min(z - Z0, Z1 - z)); float up = K(0f, 12f, e), flat = K(236f, 242f, x) * K(9f, 11f, z) + K(222f, 224f, x) * K(240f, 238f, x); return up * H + Bumps(x, z) * up * (1f - 0.8f * Mathf.Clamp01(flat)) - 0.06f * (1f - up);
        }
        float Open(float x) => Mathf.Clamp01((x - 236f) / 7f) * K(297.4f, 296f, x) * K(dig, dig + 2.5f, x) * (1f - K(fill, fill - 3f, x));

        public float At(float x, float z)
        {
            if (x < X0 || x > X1 || z < Z0 || z > Z1) return 0f; float y = Base(x, z);
            if (x > 234f && x < 299f && z > -14f && z < 4f)
            {
                float o = Open(x), d = Mathf.Abs(z - TrenchZ); y -= Depth * o * K(1.95f, 0.95f, d); float s = Mathf.Abs(z + 10.4f) / 1.7f; if (s < 1f) y += 0.95f * o * (1f - s * s) * (0.85f + 0.3f * Mathf.PerlinNoise(x * 0.5f, 3f));
                if (hole > 0f) { float q = new Vector2((x - holeX) / 1.5f, (z - TrenchZ) / 1.25f).magnitude; y -= Depth * 0.8f * hole * K(1.35f, 0.75f, q); }
            }
            if (pond > 0f && x > 240f && x < 260f && z > -40f && z < -20f) y -= 1.7f * pond * K(8.6f, 4.6f, new Vector2(x - 250f, z + 30f).magnitude);
            return y;
        }
        Vector3 Normal(float x, float z) { const float e = 0.25f; return new Vector3(At(x - e, z) - At(x + e, z), 2f * e, At(x, z - e) - At(x, z + e)).normalized; }

        public void Build(Material ground, Material soil)
        {
            tp = new Patch { r = new Rect(234, -14, 65, 18) }; bp = new Patch { r = new Rect(240, -40, 20, 20) }; floor = Sheet("Ground", new Rect(X0, Z0, X1 - X0, Z1 - Z0), ground, 0.06f, null); trench = Sheet("TrenchGround", tp.r, ground, 0.06f, tp); basin = Sheet("PondGround", bp.r, ground, 0.06f, bp);
        }

        MeshCollider Sheet(string name, Rect r, Material m, float tile, Patch p)
        {
            int nx = Mathf.RoundToInt(r.width / S), nz = Mathf.RoundToInt(r.height / S), w = nx + 1; var v = new Vector3[w * (nz + 1)]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var t = new System.Collections.Generic.List<int>(nx * nz * 6);
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) { float x = r.x + i * S, z = r.y + j * S; int k = j * w + i; v[k] = new Vector3(x, At(x, z), z); n[k] = Normal(x, z); uv[k] = new Vector2(x, z) * tile; }
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { var c = new Vector2(r.x + (i + 0.5f) * S, r.y + (j + 0.5f) * S); if (p == null && (tp.r.Contains(c) || bp.r.Contains(c))) continue; int k = j * w + i; t.Add(k); t.Add(k + w); t.Add(k + 1); t.Add(k + 1); t.Add(k + w); t.Add(k + w + 1); }
            var g = new GameObject(name); g.transform.SetParent(transform, false); var mesh = new Mesh { name = name }; mesh.vertices = v; mesh.normals = n; mesh.uv = uv; mesh.SetTriangles(t, 0); mesh.RecalculateTangents(); mesh.RecalculateBounds(); g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m; var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = mesh;
            if (p != null) { mesh.MarkDynamic(); p.m = mesh; p.c = mc; p.v = v; p.n = n; p.nx = nx; p.nz = nz; } return mc;
        }

        void Draw(Patch p) { for (int i = 0; i < p.v.Length; i++) { var q = p.v[i]; q.y = At(q.x, q.z); p.v[i] = q; p.n[i] = Normal(q.x, q.z); } p.m.vertices = p.v; p.m.normals = p.n; p.m.RecalculateBounds(); }

        /// <summary>Redraws what changed, a few times a second at most.</summary>
        public void Refresh(bool now)
        {
            float key = dig * 1.37f + fill * 7.1f + pond * 311f + hole * 97f + holeX; if (!now && Time.time < nextDraw) return;
            if (now || Mathf.Abs(key - drawn) > 0.02f) { drawn = key; nextDraw = Time.time + 0.12f; Draw(tp); Draw(bp); }
            if (now || Mathf.Abs(baked - drawn) > 0.02f && Time.time > nextBake) { baked = drawn; nextBake = Time.time + 0.9f; tp.c.sharedMesh = tp.m; bp.c.sharedMesh = bp.m; }
        }
    }
}
