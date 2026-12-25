using UnityEngine;

namespace Amra
{
    /// <summary>Screens of the water story: the tank and today's jobs, the choices, the robot's instruments, the years and the last card.</summary>
    public partial class WaterStory
    {
        static readonly Color Blue = new Color(0.25f, 0.72f, 1f), Track = new Color(1f, 1f, 1f, 0.14f);

        void OnGUI()
        {
            if (!player || AmraHUD.CreditsOpen || (!Free && !Showing)) return; var bm = GUI.matrix; AmraHUD.BeginScaledGUI(); float VW = AmraHUD.VW, VH = AmraHUD.VH;
            if (fade > 0f) UI.Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, fade));
            if (cinema) YearsCard(VW, VH);
            else if (panel != Panel.None) PanelCard(VW, VH);
            else if (robotOn) RobotCard(VW, VH);
            else if (Active) Playing(VW, VH);
            else if (!SiteBusy) Invite(VW, VH);
            NewsCard(VW, VH);
            if (Time.time < noteT + 4.5f && panel == Panel.None && !cinema) { float a = Mathf.Clamp01(noteT + 4.5f - Time.time), w = UI.Width(note, 23f, true) + 56f; var r = new Rect((VW - w) / 2f, robotOn ? 140f : VH * 0.2f, w, 54f); UI.Fill(r, new Color(0, 0, 0, 0.68f * a)); UI.Text(r, note, 23f, new Color(1f, 1f, 1f, a), true, UI.A.Center, true); }
            GUI.matrix = bm;
        }

        void Invite(float VW, float VH)
        {
            float far = Vector3.Distance(player.position, O + new Vector3(4, 0, -8)); if (Near && Foot) { UI.Prompt("C", At == Part.Done ? UI.T("أعد قصة المي من 2026", "Replay the water story from 2026") : At == Part.Week && day == 0 ? UI.T("عيش أسبوع مع العيلة: ليش عمرة محتاجة مشروع مي؟", "Live a week with the family: why does Amra need a water project?") : At == Part.Years ? AllBuilt ? UI.T("شوف نتيجة شغلك ببيت العيلة", "See what your work did for the family") : UI.T("شو ضل ليكتمل بيت العيلة؟", "What is still missing for the family?") : UI.T("كمّل قصة العيلة", "Carry on with the family's story")); if (Indoors) UI.Prompt("X", UI.T("اطلع من البيت", "Leave the house")); return; }
            if (At != Part.Done && far < 1200f && !WaterWork.Owns && !WaterWork.Showing) Marker(O + new Vector3(4f, 6.5f, -4f), UI.T(At == Part.Years ? AllBuilt ? "بيت العيلة جاهز، ارجع شوفه  " : "بيت العيلة  " : "عيلة محتاجة مي  ", At == Part.Years ? AllBuilt ? "The family's house is ready  " : "The family's house  " : "A family needs water  ") + Mathf.RoundToInt(far) + UI.T(" م", " m"));
        }
        void Marker(Vector3 at, string s) { Vector3 v = cam.WorldToScreenPoint(at); if (v.z < 0f) return; float k = AmraHUD.VW / Screen.width, x = v.x * k, y = AmraHUD.VH - v.y * k, w = UI.Width(s, 17f, true) + 26f; if (x < w / 2f || x > AmraHUD.VW - w / 2f || y < 20f || y > AmraHUD.VH - 60f) return; var r = new Rect(x - w / 2f, y - 17f, w, 32f); UI.Fill(r, new Color(0, 0, 0, 0.55f)); UI.Fill(new Rect(r.x, r.yMax - 3f, w, 3f), Blue); UI.Text(r, s, 17f, UI.White, true, UI.A.Center, true); }

        void Playing(float VW, float VH)
        {
            string x = UI.T("اخرج واحفظ", "Leave and save"); if (At != Part.Week) { bool near = At == Part.Pipe ? (player.position - (O + HoleAt + new Vector3(0, -0.1f, -1.3f))).sqrMagnitude < 2.2f : target == 400 && Close("cook"); var top = new Rect((VW - 620f) / 2f, 18f, 620f, 74f); UI.Panel(top); UI.Text(UI.From(top, 24f, top.y, 560f, 74f), At == Part.Pipe ? UI.T("روبوت الماسورة: روح على الفتحة قدام البيت", "Pipe robot: go to the entry in front of the house") : UI.T("2050: افتح حنفية المطبخ", "2050: open the kitchen tap"), 23f, UI.White, true, UI.A.Start, true); UI.Prompt("X", x); if (near) UI.Prompt("E", At == Part.Pipe ? UI.T("نزّل الروبوت", "Send the robot down") : UI.T("خليك ضاغط لتفتح الحنفية", "Hold to open the tap"), tapT / 2.5f); return; }
            TankCard(VW, VH); UI.Prompt("X", x);
            if (day == 0) { if (Close("valve")) UI.Prompt("E", UI.T("خليك ضاغط لتفتح المحبس", "Hold to open the valve"), poured / 2.2f); return; }
            if (target == 200) { UI.Prompt("E", UI.T("خليك ضاغط لتصلّح التسريب", "Hold to stop the leak"), leakFix / 2.5f); return; }
            if (target < 0 || target >= Jobs.Length) return; var j = Jobs[target]; if (!Close(j.key)) return;
            // how much is enough: the green part of the bar
            var r = new Rect((VW - 520f) / 2f, VH * 0.88f - 214f, 520f, 128f); UI.Panel(r); UI.Text(UI.From(r, 24f, r.y + 12f, 330f, 34f), UI.T(j.ar, j.en), 21f, UI.White, true); UI.Text(new Rect(r.x + 20f, r.y + 12f, 480f, 34f), Mathf.RoundToInt(poured) + UI.T(" لتر", " L"), 21f, poured > j.max ? UI.Bad : poured >= j.min ? UI.Good : Blue, true, UI.A.End);
            float full = j.max * 1.6f; var b = new Rect(r.x + 24f, r.y + 62f, 472f, 20f); UI.Fill(b, Track); Bar(b, 0f, Mathf.Clamp01(poured / full), poured > j.max ? UI.Bad : Blue); Bar(b, j.min / full, j.max / full, new Color(0.3f, 0.95f, 0.45f, 0.6f)); foreach (float q in new[] { j.min / full, j.max / full }) Bar(b, q - 0.004f, q + 0.004f, Color.white); UI.Text(new Rect(b.x, b.yMax + 6f, b.width, 26f), UI.T("المطلوب من " + j.min + " إلى " + j.max + " لتر، والزيادة بتروح عالفاضي", j.min + " to " + j.max + " litres will do, more is wasted"), 16f, UI.Dim, false, UI.A.Center);
            UI.Prompt("E", UI.T("خليك ضاغط، وارفع إيدك بالأخضر", "Hold, and let go in the green"));
        }
        bool Close(string key) { Place(key, out var s, out _, out _, out _); return (O + s - player.position).sqrMagnitude < 1.5f; }
        static void Bar(Rect b, float from, float to, Color c) { if (to > from) UI.Fill(UI.From(b, b.width * from, b.y, b.width * (to - from), b.height), c); }

        void TankCard(float VW, float VH)
        {
            float w = 330f, h = 372f + (leakOn ? 34f : 0f); var r = new Rect(UI.Arabic ? 14f : VW - w - 14f, 14f, w, h); UI.Panel(r); float cw = w - 48f; UI.Text(UI.From(r, 24f, r.y + 12f, cw, 34f), day == 0 ? UI.T("يوم الدور", "Turn day") : UI.T("اليوم " + day + " من 7", "Day " + day + " of 7"), 25f, UI.Gold, true);
            for (int i = 0; i < 7; i++) UI.Fill(UI.From(r, 24f + i * (cw / 7f), r.y + 54f, cw / 7f - 5f, 7f), i < day ? i == day - 1 ? UI.Gold : new Color(1f, 0.78f, 0.25f, 0.5f) : Track);
            var t = new Rect(r.x + (w - 116f) / 2f, r.y + 92f, 116f, 132f); UI.Fill(new Rect(t.x + 38f, t.y - 13f, 40f, 11f), new Color(0.72f, 0.75f, 0.78f)); UI.Fill(new Rect(t.x - 4f, t.y - 2f, t.width + 8f, t.height + 6f), new Color(0.72f, 0.75f, 0.78f)); UI.Fill(t, new Color(0.03f, 0.05f, 0.07f)); float k = Mathf.Clamp01(shownL / Full), y = t.height * k; UI.Fill(new Rect(t.x, t.yMax - y, t.width, y), k < 0.2f ? UI.Bad : Blue); if (y > 3f) UI.Fill(new Rect(t.x, t.yMax - y, t.width, 3f), new Color(0.85f, 0.96f, 1f)); for (int i = 1; i < 4; i++) UI.Fill(new Rect(t.x, t.y + t.height * i / 4f, 14f, 2f), new Color(1, 1, 1, 0.35f));
            UI.Text(new Rect(r.x, t.yMax + 8f, w, 38f), Mathf.RoundToInt(shownL) + UI.T(" لتر", " L"), 26f, UI.White, true, UI.A.Center); float at = t.yMax + 52f; if (day == 0) { UI.Text(UI.From(r, 24f, at, cw, 60f), UI.T("المي إجت! افتح المحبس عند باب البيت", "The water is on! Open the valve by the door"), 18f, UI.Body); return; }
            foreach (int i in today) at += UI.Text(UI.From(r, 24f, at, cw, 30f), "• " + UI.T(Jobs[i].ar, Jobs[i].en), 18f, i == target ? UI.White : UI.Dim, i == target) + 3f; if (leakOn) UI.Text(UI.From(r, 24f, at + 2f, cw, 30f), UI.T("• في تسريب بالتواليت!", "• The toilet is leaking!"), 18f, UI.Bad, true);
        }

        void PanelCard(float VW, float VH)
        {
            UI.Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.45f)); string head, body, a = null, b = null, go = null; float w = 860f;
            switch (panel)
            {
                case Panel.Week: head = AllBuilt ? UI.T("كيف كانت حياة العيلة قبل مشروعك؟", "How did the family live before your project?") : UI.T("ليش عمرة محتاجة مشروع مي؟", "Why does Amra need a water project?"); body = UI.T("هون ساكنة عيلة من خمسة. بـ2026 المي بتوصلهم مرة بالأسبوع، وخزان السطح (2000 لتر) لازم يكفّيهم سبعة أيام. عيش معهم أسبوع، وبعدها بتشوف كيف مشروع المي بيغيّر بيتهم.\nكل يوم في كم شغلة بدها مي. خليك ضاغط E لتفتح الحنفية، وارفع إيدك لما يصير المؤشر بالأخضر.", "A family of five lives here. In 2026 water reaches them once a week, and the roof tank (2000 litres) must last seven days. Live a week with them, then see how the water project changes their house.\nEvery day a few jobs need water. Hold E to open the tap and let go when the bar is in the green."); go = UI.T("ابدأ", "Start"); break;
                case Panel.Reuse: head = UI.T("الغسالة خلصت", "The wash is done"); body = UI.T("مي الشطف الأخيرة لسا فيها فايدة. شو بنعمل فيها؟", "The last rinse water still has some use in it. What shall we do with it?"); a = UI.T("نجمعها ونستعملها للتواليت: بتوفّر " + ReuseSaves + " لتر باليوم", "Keep it for flushing the toilet: saves " + ReuseSaves + " litres a day"); b = UI.T("نصرّفها", "Let it go down the drain"); break;
                case Panel.Neighbour: head = UI.T("الجيران دقّوا الباب", "A neighbour is at the door"); body = UI.T("خزانهم فضي قبل الدور بيومين، وطالبين " + Give + " لتر. بخزانك " + Mathf.RoundToInt(litres) + " لتر.", "Their tank ran out two days early and they ask for " + Give + " litres. You have " + Mathf.RoundToInt(litres) + " litres."); a = UI.T("نعطيهم", "Share with them"); b = UI.T("نعتذر، ما بيكفي", "Sorry, there is not enough"); break;
                case Panel.Result:
                    int days = Mathf.Clamp(day, 1, 7), each = Mathf.RoundToInt((used - (gave ? Give : 0f)) / days / 5f); head = dry ? UI.T("خلصت المي باليوم " + day, "The water ran out on day " + day) : UI.T("وصلت للدور، وضل " + Mathf.RoundToInt(litres) + " لتر", "You made it, with " + Mathf.RoundToInt(litres) + " litres left");
                    body = UI.T("كل شخص استعمل حوالي " + each + " لتر باليوم. معدل الأردن حوالي 90 لتر للشخص (وزارة المياه والري، 2024).\nراح عالفاضي: " + Mathf.RoundToInt(wasted) + " لتر." + (gave ? " وساعدت الجيران." : "") + "\nبس في مي أكثر بكثير بتضيع قبل ما توصل الخزان: من الشبكة نفسها.", "Each person used about " + each + " litres a day. The average in Jordan is about 90 (Ministry of Water and Irrigation, 2024).\nWasted: " + Mathf.RoundToInt(wasted) + " litres." + (gave ? " And you helped the neighbours." : "") + "\nBut far more water is lost before it ever reaches the tank: in the network itself."); a = UI.T("أعد الأسبوع", "Play the week again"); go = UI.T("لنشوف وين بتضيع", "See where it is lost"); break;
                case Panel.Pipe: head = UI.T("روبوت الماسورة", "The pipe robot"); body = UI.T("حوالي 45 من كل 100 لتر بشبكات الأردن ما بتوصل لأصحابها (2025)، وجزء كبير منها تسريب تحت الأرض.\nهالروبوت بيدخل الماسورة، بيسمع التسريب وبيسكّره من جوّا، بدون حفر الشارع. الفكرة مأخوذة من أبحاث حقيقية، ولسا مش مستعملة على مستوى مدينة كاملة.", "About 45 of every 100 litres in Jordan's networks never reach a customer (2025), and much of that leaks underground.\nThis robot goes into the pipe, listens for the leak and seals it from inside, without digging up the street. The idea comes from real research; no whole city uses it yet."); go = UI.T("نزّل الروبوت", "Send it down"); break;
                case Panel.Build: head = UI.T("هلأ ابني الحل", "Now build the solution"); body = BuildText(); go = UI.T("على مشروع المي", "To the water project"); break;
                default: head = UI.T("2050: المي بالحنفية كل يوم", "2050: water in the tap every day"); body = UI.T("بـ2026: العيلة كانت تستنى المي أسبوع، وتعدّ كل لتر.\nهلأ بتفتح الحنفية وبتشرب، لأنك بنيت خط المواسير والخزان والمضخات الشمسية والشبكة الذكية.\nتعلّمت: كل لتر إله قيمة، والتسريب الصغير بيضيّع كثير، والشبكة بتتصلّح بدون حفر.\nصورة 2050 رؤية المشروع، مش خطة رسمية.", "In 2026 the family waited a week for water and counted every litre.\nNow they open the tap and drink, because you built the main line, the reservoir, the solar pumps and the smart network.\nWhat you learned: every litre counts, a small leak loses a lot, and a network can be repaired without digging.\nThis picture of 2050 is the project's own vision, not an official plan."); go = UI.T("كمّل", "Continue"); break;
            }
            float cw = w - 72f, bh = UI.Height(body, cw, 21f), h = 96f + bh + (a != null ? 66f : 0f) + (b != null ? 58f : 0f) + (go != null ? 66f : 0f) + 18f; int chapter = panel == Panel.Pipe ? 1 : panel == Panel.Build ? 2 : panel == Panel.End ? 3 : 0; h += 50f; var r = new Rect((VW - w) / 2f, (VH - h) / 2f, w, h); UI.Panel(r); UI.Text(UI.From(r, 36f, r.y + 22f, cw, 48f), head, 31f, UI.Gold, true); float y = r.y + 82f; y += UI.Text(UI.From(r, 36f, y, cw, bh), body, 21f, UI.Body) + 18f;
            if (go != null) { Choice(r, y, "E", go); y += 58f; } if (a != null) { Choice(r, y, "1", a); y += 58f; } if (b != null) Choice(r, y, "2", b); Chapters(r, r.yMax - 50f, chapter);
        }
        static void Choice(Rect r, float y, string key, string s) { UI.KeyCap(UI.From(r, 36f, y, 42f, 42f), key); UI.Text(UI.From(r, 94f, y, r.width - 130f, 42f), s, 21f, UI.White, true, UI.A.Start, true); }

        void RobotCard(float VW, float VH)
        {
            var r = new Rect((VW - 640f) / 2f, 18f, 640f, 104f); UI.Panel(r); UI.Text(UI.From(r, 24f, r.y + 10f, 380f, 36f), UI.T("روبوت الماسورة", "The pipe robot"), 24f, UI.Gold, true); UI.Text(new Rect(r.x + 24f, r.y + 10f, 592f, 36f), UI.T("تسريبات مسكّرة: " + sealed_ + " من " + LeakCount, "Leaks sealed: " + sealed_ + " of " + LeakCount), 19f, UI.White, true, UI.A.End);
            UI.Text(UI.From(r, 24f, r.y + 58f, 150f, 30f), UI.T("قوة الصوت", "Sound"), 18f, UI.Dim, true, UI.A.Start, true); for (int i = 0; i < 20; i++) UI.Fill(UI.From(r, 160f + i * 22.8f, r.y + 64f, 17f, 18f), !choosing && Signal * 20f > i + 0.3f ? Color.Lerp(Blue, UI.Good, i / 19f) : Track);
            UI.Prompt("X", UI.T("اطلع من الماسورة", "Leave the pipe"));
            if (choosing) { UI.Prompt("D", UI.T("يمين", "Right")); UI.Prompt("A", UI.T("يسار", "Left")); Note(VW, VH * 0.34f, UI.T("اسمع: من وين جاي صوت المي؟", "Listen: which side is the water sound coming from?")); return; }
            if (near != null) { var g = new Rect(UI.Arabic ? 24f : VW - 484f, VH * 0.5f, 460f, 128f); UI.Panel(g); UI.Text(UI.From(g, 24f, g.y + 10f, 400f, 30f), UI.T("ضغط البطانة على الجدار", "Pressing the lining on"), 19f, UI.White, true); var b = new Rect(g.x + 24f, g.y + 48f, 412f, 22f); UI.Fill(b, Track); Bar(b, 0.5f, 0.82f, new Color(0.3f, 0.85f, 0.45f, 0.55f)); Bar(b, 0.93f, 1f, new Color(1f, 0.3f, 0.3f, 0.6f)); Bar(b, Mathf.Max(0f, press - 0.012f), Mathf.Min(1f, press + 0.012f), Color.white); var c = new Rect(b.x, b.yMax + 18f, b.width, 10f); UI.Fill(c, Track); Bar(c, 0f, Mathf.Clamp01(near.cure), Blue); UI.Prompt("E", UI.T("اضغط وارفع لتضل بالأخضر", "Press and let go to stay in the green")); }
            else if (blocked) Note(VW, VH * 0.34f, UI.T("في إشي بالطريق. لف حواليه بـA أو D", "Something is in the way. Go round it with A or D"));
        }
        static void Note(float VW, float y, string s) { float w = UI.Width(s, 24f, true) + 52f; var r = new Rect((VW - w) / 2f, y, w, 54f); UI.Fill(r, new Color(0, 0, 0, 0.66f)); UI.Text(r, s, 24f, UI.White, true, UI.A.Center, true); }

        void YearsCard(float VW, float VH)
        {
            string[] ar = { "2026: مي بالدور وخزانات على السطوح", "خط المواسير اللي بنيته وصل البيت، فصار في مي للشجر", "بعد محطتك الشمسية، ركّبت العيلة ألواح على السطح", "شبكتك الذكية بتوصّل المي كل يوم، وخزانات السطح راحت", "مي الغسيل بتتنقى وبترجع تسقي الزرع", "ومشربيات بتخفّف الحر عن البيت" }, en = { "2026: water by turns, tanks on the roofs", "The main line you built reached the house: water for trees", "After your solar station the family put panels on the roof", "Your smart network brings water every day, the roof tanks are gone", "Wash water is cleaned and goes back to the garden", "And mashrabiya screens keep the heat off the house" };
            UI.Fill(new Rect(0, VH * 0.79f, VW, VH * 0.21f), new Color(0, 0, 0, 0.55f)); UI.Text(new Rect(0, VH * 0.795f, VW, 76f), Mathf.Min(2050, Mathf.FloorToInt(shownYear)).ToString(), 56f, UI.Gold, true, UI.A.Center, true); UI.Text(new Rect(0, VH * 0.795f + 78f, VW, 40f), UI.T(ar[caption], en[caption]), 25f, UI.White, true, UI.A.Center, true); UI.Text(new Rect(0, VH - 34f, VW, 26f), UI.T("رؤية المشروع لعمرة 2050، مش خطة رسمية", "The project's vision of Amra 2050, not an official plan"), 15f, UI.Dim, false, UI.A.Center); if (fade > 0f) UI.Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, fade));
        }
    }
}
