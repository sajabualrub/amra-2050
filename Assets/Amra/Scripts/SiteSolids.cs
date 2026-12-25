using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Makes the building site solid: steel, formwork, props, hoist, cabins and people all block the way, for the player and for the crew.
    /// Also closes the work area while the crew builds or pours, so nobody can walk into it.
    /// The added colliders sit on the Ignore Raycast layer: they stop people but do not push the camera about.
    /// </summary>
    public class SiteSolids : MonoBehaviour
    {
        const int Quiet = 2; const float R = 0.3f;
        class Late { public Collider c; public SitePieces.Piece p; }

        SiteWork site; Transform player; readonly HashSet<Collider> hard = new HashSet<Collider>(); readonly List<Late> late = new List<Late>(); readonly Collider[] hits = new Collider[24];
        BoxCollider gate; Transform tape; Mesh tapeMesh; float tapeKey = float.NaN;
        public bool Closed { get; private set; }
        public Vector4 Zone { get; private set; }

        public void Init(SiteWork w, Transform who, Machine[] machines)
        {
            site = w; player = who; var by = new Dictionary<string, GameObject>(); foreach (var p in w.pieces.pieces) if (p.go && !by.ContainsKey(p.go.name)) by[p.go.name] = p.go;
            foreach (var p in w.pieces.pieces)
            {
                if (!p.go) continue; string n = p.go.name;
                if (n.StartsWith("SlabFresh_")) p.offAt = 0f; else if (n.StartsWith("Slab_") && n != "Slab_8") p.a = p.b = 0f;      // set concrete before anybody walks on it
                var had = p.go.GetComponentsInChildren<Collider>(true);
                if (had.Length > 0) { if (!Floor(n)) foreach (var c in had) if (c.name != "Ramp") hard.Add(c); continue; }
                if (n.StartsWith("Starters_")) { int k = int.Parse(n.Substring(9)) + 1; for (int z = 0; z < 4; z++) Columns(p.go, by, "F" + k + "_Columns" + z, 1.4f, 0.6f); }
                else if (n == "RaftStarters") for (int z = 0; z < 4; z++) Columns(p.go, by, "F1_Columns" + z, 1.4f, 0.6f);
                else if (n.Contains("_Cage")) Columns(p.go, by, n.Replace("_Cage", "_Columns"), 0f, 0.6f);
                else if (n.Contains("_Form")) Columns(p.go, by, n.Replace("_Form", "_Columns"), 0f, 0.8f);
                else if (n == "RaftFresh" || n == "Hoist" || n == "TotalStation" || n.StartsWith("Form_") || n.StartsWith("Yard_")) Block(p.go, n != "RaftFresh");
                else if (n.Contains("_Props")) late.Add(new Late { c = Shape(p.go), p = p });
                else if (n == "Climber" || n == "RoofPlant" || n == "RoofGarden" || n.StartsWith("Solar") || n.StartsWith("Crown_")) Shape(p.go);
                else if (n == "Palm") { var g = Child(p.go); var c = g.AddComponent<CapsuleCollider>(); c.radius = 0.28f; c.height = 6f; c.center = Vector3.up * 3f; hard.Add(c); }
            }
            foreach (var m in machines) if (m) foreach (var c in m.GetComponentsInChildren<Collider>(true)) hard.Add(c);
            var common = w.transform.Find("SiteCommon"); if (common) foreach (var q in new[] { "SiteDressing", "Cabins", "TowerCrane" }) { var t = common.Find(q); if (t) Shape(t.gameObject); }
            foreach (Transform t in w.transform) if (t.name.StartsWith("Fence")) foreach (var c in t.GetComponents<Collider>()) hard.Add(c);
            foreach (var c in w.crew) if (c) { c.gameObject.layer = Quiet; var b = c.gameObject.AddComponent<CapsuleCollider>(); b.radius = R; b.height = 1.8f; b.center = Vector3.up * 0.9f; var rb = c.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false; }

            var gg = new GameObject("ClosedArea") { layer = Quiet }; gg.transform.SetParent(transform, false); gate = gg.AddComponent<BoxCollider>(); gate.enabled = false;
            var tg = new GameObject("BarrierTape"); tg.transform.SetParent(transform, false); tape = tg.transform; tapeMesh = new Mesh { name = "BarrierTape" }; tg.AddComponent<MeshFilter>().sharedMesh = tapeMesh; Material Mat(Color c) { var m = new Material(w.ringMaterial); m.SetColor("_BaseColor", c); return m; }
            var mr = tg.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { Mat(new Color(0.62f, 0.05f, 0.04f)), Mat(new Color(0.6f, 0.6f, 0.58f)) }; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tg.SetActive(false);
        }

        static bool Floor(string n) => n.StartsWith("Slab") || n == "Raft" || n == "Blinding" || n == "Garden";
        static GameObject Child(GameObject go) { var g = new GameObject("Solid") { layer = Quiet }; g.transform.SetParent(go.transform, false); return g; }

        void Columns(GameObject go, Dictionary<string, GameObject> by, string from, float height, float min)
        {
            if (!by.TryGetValue(from, out var src)) return; var g = Child(go);
            foreach (var b in src.GetComponents<BoxCollider>()) { var c = g.AddComponent<BoxCollider>(); Vector3 at = b.center, s = b.size; if (height > 0f) { s.y = height; at.y = height / 2f; } s.x = Mathf.Max(s.x, min); s.z = Mathf.Max(s.z, min); c.center = height > 0f ? new Vector3(at.x + src.transform.localPosition.x - go.transform.localPosition.x, at.y, at.z + src.transform.localPosition.z - go.transform.localPosition.z) : at; c.size = s; hard.Add(c); }
        }

        void Block(GameObject go, bool wall) { var mf = go.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) return; var c = Child(go).AddComponent<BoxCollider>(); c.center = mf.sharedMesh.bounds.center; c.size = mf.sharedMesh.bounds.size; if (wall) hard.Add(c); }
        Collider Shape(GameObject go) { var mf = go.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) return null; var c = Child(go).AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; hard.Add(c); return c; }

        // ------------------------------------------------------------------ the crew walks round things
        public bool Free(Vector3 p)
        {
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.6f, p + Vector3.up * 1.5f, R - 0.02f, hits, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (hard.Contains(hits[i])) return false; return true;
        }

        /// <summary>One step of a walking person: straight on, or round the obstacle on their preferred side.</summary>
        public Vector3 Walk(Vector3 from, Vector3 to, float side)
        {
            if (Free(to) || !Free(from)) return to; Vector3 d = to - from;
            foreach (float a in new[] { 35f, 70f, 100f, -35f, -70f, -100f }) { Vector3 q = from + Quaternion.Euler(0, a * side, 0) * d; if (Free(q)) return q; }
            return from;
        }

        /// <summary>People do not stand inside each other or inside the player.</summary>
        public Vector3 Apart(SiteWorker me, Vector3 p)
        {
            Vector3 q = p; void Off(Vector3 o, float r) { Vector3 d = q - o; if (Mathf.Abs(d.y) > 1.5f) return; d.y = 0f; float m = d.magnitude; if (m < r) q += (m > 0.01f ? d / m : me.transform.right) * (r - m); }
            foreach (var w in site.crew) if (w && w != me) Off(w.transform.position, 0.66f); if (player && player.gameObject.activeInHierarchy) Off(player.position, 0.72f);
            return q == p || Free(q) || !Free(p) ? q : p;
        }

        // ------------------------------------------------------------------ the closed work area
        public static bool In(Vector4 z, Vector3 p, float grow = 0f) => p.x > z.x - grow && p.x < z.y + grow && p.z > z.z - grow && p.z < z.w + grow;

        /// <summary>zone: x0, x1, z0, z1. tapeZ: where the red and white tape runs, 0 = none.</summary>
        public void Close(bool on, Vector4 zone, float tapeZ)
        {
            Closed = on; Zone = zone; bool block = on && player && !In(zone, player.position, 0.3f);
            if (on) { gate.transform.position = Vector3.zero; gate.center = new Vector3((zone.x + zone.y) / 2f, 17f, (zone.z + zone.w) / 2f); gate.size = new Vector3(zone.y - zone.x, 46f, zone.w - zone.z); }
            if (gate.enabled != block) gate.enabled = block;
            bool t = on && tapeZ != 0f; if (tape.gameObject.activeSelf != t) tape.gameObject.SetActive(t); if (t && !Mathf.Approximately(tapeKey, tapeZ)) { tapeKey = tapeZ; Tape(tapeZ); }
        }

        void Tape(float z)
        {
            var v = new List<Vector3>(); var a = new List<int>(); var b = new List<int>();
            void Box(List<int> t, Vector3 c, Vector3 h) { int s = v.Count; for (int i = 0; i < 8; i++) v.Add(c + Vector3.Scale(h, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); foreach (int i in new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }) t.Add(s + i); }
            for (float x = 35f; x <= 82.1f; x += 3.9f)
            {
                if (x > 67f && x < 74f) continue; float y = Mathf.Max(SiteWork.Ground(new Vector3(x, 0, z)), site.groundY); Box(a, new Vector3(x, y + 0.55f, z), new Vector3(0.03f, 0.55f, 0.03f)); Box(b, new Vector3(x, y + 0.04f, z), new Vector3(0.2f, 0.04f, 0.2f));
                if (x + 3.9f > 82.1f || x + 3.9f > 67f && x < 67f) continue; for (int i = 0; i < 13; i++) foreach (float h in new[] { 0.62f, 1.02f }) Box(i % 2 == 0 ? a : b, new Vector3(x + 0.15f + i * 0.3f, y + h, z), new Vector3(0.15f, 0.04f, 0.006f));
            }
            tapeMesh.Clear(); tapeMesh.SetVertices(v); tapeMesh.subMeshCount = 2; tapeMesh.SetTriangles(a, 0); tapeMesh.SetTriangles(b, 1); tapeMesh.RecalculateBounds();
        }

        /// <summary>Props only become solid once they stand (their mesh stretches while it rises).</summary>
        public void Tick(int step, float q) { foreach (var l in late) if (l.c) { bool on = step > l.p.on || step == l.p.on && q >= l.p.b; if (l.c.enabled != on) l.c.enabled = on; } }
    }
}
