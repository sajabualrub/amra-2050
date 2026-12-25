using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    public enum WorkAct { Idle, Hammer, Tie, Carry, Point, Inspect, Rake, Drill }

    /// <summary>
    /// The whole building job, step by step. In every step the player first does the hand work at the marks
    /// (hold E), then the crew and the machines carry it through. Shared by the editor (which piece belongs to
    /// which step) and the game.
    /// </summary>
    public static class SitePlan
    {
        public class Step
        {
            public string key, ar, en, busyAr, busyEn;
            public int stage, root;              // root: which ground state it happens on (ConstructionSite phase 0-3)
            public float dur;                    // seconds the crew needs after the player's hand work
            public WorkAct act; public Vector3[] marks;      // x, level (-1 = on the soil, k = top of slab k), z
            public Vector4 work; public int level; public bool front; public int load;      // crew area, its level, follows the front, what the crane carries
        }

        public static readonly string[] StageAr =
        {
            "المساحة والتوقيع", "حفر الطبقة الأولى", "الحفر لمنسوب التأسيس", "خرسانة النظافة والحديد السفلي", "الحديد العلوي والقوالب", "صب الحصيرة", "الردم والبلاطة الأرضية",
            "الطابق الأرضي", "الطابق الأول", "الطابق الثاني", "الطابق الثالث", "الطابق الرابع", "الطابق الخامس", "الطابق السادس", "الطابق السابع",
            "جدران الطوب والتمديدات", "السقالات", "كسوة الحجر", "الشبابيك والمشربيات", "السطح والحديقة العلوية", "الرواق وتنسيق الموقع",
        };
        public static readonly string[] StageEn =
        {
            "Survey and setting out", "First excavation layer", "Down to formation level", "Blinding and bottom steel", "Top steel and formwork", "Pouring the raft", "Backfill and ground slab",
            "Ground storey", "Storey 1", "Storey 2", "Storey 3", "Storey 4", "Storey 5", "Storey 6", "Storey 7",
            "Block walls and services", "Scaffolding", "Stone cladding", "Windows and mashrabiya", "Roof and roof garden", "Arcade and landscaping",
        };
        public static int Stages => StageAr.Length;

        /// <summary>How the yard is organised: 0 survey, 1 digging, 2 raft, 3 frame, 4 envelope, 5 landscaping.</summary>
        public static int Mode(int step) { var s = Steps[step]; return s.stage == 0 ? 0 : s.stage <= 2 ? 1 : s.root + 1; }
        static float[] sums;
        /// <summary>Overall progress 0..1 at step s, q of the way through it (hand marks count as work too).</summary>
        public static float Progress(int s, float q)
        {
            if (sums == null) { sums = new float[Count + 1]; for (int i = 0; i < Count; i++) sums[i + 1] = sums[i] + Steps[i].dur + 4f * Steps[i].marks.Length; }
            return s >= Count ? 1f : Mathf.Lerp(sums[s], sums[s + 1], q) / sums[Count];
        }

        static List<Step> list; static Dictionary<string, int> index;
        public static List<Step> Steps { get { if (list == null) Make(); return list; } }
        public static int Count => Steps.Count;
        public static int Index(string key) { if (list == null) Make(); return index[key]; }

        const float X0 = 34.5f, X1 = 82.5f, Z0 = -83.5f, Z1 = -45.5f;
        static Vector3 M(float x, float z, int level = -1) => new Vector3(x, level, z);

        static void Make()
        {
            list = new List<Step>(); index = new Dictionary<string, int>(); int stage = 0, root = 0;
            void A(string key, string ar, string en, string bar, string ben, float dur, WorkAct act, Vector4 work, int level, bool front, int load, params Vector3[] marks)
            {
                index[key] = list.Count; list.Add(new Step { key = key, ar = ar, en = en, busyAr = bar, busyEn = ben, dur = dur, act = act, marks = marks, stage = stage, root = root, work = work, level = level, front = front, load = load });
            }
            var north = new Vector4(40, 78, -43.5f, -39.5f); var all = new Vector4(X0 + 2, X1 - 2, Z0 + 3, Z1 - 1.5f);

            // ---- on the raw land
            A("s.peg", "ثبّت أوتاد زوايا المبنى الأربعة", "Drive the four corner pegs of the building", "الفريق يراجع مواقع الأوتاد", "The crew checks the pegs", 4, WorkAct.Hammer, all, -1, false, 4, M(X0, Z1), M(X1, Z1), M(X1, Z0), M(X0, Z0));
            A("s.line", "شد خيوط المحاور بين الأوتاد", "Pull the grid lines between the pegs", "مد الخيوط ورش خطوط الجير", "Pulling lines and marking them with lime", 12, WorkAct.Tie, all, -1, true, 4, M(X0 + 1.2f, Z1 + 1.2f), M(X1 - 1.2f, Z1 + 1.2f));
            A("s.check", "افحص القياسات على جهاز المحطة الشاملة", "Check the measurements on the total station", "تأكيد القياسات بفارق أقل من 10 ملم", "Confirming the set-out within 10 mm", 7, WorkAct.Inspect, all, -1, false, 4, M(37, -37.1f));
            stage = 1;
            A("d.a", "أعطِ إشارة بدء الحفر للحفارات", "Signal the excavators to start digging", "الحفارات تحفر والقلابات تنقل التراب", "Excavators dig, tippers haul the soil away", 50, WorkAct.Point, north, -1, false, 4, M(46, -39.2f));
            A("d.b", "ضع أعلام حافة الحفر الآمنة", "Set the flags along the safe edge", "الحفر يتوسع ويتعمق", "The cut widens and deepens", 40, WorkAct.Hammer, north, -1, false, 4, M(50, -39.4f), M(60, -39.4f), M(71, -39.4f));
            stage = 2;
            A("d.c", "حدد منسوب التأسيس للسائقين", "Give the drivers the formation level", "الحفر حتى عمق 3 أمتار", "Digging down to 3 metres", 50, WorkAct.Point, north, -1, false, 4, M(56, -39.2f));
            A("d.d", "انزل إلى الحفرة وافحص تماسك التربة", "Go down and test the bearing soil", "تسوية القاع ودكه", "Levelling and compacting the base", 10, WorkAct.Hammer, new Vector4(40, 78, -58, -47), -1, false, 4, M(50, -47.3f), M(60, -47.3f), M(71, -47.3f));

            // ---- in the pit
            stage = 3; root = 1; var pit = new Vector4(X0 + 1, X1 - 1, -80, -48);
            A("r.blind", "أعطِ إشارة صب خرسانة النظافة", "Signal the blinding concrete", "صب طبقة النظافة", "Placing the blinding layer", 18, WorkAct.Rake, pit, -1, true, 2, M(56, -39.4f));
            A("r.mat", "اربط شبكة الحديد السفلية", "Tie the bottom steel mat", "فرش الشبكة السفلية", "Laying the bottom mat", 22, WorkAct.Tie, pit, -1, true, 0, M(44, -44.6f), M(56, -44.6f), M(68, -44.6f));
            stage = 4;
            A("r.top", "ركّب الكراسي واربط الشبكة العلوية", "Set the chairs and tie the top mat", "رفع الشبكة العلوية على الكراسي", "Raising the top mat on its chairs", 22, WorkAct.Tie, pit, -1, true, 0, M(48, -44.6f), M(60, -44.6f), M(72, -44.6f));
            A("r.form", "ثبّت ألواح القوالب على الأطراف", "Fix the formwork along the edges", "تركيب القوالب وأشاير الأعمدة", "Setting formwork and starter bars", 20, WorkAct.Hammer, pit, -1, true, 1, M(52, -44.4f), M(66, -44.4f), M(78, -44.4f));
            stage = 5;
            A("r.pour", "أعطِ إشارة بدء الصب لسائق المضخة", "Signal the pump driver to start the pour", "الخلاطات تتناوب على المضخة", "Mixers take turns at the pump", 55, WorkAct.Rake, pit, -1, true, 2, M(58, -39.4f));
            A("r.cure", "رش الماء لمعالجة الخرسانة", "Spray water to cure the concrete", "المعالجة بالماء وفحص المكعبات", "Wet curing and cube tests", 10, WorkAct.Rake, pit, -1, false, 2, M(48, -44.4f), M(70, -44.4f));

            // ---- the frame
            stage = 6; root = 2;
            A("b.fill", "أعطِ إشارة الردم حول الأساس", "Signal the backfill round the foundation", "اللودر والبلدوزر يردمون التراب", "Loader and bulldozer push the soil back", 38, WorkAct.Point, north, -1, false, 4, M(54, -38.5f));
            A("b.slab", "سوِّ خرسانة البلاطة الأرضية", "Level the ground slab concrete", "صب البلاطة الأرضية", "Placing the ground slab", 18, WorkAct.Rake, new Vector4(X0 + 1, X1 - 1, -80, -48), 0, true, 2, M(56, -44f), M(66, -44f));
            for (int k = 1; k <= 8; k++)
            {
                stage = 6 + k; int L = k - 1; bool e = k % 2 == 0; var floor = new Vector4(X0 + 3, X1 - 3, Z0 + 4, Z1 - 2);
                A("F" + k + ".col", "اربط حديد الأعمدة", "Tie the column steel", "تركيب حديد الأعمدة وقوالبها وصبها", "Column steel, formwork and concrete", 24, WorkAct.Tie, floor, L, true, 0, e ? M(62.4f, -48.8f, L) : M(66.3f, -49.6f, L), e ? M(72.6f, -57, L) : M(77.8f, -49.4f, L), e ? M(78f, -48.6f, L) : M(72, -56.8f, L));
                A("F" + k + ".deck", "ثبّت دعامات السقف وألواحه", "Fix the slab props and panels", "تركيب الدعامات والألواح وفرش الحديد", "Props, panels and slab steel", 24, WorkAct.Hammer, floor, L, true, 1, e ? M(78.2f, -57, L) : M(63, -56.8f, L), e ? M(66.4f, -49f, L) : M(74.6f, -49.4f, L));
                A("F" + k + ".pour", "أعطِ إشارة صب السقف للرافعة", "Signal the crane to pour the slab", "صب السقف وتسويته", "Pouring and levelling the slab", 22, WorkAct.Rake, floor, k, true, 2, M(72.6f, -47.8f, L));
            }

            // ---- the envelope
            stage = 15; root = 3; var side = new Vector4(40, 78, -43.6f, -41.2f); var low = new Vector4(X0 + 3, X1 - 3, -50f, Z1 - 1.2f);
            A("w.a", "ابنِ أول مدماك من الطوب", "Lay the first course of blocks", "بناء جدران الطوابق السفلى", "Block walls on the lower storeys", 28, WorkAct.Drill, side, -1, false, 3, M(46, -44.1f), M(56, -44.1f), M(64, -44.1f));
            A("w.b", "ارفع منصات الطوب إلى الطوابق العليا", "Send the block pallets up", "بناء جدران الطوابق العليا", "Block walls on the upper storeys", 26, WorkAct.Tie, side, -1, false, 3, M(67, -41.6f), M(75, -41.6f));
            A("w.mep", "اختبر ضغط أنابيب المياه", "Pressure-test the water pipes", "تمديد الأنابيب والكهرباء والتكييف", "Pipes, wiring and air ducts", 16, WorkAct.Drill, side, -1, false, 1, M(52, -44.1f), M(62, -44.1f));
            stage = 16;
            A("sc.up", "ثبّت قواعد السقالة", "Set the scaffold base plates", "رفع السقالات مستوى بعد مستوى", "Raising the scaffold lift by lift", 28, WorkAct.Hammer, new Vector4(38, 60, -88.4f, -86f), -1, false, 1, M(31.6f, -50), M(31.6f, -58), M(31.6f, -66));
            stage = 17;
            A("st.a", "ثبّت أول ألواح الحجر", "Fix the first stone panels", "تركيب الحجر على الطوابق السفلى", "Cladding the lower storeys", 32, WorkAct.Drill, side, -1, false, 3, M(44, -44.1f), M(54, -44.1f), M(64, -44.1f));
            A("st.b", "افحص شد مرابط الحجر", "Pull-test the stone anchors", "تركيب الحجر حتى السطح", "Cladding up to the roof", 32, WorkAct.Drill, side, -1, false, 3, M(48, -44.1f), M(60, -44.1f));
            stage = 18;
            A("wi.a", "ركّب واجهات المحلات الزجاجية", "Fit the glass shopfronts", "تركيب زجاج الطوابق السفلى", "Glazing the lower storeys", 24, WorkAct.Drill, side, -1, false, 1, M(46, -44.1f), M(57, -44.1f), M(66, -44.1f));
            A("wi.b", "اختر المشربيات وجهّزها للرفع", "Check the mashrabiya screens for lifting", "تركيب البلكونات والمشربيات", "Fitting balconies and mashrabiya", 26, WorkAct.Inspect, side, -1, false, 1, M(68, -41.6f), M(75, -41.6f));
            stage = 19; var roof = new Vector4(56, 79, -60, -48);
            A("ro.crown", "اصعد إلى السطح وثبّت الكورنيش", "Go up and fix the cornice", "تركيب الكورنيش والدرابزين", "Fitting the cornice and the parapet", 20, WorkAct.Hammer, roof, 8, false, 3, M(66, -47.8f, 8), M(76.5f, -47.8f, 8));
            A("ro.solar", "ركّب الألواح الشمسية", "Mount the solar panels", "توصيل الطاقة الشمسية وزراعة الحديقة", "Wiring the solar roof and planting the garden", 20, WorkAct.Drill, roof, 8, false, 1, M(60, -52.2f, 8), M(68, -52.2f, 8), M(76, -52.2f, 8));
            stage = 20; var yard = new Vector4(40, 78, -40, -36);
            A("la.clear", "أعطِ إشارة فك السقالات", "Signal the scaffold to come down", "فك السقالات والمصعد", "Taking down the scaffold and the hoist", 16, WorkAct.Point, yard, -1, false, 1, M(58, -39));
            root = 4;
            A("la.arcade", "ضع حجر أساس الرواق", "Set the first stones of the arcade", "بناء الأقواس حول المبنى", "Building the arches round the block", 26, WorkAct.Hammer, yard, -1, false, 3, M(48, -40.8f), M(58, -40.8f), M(68, -40.8f));
            A("la.trees", "ازرع النخيل أمام المبنى", "Plant the palms in front", "التنظيف والتشجير الأخير", "Final cleaning and planting", 10, WorkAct.Tie, yard, -1, false, 4, M(67, -23.4f), M(85, -23.4f), M(94, -23.4f));
        }
    }
}
