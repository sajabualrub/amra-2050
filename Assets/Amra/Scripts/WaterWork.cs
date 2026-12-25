using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>
    /// The water project of Amra, on the open ground east of the city. C near it opens the job: twelve stages from the ground radar to the
    /// opening of the main valve, with hand work, small challenges, a crew, machines and a leak emergency. Saved after every step.
    /// WaterPlan holds the steps, WaterSite what is seen, WaterJobs what the machines do.
    /// </summary>
    public partial class WaterWork : MonoBehaviour
    {
        public static WaterWork Instance { get; private set; }
        public const string SaveKey = "amra.water.step", DoneKey = "amra.water.done"; const float HoldTime = 1.7f; const float H = WaterGround.H;
        public static readonly Vector3 Center = new Vector3(264f, H, 0f);

        public Material groundMat, soil, sand, concrete, fresh, steel, rebar, ply, yellow, orange, white, board, water, glass, solar, spray, mark, bluePipe;

        public bool Working { get; private set; }
        public bool Paused { get; private set; }
        public bool Left { get; private set; }
        public bool Active => Working && !Left;
        public bool CrewTurn => crewTurn;
        public int StepIndex => step;
        public float StepProgress => q;
        public float LeakX { get; private set; }
        /// <summary>How many whole stages are finished.</summary>
        public int StagesDone => finished || step >= WaterPlan.Count ? WaterPlan.Stages : Now.stage;
        public float TankLevel => tank;
        public int LitGate => lit;
        public int[] Cards => cards;
        public float Pressure => bar;
        public float Rate => rate;
        public WaterPlan.Step Now => WaterPlan.Steps[Mathf.Min(step, WaterPlan.Count - 1)];
        public bool Emergency => Now.key == "e.shut" || Now.key == "e.fix";
        public bool PlayerNear => player && In(new Vector4(WaterGround.X0 - 12f, WaterGround.X1 + 12f, WaterGround.Z0 - 12f, WaterGround.Z1 + 12f), player.position, 0f);
        /// <summary>The C key belongs to the water project here, not to the building site.</summary>
        public static bool Owns => Instance && (Instance.PlayerNear || Instance.show > 0f);
        public static bool Showing => Instance && (Instance.show > 0f || Instance.compare);
        public Vector3 Look { get { var l = Now.look; if (Emergency || Now.key == "e.find" && LeakX > 0f) l = new Vector2(LeakX, WaterGround.TrenchZ); return new Vector3(l.x, H + 0.6f, l.y); } }

        Transform player; PlayerController pc; CharacterController cc; VehicleInteraction vi; EngineerMode eng; ThirdPersonCamera tpc; PlayerAvatar avatar; Camera cam; AmraAtmosphere sky;
        int step, target = -1; float q, rate, fade, hold, clock, noteT = -100f, factT = -100f, show, loss = 45f, warnT; string note = ""; bool crewTurn, changing, holding, compare, finished; float compareT; bool[] done = new bool[0];
        // challenges
        float bar, steady, tank = 1f, storm, cardT, signal, beepT, gateT; int lit = -1, hits, picked, cardAt; int[] cards = { 0, 1, 2, 3 }; bool burst; float burstT;
        float Dt => Time.deltaTime * rate;

        bool Free => !ConstructionSite.PanelOpen && !IntersectionMission.Active && !(eng && eng.Active) && !EraSwitch.Busy && !SiteWork.Showing && !compare && !WaterStory.Busy;
        bool Foot => !(vi && vi.InVehicle);
        int Saved { get { int s = PlayerPrefs.GetInt(SaveKey, 0); return s > 0 && s < WaterPlan.Count ? s : 0; } }
        static bool In(Vector4 a, Vector3 p, float g) => p.x > a.x - g && p.x < a.y + g && p.z > a.z - g && p.z < a.w + g;
        public float Height(Vector3 p) => land ? land.At(p.x, p.z) : 0f;

        void Awake()
        {
            Instance = this; pc = FindFirstObjectByType<PlayerController>(); vi = FindFirstObjectByType<VehicleInteraction>(); eng = FindFirstObjectByType<EngineerMode>(); tpc = FindFirstObjectByType<ThirdPersonCamera>(); cam = Camera.main; sky = FindFirstObjectByType<AmraAtmosphere>();
            if (pc) { player = pc.transform; cc = pc.GetComponent<CharacterController>(); avatar = pc.GetComponentInChildren<PlayerAvatar>(); }
        }

        void Start()
        {
            BuildSite(); finished = PlayerPrefs.GetInt(DoneKey, 0) == 1; int s = Saved; step = finished && s == 0 ? WaterPlan.Count : s; done = new bool[Now.marks.Length]; loss = LossNow;
            if (s > 0) { Working = Paused = Left = true; Enter(s); } Show(); land.Refresh(true);
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        float LossNow { get { if (step >= WaterPlan.Count) return WaterPlan.Loss[WaterPlan.Stages - 1]; int s = Now.stage; return s > 0 ? WaterPlan.Loss[s - 1] : 45f; } }

        /// <summary>Another job starts: this one waits exactly as it stands.</summary>
        public void Hold() { if (!Active) return; Release(); Paused = Left = true; }

        void Update()
        {
            if (!player) return; bool near = PlayerNear; Crowd((near || show > 0f || (player.position - Center).sqrMagnitude < 170f * 170f) && Working);
            if (compare) { if (Time.time > compareT + 1.2f && (AmraInput.WorkPressed || AmraInput.JumpPressed)) compare = false; }
            else if (show <= 0f)
            {
                if (Active && Free && !changing && !holding && AmraInput.LeaveBuildPressed) { Hold(); Say(UI.T("تقدمك محفوظ، وC بترجعك لمشروع المياه", "Progress saved. Press C here to carry on")); }
                else if (near && Free && !changing && !holding && AmraInput.BuildPressed)
                {
                    if (!Foot) Say(UI.T("انزل من السيارة (F) ثم اضغط C للبدء", "Get out of the car (F), then press C to start"));
                    else if (!Working) StartCoroutine(Begin()); else if (Left) { if (SiteWork.Instance) SiteWork.Instance.Hold(); if (WaterStory.Instance) WaterStory.Instance.Hold(); Left = Paused = false; StageNote(); } else Paused = !Paused;
                }
            }
            rate = Mathf.MoveTowards(rate, Working && !Paused && !changing && !(Active && !near) ? 1f : 0f, Time.deltaTime * 1.6f); clock += Dt; loss = Mathf.MoveTowards(loss, LossNow, Time.deltaTime * 2.5f);
            if (Working) { HandWork(); Guard(); Emergencies(); if (crewTurn && !changing) { float k = JobProgress(); q = k >= 0f ? Mathf.Max(q, k) : Mathf.Clamp01(q + Dt / Mathf.Max(0.1f, Now.dur)); if (q >= 1f) Next(); } }
            else { Ring(false, Vector3.zero, 0f); Close(Vector4.zero); }
            Weather(); Show(); land.Refresh(false); AboveGround();
        }

        IEnumerator Begin()
        {
            if (SiteWork.Instance) SiteWork.Instance.Hold(); if (WaterStory.Instance) WaterStory.Instance.Hold(); changing = true; for (; fade < 1f; fade += Time.deltaTime / 0.45f) yield return null;
            fade = 1f; Working = true; Paused = Left = false; finished = false; PlayerPrefs.DeleteKey(DoneKey); step = 0; Enter(Saved); Show(); land.Refresh(true); Warp(new Vector3(252f, 0, 2f), 180f); yield return new WaitForSeconds(0.3f); changing = false; StageNote();
            for (; fade > 0f; fade -= Time.deltaTime / 0.6f) yield return null; fade = 0f;
        }

        void Next() { if (step + 1 >= WaterPlan.Count) StartCoroutine(Finish()); else SetStep(step + 1); }
        void StageNote() { Say(UI.T("المرحلة " + (Now.stage + 1) + ": " + WaterPlan.StageAr[Now.stage], "Stage " + (Now.stage + 1) + ": " + WaterPlan.StageEn[Now.stage])); factT = Time.time; }

        void SetStep(int s) { bool stage = WaterPlan.Steps[s].stage != Now.stage; Enter(s); PlayerPrefs.SetInt(SaveKey, s); PlayerPrefs.Save(); if (stage) { StageNote(); Ding(660f); } }

        void Enter(int s)
        {
            step = s; q = 0f; hold = 0f; crewTurn = false; target = -1; done = new bool[Now.marks.Length]; bar = steady = 0f; burst = false; lit = -1; hits = 0; picked = 0; cardAt = 0; cardT = 0f;
            if (Now.key[0] == 'e' && LeakX <= 0f) LeakX = Mathf.Round(Random.Range(249f, 290f)); if (Now.key == "e.find") tank = 1f;
            if (Now.game == WaterGame.Order) { for (int i = 0; i < 4; i++) cards[i] = i; do for (int i = 3; i > 0; i--) { int j = Random.Range(0, i + 1); (cards[i], cards[j]) = (cards[j], cards[i]); } while (cards[0] == 0); }
            StartJobs(); if (crew != null) foreach (var w in crew) w.Hurry();
        }

        void Complete() { Release(); Ding(880f); if (Now.dur <= 0f) { Next(); return; } crewTurn = true; q = 0f; if (Now.game == WaterGame.Order) factT = Time.time; StartJobs(); Say(UI.T("أحسنت، الفريق بكمّل: ", "Well done, the crew takes over: ") + UI.T(Now.busyAr, Now.busyEn)); foreach (var w in crew) w.Hurry(); }

        void Say(string s) { note = s; noteT = Time.time; }
        void Release() { hold = 0f; if (holding) { holding = false; if (pc && Foot) pc.enabled = true; } if (avatar) avatar.work = WorkAct.Idle; }
        void Warp(Vector3 p, float yaw) { if (!player || !cc || !Foot) return; p.y = Height(p) + 0.1f; cc.enabled = false; player.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); if (tpc) tpc.SetTarget(player, tpc.distance, tpc.height, false); cc.enabled = true; }
        void AboveGround() { if (!Foot || changing || !cc || !cc.enabled || !In(new Vector4(WaterGround.X0 + 1, WaterGround.X1 - 1, WaterGround.Z0 + 1, WaterGround.Z1 - 1), player.position, 0f)) return; if (player.position.y < Height(player.position) - 0.45f) Warp(player.position, player.eulerAngles.y); }

        // ------------------------------------------------------------------ the player's own work
        public Vector3 MarkPos(int i)
        {
            if (i < 0 || i >= Now.marks.Length) return Vector3.zero; var m = Now.marks[i]; var p = new Vector3(m.x, 0, m.y); if (m.x < 0f) p = new Vector3(LeakX, 0, WaterGround.TrenchZ + 2.1f); p.y = Height(p); return p;
        }

        void Work(Vector3 at)
        {
            if (!holding) { holding = true; pc.enabled = false; }
            Vector3 l = Now.act == WorkAct.Point ? Look : at.z > Now.look.y ? at + new Vector3(0, 0, -1.6f) : at + new Vector3(0, 0, 1.6f); if (Now.key[0] == 'u' && Now.key.EndsWith("solar")) l = at + new Vector3(1.6f, 0, 0); if (Now.key == "k.roof") l = new Vector3(284, H + 1, 24); Vector3 f = l - player.position; f.y = 0f;
            if (f.sqrMagnitude > 0.01f) player.rotation = Quaternion.Slerp(player.rotation, Quaternion.LookRotation(f), 9f * Time.deltaTime); if (avatar) { avatar.work = Now.act; avatar.workLook = l; }
        }

        void HandWork()
        {
            target = -1; if (!Active || !Foot || changing || Paused || !Free || !PlayerNear || crewTurn) { if (holding) Release(); Ring(false, Vector3.zero, 0f); return; }
            if (Now.game == WaterGame.Find) { Find(); return; }
            Vector3 p = player.position; float best = 1e9f; if (Now.game == WaterGame.Gates) Storm();
            for (int i = 0; i < done.Length; i++) { if (Now.game == WaterGame.Gates ? i != lit : done[i]) continue; Vector3 m = MarkPos(i); float d = new Vector2(m.x - p.x, m.z - p.z).magnitude; if (d < best) { best = d; target = i; } }
            Vector3 at = MarkPos(target); bool here = target >= 0 && best < 1.9f && Mathf.Abs(p.y - at.y) < 1.7f; float need = Now.game == WaterGame.Valve ? 4.5f : Now.game == WaterGame.Gates ? 0.5f : HoldTime; Ring(target >= 0, at, hold / need);
            if (Now.game == WaterGame.Gauge) { Gauge(here, at); return; }
            if (Now.game == WaterGame.Order) { if (here) Order(); return; }
            if (here && AmraInput.WorkHeld)
            {
                Work(at); hold += Time.deltaTime; if (hold < need) return;
                if (Now.game == WaterGame.Gates) { Release(); Ding(740f); hits++; lit = -1; gateT = 0f; if (hits >= Gates) Complete(); return; }
                done[target] = true; Release(); if (System.Array.TrueForAll(done, x => x)) Complete(); else Ding(740f);
            }
            else if (holding) Release();
        }

        /// <summary>Hold E to raise the pressure, let go to drop it: three steady seconds between 9 and 11 bar. Over 13.5 the seal gives.</summary>
        void Gauge(bool here, Vector3 at)
        {
            if (burst) { if (holding) Release(); bar = Mathf.MoveTowards(bar, 0f, Time.deltaTime * 6f); if (Time.time > burstT + 3f) burst = false; return; }
            bool on = here && AmraInput.WorkHeld; if (on) Work(at); else if (holding) Release(); bar = Mathf.Max(0f, bar + (on ? 2.6f : -1.1f) * Time.deltaTime); steady = bar > 9f && bar < 11f ? steady + Time.deltaTime : 0f;
            if (bar > 13.5f) { burst = true; burstT = Time.time; steady = 0f; Release(); Say(UI.T("الضغط زاد كثير وفتح الوصلة! جرّب مرة ثانية بهدوء", "Too much pressure, the joint gave! Try again gently")); }
            if (steady >= 3f) { done[0] = true; Complete(); }
        }

        /// <summary>Four filter cards: press their number, or E on the lit one, in the order the water meets them.</summary>
        void Order()
        {
            cardT += Time.deltaTime; if (cardT > 1.2f) { cardT = 0f; Skip(); } if (cards[cardAt] < picked) Skip(); int pick = -1; for (int i = 0; i < 4; i++) if (AmraInput.LayerKeyPressed(i)) pick = i; if (AmraInput.WorkPressed) pick = cardAt; if (pick < 0 || cards[pick] < picked) return;
            if (cards[pick] == picked) { picked++; Ding(600f + 90f * picked); if (picked >= 4) { done[0] = true; Complete(); } }
            else { picked = 0; Ding(180f); Say(UI.T("انسدّ الفلتر! فكّر: من الأكبر إلى الأصغر، والتعقيم آخر إشي", "It clogged! Think: from big to small, disinfection last")); }
        }
        void Skip() { for (int n = 0; n < 4; n++) { cardAt = (cardAt + 1) % 4; if (cards[cardAt] >= picked) return; } }

        /// <summary>The detector: louder and faster the closer to the leak.</summary>
        void Find()
        {
            Vector3 p = player.position; float d = new Vector2(p.x - LeakX, p.z - WaterGround.TrenchZ).magnitude; signal = Mathf.Clamp01(1f - d / 34f); signal *= signal; Ring(false, Vector3.zero, 0f); beepT -= Time.deltaTime;
            if (beepT <= 0f) { beepT = Mathf.Lerp(1.3f, 0.12f, signal); Ding(500f + 700f * signal, 0.12f, 0.07f); }
            if (!AmraInput.WorkHeld) { if (holding) Release(); return; }
            if (!holding) { holding = true; pc.enabled = false; } if (avatar) { avatar.work = WorkAct.Inspect; avatar.workLook = p + player.forward + Vector3.down; }
            hold += Time.deltaTime; if (hold < 1.2f) return; bool hit = d < 2.4f; Release(); if (hit) { Say(UI.T("لقيته! التسريب تحتك مباشرة", "Found it! The leak is right below")); Ding(990f); Next(); } else { Say(UI.T("مش هون، اتبع صوت الجهاز", "Not here, follow the sound of the detector")); Ding(180f); }
        }

        const int Gates = 6;
        /// <summary>One gate lights up; open it before the water passes.</summary>
        void Storm()
        {
            gateT -= Time.deltaTime; if (holding || gateT > 0f) return; bool missed = lit >= 0; int l; do l = Random.Range(0, 3); while (l == lit); lit = l; gateT = 9f; if (missed) Say(UI.T("راحت دفعة مياه! الحق البوابة المضيئة", "That surge got away! Run to the lit gate"));
        }

        void Emergencies()
        {
            bool leak = LeakOn; if (leak && !Paused && Active && PlayerNear) tank -= Time.deltaTime / 150f; else if (!leak) tank = Mathf.MoveTowards(tank, 1f, Dt / 12f);
            if (tank <= 0f) { tank = 1f; if (step != WaterPlan.Index("e.find")) SetStep(WaterPlan.Index("e.find")); LeakX = Mathf.Round(Random.Range(249f, 290f)); Say(UI.T("الخزان فضي! تعبّى من جديد، حاول أسرع", "The tank ran dry! It is full again, be quicker")); }
        }
        public bool LeakOn => Now.key == "e.find" || Now.key == "e.shut" && !crewTurn;

        // ------------------------------------------------------------------ closed area
        public bool Shut(Vector3 p) => crewTurn && Now.zone != Vector4.zero && In(Now.zone, p, 0.25f);
        void Guard()
        {
            bool shut = crewTurn && Now.zone != Vector4.zero; Close(shut ? Now.zone : Vector4.zero); if (!shut || !Foot || changing || !Active) return;
            if (In(Now.zone, player.position, 0.3f)) StartCoroutine(StepOut()); else if (In(Now.zone, player.position, 0.95f) && AmraInput.Move.sqrMagnitude > 0.1f && Time.time - warnT > 6f) { warnT = Time.time; Say(UI.T("ممنوع الدخول، الفريق بيشتغل جوّا", "No entry, the crew is working inside")); }
        }
        IEnumerator StepOut()
        {
            changing = true; Release(); for (; fade < 1f; fade += Time.deltaTime / 0.35f) yield return null; fade = 1f; var z = Now.zone; Warp(new Vector3(Mathf.Clamp(player.position.x, z.x + 3f, z.y - 3f), 0, z.w + 1.5f), 180f); yield return new WaitForSeconds(0.2f); changing = false; warnT = Time.time;
            for (; fade > 0f; fade -= Time.deltaTime / 0.45f) yield return null; fade = 0f;
        }

        // ------------------------------------------------------------------ the opening
        IEnumerator Finish()
        {
            changing = true; Release(); PlayerPrefs.DeleteKey(SaveKey); PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save(); for (; fade < 1f; fade += Time.deltaTime / 0.5f) yield return null;
            fade = 1f; StopJobs(); Working = Paused = Left = crewTurn = false; finished = true; step = WaterPlan.Count; q = 0f; bool fly = Foot && tpc && cam; const float T = 17f; show = fly ? T : 0f; if (fly) { tpc.enabled = false; pc.enabled = false; } changing = false;
            while (show > 0f)
            {
                show -= Time.deltaTime; fade = Mathf.Max(0f, fade - Time.deltaTime / 0.8f); float k = Mathf.SmoothStep(0f, 1f, 1f - show / T); Vector3 e = Vector3.Lerp(Vector3.Lerp(new Vector3(292, 24, -48), new Vector3(250, 70, -150), k), Vector3.Lerp(new Vector3(250, 70, -150), new Vector3(60, 190, -235), k), k), l = Vector3.Lerp(new Vector3(262, 2, 4), new Vector3(0, 0, 5), k);
                cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(l - e)); Pulse((T - show - 1.5f) * 48f); if (T - show > 2f && (AmraInput.WorkPressed || AmraInput.JumpPressed)) show = 0f; yield return null;
            }
            show = 0f; Pulse(-1f); if (fly) { tpc.enabled = true; pc.enabled = true; } compare = true; compareT = Time.time; for (; fade > 0f; fade -= Time.deltaTime / 0.8f) yield return null; fade = 0f;
        }
    }
}
