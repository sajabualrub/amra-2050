using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    public enum WaterGame { None, Gauge, Order, Find, Gates, Valve }

    /// <summary>The water project of Amra, step by step: hand work or a small challenge for the player, then the crew carries it through.</summary>
    public static class WaterPlan
    {
        public class Step
        {
            public string key, ar, en, busyAr, busyEn; public int stage; public float dur; public WorkAct act; public WaterGame game;
            public Vector2[] marks; public Vector4 work, zone; public Vector2 look;      // work: where the crew stands (x0 x1 z0 z1); zone: closed while they work
        }

        public static readonly string[] StageAr = { "المسح تحت الأرض", "حفر الخندق", "الخط الرئيسي", "فحص الضغط والردم", "خزان المدينة", "محطة الضخ الشمسية", "التنقية", "الشبكة الذكية", "طوارئ: تسريب!", "حصاد المطر", "المياه الرمادية", "افتتاح المحبس" };
        public static readonly string[] StageEn = { "Underground survey", "Digging the trench", "The main line", "Pressure test and backfill", "The city reservoir", "Solar pumping station", "Purification", "The smart network", "Emergency: a leak!", "Rain harvesting", "Greywater", "Opening the valve" };
        public static readonly string[] FactAr =
        {
            "حصة الفرد في الأردن حوالي 60 متراً مكعباً من المياه المتجددة في السنة، وخط الفقر المائي المطلق 500.",
            "المواسير تُدفن عميقاً لتبقى المياه باردة ولا تكسرها السيارات. وجوانب الخندق تُسند حتى لا تنهار على العمال.",
            "الناقل الوطني بدأ بناؤه في تشرين الثاني 2026، وسيحلّي مياه البحر في العقبة وينقل 300 مليون متر مكعب في السنة.",
            "حوالي 45% من مياه الشبكات في الأردن كانت تضيع عام 2025. الهدف الوطني 25% بحلول عام 2040.",
            "الخزان يُبنى على أرض مرتفعة: كل 10 أمتار ارتفاع تعطي ضغطاً يقارب 1 بار بدون أي مضخة.",
            "رفع المياه يحتاج طاقة كبيرة. الشمس تشغّل المضخات في النهار فيمتلئ الخزان لليل.",
            "الحصى يوقف الأوساخ الكبيرة، والرمل يوقف الصغيرة، والكربون يزيل الطعم والرائحة، ثم يأتي التعقيم.",
            "في الليل يكون الاستهلاك قليلاً، فإذا بقي التدفق عالياً تعرف الشبكة أن هناك تسريباً.",
            "المياه الهاربة لها صوت. فنيو التسريب يسمعونه من فوق الأرض بجهاز خاص.",
            "كل 1 ملم مطر على متر مربع واحد يساوي لتراً كاملاً من المياه.",
            "المياه الرمادية تأتي من المغاسل والاستحمام، وليس من المراحيض، لذلك معالجتها أسهل.",
            "هذه رؤية المشروع لعمرة 2050 وليست خطة رسمية: مياه على مدار الساعة، وشبكة تكشف أعطالها، ولا نقطة تضيع.",
        };
        public static readonly string[] FactEn =
        {
            "Jordan has about 60 cubic metres of renewable water per person a year. The absolute scarcity line is 500.",
            "Pipes are buried deep to keep the water cool and safe from traffic. The trench sides are propped so they cannot fall on the workers.",
            "The National Water Carrier broke ground in November 2026. It will desalinate sea water at Aqaba and carry 300 million cubic metres a year.",
            "About 45% of the water in Jordan's networks was lost in 2025. The national target is 25% by 2040.",
            "The reservoir stands on high ground: every 10 metres of height gives about 1 bar of pressure without a pump.",
            "Lifting water takes a lot of energy. The sun runs the pumps by day, so the tank is full for the night.",
            "Gravel stops the big dirt, sand the small, carbon takes away taste and smell. Disinfection comes last.",
            "At night little water is used, so if the flow stays high the network knows there is a leak.",
            "Escaping water makes a sound. Leak technicians hear it from above the ground with a special device.",
            "Every 1 mm of rain on one square metre is a full litre of water.",
            "Greywater comes from sinks and showers, not toilets, so it is easier to treat.",
            "This is the project's vision of Amra 2050, not an official plan: water round the clock, a network that finds its own faults, and no drop lost.",
        };
        /// <summary>Water lost from the network once a stage is finished, in percent (starts at 45; the end value is the project's vision).</summary>
        public static readonly int[] Loss = { 44, 42, 38, 32, 31, 29, 28, 20, 10, 10, 10, 10 };

        static List<Step> list; static Dictionary<string, int> index;
        public static List<Step> Steps { get { if (list == null) Make(); return list; } }
        public static int Count => Steps.Count;
        public static int Stages => StageAr.Length;
        public static int Index(string key) { if (list == null) Make(); return index[key]; }

        static Vector2 M(float x, float z) => new Vector2(x, z);
        static void Make()
        {
            list = new List<Step>(); index = new Dictionary<string, int>(); int stage = 0;
            void A(string key, string ar, string en, string bar, string ben, float dur, WorkAct act, Vector4 work, Vector2 look, Vector4 zone, WaterGame game, params Vector2[] marks)
            { index[key] = list.Count; list.Add(new Step { key = key, ar = ar, en = en, busyAr = bar, busyEn = ben, dur = dur, act = act, work = work, look = look, zone = zone, game = game, marks = marks, stage = stage }); }
            var no = Vector4.zero; var line = new Vector4(244, 286, 4.6f, 7f); var trench = new Vector4(229, 299, -11.6f, 3.2f); Vector2 mid = M(265, -6);

            A("w.scan", "امسح تحت الأرض بالرادار", "Scan under the ground with the radar", "رسم مسار الخط على الأرض", "Painting the route on the ground", 8, WorkAct.Inspect, new Vector4(246, 286, -4.6f, -2.5f), mid, no, WaterGame.None, M(247, -6), M(266, -6), M(286, -6));
            A("w.flag", "ثبّت أعلام المسار", "Set the route flags", "مراجعة المسار مع المخطط", "Checking the route against the plan", 6, WorkAct.Hammer, new Vector4(246, 286, -4.6f, -2.5f), mid, no, WaterGame.None, M(250, -8.4f), M(268, -8.4f), M(288, -8.4f));
            stage = 1;
            A("t.dig", "أعطِ إشارة بدء الحفر", "Signal the start of the dig", "الحفارة تحفر والقلابات تنقل التراب", "The excavator digs, the tippers haul", 55, WorkAct.Point, line, mid, trench, WaterGame.None, M(258, 4.4f));
            A("t.shore", "أسند جوانب الخندق", "Prop the trench sides", "تركيب ألواح الحماية", "Fitting the safety panels", 12, WorkAct.Hammer, line, mid, trench, WaterGame.None, M(250, -3), M(266, -3), M(282, -3));
            stage = 2;
            A("p.bed", "سوِّ فرشة الرمل", "Level the sand bed", "فرش الرمل في قاع الخندق", "Spreading sand along the bottom", 9, WorkAct.Rake, line, mid, trench, WaterGame.None, M(246, -6), M(262, -6));
            A("p.lay", "أعطِ إشارة إنزال المواسير", "Signal to lower the pipes", "الحفارة تنزل المواسير واحدة واحدة", "The excavator lowers the pipes one by one", 45, WorkAct.Point, line, mid, trench, WaterGame.None, M(254, 4.4f));
            A("p.weld", "الحم وصلات المواسير", "Weld the pipe joints", "لحام باقي الوصلات وفحصها", "Welding and checking the other joints", 26, WorkAct.Drill, line, mid, trench, WaterGame.None, M(248, -5), M(260, -5), M(272, -5));
            stage = 3;
            A("p.test", "ارفع الضغط إلى المنطقة الخضراء", "Bring the pressure into the green zone", "الضغط ثابت، لا يوجد تسريب", "The pressure holds, no leak", 5, WorkAct.Inspect, line, mid, no, WaterGame.Gauge, M(240, -1.8f));
            A("p.fill", "أعطِ إشارة الردم", "Signal the backfill", "اللودر يردم الخندق", "The loader fills the trench", 30, WorkAct.Point, line, mid, new Vector4(229, 299, -18, 3.2f), WaterGame.None, M(256, 4.4f));
            stage = 4; Vector2 tank = M(284, 24); var tk = new Vector4(273.6f, 294.4f, 13.6f, 34.4f); var tkw = new Vector4(276, 291, 10.6f, 12.8f);
            A("k.steel", "اربط حديد الخزان", "Tie the tank steel", "رفع شبكة الحديد", "Raising the steel cage", 16, WorkAct.Tie, tkw, tank, tk, WaterGame.None, M(278, 14.4f), M(284, 13.4f), M(290, 14.4f));
            A("k.pour", "أعطِ إشارة صب الخزان", "Signal the tank pour", "صب جدران الخزان", "Pouring the tank walls", 26, WorkAct.Point, tkw, tank, tk, WaterGame.None, M(280, 12.4f));
            A("k.roof", "افتح مياه الناقل الوطني إلى الخزان", "Let the National Carrier into the tank", "تركيب السقف وتعبئة الخزان", "Fitting the roof and filling the tank", 14, WorkAct.Inspect, tkw, tank, tk, WaterGame.None, M(293.3f, 12.2f));
            stage = 5; Vector2 pump = M(244, 18); var pz = new Vector4(235, 253, 12.2f, 26); var pw = new Vector4(237, 251, 8.8f, 11.2f);
            A("u.base", "ثبّت أعمدة المحطة", "Fix the station columns", "تركيب الهيكل والسقف", "Raising the frame and the roof", 16, WorkAct.Hammer, pw, pump, pz, WaterGame.None, M(237, 11), M(251, 11));
            A("u.pump", "ركّب المضخات الثلاث", "Mount the three pumps", "توصيل المضخات بالخط", "Connecting the pumps to the line", 12, WorkAct.Drill, pw, pump, pz, WaterGame.None, M(239.5f, 14.8f), M(244, 14.8f), M(248.5f, 14.8f));
            A("u.solar", "وصّل كهرباء الألواح الشمسية", "Wire the solar panels", "رفع الألواح وتشغيل المضخات", "Lifting the panels and starting the pumps", 14, WorkAct.Tie, pw, pump, pz, WaterGame.None, M(234.2f, 15), M(234.2f, 21));
            stage = 6; Vector2 fil = M(265, 17); var fw = new Vector4(258, 272, 8.8f, 11.4f);
            A("f.order", "رتّب الفلاتر حسب مرور المياه", "Put the filters in the right order", "المياه تمر بالفلاتر وتصفى", "The water runs through and clears", 12, WorkAct.Drill, fw, fil, no, WaterGame.Order, M(265, 12.6f));
            A("f.lab", "افحص عينة المياه في المختبر", "Test a water sample", "تأكيد أن المياه صالحة للشرب", "Confirming the water is safe to drink", 7, WorkAct.Inspect, fw, fil, no, WaterGame.None, M(274, 12.2f));
            stage = 7;
            A("s.sens", "ركّب حساسات الشبكة", "Install the network sensors", "ربط الحساسات ببعضها", "Linking the sensors together", 9, WorkAct.Drill, new Vector4(244, 286, -4, -1.5f), mid, no, WaterGame.None, M(248, -4.4f), M(265, -4.4f), M(282, -4.4f));
            A("s.screen", "شغّل شاشة المراقبة", "Switch on the control screen", "الشبكة تظهر على الشاشة", "The network appears on the screen", 6, WorkAct.Tie, new Vector4(228, 236, 2.5f, 5.5f), M(231, 8), no, WaterGame.None, M(231, 6));
            stage = 8;
            A("e.find", "ابحث عن مكان التسريب بالجهاز", "Find the leak with the detector", "", "", 0, WorkAct.Inspect, new Vector4(244, 286, 1, 4), mid, no, WaterGame.Find);
            A("e.shut", "أغلق المحبس بسرعة", "Shut the valve, quickly", "فريق الطوارئ يحفر فوق الكسر", "The emergency team digs over the break", 9, WorkAct.Hammer, new Vector4(244, 286, 1, 4), mid, no, WaterGame.None, M(238, -4.2f));
            A("e.fix", "ركّب طوق الإصلاح على الماسورة", "Fit the repair clamp on the pipe", "إعادة المياه وردم الحفرة", "Water back on, the hole filled in", 12, WorkAct.Drill, new Vector4(244, 286, 1, 4), mid, no, WaterGame.None, M(-1, 0));
            stage = 9; Vector2 pond = M(250, -30); var rw = new Vector4(262, 276, -29.5f, -27f); var rz = new Vector4(239.5f, 260.5f, -40.5f, -19.5f);
            A("r.dig", "أعطِ إشارة حفر البركة", "Signal the pond dig", "حفر البركة وتبطين القناة", "Digging the pond, lining the channel", 24, WorkAct.Point, rw, pond, rz, WaterGame.None, M(262.5f, -26));
            A("r.gates", "العاصفة وصلت! افتح البوابات المضيئة", "The storm is here! Open the lit gates", "البركة امتلأت من مياه المطر", "The pond is full of rain water", 5, WorkAct.Point, rw, pond, no, WaterGame.Gates, M(266, -32), M(274, -32), M(282, -32));
            stage = 10; Vector2 gr = M(287, -21); var gw = new Vector4(279, 296, -16.6f, -14.6f); var gz = new Vector4(277.5f, 298, -25, -17.6f);
            A("g.tank", "ثبّت أحواض المعالجة", "Fix the treatment basins", "تركيب الأحواض ووصلها", "Fitting and connecting the basins", 14, WorkAct.Hammer, gw, gr, gz, WaterGame.None, M(281, -17), M(294, -17));
            A("g.air", "شغّل مضخات الهواء للأحواض", "Start the air pumps of the basins", "المياه تصفى حوضاً بعد حوض", "The water clears basin by basin", 12, WorkAct.Tie, gw, gr, gz, WaterGame.None, M(281, -17), M(287.5f, -17), M(294, -17));
            stage = 11;
            A("o.valve", "افتح المحبس الرئيسي لمدينة عمرة", "Open the main valve of Amra", "المياه تصل إلى كل المدينة", "The water reaches the whole city", 9, WorkAct.Tie, new Vector4(232, 242, -3, 1), M(238, -6), no, WaterGame.Valve, M(238, -4.2f));
        }
    }
}
