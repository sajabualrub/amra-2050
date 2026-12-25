using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>
    /// The water story, beside the water project and apart from it: one week with one roof tank in 2026, a robot that seals leaks inside the pipe,
    /// the years up to 2050, and the same house with water every day. HomeSite holds what is seen, PipeRun the robot, StoryHud the screens.
    /// </summary>
    public partial class WaterStory : MonoBehaviour
    {
        public static WaterStory Instance { get; private set; }
        public const string SaveKey = "amra.story.part", DoneKey = "amra.story.done", WeekKey = "amra.story.week";
        public WaterWork water;
        public GameObject home, washer, tankModel, jug, robotModel, pipeLong, pipeTee, pipeShort, pipeBend; public Mesh homeSolid, palm; public Material[] palmMats;
        public Material stone, honed, roofMat, wood, block, paver, asphalt, soil, grass, leaves, bark, plants, hedge, mashrabiya, lining;
        [TextArea] public string[] credits;

        public enum Part { Week, Pipe, Years, Home, Done }
        public Part At { get; private set; }
        public bool Active { get; private set; }
        public bool Showing => Active && (robotOn || cinema || panel != Panel.None);
        /// <summary>The robot, the film of the years or a panel holds the screen: other modes wait.</summary>
        public static bool Busy => Instance && Instance.Showing;
        /// <summary>The C key belongs to the story here.</summary>
        public static bool Owns => Instance && (Instance.Active || Instance.Near);
        public bool Near => player && player.position.x > O.x - 14f && player.position.x < O.x + 20f && player.position.z > O.z - 21f && player.position.z < O.z + 11f && player.position.y > -5f;

        enum Panel { None, Week, Reuse, Neighbour, Result, Pipe, Build, End }
        Transform player; PlayerController pc; CharacterController cc; VehicleInteraction vi; EngineerMode eng; ThirdPersonCamera tpc; PlayerAvatar avatar; Camera cam; AmraAtmosphere sky;
        Panel panel; bool changing, cinema, robotOn, holding; float fade, panelT, noteT = -100f, camDist = 5f; string note = "";
        bool Free => !ConstructionSite.PanelOpen && !IntersectionMission.Active && !(eng && eng.Active) && !EraSwitch.Busy && !SiteWork.Showing && !WaterWork.Showing;
        bool Foot => !(vi && vi.InVehicle);
        bool Indoors { get { Vector3 p = player.position - O; return p.x > -0.3f && p.x < 6.9f && p.z > -6.4f && p.z < 4.5f && p.y < 2f && p.y > -0.5f && !(p.x > 2.8f && p.z < -5.05f) && !(p.x < 3.1f && p.z > 3.5f); } }

        /// <summary>The rooms, both doorways and the arches: the body stays slim until the player is well clear of them.</summary>
        bool AtHouse { get { Vector3 p = player.position - O; return p.x > -0.8f && p.x < 7.1f && p.z > -7.6f && p.z < 5.2f && p.y < 2.4f && p.y > -0.6f; } }
        bool slim;
        void Slim(bool on) { if (on == slim || !cc) return; slim = on; if (on) oldRadius = cc.radius; cc.radius = on ? 0.2f : oldRadius; }
        /// <summary>X inside the house: out to the path before the front door, whatever stands in the way.</summary>
        IEnumerator WalkOut()
        {
            changing = true; if (pc) pc.enabled = false; yield return Fade(1f, 0.3f); cc.enabled = false; player.position = O + new Vector3(5.8f, 0.1f, -9f); cc.enabled = true; if (pc) pc.enabled = true; changing = false; yield return Fade(0f, 0.4f);
        }

        void Awake()
        {
            Instance = this; pc = FindFirstObjectByType<PlayerController>(); vi = FindFirstObjectByType<VehicleInteraction>(); eng = FindFirstObjectByType<EngineerMode>(); tpc = FindFirstObjectByType<ThirdPersonCamera>(); cam = Camera.main; sky = FindFirstObjectByType<AmraAtmosphere>();
            if (pc) { player = pc.transform; cc = pc.GetComponent<CharacterController>(); avatar = pc.GetComponentInChildren<PlayerAvatar>(); }
        }
        void Start() { BuildSite(); At = (Part)Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 0), 0, 4); LoadWeek(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Save(Part p) { At = p; PlayerPrefs.SetInt(SaveKey, (int)p); if (p == Part.Done) PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save(); }
        /// <summary>Another job starts: the story waits where it stands.</summary>
        public void Hold() { if (!Active || Showing) return; Release(); Active = false; Ring(false, Vector3.zero, 0f); }

        void Update()
        {
            if (!player) return; Link(); bool near = Near, lit = near || robotOn || cinema; room.enabled = lit; porch.enabled = lit && sky && sky.presets[sky.current].lightsOn;
            Inner(near && Foot && !robotOn && !cinema && Indoors); Slim(near && Foot && AtHouse);
            if (panel != Panel.None) { Panels(); Sounds(); return; }
            if (robotOn) { RobotUpdate(); return; }
            if (cinema || changing) { Sounds(); return; }
            if (Foot && Free && !holding && !SiteBusy && Indoors && AmraInput.LeaveBuildPressed) { if (Active) { Hold(); Say(UI.T("تقدمك محفوظ، وC عند البيت بترجعك للقصة", "Progress saved. Press C at the house to carry on")); } StartCoroutine(WalkOut()); }
            else if (Active && Free && !holding && AmraInput.LeaveBuildPressed) { Hold(); Say(UI.T("تقدمك محفوظ، وC عند البيت بترجعك للقصة", "Progress saved. Press C at the house to carry on")); }
            else if (near && !Active && Free && AmraInput.BuildPressed)
            {
                if (!Foot) Say(UI.T("انزل من السيارة (F) ثم اضغط C للبدء", "Get out of the car (F), then press C to start"));
                else { if (SiteWork.Instance) SiteWork.Instance.Hold(); if (water) water.Hold(); Active = true; if (At == Part.Done) { Save(Part.Week); ClearWeek(); } if (At == Part.Week && day == 0) StartCoroutine(BackTo2026()); else if (At == Part.Years && !AllBuilt) Open(Panel.Build); else Resume(); }
            }
            if (Active && Foot && Free) { if (At == Part.Week) Week(); else if (At == Part.Pipe) PipeStart(); else if (At == Part.Years) { if (AllBuilt) StartCoroutine(Years()); else if (panel == Panel.None) Open(Panel.Build); } else if (At == Part.Home) LastTap(); } else { Release(); if (!Active) Ring(false, Vector3.zero, 0f); }
            Sounds();
        }
        bool wasIn; float oldNear, oldRadius, oldMax; readonly List<Renderer> body = new List<Renderer>();
        /// <summary>Inside the rooms the view is through the player's own eyes, and the body is slimmer so that it fits the doors.</summary>
        void Inner(bool on)
        {
            if (on == wasIn || !tpc || !cc) return; wasIn = on;
            if (on) { camDist = tpc.distance; oldMax = tpc.maxDistance; oldNear = cam.nearClipPlane; tpc.minDistance = tpc.maxDistance = tpc.distance = 0.05f; tpc.height = 1.62f; cam.nearClipPlane = 0.06f; foreach (var r in player.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; body.Add(r); } }
            else { tpc.minDistance = 2f; tpc.maxDistance = oldMax; if (Foot) { tpc.distance = camDist; tpc.height = 1.6f; } cam.nearClipPlane = oldNear; foreach (var r in body) if (r) r.enabled = true; body.Clear(); }
        }
        void Resume() => Say(At == Part.Week ? UI.T("اليوم " + day + " من 7", "Day " + day + " of 7") : At == Part.Pipe ? UI.T("الروبوت جاهز عند فتحة الماسورة", "The robot is ready at the pipe entry") : UI.T("ادخل المطبخ وافتح الحنفية", "Go to the kitchen and open the tap"));

        void Say(string s) { note = s; noteT = Time.time; }
        void Open(Panel p) { Release(); panel = p; panelT = Time.time; if (pc) pc.enabled = false; Ding(560f); }
        void Shut() { panel = Panel.None; if (pc && Foot && !robotOn && !cinema) pc.enabled = true; }
        bool Yes => Time.time > panelT + 0.5f && AmraInput.WorkPressed;
        void Release() { if (holding) { holding = false; if (pc && Foot) pc.enabled = true; } if (avatar && !SiteBusy) avatar.work = WorkAct.Idle; On(stream, false); }
        static bool SiteBusy => SiteWork.Instance && SiteWork.Instance.Active || WaterWork.Instance && WaterWork.Instance.Active;
        void Work(Vector3 look, WorkAct act = WorkAct.Inspect) { if (!holding) { holding = true; pc.enabled = false; } Vector3 f = look - player.position; f.y = 0f; if (f.sqrMagnitude > 0.01f) player.rotation = Quaternion.Slerp(player.rotation, Quaternion.LookRotation(f), 9f * Time.deltaTime); if (wasIn) tpc.TurnTo(look, 6f); if (avatar) { avatar.work = act; avatar.workLook = look; } }
        void Warp(Vector3 p, float yaw) { cc.enabled = false; player.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); if (tpc) tpc.SetTarget(player, tpc.distance, tpc.height, false); cc.enabled = true; }
        IEnumerator Fade(float to, float time) { while (!Mathf.Approximately(fade, to)) { fade = Mathf.MoveTowards(fade, to, Time.deltaTime / time); yield return null; } }
        void Pour(bool on, Vector3 from, float drop) { On(stream, on && drop > 0f); if (on && drop > 0f) { stream.transform.position = O + from; stream.transform.localScale = new Vector3(1f + 0.12f * Mathf.Sin(Time.time * 31f), drop, 1f + 0.12f * Mathf.Cos(Time.time * 27f)); } pourAt = O + from; pouring = on; }
        Vector3 pourAt; bool pouring;
        void Sounds() { bool leak = Active && At == Part.Week && leakOn && day > 0; bool on = pouring && holding; if (on) hiss.transform.position = pourAt; else if (leak) hiss.transform.position = O + ToiletAt + Vector3.up * 0.8f; Vol(hiss, on ? 0.32f : leak ? 0.1f + 0.06f * Mathf.Sin(Time.time * 5f) : 0f); if (!holding) pouring = false; }

        // ------------------------------------------------------------------ one week, one tank
        public class Job { public int day; public string key, ar, en; public float min, max, rate; }
        static Job J(int d, string k, string ar, string en, float a, float b, float r) => new Job { day = d, key = k, ar = ar, en = en, min = a, max = b, rate = r };
        /// <summary>Litres for a family of five. Example numbers of the game: careful use comes to about 54 litres a person a day, free use runs dry.</summary>
        public static readonly Job[] Jobs =
        {
            J(1, "drink", "عبّي قنينة مي الشرب", "Fill the drinking water bottle", 12, 18, 6), J(1, "bath", "حمّام العيلة", "Baths for the family", 90, 130, 38),
            J(2, "cook", "الطبخ والجلي", "Cooking and dishes", 35, 50, 15), J(2, "wash", "شغّل الغسالة", "Run the washing machine", 55, 75, 22),
            J(3, "drink", "عبّي قنينة مي الشرب", "Fill the drinking water bottle", 12, 18, 6), J(3, "bath", "حمّام العيلة", "Baths for the family", 90, 130, 38),
            J(4, "cook", "الطبخ والجلي", "Cooking and dishes", 35, 50, 15), J(4, "clean", "عبّي سطل الشطف", "Fill the bucket for the floors", 25, 35, 12),
            J(5, "drink", "مي للضيوف", "Water for the guests", 28, 36, 9), J(5, "cook", "عزومة: طبخ وجلي", "Guests today: cooking and dishes", 65, 85, 24),
            J(6, "wash", "شغّل الغسالة", "Run the washing machine", 55, 75, 22), J(6, "bath", "حمّام العيلة", "Baths for the family", 90, 130, 38),
            J(7, "cook", "الطبخ والجلي", "Cooking and dishes", 35, 50, 15), J(7, "drink", "عبّي قنينة مي الشرب", "Fill the drinking water bottle", 12, 18, 6),
        };
        public const float Full = 2000f, Daily = 190f, LeakLoss = 45f, ReuseSaves = 40f, Give = 80f;
        static readonly Vector3 ToiletAt = new Vector3(6.1f, 0f, 0.15f);
        /// <summary>Where to stand, where the hands go, where the water leaves the tap and how far it falls.</summary>
        static void Place(string key, out Vector3 stand, out Vector3 look, out Vector3 tap, out float drop)
        {
            switch (key)
            {
                case "valve": stand = new Vector3(2.2f, -0.05f, -7.35f); look = new Vector3(2.2f, 0.95f, -6.7f); tap = look; drop = 0f; break;
                case "bath": stand = new Vector3(5.75f, 0f, -2.15f); look = new Vector3(6.4f, 0.8f, -1.25f); tap = new Vector3(6.42f, 0.72f, -1.25f); drop = 0.4f; break;
                case "clean": stand = new Vector3(5.75f, 0f, -2.62f); look = new Vector3(5.95f, 0.9f, -3.5f); tap = new Vector3(5.87f, 1.0f, -3.5f); drop = 0.15f; break;
                case "wash": stand = new Vector3(4.35f, 0f, -3.75f); look = new Vector3(4.26f, 0.6f, -4.6f); tap = look; drop = 0f; break;
                case "leak": stand = new Vector3(5.55f, 0f, -0.2f); look = ToiletAt + Vector3.up * 0.7f; tap = look; drop = 0f; break;
                default: stand = new Vector3(1.4f, 0f, 0.8f); look = new Vector3(1.38f, 0.95f, -0.15f); tap = new Vector3(1.38f, 1.13f, -0.12f); drop = 0.25f; break;
            }
        }

        public int DayNow => day; public float Litres => litres; public bool LeakOn => leakOn; public bool Reuse => reuse; public float Used => used; public float Wasted => wasted; public bool Dry => dry;
        int day, target = -1; float litres, used, wasted, poured, shownL, leakFix; bool leakOn, reuse, gave, dry, askedReuse, askedGive; readonly bool[] did = new bool[14]; readonly List<int> today = new List<int>();

        void ClearWeek() { day = 0; litres = shownL = used = wasted = poured = 0f; leakOn = reuse = gave = dry = askedReuse = askedGive = false; System.Array.Clear(did, 0, did.Length); PlayerPrefs.DeleteKey(WeekKey); }
        void SaveWeek() { PlayerPrefs.SetString(WeekKey, string.Join(";", day, Mathf.RoundToInt(litres), Mathf.RoundToInt(used), Mathf.RoundToInt(wasted), leakOn ? 1 : 0, reuse ? 1 : 0, gave ? 1 : 0, askedReuse ? 1 : 0, askedGive ? 1 : 0, leakFix > 0f ? 1 : 0)); PlayerPrefs.Save(); }
        void LoadWeek()
        {
            var s = PlayerPrefs.GetString(WeekKey, "").Split(';'); if (s.Length < 10) return; var v = new int[10]; for (int i = 0; i < 10; i++) if (!int.TryParse(s[i], out v[i])) return;
            day = Mathf.Clamp(v[0], 0, 7); litres = shownL = Mathf.Clamp(v[1], 0, Full); used = v[2]; wasted = v[3]; leakOn = v[4] == 1; reuse = v[5] == 1; gave = v[6] == 1; askedReuse = v[7] == 1; askedGive = v[8] == 1; leakFix = v[9]; for (int i = 0; i < Jobs.Length; i++) did[i] = Jobs[i].day < day;
        }

        void Take(float l) { l = Mathf.Min(l, litres); litres -= l; used += l; }

        void Week()
        {
            shownL = Mathf.MoveTowards(shownL, litres, Time.deltaTime * (day == 0 ? 700f : 260f)); target = -1;
            if (day == 0)
            {
                Place("valve", out var vs, out var vl, out _, out _); Vector3 at = O + vs; bool here = (player.position - at).sqrMagnitude < 1.7f; Ring(true, at, poured / 2.2f); target = 100;
                if (here && AmraInput.WorkHeld) { Work(O + vl); poured += Time.deltaTime; pouring = true; pourAt = at; if (poured >= 2.2f) { Release(); poured = 0f; litres = Full; Ding(880f); StartDay(1); } } else if (holding) Release(); return;
            }
            // the nearest job still open; the dripping toilet is there for whoever listens
            today.Clear(); float best = 1e9f; for (int i = 0; i < Jobs.Length; i++) if (Jobs[i].day == day && !did[i]) { today.Add(i); Place(Jobs[i].key, out var s, out _, out _, out _); float d = (O + s - player.position).sqrMagnitude; if (d < best) { best = d; target = i; } }
            if (today.Count == 0) { if (!Asked()) StartCoroutine(Night()); return; }
            if (leakOn) { Place("leak", out var ls, out var ll, out _, out _); if ((O + ls - player.position).sqrMagnitude < 1.2f && best > 0.8f) { target = 200; Ring(true, O + ls, leakFix / 2.5f); if (AmraInput.WorkHeld) { Work(O + ll, WorkAct.Hammer); leakFix += Time.deltaTime; if (leakFix >= 2.5f) { leakOn = false; leakFix = 1f; Release(); Ding(880f); Say(UI.T("وقف التسريب. نقطة صغيرة كانت بتضيّع " + LeakLoss + " لتر باليوم", "Leak stopped. That drip was losing " + LeakLoss + " litres a day")); SaveWeek(); } } else if (holding) Release(); return; } }
            Place(Jobs[target].key, out var stand, out var look, out var tap, out float drop); var j = Jobs[target]; bool close = best < 1.3f; Ring(true, O + stand, 0f);
            if (close && AmraInput.WorkHeld && !(poured > 0f && !holding))
            {
                Work(O + look); float l = j.rate * Time.deltaTime; if (poured + l > j.max) wasted += Mathf.Min(l, poured + l - j.max); poured += l; Take(l); Pour(true, tap, drop); if (j.key == "drink") jugAt.position = O + new Vector3(1.38f, SinkTop - 0.12f, -0.12f);
                if (litres <= 0f) { Release(); StartCoroutine(RanDry()); } else if (poured > j.max * 2f) Finish(j);
            }
            else if (holding) { Release(); if (poured >= j.min) Finish(j); else Say(UI.T("لسا ما بكفي، كمّل", "Not enough yet, carry on")); }
            else if (poured > 0f && !close) { }
        }

        void Finish(Job j)
        {
            Release(); did[target] = true; jugAt.position = O + new Vector3(1.02f, SinkTop, -0.06f); bool over = poured > j.max; int l = Mathf.RoundToInt(poured); poured = 0f; Ding(over ? 330f : 780f);
            Say(over ? UI.T(l + " لتر. راح " + Mathf.RoundToInt(l - j.max) + " لتر عالفاضي", l + " litres. " + Mathf.RoundToInt(l - j.max) + " litres were wasted") : UI.T("ممتاز: " + l + " لتر بتكفي", "Well done: " + l + " litres is enough"));
        }

        bool Asked()
        {
            if (day == 2 && !askedReuse) { askedReuse = true; Open(Panel.Reuse); return true; } if (day == 6 && !askedGive) { askedGive = true; Open(Panel.Neighbour); return true; } return false;
        }

        void StartDay(int d)
        {
            day = d; if (d == 3 && leakFix <= 0f) leakOn = true; SaveWeek(); string left = UI.T("باقي " + (8 - d) + (8 - d >= 3 ? " أيام" : " يوم") + " للدور", (8 - d) + " day(s) to the next turn"); Say(UI.T("اليوم " + d + ". ", "Day " + d + ". ") + (leakOn && d == 3 ? UI.T("في صوت تسريب من التواليت!", "Something is dripping in the toilet!") : d == 5 ? UI.T("إجوا ضيوف!", "Guests are here!") : left));
        }

        IEnumerator Night()
        {
            changing = true; pc.enabled = false; Ring(false, Vector3.zero, 0f); yield return new WaitForSeconds(0.9f); yield return Fade(1f, 0.5f); Take(Daily - (reuse ? ReuseSaves : 0f)); if (leakOn) { float l = Mathf.Min(LeakLoss, litres); wasted += l; Take(l); } shownL = litres;
            bool end = day >= 7; if (litres <= 0f) dry = true; yield return new WaitForSeconds(0.5f); if (!end && !dry) StartDay(day + 1); changing = false; if (end || dry) { fade = 0f; Open(Panel.Result); } else { pc.enabled = true; yield return Fade(0f, 0.6f); }
        }
        IEnumerator RanDry() { changing = true; dry = true; pc.enabled = false; Ding(220f, 0.35f, 0.7f); Say(UI.T("انقطعت المي!", "The tap has run dry!")); yield return new WaitForSeconds(2.2f); changing = false; Open(Panel.Result); }

        void Panels()
        {
            bool one = Time.time > panelT + 0.5f && AmraInput.LayerKeyPressed(0), two = Time.time > panelT + 0.5f && AmraInput.LayerKeyPressed(1);
            switch (panel)
            {
                case Panel.Week: if (Yes) { Shut(); Say(UI.T("المي إجت! افتح محبس البلدية عند الباب", "The water is on! Open the valve by the door")); } break;
                case Panel.Reuse: if (one || two) { reuse = one; Shut(); SaveWeek(); Ding(one ? 880f : 440f); } break;
                case Panel.Neighbour: if (one || two) { gave = one; if (one) Take(Give); Shut(); SaveWeek(); Ding(one ? 880f : 440f); } break;
                case Panel.Result: if (Yes) { Shut(); Save(Part.Pipe); PlayerPrefs.DeleteKey(WeekKey); Say(UI.T("روح على فتحة الماسورة بالشارع، قدام البيت", "Go to the pipe entry in the lane, in front of the house")); } else if (one) { ClearWeek(); Shut(); Open(Panel.Week); } break;
                case Panel.Pipe: if (Yes) { panel = Panel.None; StartCoroutine(EnterPipe()); } else if (AmraInput.LeaveBuildPressed) Shut(); break;
                case Panel.Build: if (Yes) { Shut(); Active = false; Ring(false, Vector3.zero, 0f); Tell(UI.T("مشروع المي جنوب البيت. امشِ لعنده واضغط C", "The water project is south of the house. Walk there and press C")); } break;
                case Panel.End: if (Yes) { Shut(); Active = false; Ring(false, Vector3.zero, 0f); } break;
            }
        }

        // ------------------------------------------------------------------ between the parts
        void PipeStart()
        {
            Vector3 at = O + HoleAt + new Vector3(0, 0, -1.3f); at.y = O.y - 0.1f; Ring(true, at, 0f); target = 300; if ((player.position - at).sqrMagnitude < 2.2f && AmraInput.WorkPressed) Open(Panel.Pipe);
        }

        /// <summary>The years pass over the street while the camera flies round it.</summary>
        IEnumerator Years()
        {
            cinema = true; caption = 0; pc.enabled = false; if (tpc) tpc.enabled = false; Ring(false, Vector3.zero, 0f); SetYear(2026f); const float D = 26f; Vector3 c = O + new Vector3(8f, 2.2f, -3f); fade = 1f; int light = sky ? sky.current : 0; if (sky) sky.Apply(0);       // by daylight, whatever the hour was
            for (float t = 0f; t < D; t += Time.deltaTime)
            {
                float k = t / D, y = 2026f + 24.9f * Mathf.Clamp01((t - 2f) / (D - 5.5f)), a = Mathf.Lerp(218f, 142f, Mathf.SmoothStep(0, 1, k)) * Mathf.Deg2Rad, r = Mathf.Lerp(29f, 22f, k); SetYear(y); fade = Mathf.Max(1f - t / 0.8f, (t - D + 0.7f) / 0.7f);
                cam.transform.position = c + new Vector3(Mathf.Sin(a) * r, Mathf.Lerp(12f, 8.5f, k), Mathf.Cos(a) * r); cam.transform.rotation = Quaternion.LookRotation(c - cam.transform.position); cam.fieldOfView = 52f; int cap = y < 2030f ? 0 : y < 2035f ? 1 : y < 2040f ? 2 : y < 2045f ? 3 : y < 2047.5f ? 4 : 5; if (cap != caption) { caption = cap; Ding(520f + 60f * cap); } yield return null;
            }
            SetYear(2051f); if (sky) sky.Apply(light); cam.fieldOfView = 60f; Save(Part.Home); Warp(O + new Vector3(5.85f, 0.05f, -9.6f), 0f); if (tpc) tpc.enabled = true; cinema = false; pc.enabled = true; Say(UI.T("2050. ادخل المطبخ وافتح الحنفية", "2050. Go to the kitchen and open the tap")); yield return Fade(0f, 0.6f);
        }
        int caption; float tapT;

        void LastTap()
        {
            Place("cook", out var stand, out var look, out var tap, out float drop); bool close = (O + stand - player.position).sqrMagnitude < 1.3f; Ring(true, O + stand, tapT / 2.5f); target = 400;
            if (close && AmraInput.WorkHeld) { Work(O + look); Pour(true, tap, drop); tapT += Time.deltaTime; if (tapT > 2.5f) { tapT = 0f; Release(); Save(Part.Done); Ding(990f, 0.3f, 0.5f); Open(Panel.End); } } else if (holding) Release();
        }
    }
}
