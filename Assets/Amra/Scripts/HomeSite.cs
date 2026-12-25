using System;
using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>What is seen of the water story: a Jordanian stone house with its neighbours, as it stands in 2026 and as Amra pictures it in 2050.</summary>
    public partial class WaterStory
    {
        /// <summary>Corner of the home's own drawing (metres); its front door looks south, to the water project.</summary>
        public static readonly Vector3 O = new Vector3(230f, 0.16f, 92f);
        const float FloorTop = 2.83f, X0 = -0.62f, X1 = 7.12f, Z0 = -6.62f, Z1 = 4.68f, T = 0.32f;
        class Change { public float year; public Transform t; public bool leaves; public Vector3 size; }
        readonly List<Change> changes = new List<Change>(); Transform root, ring, arrow; Light porch, room; float shownYear = 2026f; Material dark, clean, glowBlue, earth, olive, screen; Mesh shellMesh; GameObject stream; readonly Dictionary<int, AudioClip> tones = new Dictionary<int, AudioClip>(); AudioSource ear, hiss;

        static WaterMesh New => new WaterMesh();
        static Material Tint(Material m, Color c, float smooth = -1f, float metal = -1f) { var n = new Material(m); n.SetColor("_BaseColor", c); if (smooth >= 0f) n.SetFloat("_Smoothness", smooth); if (metal >= 0f) n.SetFloat("_Metallic", metal); return n; }
        static void On(GameObject g, bool on) { if (g && g.activeSelf != on) g.SetActive(on); }
        GameObject G(string name, WaterMesh m, Vector3 local, bool solid = false, Transform parent = null) { var g = m.Make(name, parent ? parent : root, (parent ? parent.position : O) + local); if (solid) g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh; return g; }
        GameObject Put(GameObject prefab, Vector3 local, float yaw = 0f, float scale = 1f, bool solid = false) { var g = Instantiate(prefab, root); g.name = prefab.name; g.transform.position = O + local; g.transform.rotation = Quaternion.Euler(0, yaw, 0); g.transform.localScale = Vector3.one * scale; if (solid) g.AddComponent<BoxCollider>(); return g; }
        /// <summary>Appears (or goes) when the story reaches this year.</summary>
        GameObject In(float year, GameObject g, bool leaves = false) { changes.Add(new Change { year = year, t = g.transform, leaves = leaves, size = g.transform.localScale }); return g; }
        void SetYear(float y) { shownYear = y; foreach (var c in changes) { float k = Mathf.Clamp01((y - c.year) / 0.9f); if (c.leaves) k = 1f - k; On(c.t.gameObject, k > 0.01f); float s = k >= 1f ? 1f : Mathf.SmoothStep(0f, 1f, k) * (1f + 0.08f * Mathf.Sin(k * Mathf.PI)); c.t.localScale = c.size * Mathf.Max(0.02f, s); } }

        void BuildSite()
        {
            root = new GameObject("WaterStorySite").transform; root.SetParent(transform, false); var w = water;
            clean = Tint(w.water, new Color(0.05f, 0.34f, 0.46f), 0.95f); dark = Tint(w.solar, new Color(0.03f, 0.045f, 0.055f), 0.92f, 0.1f); glowBlue = Tint(w.mark, new Color(0.15f, 1.1f, 2.4f)); earth = Tint(soil, new Color(0.8f, 0.7f, 0.58f)); olive = Tint(leaves, new Color(1.05f, 1.12f, 0.98f)); roofMat = Tint(roofMat, new Color(0.62f, 0.6f, 0.56f)); screen = Tint(mashrabiya, new Color(0.42f, 0.25f, 0.13f));
            Shell(); Inside(); Yard(); Street(); Future(); Marks();
            ear = gameObject.AddComponent<AudioSource>(); ear.spatialBlend = 0f; ear.playOnAwake = false; hiss = Noise("StoryHiss"); SetYear(2026f);
        }

        // ------------------------------------------------------------------ the stone house
        /// <summary>Wall along z (x0..x1 thick) with square openings (z0, z1, y0, y1).</summary>
        static void WallZ(WaterMesh m, Material s, float x0, float x1, float z0, float z1, float top, params Vector4[] open)
        {
            float at = z0; Array.Sort(open, (a, b) => a.x.CompareTo(b.x)); foreach (var o in open) { m.Stone(s, x0, x1, 0, top, at, o.x); if (o.z > 0f) m.Stone(s, x0, x1, 0, o.z, o.x, o.y); m.Stone(s, x0, x1, o.w, top, o.x, o.y); at = o.y; } m.Stone(s, x0, x1, 0, top, at, z1);
        }
        static void WallX(WaterMesh m, Material s, float z0, float z1, float x0, float x1, float top, params Vector4[] open)
        {
            float at = x0; Array.Sort(open, (a, b) => a.x.CompareTo(b.x)); foreach (var o in open) { m.Stone(s, at, o.x, 0, top, z0, z1); if (o.z > 0f) m.Stone(s, o.x, o.y, 0, o.z, z0, z1); m.Stone(s, o.x, o.y, o.w, top, z0, z1); at = o.y; } m.Stone(s, at, x1, 0, top, z0, z1);
        }

        void Shell()
        {
            const float top = 2.55f; var m = New; var s = stone; Vector4 w1 = new Vector4(-2.98f, -1.98f, 0.4f, 2.1f), w2 = new Vector4(-6.09f, -5.09f, 0.4f, 2.1f);
            WallZ(m, s, X0, X0 + T, Z0, Z1, top, w1, w2); WallZ(m, s, X1 - T, X1, Z0, Z1, top);
            WallX(m, s, Z0, Z0 + T, X0 + T, 2.9f, top); WallZ(m, s, 2.58f, 2.9f, Z0 + T, -5.1f, top); WallX(m, s, -5.42f, -5.1f, 2.9f, X1 - T, top, new Vector4(5.6f, 6.72f, 0f, 2.12f));
            WallX(m, s, Z1 - T, Z1, 3.0f, X1 - T, top, new Vector4(3.61f, 4.61f, 0.4f, 2.1f)); WallZ(m, s, 3.0f, 3.32f, 3.6f, Z1 - T, top); WallX(m, s, 3.32f, 3.62f, X0 + T, 3.0f, top, new Vector4(0.2f, 2.64f, 0f, 2.12f));
            // two arches before the front door, one before the dining room
            m.Stone(s, 2.9f, 3.12f, 0, top, Z0, Z0 + T).Stone(s, 4.7f, 5.06f, 0, top, Z0, Z0 + T).Stone(s, 6.64f, X1 - T, 0, top, Z0, Z0 + T).Arch(s, honed, 3.12f, 4.7f, 1.55f, 0.72f, top, Z0, Z0 + T).Arch(s, honed, 5.06f, 6.64f, 1.55f, 0.72f, top, Z0, Z0 + T);
            m.Stone(s, X0 + T, -0.02f, 0, top, Z1 - T, Z1).Stone(s, 2.72f, 3.0f, 0, top, Z1 - T, Z1).Arch(s, honed, -0.02f, 2.72f, 1.5f, 0.78f, top, Z1 - T, Z1);
            foreach (var (a, b) in new[] { (3.12f, 4.7f), (5.06f, 6.64f) }) foreach (float x in new[] { a, b }) m.Box(honed, new Vector3(x, 1.5f, Z0 + T / 2), new Vector3(0.12f, 0.1f, T + 0.08f), null, 1f);
            // floor, plinth, roof, cornice, parapet, coping
            m.Stone(honed, X0 - 0.06f, X1 + 0.06f, -0.3f, -0.012f, Z0 - 0.06f, Z1 + 0.06f).Stone(honed, X0 - 0.045f, X0, -0.012f, 0.34f, Z0 - 0.045f, Z1 + 0.045f).Stone(honed, X1, X1 + 0.045f, -0.012f, 0.34f, Z0 - 0.045f, Z1 + 0.045f).Stone(honed, X0, 3.12f, -0.012f, 0.34f, Z0 - 0.045f, Z0).Stone(honed, 3.0f, X1, -0.012f, 0.34f, Z1, Z1 + 0.045f);
            m.Stone(roofMat, X0 + 0.02f, X1 - 0.02f, top, FloorTop, Z0 + 0.02f, Z1 - 0.02f); const float c = 0.09f; m.Stone(honed, X0 - c, X1 + c, 2.6f, 2.8f, Z0 - c, Z0 + 0.03f).Stone(honed, X0 - c, X1 + c, 2.6f, 2.8f, Z1 - 0.03f, Z1 + c).Stone(honed, X0 - c, X0 + 0.03f, 2.6f, 2.8f, Z0, Z1).Stone(honed, X1 - 0.03f, X1 + c, 2.6f, 2.8f, Z0, Z1);
            const float pt = 3.55f, pw = 0.24f; void Para(float a, float b, float z0, float z1) { m.Stone(s, a, b, top, pt, z0, z1).Stone(honed, a - 0.04f, b + 0.04f, pt, pt + 0.09f, z0 - 0.04f, z1 + 0.04f); } Para(X0, X1, Z0, Z0 + pw); Para(X0, X1, Z1 - pw, Z1); Para(X0, X0 + pw, Z0 + pw, Z1 - pw); Para(X1 - pw, X1, Z0 + pw, 0.1f); Para(X1 - pw, X1, 1.15f, Z1 - pw);
            // surrounds and sills
            foreach (var o in new[] { w1, w2 }) m.Stone(honed, X0 - 0.05f, X0 + 0.02f, o.w, o.w + 0.22f, o.x - 0.16f, o.y + 0.16f).Stone(honed, X0 - 0.1f, X0 + 0.02f, o.z - 0.1f, o.z, o.x - 0.12f, o.y + 0.12f).Stone(honed, X0 - 0.04f, X0 + 0.02f, o.z, o.w, o.x - 0.14f, o.x).Stone(honed, X0 - 0.04f, X0 + 0.02f, o.z, o.w, o.y, o.y + 0.14f);
            m.Stone(honed, 3.45f, 4.77f, 2.1f, 2.32f, Z1 - 0.02f, Z1 + 0.05f).Stone(honed, 3.49f, 4.73f, 0.3f, 0.4f, Z1 - 0.02f, Z1 + 0.1f).Stone(honed, 5.44f, 6.79f, 2.12f, 2.34f, -5.47f, -5.4f);
            m.Stone(honed, 0.12f, 1.5f, 2.02f, 2.24f, Z0 - 0.05f, Z0 + 0.02f).Stone(honed, 0.16f, 1.46f, 0.74f, 0.84f, Z0 - 0.1f, Z0 + 0.02f).Stone(honed, 0.14f, 0.26f, 0.84f, 2.02f, Z0 - 0.04f, Z0 + 0.02f).Stone(honed, 1.36f, 1.48f, 0.84f, 2.02f, Z0 - 0.04f, Z0 + 0.02f).Box(dark, new Vector3(0.81f, 1.43f, Z0), new Vector3(1.1f, 1.18f, 0.012f)); foreach (float x in new[] { 0.28f, 0.81f, 1.34f }) m.Box(water.white, new Vector3(x, 1.43f, Z0 - 0.012f), new Vector3(0.05f, 1.18f, 0.03f)); foreach (float y in new[] { 0.86f, 2.0f }) m.Box(water.white, new Vector3(0.81f, y, Z0 - 0.012f), new Vector3(1.1f, 0.05f, 0.03f));
            m.Box(water.white, new Vector3(5.2f, FloorTop + 0.42f, 2.6f), new Vector3(0.85f, 0.6f, 0.32f)).Disc(dark, new Vector3(5.2f, FloorTop + 0.725f, 2.6f), 0.1f, 20).Pipe(water.steel, new Vector3(6.2f, FloorTop, 2.4f), new Vector3(6.2f, FloorTop + 0.75f, 2.4f), 0.025f, -1, 10).Pipe(water.white, new Vector3(6.2f, FloorTop + 0.85f, 2.32f), new Vector3(6.2f, FloorTop + 0.98f, 2.17f), 0.05f, 0.42f, 28, false, true).Pipe(water.white, new Vector3(6.2f, FloorTop + 0.84f, 2.33f), new Vector3(6.2f, FloorTop + 0.97f, 2.18f), 0.05f, 0.425f, 28, false).Pipe(water.steel, new Vector3(6.2f, FloorTop + 0.6f, 2.35f), new Vector3(6.2f, FloorTop + 1.15f, 1.95f), 0.012f, -1, 6);
            // stairs to the roof, as most houses have, on the east side
            const int N = 17; for (int i = 0; i < N; i++) { float y = (i + 1) * FloorTop / N, z = -5f + i * 0.3f; m.Stone(honed, X1, X1 + 1.12f, y - FloorTop / N - 0.12f, y, z, z + 0.33f); } m.Stone(s, X1 + 0.98f, X1 + 1.12f, -0.2f, 0.1f, -5f, 0.1f); m.Stone(honed, X1, X1 + 1.12f, FloorTop - 0.18f, FloorTop, 0.1f, 1.15f).Stone(s, X1 + 0.02f, X1 + 1.1f, -0.2f, FloorTop - 0.18f, 0.35f, 1.12f);
            var st = water.steel; for (int i = 0; i <= 8; i++) { float k = i / 8f; var p = new Vector3(X1 + 1.06f, k * FloorTop, -4.9f + k * 5f); m.Pipe(st, p, p + Vector3.up * 0.95f, 0.018f, -1, 8); } m.Pipe(st, new Vector3(X1 + 1.06f, 0.95f, -4.9f), new Vector3(X1 + 1.06f, FloorTop + 0.95f, 0.1f), 0.024f, -1, 10).Pipe(st, new Vector3(X1 + 1.06f, FloorTop + 0.95f, 0.1f), new Vector3(X1 + 1.06f, FloorTop + 0.95f, 1.12f), 0.024f, -1, 10).Pipe(st, new Vector3(X1 + 1.06f, FloorTop, 1.12f), new Vector3(X1 + 1.06f, FloorTop + 0.95f, 1.12f), 0.018f, -1, 8).Pipe(st, new Vector3(X1 + 0.02f, FloorTop + 0.95f, 1.12f), new Vector3(X1 + 1.06f, FloorTop + 0.95f, 1.12f), 0.024f, -1, 10);
            var g = G("StoneHouse", m, Vector3.zero); shellMesh = g.GetComponent<MeshFilter>().sharedMesh; g.AddComponent<MeshCollider>().sharedMesh = shellMesh; shellMats = g.GetComponent<Renderer>().sharedMaterials;
            var ramp = new GameObject("StairRamp"); ramp.transform.SetParent(root, false); var bc = ramp.AddComponent<BoxCollider>(); float len = Mathf.Sqrt(5.1f * 5.1f + FloorTop * FloorTop) + 0.3f, a_ = Mathf.Atan2(FloorTop, 5.1f) * Mathf.Rad2Deg; bc.size = new Vector3(1.12f, 0.1f, len); ramp.transform.SetPositionAndRotation(O + new Vector3(X1 + 0.56f, FloorTop / 2f - 0.01f, -2.55f), Quaternion.Euler(-a_, 0, 0));
            var gl = New.Box(water.glass, new Vector3(X0 + 0.2f, 1.25f, -2.48f), new Vector3(0.012f, 1.66f, 0.96f)).Box(water.glass, new Vector3(X0 + 0.2f, 1.25f, -5.59f), new Vector3(0.012f, 1.66f, 0.96f)).Box(water.glass, new Vector3(4.11f, 1.25f, Z1 - 0.2f), new Vector3(0.96f, 1.66f, 0.012f)).Box(water.glass, new Vector3(1.42f, 1.05f, 3.5f), new Vector3(2.38f, 2.06f, 0.012f)); G("Glass", gl, Vector3.zero).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var (c0, size) in new[] { (new Vector3(X0 + 0.2f, 1.25f, -2.48f), new Vector3(0.1f, 1.7f, 1f)), (new Vector3(X0 + 0.2f, 1.25f, -5.59f), new Vector3(0.1f, 1.7f, 1f)), (new Vector3(4.11f, 1.25f, Z1 - 0.2f), new Vector3(1f, 1.7f, 0.1f)), (new Vector3(1.42f, 1.05f, 3.5f), new Vector3(2.4f, 2.1f, 0.1f)) }) { var q = new GameObject("GlassStop"); q.transform.SetParent(root, false); q.transform.position = O + c0; q.AddComponent<BoxCollider>().size = size; }
            var door = New.Box(wood, new Vector3(0, 1.05f, 0.53f), new Vector3(0.05f, 2.08f, 1.04f), null, 1f); foreach (float y in new[] { 0.45f, 1.05f, 1.65f }) door.Box(wood, new Vector3(-0.03f, y, 0.53f), new Vector3(0.02f, 0.45f, 0.8f), null, 1f); door.Pipe(water.steel, new Vector3(-0.09f, 0.95f, 0.95f), new Vector3(-0.09f, 1.2f, 0.95f), 0.012f, -1, 10); G("FrontDoor", door, new Vector3(6.71f, 0.01f, -5.1f));
        }
        Material[] shellMats;

        void Inside()
        {
            var h = Instantiate(home, root); h.name = "Home"; h.transform.position = O; h.AddComponent<MeshCollider>().sharedMesh = homeSolid; h.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Put(washer, new Vector3(4.26f, 0f, -4.7f), 0f, 1f, true); jugAt = Put(jug, new Vector3(1.02f, SinkTop, -0.06f)).transform;
            room = Lamp("RoomLight", new Vector3(3.4f, 2.1f, 0.6f), 9f, 9f, new Color(1f, 0.88f, 0.72f)); porch = Lamp("PorchLight", new Vector3(4.85f, 2.3f, -5.9f), 7f, 8f, new Color(1f, 0.8f, 0.55f));
            stream = G("TapStream", New.Pipe(Tint(water.glass, new Color(0.62f, 0.86f, 1f, 0.55f), 0.95f), Vector3.zero, Vector3.down, 0.011f, 0.008f, 10), Vector3.zero); stream.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; stream.SetActive(false);
        }
        const float SinkTop = 0.9f; Transform jugAt;
        Light Lamp(string n, Vector3 at, float range, float power, Color c) { var l = new GameObject(n).AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.position = O + at; l.type = LightType.Spot; l.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward); l.spotAngle = 172f; l.innerSpotAngle = 120f; l.range = range; l.intensity = power; l.color = c; l.shadows = LightShadows.None; return l; }

        // ------------------------------------------------------------------ yard, street, neighbours
        const float YX0 = -8.5f, YX1 = 15f, YZ0 = -13.5f, YZ1 = 10f;
        void Yard()
        {
            foreach (int k in new[] { 0, 1, 2 }) Plot(k * 30f, k > 0);
            // the tank that has to last the week, on its blocks, with its pipes
            In(2040f, Put(tankModel, new Vector3(1.3f, FloorTop + 0.4f, 1.9f)), true); var tp = New; foreach (float x in new[] { 0.85f, 1.3f, 1.75f }) tp.Box(block, new Vector3(x, FloorTop + 0.2f, 1.9f), new Vector3(0.2f, 0.4f, 1.2f), null, 1f); tp.Pipe(water.steel, new Vector3(2f, FloorTop + 0.55f, 1.9f), new Vector3(2.6f, FloorTop + 0.55f, 1.9f), 0.022f, -1, 10).Pipe(water.steel, new Vector3(2.6f, FloorTop + 0.55f, 1.9f), new Vector3(2.6f, FloorTop, 1.9f), 0.022f, -1, 10); In(2040f, G("TankStand", tp, Vector3.zero), true);
            var tb = new GameObject("TankStop").AddComponent<BoxCollider>(); tb.transform.SetParent(root, false); tb.transform.position = O + new Vector3(1.3f, FloorTop + 1f, 1.9f); tb.size = new Vector3(1.3f, 2f, 1.3f); In(2040f, tb.gameObject, true);
            // the town's valve by the front door: water comes on the turn day only
            G("InletPipe", New.Pipe(water.steel, new Vector3(2.2f, 0.75f, Z0 - 0.1f), new Vector3(2.2f, FloorTop + 0.2f, Z0 - 0.1f), 0.02f, -1, 10).Pipe(water.steel, new Vector3(2.2f, -0.15f, Z0 - 0.1f), new Vector3(2.2f, 0.75f, Z0 - 0.1f), 0.02f, -1, 10).Box(water.steel, new Vector3(2.2f, 0.95f, Z0 - 0.12f), new Vector3(0.16f, 0.2f, 0.12f)).Pipe(Tint(water.white, new Color(0.62f, 0.05f, 0.04f), 0.5f, 0f), new Vector3(2.2f, 0.95f, Z0 - 0.2f), new Vector3(2.2f, 0.95f, Z0 - 0.23f), 0.075f, -1, 18), Vector3.zero);
            // the way into the pipe: an open chamber in the lane, pipes waiting beside it
            var pit = New.Ring(water.concrete, new Vector3(0, -0.12f, 0), 0.75f, 0.12f, 0.24f, 36).Disc(dark, new Vector3(0, 0.0f, 0), 0.64f, 36); G("PipeEntry", pit, HoleAt + Vector3.down * 0.16f); G("PipeEntryLid", New.Pipe(water.steel, Vector3.zero, Vector3.up * 0.06f, 0.66f, -1, 36), HoleAt + new Vector3(-1.5f, -0.05f, 0.25f), true);
            Put(pipeLong, HoleAt + new Vector3(-3.2f, 0.36f, -3.5f), 90f, 1f, true); Put(pipeTee, HoleAt + new Vector3(2.4f, 0.34f, -3.2f), 90f, 1f, true); Put(pipeBend, HoleAt + new Vector3(5.6f, 0.35f, -3.1f), 35f, 1f, true); foreach (float x in new[] { -2.6f, 1.6f }) { var cone = New.Pipe(water.orange, Vector3.zero, Vector3.up * 0.62f, 0.16f, 0.025f, 18).Box(water.orange, new Vector3(0, 0.02f, 0), new Vector3(0.42f, 0.04f, 0.42f)).Pipe(water.white, new Vector3(0, 0.27f, 0), new Vector3(0, 0.38f, 0), 0.108f, 0.083f, 18); G("Cone", cone, HoleAt + new Vector3(x, -0.1f, -1.2f)); }
        }
        static readonly Vector3 HoleAt = new Vector3(3.2f, 0f, -15.6f);

        void Plot(float dx, bool neighbour)
        {
            var at = new Vector3(dx, 0, 0); var m = New; const float h = 1.25f, w = 0.22f; float g0 = 4.0f, g1 = 7.6f; void Wall(float a, float b, float c, float d) { m.Stone(stone, a, b, -0.2f, h, c, d).Stone(honed, a - 0.04f, b + 0.04f, h, h + 0.08f, c - 0.04f, d + 0.04f); }
            Wall(YX0, g0, YZ0, YZ0 + w); Wall(g1, YX1, YZ0, YZ0 + w); Wall(YX0, YX1, YZ1 - w, YZ1); Wall(YX0, YX0 + w, YZ0 + w, YZ1 - w); Wall(YX1 - w, YX1, YZ0 + w, YZ1 - w); foreach (float x in new[] { g0, g1 }) m.Stone(stone, x - 0.25f, x + 0.25f, -0.2f, 1.75f, YZ0 - 0.12f, YZ0 + 0.36f).Stone(honed, x - 0.31f, x + 0.31f, 1.75f, 1.87f, YZ0 - 0.18f, YZ0 + 0.42f);
            m.Stone(paver, 4.1f, 7.5f, -0.2f, -0.06f, YZ0 - 0.3f, Z0 - 0.06f, 0.5f).Stone(paver, X1 + 0.06f, 9.4f, -0.2f, -0.06f, -6.7f, 5.4f, 0.5f).Stone(paver, -1.9f, 9.4f, -0.2f, -0.06f, Z1 + 0.06f, 6.4f, 0.5f).Stone(paver, 2.9f, 9.4f, -0.2f, -0.06f, -8.4f, -6.7f, 0.5f); G("Yard", m, at, true);
            // bare earth in 2026; from 2030 olives, and rows that drink from drip lines (no thirsty lawn)
            foreach (var r in new[] { new Rect(-7.6f, -12.6f, 10.8f, 4.6f), new Rect(-7.6f, -7.2f, 5.2f, 16f), new Rect(10f, -12.6f, 4f, 21.6f) }) G("Bed", New.Stone(earth, r.xMin, r.xMax, -0.3f, -0.09f, r.yMin, r.yMax, 0.35f).Stone(honed, r.xMin - 0.1f, r.xMin, -0.3f, -0.02f, r.yMin - 0.1f, r.yMax + 0.1f).Stone(honed, r.xMax, r.xMax + 0.1f, -0.3f, -0.02f, r.yMin - 0.1f, r.yMax + 0.1f).Stone(honed, r.xMin, r.xMax, -0.3f, -0.02f, r.yMin - 0.1f, r.yMin).Stone(honed, r.xMin, r.xMax, -0.3f, -0.02f, r.yMax, r.yMax + 0.1f), at);
            for (int i = 0; i < 4; i++) In(2030f + i * 0.4f, Olive(at + new[] { new Vector3(-5.6f, -0.1f, -1.5f), new Vector3(-5.2f, -0.1f, 5f), new Vector3(12f, -0.1f, -3f), new Vector3(12.1f, -0.1f, 5.4f) }[i], 3.4f + 0.35f * i, i + (int)dx)); In(2030.6f, Flowers(at, (int)dx));
            var pg = New; for (int i = 0; i < 6; i++) { float z = -12.1f + i * 0.75f; pg.Pipe(Black, new Vector3(-7.3f, -0.07f, z), new Vector3(2.9f, -0.07f, z), 0.014f, -1, 6); } foreach (float x in new[] { -6.6f, -3.6f, 10.8f, 13.2f }) pg.Pipe(Black, new Vector3(x, -0.07f, x < 0 ? -6.9f : -12.2f), new Vector3(x, -0.07f, 8.5f), 0.014f, -1, 6); In(2030.3f, G("DripLines", pg, at));
            if (!neighbour) return;
            var s = new GameObject("StoneHouse"); s.transform.SetParent(root, false); s.transform.position = O + at; s.AddComponent<MeshFilter>().sharedMesh = shellMesh; s.AddComponent<MeshRenderer>().sharedMaterials = shellMats; s.AddComponent<MeshCollider>().sharedMesh = shellMesh;
            G("DarkGlass", New.Box(dark, new Vector3(X0 + 0.2f, 1.25f, -2.48f), new Vector3(0.02f, 1.7f, 1f)).Box(dark, new Vector3(X0 + 0.2f, 1.25f, -5.59f), new Vector3(0.02f, 1.7f, 1f)).Box(dark, new Vector3(4.11f, 1.25f, Z1 - 0.2f), new Vector3(1f, 1.7f, 0.02f)).Box(dark, new Vector3(1.42f, 1.06f, 3.5f), new Vector3(2.44f, 2.12f, 0.02f)).Box(wood, new Vector3(6.16f, 1.06f, -5.25f), new Vector3(1.12f, 2.12f, 0.06f), null, 1f), at, true);
            In(2040f, Put(tankModel, at + new Vector3(1.3f, FloorTop + 0.2f, 1.9f), 40f), true); In(2040f, Put(tankModel, at + new Vector3(3.2f, FloorTop + 0.2f, 2.2f), 110f, 0.82f), true);
        }
        Material black; Material Black => black ? black : black = Tint(water.steel, new Color(0.02f, 0.02f, 0.022f), 0.3f, 0f);

        void Street()
        {
            // a paved lane from the avenue past the three houses
            G("Lane", New.Stone(asphalt, -21.5f, 78f, -0.3f, -0.1f, -20.2f, -14.6f, 0.12f).Stone(honed, -21.5f, 78f, -0.3f, 0.0f, -14.6f, -14.3f, 1f).Stone(honed, -21.5f, 78f, -0.3f, 0.0f, -20.5f, -20.2f, 1f).Stone(paver, -21.5f, 78f, -0.3f, -0.02f, -14.3f, YZ0, 0.5f), Vector3.zero, true);
            for (int i = 0; i < 6; i++) if (palm && i != 1 && i != 2) { var p = new GameObject("Palm"); p.transform.SetParent(root, false); p.transform.position = O + new Vector3(-14f + i * 17f, -0.1f, -21.8f); p.transform.rotation = Quaternion.Euler(0, i * 67f, 0); p.transform.localScale = Vector3.one * (0.72f + 0.05f * (i % 3)); p.AddComponent<MeshFilter>().sharedMesh = palm; p.AddComponent<MeshRenderer>().sharedMaterials = palmMats; In(2031f + i * 0.35f, p); }
        }

        GameObject Olive(Vector3 at, float h, int seed)
        {
            var r = new System.Random(seed * 31 + 5); float R(float a, float b) => a + (b - a) * (float)r.NextDouble(); var m = New; Vector3 p = Vector3.zero, q = new Vector3(R(-0.2f, 0.2f), h * 0.3f, R(-0.2f, 0.2f)); m.Pipe(bark, p, q, 0.2f, 0.13f, 10, false, false, 1f); var tips = new List<Vector3>();
            for (int i = 0; i < 6; i++) { float a = i * 60f + R(-20, 20); var e = q + Quaternion.Euler(0, a, 0) * new Vector3(0, h * R(0.22f, 0.4f), h * R(0.16f, 0.27f)); m.Pipe(bark, q, e, 0.075f, 0.03f, 7, false, false, 1f); tips.Add(e); tips.Add(Vector3.Lerp(q, e, 0.62f)); }
            var mid = new Vector3(0, h * 0.62f, 0); for (int i = 0; i < 380; i++) { var c = tips[i % tips.Count] + new Vector3(R(-1, 1), R(-0.7f, 0.8f), R(-1, 1)).normalized * h * R(0.05f, 0.2f); var rot = Quaternion.Euler(R(-60, 60), R(0, 360), R(0, 360)); float s = h * R(0.036f, 0.062f); m.Card(olive, c, rot * Vector3.right * s, rot * Vector3.up * s, (c - mid).normalized + Vector3.up * 0.3f); } return G("Olive", m, at);
        }
        GameObject Flowers(Vector3 at, int seed)
        {
            var r = new System.Random(seed + 9); float R(float a, float b) => a + (b - a) * (float)r.NextDouble(); var m = New;
            void Tuft(float x, float z, int cell, float s) { float a = R(0, 180); for (int k = 0; k < 2; k++) { var d = Quaternion.Euler(0, a + k * 90f, 0) * Vector3.right; m.Card(plants, new Vector3(x, s - 0.1f, z), d * s, Vector3.up * s, Vector3.up, 0.48f, 0.48f, cell % 2 * 0.5f + 0.01f, cell / 2 * 0.5f + 0.01f); } }
            for (int row = 0; row < 6; row++) for (float x = -7.2f; x < 2.9f; x += 0.34f) Tuft(x + R(-0.05f, 0.05f), -12.1f + row * 0.75f + R(-0.05f, 0.05f), row == 5 ? r.Next(2, 4) : row % 3 == 2 ? 1 : 0, R(0.15f, 0.24f));
            foreach (float x0 in new[] { -6.6f, -3.6f, 10.8f, 13.2f }) for (float z = x0 < 0 ? -6.7f : -12f; z < 8.4f; z += 0.5f) Tuft(x0 + R(-0.12f, 0.12f), z, r.Next(5) == 0 ? r.Next(1, 4) : 0, R(0.18f, 0.3f)); return G("Flowers", m, at);
        }

        // ------------------------------------------------------------------ what the years bring
        void Future()
        {
            foreach (int k in new[] { 0, 1, 2 })
            {
                var at = new Vector3(k * 30f, 0, 0); float y = FloorTop;
                // solar pergola over the back of the roof
                var p = New; foreach (float x in new[] { 0.2f, 3.3f, 6.4f }) foreach (float z in new[] { -5.6f, -2.2f }) p.Box(water.white, new Vector3(x, y + (z < -4f ? 1.05f : 1.35f), z), new Vector3(0.09f, z < -4f ? 2.1f : 2.7f, 0.09f)); foreach (float z in new[] { -5.6f, -2.2f }) p.Box(water.white, new Vector3(3.3f, y + (z < -4f ? 2.13f : 2.73f), z), new Vector3(6.6f, 0.1f, 0.09f)); var tilt = Quaternion.Euler(-10f, 0, 0); for (int i = 0; i < 6; i++) for (int j = 0; j < 2; j++) { var c = new Vector3(0.45f + i * 1.14f, y + 2.5f, -3.9f) + tilt * new Vector3(0, 0, -0.95f + j * 1.9f); p.Box(water.solar, c, new Vector3(1.08f, 0.04f, 1.84f), tilt).Box(water.white, c + Vector3.down * 0.03f, new Vector3(1.12f, 0.035f, 1.88f), tilt); } In(2035f + k * 0.4f, G("SolarRoof", p, at));
                // where the tanks stood: planters and a bench
                var r = New; foreach (var b in new[] { new Rect(-0.2f, 3.3f, 6.9f, 0.85f), new Rect(-0.2f, 0.2f, 0.85f, 3f) }) { r.Stone(wood, b.xMin, b.xMax, y, y + 0.42f, b.yMin, b.yMax, 1f).Stone(hedge, b.xMin + 0.06f, b.xMax - 0.06f, y + 0.42f, y + 0.78f, b.yMin + 0.06f, b.yMax - 0.06f, 0.8f); } r.Box(wood, new Vector3(3.2f, y + 0.42f, 1.9f), new Vector3(1.8f, 0.07f, 0.5f), null, 1f).Box(water.white, new Vector3(2.5f, y + 0.2f, 1.9f), new Vector3(0.08f, 0.4f, 0.42f)).Box(water.white, new Vector3(3.9f, y + 0.2f, 1.9f), new Vector3(0.08f, 0.4f, 0.42f)); In(2041.5f + k * 0.4f, G("RoofGarden", r, at));
                // wash water is cleaned here and goes to the garden
                var u = New.Box(water.white, new Vector3(8.75f, 0.68f, 3.2f), new Vector3(0.75f, 1.45f, 1.5f)).Box(glowBlue, new Vector3(8.365f, 1.12f, 3.2f), new Vector3(0.012f, 0.1f, 1.1f)).Pipe(water.bluePipe, new Vector3(X1, 0.3f, 3f), new Vector3(8.4f, 0.3f, 3f), 0.045f, -1, 14).Pipe(water.bluePipe, new Vector3(8.75f, 0.1f, 3.9f), new Vector3(8.75f, 0.1f, 5.2f), 0.045f, -1, 14); In(2045f + k * 0.3f, G("GreyWater", u, at));
                // mashrabiya before the windows and high in the arches
                var s = New; void Grille(Vector3 c, Vector3 right, float hw, float hh) { s.Card(screen, c, right * hw, Vector3.up * hh, null, hw * 1.6f, hh * 1.6f); } foreach (float z in new[] { -2.48f, -5.59f }) { Grille(new Vector3(X0 - 0.07f, 1.25f, z), Vector3.back, 0.52f, 0.87f); s.Box(wood, new Vector3(X0 - 0.07f, 2.14f, z), new Vector3(0.07f, 0.07f, 1.14f), null, 1f).Box(wood, new Vector3(X0 - 0.07f, 0.36f, z), new Vector3(0.07f, 0.07f, 1.14f), null, 1f).Box(wood, new Vector3(X0 - 0.07f, 1.25f, z - 0.54f), new Vector3(0.07f, 1.78f, 0.06f), null, 1f).Box(wood, new Vector3(X0 - 0.07f, 1.25f, z + 0.54f), new Vector3(0.07f, 1.78f, 0.06f), null, 1f); }
                Grille(new Vector3(3.91f, 1.0f, Z0 + 0.12f), Vector3.right, 0.79f, 1.0f); s.Box(wood, new Vector3(3.91f, 2.02f, Z0 + 0.12f), new Vector3(1.58f, 0.06f, 0.06f), null, 1f); var gs = G("Mashrabiya", s, at); In(2047f + k * 0.3f, gs);
                // a line of light under the cornice
                In(2049f, G("LightLine", New.Box(warm ? warm : warm = Tint(water.mark, new Color(2.2f, 1.45f, 0.7f)), new Vector3(3.25f, 2.585f, Z0 - 0.05f), new Vector3(7.7f, 0.018f, 0.05f)).Box(warm, new Vector3(X0 - 0.05f, 2.585f, -0.97f), new Vector3(0.05f, 0.018f, 11.2f)), at));
            }
        }
        Material warm;

        void Marks()
        {
            var v = New; for (int i = 0; i < 40; i++) { float a = (i + 0.5f) * Mathf.PI / 20f; v.Box(water.mark, new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f), new Vector3(0.075f, 0.012f, 0.085f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0)); } ring = G("StoryMark", v, Vector3.zero).transform; arrow = G("StoryArrow", New.Pipe(water.mark, Vector3.zero, Vector3.up * 0.28f, 0.01f, 0.17f).Pipe(water.mark, Vector3.up * 0.28f, Vector3.up * 0.55f, 0.06f), Vector3.zero).transform; foreach (var t in new[] { ring, arrow }) { t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.gameObject.SetActive(false); }
        }
        void Ring(bool on, Vector3 p, float k)
        {
            On(ring.gameObject, on); bool far = on && player && (p - player.position).sqrMagnitude > 2f; On(arrow.gameObject, far); if (!on) return; ring.position = p + Vector3.up * 0.05f; float s = Mathf.Lerp(1f, 0.6f, k) * (1f + 0.05f * Mathf.Sin(Time.time * 3f)); ring.localScale = new Vector3(s, 1f, s);
            if (far) { arrow.position = p + Vector3.up * (1.15f + 0.08f * Mathf.Sin(Time.time * 3f)); arrow.rotation = Quaternion.Euler(0, Time.time * 50f, 0); }
        }

        // ------------------------------------------------------------------ sound
        AudioSource Noise(string name)
        {
            var a = new GameObject(name).AddComponent<AudioSource>(); a.transform.SetParent(root, false); a.loop = true; a.spatialBlend = 1f; a.minDistance = 1.5f; a.maxDistance = 40f; a.playOnAwake = false; a.volume = 0f; if (!noise) { var data = new float[44100 * 2]; float last = 0f; var r = new System.Random(4); for (int i = 0; i < data.Length; i++) { last = last * 0.72f + ((float)r.NextDouble() * 2f - 1f) * 0.28f; data[i] = last * 0.8f; } noise = AudioClip.Create("Flow", data.Length, 1, 44100, false); noise.SetData(data, 0); } a.clip = noise; return a;
        }
        AudioClip noise;
        static void Vol(AudioSource a, float v, float speed = 2.5f) { a.volume = Mathf.MoveTowards(a.volume, v, Time.deltaTime * speed); if (a.volume > 0.005f && !a.isPlaying) a.Play(); else if (a.volume <= 0.005f && a.isPlaying) a.Stop(); }
        void Ding(float hz, float vol = 0.25f, float len = 0.22f)
        {
            if (!ear) return; int k = Mathf.RoundToInt(hz / 20f) * 1000 + Mathf.RoundToInt(len * 100f); if (!tones.TryGetValue(k, out var c)) { int n = Mathf.RoundToInt(44100 * len); var d = new float[n]; for (int i = 0; i < n; i++) { float t = i / 44100f, e = Mathf.Min(1f, i / 200f) * Mathf.Exp(-t * 4.5f / len); d[i] = (Mathf.Sin(t * hz * 2f * Mathf.PI) + 0.3f * Mathf.Sin(t * hz * 4f * Mathf.PI)) * 0.6f * e; } c = AudioClip.Create("Tone", n, 1, 44100, false); c.SetData(d, 0); tones[k] = c; } ear.PlayOneShot(c, vol);
        }
    }
}
