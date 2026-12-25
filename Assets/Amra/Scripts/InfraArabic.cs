using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Amra
{
    /// <summary>Arabic text for the inspectable underground elements, translated from the English data in the scene.</summary>
    public static class InfraArabic
    {
        public static readonly string[] Names =
        {
            "شبكة المياه", "الصرف الصحي", "تصريف مياه الأمطار", "الكهرباء 11 ك.ف", "الاتصالات والألياف الضوئية", "الأساسات",
        };

        static readonly string[,] Titles =
        {
            { @"^11 kV cable duct$", "مجرى كوابل 11 ك.ف" },
            { @"^Foundation$", "أساسات" },
            { @"^Sewer$", "خط صرف صحي" },
            { @"^Water service$", "وصلة مياه" },
            { @"^Power service$", "وصلة كهرباء" },
            { @"^Storm drain$", "خط تصريف أمطار" },
            { @"^Fibre duct$", "مجرى ألياف ضوئية" },
            { @"^Sewer connection$", "وصلة صرف صحي" },
            { @"^Water main$", "خط مياه رئيسي" },
            { @"^Manhole (MH-\d+)$", "غرفة تفتيش $1" },
            { @"^Stormwater retention tank \(Central Park\)$", "خزان تجميع مياه الأمطار (الحديقة المركزية)" },
            { @"^District water reservoir$", "خزان مياه الحي" },
            { @"^Amra Downtown substation (\S+) kV$", "محطة تحويل وسط عمرة $1 ك.ف" },
        };

        static readonly string[,] Lines =
        {
            { @"^Duct bank (\d+) x (\d+) mm under sidewalk$", "حزمة مواسير $1 × $2 ملم تحت الرصيف" },
            { @"^Depth: ([\d.]+) m$", "العمق: $1 م" },
            { @"^Depth: ([\d.]+) m under sidewalk$", "العمق: $1 م تحت الرصيف" },
            { @"^Depth: approx\. ([\d.]+) m$", "العمق: حوالي $1 م" },
            { @"^Source: Amra (\S+) kV substation$", "المصدر: محطة تحويل عمرة $1 ك.ف" },
            { @"^Rooftop solar feed-in: enabled$", "استقبال كهرباء الألواح الشمسية: مفعّل" },
            { @"^Raft on bored piles$", "حصيرة على أوتاد مصبوبة بالحفر" },
            { @"^Piled raft$", "حصيرة مدعّمة بأوتاد" },
            { @"^Piles: (\d+) x (\d+) mm, (\d+) m long$", "الأوتاد: $1 وتداً، قطر $2 ملم، طول $3 م" },
            { @"^Raft thickness: ([\d.]+) m$", "سماكة الحصيرة: $1 م" },
            { @"^Soil: stiff silty clay over limestone$", "التربة: طين غريني متماسك فوق حجر جيري" },
            { @"^uPVC gravity sewer (DN\d+)$", "أنبوب uPVC بالانسياب الطبيعي، $1" },
            { @"^GRP gravity sewer (DN\d+)$", "أنبوب GRP بالانسياب الطبيعي، $1" },
            { @"^Invert depth: ([\d.]+) - ([\d.]+) m$", "عمق قاع الأنبوب: من $1 إلى $2 م" },
            { @"^Slope: ([\d.]+) %$", "الميل: $1%" },
            { @"^Flows to: Amra wastewater treatment plant$", "يصب في: محطة عمرة لمعالجة المياه العادمة" },
            { @"^HDPE service pipe (DN\d+)$", "أنبوب خدمة HDPE، $1" },
            { @"^With water meter and smart leak sensor$", "مزوّد بعداد مياه وحساس ذكي لكشف التسرب" },
            { @"^Low-voltage cable from (\S+) kV ring unit$", "كابل جهد منخفض من وحدة حلقية $1 ك.ف" },
            { @"^Reinforced concrete pipe (DN\d+)$", "أنبوب خرسانة مسلحة، $1" },
            { @"^Design storm: (\d+)-year return period$", "العاصفة التصميمية: تتكرر كل $1 سنوات" },
            { @"^Discharges to: retention tank under Central Park$", "يصب في: خزان التجميع تحت الحديقة المركزية" },
            { @"^(\d+) x (\d+) mm HDPE ducts, (\d+)-core fibre$", "مواسير HDPE عدد $1 قطر $2 ملم، كابل $3 ليفاً ضوئياً" },
            { @"^Carries: smart traffic signals, sensors, 5G$", "تخدم: الإشارات الذكية والحساسات وشبكة 5G" },
            { @"^uPVC house connection (DN\d+)$", "وصلة منزلية uPVC، $1" },
            { @"^Joins the street sewer at the road centre$", "تتصل بخط الشارع عند منتصف الطريق" },
            { @"^Precast concrete chamber, (\d+) mm$", "غرفة خرسانية مسبقة الصب، قطر $1 ملم" },
            { @"^Access for inspection and cleaning$", "مدخل للتفتيش والتنظيف" },
            { @"^Ductile iron (DN\d+)$", "أنبوب حديد مرن، $1" },
            { @"^Operating pressure: (\d+) bar$", "ضغط التشغيل: $1 بار" },
            { @"^Length: (\d+) m$", "الطول: $1 م" },
            { @"^Fed from: Amra district reservoir$", "يتغذى من: خزان مياه حي عمرة" },
            { @"^Reinforced concrete tank (\d+) x (\d+) x (\d+) m$", "خزان خرسانة مسلحة $1 × $2 × $3 م" },
            { @"^Capacity: approx\. ([\d,]+) m3$", "السعة: حوالي $1 م³" },
            { @"^Capacity: approx\. ([\d,]+) m3 \(one day of downtown demand\)$", "السعة: حوالي $1 م³ (حاجة وسط المدينة ليوم واحد)" },
            { @"^Stores flash-flood runoff, then reuses it to irrigate the park$", "يخزّن مياه السيول ثم تُستخدم في ري الحديقة" },
            { @"^Buried circular reservoir, diameter (\d+) m, height (\d+) m$", "خزان دائري مدفون، قطره $1 م وارتفاعه $2 م" },
            { @"^Filled from the national carrier line$", "يُملأ من خط الناقل الوطني" },
            { @"^Underground substation, (\d+) x (\d+) MVA transformers$", "محطة تحت الأرض، محولات عدد $1 قدرة $2 م.ف.أ" },
            { @"^Feeds every 11 kV duct in the district$", "تغذي كل مجاري 11 ك.ف في الحي" },
            { @"^Connected to rooftop solar and battery storage$", "متصلة بالألواح الشمسية وبطاريات التخزين" },
            { @"^Status: structure in progress \(level (\d+) of (\d+)\)$", "الحالة: الهيكل قيد الإنشاء (الطابق $1 من $2)" },
        };

        static readonly string[,] Places =
        {
            { @"^(West) Ring Road$", "الطريق الدائري الغربي" }, { @"^(East) Ring Road$", "الطريق الدائري الشرقي" },
            { @"^(North) Ring Road$", "الطريق الدائري الشمالي" }, { @"^(South) Ring Road$", "الطريق الدائري الجنوبي" },
            { @"^Central Boulevard \(E-W\)$", "الجادة المركزية (شرق - غرب)" }, { @"^Central Boulevard \(N-S\)$", "الجادة المركزية (شمال - جنوب)" },
            { @"^Street (\w+)$", "شارع $1" }, { @"^Tower (\d+)m$", "برج بارتفاع $1 م" },
            { @"^Residential building \((\d+) floors\)$", "مبنى سكني ($1 طوابق)" },
            { @"^Mosque$", "المسجد" }, { @"^Government Center$", "المركز الحكومي" }, { @"^Construction site \(Block C\)$", "موقع البناء (المجمع C)" },
        };

        static readonly Dictionary<string, string> cache = new Dictionary<string, string>();

        static string Map(string s, string[,] table)
        {
            for (int i = 0; i < table.GetLength(0); i++)
                if (Regex.IsMatch(s, table[i, 0])) return Regex.Replace(s, table[i, 0], table[i, 1]);
            return s;       // unknown text stays readable in English
        }

        static string Place(string s)
        {
            var m = Regex.Match(s, @"^(.*) - segment (\d+)$");
            return m.Success ? Map(m.Groups[1].Value, Places) + "، المقطع " + m.Groups[2].Value : Map(s, Places);
        }

        public static string Title(string s)
        {
            if (cache.TryGetValue(s, out var hit)) return hit;
            int k = s.IndexOf(": ");
            return cache[s] = k > 0 ? Map(s.Substring(0, k), Titles) + ": " + Place(s.Substring(k + 2)) : Map(s, Titles);
        }

        public static string Specs(string s)
        {
            if (cache.TryGetValue(s, out var hit)) return hit;
            var lines = s.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var m = Regex.Match(lines[i], @"^Joins sewers at the intersection (.*) / (.*)$");
                lines[i] = m.Success ? "تجمع الخطوط عند تقاطع " + Place(m.Groups[1].Value) + " مع " + Place(m.Groups[2].Value) : Map(lines[i], Lines);
            }
            return cache[s] = string.Join("\n", lines);
        }
    }
}
