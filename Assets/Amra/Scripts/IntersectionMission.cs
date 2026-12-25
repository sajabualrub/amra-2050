using System;
using System.IO;
using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Mission: "Congested central intersection".
    /// The player inspects the site, observes the current signal plan in the traffic simulation,
    /// chooses an engineering fix, and compares waiting time before and after.
    /// Every result is appended to a CSV file (evidence for the education mode / impact study).
    /// </summary>
    public class IntersectionMission : MonoBehaviour
    {
        public TrafficSim sim;
        public float triggerRadius = 60f;
        public float duration = 600f;      // simulated seconds per test
        public int seed = 2050;            // same arrivals for every plan = fair comparison
        public Vector3 cameraOffset = new Vector3(-55f, 62f, -70f);
        public Vector3 parkingSpot = new Vector3(13.8f, 0.6f, -42.5f);

        public static bool Active { get; private set; }

        enum State { Idle, Briefing, Running, Choose, Results }

        struct Option
        {
            public SignalPlan plan;
            public string name, desc, note, nameAr, descAr, noteAr;
            public string Name => UI.T(nameAr, name);
            public string Desc => UI.T(descAr, desc);
            public string Note => UI.T(noteAr, note);
            public int costJod;
        }

        static readonly Option[] Options =
        {
            new Option
            {
                plan = SignalPlan.Webster, costJod = 2000,
                name = "Re-time the signals (Webster method)",
                desc = "Give each phase green time in proportion to its traffic, using the cycle length that minimises delay. Same 4 phases, no new hardware.",
                note = "A timing study is the cheapest fix. It works while demand stays close to the counts it was designed for.",
                nameAr = "إعادة توقيت الإشارات (طريقة وبستر)",
                descAr = "تُعطى كل مرحلة وقتاً أخضر يتناسب مع حجم حركتها، مع طول دورة يقلل التأخير إلى أدنى حد. المراحل الأربع نفسها دون أجهزة جديدة.",
                noteAr = "دراسة التوقيت هي الحل الأقل كلفة، وتنجح ما دامت الحركة قريبة من الأعداد التي صُممت عليها."
            },
            new Option
            {
                plan = SignalPlan.Adaptive, costJod = 85000,
                name = "Smart adaptive signals",
                desc = "Detectors on every approach, linked over the fibre network. Green is extended while cars keep arriving, and empty phases are skipped.",
                note = "Adaptive control reacts to real arrivals minute by minute. It costs the most, and needs sensors to be maintained.",
                nameAr = "إشارات ذكية متكيفة",
                descAr = "حساسات على كل مدخل متصلة بشبكة الألياف الضوئية. يمتد الأخضر ما دامت السيارات تصل، وتُتخطى المراحل الفارغة.",
                noteAr = "يستجيب التحكم المتكيف للحركة الفعلية دقيقة بدقيقة، لكنه الأعلى كلفة ويحتاج إلى صيانة الحساسات."
            },
            new Option
            {
                plan = SignalPlan.NoLeftTurns, costJod = 5000,
                name = "Ban left turns (2-phase signal)",
                desc = "Left-turners are sent around the block (about 90 s extra each). The left lane becomes a through lane and the signal needs only 2 phases.",
                note = "Through traffic gains capacity, but every rerouted driver pays the detour, and the nearby streets get extra traffic.",
                nameAr = "منع الانعطاف يساراً (إشارة بمرحلتين)",
                descAr = "تُحوّل السيارات المنعطفة يساراً حول المربع السكني (نحو 90 ثانية إضافية لكل سيارة)، ويصبح المسرب الأيسر مستقيماً وتكفي مرحلتان.",
                noteAr = "تزيد سعة الحركة المستقيمة، لكن كل سائق محوّل يدفع ثمن الالتفاف، وتزداد الحركة في الشوارع المجاورة."
            },
        };

        static readonly int[] SpeedSteps = { 4, 8, 16, 32 };

        State state;
        bool runningBaseline;
        int optionIndex = -1, speedIndex = 1;
        float accumulator;
        SimResults baseline, latest;
        string logPath, logStatus = "";

        Transform player;
        PlayerController pc;
        VehicleInteraction vi;
        ThirdPersonCamera tpc;
        EngineerMode eng;
        Camera cam;

        bool saved;

        void Awake()
        {
            cam = Camera.main;
            pc = FindFirstObjectByType<PlayerController>();
            vi = FindFirstObjectByType<VehicleInteraction>();
            tpc = FindFirstObjectByType<ThirdPersonCamera>();
            eng = FindFirstObjectByType<EngineerMode>();
            if (pc) player = pc.transform;
            logPath = Path.Combine(Application.persistentDataPath, "AMRA2050_mission_results.csv");
        }

        bool Near => player && sim && Vector3.Distance(player.position, sim.center) < triggerRadius;
        bool EngineerOn => eng && eng.Active;

        void Update()
        {
            switch (state)
            {
                case State.Idle:
                    if (!EngineerOn && !ConstructionSite.PanelOpen && !EraSwitch.Busy && Near && AmraInput.MissionPressed) StartMission();
                    break;
                case State.Running:
                    accumulator += Time.deltaTime * SpeedSteps[speedIndex];
                    int guard = 0;
                    while (accumulator >= 0.1f && sim.SimTime < duration && guard++ < 2000)
                    {
                        sim.Step(0.1f);
                        accumulator -= 0.1f;
                    }
                    sim.UpdateVisuals();
                    if (sim.SimTime >= duration) FinishRun();
                    break;
            }
        }

        // ---------------------------------------------------------------- flow

        public void StartMission()
        {
            Active = true;
            state = State.Briefing;
            if (vi && vi.InVehicle) vi.SendMessage("Exit", SendMessageOptions.DontRequireReceiver);
            if (vi) vi.enabled = false;
            if (pc) pc.enabled = false;
            if (tpc) tpc.enabled = false;
            ClearCorridor();
            sim.idleCycle = false;

            Vector3 eye = sim.center + cameraOffset;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(sim.center - eye));
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Move parked player cars out of the simulated lanes.</summary>
        void ClearCorridor()
        {
            foreach (var car in FindObjectsByType<ArcadeCar>(FindObjectsSortMode.None))
            {
                Vector3 p = car.transform.position - sim.center;
                bool inCorridor = (Mathf.Abs(p.x) < 12f && Mathf.Abs(p.z) < 110f) || (Mathf.Abs(p.z) < 12f && Mathf.Abs(p.x) < 110f);
                if (!inCorridor) continue;
                var rb = car.GetComponent<Rigidbody>();
                car.transform.SetPositionAndRotation(parkingSpot, Quaternion.identity);
                if (rb) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            }
        }

        /// <summary>Public so tests and the education mode can drive the mission.</summary>
        public void RunPlan(SignalPlan plan, bool isBaseline)
        {
            if (!isBaseline)
                for (int i = 0; i < Options.Length; i++)
                    if (Options[i].plan == plan) optionIndex = i;
            runningBaseline = isBaseline;
            accumulator = 0f;
            sim.Begin(plan, seed);
            state = State.Running;
        }

        public void FastForward()
        {
            while (sim.SimTime < duration) sim.Step(0.1f);
            sim.UpdateVisuals();
            FinishRun();
        }

        void FinishRun()
        {
            sim.Halt();
            latest = sim.GetResults();
            if (runningBaseline)
            {
                baseline = latest;
                state = State.Choose;
            }
            else
            {
                state = State.Results;
                Log();
            }
        }

        public void EndMission()
        {
            sim.StopAndClear();
            sim.idleCycle = true;
            state = State.Idle;
            Active = false;
            optionIndex = -1;
            if (vi) vi.enabled = true;
            if (pc) pc.enabled = true;
            if (tpc) tpc.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Log()
        {
            try
            {
                bool header = !File.Exists(logPath);
                using (var w = new StreamWriter(logPath, true))
                {
                    if (header)
                        w.WriteLine("timestamp,mission,solution,cost_jod,baseline_delay_s,baseline_los,new_delay_s,new_los,improvement_pct,baseline_max_queue,new_max_queue,baseline_throughput_vph,new_throughput_vph,baseline_idle_co2_kgph,new_idle_co2_kgph,sim_seconds,seed");
                    var o = Options[optionIndex];
                    float imp = baseline.avgDelay > 0f ? (baseline.avgDelay - latest.avgDelay) / baseline.avgDelay * 100f : 0f;
                    w.WriteLine(string.Join(",",
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "central_intersection", o.plan, o.costJod,
                        baseline.avgDelay.ToString("0.0"), baseline.los, latest.avgDelay.ToString("0.0"), latest.los, imp.ToString("0.0"),
                        baseline.maxQueue, latest.maxQueue, baseline.throughputPerHour.ToString("0"), latest.throughputPerHour.ToString("0"),
                        baseline.idleCo2KgPerHour.ToString("0.0"), latest.idleCo2KgPerHour.ToString("0.0"), duration.ToString("0"), seed));
                }
                saved = true; logStatus = "";
            }
            catch (Exception e)
            {
                saved = false; logStatus = e.Message;
            }
        }

        // ---------------------------------------------------------------- UI

        Rect box; float cy, k = 1f; bool paint;
        float CW => box.width - 60f;

        void Put(string t, float size, Color c, bool bold = false, float gap = 4f)
        {
            cy += (paint ? UI.Text(UI.From(box, 30f, cy, CW, 0f), t, size * k, c, bold) : UI.Height(t, CW, size * k, bold)) + gap * k;
        }

        /// <summary>Centred panel as tall as its content; the text shrinks if the screen is too small.</summary>
        void Window(float width, float footer, Action content)
        {
            width = Mathf.Min(width, AmraHUD.VW - 30f);
            for (k = 1f; ; k -= 0.05f)
            {
                paint = false; box = new Rect((AmraHUD.VW - width) / 2f, 0f, width, 0f); cy = 0f;
                content();
                if (cy + footer + 36f <= AmraHUD.VH - 24f || k < 0.6f) break;
            }
            float h = cy + footer + 36f;
            box = new Rect(box.x, (AmraHUD.VH - h) / 2f, width, h);
            UI.Panel(box);
            paint = true; cy = box.y + 18f;
            content();
        }

        static string Sec(float v, string f = "0.0") => v.ToString(f) + UI.T(" ث", " s");
        static string PlanPhase(string n)
        {
            if (!UI.Arabic) return n;
            return n.Replace("E-W", "شرق - غرب").Replace("N-S", "شمال - جنوب").Replace(" through", "، مستقيم").Replace(" left", "، انعطاف يسار")
                    .Replace(" - green", ": أخضر").Replace(" - amber", ": أصفر").Replace(" - all red", ": أحمر للجميع");
        }

        void OnGUI()
        {
            if (state == State.Idle && AmraHUD.CreditsOpen) return;
            var baseM = GUI.matrix;
            AmraHUD.BeginScaledGUI();
            switch (state)
            {
                case State.Idle:
                    if (Near && !(SiteWork.Instance && SiteWork.Instance.Active) && !EngineerOn && !ConstructionSite.PanelOpen && !EraSwitch.Busy)
                        UI.Prompt("M", UI.T("مهمة: حل ازدحام التقاطع المركزي", "Mission: fix the congested central intersection"));
                    break;
                case State.Briefing: DrawBriefing(); break;
                case State.Running: DrawRunning(); break;
                case State.Choose: DrawChoose(); break;
                case State.Results: DrawResults(); break;
            }
            GUI.matrix = baseM;
        }

        void DrawBriefing()
        {
            Window(820f, 66f, () =>
            {
                Put(UI.T("المهمة: ازدحام التقاطع المركزي", "Mission: congested central intersection"), 28f, UI.Gold, true, 6f);
                Put(UI.T("ذروة الصباح في وسط عمرة. تصطف سيارات الموظفين المتجهين إلى المركز الحكومي على الجادة المركزية (شرق - غرب). مهندس المدينة يطلب منك:",
                         "Morning peak in Downtown Amra. Commuters heading to the Government Center are queuing on Central Boulevard (East-West). The city engineer asks you to:"), 18f, UI.Body, false, 6f);
                Put(UI.T("1. مراقبة خطة الإشارات الحالية.\n2. اختيار حل هندسي.\n3. مقارنة وقت الانتظار قبل الحل وبعده.",
                         "1. Observe the current signal plan.\n2. Choose an engineering fix.\n3. Compare waiting time before and after."), 18f, UI.White, true, 10f);
                Put(UI.T("أعداد السيارات (سيارة في الساعة لكل مدخل)", "Traffic counts (vehicles per hour, per approach)"), 19f, UI.Gold, true, 2f);
                Put(UI.T("شرق - غرب: " + sim.ewThrough + " مستقيم، " + sim.ewLeft + " يسار\nشمال - جنوب: " + sim.nsThrough + " مستقيم، " + sim.nsLeft + " يسار",
                         "East-West: " + sim.ewThrough + " through, " + sim.ewLeft + " left\nNorth-South: " + sim.nsThrough + " through, " + sim.nsLeft + " left"), 18f, UI.Body, false, 4f);
                Put(UI.T("الخطة الحالية: 4 مراحل مع انعطاف يسار محمي، " + sim.fixedGreen + " ثانية خضراء لكل مرحلة (طول الدورة " + sim.Cycle.ToString("0") + " ثانية).",
                         "Current plan: 4 phases with protected left turns, " + sim.fixedGreen + " s green each (" + sim.Cycle.ToString("0") + " s cycle)."), 18f, UI.Body, false, 10f);
                Put(UI.T("النموذج: محاكاة تتبع المركبات (نموذج السائق الذكي)، " + (duration / 60f).ToString("0") + " دقائق محاكاة لكل اختبار. تستخدم كل الاختبارات وصول السيارات نفسه لتكون المقارنة عادلة. المشاة والانعطاف يميناً غير ممثلين في هذه النسخة.",
                         "Model: Intelligent Driver Model car-following, " + (duration / 60f).ToString("0") + " simulated minutes per test. Every test uses the same random arrivals, so the comparison is fair. Pedestrians and right turns are not modelled in this version."), 15f, UI.Dim, false, 0f);
            });
            float y = box.yMax - 64f;
            if (UI.Button(UI.From(box, 30f, y, CW - 170f, 46f), UI.T("ابدأ مراقبة الحركة", "Observe current traffic"), 19f, true)) RunPlan(SignalPlan.FixedEqual, true);
            else if (UI.Button(UI.From(box, 30f + CW - 160f, y, 160f, 46f), UI.T("إلغاء", "Cancel"))) EndMission();
        }

        void DrawRunning()
        {
            var live = sim.GetResults();
            int t = Mathf.FloorToInt(sim.SimTime);
            const float w = 480f;
            box = new Rect(UI.Arabic ? AmraHUD.VW - w - 16f : 16f, 16f, w, 334f);
            UI.Panel(box);
            paint = true; k = 1f; cy = box.y + 14f;
            Put(runningBaseline ? UI.T("مراقبة الخطة الحالية", "Observing the current plan") : UI.T("اختبار: ", "Testing: ") + Options[optionIndex].Name, 20f, UI.Gold, true, 6f);
            Stat(UI.T("زمن المحاكاة", "Simulated time"), (t / 60).ToString("00") + ":" + (t % 60).ToString("00") + " / " + (duration / 60f).ToString("00") + ":00", UI.White);
            Stat(UI.T("الإشارة", "Signal"), PlanPhase(sim.PhaseName), UI.White);
            Stat(UI.T("السيارات في المنطقة", "Vehicles in the area"), sim.InNetwork.ToString(), UI.White);
            Stat(UI.T("متوسط التأخير", "Average delay"), Sec(live.avgDelay), UI.White);
            Stat(UI.T("مستوى الخدمة", "Level of Service"), live.los, LosColor(live.los));
            Stat(UI.T("أطول طابور", "Longest queue"), live.maxQueue + UI.T(" سيارة", " vehicles"), UI.White);
            UI.Fill(UI.From(box, 30f, cy + 2f, CW, 6f), new Color(1f, 1f, 1f, 0.15f));
            UI.Fill(UI.From(box, 30f, cy + 2f, CW * Mathf.Clamp01(sim.SimTime / duration), 6f), UI.Good);
            float y = box.yMax - 56f, bw = (CW - 10f) / 2f;
            if (UI.Button(UI.From(box, 30f, y, bw, 42f), UI.T("السرعة: ×", "Speed: ×") + SpeedSteps[speedIndex], 17f)) speedIndex = (speedIndex + 1) % SpeedSteps.Length;
            if (UI.Button(UI.From(box, 40f + bw, y, bw, 42f), UI.T("انتقل إلى النتائج", "Skip to results"), 17f, true)) FastForward();
        }

        void Stat(string name, string value, Color c)
        {
            UI.Text(UI.From(box, 30f, cy, CW, 30f), name, 17f, UI.Body, false, UI.A.Start, true);
            UI.Text(UI.From(box, 30f, cy, CW, 30f), value, 18f, c, true, UI.A.End, true);
            cy += 32f;
        }

        static Color LosColor(string los) => los == "A" || los == "B" || los == "C" ? UI.Good : los == "D" ? UI.Gold : UI.Bad;

        void DrawChoose()
        {
            const float optH = 104f;
            Window(900f, 3 * (optH + 8f) + 62f, () =>
            {
                Put(UI.T("الوضع الحالي", "Current situation"), 26f, UI.Gold, true, 4f);
                Put(UI.T("متوسط التأخير " + Sec(baseline.avgDelay) + "، مستوى الخدمة " + baseline.los + " (شرق - غرب " + Sec(baseline.avgDelayEW, "0") + "، شمال - جنوب " + Sec(baseline.avgDelayNS, "0") + ")",
                         "Average delay " + Sec(baseline.avgDelay) + ", Level of Service " + baseline.los + " (E-W " + Sec(baseline.avgDelayEW, "0") + ", N-S " + Sec(baseline.avgDelayNS, "0") + ")"), 19f, UI.White, true, 2f);
                Put(UI.T("أطول طابور " + baseline.maxQueue + " سيارة (نحو " + (baseline.maxQueue * 7) + " م)، السعة المنجزة " + baseline.throughputPerHour.ToString("0") + " سيارة/ساعة، انبعاثات الوقوف " + baseline.idleCo2KgPerHour.ToString("0.0") + " كغم CO2 في الساعة",
                         "Longest queue " + baseline.maxQueue + " vehicles (about " + (baseline.maxQueue * 7) + " m), throughput " + baseline.throughputPerHour.ToString("0") + " veh/h, idling CO2 " + baseline.idleCo2KgPerHour.ToString("0.0") + " kg/h"), 17f, UI.Body, false, 2f);
                Put(UI.T("مستوى الخدمة: من A (حركة حرة، أقل من 10 ث) إلى F (انهيار، أكثر من 80 ث)، حسب دليل سعة الطرق HCM للتقاطعات ذات الإشارات.",
                         "Level of Service: A = free flow (< 10 s) to F = failure (> 80 s), Highway Capacity Manual scale for signalised intersections."), 15f, UI.Dim, false, 8f);
                Put(UI.T("اختر الحل الهندسي الذي تريد اختباره", "Choose an engineering solution to test"), 20f, UI.Gold, true, 0f);
            });
            float y = cy + 6f;
            int pick = -1;
            for (int i = 0; i < Options.Length; i++, y += optH + 8f)
            {
                var o = Options[i];
                var r = UI.From(box, 30f, y, CW, optH);
                bool over = r.Contains(Event.current.mousePosition);
                UI.Fill(r, new Color(1f, 1f, 1f, over ? 0.22f : 0.1f));
                UI.Fill(new Rect(UI.Arabic ? r.xMax - 4f : r.x, r.y, 4f, r.height), over ? UI.Gold : new Color(1f, 1f, 1f, 0.35f));
                UI.Text(UI.From(r, 18f, y + 6f, r.width - 240f, 30f), o.Name, 20f, UI.White, true);
                UI.Text(UI.From(r, 18f, y + 6f, r.width - 34f, 30f), UI.T("نحو " + o.costJod.ToString("N0") + " دينار", "about " + o.costJod.ToString("N0") + " JOD"), 18f, UI.Gold, true, UI.A.End);
                UI.Text(UI.From(r, 18f, y + 40f, r.width - 36f, 60f), o.Desc, 16f, UI.Body);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) pick = i;
            }
            float by = box.yMax - 58f;
            UI.Text(UI.From(box, 30f, by, CW - 190f, 42f), UI.T("الكلف تقديرات تعليمية تقريبية وليست عروض أسعار.", "Costs are rough teaching estimates, not quotations."), 15f, UI.Dim, false, UI.A.Start, true);
            bool exit = UI.Button(UI.From(box, 30f + CW - 180f, by, 180f, 42f), UI.T("الخروج من المهمة", "Exit mission"), 17f);
            if (pick >= 0) { optionIndex = pick; RunPlan(Options[pick].plan, false); }
            else if (exit) EndMission();
        }

        // ---- results table

        void Row(string name, string before, string after, string change, Color changeCol, bool head = false)
        {
            float size = 18f * k, h = UI.LineH(size) + 3f;
            if (paint)
            {
                Color c = head ? UI.Gold : UI.White;
                if (!head) UI.Fill(UI.From(box, 30f, cy + h - 1.5f, CW, 1f), new Color(1f, 1f, 1f, 0.1f));
                float a = CW * 0.43f, b = CW * 0.19f;
                UI.Text(UI.From(box, 30f, cy, a, h), name, size, head ? UI.Gold : UI.Body, head);
                UI.Text(UI.From(box, 30f + a, cy, b, h), before, size, c, true);
                UI.Text(UI.From(box, 30f + a + b, cy, b, h), after, size, c, true);
                UI.Text(UI.From(box, 30f + a + 2f * b, cy, b, h), change, size, head ? UI.Gold : changeCol, true);
            }
            cy += h;
        }

        void Row(string name, float before, float after, string f, string unit, bool lowerIsBetter)
        {
            string ch = "-"; Color col = UI.Dim;
            if (before > 0.001f)
            {
                float p = (after - before) / before * 100f;
                ch = (p > 0 ? "+" : "") + p.ToString("0") + "%";
                if (Mathf.Abs(p) >= 1f) col = (lowerIsBetter ? p < 0 : p > 0) ? UI.Good : UI.Bad;
            }
            Row(name, before.ToString(f) + unit, after.ToString(f) + unit, ch, col);
        }

        void DrawResults()
        {
            var o = Options[optionIndex];
            float imp = baseline.avgDelay > 0f ? (baseline.avgDelay - latest.avgDelay) / baseline.avgDelay : 0f;
            string verdict = imp >= 0.5f ? UI.T("ممتاز: انخفض وقت الانتظار إلى أقل من النصف.", "Excellent: waiting time cut by more than half.")
                : imp >= 0.2f ? UI.T("جيد: تحسن واضح.", "Good: a clear improvement.")
                : imp > 0.02f ? UI.T("تحسن بسيط: هل يستحق الكلفة؟", "Small improvement: is it worth the cost?")
                : UI.T("لا تحسن: فكّر لماذا لم ينجح هذا الحل.", "No improvement: think about why this did not help.");
            string s = UI.T(" ث", " s");
            Window(860f, 66f, () =>
            {
                Put(UI.T("النتائج: ", "Results: ") + o.Name, 26f, UI.Gold, true, 6f);
                Row("", UI.T("قبل", "Before"), UI.T("بعد", "After"), UI.T("التغيّر", "Change"), UI.Gold, true);
                Row(UI.T("متوسط التأخير لكل سيارة", "Average delay per vehicle"), baseline.avgDelay, latest.avgDelay, "0.0", s, true);
                Row(UI.T("مستوى الخدمة", "Level of Service"), baseline.los, latest.los, "", UI.Dim);
                Row(UI.T("التأخير، شرق - غرب", "Delay, East-West"), baseline.avgDelayEW, latest.avgDelayEW, "0.0", s, true);
                Row(UI.T("التأخير، شمال - جنوب", "Delay, North-South"), baseline.avgDelayNS, latest.avgDelayNS, "0.0", s, true);
                Row(UI.T("أطول طابور (سيارة)", "Longest queue (vehicles)"), baseline.maxQueue, latest.maxQueue, "0", "", true);
                Row(UI.T("السيارات العابرة في الساعة", "Throughput (veh/h)"), baseline.throughputPerHour, latest.throughputPerHour, "0", "", false);
                Row(UI.T("انبعاثات الوقوف (كغم CO2/ساعة)", "Idling CO2 (kg/h)"), baseline.idleCo2KgPerHour, latest.idleCo2KgPerHour, "0.0", "", true);
                Row(UI.T("متوسط طول الدورة", "Average cycle length"), Sec(baseline.avgCycle, "0"), Sec(latest.avgCycle, "0"), "", UI.Dim);
                Row(UI.T("الكلفة التقديرية", "Cost (estimate)"), "-", o.costJod.ToString("N0") + UI.T(" دينار", " JOD"), "", UI.Dim);
                cy += 10f * k;
                Put(verdict, 21f, imp >= 0.2f ? UI.Good : imp > 0.02f ? UI.Gold : UI.Bad, true, 2f);
                Put(UI.T("ملاحظة هندسية: ", "Engineering note: ") + o.Note, 17f, UI.Body, false, 4f);
                if (o.plan == SignalPlan.NoLeftTurns)
                    Put(UI.T("يشمل التأخير أعلاه " + sim.detourPenalty.ToString("0") + " ثانية التفاف لكل سيارة حُوّلت عن اليسار. الحركة الإضافية في الشوارع المجاورة غير محسوبة.",
                             "The delay above includes the " + sim.detourPenalty.ToString("0") + " s detour for every rerouted left-turner. Extra traffic on the neighbouring streets is not modelled."), 15f, UI.Dim, false, 4f);
                Put(saved ? UI.T("حُفظت النتيجة في الملف " + Path.GetFileName(logPath), "Result saved to " + Path.GetFileName(logPath)) : UI.T("تعذر حفظ النتيجة: ", "Could not save the result: ") + logStatus, 14f, UI.Dim, false, 0f);
            });
            float y = box.yMax - 62f;
            if (UI.Button(UI.From(box, 30f, y, CW - 220f, 46f), UI.T("جرّب حلاً آخر", "Try another solution"), 19f, true)) state = State.Choose;
            else if (UI.Button(UI.From(box, 30f + CW - 210f, y, 210f, 46f), UI.T("إنهاء المهمة", "Finish mission"))) EndMission();
        }
    }
}
