using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>What the machines of the water project do in each step.</summary>
    public partial class WaterWork
    {
        Machine exc, loader, mixer, pump; Machine[] tips; readonly List<Machine> all = new List<Machine>(); readonly List<Coroutine> jobs = new List<Coroutine>();
        float digTo = 298f, laid, filled; bool digDone; Machine atSpot; readonly Vector3[] pipeAt = new Vector3[9]; int hook = -1; string jobKey;

        void StopJobs() { foreach (var j in jobs) if (j != null) StopCoroutine(j); jobs.Clear(); foreach (var m in all) if (m) m.Stop(); atSpot = null; hook = -1; jobKey = null; }
        void Job(IEnumerator e) => jobs.Add(StartCoroutine(e));

        /// <summary>Progress of a step that ends when a machine is done, -1 when it runs on time.</summary>
        float JobProgress()
        {
            if (jobKey != Now.key) return -1f; switch (Now.key) { case "t.dig": return digDone && land.dig < 233.3f ? 1f : Mathf.Min(0.99f, (298f - land.dig) / 65f); case "p.lay": return laid >= 9f ? 1f : Mathf.Min(0.99f, laid / 9f); case "p.fill": return filled >= 1f && land.fill > 300.5f ? 1f : Mathf.Min(0.99f, (land.fill - 234f) / 67f); default: return -1f; }
        }

        void StartJobs()
        {
            string prev = jobKey; StopJobs(); if (!exc) return; string k = Now.key; int s = step; int I(string x) => WaterPlan.Index(x); bool dig = k == "t.dig", lay = k == "p.lay", fill = k == "p.fill", pour = k == "k.pour", pond = k == "r.dig"; bool fresh0 = prev == null && !crewTurn;
            if (!crewTurn)
            {
                // machines stand ready for the coming step
                bool e1 = s <= I("p.fill") || pond, l1 = s >= I("p.weld") && s <= I("p.fill"), p1 = pour || k == "k.steel";
                On2(exc, e1, dig || s < I("t.dig") ? new Vector3(305, 0, -6) : pond ? new Vector3(250, 0, -41) : s <= I("p.lay") ? new Vector3(231, 0, -6) : new Vector3(305, 0, 0.3f), pond ? 0f : 90f);
                foreach (var t in tips) On2(t, s <= I("t.dig"), new Vector3(222, 0, t == tips[0] ? 4f : 9.5f), 90f); On2(loader, l1, new Vector3(227, 0, -17), 90f); On2(mixer, p1, new Vector3(293, 0, -3.5f), 80f); On2(pump, p1, new Vector3(284, 0, -3f), 259.3f); return;
            }
            jobKey = k; if (dig) { digDone = false; digTo = 298f; Job(DigLine()); for (int i = 0; i < 2; i++) Job(Haul(tips[i], i)); } else if (lay) { laid = 0f; Job(LayPipes()); } else if (fill) { filled = 0f; Job(FillLine()); } else if (pour) Job(PourTank()); else if (pond) Job(DigPond());
        }
        /// <summary>Switches a machine on or off; one that already works here keeps its place.</summary>
        void On2(Machine m, bool on, Vector3 p, float yaw) { if (!m) return; if (!on) { m.gameObject.SetActive(false); return; } bool far = !m.gameObject.activeSelf || (m.transform.position - p).magnitude > 45f; m.gameObject.SetActive(true); m.bucketFill = 0f; m.bedT = 0f; m.drumSpeed = 0f; if (far) { m.swingT = m.stickT = m.bucketT = m.boomT = m.armT = m.shovelT = 0f; m.load = 0f; m.Place(p, yaw); m.Pose(0f, true); } }

        IEnumerator W(float s) { while (s > 0f) { s -= Dt; yield return null; } }
        IEnumerator Go(Machine m, float v, bool back, params float[] xz) { var p = new Vector3[xz.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector3(xz[2 * i], 0, xz[2 * i + 1]); m.Drive(v, back, p); while (m.Driving) yield return null; }

        /// <summary>Is something in the way of a machine? 0 free, 1 a moving machine, 2 the player, 3 a standing machine.</summary>
        public int Blocked(Machine m, Vector3 dir)
        {
            Vector3 p = m.transform.position, side = new Vector3(dir.z, 0, -dir.x); float brake = m.Speed * m.Speed / 6.4f + m.Speed * 0.15f; if (player && Foot) { Vector3 d = player.position - p; float a = Vector3.Dot(d, dir); if (Mathf.Abs(d.y) < 3f && a > 0f && a < m.length * 0.5f + 3f + brake && Mathf.Abs(Vector3.Dot(d, side)) < 2f) return 2; }
            foreach (var o in all) { if (o == m || !o.gameObject.activeInHierarchy) continue; Vector3 d = o.transform.position - p; float a = Vector3.Dot(d, dir); if (a <= 0.5f || a > 26f) continue; Vector3 f = o.transform.forward; float al = Mathf.Abs(Vector3.Dot(f, dir)) * o.length * 0.5f + 1f, wide = Mathf.Abs(Vector3.Dot(f, side)) * o.length * 0.5f + 1.35f; if (a - al < m.length * 0.5f + 1.2f + brake && Mathf.Abs(Vector3.Dot(d, side)) < wide + 1.2f) return o.Driving ? 1 : 3; }
            return 0;
        }

        /// <summary>One bucket: into the ground at digDir, out at dumpDir (compass directions).</summary>
        IEnumerator Bucket(Machine m, float digDir, float dumpDir)
        {
            float yaw = m.transform.eulerAngles.y; m.swingT = Mathf.DeltaAngle(yaw, digDir); m.boomT = -8f; m.stickT = -38f; m.bucketT = -20f; m.bucketFill = 0f; yield return W(1.2f); m.boomT = 9f; yield return W(0.8f); m.Dust(8); m.stickT = 8f; m.bucketT = 45f; m.boomT = 7f; yield return W(0.7f); m.bucketFill = 1f; m.Dust(6); m.bucketT = 72f; yield return W(0.4f);
            m.boomT = -26f; m.stickT = -28f; m.bucketT = 88f; yield return W(0.5f); m.swingT = Mathf.DeltaAngle(yaw, dumpDir); m.stickT = -42f; yield return W(1.4f); m.bucketT = -8f; yield return W(0.3f); m.Spill(26); m.bucketFill = 0f; var t = atSpot; if (t && !t.Driving && Mathf.Abs(t.transform.position.x - m.transform.position.x) < 4f) { t.load = Mathf.Min(1f, t.load + 0.34f); t.Dust(4); } yield return W(0.35f);
        }

        IEnumerator DigLine()
        {
            var m = exc; if (m.transform.position.x > 291.5f) yield return Go(m, 3.2f, true, 291, -6);
            while (true) { float x = m.transform.position.x; digTo = Mathf.Max(233f, x + 5.4f); yield return Bucket(m, 90f, 0f); if (x < 231.5f) break; float nx = Mathf.Max(230.5f, x - 8f); yield return Go(m, 2.6f, true, nx, -6); }
            digTo = 233f; m.swingT = 0f; m.stickT = m.bucketT = m.boomT = 0f; yield return W(1.5f); digDone = true;
        }

        IEnumerator Haul(Machine m, int i)
        {
            yield return W(i * 5f);
            while (true)
            {
                while (atSpot && atSpot != m) yield return null; atSpot = m; float ex = exc.transform.position.x; yield return Go(m, 6.5f, false, 227, 0.9f, Mathf.Max(233f, ex + 1f), 0f);
                while (m.load < 1f) { ex = exc.transform.position.x + 1f; if (!exc.Driving && Mathf.Abs(m.transform.position.x - ex) > 2f) yield return Go(m, 2.8f, m.transform.position.x > ex, ex, 0f); yield return null; }
                float x = m.transform.position.x; atSpot = null; yield return Go(m, 7f, false, Mathf.Min(296f, x + 14f), 0f, 302, 1.5f, 306, 6.5f, 300, 11f); m.bedT = 48f; yield return W(1.6f); m.Spill(40); m.load = 0f; m.Dust(14); yield return W(1.4f); m.bedT = 0f; yield return W(1f); yield return Go(m, 8f, false, 286, 11f, 232, 11f, 223, 8f, 221, 4f);
            }
        }

        IEnumerator LayPipes()
        {
            var m = exc; if (m.transform.position.x < 240f) yield return Go(m, 3f, false, 235, -2.4f, 239, 0.2f, 244.5f, 0.3f);
            for (int i = 0; i < 9; i++)
            {
                float x = PipeX(i); if (Mathf.Abs(m.transform.position.x - x) > 1f) yield return Go(m, 3.2f, false, x - 0.5f, 0.3f); float yaw = m.transform.eulerAngles.y; m.swingT = Mathf.DeltaAngle(yaw, 180f); m.boomT = -30f; m.stickT = 4f; m.bucketT = 40f; yield return W(1.1f); hook = i; Vector3 a = PipeStart(i), b = PipeEnd(i); m.boomT = -24f; m.stickT = -34f;
                for (float t = 0f; t < 1f; t += Dt / 2.9f) { float up = Mathf.SmoothStep(0f, 1f, t / 0.3f), over = Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.35f), down = Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f); if (t > 0.6f) m.boomT = -14f; pipeAt[i] = new Vector3(a.x, Mathf.Lerp(a.y + 0.9f * up, b.y, down), Mathf.Lerp(a.z, b.z, over)); laid = i + t * 0.95f; yield return null; }
                pipeAt[i] = b; hook = -1; laid = i + 1f; yield return W(0.25f);
            }
            m.boomT = m.stickT = m.bucketT = m.swingT = 0f;
        }

        IEnumerator FillLine()
        {
            var m = loader; land.fill = 234f; Vector3 p = m.transform.position; if (p.x < 233f) yield return Go(m, 6f, false, 234, -17.4f, 240, -15.2f, 241.5f, -13.2f);
            for (int i = 0; i <= 8; i++) { float x = 242f + i * 6.6f; m.shovelT = 0f; m.armT = 0f; yield return Go(m, 2.6f, false, x, -12.6f); m.Dust(16); m.Spill(20); filled = (i + 1) / 9.01f; m.armT = -14f; yield return W(0.7f); if (i < 8) { yield return Go(m, 3.4f, true, x + 3f, -18.4f); m.armT = 0f; } }
            filled = 1f; yield return Go(m, 3f, true, 296, -19f);
        }

        IEnumerator PourTank() { if (mixer) mixer.drumSpeed = 70f; while (true) { if (pump) pump.swingT = Mathf.Sin(clock * 0.45f) * 15f; yield return null; } }
        IEnumerator DigPond() { while (true) { for (int i = -1; i <= 1; i++) yield return Bucket(exc, i * 28f, 105f); } }

        static float PipeX(int i) => 245f + 6f * i;
        static Vector3 PipeStart(int i) => new Vector3(PipeX(i), H + 0.5f, -2.9f);
        static Vector3 PipeEnd(int i) => new Vector3(PipeX(i), H - WaterGround.Depth + 0.6f, WaterGround.TrenchZ);
    }
}
