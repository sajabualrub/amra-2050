using System.Collections;
using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Ties the family's house to the water project: every part of the project the player finishes changes the house,
    /// and the last scene there waits for the whole project. The project itself does not know about the house.
    /// </summary>
    public partial class WaterStory
    {
        public const string BuiltKey = "amra.story.built";
        public class Gift { public int stage; public float year; public string ar, en, newsAr, newsEn; }
        /// <summary>stage: how many of the project's stages must be finished; year: how far the house has come by then.</summary>
        public static readonly Gift[] Gifts =
        {
            new Gift { stage = 4, year = 2034f, ar = "خط المواسير: مي للشجر والزرع", en = "The main line: water for trees and plants", newsAr = "خط المواسير وصل بيت العيلة: صار عندهم شجر وزرع!", newsEn = "The main line has reached the family's house: they have trees and plants!" },
            new Gift { stage = 6, year = 2037.5f, ar = "المضخات الشمسية: ألواح على السطح", en = "The solar pumps: panels on the roof", newsAr = "بعد محطتك الشمسية، بيت العيلة ركّب ألواح على السطح!", newsEn = "After your solar station, the family put panels on their roof!" },
            new Gift { stage = 8, year = 2041.4f, ar = "الشبكة الذكية: مي كل يوم بدون خزان سطح", en = "The smart network: water every day, no roof tank", newsAr = "المي صارت توصل العيلة كل يوم، وخزان السطح راح!", newsEn = "Water now reaches the family every day, the roof tank is gone!" },
            new Gift { stage = 9, year = 2044f, ar = "وقف التسريب: زرع على السطح", en = "The leak stopped: plants on the roof", newsAr = "المي اللي وفّرتها من التسريب صارت زرع على سطح العيلة!", newsEn = "The water you saved from the leak now grows plants on the family's roof!" },
            new Gift { stage = 11, year = 2046.5f, ar = "المياه الرمادية: مي الغسيل بتسقي الزرع", en = "Greywater: wash water feeds the garden", newsAr = "مي غسيل العيلة صارت تتنقى وتسقي الزرع!", newsEn = "The family's wash water is now cleaned and feeds the garden!" },
            new Gift { stage = 12, year = 2051f, ar = "فتح المحبس: بيت 2050 كامل", en = "The valve opened: the house of 2050 complete", newsAr = "خلص مشروع المي! ارجع لبيت العيلة وشوف النتيجة", newsEn = "The water project is done! Go back to the family's house and see the result" },
        };

        int built = -1; bool wasWorking; float newsT = -100f; string news = "";
        public int Built => Mathf.Max(0, built); public float ShownYear => shownYear; public string News => Time.time < newsT + 8f ? news : "";
        bool AllBuilt => built >= WaterPlan.Stages;
        int GiftsHere { get { int n = 0; foreach (var g in Gifts) if (built >= g.stage) n++; return n; } }
        /// <summary>The week and the pipe are played in 2026; otherwise the house stands as far as the project has come.</summary>
        float YearNow { get { if (At == Part.Week && (day > 0 || Active) || At == Part.Pipe) return 2026f; if (At >= Part.Home) return 2051f; float y = 2026f; foreach (var g in Gifts) if (built >= g.stage) y = g.year; return y; } }

        void Link()
        {
            var w = WaterWork.Instance; if (!w) return; int now = w.StagesDone;
            if (built < 0) { built = Mathf.Max(PlayerPrefs.GetInt(BuiltKey, 0), now); SetYear(YearNow); }
            else if (w.Active && !wasWorking && now == 0 && AllBuilt) { built = 0; PlayerPrefs.SetInt(BuiltKey, 0); PlayerPrefs.Save(); }      // the project is played again: the house starts again with it
            else if (now > built)
            {
                Gift got = null; foreach (var g in Gifts) if (g.stage > built && g.stage <= now) got = g; built = now; PlayerPrefs.SetInt(BuiltKey, built); PlayerPrefs.Save(); if (got != null && At != Part.Done) Tell(UI.T(got.newsAr, got.newsEn));
            }
            if (w.Active && !wasWorking && !AllBuilt && At != Part.Done) Tell(UI.T("العيلة بالبيت الحجر شمال الموقع محتاجة هالمي. راقب بيتهم كيف بيتغيّر", "The family in the stone house north of the site needs this water. Watch how their house changes")); wasWorking = w.Active;
            float y = YearNow; if (!cinema && !changing && !Mathf.Approximately(shownYear, y)) SetYear(y < shownYear ? y : Mathf.MoveTowards(shownYear, y, Time.deltaTime * 1.6f));
        }
        void Tell(string s) { news = s; newsT = Time.time; }

        /// <summary>Back to 2026 behind a short black, then the first card.</summary>
        IEnumerator BackTo2026() { changing = true; pc.enabled = false; yield return Fade(1f, 0.4f); SetYear(2026f); changing = false; Open(Panel.Week); yield return Fade(0f, 0.5f); }

        // ------------------------------------------------------------------ screens
        void NewsCard(float VW, float VH)
        {
            if (Time.time > newsT + 8f || Showing || fade > 0.5f) return; float a = Mathf.Clamp01(newsT + 8f - Time.time) * Mathf.Clamp01((Time.time - newsT) / 0.3f), w = UI.Width(news, 22f, true) + 64f; var r = new Rect((VW - w) / 2f, 290f, w, 56f); UI.Fill(r, new Color(0.02f, 0.05f, 0.08f, 0.8f * a)); UI.Fill(new Rect(r.x, r.yMax - 3f, w, 3f), new Color(1f, 0.78f, 0.25f, a)); UI.Text(r, news, 22f, new Color(1f, 1f, 1f, a), true, UI.A.Center, true);
            if (!Near) Marker(O + new Vector3(4f, 6.5f, -4f), UI.T("بيت العيلة", "The family's house"));
        }

        /// <summary>The whole story in four words, so that every card says where it belongs.</summary>
        static void Chapters(Rect r, float y, int now)
        {
            string[] ar = { "1. المشكلة", "2. التسريب", "3. الحل", "4. النتيجة" }, en = { "1. The problem", "2. The leak", "3. The solution", "4. The result" }; float cw = (r.width - 72f) / 4f; for (int i = 0; i < 4; i++) { var b = UI.From(r, 36f + i * cw, y, cw - 8f, 32f); UI.Fill(b, i == now ? new Color(1f, 0.78f, 0.25f, 0.9f) : new Color(1f, 1f, 1f, i < now ? 0.2f : 0.08f)); UI.Text(b, UI.T(ar[i], en[i]), 16f, i == now ? new Color(0.05f, 0.05f, 0.06f) : i < now ? UI.White : UI.Dim, true, UI.A.Center, true); }
        }

        string BuildText()
        {
            string s = UI.T("عرفت المشكلة وسكّرت التسريب. الباقي بمشروع المي جنوب البيت: كل جزء بتخلصه هناك بيغيّر إشي ببيت العيلة.\n", "You know the problem and the leaks are sealed. The rest is in the water project south of the house: every part you finish there changes something in the family's house.\n");
            foreach (var g in Gifts) s += "\n• " + UI.T(g.ar, g.en) + (built >= g.stage ? UI.T("  (جاهز)", "  (done)") : UI.T("  (المرحلة " + g.stage + ")", "  (stage " + g.stage + ")")); return s;
        }
    }
}
