using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Shared bilingual UI toolkit for every screen. Arabic is the default, L switches to English.
    /// IMGUI neither joins Arabic letters nor lays text out right-to-left, so this class shapes the letters,
    /// orders mixed Arabic / number / Latin text, wraps lines and draws at native pixel size (sharp at 4K).
    /// All rects are in the virtual pixels set up by AmraHUD.BeginScaledGUI().
    /// </summary>
    public static class UI
    {
        public enum A { Start, Center, End }

        const string Pref = "amra_lang_en";
        static int lang = -1;
        public static bool Arabic
        {
            get { if (lang < 0) lang = PlayerPrefs.GetInt(Pref, 0) == 0 ? 1 : 0; return lang == 1; }
            set { lang = value ? 1 : 0; PlayerPrefs.SetInt(Pref, value ? 0 : 1); }
        }
        public static string T(string ar, string en) => Arabic ? ar : en;

        public static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
        public static readonly Color White = Color.white;
        public static readonly Color Body = new Color(0.93f, 0.94f, 0.95f);
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.66f);
        public static readonly Color Dark = new Color(0.02f, 0.03f, 0.05f, 0.86f);
        public static readonly Color Good = new Color(0.4f, 0.9f, 0.5f);
        public static readonly Color Bad = new Color(1f, 0.45f, 0.42f);

        // ------------------------------------------------------------ drawing

        static Font font;
        static readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
        static readonly Dictionary<string, Line[]> cache = new Dictionary<string, Line[]>();
        struct Line { public string s; public float w; }

        static GUIStyle Style(float size, bool bold)
        {
            // Tahoma ships with every Windows and has all joined forms; Segoe UI kerns reh/zain/waw to the wrong side
            if (!font) { font = Font.CreateDynamicFontFromOSFont(new[] { "Tahoma", "Arial", "Segoe UI" }, 32); font.hideFlags = HideFlags.HideAndDontSave; styles.Clear(); }
            int px = Mathf.Max(8, Mathf.RoundToInt(size * AmraHUD.S)), key = px * 2 + (bold ? 1 : 0);
            if (!styles.TryGetValue(key, out var st) || st == null)
            {
                st = new GUIStyle { font = font, fontSize = px, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, alignment = TextAnchor.MiddleLeft, wordWrap = false, richText = false, clipping = TextClipping.Overflow };
                styles[key] = st;
            }
            return st;
        }

        static readonly GUIContent tmp = new GUIContent();
        static float Measure(string visual, GUIStyle st) { tmp.text = visual; return st.CalcSize(tmp).x / AmraHUD.S; }

        static Line[] Lines(string s, float width, float size, bool bold)
        {
            var st = Style(size, bold);
            string key = st.fontSize + (bold ? "b" : "n") + (Arabic ? "a" : "e") + Mathf.RoundToInt(width) + "|" + s;
            if (cache.TryGetValue(key, out var hit)) return hit;
            if (cache.Count > 1500) cache.Clear();
            var res = new List<Line>();
            foreach (var para in s.Split('\n'))
            {
                string cur = ""; Line good = new Line { s = "", w = 0 };
                foreach (var word in para.Split(' '))
                {
                    string next = cur.Length == 0 ? word : cur + " " + word;
                    string vis = Visual(next, Arabic); float w = Measure(vis, st);
                    if (w > width && cur.Length > 0)
                    {
                        res.Add(good);
                        next = word; vis = Visual(next, Arabic); w = Measure(vis, st);
                    }
                    cur = next; good = new Line { s = vis, w = w };
                }
                res.Add(good);
            }
            var arr = res.ToArray(); cache[key] = arr; return arr;
        }

        public static float LineH(float size) => size * (Arabic ? 1.5f : 1.36f);
        public static float Width(string s, float size, bool bold = false) { float m = 0; foreach (var l in Lines(s, 100000f, size, bold)) m = Mathf.Max(m, l.w); return m; }
        public static float Height(string s, float width, float size, bool bold = false) => Lines(s, width, size, bold).Length * LineH(size);

        /// <summary>Draws wrapped text; Start = right edge in Arabic, left edge in English. Returns the height used.</summary>
        public static float Text(Rect r, string s, float size, Color c, bool bold = false, A align = A.Start, bool middle = false)
        {
            var lines = Lines(s, r.width, size, bold);
            float lh = LineH(size), h = lines.Length * lh;
            if (Event.current.type != EventType.Repaint) return h;
            var st = Style(size, bold); st.normal.textColor = c;
            float y = middle ? r.y + (r.height - h) / 2f : r.y, S = AmraHUD.S;
            var m = GUI.matrix; GUI.matrix = Matrix4x4.identity;
            foreach (var l in lines)
            {
                bool right = align == A.Start ? Arabic : align == A.End && !Arabic;
                float x = align == A.Center ? r.x + (r.width - l.w) / 2f : right ? r.xMax - l.w : r.x;
                tmp.text = l.s;
                st.Draw(new Rect(Mathf.Round(x * S), Mathf.Round(y * S), l.w * S + 2f, lh * S), tmp, false, false, false, false);
                y += lh;
            }
            GUI.matrix = m;
            return h;
        }

        public static void Fill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }

        /// <summary>Dark panel with the gold edge on the reading side.</summary>
        public static void Panel(Rect r)
        {
            Fill(r, Dark);
            Fill(new Rect(Arabic ? r.xMax - 5f : r.x, r.y, 5f, r.height), new Color(1f, 0.72f, 0.12f));
        }

        /// <summary>x of a box placed 'offset' from the reading side of a parent.</summary>
        public static Rect From(Rect parent, float offset, float y, float w, float h) =>
            new Rect(Arabic ? parent.xMax - offset - w : parent.x + offset, y, w, h);

        public static bool Button(Rect r, string s, float size = 18f, bool primary = false, bool enabled = true)
        {
            bool over = enabled && r.Contains(Event.current.mousePosition);
            Color bg = primary ? new Color(1f, 0.74f, 0.16f, over ? 1f : 0.9f) : new Color(1f, 1f, 1f, over ? 0.26f : 0.13f);
            if (!enabled) bg = new Color(1f, 1f, 1f, 0.05f);
            Fill(r, bg);
            Color fg = !enabled ? new Color(1f, 1f, 1f, 0.3f) : primary ? new Color(0.08f, 0.07f, 0.04f) : White;
            Text(r, s, size, fg, true, A.Center, true);
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        public static float KeyWidth(string key, float h = 38f) => Mathf.Max(h, Width(key, h * 0.52f, true) + h * 0.55f);
        public static void KeyCap(Rect r, string key)
        {
            Fill(new Rect(r.x, r.y + 3f, r.width, r.height), new Color(0.5f, 0.53f, 0.57f));
            Fill(r, new Color(0.96f, 0.97f, 0.98f));
            Text(r, key, r.height * 0.52f, new Color(0.08f, 0.09f, 0.11f), true, A.Center, true);
        }

        static int promptFrame = -1, promptRow; static EventType promptEvent;
        /// <summary>Centred "press this key" prompt. Prompts shown together stack upwards from the bottom, so they never cover each other. fill: 0..1 bar for keys that are held.</summary>
        public static void Prompt(string key, string s, float fill = 0f)
        {
            if (promptFrame != Time.frameCount || promptEvent != Event.current.type) { promptFrame = Time.frameCount; promptEvent = Event.current.type; promptRow = 0; }
            float y = AmraHUD.VH * 0.88f - 68f * promptRow++;
            const float h = 56f, cap = 36f;
            float kw = KeyWidth(key, cap), tw = Width(s, 22f, true), w = kw + tw + 48f;
            var r = new Rect((AmraHUD.VW - w) / 2f, y, w, h);
            Fill(r, new Color(0f, 0f, 0f, 0.66f));
            KeyCap(From(r, 16f, y + 9f, kw, cap), key);
            Text(From(r, 16f + kw + 14f, y, tw + 2f, h), s, 22f, White, true, A.Start, true);
            if (fill > 0f) Fill(From(r, 0f, y + h - 5f, w * Mathf.Clamp01(fill), 5f), Gold);
        }

        // ------------------------------------------------------------ Arabic shaping

        // isolated presentation form of U+0621..U+064A; next forms are +1 final, +2 initial, +3 medial
        static readonly int[] Iso =
        {
            0xFE80, 0xFE81, 0xFE83, 0xFE85, 0xFE87, 0xFE89, 0xFE8D, 0xFE8F, 0xFE93, 0xFE95, 0xFE99, 0xFE9D, 0xFEA1, 0xFEA5,
            0xFEA9, 0xFEAB, 0xFEAD, 0xFEAF, 0xFEB1, 0xFEB5, 0xFEB9, 0xFEBD, 0xFEC1, 0xFEC5, 0xFEC9, 0xFECD, 0, 0, 0, 0, 0,
            0x0640, 0xFED1, 0xFED5, 0xFED9, 0xFEDD, 0xFEE1, 0xFEE5, 0xFEE9, 0xFEED, 0xFEEF, 0xFEF1,
        };
        const string NoForward = "\u0621\u0622\u0623\u0624\u0625\u0627\u0629\u062F\u0630\u0631\u0632\u0648\u0649";   // never join to the next letter
        static bool Letter(char c) => c >= 0x621 && c <= 0x64A && Iso[c - 0x621] != 0;
        static bool JoinsNext(char c) => Letter(c) && NoForward.IndexOf(c) < 0;
        static bool JoinsPrev(char c) => Letter(c) && c != 0x621;

        public static string Shape(string s)
        {
            var src = new StringBuilder(s.Length);
            foreach (char c in s) if (c < 0x64B || c > 0x652) src.Append(c);      // no vowel marks
            var o = new StringBuilder(src.Length);
            for (int i = 0; i < src.Length; i++)
            {
                char c = src[i];
                if (!Letter(c)) { o.Append(c); continue; }
                bool prev = i > 0 && JoinsNext(src[i - 1]) && JoinsPrev(c);
                if (c == 0x644 && i + 1 < src.Length)
                {
                    int la = src[i + 1] == 0x622 ? 0xFEF5 : src[i + 1] == 0x623 ? 0xFEF7 : src[i + 1] == 0x625 ? 0xFEF9 : src[i + 1] == 0x627 ? 0xFEFB : 0;
                    if (la != 0) { o.Append((char)(la + (prev ? 1 : 0))); i++; continue; }
                }
                if (c == 0x640) { o.Append(c); continue; }
                bool next = JoinsNext(c) && i + 1 < src.Length && JoinsPrev(src[i + 1]);
                o.Append((char)(Iso[c - 0x621] + (prev ? next ? 3 : 1 : next ? 2 : 0)));
            }
            return o.ToString();
        }

        // ------------------------------------------------------------ bidirectional order (one line)

        const char R = 'R', L = 'L', E = 'E', N = 'N';
        static char Class(char c)
        {
            if ((c >= 0x620 && c <= 0x64A) || c == 0x61B || c == 0x61F || (c >= 0xFE70 && c <= 0xFEFE)) return R;
            if (c >= '0' && c <= '9' || c == '\u00B2' || c == '\u00B3') return E;
            return char.IsLetter(c) ? L : N;
        }

        /// <summary>Logical text to the left-to-right order the renderer needs.</summary>
        public static string Visual(string s, bool rtl)
        {
            bool any = false;
            foreach (char c in s) if (Class(c) == R) { any = true; break; }
            if (!any) return s;                                   // pure numbers / Latin keep their order
            s = Shape(s);
            int n = s.Length; var k = new char[n]; var lv = new int[n];
            for (int i = 0; i < n; i++) k[i] = Class(s[i]);
            for (int i = 0; i < n; i++)                           // separators inside numbers, signs, percent
            {
                if (k[i] != N) continue;
                bool pe = i > 0 && k[i - 1] == E, ne = i + 1 < n && k[i + 1] == E; char c = s[i];
                if (pe && ne && ".,:/-".IndexOf(c) >= 0) k[i] = E;
                else if (ne && "+-".IndexOf(c) >= 0 && (i == 0 || s[i - 1] == ' ')) k[i] = E;
                else if ((pe || ne) && "%\u00B0".IndexOf(c) >= 0) k[i] = E;
            }
            char strong = rtl ? R : L;
            for (int i = 0; i < n; i++) { if (k[i] == R || k[i] == L) strong = k[i]; else if (k[i] == E && strong == L) k[i] = L; }
            char bas = rtl ? R : L;
            for (int i = 0; i < n; i++)
            {
                if (k[i] != N) continue;
                int j = i; while (j < n && k[j] == N) j++;
                char a = i == 0 ? bas : k[i - 1] == L ? L : R, b = j == n ? bas : k[j] == L ? L : R;
                for (int q = i; q < j; q++) k[q] = a == b ? a : bas;
                i = j - 1;
            }
            int max = 0;
            for (int i = 0; i < n; i++) { lv[i] = k[i] == R ? 1 : k[i] == E ? 2 : rtl ? 2 : 0; max = Mathf.Max(max, lv[i]); }
            var ch = s.ToCharArray();
            for (int i = 0; i < n; i++)
                if (lv[i] == 1) { int q = "()[]<>\u00AB\u00BB".IndexOf(ch[i]); if (q >= 0) ch[i] = "()[]<>\u00AB\u00BB"[q ^ 1]; }
            for (int level = max; level >= 1; level--)
                for (int i = 0; i < n; i++)
                {
                    if (lv[i] < level) continue;
                    int j = i; while (j < n && lv[j] >= level) j++;
                    System.Array.Reverse(ch, i, j - i); System.Array.Reverse(lv, i, j - i);
                    i = j;
                }
            return new string(ch);
        }
    }
}
