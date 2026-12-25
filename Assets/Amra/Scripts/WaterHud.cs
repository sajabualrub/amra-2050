using UnityEngine;

namespace Amra
{
    /// <summary>The screen of the water project: stage board, lost-water counter, facts, challenge panels and the final comparison.</summary>
    public partial class WaterWork
    {
        static readonly string[] FilterAr = { "الحصى", "الرمل", "الكربون", "التعقيم بالضوء" }, FilterEn = { "Gravel", "Sand", "Carbon", "UV light" };
        static string M(float m) => Mathf.RoundToInt(m) + UI.T(" م", " m");

        void OnGUI()
        {
            if (fade > 0f) UI.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.02f, 0.025f, Mathf.SmoothStep(0f, 1f, fade))); if (!player) return; var bm = GUI.matrix; AmraHUD.BeginScaledGUI(); float VW = AmraHUD.VW, VH = AmraHUD.VH; if (compare) { Compare(VW, VH); GUI.matrix = bm; return; }
            if (show > 0f) { Banner(UI.T("المياه وصلت إلى كل بيت في عمرة", "The water has reached every home in Amra"), VW, VH * 0.82f, 1f); GUI.matrix = bm; return; } if (!Free || AmraHUD.CreditsOpen) { GUI.matrix = bm; return; }
            float far = Vector3.Distance(player.position, Center); bool other = SiteWork.Instance && SiteWork.Instance.Active;
            if (PlayerNear && Foot && !changing && !Active) UI.Prompt("C", finished ? UI.T("أعد مشروع المياه من البداية", "Play the water project again") : Working ? UI.T("كمّل مشروع المياه من المرحلة " + (Now.stage + 1), "Carry on the water project from stage " + (Now.stage + 1)) : UI.T("ابدأ مشروع مياه عمرة", "Start the Amra water project"));
            if (!Active && !finished && !PlayerNear && far < 1200f && !other && !WaterStory.Owns) Marker(Center + Vector3.up * 9f, UI.T("مشروع المياه  ", "Water project  ") + M(far), VW, VH, 17f);
            if (Active && Foot && !changing && !crewTurn && target >= 0 && !Paused) { Vector3 at = MarkPos(target); float d = Vector3.Distance(at, player.position); if (d > 2.4f) Marker(at + Vector3.up * 1.5f, (Now.game == WaterGame.Gates ? UI.T("البوابة  ", "Gate  ") : UI.T("شغلك هون  ", "Your work  ")) + M(d), VW, VH, 24f); else if (Now.game != WaterGame.Order && Now.game != WaterGame.Gauge) UI.Prompt("E", UI.T("اضغط مطولاً: ", "Hold: ") + (Now.game == WaterGame.Gates ? UI.T("افتح البوابة", "Open the gate") : UI.T(Now.ar, Now.en)), hold / (Now.game == WaterGame.Valve ? 4.5f : Now.game == WaterGame.Gates ? 0.5f : HoldTime)); }
            if (Active) { Board(VW); if (PlayerNear) { Loss(); Fact(); } if (Foot && !Paused && !crewTurn && !changing) Challenge(VW, VH); }
            float t = Time.time - noteT; if (t < 4f) Banner(note, VW, 214f, Mathf.Clamp01((4f - t) / 0.6f) * Mathf.Clamp01(t / 0.25f)); GUI.matrix = bm;
        }

        static void Banner(string s, float VW, float y, float a) { float w = UI.Width(s, 26f, true) + 70f; var r = new Rect((VW - w) / 2f, y, w, 58f); UI.Fill(r, new Color(0, 0, 0, 0.6f * a)); UI.Fill(new Rect(r.x, r.yMax - 3f, r.width, 3f), new Color(0.25f, 0.72f, 1f, a)); UI.Text(r, s, 26f, new Color(1, 1, 1, a), true, UI.A.Center, true); }

        void Marker(Vector3 w, string s, float VW, float VH, float size)
        {
            if (!cam) return; Vector3 v = cam.WorldToViewportPoint(w); if (v.z < 0f) { v.x = v.x < 0.5f ? 1f : 0f; v.y = 0.4f; } float tw = UI.Width(s, size, true) + 24f, x = Mathf.Clamp(v.x * VW, tw / 2f + 16f, VW - tw / 2f - 16f), y = Mathf.Clamp((1f - v.y) * VH, 224f, VH * 0.72f); var r = new Rect(x - tw / 2f, y - size * 2f, tw, size * 1.76f); UI.Fill(r, new Color(0, 0, 0, 0.62f)); UI.Fill(new Rect(r.x, r.yMax, r.width, 3f), Blue); UI.Text(r, s, size, UI.White, true, UI.A.Center, true);
        }
        static readonly Color Blue = new Color(0.25f, 0.72f, 1f);

        void Board(float VW)
        {
            var s = Now; string a = UI.T("المرحلة ", "Stage ") + (s.stage + 1) + UI.T(" من ", " of ") + WaterPlan.Stages + ": " + UI.T(WaterPlan.StageAr[s.stage], WaterPlan.StageEn[s.stage]); int n = 0; foreach (var d in done) if (d) n++; int first = step, last = step; while (first > 0 && WaterPlan.Steps[first - 1].stage == s.stage) first--; while (last + 1 < WaterPlan.Count && WaterPlan.Steps[last + 1].stage == s.stage) last++;
            string b = Paused ? UI.T("العمل متوقف، C للمتابعة", "Paused, C to continue") : crewTurn ? UI.T("الفريق: " + s.busyAr, "Crew: " + s.busyEn) : UI.T("دورك: " + s.ar, "Your turn: " + s.en) + (Now.game == WaterGame.Gates ? "  (" + hits + "/" + Gates + ")" : done.Length > 1 ? "  (" + n + "/" + done.Length + ")" : "");
            string tip = Paused ? "" : !PlayerNear ? UI.T("ارجع إلى موقع المياه لتكمّل", "Go back to the water site to carry on") : !Foot ? UI.T("انزل من السيارة (F) لتكمّل الشغل", "Get out of the car (F) to carry on") : crewTurn ? (Now.zone != Vector4.zero ? UI.T("الفريق بيشتغل، تفرّج من برا المنطقة المسكّرة", "The crew is at work, watch from outside the closed area") : UI.T("الفريق بيشتغل، دورك بيجي بعد شوي", "The crew is at work, your turn comes next"))
                : Now.game == WaterGame.Find ? UI.T("امشِ فوق خط المواسير، ولما يسرع الصوت اضغط E", "Walk along the pipe line; when the beeps are fastest, hold E") : Now.game == WaterGame.Gauge ? UI.T("اضغط E ليرتفع الضغط واتركه لينزل", "Hold E to raise the pressure, let go to lower it") : Now.game == WaterGame.Order ? UI.T("اضغط رقم الفلتر الصحيح، أو E على المضيء", "Press the number of the right filter, or E on the lit one") : Now.game == WaterGame.Gates ? UI.T("اركض إلى البوابة الحمراء واضغط E", "Run to the red gate and hold E") : (Now.key == "p.bed" || Now.key == "p.weld") && player.position.y > H - 1f ? UI.T("انزل إلى الخندق من المنحدر عند طرفه القريب من المدينة", "Walk down the ramp at the city end of the trench") : UI.T("اتبع السهم، وعند الدائرة اضغط E مطولاً", "Follow the arrow, and at the circle hold E");
            float w = Mathf.Max(600f, Mathf.Max(Mathf.Max(UI.Width(a, 22f, true) + 130f, UI.Width(tip, 20f, true) + 60f), UI.Width(b, 19f, true) + 60f)); var r = new Rect((VW - w) / 2f, 18f, w, 172f); UI.Fill(r, new Color(0, 0, 0, 0.62f)); UI.Text(UI.From(r, 20f, r.y + 8f, w - 130f, 32f), a, 22f, UI.White, true); UI.Text(UI.From(r, w - 100f, r.y + 8f, 80f, 32f), Mathf.FloorToInt((step + (crewTurn ? q * 0.9f + 0.1f : 0f)) / WaterPlan.Count * 100f) + "%", 22f, Blue, true, UI.A.End);
            float seg = (w - 40f) / WaterPlan.Stages, inS = (step - first + (crewTurn ? 0.5f + q * 0.5f : 0.5f * n / Mathf.Max(1, done.Length))) / (last - first + 1); for (int i = 0; i < WaterPlan.Stages; i++) { float k = i < s.stage ? 1f : i > s.stage ? 0f : inS; UI.Fill(UI.From(r, 20f + i * seg + 1f, r.y + 46f, seg - 2f, 8f), new Color(1, 1, 1, 0.16f)); if (k > 0f) UI.Fill(UI.From(r, 20f + i * seg + 1f, r.y + 46f, (seg - 2f) * k, 8f), Blue); }
            UI.Text(UI.From(r, 20f, r.y + 62f, w - 40f, 30f), b, 19f, crewTurn || Paused ? UI.Body : UI.Gold, true); UI.Fill(UI.From(r, 20f, r.y + 97f, w - 40f, 4f), new Color(1, 1, 1, 0.16f)); float bark = crewTurn ? q : Now.game == WaterGame.Gates ? hits / (float)Gates : Now.game == WaterGame.Order ? picked / 4f : n / (float)Mathf.Max(1, done.Length); UI.Fill(UI.From(r, 20f, r.y + 97f, (w - 40f) * bark, 4f), crewTurn ? UI.Good : UI.Gold);
            UI.Text(UI.From(r, 20f, r.y + 106f, w - 40f, 32f), tip, 20f, UI.White, true); UI.Text(UI.From(r, 20f, r.y + 140f, w - 40f, 26f), UI.T("C لإيقاف العمل مؤقتاً، X للخروج، H لقائمة المفاتيح، والتقدم ينحفظ وحده", "C to pause, X to leave, H for the controls. Your progress is saved"), 15f, UI.Dim);
        }

        const float SideW = 300f;
        void Loss()
        {
            var r = new Rect(14f, 18f, SideW, 128f); UI.Fill(r, new Color(0, 0, 0, 0.62f)); UI.Text(UI.From(r, 16f, 24f, SideW - 32f, 26f), UI.T("المياه الضائعة من الشبكة", "Water lost from the network"), 17f, UI.Body, true); Color c = Color.Lerp(UI.Good, UI.Bad, Mathf.InverseLerp(12f, 40f, loss)); UI.Text(UI.From(r, 16f, 48f, SideW - 32f, 54f), loss.ToString("0") + "%", 40f, c, true); UI.Fill(UI.From(r, 16f, 108f, SideW - 32f, 8f), new Color(1, 1, 1, 0.16f)); UI.Fill(UI.From(r, 16f, 108f, (SideW - 32f) * loss / 45f, 8f), c);
            UI.Text(UI.From(r, 16f, 120f, SideW - 32f, 22f), UI.T("بدأنا من 45%، وهدفنا 10%", "We started at 45%, our goal is 10%"), 14f, UI.Dim);
            if (Now.stage != 8) return; var t = new Rect(14f, 152f, SideW, 58f); UI.Fill(t, new Color(0, 0, 0, 0.62f)); UI.Text(UI.From(t, 16f, 156f, SideW - 32f, 26f), UI.T("مستوى الخزان ", "Tank level ") + Mathf.CeilToInt(tank * 100f) + "%", 18f, tank < 0.35f ? UI.Bad : UI.White, true); UI.Fill(UI.From(t, 16f, 188f, SideW - 32f, 10f), new Color(1, 1, 1, 0.16f)); UI.Fill(UI.From(t, 16f, 188f, (SideW - 32f) * tank, 10f), tank < 0.35f ? UI.Bad : Blue);
        }
        void Fact()
        {
            float t = Time.time - factT; if (t > 26f || t < 0f || Now.game == WaterGame.Order && !crewTurn) return; string s = UI.T(WaterPlan.FactAr[Now.stage], WaterPlan.FactEn[Now.stage]), src = Now.stage == 2 ? "Jordan Times" : Now.stage == 3 ? "trade.gov" : ""; float h = UI.Height(s, SideW - 32f, 18f), y = Now.stage == 8 ? 216f : 152f; var r = new Rect(14f, y, SideW, h + (src == "" ? 54f : 78f)); UI.Panel(r); UI.Text(UI.From(r, 16f, y + 8f, SideW - 32f, 26f), UI.T("معلومة", "Did you know?"), 18f, Blue, true); UI.Text(UI.From(r, 16f, y + 38f, SideW - 32f, h), s, 18f, UI.White); if (src != "") UI.Text(UI.From(r, 16f, y + h + 46f, SideW - 32f, 22f), UI.T("المصدر: ", "Source: ") + src, 14f, UI.Dim);
        }

        void Challenge(float VW, float VH)
        {
            bool near = target >= 0 && Vector3.Distance(MarkPos(target), player.position) < 2.4f; const float w = 620f; float x = (VW - w) / 2f;
            if (Now.game == WaterGame.Gauge && near)
            {
                var r = new Rect(x, VH * 0.88f - 100f, w, 130f); UI.Panel(r); UI.Text(UI.From(r, 22f, r.y + 10f, w - 44f, 30f), burst ? UI.T("انفتحت الوصلة! استنّى لينزل الضغط", "The joint gave! Wait for the pressure to fall") : UI.T("ثبّت الضغط في الأخضر 3 ثواني: ", "Hold the green zone for 3 seconds: ") + steady.ToString("0.0"), 20f, burst ? UI.Bad : UI.White, true); var b = new Rect(r.x + 22f, r.y + 52f, w - 44f, 26f); UI.Fill(b, new Color(1, 1, 1, 0.14f)); UI.Fill(new Rect(b.x + b.width * 9f / 15f, b.y, b.width * 2f / 15f, b.height), new Color(0.2f, 0.8f, 0.35f, 0.75f)); UI.Fill(new Rect(b.x + b.width * 13.5f / 15f, b.y, b.width * 1.5f / 15f, b.height), new Color(0.9f, 0.2f, 0.12f, 0.75f)); UI.Fill(new Rect(b.x + b.width * Mathf.Clamp01(bar / 15f) - 3f, b.y - 6f, 6f, b.height + 12f), UI.White); UI.Text(UI.From(r, 22f, r.y + 90f, w - 44f, 30f), UI.T("الضغط: ", "Pressure: ") + bar.ToString("0.0") + UI.T(" بار، اضغط E ليرتفع", " bar, hold E to raise it"), 18f, UI.Body);
            }
            else if (Now.game == WaterGame.Order && near)
            {
                var r = new Rect(x - 50f, VH * 0.88f - 130f, w + 100f, 164f); UI.Panel(r); UI.Text(UI.From(r, 22f, r.y + 10f, w + 50f, 30f), UI.T("شو الفلتر رقم " + (picked + 1) + " اللي بتمرق فيه المياه؟", "Which filter does the water meet as number " + (picked + 1) + "?"), 20f, UI.White, true); float cw = (r.width - 44f - 30f) / 4f;
                for (int i = 0; i < 4; i++) { var c = new Rect(r.x + 22f + i * (cw + 10f), r.y + 54f, cw, 92f); bool ok = cards[i] < picked; UI.Fill(c, ok ? new Color(0.15f, 0.55f, 0.28f, 0.8f) : i == cardAt ? new Color(0.25f, 0.72f, 1f, 0.45f) : new Color(1, 1, 1, 0.12f)); UI.KeyCap(new Rect(c.center.x - 17f, c.y + 10f, 34f, 34f), (i + 1).ToString()); UI.Text(new Rect(c.x, c.y + 52f, cw, 32f), UI.T(FilterAr[cards[i]], FilterEn[cards[i]]), 18f, UI.White, true, UI.A.Center, true); }
            }
            else if (Now.game == WaterGame.Find)
            {
                var r = new Rect(x, VH * 0.88f - 60f, w, 92f); UI.Panel(r); UI.Text(UI.From(r, 22f, r.y + 8f, w - 44f, 30f), signal > 0.8f ? UI.T("هون! اضغط E مطولاً", "Here! Hold E") : signal > 0.35f ? UI.T("قرّبت، الصوت بيقوى", "Closer, the sound is getting stronger") : UI.T("الصوت ضعيف، امشِ على طول الخط", "Weak sound, walk along the line"), 20f, UI.White, true);
                const int N = 24; float cw = (w - 44f) / N; for (int i = 0; i < N; i++) { bool on = i < signal * N; UI.Fill(UI.From(r, 22f + i * cw, r.y + 48f, cw - 4f, 26f), on ? Color.Lerp(UI.Good, UI.Bad, i / (float)N) : new Color(1, 1, 1, 0.13f)); } if (hold > 0f) UI.Fill(UI.From(r, 0f, r.yMax - 5f, w * hold / 1.2f, 5f), UI.Gold);
            }
        }

        void Compare(float VW, float VH)
        {
            float w = Mathf.Min(980f, VW - 60f), h = 560f; var r = new Rect((VW - w) / 2f, (VH - h) / 2f, w, h); UI.Panel(r); float a = 30f, cw = (w - 60f) / 3f; UI.Text(UI.From(r, a, r.y + 20f, w - 60f, 44f), UI.T("مياه عمرة: قبل وبعد", "Water in Amra: before and after"), 32f, UI.White, true); float y = r.y + 84f; UI.Text(UI.From(r, a + cw, y, cw, 32f), UI.T("الأردن 2026", "Jordan 2026"), 22f, UI.Gold, true); UI.Text(UI.From(r, a + cw * 2f, y, cw, 32f), UI.T("رؤيتنا لعمرة 2050", "Our vision, Amra 2050"), 22f, Blue, true); y += 44f;
            var rows = new[,] { { "المياه الضائعة", "Water lost", "حوالي 45%", "about 45%", "10%", "10%" }, { "وصول المياه", "Supply", "أيام محددة في الأسبوع", "set days of the week", "كل يوم وكل ساعة", "every hour of every day" }, { "كشف التسريب", "Finding leaks", "بلاغات وبحث يدوي", "calls and manual search", "حساسات تعطي إنذاراً فورياً", "sensors with instant alarms" }, { "طاقة الضخ", "Pumping energy", "أغلبها من الشبكة", "mostly from the grid", "شمسية", "solar" }, { "مياه المطر", "Rain water", "أغلبها يضيع", "mostly runs off", "تُجمع في البرك", "gathered in ponds" }, { "المياه الرمادية", "Greywater", "نادراً ما يعاد استخدامها", "rarely reused", "تُعالج ويعاد استخدامها", "treated and reused" } };
            for (int i = 0; i < 6; i++, y += 52f) { if (i % 2 == 0) UI.Fill(new Rect(r.x + 12f, y - 9f, w - 24f, 48f), new Color(1, 1, 1, 0.05f)); UI.Text(UI.From(r, a, y, cw - 16f, 32f), UI.T(rows[i, 0], rows[i, 1]), 20f, UI.White, true); UI.Text(UI.From(r, a + cw, y, cw - 16f, 32f), UI.T(rows[i, 2], rows[i, 3]), 19f, UI.Body); UI.Text(UI.From(r, a + cw * 2f, y, cw - 16f, 32f), UI.T(rows[i, 4], rows[i, 5]), 19f, UI.White, true); }
            y += 8f; UI.Text(UI.From(r, a, y, w - 60f, 48f), UI.T("أرقام 2050 هي رؤية المشروع وليست خطة رسمية. المصادر: trade.gov، الاستراتيجية الوطنية للمياه، Jordan Times", "The 2050 figures are the project's vision, not an official plan. Sources: trade.gov, National Water Strategy, Jordan Times"), 15f, UI.Dim); UI.Text(UI.From(r, a, r.yMax - 44f, w - 60f, 30f), UI.T("اضغط E للمتابعة", "Press E to continue"), 20f, UI.Gold, true, UI.A.Center);
        }
    }
}
