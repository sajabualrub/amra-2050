using UnityEngine;

namespace Amra
{
    /// <summary>
    /// In-game HUD (IMGUI): key-cap controls list (H hides it) and an arc speedometer while driving.
    /// Arabic by default, L switches to English (see UI).
    /// </summary>
    public class AmraHUD : MonoBehaviour
    {
        public float speedoMaxKmh = 200f;
        [Tooltip("Overall HUD size on top of automatic resolution scaling (1080p = 1). Keys - and = change it in game.")]
        [Range(0.8f, 2.5f)] public float uiScale = 1.4f;

        // Shared UI scale for every IMGUI screen (HUD, Engineer Mode, mission): 1080p reference x user size.
        public static float UserScale = 1.4f;
        public static float S => Mathf.Max(0.5f, Screen.height / 1080f) * UserScale;   // virtual-pixel -> screen-pixel
        public static float VW => Screen.width / S;
        public static float VH => Screen.height / S;
        public static void BeginScaledGUI() => GUI.matrix = Matrix4x4.Scale(new Vector3(S, S, 1f));

        VehicleInteraction vi;
        EngineerMode eng;
        AmraAtmosphere atmo;
        bool showHelp = true, showCredits, building;
        /// <summary>The credits page is open: the other scripts hide their prompts.</summary>
        public static bool CreditsOpen { get; private set; }
        string[] credits;
        float shownSpeed;
        GUIStyle digits, digitsGlow;

        // key, Arabic, English
        static readonly string[,] OnFoot =
        {
            { "WASD", "المشي", "Move" }, { "Shift", "الركض", "Run" }, { "Space", "القفز", "Jump" }, { "F", "ركوب السيارة", "Enter vehicle" },
            { "Tab", "وضع المهندس", "Engineer Mode" }, { "M", "مهمة التقاطع", "Intersection mission" }, { "B", "موقع البناء", "Construction site" }, { "C", "البناء ومشروع المياه", "Building and water jobs" }, { "X", "الخروج من البناء", "Leave the building work" },
            { "Y", "عمرة 2026 / 2050", "Amra 2026 / 2050" }, { "T", "وقت اليوم", "Time of day" }, { "L", "English", "العربية" }, { "H", "إخفاء القائمة", "Hide controls" },
        };
        static readonly string[,] Driving =
        {
            { "W", "البنزين", "Throttle" }, { "S", "الفرامل والرجوع", "Brake / Reverse" }, { "Space", "فرامل اليد", "Handbrake" }, { "F", "النزول من السيارة", "Exit vehicle" },
            { "R", "إعادة السيارة", "Reset car" }, { "T", "وقت اليوم", "Time of day" }, { "L", "English", "العربية" }, { "H", "إخفاء القائمة", "Hide controls" },
        };

        void Awake()
        {
            UserScale = uiScale;
            vi = FindFirstObjectByType<VehicleInteraction>();
            eng = FindFirstObjectByType<EngineerMode>();
            atmo = FindFirstObjectByType<AmraAtmosphere>();
        }

        void Update()
        {
            bool site = SiteWork.Instance && SiteWork.Instance.Active || WaterWork.Instance && WaterWork.Instance.Active || WaterStory.Instance && WaterStory.Instance.Active; if (site != building) { building = site; showHelp = !site; }      // a clear view while building; H brings the list back
            if (AmraInput.HideHelpPressed) showHelp = !showHelp;
            if (AmraInput.LanguagePressed) UI.Arabic = !UI.Arabic;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) UserScale = uiScale = Mathf.Min(2.5f, uiScale + 0.1f);
                if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) UserScale = uiScale = Mathf.Max(0.8f, uiScale - 0.1f);
                if (kb.f1Key.wasPressedThisFrame) CreditsOpen = showCredits = !showCredits;
            }
            float target = vi && vi.InVehicle && vi.Current ? Mathf.Abs(vi.Current.SpeedKmh) : 0f;
            shownSpeed = Mathf.Lerp(shownSpeed, target, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        }

        void Styles()
        {
            if (digits != null) return;
            digits = new GUIStyle(GUI.skin.label) { fontSize = 96, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleLeft };
            digits.normal.textColor = new Color(0.95f, 1f, 0.95f);
            digitsGlow = new GUIStyle(digits);
            digitsGlow.normal.textColor = new Color(0.45f, 1f, 0.55f, 0.35f);
        }

        void OnGUI()
        {
            CreditsOpen = showCredits;
            if (eng != null && eng.Active) return;      // Engineer Mode draws its own UI
            if (IntersectionMission.Active || SiteWork.Showing || WaterWork.Showing || WaterStory.Busy) return;     // so do the mission and the handover
            if (ConstructionSite.PanelOpen) return;      // and the site panel
            Styles();
            var baseMatrix = GUI.matrix;
            BeginScaledGUI();

            bool driving = vi != null && vi.InVehicle;
            if (showHelp && !showCredits) DrawControls(driving ? Driving : OnFoot);

            if (vi != null && !driving && vi.NearbyCar)
                UI.Prompt("F", UI.T("اركب السيارة", "Enter vehicle"));
            if (driving) DrawSpeedometer();
            if (showCredits) DrawCredits();
            GUI.matrix = baseMatrix;
        }

        static string TimeName(string n) => !UI.Arabic ? n : n == "Day" ? "نهار" : n == "Golden hour" ? "وقت الغروب" : n == "Night" ? "ليل" : n;

        void DrawControls(string[,] rows)
        {
            const float rowH = 42f, capH = 34f, size = 20f;
            int n = rows.GetLength(0), col = UI.Arabic ? 1 : 2;
            string foot1 = UI.T("عمرة 2050 - وسط المدينة - ", "AMRA 2050 - Downtown - ") + (atmo ? TimeName(atmo.CurrentName) : "");
            string foot2 = UI.T("حجم الواجهة: - و =", "UI size:  -  and  ="), foot3 = UI.T("حقوق النماذج: F1", "Credits: F1");
            float capW = 0f, w = UI.Width(foot1, 15f);
            for (int i = 0; i < n; i++) capW = Mathf.Max(capW, UI.KeyWidth(rows[i, 0], capH));
            for (int i = 0; i < n; i++) w = Mathf.Max(w, capW + 14f + UI.Width(rows[i, col], size, true));
            w += 32f;
            float h = n * rowH + 98f;
            // controls sit on the reading side; the speedometer keeps the lower-left corner
            var p = new Rect(UI.Arabic ? VW - w - 14f : 14f, Mathf.Max(14f, (VH - h) * 0.5f - (UI.Arabic || rows != Driving ? 0f : 90f)), w, h);
            UI.Fill(p, new Color(0f, 0f, 0f, 0.5f));
            float y = p.y + 14f;
            for (int i = 0; i < n; i++, y += rowH)
            {
                float kw = UI.KeyWidth(rows[i, 0], capH);
                UI.KeyCap(UI.From(p, 16f, y, kw, capH), rows[i, 0]);
                UI.Text(UI.From(p, 16f + capW + 14f, y, w - capW - 40f, capH), rows[i, col], size, UI.White, true, UI.A.Start, true);
            }
            y += 4f;
            UI.Text(UI.From(p, 16f, y, w - 20f, 24f), foot1, 15f, UI.Dim);
            UI.Text(UI.From(p, 16f, y + 24f, w - 20f, 24f), foot2, 15f, UI.Dim);
            UI.Text(UI.From(p, 16f, y + 48f, w - 20f, 24f), foot3, 15f, UI.Dim);
        }

        /// <summary>3D car model credits (CC BY 4.0 requires attribution). Read from every CarVisual in the scene.</summary>
        void DrawCredits()
        {
            if (credits == null)
            {
                var set = new System.Collections.Generic.SortedSet<string>();
                foreach (var cv in FindObjectsByType<CarVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (!string.IsNullOrEmpty(cv.credit)) set.Add(cv.credit.Trim());
                foreach (var mc in FindObjectsByType<Machine>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (!string.IsNullOrEmpty(mc.credit)) set.Add(mc.credit.Trim());
                foreach (var ws in FindObjectsByType<WaterStory>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (ws.credits != null) foreach (var s in ws.credits) set.Add(s);
                credits = new string[set.Count]; set.CopyTo(credits);
            }
            float w = Mathf.Min(1100f, VW - 80f), h = 118f, cw = w - 60f;
            foreach (var c in credits) h += UI.Height(c, cw, 16f) + 6f;
            var r = new Rect((VW - w) / 2f, (VH - h) / 2f, w, h);
            UI.Panel(r);
            float y = r.y + 18f;
            UI.Text(UI.From(r, 30f, y, cw, 36f), UI.T("حقوق النماذج ثلاثية الأبعاد (رخصة CC BY 4.0، أُزيلت الشعارات)", "Credits - 3D models (CC BY 4.0, brand logos removed)"), 22f, UI.Gold, true);
            y += 46f;
            foreach (var c in credits) y += UI.Text(new Rect(r.x + 30f, y, cw, 26f), c, 16f, UI.Body, false, UI.Arabic ? UI.A.End : UI.A.Start) + 6f;   // credits stay as the authors wrote them
            UI.Text(UI.From(r, 30f, r.yMax - 36f, cw, 26f), UI.T("F1 للإغلاق", "F1 to close"), 15f, UI.Dim);
        }

        void DrawSpeedometer()
        {
            // arc of ticks, lower-left, like a modern driving HUD
            var center = new Vector2(190, VH - 120);
            const float radius = 135f;
            const int ticks = 44;
            const float a0 = 200f, a1 = 340f;                     // degrees, clockwise from +x in screen space
            float fill = Mathf.Clamp01(shownSpeed / speedoMaxKmh);
            var old = GUI.color;
            var matrix = GUI.matrix;
            for (int i = 0; i < ticks; i++)
            {
                float t = i / (ticks - 1f);
                float ang = Mathf.Lerp(a0, a1, t);
                var pos = center + new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)) * radius;
                GUI.matrix = matrix;
                GUIUtility.RotateAroundPivot(ang + 90f, pos * S);   // pivot is in screen pixels
                bool on = t <= fill + 0.0001f && fill > 0.005f;
                GUI.color = on ? Color.Lerp(new Color(0.5f, 1f, 0.6f, 0.95f), new Color(1f, 0.45f, 0.3f, 1f), Mathf.InverseLerp(0.7f, 1f, t))
                               : new Color(1f, 1f, 1f, 0.28f);
                bool major = i % 4 == 0;
                GUI.DrawTexture(new Rect(pos.x - 1.5f, pos.y - (major ? 9f : 5f), 3f, major ? 18f : 10f), Texture2D.whiteTexture);
            }
            GUI.matrix = matrix;
            GUI.color = old;

            string s = Mathf.RoundToInt(shownSpeed).ToString("000");
            var r = new Rect(center.x - 120, center.y - 70, 300, 120);
            GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), s, digitsGlow);
            GUI.Label(r, s, digits);
            UI.Text(new Rect(center.x + 20, center.y + 40, 100, 30), UI.T("كم/س", "km/h"), 22f, new Color(1f, 1f, 1f, 0.75f), false, UI.A.Center);
        }
    }
}
