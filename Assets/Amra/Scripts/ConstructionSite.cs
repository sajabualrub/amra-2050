using UnityEngine;

namespace Amra
{
    /// <summary>
    /// A real building site that moves through its construction phases.
    /// Each phase is a complete prebuilt state (built by BuildingKit.BuildSite); the parts of the building
    /// itself belong to SitePieces and come in step by step (SitePlan).
    /// Near the site the player presses B to open the site panel: an orbit camera, the phase timeline and the engineering numbers.
    /// </summary>
    public class ConstructionSite : MonoBehaviour
    {
        [System.Serializable]
        public class Phase
        {
            public string name, period, summary, checks;
            public GameObject root;
            public int days, workers, progressPct;
            public float concreteM3, steelT, excavationM3;
            public long costJod;
        }

        public Phase[] phases;
        public GameObject[] siteOnly;          // fence, cabins, crane, gate: gone once the building is handed over
        public Transform craneTop, craneTrolley, craneHook, craneCable;
        public Vector3 center = new Vector3(58.5f, 0f, -64.5f);
        public float triggerRadius = 75f;
        public string projectName = "Residential Block C - 8 storeys, 14,600 m2";
        [Range(0, 4)] public int phase;

        public static bool PanelOpen { get; private set; }
        public static ConstructionSite Instance { get; private set; }
        public int Phase_ => phase;
        public SitePieces pieces; public GameObject[] craneLoads;      // rebar, panels, concrete bucket, block pallet

        /// <summary>The step that a phase of the panel shows, and how far it is.</summary>
        static readonly string[] ShowKey = { "r.blind", "r.pour", "F6.deck", "st.b" }; static readonly float[] ShowQ = { 0f, 0.5f, 0.75f, 0.42f };
        public static int StepOf(int phase) => phase >= ShowKey.Length ? SitePlan.Count : SitePlan.Index(ShowKey[phase]);
        static float StepF(int phase) => StepOf(phase) + (phase < ShowQ.Length ? ShowQ[phase] : 0f);
        float playFrom, playTo, playT = -1f;

        PlayerController pc; VehicleInteraction vi; ThirdPersonCamera tpc; EngineerMode eng; Camera cam;
        Transform player;
        float orbit, camDist = 105f;

        void Awake()
        {
            Instance = this;
            pc = FindFirstObjectByType<PlayerController>();
            vi = FindFirstObjectByType<VehicleInteraction>();
            tpc = FindFirstObjectByType<ThirdPersonCamera>();
            eng = FindFirstObjectByType<EngineerMode>();
            cam = Camera.main;
            if (pc) player = pc.transform;
            SetPhase(phase, false);
        }

        /// <summary>Show one phase. animate: run quickly through the steps that lead to it.</summary>
        public void SetPhase(int p, bool animate)
        {
            if (phases == null || phases.Length == 0) return;
            phase = Mathf.Clamp(p, 0, phases.Length - 1);
            for (int i = 0; i < phases.Length; i++) if (phases[i].root) phases[i].root.SetActive(i == phase);
            bool done = phase == phases.Length - 1;
            if (siteOnly != null) foreach (var g in siteOnly) if (g) g.SetActive(!done);

            playT = -1f; if (!pieces) return; pieces.Refresh();
            if (animate && Application.isPlaying && phase > 0) { playFrom = StepF(phase - 1); playTo = StepF(phase); playT = 0f; } else Show(StepF(phase));
        }

        void Show(float f) { int s = Mathf.FloorToInt(f); pieces.Apply(s, f - s, null); }

        bool Near => player && (new Vector3(player.position.x - center.x, 0, player.position.z - center.z)).magnitude < triggerRadius;
        bool Driving => vi && vi.InVehicle;

        void Update()
        {
            AnimateCrane();
            AnimateSteps();
            if (!Application.isPlaying) return;
            if (!PanelOpen)
            {
                if (Near && !Driving && !IntersectionMission.Active && !(eng && eng.Active) && !EraSwitch.Busy && AmraInput.SitePressed) Open();
                return;
            }
            if (AmraInput.SitePressed || AmraInput.EscapePressed) { Close(); return; }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                bool right = kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame, left = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
                if (UI.Arabic ? left : right) Next();      // forward follows the reading direction
                if (UI.Arabic ? right : left) Prev();
            }
            camDist = Mathf.Clamp(camDist - AmraInput.Zoom * 0.05f, 55f, 160f);
            orbit += Time.unscaledDeltaTime * 4f;
            float a = orbit * Mathf.Deg2Rad;
            Vector3 eye = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * camDist + Vector3.up * (camDist * 0.42f);
            Vector3 look = center + Vector3.up * (phase >= 2 ? 12f : 2f);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(cam.transform.position, eye, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime)),
                Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(look - eye), 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime)));
        }

        public void Next() { if (phase < phases.Length - 1) SetPhase(phase + 1, true); }
        public void Prev() { if (phase > 0) SetPhase(phase - 1, false); }

        void AnimateSteps()
        {
            if (playT < 0f || !pieces) return; playT += Time.unscaledDeltaTime / 4.5f; Show(Mathf.Lerp(playFrom, playTo, Mathf.Clamp01(playT))); if (playT >= 1f) playT = -1f;
        }

        float craneT = 0.4f; Vector3 drop;
        void AnimateCrane()
        {
            if (!craneTop || !craneTop.gameObject.activeInHierarchy) return;
            // working cycle: hook on in the yard, up, slew over the building, down at the work, let go, back
            var w = SiteWork.Instance; bool live = w && w.Working; craneT = Mathf.Repeat(craneT + (Application.isPlaying ? Time.deltaTime * (live ? SiteWork.Rate : 0.35f) : 0f) / 30f, 1f);
            Vector3 foot = craneTop.position, yard = new Vector3(90f, 1.5f, -96f); if (craneT < 0.3f || drop == Vector3.zero) drop = live ? w.CraneDrop : new Vector3(72f, 30f, -62f);
            float S(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((craneT - a) / (b - a))); float over = S(0.25f, 0.46f) * (1f - S(0.78f, 0.98f)), high = Mathf.Max(drop.y + 7f, 18f), y = Mathf.Lerp(yard.y, high, S(0.1f, 0.26f)); y = Mathf.Lerp(y, drop.y, S(0.46f, 0.6f)); y = Mathf.Lerp(y, high, S(0.68f, 0.8f)); y = Mathf.Lerp(y, yard.y, S(0.93f, 1f));
            float ang(Vector3 p) => Mathf.Atan2(p.x - foot.x, p.z - foot.z) * Mathf.Rad2Deg; float reach(Vector3 p) => Mathf.Clamp(new Vector2(p.x - foot.x, p.z - foot.z).magnitude, 6f, 66f);
            craneTop.localRotation = Quaternion.Euler(0f, Mathf.LerpAngle(ang(yard), ang(drop), over), 0f); if (craneTrolley) craneTrolley.localPosition = new Vector3(0f, 1.1f, Mathf.Lerp(reach(yard), reach(drop), over)); if (craneHook) craneHook.localPosition = new Vector3(0f, y + 3.6f - foot.y - 1.1f, 0f);
            int L = live ? w.Now.load : 0; bool carry = craneT > 0.07f && craneT < 0.64f; if (craneLoads != null) for (int i = 0; i < craneLoads.Length; i++) if (craneLoads[i]) { bool on = carry && i == L; if (craneLoads[i].activeSelf != on) craneLoads[i].SetActive(on); }
            if (craneHook && craneCable) craneCable.localScale = new Vector3(1f, Mathf.Max(0.1f, -craneHook.localPosition.y - 0.75f), 1f);
        }

        void Open()
        {
            PanelOpen = true;
            if (pc) pc.enabled = false;
            if (vi) vi.enabled = false;
            if (tpc) tpc.enabled = false;
            orbit = Mathf.Atan2(cam.transform.position.z - center.z, cam.transform.position.x - center.x) * Mathf.Rad2Deg;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        void Close()
        {
            PanelOpen = false;
            if (pc) pc.enabled = true;
            if (vi) vi.enabled = true;
            if (tpc) tpc.enabled = true;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }

        // ------------------------------------------------------------------ UI

        // Arabic text of the five phases: name, period, summary, checks (numbers come from the phase data)
        static readonly string[,] Ar =
        {
            { "المساحة والحفر", "كانون الثاني - آذار 2026",
              "يحدد المسّاحون محاور المبنى انطلاقاً من نقاط الضبط في المدينة، ويثبتون ألواح المناسيب عند كل زاوية. ثم تحفر الحفارات حفرة بعمق 3 أمتار وبميول جانبية 1:1 حتى طبقة التأسيس المتماسكة، وتنقل القلابات الناتج إلى موقع التجميع.",
              "تقرير التربة: قدرة تحمل لا تقل عن 250 كيلوباسكال عند منسوب التأسيس، مؤكدة بفحص الصفيحة.\nلا مياه جوفية في الحفرة، والميول الجانبية مستقرة.\nتدقيق التوقيع المساحي مرتين بجهاز المحطة الشاملة (سماحية 10 ملم)." },
            { "أساس الحصيرة", "نيسان - حزيران 2026",
              "حصيرة من الخرسانة المسلحة بسماكة 1.2 م توزع وزن المبنى كله على كامل مساحته. تُربط شبكتا حديد على كراسٍ وتُفحصان، ثم تُضخ خرسانة C40 في صبات كبيرة متواصلة. وتبقى أشاير الحديد بارزة بانتظار الأعمدة.",
              "غطاء الخرسانة فوق الحديد: 75 ملم.\nالصب صيفاً: حرارة الخرسانة أقل من 32 مئوية (ماء مبرّد وصب ليلي)، ومعالجة بالماء 7 أيام.\nمكعبات الفحص بعد 7 و28 يوماً يجب أن تبلغ 40 ميغاباسكال." },
            { "الهيكل الإنشائي", "تموز 2026 - كانون الثاني 2027",
              "ترتفع الأعمدة ونواتا المصاعد والأدراج والبلاطات المسطحة بمعدل طابق كل عشرة أيام تقريباً. ترفع الرافعة البرجية الحديد والقوالب، وتسند الدعامات كل بلاطة جديدة حتى تكتسب مقاومتها، وتحمي الحواجز العمال عند الحواف.",
              "تبقى الدعامات 14 يوماً على الأقل تحت كل بلاطة.\nانحراف الأعمدة عن الشاقول لا يتجاوز 1/500 من ارتفاعها.\nالأحمال التصميمية حسب كود البناء الأردني، ومنها أحمال الزلازل." },
            { "الغلاف والخدمات", "شباط - أيلول 2027",
              "اكتمل الهيكل. تغلق جدران الطوب كل طابق، ويُثبّت الحجر الجيري المحلي بمرابط من الفولاذ المقاوم للصدأ من الأسفل إلى الأعلى، وتُمدد أعمال المياه والكهرباء والتكييف طابقاً بعد طابق. وتحمي السقالات والشبك العمال والمارة.",
              "عزل الجدران حسب كود الأبنية الموفرة للطاقة الأردني.\nفحوص شد لمرابط الحجر.\nفحوص منع تسرب المياه للنوافذ والسطح." },
            { "التسليم", "تشرين الأول - تشرين الثاني 2027",
              "تُجرى الفحوص النهائية، ويُنظف الموقع ويُشجّر، وتنتقل أول العائلات إلى بيوتها. تخفض السخانات الشمسية على السطح فاتورة الطاقة، وتفتح المحلات أبوابها على شارع مظلل.",
              "موافقة الدفاع المدني على أنظمة الحريق.\nتشغيل المصاعد والمضخات والأنظمة الكهربائية وفحصها.\nتسليم مخططات التنفيذ النهائية إلى البلدية." },
        };

        string Loc(int p, int field)
        {
            var P = phases[p];
            if (UI.Arabic && p < Ar.GetLength(0)) return Ar[p, field];
            return field == 0 ? P.name : field == 1 ? P.period : field == 2 ? P.summary : P.checks;
        }

        string ProjectTitle
        {
            get
            {
                if (!UI.Arabic) return projectName;
                var m = System.Text.RegularExpressions.Regex.Match(projectName, @"([\d,]+) m2");
                return "المجمع السكني C من 8 طوابق" + (m.Success ? "، " + m.Groups[1].Value + " م²" : "") + "، 72 شقة ومحلات تجارية";
            }
        }

        static string Qty(float v, string unit) => v > 0 ? v.ToString("#,0") + " " + unit : "-";

        /// <summary>Lays the panel out at text scale k; returns the bottom of the content. Drawn only when paint is true.</summary>
        float Content(Rect p, float k, bool paint)
        {
            var P = phases[phase];
            float cw = p.width - 56f, y = p.y + 20f;
            float Put(string t, float size, Color c, bool bold, float gap)
            {
                float h = paint ? UI.Text(UI.From(p, 28f, y, cw, 0f), t, size * k, c, bold) : UI.Height(t, cw, size * k, bold);
                y += h + gap * k; return h;
            }
            Put(UI.T("عمرة 2050 - موقع البناء", "AMRA 2050 - CONSTRUCTION SITE"), 17f, UI.Gold, true, 0f);
            Put(ProjectTitle, 15f, UI.Dim, false, 8f);
            Put(UI.T("المرحلة ", "Phase ") + (phase + 1) + UI.T(" من ", " of ") + phases.Length + ": " + Loc(phase, 0), 28f, UI.White, true, 0f);
            Put(Loc(phase, 1), 16f, UI.Body, false, 0f);
            Put(UI.T("المدة: " + P.days + " يوماً، في الموقع " + P.workers + " عاملاً", P.days + " days, " + P.workers + " workers on site"), 16f, UI.Body, false, 10f);

            // timeline, runs in the reading direction
            float seg = cw / phases.Length;
            if (paint)
                for (int i = 0; i < phases.Length; i++)
                {
                    var c = i < phase ? new Color(1f, 0.72f, 0.12f, 0.75f) : i == phase ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 1f, 1f, 0.18f);
                    UI.Fill(UI.From(p, 28f + i * seg + 2f, y, seg - 4f, 8f), c);
                    UI.Text(UI.From(p, 28f + i * seg + 2f, y + 12f, seg - 4f, 0f), Loc(i, 0), 13f * k, i == phase ? UI.White : UI.Dim, i == phase, UI.A.Center);
                }
            float lab = 0f; for (int i = 0; i < phases.Length; i++) lab = Mathf.Max(lab, UI.Height(Loc(i, 0), seg - 4f, 13f * k, true));
            y += 12f + lab + 10f * k;

            Put(Loc(phase, 2), 17f, UI.Body, false, 10f);
            Put(UI.T("ما يتحقق منه المهندس", "What the engineer checks"), 18f, UI.Gold, true, 0f);
            foreach (var line in Loc(phase, 3).Split('\n'))
            {
                float h = UI.Height(line, cw - 20f, 16f * k);
                if (paint)
                {
                    UI.Fill(UI.From(p, 30f, y + UI.LineH(16f * k) * 0.5f - 3f, 6f, 6f), UI.Gold);
                    UI.Text(UI.From(p, 48f, y, cw - 20f, 0f), line, 16f * k, UI.Body);
                }
                y += h + 3f;
            }
            y += 8f * k;

            Put(UI.T("كميات هذه المرحلة (تقديرية)", "Quantities in this phase (estimates)"), 18f, UI.Gold, true, 2f);
            string m3 = UI.T("م³", "m³"), ton = UI.T("طن", "t");
            string[,] cells =
            {
                { Qty(P.excavationM3, m3), UI.T("حفر", "excavation") },
                { Qty(P.concreteM3, m3), UI.T("خرسانة", "concrete") },
                { Qty(P.steelT, ton), UI.T("حديد تسليح", "reinforcing steel") },
                { (P.costJod / 1000000f).ToString("0.00") + UI.T(" مليون دينار", " M JOD"), UI.T("الكلفة حتى الآن", "spent to date") },
            };
            float cell = cw / 2f, ch = UI.LineH(23f * k) + UI.LineH(14f * k) + 2f;
            for (int i = 0; i < 4 && paint; i++)
            {
                var r = UI.From(p, 28f + (i % 2) * cell, y + (i / 2) * ch, cell - 8f, 0f);
                UI.Text(r, cells[i, 0], 23f * k, UI.White, true);
                r.y += UI.LineH(23f * k) - 3f;
                UI.Text(r, cells[i, 1], 14f * k, UI.Dim);
            }
            y += 2f * ch + 6f;

            if (paint)
            {
                UI.Fill(UI.From(p, 28f, y, cw, 9f), new Color(1, 1, 1, 0.15f));
                UI.Fill(UI.From(p, 28f, y, cw * P.progressPct / 100f, 9f), new Color(0.35f, 0.85f, 0.45f));
            }
            y += 13f;
            Put(UI.T("نسبة إنجاز المبنى: " + P.progressPct + "%", "Building " + P.progressPct + "% complete"), 15f, UI.Body, false, 0f);
            return y;
        }

        void OnGUI()
        {
            if (!Application.isPlaying || phases == null || phases.Length == 0) return;
            if (eng && eng.Active) return;
            if (IntersectionMission.Active || SiteWork.Showing || (AmraHUD.CreditsOpen && !PanelOpen)) return;
            var baseM = GUI.matrix;
            AmraHUD.BeginScaledGUI();
            float VW = AmraHUD.VW, VH = AmraHUD.VH;
            if (!PanelOpen)
            {
                if (Near && !Driving && !EraSwitch.Busy && !(SiteWork.Instance && SiteWork.Instance.Active))
                    UI.Prompt("B", UI.T("موقع البناء: ", "Construction site: ") + Loc(phase, 0));
                GUI.matrix = baseM; return;
            }

            float w = Mathf.Min(590f, VW * 0.48f);
            var p = new Rect(UI.Arabic ? VW - w - 20f : 20f, 20f, w, VH - 40f);
            UI.Panel(p);
            float bottom = p.yMax - 70f, k = 1f;
            while (k > 0.6f && Content(p, k, false) > bottom) k -= 0.04f;      // shrink the text until everything fits
            Content(p, k, true);

            float bw = (w - 56f - 20f) / 3f;
            if (UI.Button(UI.From(p, 28f, p.yMax - 62f, bw, 46f), UI.T("المرحلة التالية", "Next phase"), 18f, true, phase < phases.Length - 1)) Next();
            if (UI.Button(UI.From(p, 28f + bw + 10f, p.yMax - 62f, bw, 46f), UI.T("السابقة", "Previous"), 18f, false, phase > 0)) Prev();
            if (UI.Button(UI.From(p, 28f + 2f * (bw + 10f), p.yMax - 62f, bw, 46f), UI.T("إغلاق (B)", "Close (B)"))) Close();

            string hint = UI.T("الأسهم: تغيير المرحلة، عجلة الفأرة: تقريب وإبعاد", "Arrow keys: change phase, mouse wheel: zoom");
            float hw = UI.Width(hint, 16f) + 28f;
            var hr = new Rect(UI.Arabic ? p.x - hw - 16f : p.xMax + 16f, VH - 56f, hw, 36f);
            UI.Fill(hr, new Color(0f, 0f, 0f, 0.5f));
            UI.Text(hr, hint, 16f, UI.Body, false, UI.A.Center, true);
            GUI.matrix = baseM;
        }

        void OnDisable() { if (PanelOpen) Close(); }
    }
}
