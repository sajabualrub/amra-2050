using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Y switches between Amra today (2026: the land, the first roads and the first building site) and Amra 2050.
    /// Buildings sink into / rise out of the ground in a wave that spreads out from the player;
    /// trees, bridges and street furniture that do not exist yet in 2026 are switched off.
    /// </summary>
    public class EraSwitch : MonoBehaviour
    {
        public Transform[] units;           // things that rise/sink (buildings, towers, landmarks, stadium)
        public GameObject[] later;          // things that just appear in 2050 (trees, bridges, lamps...)
        public GameObject[] earlier;        // things that only exist in 2026 (raw desert over the plots)
        public GameObject stadiumCrowd;     // instanced crowd: hidden while the stadium moves
        public ConstructionSite site;
        public int sitePhase2026 = 0;
        public float waveSpeed = 140f;      // m/s the wave travels outward
        public float riseTime = 1.6f;
        public bool startIn2026;

        public static bool Is2026 { get; private set; }
        public static bool Busy { get; private set; }

        Vector3[] basePos; float[] depth, delay; bool[] movable;
        float t = -1f, maxDelay; bool toPast;
        float bannerT = -10f;
        EngineerMode eng;

        void Awake()
        {
            eng = FindFirstObjectByType<EngineerMode>();
            int n = units != null ? units.Length : 0;
            basePos = new Vector3[n]; depth = new float[n]; delay = new float[n]; movable = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (!units[i]) continue;
                basePos[i] = units[i].position;
                var b = new Bounds(units[i].position, Vector3.zero); bool any = false;
                foreach (var r in units[i].GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                depth[i] = Mathf.Max(4f, b.max.y + 2f);
                movable[i] = true;
                foreach (var r in units[i].GetComponentsInChildren<Renderer>()) if (r.isPartOfStaticBatch) movable[i] = false;
            }
            if (startIn2026) Apply(true, true);
        }

        void Update()
        {
            if (AmraInput.EraPressed && !Busy && !(WaterStory.Instance && WaterStory.Instance.Active) && !IntersectionMission.Active && !ConstructionSite.PanelOpen && !(eng && eng.Active))
                Apply(!Is2026, false);
            if (t >= 0f) Tick();
        }

        /// <summary>Switch era. instant: no animation (used at start and by tools).</summary>
        public void Apply(bool past, bool instant)
        {
            toPast = past;
            Is2026 = past;
            bannerT = instant ? -10f : Time.time;
            Vector3 o = Camera.main ? Camera.main.transform.position : Vector3.zero;
            maxDelay = 0f;
            for (int i = 0; i < units.Length; i++)
            {
                if (!units[i]) continue;
                Vector3 p = basePos[i];
                delay[i] = new Vector2(p.x - o.x, p.z - o.z).magnitude / waveSpeed + Hash(i) * 0.25f;
                maxDelay = Mathf.Max(maxDelay, delay[i]);
            }
            if (!past) foreach (var g in later) if (g) g.SetActive(true);
            if (past && earlier != null) foreach (var g in earlier) if (g) g.SetActive(true);
            if (stadiumCrowd) stadiumCrowd.SetActive(false);
            if (site) site.SetPhase(past ? sitePhase2026 : site.phases.Length - 1, !instant && !past);

            if (instant) { t = maxDelay + riseTime + 1f; Busy = true; Tick(); return; }
            // before rising, put the units underground
            if (!past)
                for (int i = 0; i < units.Length; i++)
                    if (units[i] && movable[i]) { units[i].gameObject.SetActive(true); units[i].position = basePos[i] + Vector3.down * depth[i]; }
            if (past) foreach (var g in later) if (g) g.SetActive(false);
            if (!past && earlier != null) foreach (var g in earlier) if (g) g.SetActive(false);
            t = 0f; Busy = true;
        }

        static float Hash(int i) { unchecked { int h = i * 374761393; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        void Tick()
        {
            t += Time.deltaTime;
            bool done = t > maxDelay + riseTime;
            for (int i = 0; i < units.Length; i++)
            {
                var u = units[i]; if (!u) continue;
                float k = Mathf.Clamp01((t - delay[i]) / riseTime);
                if (!movable[i]) { if (!toPast) u.gameObject.SetActive(true); else if (k >= 1f) u.gameObject.SetActive(false); continue; }
                if (toPast)
                {
                    float e = k * k * (3f - 2f * k);
                    u.position = basePos[i] + Vector3.down * depth[i] * e;
                    if (k >= 1f && u.gameObject.activeSelf) { u.position = basePos[i]; u.gameObject.SetActive(false); }
                }
                else
                {
                    float e = 1f - Mathf.Pow(1f - k, 3f);
                    if (!u.gameObject.activeSelf) u.gameObject.SetActive(true);
                    u.position = basePos[i] + Vector3.down * depth[i] * (1f - e);
                }
            }
            if (done)
            {
                t = -1f; Busy = false;
                if (!toPast && stadiumCrowd) stadiumCrowd.SetActive(true);
            }
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            if ((eng && eng.Active) || IntersectionMission.Active || ConstructionSite.PanelOpen) return;
            var baseM = GUI.matrix;
            AmraHUD.BeginScaledGUI();
            float VW = AmraHUD.VW, VH = AmraHUD.VH;
            string year = Is2026 ? "2026" : "2050";
            // year badge, top corner opposite the controls list
            var r = new Rect(UI.Arabic ? 24f : VW - 174f, 22f, 150f, 82f);
            bool badge = !(WaterStory.Instance && WaterStory.Instance.Active || WaterWork.Showing || WaterWork.Instance && WaterWork.Instance.Active && WaterWork.Instance.PlayerNear); if (badge) UI.Fill(r, new Color(0f, 0f, 0f, 0.55f));
            if (badge) UI.Text(new Rect(r.x, r.y + 4f, r.width, 46f), year, 32f, Is2026 ? new Color(1f, 0.8f, 0.45f) : new Color(0.6f, 0.95f, 1f), true, UI.A.Center, true);
            if (badge) UI.Text(new Rect(r.x, r.y + 50f, r.width, 24f), UI.T("Y لتبديل السنة", "Y: switch year"), 15f, UI.Dim, false, UI.A.Center, true);

            // banner during the switch
            float a = Mathf.Clamp01(1f - (Time.time - bannerT - 2.2f) / 0.8f) * Mathf.Clamp01((Time.time - bannerT) / 0.3f);
            if (a > 0.01f)
            {
                string line = Is2026 ? UI.T("عمرة اليوم: الأرض، وأول الطرق، وأول موقع بناء", "Amra today: the land, the first roads and the first building site")
                                     : UI.T("عمرة 2050: المدينة مكتملة", "Amra 2050: the finished city");
                float w = Mathf.Max(420f, UI.Width(line, 28f, true) + 80f);
                UI.Fill(new Rect((VW - w) / 2f, VH * 0.24f, w, 214f), new Color(0f, 0f, 0f, 0.42f * a));
                UI.Text(new Rect(0, VH * 0.24f, VW, 150f), year, 110f, new Color(1f, 1f, 1f, a), true, UI.A.Center, true);
                UI.Text(new Rect(0, VH * 0.24f + 146f, VW, 50f), line, 28f, new Color(1f, 1f, 1f, a * 0.92f), true, UI.A.Center, true);
            }
            GUI.matrix = baseM;
        }
    }
}
