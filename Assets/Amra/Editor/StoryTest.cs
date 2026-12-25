using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Amra.EditorTools
{
    /// <summary>Plays the water story by itself with real key presses and writes what happened to a log.</summary>
    public static class StoryTest
    {
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance; static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>(); static WaterStory s; static string log; static int shot, wait; static CharacterController cc;
        static object Get(string n) => typeof(WaterStory).GetField(n, F).GetValue(s); static string Panel => Get("panel").ToString();
        static void Log(string m) => File.AppendAllText(log, m + "\n");
        static void Check(string what, bool ok) => Log((ok ? "PASS " : "FAIL ") + what);
        static Key[] mine = new Key[0], before = new Key[0]; static readonly HashSet<string> strange = new HashSet<string>();
        static void Keys(params Key[] k) { before = mine; mine = k; InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(k)); }
        /// <summary>A key from the real keyboard spoils a test: say so in the log.</summary>
        static void Watch(UnityEngine.InputSystem.LowLevel.InputEventPtr e, InputDevice d)
        {
            if (!(d is Keyboard kb) || !(e.IsA<UnityEngine.InputSystem.LowLevel.StateEvent>() || e.IsA<UnityEngine.InputSystem.LowLevel.DeltaStateEvent>())) return;
            foreach (var c in kb.allKeys) if (c != null && c.ReadValueFromEvent(e, out float v) && v > 0.5f && System.Array.IndexOf(mine, c.keyCode) < 0 && System.Array.IndexOf(before, c.keyCode) < 0 && strange.Add(c.keyCode.ToString())) Log("NOTE a real key was pressed: " + c.keyCode + " at " + Time.time.ToString("F1"));
        }
        static void Shot(string n) => ScreenCapture.CaptureScreenshot(Shots.Dir + "t_" + n + ".png");
        public static void Begin(string part)
        {
            log = Shots.Dir + "story_" + part + ".log"; File.WriteAllText(log, ""); s = WaterStory.Instance; cc = Object.FindFirstObjectByType<PlayerController>().GetComponent<CharacterController>(); Time.captureFramerate = 20; stack.Clear(); siteWas = -2;
            stack.Push(part == "week" ? WeekRun() : part == "pipe" ? PipeRun() : part == "years" ? YearsRun() : part == "dry" ? DryRun() : part == "walk" ? WalkRun() : part == "link" ? LinkRun() : part == "door" ? DoorRun() : Others()); EditorApplication.update -= Tick; EditorApplication.update += Tick; strange.Clear(); InputSystem.onEvent -= Watch; InputSystem.onEvent += Watch;
        }
        static int last;
        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; } if (Time.frameCount == last) return; last = Time.frameCount; Watch(); if (wait > 0) { wait--; return; }
            try { if (stack.Count == 0) { Keys(); Time.captureFramerate = 0; EditorApplication.update -= Tick; Log("END"); return; } var t = stack.Peek(); if (!t.MoveNext()) stack.Pop(); else if (t.Current is IEnumerator i) stack.Push(i); else if (t.Current is int n) wait = n; } catch (System.Exception e) { Log("FAIL exception " + e); stack.Clear(); }
        }
        static int siteWas = -2, waterWas = -2;
        /// <summary>The player's own progress in the other jobs must not move while the story is played.</summary>
        static void Watch() { int a = PlayerPrefs.GetInt("amra.site.step", -1), b = PlayerPrefs.GetInt("amra.water.step", -1); if (a != siteWas || b != waterWas) Log("other jobs: building " + a + " water " + b + " | working " + SiteWork.Instance.Working + " active " + SiteWork.Instance.Active + " paused " + SiteWork.Instance.Paused + " t " + Time.time.ToString("F1")); siteWas = a; waterWas = b; }
        static IEnumerator Tap(Key k) { Keys(k); yield return 2; Keys(); yield return 3; }
        static void Tele(Vector3 local) { cc.enabled = false; cc.transform.position = WaterStory.O + local; cc.enabled = true; }
        static Vector3 Stand(string k) { var a = new object[] { k, null, null, null, null }; typeof(WaterStory).GetMethod("Place", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, a); return (Vector3)a[1]; }
        static float F_(string n) => (float)Get(n);

        /// <summary>Walks with the body's own collisions; says where it got stuck.</summary>
        static IEnumerator Walk(string name, params Vector3[] way)
        {
            foreach (var w in way) { int n = 0; while (true) { Vector3 d = WaterStory.O + w - cc.transform.position; d.y = 0; if (d.magnitude < 0.12f) break; if (++n > 400) { Check("walk " + name + " stuck at " + (cc.transform.position - WaterStory.O).ToString("F2") + " going to " + w.ToString("F1"), false); yield break; } cc.Move(d.normalized * Mathf.Min(0.08f, d.magnitude) + Vector3.down * 0.06f); yield return 0; } }
            Check("walk " + name + " end " + (cc.transform.position - WaterStory.O).ToString("F2"), true);
        }
        static IEnumerator Start_()
        {
            Tele(new Vector3(5.8f, 0.1f, -9.5f)); yield return 20; Shot("invite"); yield return 2; yield return Tap(Key.C); yield return 30; Check("C starts the story", s.Active);
        }
        static IEnumerator Hold(string key, float litres) { Keys(Key.E); int n = 0; while (F_("poured") < litres && n++ < 900 && s.Litres > 0) yield return 0; if (key != null) { Shot(key); yield return 1; } Keys(); yield return 8; }

        static IEnumerator WalkRun()
        {

            Tele(new Vector3(5.8f, 0.1f, -16f)); yield return 5;
            yield return Walk("gate-door-hall-kitchen", new Vector3(5.8f, 0, -9f), new Vector3(6.05f, 0, -5.9f), new Vector3(6.05f, 0, -4.3f), new Vector3(4.4f, 0, -3.9f)); Shot("hall"); yield return 3;
            yield return Walk("hall-living-kitchen", new Vector3(4.3f, 0, 1.08f), new Vector3(2.6f, 0, 1.08f), new Vector3(1.4f, 0, 0.8f)); Shot("kitchen"); yield return 3; Tele(new Vector3(4.3f, 0.05f, 0.2f)); yield return 3; yield return Walk("toilet and back", new Vector3(4.3f, 0, -0.4f), new Vector3(5.55f, 0, -0.35f), new Vector3(4.3f, 0, -0.4f)); yield return Walk("bath and back", new Vector3(4.3f, 0, -2.25f), new Vector3(5.75f, 0, -2.25f), new Vector3(4.3f, 0, -2.25f));
            Tele(new Vector3(7.7f, 0.1f, -6.2f)); yield return 3; yield return Walk("stairs", new Vector3(7.68f, 0, -5.2f), new Vector3(7.68f, 0, 0.5f), new Vector3(5.5f, 0, 0.6f)); Check("on the roof " + (cc.transform.position.y - WaterStory.O.y).ToString("F2"), cc.transform.position.y - WaterStory.O.y > 2.6f); Shot("roof"); yield return 3;
        }

        static IEnumerator WeekRun()
        {
            yield return WalkRun(); yield return Start_(); Check("intro panel " + Panel, Panel == "Week"); Shot("p_week"); yield return 25; yield return Tap(Key.E); yield return 5; Check("panel closed", Panel == "None"); Tele(Stand("valve") + Vector3.up * 0.1f); yield return 12; Shot("valve"); Keys(Key.E); yield return 90; Keys(); yield return 10; Check("tank filled " + s.Litres, s.Litres > 1990 && s.DayNow == 1);
            int guard = 0; while (Panel != "Result" && guard++ < 60)
            {
                if (!s.Active) { Check("story still running on day " + s.DayNow, false); yield break; }
                if ((bool)Get("changing")) { yield return 20; continue; } if (Panel == "Reuse" || Panel == "Neighbour") { Shot("p_" + Panel); yield return 25; yield return Tap(Key.Digit1); yield return 5; continue; }
                if (s.LeakOn) { Tele(Stand("leak") + Vector3.up * 0.05f); yield return 8; Shot("leak"); yield return 2; Keys(Key.E); yield return 90; Keys(); yield return 8; Check("leak fixed", !s.LeakOn); }
                var today = (List<int>)Get("today"); if (today.Count == 0) { yield return 20; continue; } var j = WaterStory.Jobs[today[0]]; float before = s.Litres; int d = s.DayNow; Tele(Stand(j.key) + Vector3.up * 0.05f); yield return 10; yield return Hold(d <= 2 || j.key == "clean" ? "j_" + j.key : null, (j.min + j.max) / 2f); Check("day " + d + " " + j.key + " used " + (before - s.Litres).ToString("F0") + " left " + s.Litres.ToString("F0"), before - s.Litres >= j.min); yield return 10;
            }
            Shot("p_Result"); yield return 25; Check("week survived, left " + s.Litres.ToString("F0") + " wasted " + s.Wasted.ToString("F0"), !s.Dry && s.DayNow == 7 && s.Litres > 0); yield return Tap(Key.E); yield return 5; Check("goes on to the pipe " + s.At, s.At == WaterStory.Part.Pipe);
        }

        static IEnumerator DryRun()
        {
            PlayerPrefs.SetInt(WaterStory.SaveKey, 4); s.GetType().GetProperty("At").GetSetMethod(true).Invoke(s, new object[] { WaterStory.Part.Done }); yield return Start_(); Check("replay from 2026 " + s.At, s.At == WaterStory.Part.Week && Panel == "Week"); yield return 25; yield return Tap(Key.E); Tele(Stand("valve") + Vector3.up * 0.1f); yield return 12; Keys(Key.E); yield return 90; Keys(); yield return 10;
            // leave in the middle and come back
            yield return Tap(Key.X); yield return 5; Check("X leaves", !s.Active && s.DayNow == 1); yield return Tap(Key.C); yield return 5; Check("C resumes day " + s.DayNow, s.Active && s.DayNow == 1); int guard = 0;
            while (Panel != "Result" && guard++ < 60) { if ((bool)Get("changing")) { yield return 20; continue; } if (Panel == "Reuse" || Panel == "Neighbour") { yield return 25; yield return Tap(Key.Digit2); yield return 5; continue; } var today = (List<int>)Get("today"); if (today.Count == 0) { yield return 20; continue; } var j = WaterStory.Jobs[today[0]]; Tele(Stand(j.key) + Vector3.up * 0.05f); yield return 10; yield return Hold(null, j.max * 1.9f); yield return 10; }
            Shot("p_dry"); yield return 25; Check("ran dry on day " + s.DayNow + " wasted " + s.Wasted.ToString("F0"), s.Dry); yield return Tap(Key.Digit1); yield return 5; Check("retry opens the week", Panel == "Week" && s.DayNow == 0); yield return 20; yield return Tap(Key.E);
        }

        static IEnumerator Enter() { Tele(new Vector3(3.2f, 0.1f, -16.9f)); yield return 15; Shot("entry"); yield return 2; if (!s.Active) yield return Tap(Key.C); yield return 5; yield return Tap(Key.E); yield return 5; Check("robot panel " + Panel, Panel == "Pipe"); Shot("p_pipe"); yield return 25; yield return Tap(Key.E); yield return 60; Check("in the pipe", s.RobotOn); }
        static IEnumerator PipeRun()
        {
            if (s.At == WaterStory.Part.Week) { PlayerPrefs.SetInt(WaterStory.SaveKey, 1); s.GetType().GetProperty("At").GetSetMethod(true).Invoke(s, new object[] { WaterStory.Part.Pipe }); } yield return Tap(Key.F1); yield return 5; Shot("credits"); yield return 3; yield return Tap(Key.F1); bool ar = UI.Arabic; UI.Arabic = false; yield return Enter(); UI.Arabic = ar; yield return Tap(Key.X); yield return 70; Check("X leaves the pipe", !s.RobotOn && cc.enabled); yield return Enter(); Shot("r_start"); bool wrong = false; int n = 0, sealedAt = 0, pics = 0; float lastS = 0, stuck = 0;
            while (s.RobotOn && n++ < 9000)
            {
                if ((bool)Get("changing")) { yield return 10; continue; }
                if (s.Choosing) { Shot("r_choice" + sealedAt); yield return 16; bool go = s.RightIsLive; if (!wrong) { wrong = true; go = !go; yield return Tap(go ? Key.D : Key.A); int k = 0; while (!s.Choosing && k++ < 500) { bool b = s.Blocked(out float q); float end = k < 200 ? 1 : -1; Keys(b && k < 200 ? (q > 0 ? new[] { Key.A } : new[] { Key.D }) : new[] { end > 0 ? Key.W : Key.S }); if (k == 190) Shot("r_dead"); yield return 0; } Check("dead end and back", s.Choosing); Keys(); yield return 16; continue; } yield return Tap(go ? Key.D : Key.A); continue; }
                bool has = s.NextLeak(out float ds, out float da); bool block = s.Blocked(out float bd); var l = new List<Key>();
                if (has && Mathf.Abs(ds) < 0.6f && Mathf.Abs(da) < 14f) { if (s.Press < 0.66f) l.Add(Key.E); if (s.Press > 0.6f && s.Sealed == pics) { Shot("r_leak" + pics); pics++; } }
                else if (block && !(has && Mathf.Abs(ds) < 0.6f)) l.Add(bd > 0 ? Key.A : Key.D); else if (has && Mathf.Abs(ds) < 0.6f) l.Add(da > 0 ? Key.D : Key.A); else { l.Add(has && ds < 0 ? Key.S : Key.W); if (has && Mathf.Abs(ds) < 5 && Mathf.Abs(da) > 14f) l.Add(da > 0 ? Key.D : Key.A); }
                Keys(l.ToArray()); if (s.Sealed != sealedAt) { sealedAt = s.Sealed; Log("sealed " + sealedAt + " frame " + n); Shot("r_sealed" + sealedAt); } if (Mathf.Abs(s.RobotS - lastS) > 0.5f) { lastS = s.RobotS; stuck = 0; } else if (++stuck > 900) { Check("robot stuck at " + s.RobotS + " ang " + s.RobotAngle + " leak " + ds + "/" + da + " block " + block + bd, false); break; } yield return 0;
            }
            Keys(); Time.captureFramerate = 20; Check("all leaks sealed " + s.Sealed + " part " + s.At + " frames " + n, s.Sealed == 5 && !s.RobotOn);
        }

        static IEnumerator YearsRun()
        {
            if (s.At < WaterStory.Part.Years) s.GetType().GetProperty("At").GetSetMethod(true).Invoke(s, new object[] { WaterStory.Part.Years }); if (!s.Active) { Tele(new Vector3(5.8f, 0.1f, -9.5f)); yield return 10; yield return Tap(Key.C); }
            int n = 0; while (s.At != WaterStory.Part.Home && n++ < 1200) { if (n % 150 == 60) Shot("y_" + n); yield return 0; } yield return 40; Shot("y_home"); Check("the years pass " + s.At, s.At == WaterStory.Part.Home); Tele(Stand("cook") + Vector3.up * 0.05f); yield return 12; Keys(Key.E); yield return 50; Shot("y_tap"); yield return 50; Keys(); yield return 10; Check("end card " + Panel, Panel == "End"); Shot("p_End"); yield return 25; yield return Tap(Key.E); yield return 5; Check("finished " + s.At, s.At == WaterStory.Part.Done && !s.Active && Panel == "None"); Tele(new Vector3(-6, 0.1f, -16f)); yield return 25; Shot("y_done");
        }

        /// <summary>In and out of the front door along both sides of the frame, every room, the floor map both ways, and X from inside.</summary>
        static IEnumerator DoorRun()
        {
            foreach (float x in new[] { 6.0f, 6.2f, 6.4f }) { Tele(new Vector3(x, 0.1f, -9f)); yield return 5; Check("wide outside r " + cc.radius, cc.radius > 0.3f); yield return Walk("in and out at " + x, new Vector3(x, 0, -5.9f), new Vector3(x, 0, -4.2f), new Vector3(x, 0, -5.05f), new Vector3(x, 0, -6.2f), new Vector3(x, 0, -9f)); }
            Tele(new Vector3(4.3f, 0.1f, -2.86f)); yield return 5; yield return Walk("bedroom and back", new Vector3(3.2f, 0, -2.86f), new Vector3(1.5f, 0, -2.9f), new Vector3(3.2f, 0, -2.86f), new Vector3(4.3f, 0, -2.86f), new Vector3(4.4f, 0, -3.9f), new Vector3(6.2f, 0, -4.3f), new Vector3(6.2f, 0, -9f));
            // the floor map: where the slim body can stand, and steps that work one way only
            int mask = ~(1 << cc.gameObject.layer), W = 76, D = 120, one = 0; string where = ""; Vector3 P(int i, int k) => WaterStory.O + new Vector3(-0.4f + i * 0.1f, 0, -7f + k * 0.1f); Vector3 a0 = Vector3.up * 0.55f, a1 = Vector3.up * 1.6f; var free = new bool[W, D]; for (int i = 0; i < W; i++) for (int k = 0; k < D; k++) free[i, k] = !Physics.CheckCapsule(P(i, k) + a0, P(i, k) + a1, 0.2f, mask, QueryTriggerInteraction.Ignore);
            bool Go(int i, int k, Vector3 d) => !Physics.CapsuleCast(P(i, k) + a0, P(i, k) + a1, 0.19f, d, 0.1f, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i + 1 < W; i++) for (int k = 0; k + 1 < D; k++) { if (!free[i, k]) continue; if (free[i + 1, k] && Go(i, k, Vector3.right) != Go(i + 1, k, Vector3.left)) { one++; where += " " + P(i, k); } if (free[i, k + 1] && Go(i, k, Vector3.forward) != Go(i, k + 1, Vector3.back)) { one++; where += " " + P(i, k); } }
            var seen = new bool[W, D]; var q = new Queue<Vector2Int>(); q.Enqueue(new Vector2Int(66, 3)); seen[66, 3] = true; while (q.Count > 0) { var c = q.Dequeue(); foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down }) { var e = c + d; if (e.x < 0 || e.y < 0 || e.x >= W || e.y >= D || seen[e.x, e.y] || !free[e.x, e.y] || !Go(c.x, c.y, new Vector3(d.x, 0, d.y))) continue; seen[e.x, e.y] = true; q.Enqueue(e); } }
            string map = ""; for (int k = D - 1; k >= 0; k--) { for (int i = 0; i < W; i++) map += seen[i, k] ? '.' : free[i, k] ? '-' : '#'; map += "\n"; } System.IO.File.WriteAllText(@"C:/Users/(msi)/AppData/Local/Temp/claude/s/659861706230/scratchpad/floor.txt", map); Check("no one-way walls: " + one + where, one == 0); yield return 3;
            foreach (var at in new[] { new Vector3(4.0f, 0.1f, -3.16f), new Vector3(1.5f, 0.1f, -2.9f), new Vector3(1.4f, 0.1f, 0.8f), new Vector3(5.75f, 0.1f, -2.25f) }) { Tele(at); yield return 15; Shot("d_in"); yield return 3; yield return Tap(Key.X); yield return 60; var p = cc.transform.position - WaterStory.O; Check("X from " + at + " puts the player at " + p.ToString("F1"), p.z < -7f && pc_.enabled && cc.enabled); }
        }
        static PlayerController pc_ => cc.GetComponent<PlayerController>();

        static void Water(string m, params object[] a) => typeof(WaterWork).GetMethod(m, F).Invoke(WaterWork.Instance, a);
        /// <summary>The house follows the water project stage by stage, up to the last scene.</summary>
        static IEnumerator LinkRun()
        {
            var w = WaterWork.Instance; Check("a finished project counts at once: built " + s.Built + " year " + s.ShownYear, s.Built == 12 && s.ShownYear > 2050f); Tele(new Vector3(5.8f, 0.1f, -19f)); yield return 25; Shot("l_done"); yield return 3;
            cc.enabled = false; cc.transform.position = new Vector3(238, 0.3f, 40f); cc.enabled = true; yield return 25; yield return Tap(Key.C); yield return 60; Check("project played again: built " + s.Built + " saved " + PlayerPrefs.GetInt(WaterStory.BuiltKey, -1), w.Active && s.Built == 0 && PlayerPrefs.GetInt(WaterStory.BuiltKey, -1) == 0 && s.News != ""); Shot("l_again"); yield return 3; yield return Tap(Key.X); yield return 10; Tele(new Vector3(5.8f, 0.1f, -19f)); yield return 25; Check("untouched project: house of 2026, year " + s.ShownYear, s.ShownYear < 2026.1f); Shot("l_0"); yield return 3;
            s.GetType().GetProperty("At").GetSetMethod(true).Invoke(s, new object[] { WaterStory.Part.Years }); yield return Tap(Key.C); yield return 12; Check("asks for the project first " + Panel, Panel == "Build"); Shot("l_build0"); yield return 14; yield return Tap(Key.E); yield return 5; Check("lets go of the player", !s.Active && Panel == "None"); Shot("l_go"); yield return 3;
            while (s.News != "") yield return null; for (int n = 1; n < 12; n++) { int i = WaterPlan.Steps.FindIndex(q => q.stage == n); float y = s.ShownYear; Water("SetStep", i); yield return 110; bool gift = System.Array.Exists(WaterStory.Gifts, g => g.stage == n); Check("stage " + n + " finished: year " + y.ToString("F1") + " to " + s.ShownYear.ToString("F1") + (gift ? " news" : ""), gift == s.ShownYear > y + 0.1f && gift == (s.News != "")); if (gift) { Shot("l_" + n); yield return 3; } yield return 60; }
            yield return Tap(Key.C); yield return 12; Shot("l_build11"); yield return 16; yield return Tap(Key.E); yield return 5; w.StartCoroutine((IEnumerator)typeof(WaterWork).GetMethod("Finish", F).Invoke(w, null)); yield return 90; yield return Tap(Key.E); yield return 40; yield return Tap(Key.E); yield return 30; Check("project finished, built " + s.Built, s.Built == 12 && !WaterWork.Showing); Shot("l_ready"); yield return 5;
            Tele(new Vector3(5.8f, 0.1f, -9.5f)); yield return 10; yield return Tap(Key.C); yield return 10; Check("then the result is shown", WaterStory.Busy);
        }

        static IEnumerator Others()
        {
            yield return 5; Log("water step " + PlayerPrefs.GetInt("amra.water.step", -1) + " site step " + PlayerPrefs.GetInt("amra.site.step", -1)); cc.enabled = false; cc.transform.position = new Vector3(238, 0.3f, 40f); cc.enabled = true; yield return 25; yield return Tap(Key.C); yield return 60; Check("water project starts, story stays quiet", WaterWork.Instance.Active && !s.Active); Shot("water"); yield return 5; yield return Tap(Key.X); yield return 20; Check("water project left", !WaterWork.Instance.Active); Log("water step " + PlayerPrefs.GetInt("amra.water.step", -1));
            yield return Start_(); if (Panel != "None") { yield return 20; yield return Tap(Key.E); } Check("story holds the C key", s.Active && !WaterWork.Instance.Active && !SiteWork.Instance.Active); yield return Tap(Key.X); yield return 5; Tele(new Vector3(-172, 0.5f, -113)); yield return 25; yield return Tap(Key.C); yield return 90; Check("building starts far away", SiteWork.Instance.Active && !s.Active); Log("site step " + PlayerPrefs.GetInt("amra.site.step", -1)); yield return Tap(Key.X); yield return 20;
        }
    }
}
