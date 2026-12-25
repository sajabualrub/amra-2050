using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>The robot inside the pipe: drive on the wall, follow the sound of the escaping water, seal each leak from within, no digging.</summary>
    public partial class WaterStory
    {
        const float PR = 1.05f, Seat = 0.92f, ChR = 2.7f; public const int LeakCount = 5; static readonly Vector3 PipeBase = new Vector3(230f, -70f, 92f);
        class Leak { public Vector3 at, up; public float s, ang, cure; public bool shut; public GameObject crack, sleeve, mark; public ParticleSystem pull; }
        class Block { public float s, ang, half; }
        class Way { public List<Vector3> pts; public List<Leak> leaks = new List<Leak>(); public List<Block> blocks = new List<Block>(); public bool dead; public Way left, right; public Vector3 end, dir; public float enter; }
        Transform pipes, bot; Light lampBot, glow; AudioSource hissL, hissR; Way way; readonly List<Vector3> trail = new List<Vector3>(); readonly List<float> dist = new List<float>(); readonly List<(Way w, float from)> run = new List<(Way, float)>();
        float bs, ba, bv, press, beep, camRoll, crossT, choiceAt, ambient; int sealed_; bool choosing, curing; Leak near; string hint = ""; AudioSource motor; Color oldSky, oldEq, oldGr; float oldFog, oldReflect; Vector3 backTo;
        public bool RobotOn => robotOn; public int Sealed => sealed_; public float RobotS => bs; public float RobotAngle => ba; public bool Choosing => choosing; public bool RightIsLive => way != null && way.right != null && !way.right.dead; public float Press => press;
        /// <summary>Open leak ahead in this stretch: how far along and round (for the sound bar and the tests).</summary>
        public bool NextLeak(out float ds, out float da) { ds = da = 0f; float best = 1e9f; if (run.Count == 0) return false; foreach (var l in run[run.Count - 1].w.leaks) if (!l.shut && Mathf.Abs(l.s - bs) < best) { best = Mathf.Abs(l.s - bs); ds = l.s - bs; da = Mathf.DeltaAngle(ba, l.ang); } return best < 1e8f; }
        public bool Blocked(out float da) { da = 0f; if (run.Count == 0) return false; foreach (var b in run[run.Count - 1].w.blocks) if (b.s - bs > -0.5f && b.s - bs < 2.2f && Mathf.Abs(Mathf.DeltaAngle(ba, b.ang)) < b.half + 8f) { da = Mathf.DeltaAngle(ba, b.ang); return true; } return false; }

        static Vector3 Cat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);

        /// <summary>One stretch of pipe from a mouth: gentle bends, ends at the next chamber (or blind).</summary>
        Way Stretch(Vector3 from, Vector3 dir, float len, float bend, System.Random r, int leakN, bool dead)
        {
            var w = new Way { dead = dead }; var k = new List<Vector3> { from - dir * 4f, from, from + dir * 4f }; Vector3 p = from + dir * 4f, d = dir; int n = Mathf.RoundToInt((len - 8f) / 5f); for (int i = 0; i < n; i++) { d = Quaternion.Euler(0, bend * Mathf.Sin((i + 1f) / n * Mathf.PI), 0) * d; p += d * 5f; k.Add(p); } p += d * 4f; k.Add(p); k.Add(p + d * 4f);
            w.pts = new List<Vector3>(); for (int i = 1; i + 2 < k.Count; i++) for (int j = 0; j < 8; j++) w.pts.Add(Cat(k[i - 1], k[i], k[i + 1], k[i + 2], j / 8f)); w.pts.Add(k[k.Count - 2]); w.end = w.pts[w.pts.Count - 1]; w.dir = d; float L = Len(w.pts);
            var m = New.Tunnel(lining, w.pts, PR, 36); G("PipeInside", m, Vector3.zero, false, pipes).transform.position = Vector3.zero; var cs = pipes.GetChild(pipes.childCount - 1).GetComponent<Renderer>(); cs.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            // joints every few metres, a little water on the bottom
            var jt = New; for (float s = 5f; s < L - 1f; s += 6f) { Sample(w.pts, s, out var c, out var f); jt.Pipe(water.steel, c - f * 0.05f, c + f * 0.05f, PR - 0.012f, -1, 36, false, true).Pipe(water.steel, c - f * 0.055f, c - f * 0.05f, PR, PR - 0.012f, 36, false, true).Pipe(water.steel, c + f * 0.05f, c + f * 0.055f, PR - 0.012f, PR, 36, false, true); } G("Joints", jt, Vector3.zero, false, pipes).transform.position = Vector3.zero;
            if (!pipeWet) pipeWet = Tint(water.glass, new Color(0.24f, 0.4f, 0.42f, 0.38f), 0.9f); var wt = New; for (int i = 0; i + 1 < w.pts.Count; i++) { Vector3 f0 = Fwd(w.pts, i), f1 = Fwd(w.pts, i + 1), r0 = Vector3.Cross(Vector3.up, f0).normalized * 0.48f, r1 = Vector3.Cross(Vector3.up, f1).normalized * 0.48f, y = Vector3.down * 0.93f; wt.Face(pipeWet, w.pts[i] - r0 + y, w.pts[i] + r0 + y, w.pts[i + 1] + r1 + y, w.pts[i + 1] - r1 + y, Vector3.up); } G("PipeWater", wt, Vector3.zero, false, pipes).transform.position = Vector3.zero;
            float gap = (L - 10f) / Mathf.Max(1, leakN); for (int i = 0; i < leakN; i++) MakeLeak(w, 6f + gap * (i + 0.45f + 0.3f * (float)r.NextDouble()), (r.Next(2) == 0 ? -1 : 1) * (35f + 110f * (float)r.NextDouble()));
            for (float s = 9f; s < L - 7f; s += 9f) { bool free = true; foreach (var l in w.leaks) if (Mathf.Abs(l.s - s) < 3f) free = false; if (free) MakeBlock(w, s, r.Next(3) == 0 ? 0f : (r.Next(2) == 0 ? -1 : 1) * 40f * (float)r.NextDouble(), r); }
            if (dead) { Sample(w.pts, L - 0.4f, out var e, out var f); var cap = New.Pipe(water.steel, e, e + f * 0.1f, PR + 0.02f, -1, 36); for (int i = 0; i < 12; i++) { var q = Quaternion.AngleAxis(i * 30f, f) * Vector3.up * 0.88f; cap.Pipe(water.rebar, e + q - f * 0.05f, e + q, 0.045f, -1, 6); } G("BlindFlange", cap, Vector3.zero, false, pipes).transform.position = Vector3.zero; }
            return w;
        }
        static float Len(List<Vector3> p) { float l = 0; for (int i = 1; i < p.Count; i++) l += (p[i] - p[i - 1]).magnitude; return l; }
        static Vector3 Fwd(List<Vector3> p, int i) => (p[Mathf.Min(i + 1, p.Count - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
        static void Sample(List<Vector3> p, float s, out Vector3 at, out Vector3 f) { int i = 1; for (; i < p.Count - 1; i++) { float d = (p[i] - p[i - 1]).magnitude; if (s <= d) break; s -= d; } float q = (p[i] - p[i - 1]).magnitude; float t = Mathf.Clamp01(s / Mathf.Max(0.001f, q)); at = Vector3.Lerp(p[i - 1], p[i], t); f = Vector3.Slerp(Fwd(p, i - 1), Fwd(p, i), t); }
        /// <summary>Direction from the pipe's middle to its wall: 0 is the bottom, plus is to the right.</summary>
        static Vector3 Out(Vector3 f, float ang) => Quaternion.AngleAxis(ang, f) * (Quaternion.LookRotation(f) * Vector3.down);

        void MakeLeak(Way w, float s, float ang)
        {
            Sample(w.pts, s, out var c, out var f); Vector3 o = Out(f, ang), side = Vector3.Cross(f, o); var l = new Leak { s = s, ang = ang, at = c + o * PR, up = -o }; var m = New; var r = new System.Random(Mathf.RoundToInt(s * 77f + ang)); var hole = Tint(water.steel, new Color(0.005f, 0.005f, 0.006f), 0.7f, 0f); float a = -0.42f;
            Vector3 Wall(float along, float across) => c + f * along + Quaternion.AngleAxis(across / PR * Mathf.Rad2Deg, f) * o * (PR - 0.012f); float y = 0f; while (a < 0.42f) { float b = a + 0.07f + 0.05f * (float)r.NextDouble(), y2 = y + ((float)r.NextDouble() - 0.5f) * 0.11f, w1 = 0.05f * (1f - Mathf.Abs(a) * 1.9f) + 0.008f, w2 = 0.05f * (1f - Mathf.Abs(b) * 1.9f) + 0.008f; m.Face(hole, Wall(a, y - w1), Wall(b, y2 - w2), Wall(b, y2 + w2), Wall(a, y + w1), -o); a = b; y = y2; }
            l.crack = G("Crack", m, Vector3.zero, false, pipes); l.crack.transform.position = Vector3.zero;
            // what the robot's sensor shows once it is close: a ring of light round the crack
            var mk = New; for (int i = 0; i < 30; i++) { float u = i * 12f * Mathf.Deg2Rad; Vector3 q = Wall(Mathf.Cos(u) * 0.52f, Mathf.Sin(u) * 0.52f), n = Wall(Mathf.Cos(u) * 0.57f, Mathf.Sin(u) * 0.57f); if (i % 3 != 2) { Vector3 q2 = Wall(Mathf.Cos(u + 0.2f) * 0.52f, Mathf.Sin(u + 0.2f) * 0.52f), n2 = Wall(Mathf.Cos(u + 0.2f) * 0.57f, Mathf.Sin(u + 0.2f) * 0.57f); mk.Face(water.mark, q, q2, n2, n, -o); } } l.mark = G("LeakMark", mk, Vector3.zero, false, pipes); l.mark.transform.position = -o * 0.03f; l.mark.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.mark.SetActive(false);
            // drops drawn towards the crack: the water is on its way out
            var g = new GameObject("Pull"); g.transform.SetParent(pipes, false); g.transform.SetPositionAndRotation(l.at + l.up * 0.05f, Quaternion.LookRotation(l.up)); var p = g.AddComponent<ParticleSystem>(); var mm = p.main; mm.startSpeed = new ParticleSystem.MinMaxCurve(-1.9f, -1.2f); mm.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.1f); mm.startLifetime = 0.42f; mm.startColor = new Color(0.75f, 0.9f, 1f, 0.85f); mm.simulationSpace = ParticleSystemSimulationSpace.World; mm.maxParticles = 260; var e = p.emission; e.rateOverTime = 240f; var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.72f; sh.radiusThickness = 0.35f; var pr = g.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = water.spray; pr.renderMode = ParticleSystemRenderMode.Stretch; pr.lengthScale = 1.8f; pr.velocityScale = 0.06f; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.pull = p;
            // the sleeve that closes it: a blue lining ring, pressed on from within
            var sl = New.Pipe(water.bluePipe, -f * 0.55f, f * 0.55f, PR - 0.02f, -1, 40, false, true).Pipe(glowBlue, f * 0.55f, f * 0.575f, PR - 0.018f, -1, 40, false, true).Pipe(glowBlue, -f * 0.575f, -f * 0.55f, PR - 0.018f, -1, 40, false, true); l.sleeve = G("Sleeve", sl, Vector3.zero, false, pipes); l.sleeve.transform.position = c; l.sleeve.SetActive(false); w.leaks.Add(l);
        }

        /// <summary>Scale and roots that narrow the pipe: go round them on the wall.</summary>
        void MakeBlock(Way w, float s, float ang, System.Random r)
        {
            Sample(w.pts, s, out var c, out var f); float half = 26f + 10f * (float)r.NextDouble(); var m = New; if (r.Next(2) == 0) { for (int i = 0; i < 15; i++) { float a = ang + ((float)r.NextDouble() * 2f - 1f) * half, z = (float)r.NextDouble() * 0.5f - 0.25f, q = 0.09f + 0.13f * (float)r.NextDouble(); m.Box(lining, c + f * z + Out(f, a) * (PR - q * 0.4f), new Vector3(q * 1.5f, q, q * 1.3f), Quaternion.Euler(r.Next(360), r.Next(360), r.Next(360)), 1f); } }
            else for (int i = 0; i < 7; i++) { float a = ang + (i / 6f * 2f - 1f) * half * 0.85f; Vector3 p0 = c + Out(f, a) * PR, p = p0; float th = 0.035f + 0.025f * (float)r.NextDouble(); for (int k = 0; k < 4; k++) { var q = c + f * (((float)r.NextDouble() - 0.5f) * 0.55f) + Out(f, a + ((float)r.NextDouble() - 0.5f) * 26f) * (PR - 0.13f * (k + 1)); m.Pipe(bark, p, q, th, th * 0.7f, 7, false, false, 2f); p = q; th *= 0.7f; } }
            var g = G("Obstacle", m, Vector3.zero, false, pipes); g.transform.position = Vector3.zero; w.blocks.Add(new Block { s = s, ang = ang, half = half });
        }

        /// <summary>Round inspection chamber between stretches; mouths are cut into its wall.</summary>
        void Chamber(Vector3 c, params Vector3[] mouths)
        {
            const float y0 = -0.93f, y1 = 2.6f; const int A = 150, V_ = 34; var m = New; for (int i = 0; i < A; i++) for (int j = 0; j < V_; j++)
            {
                float a0 = i * 2f * Mathf.PI / A, a1 = (i + 1) * 2f * Mathf.PI / A, h0 = Mathf.Lerp(y0, y1, j / (float)V_), h1 = Mathf.Lerp(y0, y1, (j + 1f) / V_); Vector3 P(float a, float h) => c + new Vector3(Mathf.Cos(a) * ChR, h, Mathf.Sin(a) * ChR); Vector3 mid = P((a0 + a1) / 2f, (h0 + h1) / 2f); bool cut = false; foreach (var d in mouths) if (Vector3.Dot(mid - c, d) > 0f && Vector3.Cross(mid - c, d).magnitude < PR + 0.07f) cut = true; if (cut) continue; Vector3 n = -new Vector3(Mathf.Cos((a0 + a1) / 2f), 0, Mathf.Sin((a0 + a1) / 2f));
                m.Face(water.concrete, P(a0, h0), P(a1, h0), P(a1, h1), P(a0, h1), n, 0.4f);
            }
            m.Disc(water.concrete, c + Vector3.up * y0, ChR + 0.1f, 60).Box(water.concrete, c + Vector3.up * (y1 + 0.1f), new Vector3(ChR * 2.2f, 0.2f, ChR * 2.2f)); m.Disc(pipeWet, c + Vector3.up * (y0 + 0.02f), 1.1f, 40); for (int i = 0; i < 9; i++) m.Pipe(water.steel, c + new Vector3(-0.2f, y0 + 0.4f + i * 0.33f, -ChR + 0.12f), c + new Vector3(0.2f, y0 + 0.4f + i * 0.33f, -ChR + 0.12f), 0.018f, -1, 8); G("Chamber", m, Vector3.zero, false, pipes).transform.position = Vector3.zero;
            foreach (var d in mouths) { var col = Instantiate(pipeShort, pipes); col.transform.position = c + d * (ChR - 0.02f); col.transform.rotation = Quaternion.LookRotation(d); col.transform.localScale = new Vector3(2.5f, 2.5f, 0.5f); }
            var l = new GameObject("ChamberLamp").AddComponent<Light>(); l.transform.SetParent(pipes, false); l.transform.position = c + Vector3.up * 2.1f; l.type = LightType.Point; l.range = 6.5f; l.intensity = 5f; l.color = new Color(1f, 0.85f, 0.62f); l.shadows = LightShadows.None; m = New.Box(warm, c + Vector3.up * 2.45f, new Vector3(0.7f, 0.05f, 0.16f)); var lg = G("ChamberLight", m, Vector3.zero, false, pipes); lg.transform.position = Vector3.zero; lg.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void BuildPipes(int seed)
        {
            pipes = new GameObject("PipeNetwork").transform; pipes.SetParent(transform, false); var r = new System.Random(seed); Vector3 o = PipeBase; Way first = null, last = null; Vector3 c = o, d = Vector3.forward, back = Vector3.zero; int[] leakN = { 1, 2, 2 }; float[] len = { 34f, 42f, 46f };
            for (int i = 0; i < 3; i++)
            {
                Vector3 L = Quaternion.Euler(0, -48f, 0) * d, R = Quaternion.Euler(0, 48f, 0) * d; bool right = r.Next(2) == 0; Vector3 go = i == 0 ? d : right ? R : L; var w = Stretch(c + go * ChR, go, len[i], i == 0 ? 7f : right ? 6f : -6f, r, leakN[i], false);
                if (i == 0) { first = w; Chamber(c, go); } else { Vector3 no = right ? L : R; var dead = Stretch(c + no * ChR, no, 17f, right ? -5f : 5f, r, 0, true); last.left = right ? dead : w; last.right = right ? w : dead; Chamber(c, back, L, R); }
                last = w; back = -w.dir; d = w.dir; c = w.end + d * ChR;
            }
            Chamber(c, back); way = first; run.Clear(); trail.Clear(); trail.Add(o - Vector3.forward * 1.2f); trail.Add(o); Append(first);
            bot = Instantiate(robotModel, pipes).transform; bot.name = "Robot"; bot.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; lampBot = new GameObject("RobotLamp").AddComponent<Light>(); lampBot.transform.SetParent(bot, false); lampBot.transform.localPosition = new Vector3(0, 0.62f, 0.3f); lampBot.transform.localRotation = Quaternion.Euler(-9f, 0, 0); lampBot.type = LightType.Spot; lampBot.spotAngle = 92f; lampBot.innerSpotAngle = 20f; lampBot.range = 24f; lampBot.intensity = 34f; lampBot.color = new Color(0.93f, 0.97f, 1f); lampBot.shadows = LightShadows.Soft; glow = new GameObject("RobotGlow").AddComponent<Light>(); glow.transform.SetParent(bot, false); glow.transform.localPosition = new Vector3(0, 1.0f, -1.3f); glow.type = LightType.Point; glow.range = 5f; glow.intensity = 2.2f; glow.color = new Color(1f, 0.93f, 0.82f);
            hissL = Noise("HissL"); hissR = Noise("HissR"); foreach (var h in new[] { hissL, hissR }) { h.transform.SetParent(pipes, true); h.spatialBlend = 1f; h.minDistance = 1.2f; h.maxDistance = 26f; h.rolloffMode = AudioRolloffMode.Linear; } motor = Hum();
        }
        AudioSource Hum() { var a = new GameObject("Motor").AddComponent<AudioSource>(); a.transform.SetParent(pipes, false); a.loop = true; a.playOnAwake = false; a.spatialBlend = 0f; a.volume = 0f; const int n = 22050; var d = new float[n]; for (int i = 0; i < n; i++) { float t = i / 44100f; d[i] = (Mathf.Sin(t * 88f * 2f * Mathf.PI) * 0.5f + Mathf.Sin(t * 176f * 2f * Mathf.PI) * 0.3f + Mathf.Sin(t * 352f * 2f * Mathf.PI) * 0.12f) * 0.5f; } a.clip = AudioClip.Create("Motor", n, 1, 44100, false); a.clip.SetData(d, 0); return a; }

        float RunEndWas; 
        void Append(Way w)
        {
            Measure(); RunEndWas = dist[dist.Count - 1] - 0.1f;
            // through the chamber in a smooth curve, then along the stretch
            Vector3 a = trail[trail.Count - 1], b = w.pts[0], f = (w.pts[1] - w.pts[0]).normalized; if (run.Count > 0) { Vector3 fa = run[run.Count - 1].w.dir; Vector3 mid = a + fa * ChR; for (int i = 1; i < 8; i++) { float t = i / 8f; trail.Add(Vector3.Lerp(Vector3.Lerp(a, mid, t), Vector3.Lerp(mid, b, t), t)); } }
            Measure(); w.enter = run.Count > 0 ? RunEndWas : 0.6f; float from = run.Count > 0 || trail.Count > 0 ? dist[dist.Count - 1] + (b - trail[trail.Count - 1]).magnitude : 0f; trail.AddRange(w.pts); Measure(); run.Add((w, from)); foreach (var l in w.leaks) if (l.sleeve && l.crack) l.s += from; foreach (var q in w.blocks) q.s += from; way = w;
        }
        void Measure() { dist.Clear(); float s = 0f; for (int i = 0; i < trail.Count; i++) { if (i > 0) s += (trail[i] - trail[i - 1]).magnitude; dist.Add(s); } }
        float RunEnd => dist[dist.Count - 1];

        IEnumerator EnterPipe()
        {
            changing = true; pc.enabled = false; yield return Fade(1f, 0.5f); backTo = O + HoleAt + new Vector3(0, 0.05f, -2f); sealed_ = 0; BuildPipes(Random.Range(1, 100000)); bs = 1.4f; ba = bv = press = 0f; choosing = curing = false; robotOn = true; hint = ""; if (tpc) tpc.enabled = false; foreach (var q in player.GetComponentsInChildren<Renderer>()) if (q.enabled) { q.enabled = false; hidden.Add(q); } if (vi) vi.enabled = false; cc.enabled = false;
            oldSky = RenderSettings.ambientSkyColor; oldEq = RenderSettings.ambientEquatorColor; oldGr = RenderSettings.ambientGroundColor; oldFog = RenderSettings.fogDensity; oldReflect = RenderSettings.reflectionIntensity; RenderSettings.ambientSkyColor = RenderSettings.ambientEquatorColor = RenderSettings.ambientGroundColor = new Color(0.13f, 0.125f, 0.12f); RenderSettings.fogDensity = 0f; RenderSettings.reflectionIntensity = 0.2f; oldFov = cam.fieldOfView; cam.fieldOfView = 68f; if (sky && sky.sun) sky.sun.enabled = false; camPos = Vector3.zero; changing = false;
            Say(UI.T("W للأمام، وA وD للف على جدار الماسورة. اتبع صوت التسريب", "W drives, A and D climb round the pipe wall. Follow the sound of the leak")); yield return Fade(0f, 0.7f);
        }
        readonly List<Renderer> hidden = new List<Renderer>(); float oldFov = 60f; Vector3 camPos, camUp = Vector3.up;

        IEnumerator LeavePipe(bool done)
        {
            changing = true; if (done) { Say(UI.T("انسدّت كل التسريبات، وبدون ما نحفر الشارع", "Every leak is sealed, and nobody dug up the street")); Ding(990f, 0.3f, 0.5f); yield return new WaitForSeconds(2.2f); } yield return Fade(1f, 0.6f); robotOn = false; if (pipes) Destroy(pipes.gameObject); pipes = null; run.Clear();
            RenderSettings.ambientSkyColor = oldSky; RenderSettings.ambientEquatorColor = oldEq; RenderSettings.ambientGroundColor = oldGr; RenderSettings.fogDensity = oldFog; RenderSettings.reflectionIntensity = oldReflect; if (sky && sky.sun) sky.sun.enabled = true; cam.fieldOfView = oldFov; foreach (var q in hidden) if (q) q.enabled = true; hidden.Clear(); if (vi) vi.enabled = true; Warp(backTo, 0f); if (tpc) tpc.enabled = true; pc.enabled = true; changing = false; if (done) Save(Part.Years); if (!done || !AllBuilt) yield return Fade(0f, 0.6f);
        }

        void RobotUpdate()
        {
            if (changing || !pipes) { if (motor) motor.volume = 0f; if (hissL) { Vol(hissL, 0f); Vol(hissR, 0f); } if (pipes) Follow(); return; } if (AmraInput.LeaveBuildPressed) { StartCoroutine(LeavePipe(false)); return; }
            var cur = run[run.Count - 1]; Vector2 mv = AmraInput.Move; near = null; float end = RunEnd; bool mouthEnd = !cur.w.dead && cur.w.left != null, last = !cur.w.dead && cur.w.left == null;
            foreach (var l in cur.w.leaks) if (!l.shut && Mathf.Abs(l.s - bs) < 0.85f && Mathf.Abs(Mathf.DeltaAngle(ba, l.ang)) < 24f) near = l;
            foreach (var l in cur.w.leaks) On(l.mark, !l.shut && Mathf.Abs(l.s - bs) < 7f && Time.time % 0.9f < 0.62f);
            curing = near != null && AmraInput.WorkHeld; press = Mathf.Clamp01(press + (curing ? 0.62f : -0.5f) * Time.deltaTime);
            if (choosing)
            {
                bv = 0f; bool a = mv.x < -0.5f, b = mv.x > 0.5f; if (Time.time > choiceAt + 0.4f && (a || b)) { choosing = false; Append(b ? cur.w.right : cur.w.left); Ding(620f); } else if (mv.y < -0.5f) { choosing = false; bs -= 0.3f; }
            }
            else
            {
                float want = near != null && (curing || press > 0.02f) ? 0f : mv.y * (AmraInput.Sprint ? 6.2f : 4f); bv = Mathf.MoveTowards(bv, want, 11f * Time.deltaTime); if (!(curing || press > 0.02f && near != null)) ba += mv.x * (120f + 30f * Mathf.Abs(bv) / 6f) * Time.deltaTime; ba = Mathf.DeltaAngle(0f, ba);
                float ns = bs + bv * Time.deltaTime; blocked = false; foreach (var b in cur.w.blocks) if (Mathf.Abs(Mathf.DeltaAngle(ba, b.ang)) < b.half + 6f && Mathf.Abs(ns - b.s) < 0.72f && Mathf.Abs(ns - b.s) < Mathf.Abs(bs - b.s) + 0.0001f) { ns = bs; bv = 0f; blocked = true; }
                float lim = cur.w.dead ? end - 1.2f : mouthEnd ? end - 0.1f : end - 0.3f; if (ns > lim) { ns = lim; bv = 0f; if (mouthEnd) { bool all = cur.w.leaks.TrueForAll(l => l.shut); if (all) { choosing = true; choiceAt = Time.time; Ding(500f); } else if (Time.time > noteT + 3f) Say(UI.T("لسا في تسريب ورا، اسمع منيح", "There is still a leak behind you, listen")); } else if (last) { if (sealed_ >= LeakCount) { StartCoroutine(LeavePipe(true)); return; } if (Time.time > noteT + 3f) Say(UI.T("لسا في تسريب ورا، اسمع منيح", "There is still a leak behind you, listen")); } else if (Time.time > noteT + 3f) Say(UI.T("خط مسكّر. ارجع لورا (S) واختار الطريق الثاني", "A dead end. Reverse (S) and take the other way")); }
                float first = run.Count > 1 ? cur.w.enter : 0.6f; if (ns < first) { ns = first; bv = Mathf.Max(0f, bv); if (cur.w.dead) { BackOut(); ns = bs; } } bs = Mathf.Max(0.6f, ns);
            }
            // steady pressure while the sleeve cures: hold E, let go before the red
            if (near != null) { if (press > 0.5f && press < 0.82f) near.cure += Time.deltaTime / 2.6f; if (press > 0.97f) { near.cure = Mathf.Max(0f, near.cure - 0.35f); press = 0.25f; Ding(240f, 0.3f, 0.35f); Say(UI.T("ضغط عالي! ارفع إيدك عن E قبل الأحمر", "Too much pressure! Let go of E before the red")); } if (near.cure >= 1f) Seal(near); }
            Pose(); Follow(); Listen(run[run.Count - 1].w);
        }
        bool blocked; Material pipeWet;
        void BackOut() { var w = run[run.Count - 1].w; float from = run[run.Count - 1].from; foreach (var q in w.blocks) q.s -= from; run.RemoveAt(run.Count - 1); int keep = trail.Count - w.pts.Count - 7; trail.RemoveRange(keep, trail.Count - keep); Measure(); way = run[run.Count - 1].w; bs = RunEnd - 0.1f; choosing = true; choiceAt = Time.time; }

        void Seal(Leak l) { l.shut = true; l.sleeve.SetActive(true); l.crack.SetActive(false); l.mark.SetActive(false); var e = l.pull.emission; e.enabled = false; press = 0f; sealed_++; Ding(880f, 0.3f, 0.35f); string[] ar = { "انسدّ الأول! بالأنابيب بنسمع التسريب قبل ما نشوفه", "ممتاز! البطانة انلصقت من جوّا، والشارع ما انحفر", "ثلاثة! كل تسريب صغير بيضيّع مي طول السنة", "ضل واحد!", "خلصت التسريبات! كمّل لآخر الماسورة" }, en = { "The first one is sealed! In a pipe you hear a leak before you see it", "Well done! The lining went on from inside, the street was not dug up", "Three! Even a small leak loses water all year round", "One to go!", "No leaks left! Drive on to the end of the pipe" }; int i = Mathf.Min(sealed_ - 1, 4); Say(UI.T(ar[i], en[i])); }

        void Along(float s, out Vector3 at, out Vector3 f) { int i = 1; while (i < trail.Count - 1 && dist[i] < s) i++; float t = Mathf.Clamp01((s - dist[i - 1]) / Mathf.Max(0.001f, dist[i] - dist[i - 1])); at = Vector3.Lerp(trail[i - 1], trail[i], t); f = Vector3.Slerp(Fwd(trail, i - 1), Fwd(trail, i), t); }
        void Pose()
        {
            // on the chamber floor the robot stands upright again
            float d = 99f; foreach (var r in run) { if (r.w != run[0].w) d = Mathf.Min(d, Mathf.Abs(bs - r.from)); d = Mathf.Min(d, bs < r.from ? r.from - bs : 99f); } float edge = RunEnd - bs; if (!run[run.Count - 1].w.dead) d = Mathf.Min(d, edge); if (run.Count > 1 && bs < run[run.Count - 1].from) d = 0f; if (bs < run[0].from) d = 0f; float lim = d >= 3f ? 180f : Mathf.Lerp(0f, 180f, (d - 0.35f) / 2.65f); ba = Mathf.Clamp(ba, -lim, lim);
            Along(bs, out var c, out var f); Vector3 o = Out(f, ba); bot.position = c + o * Seat; bot.rotation = Quaternion.LookRotation(f, -o);
        }
        void Follow()
        {
            Along(Mathf.Max(0.05f, bs - 2.35f), out var c, out var f); Along(bs, out var bc, out var bf); Vector3 up = Vector3.Slerp(Vector3.up, bot.up, 0.45f), p = c + bot.up * 0.3f; if (bs < 2.4f) p -= f * (2.4f - bs) * 0.6f; if (camPos == Vector3.zero) { camPos = p; camUp = up; } float k = 1f - Mathf.Exp(-9f * Time.deltaTime); camPos = Vector3.Lerp(camPos, p, k); camUp = Vector3.Slerp(camUp, up, k); Vector3 look = bc + bf * 1.6f + bot.up * -0.18f; cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(look - camPos, camUp));
        }

        public float Signal { get; private set; }
        void Listen(Way w)
        {
            motor.pitch = 0.8f + Mathf.Abs(bv) * 0.12f; Vol(motor, 0.05f + Mathf.Abs(bv) * 0.018f, 0.4f); Signal = 0f; float vl = 0f, vr = 0f;
            if (choosing) { Vector3 a = w.left.pts[2], b = w.right.pts[2]; hissL.transform.position = a; hissR.transform.position = b; vl = w.left.dead ? 0f : 0.75f; vr = w.right.dead ? 0f : 0.75f; Signal = 0.4f; }
            else { Leak n = null; float best = 1e9f; foreach (var l in w.leaks) if (!l.shut) { float d = Mathf.Abs(l.s - bs) + Mathf.Abs(Mathf.DeltaAngle(ba, l.ang)) / 60f; if (d < best) { best = d; n = l; } } if (n != null) { Signal = Mathf.Clamp01(1f - best / 22f); hissL.transform.position = n.at; vl = 0.15f + 0.85f * Signal * Signal; beep -= Time.deltaTime; if (beep <= 0f && Signal > 0.05f) { beep = Mathf.Lerp(1.3f, 0.14f, Signal); Ding(Mathf.Lerp(520f, 1240f, Signal), 0.09f, 0.07f); } } }
            if (Time.timeScale > 0f) { Vol(hissL, vl); Vol(hissR, vr); }
        }
    }
}
