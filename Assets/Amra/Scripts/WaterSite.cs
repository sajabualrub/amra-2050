using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Amra
{
    /// <summary>Everything that is seen on the water project: ground, pipes, tank, pumps, filters, pond, basins, people, light and weather.</summary>
    public partial class WaterWork
    {
        WaterGround land; WaterCrew[] crew = new WaterCrew[0]; Transform root, people, machines, net; readonly List<Action> show_ = new List<Action>();
        Transform ring, arrow; BoxCollider gate; readonly Dictionary<Vector4, GameObject> tapes = new Dictionary<Vector4, GameObject>(); Vector4 closed; Material clean, dirty, glowBlue, glowRed, glowGreen, paint; AudioSource ear, hiss; readonly Dictionary<int, AudioClip> tones = new Dictionary<int, AudioClip>();
        ParticleSystem rain, leakJet, burstJet, sparks, bubbles, inflow; LineRenderer cable; readonly List<(Transform t, Vector3 at, Vector3 dir, float len, float from)> lines = new List<(Transform, Vector3, Vector3, float, float)>(); Light[] floods; GameObject masts;
        static readonly Vector3 TankAt = new Vector3(284, H, 24); const float TankR = 8.2f, TankH = 5.2f; static readonly float[] FilterX = { 260f, 263.4f, 266.8f, 270.2f }; static readonly float[] BasinX = { 281f, 287.5f, 294f }, GateX = { 266f, 274f, 282f };

        /// <summary>How far a step is: 0 before, the crew's progress during, 1 after.</summary>
        float P(string key) { int i = WaterPlan.Index(key); return step > i ? 1f : step < i || !crewTurn ? 0f : q; }
        /// <summary>Has the player done mark i of a step?</summary>
        bool D(string key, int i) { int s = WaterPlan.Index(key); return step > s || step == s && (crewTurn || i < done.Length && done[i]); }
        bool From(string key) => step >= WaterPlan.Index(key); bool Before(string key) => step < WaterPlan.Index(key);
        float Hand(string key) { int s = WaterPlan.Index(key); if (step != s) return step > s ? 1f : 0f; if (crewTurn) return 1f; int n = 0; foreach (var d in done) if (d) n++; return n / (float)Mathf.Max(1, done.Length); }

        static WaterMesh New => new WaterMesh();
        GameObject G(string name, WaterMesh m, Vector3 at, bool solid = false, Transform parent = null) { var g = m.Make(name, parent ? parent : root, at); if (solid) { g.layer = 2; g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh; } return g; }
        static void On(GameObject g, bool on) { if (g && g.activeSelf != on) g.SetActive(on); }
        void V(GameObject g, Func<bool> on) => show_.Add(() => On(g, on()));
        void Grow(GameObject g, Func<float> k) => show_.Add(() => { float x = k(); On(g, x > 0.001f); if (x > 0.001f) { var s = g.transform.localScale; s.y = Mathf.Clamp(x, 0.02f, 1f); g.transform.localScale = s; } });
        static Material Tint(Material m, Color c, float smooth = -1f, float metal = -1f) { var n = new Material(m); n.SetColor("_BaseColor", c); if (smooth >= 0f) n.SetFloat("_Smoothness", smooth); if (metal >= 0f) n.SetFloat("_Metallic", metal); return n; }
        Vector3 At(float x, float z, float up = 0f) => new Vector3(x, land.At(x, z) + up, z);

        void BuildSite()
        {
            root = new GameObject("WaterSite").transform; root.SetParent(transform, false); land = new GameObject("Land").AddComponent<WaterGround>(); land.transform.SetParent(root, false); land.Build(groundMat, soil);
            clean = Tint(water, new Color(0.04f, 0.30f, 0.42f), 0.95f); dirty = Tint(water, new Color(0.30f, 0.20f, 0.09f), 0.8f); glowBlue = Tint(mark, new Color(0.15f, 1.1f, 2.4f)); glowRed = Tint(mark, new Color(2.2f, 0.12f, 0.08f)); glowGreen = Tint(mark, new Color(0.2f, 1.9f, 0.45f)); paint = Tint(white, new Color(0.08f, 0.35f, 0.85f), 0.2f, 0f);
            Marks(); Line(); Tank(); Station(); Filters(); Network(); Pond(); Basins(); Dressing(); Effects(); People(); City();
        }

        // ------------------------------------------------------------------ survey, trench, pipe
        void Line()
        {
            var cart = G("Radar", New.Box(yellow, new Vector3(0, 0.28f, 0), new Vector3(0.52f, 0.26f, 0.62f)).Box(steel, new Vector3(0, 0.13f, 0), new Vector3(0.44f, 0.08f, 0.5f)).Pipe(steel, new Vector3(-0.24f, 0.4f, -0.25f), new Vector3(-0.2f, 0.98f, -0.62f), 0.016f).Pipe(steel, new Vector3(0.24f, 0.4f, -0.25f), new Vector3(0.2f, 0.98f, -0.62f), 0.016f).Pipe(steel, new Vector3(-0.22f, 0.98f, -0.62f), new Vector3(0.22f, 0.98f, -0.62f), 0.018f)
                .Box(steel, new Vector3(0, 0.93f, -0.5f), new Vector3(0.3f, 0.2f, 0.03f), Quaternion.Euler(35, 0, 0)).Box(glowBlue, new Vector3(0, 0.945f, -0.518f), new Vector3(0.26f, 0.16f, 0.012f), Quaternion.Euler(35, 0, 0)).Pipe(steel, new Vector3(-0.33f, 0.16f, 0.2f), new Vector3(-0.27f, 0.16f, 0.2f), 0.16f).Pipe(steel, new Vector3(0.27f, 0.16f, 0.2f), new Vector3(0.33f, 0.16f, 0.2f), 0.16f).Pipe(steel, new Vector3(-0.33f, 0.16f, -0.2f), new Vector3(-0.27f, 0.16f, -0.2f), 0.16f).Pipe(steel, new Vector3(0.27f, 0.16f, -0.2f), new Vector3(0.33f, 0.16f, -0.2f), 0.16f), Vector3.zero);
            show_.Add(() => { bool on = Now.key == "w.scan" && step < WaterPlan.Count && Active && Foot && !crewTurn && PlayerNear; On(cart, on); if (on) { Vector3 p = player.position + player.forward * 0.85f; p.y = Height(p); cart.transform.SetPositionAndRotation(p, player.rotation); } });
            var det = G("Detector", New.Pipe(steel, new Vector3(0.28f, 0.12f, 0.55f), new Vector3(0.28f, 1.05f, 0.12f), 0.014f).Pipe(yellow, new Vector3(0.28f, 0.06f, 0.58f), new Vector3(0.28f, 0.12f, 0.58f), 0.17f).Box(yellow, new Vector3(0.28f, 0.98f, 0.16f), new Vector3(0.12f, 0.08f, 0.2f)).Box(glowGreen, new Vector3(0.28f, 1.025f, 0.16f), new Vector3(0.08f, 0.012f, 0.12f)), Vector3.zero);
            show_.Add(() => { bool on = Now.key == "e.find" && step < WaterPlan.Count && Active && Foot && PlayerNear; On(det, on); if (on) det.transform.SetPositionAndRotation(player.position, player.rotation); });

            for (int i = 0; i < 30; i++) { int k = i; float x = 239f + i * 2f; var g = G("RouteMark", New.Box(paint, Vector3.zero, new Vector3(1.1f, 0.012f, 0.14f)), At(x, -6, 0.03f)); int m = x < 256f ? 0 : x < 276f ? 1 : 2; V(g, () => Before("t.dig") && (D("w.scan", m) || P("w.scan") > k / 30f)); }
            for (int i = 0; i < 7; i++)
            {
                int k = i; float x = i < 3 ? new[] { 250f, 268f, 288f }[i] : new[] { 241f, 259f, 278f, 296f }[i - 3]; var cloth = Tint(orange, new Color(0.1f, 0.45f, 0.95f), 0.2f, 0f); var g = G("Flag", New.Pipe(steel, Vector3.zero, Vector3.up * 1.15f, 0.012f, 0.01f, 8).Box(cloth, new Vector3(0.16f, 1.02f, 0), new Vector3(0.3f, 0.2f, 0.008f)), At(x, -7.1f));
                V(g, () => Before("t.dig") && (k < 3 ? D("w.flag", k) : P("w.flag") > (k - 2) / 5f)); show_.Add(() => g.transform.rotation = Quaternion.Euler(0, 20f + 14f * Mathf.Sin(Time.time * 3f + k), 0));
            }
            // safety panels against both sides, struts across
            for (int i = 0; i < 15; i++)
            {
                int k = i; float x = 244f + i * 3.6f; var m = New; foreach (float s in new[] { -1f, 1f }) { m.Box(ply, new Vector3(0, -0.85f, s * 1.55f), new Vector3(2.5f, 2.1f, 0.07f), Quaternion.Euler(-s * 9f, 0, 0)); m.Box(steel, new Vector3(-0.9f, -0.8f, s * 1.47f), new Vector3(0.1f, 2.2f, 0.08f), Quaternion.Euler(-s * 9f, 0, 0)); m.Box(steel, new Vector3(0.9f, -0.8f, s * 1.47f), new Vector3(0.1f, 2.2f, 0.08f), Quaternion.Euler(-s * 9f, 0, 0)); }
                m.Pipe(yellow, new Vector3(-0.9f, 0.02f, -1.62f), new Vector3(-0.9f, 0.02f, 1.62f), 0.05f, -1, 12).Pipe(yellow, new Vector3(0.9f, 0.02f, -1.62f), new Vector3(0.9f, 0.02f, 1.62f), 0.05f, -1, 12); var g = G("Shoring", m, new Vector3(x, H, WaterGround.TrenchZ)); int near = Mathf.Abs(x - 250f) < 2f ? 0 : Mathf.Abs(x - 266f) < 2f ? 1 : Mathf.Abs(x - 282f) < 2f ? 2 : -1;
                V(g, () => Before("p.test") || Now.key == "p.test" || land.fill < x - 1f ? near >= 0 && D("t.shore", near) || P("t.shore") > (k + 1) / 16f : false);
            }
            for (int i = 0; i < 14; i++) { int k = i; float x = 243.8f + i * 3.8f; var g = G("SandBed", New.Box(sand, new Vector3(0, 0, 0), new Vector3(3.85f, 0.3f, 1.75f)), new Vector3(x, H - WaterGround.Depth + 0.06f, WaterGround.TrenchZ)); V(g, () => (k == 0 && D("p.bed", 0) || k == 4 && D("p.bed", 1) || P("p.bed") > (k + 1) / 15f) && land.fill < x + 4f); }
            for (int i = 0; i < 9; i++)
            {
                int k = i; var g = G("MainPipe", New.Pipe(bluePipe, new Vector3(-2.98f, 0, 0), new Vector3(2.98f, 0, 0), 0.42f, -1, 28, false).Pipe(steel, new Vector3(-2.98f, 0, 0), new Vector3(2.98f, 0, 0), 0.385f, -1, 28, false, true).Pipe(bluePipe, new Vector3(2.75f, 0, 0), new Vector3(3.1f, 0, 0), 0.475f, -1, 28), PipeStart(i), true); pipeAt[i] = PipeEnd(i);
                show_.Add(() => { bool on = From("t.shore") && (step > WaterPlan.Index("t.shore") || crewTurn) && land.fill < PipeX(k) + 6f; On(g, on); if (!on) return; bool set = step > WaterPlan.Index("p.lay") || Now.key == "p.lay" && crewTurn && laid > k; g.transform.position = !set ? PipeStart(k) : step > WaterPlan.Index("p.lay") ? PipeEnd(k) : pipeAt[k]; });
                if (i == 0) continue; float jx = PipeX(i) - 3f; var hot = G("Weld", New.Pipe(glowRed, new Vector3(-0.03f, 0, 0), new Vector3(0.03f, 0, 0), 0.485f, -1, 28), new Vector3(jx, PipeEnd(0).y, WaterGround.TrenchZ)); var cold = G("Weld", New.Pipe(steel, new Vector3(-0.06f, 0, 0), new Vector3(0.06f, 0, 0), 0.487f, -1, 28), hot.transform.position);
                int mk = i == 1 ? 0 : i == 3 ? 1 : i == 5 ? 2 : -1; float at = i == 2 ? 0.35f : i == 4 ? 0.7f : 0.97f; bool Set() => mk >= 0 ? D("p.weld", mk) : P("p.weld") > at; V(hot, () => Set() && Now.key == "p.weld"); V(cold, () => Set() && Now.key != "p.weld" && land.fill < jx + 3f);
            }
            cable = new GameObject("Sling").AddComponent<LineRenderer>(); cable.transform.SetParent(root, false); cable.sharedMaterial = steel; cable.widthMultiplier = 0.035f; cable.positionCount = 3; cable.enabled = false;
            // pressure gauge stand
            var gs = G("GaugeStand", New.Pipe(steel, Vector3.zero, Vector3.up * 1.15f, 0.05f).Box(steel, new Vector3(0, 0.03f, 0), new Vector3(0.45f, 0.06f, 0.45f)).Pipe(white, new Vector3(0, 1.32f, 0.05f), new Vector3(0, 1.32f, -0.02f), 0.22f, -1, 32).Pipe(steel, new Vector3(0, 1.32f, 0.052f), new Vector3(0, 1.32f, 0.02f), 0.245f, -1, 32).Pipe(steel, new Vector3(0, 0.6f, 0), new Vector3(0, 0.6f, -1.9f), 0.035f).Pipe(steel, new Vector3(0, 0.6f, -1.9f), new Vector3(0, -1.6f, -2.6f), 0.035f), At(240, -2.6f), true); gs.transform.localScale = new Vector3(1, 1, 1);
            var needle = G("Needle", New.Box(glowRed, new Vector3(0, 0.08f, 0), new Vector3(0.02f, 0.18f, 0.01f)), gs.transform.position + new Vector3(0, 1.32f, 0.066f), false, gs.transform); V(gs, () => Now.key == "p.test" || Now.key == "p.fill"); show_.Add(() => needle.transform.localRotation = Quaternion.Euler(0, 0, 130f - 260f * Mathf.Clamp01((Now.key == "p.test" && !crewTurn ? bar : 10f) / 15f)));
        }

        // ------------------------------------------------------------------ reservoir
        void Tank()
        {
            V(G("TankBase", New.Pipe(concrete, Vector3.down * 0.3f, Vector3.up * 0.12f, TankR + 0.7f, -1, 64), TankAt, true), () => From("k.steel")); var cage = New; for (int i = 0; i < 72; i++) { float a = i * Mathf.PI / 36f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (TankR - 0.18f); cage.Pipe(rebar, d, d + Vector3.up * (TankH + 0.35f), 0.022f, -1, 6, false); }
            for (int h = 1; h <= 17; h++) for (int i = 0; i < 48; i++) { float a = i * Mathf.PI / 24f, b = (i + 1) * Mathf.PI / 24f; cage.Pipe(rebar, new Vector3(Mathf.Cos(a) * (TankR - 0.2f), h * 0.3f, Mathf.Sin(a) * (TankR - 0.2f)), new Vector3(Mathf.Cos(b) * (TankR - 0.2f), h * 0.3f, Mathf.Sin(b) * (TankR - 0.2f)), 0.018f, -1, 5, false); }
            Grow(G("TankSteel", cage, TankAt), () => P("k.pour") >= 1f ? 0f : Now.key == "k.steel" || step > WaterPlan.Index("k.steel") ? Hand("k.steel") * 0.3f + P("k.steel") * 0.7f : 0f);
            var form = New.Ring(ply, Vector3.zero, TankR + 0.1f, 0.08f, TankH + 0.15f, 64); for (int i = 0; i < 24; i++) { float a = i * Mathf.PI / 12f; form.Box(steel, new Vector3(Mathf.Cos(a) * (TankR + 0.17f), TankH / 2f, Mathf.Sin(a) * (TankR + 0.17f)), new Vector3(0.12f, TankH, 0.12f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0)); } foreach (float h in new[] { 0.7f, 2.3f, 4.2f }) form.Ring(yellow, Vector3.up * h, TankR + 0.28f, 0.06f, 0.12f, 64);
            V(G("TankForm", form, TankAt), () => Now.key == "k.pour" && crewTurn); Grow(G("TankFresh", New.Ring(fresh, Vector3.up * 0.1f, TankR, 0.35f, TankH, 64), TankAt), () => Now.key == "k.pour" ? P("k.pour") : 0f);
            var wall = New.Ring(concrete, Vector3.up * 0.1f, TankR, 0.35f, TankH, 64).Ring(white, Vector3.up * (TankH + 0.1f), TankR + 0.12f, 0.6f, 0.22f, 64).Ring(paint, Vector3.up * 3.7f, TankR + 0.012f, 0.01f, 0.55f, 64); for (int i = 0; i < 2; i++) wall.Pipe(steel, new Vector3(-0.28f + 0.56f * i, 0, -TankR - 0.22f), new Vector3(-0.28f + 0.56f * i, TankH + 1.1f, -TankR - 0.22f), 0.03f); for (int i = 1; i < 17; i++) wall.Pipe(steel, new Vector3(-0.28f, i * 0.33f, -TankR - 0.22f), new Vector3(0.28f, i * 0.33f, -TankR - 0.22f), 0.016f, -1, 8);
            V(G("TankWall", wall, TankAt, true), () => From("k.roof")); var roof = G("TankRoof", New.Dome(white, Vector3.zero, TankR + 0.1f, 1.7f, 64).Pipe(steel, Vector3.up * 1.6f, Vector3.up * 2.2f, 0.25f), TankAt);
            show_.Add(() => { float k = P("k.roof"); On(roof, k > 0f); roof.transform.position = TankAt + Vector3.up * (TankH + 0.3f + 7f * (1f - Mathf.SmoothStep(0f, 1f, k / 0.45f))); });
            // carrier pipe with its valve, and a level glass on the wall that shows how full the tank is
            var inlet = New.Pipe(bluePipe, new Vector3(31, 0.45f, -10.6f), new Vector3(9.3f, 0.45f, -10.6f), 0.3f, -1, 24).Pipe(bluePipe, new Vector3(9.3f, 0.45f, -10.7f), new Vector3(9.3f, 0.45f, -2.5f), 0.3f, -1, 24).Pipe(bluePipe, new Vector3(9.4f, 0.45f, -2.6f), new Vector3(7.4f, 0.45f, -2.2f), 0.3f, -1, 24).Pipe(steel, new Vector3(10.2f, 0.45f, -10.6f), new Vector3(9.7f, 0.45f, -10.6f), 0.42f, -1, 24); foreach (float x in new[] { 14f, 20f, 26f }) inlet.Box(concrete, new Vector3(x, 0.02f, -10.6f), new Vector3(0.5f, 0.5f, 0.9f));
            V(G("CarrierPipe", inlet, TankAt, true), () => From("k.roof")); var wheel = G("CarrierWheel", Wheel(), TankAt + new Vector3(9.3f, 1.2f, -10.6f)); V(wheel, () => From("k.roof")); show_.Add(() => wheel.transform.rotation = Quaternion.Euler(0, Now.key == "k.roof" && !crewTurn ? 260f * hold / HoldTime : 260f, 0));
            V(G("LevelGlass", New.Box(steel, new Vector3(0, 2.6f, 0.03f), new Vector3(0.62f, 5f, 0.05f)).Box(white, new Vector3(0, 2.6f, 0f), new Vector3(0.44f, 4.8f, 0.03f)), TankAt + new Vector3(-3.2f, 0.15f, -TankR + 0.55f)), () => From("k.roof")); var level = G("Level", New.Box(glowBlue, new Vector3(0, 2.35f, 0), new Vector3(0.34f, 4.7f, 0.03f)), TankAt + new Vector3(-3.2f, 0.4f, -TankR + 0.52f)); Grow(level, () => Now.key == "k.roof" ? P("k.roof") : From("k.roof") ? tank : 0f);
        }
        WaterMesh Wheel() { var m = New.Pipe(steel, Vector3.down * 0.5f, Vector3.up * 0.05f, 0.045f); const float R = 0.42f; for (int i = 0; i < 28; i++) { float a = i * Mathf.PI / 14f, b = (i + 1) * Mathf.PI / 14f; m.Pipe(glowlessRed ?? (glowlessRed = Tint(white, new Color(0.62f, 0.05f, 0.04f), 0.5f, 0f)), new Vector3(Mathf.Cos(a) * R, 0, Mathf.Sin(a) * R), new Vector3(Mathf.Cos(b) * R, 0, Mathf.Sin(b) * R), 0.035f, -1, 10, false); } for (int i = 0; i < 3; i++) { float a = i * Mathf.PI / 3f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R; m.Pipe(glowlessRed, -d, d, 0.022f, -1, 8); } return m; }
        Material glowlessRed;

        // ------------------------------------------------------------------ solar pumping station
        void Station()
        {
            var c = new Vector3(244, H, 18); V(G("PumpSlab", New.Box(concrete, new Vector3(0, 0f, 1), new Vector3(16, 0.24f, 11.4f)), c, true), () => From("u.base")); for (int i = 0; i < 8; i++) { int k = i; var p = new Vector3(i % 4 * 4.9f - 7.35f, 0, i < 4 ? -4.2f : 6.2f); var g = G("Column", New.Box(steel, new Vector3(0, 2f, 0), new Vector3(0.24f, 4f, 0.24f)).Box(steel, new Vector3(0, 0.15f, 0), new Vector3(0.5f, 0.06f, 0.5f)), c + p, true); V(g, () => i0(k) ? D("u.base", k == 0 ? 0 : 1) : P("u.base") > 0.08f * k); }
            bool i0(int k) => k == 0 || k == 3; var beams = New; foreach (float z in new[] { -4.2f, 6.2f }) beams.Box(steel, new Vector3(0, 4.1f, z), new Vector3(15.4f, 0.28f, 0.2f)); for (int i = 0; i < 6; i++) beams.Box(steel, new Vector3(i * 2.94f - 7.35f, 4.3f, 1f), new Vector3(0.12f, 0.2f, 11.6f)); V(G("Beams", beams, c), () => P("u.base") > 0.6f); var roof = G("StationRoof", New.Box(white, Vector3.zero, new Vector3(16.6f, 0.12f, 12.4f)), c + new Vector3(0, 4.5f, 1)); show_.Add(() => { float k = Mathf.Clamp01((P("u.base") - 0.65f) / 0.35f); On(roof, k > 0f); roof.transform.position = c + new Vector3(0, 4.46f + 4f * (1f - Mathf.SmoothStep(0, 1, k)), 1); });
            var back = New; for (int i = 0; i < 16; i++) back.Box(white, new Vector3(i - 7.5f, 2.05f, i % 2 == 0 ? 6.35f : 6.39f), new Vector3(1f, 3.8f, 0.05f)); V(G("StationWall", back, c, true), () => P("u.base") >= 1f);
            for (int i = 0; i < 3; i++)
            {
                int k = i; var at = c + new Vector3((i - 1) * 4.5f, 0.12f, -1f); var m = New.Box(concrete, new Vector3(0, 0.12f, 0), new Vector3(1.3f, 0.24f, 2.5f)).Pipe(bluePipe, new Vector3(0, 0.75f, -0.95f), new Vector3(0, 0.75f, -0.25f), 0.42f, -1, 28).Pipe(bluePipe, new Vector3(0, 0.75f, -0.25f), new Vector3(0, 0.75f, 0f), 0.42f, 0.2f, 28).Pipe(steel, new Vector3(0, 0.75f, 0), new Vector3(0, 0.75f, 0.2f), 0.09f).Pipe(paint, new Vector3(0, 0.75f, 0.2f), new Vector3(0, 0.75f, 1.05f), 0.33f, -1, 28).Box(steel, new Vector3(0, 1.12f, 0.6f), new Vector3(0.3f, 0.16f, 0.3f));
                for (int f = 0; f < 12; f++) { float a = f * Mathf.PI / 6f; m.Box(paint, new Vector3(Mathf.Cos(a) * 0.34f, 0.75f + Mathf.Sin(a) * 0.34f, 0.62f), new Vector3(0.05f, 0.03f, 0.8f), Quaternion.Euler(0, 0, a * Mathf.Rad2Deg)); } m.Pipe(bluePipe, new Vector3(0, 0.95f, -0.6f), new Vector3(0, 2.1f, -0.6f), 0.17f).Pipe(steel, new Vector3(0, 1.5f, -0.6f), new Vector3(0, 1.58f, -0.6f), 0.27f, -1, 20); V(G("PumpUnit", m, at, true), () => D("u.pump", k));
                var lamp = G("PumpLamp", New.Pipe(glowGreen, Vector3.zero, Vector3.up * 0.1f, 0.05f, 0.04f, 12), at + new Vector3(0.12f, 1.2f, 0.6f)); V(lamp, () => P("u.solar") > 0.7f);
            }
            V(G("Header", New.Pipe(bluePipe, new Vector3(-5.2f, 2.22f, -1.6f), new Vector3(9.5f, 2.22f, -1.6f), 0.22f).Pipe(bluePipe, new Vector3(9.4f, 2.22f, -1.6f), new Vector3(14f, 2.22f, -1.6f), 0.22f).Pipe(bluePipe, new Vector3(14f, 2.35f, -1.6f), new Vector3(14f, 0.4f, -1.6f), 0.22f), c), () => P("u.pump") > 0.4f);
            V(G("PowerBoards", New.Box(white, new Vector3(0, 1f, -3), new Vector3(0.5f, 1.9f, 1.3f)).Box(white, new Vector3(0, 1f, 3), new Vector3(0.5f, 1.9f, 1.3f)).Box(steel, new Vector3(-0.26f, 1.2f, -3), new Vector3(0.02f, 0.9f, 0.9f)).Box(steel, new Vector3(-0.26f, 1.2f, 3), new Vector3(0.02f, 0.9f, 0.9f)), new Vector3(235.6f, H, 18), true), () => From("u.pump") && (step > WaterPlan.Index("u.pump") || crewTurn));
            for (int r = 0; r < 4; r++)
            {
                int k = r; var legs = New; for (int i = 0; i < 6; i++) legs.Pipe(steel, new Vector3(i * 2.8f - 7f, 0, 0), new Vector3(i * 2.8f - 7f, 1.2f, 0), 0.05f); V(G("SolarLegs", legs, new Vector3(244, H, 30f + r * 4.2f), true), () => From("u.solar")); var pan = New; for (int i = 0; i < 8; i++) for (int j = 0; j < 2; j++) pan.Box(solar, new Vector3(i * 2.02f - 7.07f, 0, j * 1.12f - 0.56f), new Vector3(1.94f, 0.04f, 1.06f)).Box(white, new Vector3(i * 2.02f - 7.07f, -0.012f, j * 1.12f - 0.56f), new Vector3(1.99f, 0.04f, 1.11f));
                var g = G("SolarRow", pan, new Vector3(244, H + 1.3f, 30f + r * 4.2f)); show_.Add(() => { float t = Mathf.Clamp01(P("u.solar") * 5f - k); On(g, step > WaterPlan.Index("u.solar") || t > 0f); g.transform.rotation = Quaternion.Euler(-28f * Mathf.SmoothStep(0, 1, t), 0, 0); });
            }
        }

        // ------------------------------------------------------------------ purification
        void Filters()
        {
            Material[] fill = { Tint(concrete, new Color(0.45f, 0.42f, 0.38f), 0.2f), sand, Tint(steel, new Color(0.03f, 0.03f, 0.035f), 0.3f, 0f), Tint(mark, new Color(0.75f, 0.35f, 2.1f)) }; float z = 17f; var clear = Tint(glass, new Color(0.75f, 0.86f, 0.9f, 0.1f)); V(G("FilterSlab", New.Box(concrete, new Vector3(265.1f, 0, z), new Vector3(14.6f, 0.24f, 4.4f)), new Vector3(0, H, 0), true), () => From("f.order"));
            for (int i = 0; i < 4; i++)
            {
                int k = i; var at = new Vector3(FilterX[i], H + 0.12f, z); var m = New.Pipe(steel, new Vector3(0, 0, 0), new Vector3(0, 0.3f, 0), 1.2f, -1, 40).Pipe(clear, new Vector3(0, 0.3f, 0), new Vector3(0, 3.1f, 0), 1.12f, -1, 40, false).Pipe(steel, new Vector3(0, 3.1f, 0), new Vector3(0, 3.35f, 0), 1.2f, -1, 40).Dome(steel, new Vector3(0, 3.35f, 0), 1.2f, 0.4f, 40); if (i < 3) m.Pipe(bluePipe, new Vector3(1.1f, i % 2 == 0 ? 0.6f : 2.8f, 0), new Vector3(2.3f, i % 2 == 0 ? 0.6f : 2.8f, 0), 0.13f); V(G("Filter", m, at, true), () => From("f.order"));
                Grow(G("FilterFill", i < 3 ? New.Pipe(fill[i], Vector3.zero, Vector3.up * 1.7f, 1.06f, -1, 40) : New.Pipe(fill[3], new Vector3(-0.4f, 0, 0), new Vector3(-0.4f, 2.5f, 0), 0.05f).Pipe(fill[3], new Vector3(0.4f, 0, 0), new Vector3(0.4f, 2.5f, 0), 0.05f).Pipe(fill[3], new Vector3(0, 0, 0.4f), new Vector3(0, 2.5f, 0.4f), 0.05f), at + Vector3.up * 0.32f), () => step > WaterPlan.Index("f.order") || Now.key == "f.order" && (crewTurn || picked > k) ? 1f : 0f);
                var wm = Tint(water, Color.Lerp(new Color(0.42f, 0.25f, 0.09f), new Color(0.06f, 0.5f, 0.68f), i / 3f), 0.6f); Grow(G("FilterWater", New.Pipe(wm, Vector3.zero, Vector3.up * 0.95f, 1.05f, -1, 40), at + Vector3.up * (i < 3 ? 2.05f : 0.35f)), () => Mathf.Clamp01(P("f.order") * 4.4f - k));
            }
            V(G("LabTable", New.Box(white, new Vector3(0, 0.9f, 0), new Vector3(1.8f, 0.06f, 0.75f)).Pipe(steel, new Vector3(-0.8f, 0, -0.3f), new Vector3(-0.8f, 0.88f, -0.3f), 0.025f).Pipe(steel, new Vector3(0.8f, 0, -0.3f), new Vector3(0.8f, 0.88f, -0.3f), 0.025f).Pipe(steel, new Vector3(-0.8f, 0, 0.3f), new Vector3(-0.8f, 0.88f, 0.3f), 0.025f).Pipe(steel, new Vector3(0.8f, 0, 0.3f), new Vector3(0.8f, 0.88f, 0.3f), 0.025f).Box(steel, new Vector3(-0.55f, 1.05f, 0), new Vector3(0.26f, 0.25f, 0.3f)).Pipe(steel, new Vector3(-0.55f, 1.15f, -0.05f), new Vector3(-0.55f, 1.42f, -0.16f), 0.04f), new Vector3(274, H, 10.9f), true), () => From("f.lab"));
            for (int i = 0; i < 3; i++) { int k = i; var at = new Vector3(273.8f + i * 0.35f, H + 0.93f, 10.95f); V(G("Beaker", New.Pipe(glass, Vector3.zero, Vector3.up * 0.24f, 0.07f, -1, 18, false).Pipe(k == 0 ? dirty : clean, Vector3.up * 0.005f, Vector3.up * 0.17f, 0.063f, -1, 18), at), () => From("f.lab")); }
        }

        // ------------------------------------------------------------------ smart network, main valve, leak
        void Network()
        {
            for (int i = 0; i < 3; i++) { int k = i; float x = new[] { 248f, 265f, 282f }[i]; V(G("Sensor", New.Pipe(steel, Vector3.zero, Vector3.up * 1.5f, 0.045f).Box(white, new Vector3(0, 1.6f, 0), new Vector3(0.34f, 0.42f, 0.2f)).Box(solar, new Vector3(0, 1.95f, 0), new Vector3(0.5f, 0.03f, 0.36f), Quaternion.Euler(-25, 0, 0)).Pipe(steel, new Vector3(0.12f, 1.8f, 0), new Vector3(0.12f, 2.35f, 0), 0.01f), At(x, -5.7f), true), () => D("s.sens", k)); var ok = G("SensorOk", New.Box(glowGreen, Vector3.zero, new Vector3(0.12f, 0.05f, 0.02f)), At(x, -5.7f, 1.65f) + Vector3.forward * 0.11f); var bad = G("SensorBad", New.Box(glowRed, Vector3.zero, new Vector3(0.2f, 0.09f, 0.03f)), ok.transform.position); V(ok, () => D("s.sens", k) && !(LeakOn && Mathf.Abs(LeakX - x) < 14f) && Mathf.Repeat(Time.time + k * 0.4f, 1.6f) < 1.1f); V(bad, () => LeakOn && D("s.sens", k) && Mathf.Abs(LeakX - x) < 14f && Mathf.Repeat(Time.time, 0.5f) < 0.28f); }
            var s = new Vector3(231, H, 8); V(G("Screen", New.Box(steel, new Vector3(0, 1.9f, 0), new Vector3(3.6f, 2.2f, 0.14f)).Pipe(steel, new Vector3(-1.3f, 0, 0), new Vector3(-1.3f, 0.85f, 0), 0.07f).Pipe(steel, new Vector3(1.3f, 0, 0), new Vector3(1.3f, 0.85f, 0), 0.07f).Box(Tint(solar, new Color(0.01f, 0.025f, 0.05f), 0.9f), new Vector3(0, 1.9f, -0.075f), new Vector3(3.4f, 2f, 0.01f)), s, true), () => From("s.screen"));
            var map = New; for (int i = 0; i < 4; i++) { map.Box(glowBlue, new Vector3(-1f + i * 0.55f, 2.15f, 0), new Vector3(0.025f, 1.15f, 0.01f)); if (i < 3) map.Box(glowBlue, new Vector3(-0.17f, 1.7f + i * 0.45f, 0), new Vector3(2.4f, 0.025f, 0.01f)); } V(G("ScreenMap", map, s + Vector3.back * 0.09f), () => D("s.screen", 0)); for (int i = 0; i < 6; i++) { int k = i; var b = G("ScreenBar", New.Box(glowGreen, new Vector3(0, 0.25f, 0), new Vector3(0.16f, 0.5f, 0.01f)), s + new Vector3(-1.35f + i * 0.24f, 1f, -0.092f)); Grow(b, () => D("s.screen", 0) ? 0.45f + 0.4f * Mathf.PerlinNoise(Time.time * 0.6f, k * 3f) : 0f); }
            var dot = G("ScreenLeak", New.Box(glowRed, Vector3.zero, new Vector3(0.17f, 0.17f, 0.012f)), s + Vector3.back * 0.1f); show_.Add(() => { On(dot, LeakOn && Mathf.Repeat(Time.time, 0.7f) < 0.4f); dot.transform.position = s + new Vector3(-0.45f, 2.15f, -0.1f); });
            var v = At(238, -6); V(G("MainValve", New.Box(concrete, new Vector3(0, 0.1f, 0), new Vector3(1.5f, 0.24f, 1.5f)).Pipe(bluePipe, new Vector3(0, 0.2f, 0), new Vector3(0, 0.75f, 0), 0.3f, -1, 24).Pipe(steel, new Vector3(0, 0.62f, 0), new Vector3(0, 0.7f, 0), 0.42f, -1, 24), v, true), () => From("k.steel")); var w = G("MainWheel", Wheel(), v + Vector3.up * 1.12f); V(w, () => From("k.steel")); show_.Add(() => w.transform.rotation = Quaternion.Euler(0, Now.key == "o.valve" ? (crewTurn ? 900f : 900f * hold / 4.5f) : Now.key == "e.shut" && !crewTurn ? -500f * hold / HoldTime : 0f, 0));
            var clamp = G("Clamp", New.Pipe(steel, new Vector3(-0.35f, 0, 0), new Vector3(0.35f, 0, 0), 0.5f, -1, 28).Box(yellow, new Vector3(0, 0.52f, 0), new Vector3(0.5f, 0.12f, 0.2f)), Vector3.zero); var bit = G("BrokenPipe", New.Pipe(bluePipe, new Vector3(-1.7f, 0, 0), new Vector3(1.7f, 0, 0), 0.42f, -1, 28), Vector3.zero); show_.Add(() => { var at = new Vector3(LeakX, PipeEnd(0).y, WaterGround.TrenchZ); On(bit, land.hole > 0.05f); bit.transform.position = at; On(clamp, land.hole > 0.05f && D("e.fix", 0)); clamp.transform.position = at; });
            var wet = G("WetGround", New.Pipe(Tint(water, new Color(0.10f, 0.13f, 0.12f), 0.92f), Vector3.zero, Vector3.up * 0.05f, 1f, -1, 40), Vector3.zero); show_.Add(() => { bool on = Now.key == "e.shut" && !crewTurn; On(wet, on); wet.transform.position = At(LeakX, WaterGround.TrenchZ, 0.03f); float r = 1.9f; wet.transform.localScale = new Vector3(r, 1, r * 0.8f); });
        }

        // ------------------------------------------------------------------ rain harvest, greywater
        void Pond()
        {
            var pool = G("PondWater", New.Disc(clean, Vector3.zero, 1f, 56), new Vector3(250, H, -30)); show_.Add(() => { float k = step > WaterPlan.Index("r.gates") ? 1f : Now.key == "r.gates" ? (crewTurn ? 0.86f + 0.14f * q : hits / (float)Gates * 0.86f) : 0f; On(pool, k > 0.01f); pool.transform.position = new Vector3(250, Mathf.Lerp(H - 1.65f, H - 0.42f, k), -30); float r = Mathf.Lerp(4.6f, 7.1f, k); pool.transform.localScale = new Vector3(r, 1, r); });
            var ch = New.Box(concrete, new Vector3(274.5f, 0.05f, -30f), new Vector3(33f, 0.1f, 2.1f)).Box(concrete, new Vector3(274.5f, 0.3f, -28.95f), new Vector3(33f, 0.6f, 0.2f)).Box(concrete, new Vector3(274.5f, 0.3f, -31.05f), new Vector3(33f, 0.6f, 0.2f)); V(G("RainChannel", ch, new Vector3(0, H, 0), true), () => P("r.dig") > 0.7f); var flow = G("ChannelWater", New.Box(clean, new Vector3(274.5f, 0.24f, -30f), new Vector3(33f, 0.05f, 1.9f)), new Vector3(0, H, 0)); V(flow, () => Now.key == "r.gates"); show_.Add(() => flow.transform.position = new Vector3(0, H + 0.06f * Mathf.Sin(Time.time * 2.2f), 0));
            for (int i = 0; i < 3; i++)
            {
                int k = i; var at = new Vector3(GateX[i], H, -30f); V(G("GateFrame", New.Box(steel, new Vector3(0, 0.9f, 1.05f), new Vector3(0.18f, 1.8f, 0.18f)).Box(steel, new Vector3(0, 0.9f, -1.05f), new Vector3(0.18f, 1.8f, 0.18f)).Box(steel, new Vector3(0, 1.8f, 0), new Vector3(0.2f, 0.16f, 2.3f)), at, true), () => P("r.dig") > 0.85f); var g = G("GatePlate", New.Box(paint, new Vector3(0, 0.42f, 0), new Vector3(0.07f, 0.84f, 1.9f)), at); float up = 0f; show_.Add(() => { On(g, P("r.dig") > 0.85f); up = Mathf.MoveTowards(up, step >= WaterPlan.Index("r.gates") && lit != k && (hits > 0 || crewTurn || step > WaterPlan.Index("r.gates")) || lit == k && hold > 0f ? 0.8f : 0f, Time.deltaTime * 1.4f); g.transform.position = at + Vector3.up * up; });
                var l = G("GateLamp", New.Box(glowRed, new Vector3(0, 2.05f, 0), new Vector3(0.3f, 0.34f, 2f)), at); V(l, () => lit == k);
            }
        }
        void Basins()
        {
            for (int i = 0; i < 3; i++)
            {
                int k = i; var at = new Vector3(BasinX[i], H, -21); V(G("Basin", New.Ring(concrete, Vector3.zero, 2.5f, 0.22f, 1.35f, 48).Disc(concrete, Vector3.up * 0.1f, 2.4f).Ring(white, Vector3.up * 1.35f, 2.6f, 0.42f, 0.1f, 48).Box(steel, new Vector3(0, 1.62f, 0), new Vector3(0.5f, 0.06f, 5.2f)).Pipe(steel, new Vector3(0, 0.3f, 0), new Vector3(0, 1.9f, 0), 0.08f), at, true), () => k != 1 ? D("g.tank", k / 2) : P("g.tank") > 0.3f); if (i < 2) V(G("BasinPipe", New.Pipe(bluePipe, new Vector3(2.4f, 0.8f, 0), new Vector3(4.2f, 0.8f, 0), 0.14f), at), () => P("g.tank") > 0.6f);
                var m = new Material(dirty); var w = G("BasinWater", New.Disc(m, Vector3.zero, 2.26f, 40), at + Vector3.up * 0.2f); show_.Add(() => { float f = P("g.tank"); On(w, f > 0.05f); w.transform.position = at + Vector3.up * Mathf.Lerp(0.15f, 1.12f, f); float c = Mathf.Clamp01(P("g.air") * 1.5f - 0.2f * k + 0.12f * k) * (0.45f + 0.275f * k); m.SetColor("_BaseColor", Color.Lerp(new Color(0.27f, 0.21f, 0.13f), new Color(0.05f, 0.36f, 0.46f), c)); });
                var lamp = G("AirLamp", New.Pipe(glowGreen, Vector3.zero, Vector3.up * 0.12f, 0.06f, 0.05f, 12), at + new Vector3(0, 1.9f, 0)); V(lamp, () => D("g.air", k));
            }
            var palm = GameObject.Find("Palm"); // greywater feeds the shade trees beside the basins once it is clean
            var beds = New.Box(concrete, new Vector3(287.5f, 0.2f, -26f), new Vector3(16f, 0.4f, 0.16f)).Box(concrete, new Vector3(287.5f, 0.2f, -24.4f), new Vector3(16f, 0.4f, 0.16f)).Box(soil, new Vector3(287.5f, 0.14f, -25.2f), new Vector3(16f, 0.3f, 1.5f)); V(G("GreenBed", beds, new Vector3(0, H, 0), true), () => P("g.air") >= 1f); if (!palm) return; for (int i = 0; i < 4; i++) { var t = Instantiate(palm, root); t.name = "ShadePalm"; t.transform.SetPositionAndRotation(new Vector3(281.5f + i * 4f, H + 0.25f, -25.2f), Quaternion.Euler(0, i * 77f, 0)); V(t, () => P("g.air") >= 1f); }
        }

        // ------------------------------------------------------------------ yard, light, effects
        void Dressing()
        {
            var yard = New; for (int r = 0; r < 3; r++) for (int i = 0; i < 4 - r; i++) yard.Pipe(bluePipe, new Vector3(301f + i * 0.9f + r * 0.45f, 0.43f + r * 0.78f, 24f), new Vector3(301f + i * 0.9f + r * 0.45f, 0.43f + r * 0.78f, 30f), 0.42f, -1, 24, false).Pipe(steel, new Vector3(301f + i * 0.9f + r * 0.45f, 0.43f + r * 0.78f, 24f), new Vector3(301f + i * 0.9f + r * 0.45f, 0.43f + r * 0.78f, 30f), 0.385f, -1, 24, false, true); yard.Box(board, new Vector3(302.4f, 0.04f, 25.2f), new Vector3(4f, 0.1f, 0.2f)).Box(board, new Vector3(302.4f, 0.04f, 28.8f), new Vector3(4f, 0.1f, 0.2f)); G("PipeYard", yard, new Vector3(0, H - 0.03f, 0), true);
            for (int i = 0; i < 7; i++) { var c = New.Pipe(orange, Vector3.zero, Vector3.up * 0.7f, 0.17f, 0.03f, 20).Pipe(white, Vector3.up * 0.32f, Vector3.up * 0.46f, 0.116f, 0.085f, 20).Box(orange, new Vector3(0, 0.02f, 0), new Vector3(0.42f, 0.04f, 0.42f)); G("Cone", c, At(226f + i * 0.1f, -4f + i * 1.9f), true); }
            masts = new GameObject("WaterMasts"); masts.transform.SetParent(root, false); floods = new Light[3]; var lamp = Tint(mark, new Color(3.2f, 3.1f, 2.8f)); int n = 0; foreach (var at in new[] { new Vector3(229, H, 27), new Vector3(304, H, 36), new Vector3(303, H, -38) })
            {
                Vector3 to = new Vector3(264, H, -2) - at; float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; var g = G("Mast", New.Pipe(steel, Vector3.zero, Vector3.up * 13f, 0.13f, 0.09f).Box(concrete, new Vector3(0, 0.2f, 0), new Vector3(1, 0.5f, 1)).Box(steel, new Vector3(0, 13f, 0), new Vector3(2.4f, 0.12f, 0.12f)).Box(steel, new Vector3(-0.8f, 13f, 0.2f), new Vector3(0.8f, 0.55f, 0.22f), Quaternion.Euler(28, 0, 0)).Box(steel, new Vector3(0.8f, 13f, 0.2f), new Vector3(0.8f, 0.55f, 0.22f), Quaternion.Euler(28, 0, 0)).Box(lamp, new Vector3(-0.8f, 12.94f, 0.31f), new Vector3(0.7f, 0.45f, 0.02f), Quaternion.Euler(28, 0, 0)).Box(lamp, new Vector3(0.8f, 12.94f, 0.31f), new Vector3(0.7f, 0.45f, 0.02f), Quaternion.Euler(28, 0, 0)), at, true, masts.transform); g.transform.rotation = Quaternion.Euler(0, yaw, 0);
                var l = new GameObject("Flood").AddComponent<Light>(); l.transform.SetParent(masts.transform, false); l.transform.position = at + Vector3.up * 13f + to.normalized * 0.7f; l.transform.rotation = Quaternion.LookRotation(new Vector3(264, H, -2) - l.transform.position); l.type = LightType.Spot; l.range = 90f; l.spotAngle = 100f; l.innerSpotAngle = 60f; l.color = new Color(1f, 0.96f, 0.88f); l.shadows = LightShadows.None; floods[n++] = l;
            }
        }

        ParticleSystem Jet(string name, Material m, float rate_, float speed, float size, float life, float gravity, float angle, Color c, int max = 900)
        {
            var g = new GameObject(name); g.transform.SetParent(root, false); var p = g.AddComponent<ParticleSystem>(); var a = p.main; a.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed); a.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size); a.startLifetime = life; a.gravityModifier = gravity; a.startColor = c; a.simulationSpace = ParticleSystemSimulationSpace.World; a.maxParticles = max;
            var e = p.emission; e.rateOverTime = rate_; e.enabled = false; var s = p.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = angle; s.radius = 0.12f; g.transform.rotation = Quaternion.Euler(-90, 0, 0); var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return p;
        }
        /// <summary>Drops drawn out along their way, so a jet reads as water and not as steam.</summary>
        static ParticleSystem Water(ParticleSystem p) { var r = p.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 1.6f; r.velocityScale = 0.05f; return p; }
        static void Run(ParticleSystem p, bool on) { var e = p.emission; if (e.enabled != on) e.enabled = on; }

        void Effects()
        {
            leakJet = Water(Jet("LeakJet", spray, 650, 9.5f, 0.3f, 1.7f, 1f, 7f, new Color(0.72f, 0.88f, 1f, 1f), 1300)); burstJet = Water(Jet("BurstJet", spray, 650, 10f, 0.3f, 1.7f, 1f, 16f, new Color(0.72f, 0.88f, 1f, 1f), 1300)); inflow = Jet("Inflow", spray, 60, 3f, 0.4f, 0.9f, 1f, 14f, new Color(0.8f, 0.92f, 1f, 0.45f)); sparks = Jet("Sparks", mark, 90, 4.5f, 0.035f, 0.45f, 1f, 50f, Color.white, 200); bubbles = Jet("Bubbles", spray, 26, 0.5f, 0.3f, 0.6f, 0f, 60f, new Color(1, 1, 1, 0.35f)); var bs = bubbles.shape; bs.shapeType = ParticleSystemShapeType.Box; bs.scale = new Vector3(15f, 2.6f, 0.1f); bubbles.transform.position = new Vector3(287.5f, H + 1.15f, -21f);
            rain = Jet("Rain", spray, 2400, 0.1f, 0.09f, 0.85f, 0f, 0f, new Color(0.9f, 0.95f, 1f, 1f), 2400); var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26, 26, 0.1f); rain.transform.rotation = Quaternion.identity; sh.rotation = new Vector3(90, 0, 0); var v = rain.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = 1.5f; v.y = -19f; v.z = 0.5f; var rr = rain.GetComponent<ParticleSystemRenderer>(); rr.renderMode = ParticleSystemRenderMode.Stretch; rr.lengthScale = 2f; rr.velocityScale = 0.035f;
            ear = gameObject.AddComponent<AudioSource>(); ear.spatialBlend = 0f; ear.playOnAwake = false; hiss = new GameObject("Hiss").AddComponent<AudioSource>(); hiss.transform.SetParent(root, false); hiss.loop = true; hiss.spatialBlend = 1f; hiss.minDistance = 3f; hiss.maxDistance = 45f; hiss.playOnAwake = false; var data = new float[44100 * 2]; float last = 0f; for (int i = 0; i < data.Length; i++) { last = last * 0.6f + Random.Range(-1f, 1f) * 0.4f; data[i] = last * 0.7f; } var clip = AudioClip.Create("Hiss", data.Length, 1, 44100, false); clip.SetData(data, 0); hiss.clip = clip;
            show_.Add(() =>
            {
                bool live = Active && !Paused; Vector3 at = At(LeakX, WaterGround.TrenchZ); leakJet.transform.position = at; Run(leakJet, live && Now.key == "e.shut" && !crewTurn); burstJet.transform.position = new Vector3(248, PipeEnd(0).y + 0.4f, WaterGround.TrenchZ); Run(burstJet, burst && Now.key == "p.test"); inflow.transform.position = TankAt + new Vector3(6.5f, 4.8f, -2.4f); inflow.transform.rotation = Quaternion.LookRotation(new Vector3(-1, 0.1f, 0.2f)); Run(inflow, live && Now.key == "k.roof" && crewTurn && q < 0.42f); Run(bubbles, From("g.air") && P("g.air") > 0f && (Active || step >= WaterPlan.Count) && PlayerNear);
                bool noise = leakJet.emission.enabled || burstJet.emission.enabled; if (noise) hiss.transform.position = burst ? burstJet.transform.position : at; hiss.volume = Mathf.MoveTowards(hiss.volume, noise ? 0.5f : 0f, Time.deltaTime * 1.5f); if (hiss.volume > 0.01f && !hiss.isPlaying) hiss.Play(); else if (hiss.volume <= 0.01f && hiss.isPlaying) hiss.Stop();
                bool weld = false; if (live && Now.key == "p.weld") { if (!crewTurn && holding && target >= 0) { weld = true; sparks.transform.position = new Vector3(MarkPos(target).x, PipeEnd(0).y + 0.3f, WaterGround.TrenchZ + 0.38f); } else if (crewTurn && crew.Length > 2 && Mathf.Abs(crew[2].transform.position.x - WeldX) < 0.8f && crew[2].transform.position.z < -4.3f) { weld = true; sparks.transform.position = new Vector3(WeldX, PipeEnd(0).y + 0.3f, WaterGround.TrenchZ + 0.38f); } } Run(sparks, weld);
                bool hang = hook >= 0 && Now.key == "p.lay" && crewTurn; cable.enabled = hang; if (hang) { Vector3 p = pipeAt[hook]; cable.SetPosition(0, p + new Vector3(-1.2f, 0.42f, 0)); cable.SetPosition(1, exc.bucket ? exc.bucket.position : p + Vector3.up * 3f); cable.SetPosition(2, p + new Vector3(1.2f, 0.42f, 0)); }
                // the ground follows the work
                if (!(Now.key == "t.dig" && crewTurn)) land.dig = From("t.shore") ? 233f : 298f; else land.dig = Mathf.MoveTowards(land.dig, digTo, Dt * 2.6f); if (Now.key == "p.fill" && crewTurn) land.fill = Mathf.MoveTowards(land.fill, 234f + 67f * filled, Dt * 3f); else land.fill = From("k.steel") ? 302f : 230f;
                land.pond = P("r.dig"); land.holeX = LeakX; float hole = Now.key == "e.shut" ? P("e.shut") : Now.key == "e.fix" ? 1f - Mathf.Clamp01(P("e.fix") * 2.2f - 1f) : 0f; land.hole = step >= WaterPlan.Count ? 0f : hole;
                int time = sky ? sky.current : 0; bool lit_ = sky && sky.presets[time].lightsOn && (player.position - Center).sqrMagnitude < 260f * 260f; foreach (var l in floods) { l.enabled = lit_; l.intensity = time == 2 ? 1500f : 450f; }
            });
        }
        public float WeldX => q < 0.35f ? 254f : q < 0.7f ? 266f : 278f;
        public bool Welder(WaterCrew w) => w.index == 2 && Now.key == "p.weld" && crewTurn;

        void Ding(float hz, float vol = 0.25f, float len = 0.22f)
        {
            if (!ear) return; int k = Mathf.RoundToInt(hz / 20f) * 1000 + Mathf.RoundToInt(len * 100f); if (!tones.TryGetValue(k, out var c)) { int n = Mathf.RoundToInt(44100 * len); var d = new float[n]; for (int i = 0; i < n; i++) { float t = i / 44100f, e = Mathf.Min(1f, i / 200f) * Mathf.Exp(-t * 4.5f / len); d[i] = (Mathf.Sin(t * hz * 2f * Mathf.PI) + 0.3f * Mathf.Sin(t * hz * 4f * Mathf.PI)) * 0.6f * e; } c = AudioClip.Create("Tone", n, 1, 44100, false); c.SetData(d, 0); tones[k] = c; } ear.PlayOneShot(c, vol);
        }

        float stormWas;
        void Weather()
        {
            bool on = Active && Now.key == "r.gates" && PlayerNear; storm = Mathf.MoveTowards(storm, on ? 1f : 0f, Time.deltaTime / 3f); Run(rain, storm > 0.3f); if (storm > 0f && cam) rain.transform.position = cam.transform.position + Vector3.up * 11f + cam.transform.forward * 7f; if (!sky || storm <= 0f && stormWas <= 0f) return;
            if (storm <= 0f) { stormWas = 0f; sky.Apply(sky.current); return; } stormWas = storm; var p = sky.presets[sky.current]; if (sky.sun) sky.sun.intensity = p.sunIntensity * Mathf.Lerp(1f, 0.22f, storm); RenderSettings.fogDensity = Mathf.Lerp(p.fogDensity, 0.009f, storm); RenderSettings.fogColor = Color.Lerp(p.fogColor, new Color(0.36f, 0.40f, 0.45f) * (sky.current == 2 ? 0.3f : 1f), storm); RenderSettings.ambientSkyColor = p.ambientSky * Mathf.Lerp(1f, 0.7f, storm); var sb = RenderSettings.skybox; if (sb) { sb.SetFloat("_Exposure", p.skyExposure * Mathf.Lerp(1f, 0.5f, storm)); sb.SetFloat("_AtmosphereThickness", Mathf.Lerp(p.atmosphereThickness, 0.35f, storm)); sb.SetColor("_SkyTint", Color.Lerp(p.skyTint, new Color(0.5f, 0.5f, 0.5f), storm)); }
        }

        // ------------------------------------------------------------------ people and machines
        void People()
        {
            var sw = SiteWork.Instance; people = new GameObject("WaterCrew").transform; people.SetParent(root, false); people.gameObject.SetActive(false); machines = new GameObject("WaterMachines").transform; machines.SetParent(root, false); machines.gameObject.SetActive(false); if (!sw) return; var list = new List<WaterCrew>(); int n = 0;
            foreach (int i in new[] { 0, 1, 5, 6, 7, 8, 10, 11 })
            {
                if (i >= sw.crew.Length || !sw.crew[i]) continue; var g = Instantiate(sw.crew[i].gameObject, people); g.name = "Water_" + n; g.SetActive(true); var o = g.GetComponent<SiteWorker>(); var w = g.AddComponent<WaterCrew>(); w.anim = o.anim; w.hammer = o.hammer; w.load = o.load; w.tablet = o.tablet; w.boss = n < 2; w.carrier = n >= 6; w.index = n++; foreach (var t in new[] { w.hammer, w.load, w.tablet }) if (t) t.SetActive(false); DestroyImmediate(o); list.Add(w);
            }
            crew = list.ToArray(); Machine M(Machine m, string name) { if (!m) return null; var c = Instantiate(m, machines); c.name = name; c.water = this; c.gameObject.SetActive(false); all.Add(c); return c; }
            exc = M(sw.excavators[0], "WaterExcavator"); tips = new[] { M(sw.tippers[0], "WaterTipper_A"), M(sw.tippers[1], "WaterTipper_B") }; loader = M(sw.loader, "WaterLoader"); mixer = M(sw.mixers[0], "WaterMixer"); pump = M(sw.pump, "WaterPump"); people.gameObject.SetActive(true); machines.gameObject.SetActive(true); foreach (var w in crew) w.Init(this); people.gameObject.SetActive(false);
        }
        void Crowd(bool on) { if (people && people.gameObject.activeSelf != on) { people.gameObject.SetActive(on); if (on) foreach (var w in crew) w.Place(); } if (machines && machines.gameObject.activeSelf != on) machines.gameObject.SetActive(on); }
        public bool IsGround(Collider c) => c == land.floor || c == land.trench || c == land.basin || c.name == "DesertGround";
        public Vector3 Apart(WaterCrew me, Vector3 p)
        {
            void Off(Vector3 o, float r) { Vector3 d = p - o; d.y = 0f; float m = d.magnitude; if (m < r) p += (m > 0.01f ? d / m : Vector3.right) * (r - m) * 0.5f; } foreach (var w in crew) if (w != me) Off(w.transform.position, 0.8f); if (player && Foot) Off(player.position, 0.75f); return p;
        }

        // ------------------------------------------------------------------ marks and barriers
        void Marks()
        {
            var v = New; for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20f, b = (i + 1) * Mathf.PI / 20f; v.Box(mark, new Vector3(Mathf.Cos((a + b) / 2) * 0.68f, 0, Mathf.Sin((a + b) / 2) * 0.68f), new Vector3(0.1f, 0.012f, 0.115f), Quaternion.Euler(0, -(a + b) / 2 * Mathf.Rad2Deg, 0)); } ring = G("WaterMark", v, Vector3.zero).transform; arrow = G("WaterArrow", New.Pipe(mark, Vector3.zero, Vector3.up * 0.5f, 0.01f, 0.32f).Pipe(mark, Vector3.up * 0.5f, Vector3.up * 1.05f, 0.12f), Vector3.zero).transform; foreach (var t in new[] { ring, arrow }) { t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.gameObject.SetActive(false); }
            var gg = new GameObject("WaterClosedArea") { layer = 2 }; gg.transform.SetParent(root, false); gate = gg.AddComponent<BoxCollider>(); gate.enabled = false;
        }
        void Ring(bool on, Vector3 p, float k)
        {
            On(ring.gameObject, on); bool far = on && (p - player.position).sqrMagnitude > 4f; On(arrow.gameObject, far); if (!on) return; ring.position = p + Vector3.up * 0.06f; float s = Mathf.Lerp(1f, 0.55f, k) * (1f + 0.05f * Mathf.Sin(Time.time * 3f)); ring.localScale = new Vector3(s, 1f, s);
            if (far) { float z = Mathf.Clamp((p - player.position).magnitude / 11f, 1f, 4f); arrow.localScale = Vector3.one * z; arrow.position = p + Vector3.up * (1.9f + 0.15f * z * Mathf.Sin(Time.time * 3f)); arrow.rotation = Quaternion.Euler(0, Time.time * 50f, 0); }
        }
        void Close(Vector4 z)
        {
            if (z == closed) return; if (tapes.TryGetValue(closed, out var old)) old.SetActive(false); closed = z; gate.enabled = z != Vector4.zero; if (z == Vector4.zero) return; gate.transform.position = new Vector3((z.x + z.y) / 2, H + 1f, (z.z + z.w) / 2); gate.size = new Vector3(z.y - z.x, 8f, z.w - z.z);
            if (tapes.TryGetValue(z, out var g)) { g.SetActive(true); return; } var m = New; Vector3 C(int i) => new Vector3(i == 0 || i == 3 ? z.x : z.y, 0, i < 2 ? z.z : z.w); for (int i = 0; i < 4; i++) { Vector3 a = C(i), b = C((i + 1) % 4); int n = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 3.5f)); for (int k = 0; k < n; k++) { Vector3 p = Vector3.Lerp(a, b, k / (float)n), r = Vector3.Lerp(a, b, (k + 1) / (float)n); p.y = land.At(p.x, p.z); r.y = land.At(r.x, r.z); m.Pipe(orange, p, p + Vector3.up * 1.05f, 0.035f, 0.03f, 10).Pipe(steel, p, p + Vector3.up * 0.06f, 0.17f, -1, 16); for (int s = 0; s < 8; s++) { Vector3 u = Vector3.Lerp(p, r, s / 8f) + Vector3.up * (0.98f - 0.12f * Mathf.Sin(s / 8f * Mathf.PI)), w = Vector3.Lerp(p, r, (s + 1) / 8f) + Vector3.up * (0.98f - 0.12f * Mathf.Sin((s + 1) / 8f * Mathf.PI)); m.Box(s % 2 == 0 ? Red : white, (u + w) / 2, new Vector3(0.008f, 0.07f, (w - u).magnitude), Quaternion.LookRotation(w - u)); } } }
            tapes[z] = G("WaterTape", m, Vector3.zero);
        }
        Material Red => glowlessRed ?? (glowlessRed = Tint(white, new Color(0.62f, 0.05f, 0.04f), 0.5f, 0f));

        // ------------------------------------------------------------------ the water running into the city
        void City()
        {
            net = new GameObject("CityFlow").transform; net.SetParent(root, false); void L(Vector3 at, Vector3 dir, float len, float from) { var g = G("Flow", New.Box(glowBlue, new Vector3(0, 0, 0.5f), new Vector3(1.6f, 0.05f, 1f)), at, false, net); g.transform.rotation = Quaternion.LookRotation(dir); g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lines.Add((g.transform, at, dir, len, from)); }
            const float y = 0.42f; L(new Vector3(238, H + 0.1f, -6), new Vector3(-32, -(H - y), 6).normalized, 32.7f, 0f); L(new Vector3(206, y, 0), Vector3.left, 400f, 32f); foreach (float x in new[] { 120f, 0f, -120f }) { L(new Vector3(x, y, 0), Vector3.forward, 200f, 32f + 206f - x); L(new Vector3(x, y, 0), Vector3.back, 200f, 32f + 206f - x); } foreach (float z in new[] { 120f, -120f }) { L(new Vector3(120, y, z), Vector3.left, 320f, 32f + 86f + 120f); L(new Vector3(120, y, z), Vector3.right, 85f, 32f + 86f + 120f); } net.gameObject.SetActive(false);
        }
        void Pulse(float d) { On(net.gameObject, d > 0f); if (d > 0f) foreach (var l in lines) { float k = Mathf.Clamp(d - l.from, 0f, l.len); On(l.t.gameObject, k > 0.1f); l.t.localScale = new Vector3(1, 1, Mathf.Max(0.1f, k)); } }

        void Show() { foreach (var a in show_) a(); }
    }
}
