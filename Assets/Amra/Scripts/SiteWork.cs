using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>
    /// The player builds the block with their own hands. C near the site opens the job; every step (SitePlan) starts with hand work
    /// at marked points (hold E), then the crew and the machines carry that step through while the player walks around freely.
    /// Twenty-one stages from the first survey peg to the last palm. C pauses. The job is saved after every step.
    /// </summary>
    public class SiteWork : MonoBehaviour
    {
        public static SiteWork Instance { get; private set; }

        public Machine[] excavators, tippers, mixers;      // 2, 3, 3
        public Machine dozer, loader, backhoe, pump;
        public SiteWorker[] crew;
        public SitePieces pieces;
        public Transform hoistCar; public Transform[] climbers;      // hoist cage, mast-climbing work platforms on the facade
        public Material ringMaterial;
        public float raftY = -1.35f, groundY = 0.35f;
        public Vector4 building = new Vector4(34.5f, 82.5f, -83.5f, -45.5f);
        /// <summary>x of the hoist, z of the slab edge, z of its gate on the ground.</summary>
        public Vector3 hoistDoor = new Vector3(70.8f, -45.5f, -42.6f);

        public struct Job { public Vector4 area; public int level; public WorkAct act; public Vector3 look; }

        /// <summary>1 while the site is working, 0 when paused; everything on the site moves by this clock.</summary>
        public static float Rate => Instance ? Instance.rate : 0f;
        public bool Working { get; private set; }
        public bool Paused { get; private set; }
        /// <summary>The player left with X: the site stands exactly as it was, paused, until C.</summary>
        public bool Left { get; private set; }
        /// <summary>The player is on the job right now.</summary>
        public bool Active => Working && !Left;
        public float Progress { get; private set; }
        public SiteSolids Solids { get; private set; }
        public int StepIndex => step;
        public bool CrewTurn => crewTurn;
        public float StepProgress => q;
        public SitePlan.Step Now => SitePlan.Steps[Mathf.Min(step, SitePlan.Count - 1)];
        /// <summary>Where the crane sets its load down.</summary>
        public Vector3 CraneDrop { get { var s = Now; float x = s.level >= 0 ? Mathf.Lerp(s.work.x, s.work.y, crewTurn ? q : 0.2f) : 78f; return s.level >= 0 ? new Vector3(x, Slab(s.level) + 0.4f, -58f) : s.root == 1 ? new Vector3(Mathf.Lerp(44f, 78f, q), raftY, -60f) : new Vector3(80f, groundY, -39f); } }

        const string SaveKey = "amra.site.step"; const float HoldTime = 1.7f;
        ConstructionSite cs; Transform player; PlayerController pc; CharacterController cc; VehicleInteraction vi; EngineerMode eng; ThirdPersonCamera tpc; PlayerAvatar avatar; Camera cam;
        Terrain ground; float rate, fade, q, hold, doneT = -100f, clock, noteT = -100f, show; string note; int shownPhase = -1, step, mode = -1, target = -1; bool changing, crewTurn, needLift, canLift, holding, everDone, browsed; bool[] done;
        readonly List<Coroutine> jobs = new List<Coroutine>(); Machine[] all; Transform ring, arrow;
        float Dt => Time.deltaTime * rate;

        void Awake()
        {
            Instance = this; cs = GetComponent<ConstructionSite>(); pc = FindFirstObjectByType<PlayerController>(); vi = FindFirstObjectByType<VehicleInteraction>(); eng = FindFirstObjectByType<EngineerMode>(); tpc = FindFirstObjectByType<ThirdPersonCamera>(); cam = Camera.main;
            if (pc) { player = pc.transform; cc = pc.GetComponent<CharacterController>(); avatar = pc.GetComponentInChildren<PlayerAvatar>(); }
            var l = new List<Machine>(excavators); l.AddRange(tippers); l.AddRange(mixers); l.Add(dozer); l.Add(loader); l.Add(backhoe); l.Add(pump); all = l.ToArray(); MakeRing(); Solids = gameObject.AddComponent<SiteSolids>(); Solids.Init(this, player, all);
        }

        void OnDestroy() { RestoreGround(); if (Instance == this) Instance = null; }

        bool Near => player && new Vector2(player.position.x - cs.center.x, player.position.z - cs.center.z).magnitude < cs.triggerRadius;
        public bool PlayerNear => Near;
        /// <summary>The handover flight round the finished block: the other prompts stay off the picture.</summary>
        public static bool Showing => Instance && Instance.show > 0f;
        bool Free => !ConstructionSite.PanelOpen && !IntersectionMission.Active && !(eng && eng.Active) && !EraSwitch.Busy && !WaterStory.Busy;
        bool Foot => !(vi && vi.InVehicle);
        int Saved { get { int s = PlayerPrefs.GetInt(SaveKey, 0); return s > 0 && s < SitePlan.Count ? s : 0; } }

        void Update()
        {
            if (cs.phase != shownPhase && !changing) { if (Working) StopWork(); ShowPhase(); browsed = ConstructionSite.PanelOpen; }       // changed from the B panel or the Y key
            if (!Working && !changing && !browsed && !EraSwitch.Is2026 && PlayerPrefs.HasKey(SaveKey)) StartCoroutine(Begin(Saved, false, true));       // a started block stands as it was left
            if (show > 0f) return;
            if (Active && Free && !changing && !holding && AmraInput.LeaveBuildPressed) StartCoroutine(Leave());
            else if (Free && Near && Foot && AmraInput.BuildPressed && !changing && !holding)
            {
                if (WaterWork.Instance) WaterWork.Instance.Hold(); if (WaterStory.Instance) WaterStory.Instance.Hold(); if (!Working) StartCoroutine(Begin(Saved, true)); else if (Left) StartCoroutine(Return()); else Paused = !Paused;
            }
            else if (AmraInput.BuildPressed && Free && !changing && !holding && !WaterWork.Owns && !WaterStory.Owns)       // C did nothing here: say why
                Say(!Foot ? UI.T("انزل من السيارة (F) ثم اضغط C للبناء", "Get out of the car (F), then press C to build") : UI.T("اقترب من ورشة البناء ثم اضغط C", "Go closer to the building site, then press C"));
            rate = Mathf.MoveTowards(rate, Working && !Paused && !changing ? 1f : 0f, Time.deltaTime * 1.6f);
            if (!Working) { Ring(false, Vector3.zero, 0f); Solids.Close(false, building, 0f); return; }
            clock += Dt; HandWork(); Solids.Tick(step, crewTurn ? q : 0f); Guard();
            if (crewTurn && !changing && !Clearing())
            {
                q = Mathf.Clamp01(q + Dt / Now.dur);
                if (q >= 1f) { if (step + 1 >= SitePlan.Count) StartCoroutine(Finish()); else if (SitePlan.Mode(step + 1) != mode) StartCoroutine(Begin(step + 1, false)); else SetStep(step + 1); }
            }
            Progress = SitePlan.Progress(step, crewTurn ? q * 0.9f + 0.1f : 0f);
            pieces.Apply(step, crewTurn ? q : 0f, done);
            if (copy) { float d = DigAt(step, crewTurn ? q : 0f); if (d > dug) dug = d; Dig(dug); if (fill && step > SitePlan.Index("b.fill")) RestoreGround(); }
            MoveHoist(); KeepPlayerAbove();
        }

        // ------------------------------------------------------------------ nobody in the work area
        static readonly Vector4 Pit = new Vector4(31f, 86f, -87f, -40.5f); float clearT, warnT = -10f; bool clearing;
        bool Wide => step < SitePlan.Index("r.mat") || Now.key == "r.pour" || Now.key == "r.cure" || Now.key == "b.fill";
        Vector4 WorkArea => Wide ? Pit : new Vector4(building.x - 0.3f, building.y + 0.3f, building.z - 0.3f, Now.root == 2 ? -44.75f : building.w + 0.3f);
        /// <summary>Concrete steps: the whole crew stays outside.</summary>
        bool Wet => Now.key == "r.cure" || Pours(Now.key) && (!Now.key.EndsWith(".col") || crewTurn && q > 0.45f);

        /// <summary>While the crew builds, the area is shut and the player waits outside.</summary>
        void Guard()
        {
            bool shut = crewTurn && Now.root < 4 && step >= SitePlan.Index("d.a"); float tz = !shut ? 0f : Now.key == "d.a" || Now.key == "b.fill" ? Pit.w : Now.root == 2 ? -44.75f : 0f; Solids.Close(shut, WorkArea, tz); if (!shut || !player || !Foot || changing || Left) return;
            if (SiteSolids.In(WorkArea, player.position, 0.35f)) StartCoroutine(StepOut());
            else if (SiteSolids.In(WorkArea, player.position, 0.95f) && AmraInput.Move.sqrMagnitude > 0.1f && Time.time - warnT > 6f) { warnT = Time.time; Say(Wet ? UI.T("ممنوع الدخول وقت صب الخرسانة", "No entry while concrete is being poured") : UI.T("ممنوع الدخول، الفريق بيشتغل جوّا", "No entry, the crew is working inside")); }
        }

        IEnumerator StepOut()
        {
            changing = true; Release(); for (; fade < 1f; fade += Time.deltaTime / 0.35f) yield return null;
            fade = 1f; Vector3 at = new Vector3(Now.level > 0 ? 71.6f : Mathf.Clamp(player.position.x, 44f, 62f), 0f, -38.7f); at.y = Ground(at) + 0.1f; Warp(at, 180f); yield return new WaitForSeconds(0.2f); changing = false; warnT = Time.time;
            Say(UI.T("المنطقة مسكّرة وقت الشغل، بتفتح لما ييجي دورك", "The area is closed while the crew works. It opens on your turn")); for (; fade > 0f; fade -= Time.deltaTime / 0.45f) yield return null; fade = 0f;
        }

        /// <summary>The pour waits until everybody is out.</summary>
        bool Clearing()
        {
            clearing = false; if (q > 0f || !Wet) { clearT = 0f; return false; } var zone = WorkArea; bool any = false; foreach (var w in crew) if (w && w.isActiveAndEnabled && (w.Level > 0 || SiteSolids.In(zone, w.transform.position, 0.1f))) any = true;
            if (!any) { clearT = 0f; return false; } clearT += Dt; if (clearT > 16f) { for (int i = 0; i < crew.Length; i++) if (crew[i] && (crew[i].Level > 0 || SiteSolids.In(zone, crew[i].transform.position, 0.1f))) crew[i].Begin(i, this); clearT = 0f; return false; }
            return clearing = true;
        }

        // ------------------------------------------------------------------ steps
        void SetStep(int s)
        {
            bool stage = s != step && SitePlan.Steps[s].stage != SitePlan.Steps[step].stage; step = s; q = 0f; hold = 0f; crewTurn = false; done = new bool[Now.marks.Length]; PlayerPrefs.SetInt(SaveKey, s);
            if (stage) Say(UI.T("المرحلة " + (Now.stage + 1) + ": " + SitePlan.StageAr[Now.stage], "Stage " + (Now.stage + 1) + ": " + SitePlan.StageEn[Now.stage]));
            if (s == SitePlan.Index("la.clear") && PlayerLevel() > 0) StartCoroutine(Ride(0));
            foreach (var w in crew) if (w && w.isActiveAndEnabled) w.Hurry();
        }

        void Say(string s) { note = s; noteT = Time.time; }

        public void Hold() { if (!Active) return; Release(); Paused = Left = true; }

        IEnumerator Leave()
        {
            Release(); Paused = true; Left = true; Vector3 p = player.position; bool inside = Foot && p.x > 17f && p.x < 108f && p.z > -108f && p.z < -17f;
            if (inside)      // out through the gate, also from the pit or an upper storey
            {
                changing = true; for (; fade < 1f; fade += Time.deltaTime / 0.45f) yield return null;
                fade = 1f; Warp(new Vector3(32f, 0.4f, -13f), 0f); yield return new WaitForSeconds(0.2f); changing = false;
            }
            Say(UI.T("تقدمك محفوظ، وC بترجعك للبناء", "Progress saved. Press C here to carry on"));
            for (; fade > 0f; fade -= Time.deltaTime / 0.6f) yield return null;
            fade = 0f;
        }

        IEnumerator Return()
        {
            changing = true; for (; fade < 1f; fade += Time.deltaTime / 0.45f) yield return null;
            fade = 1f; MovePlayer(true); Left = false; Paused = false; yield return new WaitForSeconds(0.2f); changing = false;
            Say(UI.T("المرحلة " + (Now.stage + 1) + ": " + SitePlan.StageAr[Now.stage], "Stage " + (Now.stage + 1) + ": " + SitePlan.StageEn[Now.stage]));
            for (; fade > 0f; fade -= Time.deltaTime / 0.6f) yield return null;
            fade = 0f;
        }

        /// <summary>asLeft: put the site up as it was left, without the player starting work.</summary>
        IEnumerator Begin(int s, bool first, bool asLeft = false)
        {
            changing = true; Release();
            for (; !asLeft && fade < 1f; fade += Time.deltaTime / 0.45f) yield return null;
            if (!asLeft) fade = 1f; StopJobs(); RestoreGround(); step = s; SetStep(s); if (first) Say(UI.T("المرحلة " + (Now.stage + 1) + ": " + SitePlan.StageAr[Now.stage], "Stage " + (Now.stage + 1) + ": " + SitePlan.StageEn[Now.stage]));
            mode = SitePlan.Mode(s); Working = true; Paused = Left = asLeft; browsed = false; cs.SetPhase(mode == 5 ? 4 : Now.root, false); shownPhase = cs.phase; pieces.Refresh(); pieces.Apply(step, 0f, done);
            Arrange(); if (mode <= 1) StartDig(0, false); else if (mode == 3 && s <= SitePlan.Index("b.fill")) StartDig(2, true);
            StartJobs(); MovePlayer(first); yield return new WaitForSeconds(0.3f);
            changing = false; for (; fade > 0f; fade -= Time.deltaTime / 0.6f) yield return null;
            fade = 0f;
        }

        /// <summary>Handover: the camera flies round the finished building.</summary>
        IEnumerator Finish()
        {
            changing = true; Release(); PlayerPrefs.DeleteKey(SaveKey);
            for (; fade < 1f; fade += Time.deltaTime / 0.5f) yield return null;
            fade = 1f; StopWork(); everDone = true; Progress = 1f; cs.SetPhase(cs.phases.Length - 1, false); ShowPhase(); Warp(new Vector3(58.5f, groundY + 0.1f, -21f), 180f); yield return new WaitForSeconds(0.3f);
            changing = false; bool fly = Free && Foot && Near && tpc && cam; show = fly ? 14f : 0f; doneT = Time.time + show; if (fly) { tpc.enabled = false; pc.enabled = false; }
            float a = 62f;
            while (show > 0f)
            {
                show -= Time.deltaTime; fade = Mathf.Max(0f, fade - Time.deltaTime / 0.8f); a += Time.deltaTime * 6.5f; float r = a * Mathf.Deg2Rad, k = 1f - show / 14f; Vector3 c = new Vector3(58.5f, 13f, -64.5f), e = c + new Vector3(Mathf.Cos(r) * 62f, Mathf.Lerp(-6f, 24f, k * k * (3f - 2f * k)), Mathf.Sin(r) * 58f);
                cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(c - e)); if (AmraInput.WorkPressed || AmraInput.JumpPressed || !Free) show = 0f; yield return null;
            }
            show = 0f; if (fly) { tpc.enabled = true; pc.enabled = true; }
            for (; fade > 0f; fade -= Time.deltaTime / 0.8f) yield return null;
            fade = 0f;
        }

        void StopWork() { Release(); Working = false; Paused = false; Left = false; crewTurn = false; mode = -1; rate = 0f; StopJobs(); RestoreGround(); }
        void StopJobs() { foreach (var j in jobs) if (j != null) StopCoroutine(j); jobs.Clear(); foreach (var m in all) if (m) m.Stop(); slots.Clear(); }

        /// <summary>The site at rest, as chosen in the B panel or by the year.</summary>
        void ShowPhase()
        {
            shownPhase = cs.phase; step = Mathf.Min(ConstructionSite.StepOf(cs.phase), SitePlan.Count - 1); q = 0f; crewTurn = false; done = new bool[Now.marks.Length]; mode = cs.phase == 0 ? 1 : cs.phase + 1; if (cs.phase < 4) Arrange(); mode = -1;
        }

        // ------------------------------------------------------------------ the player's own work
        void Release() { hold = 0f; if (holding) { holding = false; if (pc && Foot) pc.enabled = true; } if (avatar) avatar.work = WorkAct.Idle; target = -1; canLift = false; }

        /// <summary>Which storey somebody stands on: 0 = ground (or the pit), k = top of slab k.</summary>
        int PlayerLevel() { float y = player.position.y; if (y < Slab(1) - 1.2f) return 0; int b = 1; for (int k = 2; k <= 8; k++) if (Mathf.Abs(y - Slab(k)) < Mathf.Abs(y - Slab(b))) b = k; return b; }
        public Vector3 MarkPos(int i) { Vector3 m = Now.marks[i]; m.y = m.y > 0.5f ? Slab(Mathf.RoundToInt(m.y)) : FloorAt(m, m.y < -0.5f ? -1 : 0); return m; }
        Vector3 Landing(int level) => new Vector3(hoistDoor.x, level <= 0 ? Ground(new Vector3(hoistDoor.x, 0, hoistDoor.z + 1.4f)) : Slab(level), level <= 0 ? hoistDoor.z + 1.4f : hoistDoor.y - 1.2f);
        bool HoistUp => step > SitePlan.Index("b.slab") && step < SitePlan.Index("la.clear");
        public bool NeedLift => needLift;

        void HandWork()
        {
            target = -1; needLift = canLift = false;
            if (!player || !Foot || changing || Paused || !Free) { if (holding) Release(); Ring(false, Vector3.zero, 0f); return; }
            Vector3 p = player.position; int lv = PlayerLevel(), want = lv; float best = 1e9f;
            if (!crewTurn) for (int i = 0; i < done.Length; i++) if (!done[i]) { Vector3 m = MarkPos(i); float d = new Vector2(m.x - p.x, m.z - p.z).magnitude; if (d < best) { best = d; target = i; } }
            if (target >= 0) want = Mathf.Max(0, Mathf.RoundToInt(Now.marks[target].y));
            needLift = target >= 0 && want != lv; Vector3 land = Landing(lv); bool atLift = HoistUp && new Vector2(land.x - p.x, land.z - p.z).magnitude < 1.7f;
            if (needLift || target < 0 || best > 1.9f) canLift = atLift && !Solids.Closed && (needLift || lv > 0);
            Vector3 at = needLift ? land : target >= 0 ? MarkPos(target) : Vector3.zero; bool here = target >= 0 && !needLift && best < 1.9f && Mathf.Abs(p.y - at.y) < 1.7f;
            Ring(target >= 0, at, hold / HoldTime);
            if (canLift && !here && AmraInput.WorkPressed) { StartCoroutine(Ride(needLift ? want : lv > 0 ? 0 : TopLevel())); return; }
            if (here && AmraInput.WorkHeld)
            {
                if (!holding) { holding = true; pc.enabled = false; }
                hold += Time.deltaTime; Vector3 look = Now.act == WorkAct.Point ? new Vector3(58.5f, at.y, -58f) : new Vector3(at.x, at.y, at.z - 3f), f = (Now.act == WorkAct.Point ? look : at + new Vector3(0, 0, -1.2f)) - p; f.y = 0f;
                if (f.sqrMagnitude > 0.01f) player.rotation = Quaternion.Slerp(player.rotation, Quaternion.LookRotation(f), 9f * Time.deltaTime);
                if (avatar) { avatar.work = Now.act; avatar.workLook = look; }
                if (hold >= HoldTime) { done[target] = true; Release(); if (System.Array.TrueForAll(done, x => x)) { crewTurn = true; q = 0f; Say(UI.T("أحسنت، الفريق بكمّل: ", "Well done, the crew takes over: ") + UI.T(Now.busyAr, Now.busyEn)); foreach (var w in crew) if (w) w.Hurry(); } }
            }
            else if (holding) Release();
        }

        int TopLevel() { for (int k = 8; k > 0; k--) if (step > SitePlan.Index("F" + k + ".pour")) return k; return 0; }

        IEnumerator Ride(int level)
        {
            changing = true; Release(); if (pc) pc.enabled = false; for (; fade < 1f; fade += Time.deltaTime / 0.35f) yield return null;
            fade = 1f; Warp(Landing(level) + Vector3.up * 0.08f, level > 0 ? 180f : 0f); yield return new WaitForSeconds(0.25f); if (pc) pc.enabled = true; changing = false;
            for (; fade > 0f; fade -= Time.deltaTime / 0.45f) yield return null; fade = 0f;
        }

        void Warp(Vector3 p, float yaw) { if (!player || !cc || !Foot) return; cc.enabled = false; player.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); if (tpc) tpc.SetTarget(player, tpc.distance, tpc.height, false); cc.enabled = true; }

        void MakeRing()
        {
            var g = new GameObject("WorkMark"); g.transform.SetParent(transform, false); ring = g.transform; var v = new List<Vector3>(); var t = new List<int>(); const int N = 48;
            for (int i = 0; i <= N; i++) { float a = i * 2f * Mathf.PI / N; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); v.Add(d * 0.62f); v.Add(d * 0.74f); if (i < N) { int b = i * 2; t.AddRange(new[] { b, b + 3, b + 1, b, b + 2, b + 3 }); } }
            var m = new Mesh { name = "WorkMark" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = ringMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; g.SetActive(false);

            // the gold arrow over the mark: seen from across the site
            var h = new GameObject("WorkArrow"); h.transform.SetParent(transform, false); arrow = h.transform; v.Clear(); t.Clear(); const int S = 20;
            void Cone(float y0, float r0, float y1, float r1) { int b = v.Count; for (int i = 0; i <= S; i++) { float a = i * 2f * Mathf.PI / S; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); v.Add(d * r0 + Vector3.up * y0); v.Add(d * r1 + Vector3.up * y1); if (i < S) { int k = b + i * 2; t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2, k, k + 3, k + 1, k, k + 2, k + 3 }); } } }
            Cone(0f, 0.01f, 0.5f, 0.32f); Cone(0.5f, 0.32f, 0.5f, 0.01f); Cone(0.5f, 0.12f, 1.05f, 0.12f); Cone(1.05f, 0.12f, 1.05f, 0.005f);
            var hm = new Mesh { name = "WorkArrow" }; hm.SetVertices(v); hm.SetTriangles(t, 0); hm.RecalculateBounds(); h.AddComponent<MeshFilter>().sharedMesh = hm; var hr = h.AddComponent<MeshRenderer>(); hr.sharedMaterial = ringMaterial; hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; h.SetActive(false);
        }
        void Ring(bool on, Vector3 p, float k) { if (!ring) return; if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on); if (on) { ring.position = p + Vector3.up * 0.06f; float s = Mathf.Lerp(1f, 0.55f, k) * (1f + 0.05f * Mathf.Sin(Time.time * 3f)); ring.localScale = new Vector3(s, 1f, s); }
            if (!arrow) return; bool far = on && player && (p - player.position).sqrMagnitude > 4f; if (arrow.gameObject.activeSelf != far) arrow.gameObject.SetActive(far);
            if (far) { float z = Mathf.Clamp((p - player.position).magnitude / 11f, 1f, 4f); arrow.localScale = Vector3.one * z; arrow.position = p + Vector3.up * (1.9f + 0.15f * z * Mathf.Sin(Time.time * 3f)); arrow.rotation = Quaternion.Euler(0f, Time.time * 50f, 0f); } }

        void MoveHoist()
        {
            if (hoistCar && hoistCar.gameObject.activeInHierarchy) { int top = Mathf.Max(1, Mathf.Min(8, Now.stage - 6)); float t = Mathf.Repeat(clock / 26f, 1f), h = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.12f) / 0.33f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.6f) / 0.33f))); var l = hoistCar.localPosition; l.y = Mathf.Lerp(groundY, Slab(top), h); hoistCar.localPosition = l; }
            if (climbers == null) return; int a = SitePlan.Index("w.a"); float up = 0f; if (step >= a) { up = Now.key == "w.a" || Now.key == "st.a" || Now.key == "wi.a" ? q * 0.5f : Now.key == "w.b" || Now.key == "st.b" || Now.key == "wi.b" ? 0.5f + q * 0.5f : Now.key == "ro.crown" ? 1f : 0.15f; if (!crewTurn) up = Now.key.EndsWith(".b") ? 0.5f : Mathf.Max(0.05f, up); }
            foreach (var c in climbers) if (c) { var l = c.localPosition; l.y = Mathf.MoveTowards(l.y, Mathf.Lerp(Slab(1) - 0.6f, Slab(8) - 1.6f, up), Dt * 0.9f); c.localPosition = l; }
        }

        // ------------------------------------------------------------------ who does what
        static bool Pours(string k) => k == "r.blind" || k == "r.pour" || k == "b.slab" || k.EndsWith(".col") || k.EndsWith(".pour");
        bool ConcreteOn => Working && crewTurn && Pours(Now.key);

        /// <summary>The work of one person right now.</summary>
        public Job JobFor(SiteWorker.Role role, int i, bool full)
        {
            var s = Now; Vector4 a = s.work; int lv = s.level; if (lv == 0 && s.root < 2) lv = -1; float k = crewTurn ? q : 0.12f;
            if (s.front) { float x = Mathf.Lerp(a.x, a.y, k), w = 5f; a.x = Mathf.Max(a.x, x - w); a.y = Mathf.Min(a.y, x + w); if (a.y - a.x < 2f) a.x = a.y - 2f; }
            if (lv >= 0 && s.root >= 2 && a.w < -44f) { a.z = Mathf.Max(a.z, -60f); a.w = Mathf.Min(a.w, -46.6f); }      // north bays, clear of the lift cores
            Vector3 mid = new Vector3((a.x + a.y) / 2f, 0, (a.z + a.w) / 2f), look = lv >= 0 ? new Vector3(mid.x, 0, mid.z - 1.5f) : new Vector3(mid.x, 0, a.w > -46f ? -60f : mid.z); Job J(Vector4 r, int l, WorkAct t, Vector3 v) => new Job { area = r, level = l, act = t, look = v };
            bool boss = role == SiteWorker.Role.Engineer || role == SiteWorker.Role.Surveyor, office = role == SiteWorker.Role.Engineer && (i % 2 == 0) == (Mathf.Repeat(clock + i * 13f, 90f) < 45f);
            if (s.root < 4 && role != SiteWorker.Role.Signal && !office && (Wet || s.key.StartsWith("d.") || boss && s.stage > 0 && (crewTurn || lv > 0)))      // concrete: everybody out; engineers follow the work from outside
            {
                int g = s.root >= 2 ? 0 : -1; Vector3 at = new Vector3(58f, 2f, -56f); if (role == SiteWorker.Role.Carrier) return J(full ? new Vector4(56f, 66f, -39.9f, -38.4f) : new Vector4(78.5f, 82f, -40.2f, -39.2f), g, full ? WorkAct.Carry : WorkAct.Idle, full ? at : new Vector3(80f, 0, -37f));
                return J(new Vector4(43f, 66.5f, -39.9f, -38.4f), g, boss ? WorkAct.Inspect : i % 3 == 0 ? WorkAct.Point : WorkAct.Idle, at);
            }
            switch (role)
            {
                case SiteWorker.Role.Carrier:
                    if (full) return J(a, lv, WorkAct.Carry, look);
                    return lv > 0 ? J(new Vector4(72.4f, 75.5f, -48.2f, -46.8f), lv, WorkAct.Idle, look) : J(new Vector4(78.5f, 82f, -40.2f, -39.2f), s.root >= 2 ? 0 : -1, WorkAct.Idle, new Vector3(80f, 0, -37f));
                case SiteWorker.Role.Surveyor:
                    if (s.stage <= 2) return J(new Vector4(36.2f, 37.6f, -37.4f, -36.7f), -1, WorkAct.Inspect, new Vector3(37f, 0, -60f)); return J(a, lv, WorkAct.Inspect, look);
                case SiteWorker.Role.Signal:
                    if (i % 2 == 0) return s.root == 4 ? J(new Vector4(80f, 84f, -38f, -36f), 0, WorkAct.Point, new Vector3(60, 0, -40)) : J(new Vector4(83.6f, 85.6f, -24.6f, -23.8f), -1, WorkAct.Point, new Vector3(88, 0, -31));
                    if (s.root == 1 || Pours(s.key)) return J(new Vector4(50f, 52.4f, -38.8f, -38.1f), s.root >= 2 ? 0 : -1, WorkAct.Point, new Vector3(55, 0, -35.5f)); return J(new Vector4(75.5f, 77.5f, -39.9f, -38.9f), s.root >= 2 ? 0 : -1, WorkAct.Point, new Vector3(82, 8, -56));
                case SiteWorker.Role.Engineer:
                    if (office && s.root < 4) return J(new Vector4(41f + i, 42.2f + i, -24.2f, -23.4f), -1, i % 2 == 0 ? WorkAct.Point : WorkAct.Inspect, new Vector3(56, 0, -50));
                    return J(new Vector4(Mathf.Lerp(a.x, a.y, 0.15f), Mathf.Lerp(a.x, a.y, 0.85f), a.z, a.w), lv, WorkAct.Inspect, look);
                default: return J(a, lv, s.act, look);
            }
        }

        /// <summary>Floor under a person: the soil, the raft or a slab.</summary>
        public float FloorAt(Vector3 p, int level)
        {
            if (level > 0) return Slab(level); bool inside = p.x > building.x - 0.3f && p.x < building.y + 0.3f && p.z > building.z - 0.3f && p.z < building.w + 0.3f; float g = Ground(p); if (!inside || !Working) return g; var s = Now;
            if (s.root == 1) { int top = SitePlan.Index("r.top"); return Mathf.Max(g, step < SitePlan.Index("r.mat") ? -2.55f : step <= top ? -2.38f : raftY); }
            if (s.root == 2 && step <= SitePlan.Index("b.slab")) { float x = building.x + (step == SitePlan.Index("b.slab") ? Mathf.Clamp01(q / 0.86f) : 0f) * (building.y - building.x); return p.x < x ? groundY : Mathf.Max(g, raftY); }
            return s.root >= 2 ? Mathf.Max(g, groundY) : g;
        }

        /// <summary>Keeps people out of the concrete columns.</summary>
        public Vector3 RoundColumns(Vector3 p)
        {
            if (p.x < building.x || p.x > building.y || p.z < building.z || p.z > building.w) return p; float cx = building.x + 0.3f + Mathf.Round((p.x - building.x - 0.3f) / 7.9f) * 7.9f, cz = building.z + 0.3f + Mathf.Round((p.z - building.z - 0.3f) / 7.48f) * 7.48f; Vector3 d = new Vector3(p.x - cx, 0, p.z - cz);
            if (Mathf.Abs(d.x) < 0.6f && Mathf.Abs(d.z) < 0.6f) { if (Mathf.Abs(d.x) > Mathf.Abs(d.z)) p.x = cx + Mathf.Sign(d.x) * 0.6f; else p.z = cz + (d.z >= 0 ? 0.6f : -0.6f); }
            return p;
        }

        /// <summary>People wait while a machine passes in front of them.</summary>
        public bool MachineAhead(Vector3 p, Vector3 dir)
        {
            foreach (var m in all)
            {
                if (!m.gameObject.activeInHierarchy) continue; Vector3 d = m.transform.position - p; if (Mathf.Abs(d.y) > 3f || d.sqrMagnitude > 200f) continue; d.y = 0f; Vector3 f = m.transform.forward, r = m.transform.right; Vector3 n = p + dir * 1.6f - m.transform.position; float near = m.Speed > 0.3f ? 3.5f : 0.6f;
                if (Mathf.Abs(Vector3.Dot(n, f)) < m.length * 0.5f + near && Mathf.Abs(Vector3.Dot(n, r)) < 2.1f && Vector3.Dot(d, dir) > 0f) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ machines
        /// <summary>Stands every machine and person at its place for the present mode.</summary>
        void Arrange()
        {
            var root = cs.phases[cs.phase].root; var t = root ? root.transform.Find("Ground") : null; ground = t ? t.GetComponent<Terrain>() : null; int p = mode;
            foreach (var m in all) { m.Init(); m.swingT = 0; m.boomT = 0; m.stickT = 0; m.bucketT = 0; m.armT = 0; m.shovelT = 0; m.bladeT = 0; m.bedT = 0; m.rearT = 0; m.load = 0; m.bucketFill = 0; m.drumSpeed = 0; }
            void P(Machine m, float x, float z, float yaw) => m.Place(new Vector3(x, 0, z), yaw);
            foreach (var m in all) m.gameObject.SetActive(p < 5 || m == loader); if (p == 5) { transform.Find("SiteMachines").gameObject.SetActive(true); P(loader, 92, -33, 270); }
            pump.gameObject.SetActive(p == 2); for (int i = 0; i < mixers.Length; i++) mixers[i].gameObject.SetActive(p == 2 || (p == 3 && i < 2));
            if (p == 0)
            {
                P(excavators[0], 46, -33.5f, 90); P(excavators[1], 59, -33.5f, 90); P(tippers[0], 73, -33.5f, 270); P(tippers[2], 104.5f, -80, 0); P(tippers[1], 25, -58, 0); P(dozer, 63, -90.6f, 90); P(backhoe, 38, -90.6f, 90); P(loader, 96.5f, -91.5f, 90);
            }
            else if (p == 1)
            {
                P(excavators[0], 66, -53.6f, 270); P(excavators[1], 44, -53.6f, 270); P(tippers[0], 63.3f, -60, 270); P(tippers[1], 41.3f, -60, 270); P(tippers[2], 66, -28, 270);
                P(dozer, 66, -80, 90); P(loader, 38, -78, 90); P(backhoe, 34, -93, 90);
            }
            else if (p < 5)
            {
                P(excavators[0], 97, -50, 180); P(excavators[1], 100, -60, 90); P(tippers[0], 91, -50.7f, 180); P(dozer, 63, p == 2 ? -92.4f : -90.6f, 90); P(backhoe, 38, p == 2 ? -92.4f : -90.6f, 90); P(loader, 96.5f, -91.5f, 90);
                if (p == 2) { P(tippers[1], 104.5f, -80, 0); tippers[2].gameObject.SetActive(false); } else { P(tippers[1], 25, -58, 0); P(tippers[2], 62, -95.4f, 270); }
                P(pump, 64, -35.5f, 90); P(mixers[0], 54.6f, -35.5f, 270); P(mixers[1], 74, -30.6f, 270); P(mixers[2], 52, -26f, 90);
            }
            foreach (var m in all) if (m.gameObject.activeSelf) m.Pose(0.01f, true);
            for (int i = 0; i < crew.Length; i++) if (crew[i]) crew[i].Begin(i, this);
        }

        void StartJobs()
        {
            void J(IEnumerator e) => jobs.Add(StartCoroutine(e)); int p = mode;
            if (p == 0) { J(Push(dozer, 61f, 78f)); J(Scoop(backhoe, 9f, 11f)); J(Scoop(loader, 5f, 4f)); J(Ring(tippers[1], false)); }
            else if (p == 1)
            {
                J(Excavate(excavators[0], 0, 180f, 20f, 40f)); J(Excavate(excavators[1], 1, 180f, -10f, 35f));
                for (int i = 0; i < 3; i++) J(HaulPit(tippers[i], i));
                J(Push(dozer, 62f, 84f)); J(Scoop(loader, 11f, 5f)); J(Scoop(backhoe, 9f, 11f));
            }
            else if (p < 5)
            {
                J(Excavate(excavators[0], 0, 270f, 20f, 25f)); J(Excavate(excavators[1], -1, 180f, 60f, 20f)); J(HaulYard(tippers[0]));
                J(Push(dozer, 61f, 78f)); J(Scoop(backhoe, 9f, 11f)); J(Scoop(loader, 5f, 4f));
                if (p == 2) J(PourSweep());
                if (p == 2 || p == 3) for (int i = 0; i < (p == 2 ? 3 : 2); i++) J(Concrete(mixers[i], i));
                if (p >= 3) { J(Ring(tippers[1], false)); J(Ring(tippers[2], true)); }
            }
            else J(Paving(loader));
        }

        /// <summary>Landscaping: the loader brings bedding sand along the front.</summary>
        IEnumerator Paving(Machine m)
        {
            m.armT = -16f; m.bucketFill = 1f; int arcade = SitePlan.Index("la.arcade");
            while (step < arcade || (step == arcade && !(crewTurn && q > 0.55f)))
            {
                yield return Go(m, 4.5f, false, 80, -33.4f, 66, -33.2f); m.armT = -30f; yield return W(1f); m.shovelT = 42f; yield return W(0.5f); m.Spill(26); m.bucketFill = 0f; yield return W(0.9f); m.shovelT = 0f; m.armT = -10f;
                yield return Go(m, 4f, true, 80, -33.4f, 94, -33f); m.armT = 0f; m.shovelT = -30f; yield return W(1f); m.bucketFill = 1f; m.Dust(8); m.armT = -16f; yield return W(1f);
            }
            m.shovelT = 0f; yield return Go(m, 6f, false, 86, -33.2f, 82.6f, -32, 81.5f, -29, 81.7f, -26.4f, 84, -24.7f, 100.5f, -24.6f);      // off the plaza before the lawns are laid
        }

        // ------------------------------------------------------------------ jobs
        IEnumerator W(float s) { while (s > 0f) { s -= Dt; yield return null; } }
        IEnumerator Go(Machine m, float v, bool back, params float[] xz)
        {
            var p = new Vector3[xz.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector3(xz[2 * i], 0, xz[2 * i + 1]);
            m.Drive(v, back, p); while (m.Driving) yield return null;
        }

        class Slot { public Machine truck; }
        readonly Dictionary<int, Slot> slots = new Dictionary<int, Slot>();
        Slot At(int i) { if (!slots.TryGetValue(i, out var s)) slots[i] = s = new Slot(); return s; }

        /// <summary>Waits for a narrow spot and keeps it until Release.</summary>
        IEnumerator Claim(int i, Machine m) { var s = At(i); while (s.truck && s.truck != m) yield return null; s.truck = m; }
        void Release(int i, Machine m) { var s = At(i); if (s.truck == m) s.truck = null; }

        /// <summary>Dig, slew, load the truck (or cast aside), slew back. dumpDir is a compass direction.</summary>
        IEnumerator Excavate(Machine m, int slot, float dumpDir, float digDir, float spread)
        {
            int n = 0; yield return W(slot < 0 ? 1.5f : 0.3f);
            while (true)
            {
                float yaw = m.transform.eulerAngles.y, dig = Mathf.DeltaAngle(yaw, digDir + spread * Mathf.Sin(n * 2.4f));
                m.swingT = dig; m.boomT = -8f; m.stickT = -38f; m.bucketT = -20f; m.bucketFill = 0f; yield return W(n == 0 ? 0.8f : 1.5f);
                m.boomT = 9f; yield return W(0.9f);                                                   // teeth into the soil
                m.Dust(8); m.stickT = 8f; m.bucketT = 45f; m.boomT = 7f; yield return W(0.8f); m.bucketFill = 1f; m.Dust(6); m.bucketT = 72f; yield return W(0.5f);
                m.boomT = -26f; m.stickT = -28f; m.bucketT = 88f; yield return W(0.7f);
                var s = slot >= 0 ? At(slot) : null; float wait = 0f;
                while (s != null && s.truck == null && wait < 4f) { wait += Dt; yield return null; }          // hold the full bucket for the next truck
                bool onTruck = s != null && s.truck; m.swingT = Mathf.DeltaAngle(yaw, onTruck || slot < 0 ? dumpDir : dumpDir + 55f); m.stickT = -42f; yield return W(1.7f);
                if (!onTruck) { m.boomT = -14f; yield return W(0.4f); }
                m.bucketT = -8f; yield return W(0.35f); m.Spill(26); m.bucketFill = 0f;
                if (onTruck && s.truck) s.truck.load = Mathf.Min(1f, s.truck.load + 0.34f); yield return W(0.45f); if (onTruck) m.Dust(5); n++;
            }
        }

        IEnumerator Loaded(Machine m, int slot) { var s = At(slot); s.truck = m; while (m.load < 1f) yield return null; s.truck = null; yield return W(0.9f); }

        IEnumerator Tip(Machine m, float leaveX, float leaveZ)
        {
            m.bedT = 47f; yield return W(1.5f);
            for (int i = 0; i < 6; i++) { m.Spill(22); m.Dust(5); m.load = Mathf.Max(0f, m.load - 0.18f); yield return W(0.28f); }
            m.load = 0f; yield return Go(m, 2f, false, leaveX, leaveZ); m.bedT = 0f; yield return W(1.2f);
        }

        /// <summary>Phase 0: load in the pit, up the ramp, tip on the spoil heap, back down.</summary>
        IEnumerator HaulPit(Machine m, int i)
        {
            int slot = i % 2; if (i < 2) yield return Loaded(m, slot);
            while (true)
            {
                if (i < 2 || m.load > 0f)
                {
                    if (slot == 0) yield return Go(m, 8.5f, false, 56, -62.5f, 46, -65.4f, 34, -64.5f, 27.4f, -56, 26.4f, -44, 27, -35, 34, -34.8f, 50, -35.2f, 66, -35.5f);
                    else yield return Go(m, 8.5f, false, 33, -60.4f, 27.4f, -54, 26.4f, -44, 27, -35, 34, -34.8f, 50, -35.2f, 66, -35.5f);
                    yield return Claim(20, m); yield return Go(m, 7.5f, false, 76, -35.6f, 85, -35.2f, 89.4f, -31.6f, 85.5f, -28.2f, 80, -28f);
                    yield return Go(m, 3f, true, 88.6f, -28.6f); yield return Tip(m, 84f, -28.2f); yield return Go(m, 7f, false, 66, -28); Release(20, m);
                }
                yield return Go(m, 9.5f, false, 58, -27.8f, 46, -27.4f, 33, -26.6f, 23.6f, -32, 21.8f, -44, 22.4f, -59);
                // the free excavator gets the truck
                while (At(0).truck && At(1).truck) yield return null;
                slot = !At(1).truck && (At(0).truck || slot == 0) ? 1 : 0; At(slot).truck = null; m.load = 0.01f;
                if (slot == 1) yield return Go(m, 7f, false, 28, -69.5f, 40, -71, 50, -69.5f, 53.4f, -64.6f, 49, -60.3f, 41.3f, -60);
                else yield return Go(m, 7f, false, 28, -69.5f, 44, -71.4f, 64, -71, 73, -69, 76, -64, 71, -60.3f, 63.3f, -60);
                yield return Loaded(m, slot);
            }
        }

        /// <summary>Later phases: load beside the excavator, tip further down the yard, reverse back.</summary>
        IEnumerator HaulYard(Machine m)
        {
            while (true)
            {
                yield return Loaded(m, 0); yield return Go(m, 6f, false, 91, -64, 91.4f, -76, 95.6f, -83, 100.5f, -79, 101, -73);
                m.bedT = 47f; yield return W(1.4f); for (int i = 0; i < 6; i++) { m.Spill(22); m.Dust(4); m.load = Mathf.Max(0f, m.load - 0.18f); yield return W(0.26f); }
                m.load = 0f; m.bedT = 0f; yield return W(1.8f);
                yield return Go(m, 4.5f, true, 100.5f, -79, 95.6f, -83, 91.4f, -76, 91, -64, 91, -50.7f);
            }
        }

        /// <summary>Material trucks circling the building.</summary>
        IEnumerator Ring(Machine m, bool south)
        {
            if (south) m.load = 1f;
            while (true)
            {
                if (!south) { yield return Go(m, 9f, false, 25, -52, 25.2f, -45); yield return Claim(21, m); yield return Go(m, 8f, false, 25.6f, -41, 29, -31, 38, -26.4f, 47, -26.2f); Release(21, m); }
                if (!south) yield return Go(m, 9f, false, 60, -26, 78, -26.5f, 85.5f, -31, 87.6f, -42, 87.6f, -62, 87.4f, -80, 84.5f, -90, 77, -95.4f, 62, -95.4f);
                if (m.load > 0.5f) yield return Tip(m, 54f, -95.4f); else yield return W(2f);
                south = false; yield return Go(m, 9f, false, 42, -95.3f, 33, -92.5f, 28, -86, 25.4f, -76, 25, -58); m.load = 1f;
            }
        }

        /// <summary>Mixers take turns at the pump, then drive round the north lane.</summary>
        IEnumerator Concrete(Machine m, int i)
        {
            const int Dock = 10, Queue = 11; bool first = i == 0; m.drumSpeed = 55f; if (first) At(Dock).truck = m; if (i == 1) At(Queue).truck = m; if (i == 2) yield return W(1f);
            while (true)
            {
                if (!first)
                {
                    if (At(Queue).truck != m) { yield return Go(m, 7f, false, 64, -26f); yield return Claim(Queue, m); yield return Go(m, 7f, false, 80, -26, 87, -29.4f, 83.5f, -31.6f, 74, -30.6f); }
                    yield return Claim(Dock, m); yield return Go(m, 7f, false, 66, -30.5f, 52, -30.8f, 44, -34.4f, 40.5f, -35.5f); Release(Queue, m); yield return Go(m, 2.6f, true, 54.6f, -35.5f);
                }
                first = false; while (!ConcreteOn) yield return null; m.drumSpeed = -110f; yield return W(6.5f); m.drumSpeed = 25f;
                yield return Claim(21, m); yield return Go(m, 6f, false, 42, -35.5f, 35.2f, -32.6f, 35.4f, -27.6f, 43, -26, 53, -26); Release(21, m); Release(Dock, m); m.drumSpeed = 55f;
            }
        }

        /// <summary>The pump boom follows the edge of the fresh concrete.</summary>
        IEnumerator PourSweep()
        {
            Vector3 b = pump.transform.position; float rest = Mathf.Atan2(-5f, -26.5f) * Mathf.Rad2Deg;
            while (true) { float x = building.x + (ConcreteOn ? q : 0.4f) * (building.y - building.x) + Mathf.Sin(clock * 0.9f) * 1.5f; pump.swingT = Mathf.DeltaAngle(rest, Mathf.Atan2(Mathf.Clamp(x, 44f, 82f) - b.x, -26.5f) * Mathf.Rad2Deg); yield return null; }
        }

        IEnumerator Push(Machine m, float x0, float x1)
        {
            float z = m.transform.position.z; int n = 0;
            while (true)
            {
                m.bladeT = 1.5f; yield return W(0.6f); for (float a = 0; m && a < 1f; a = 1f) { m.Dust(6); yield return Go(m, 2.8f, false, x1, z + (n % 2 == 0 ? 0f : 0.9f)); }
                m.Dust(8); m.bladeT = -13f; yield return W(0.9f); yield return Go(m, 3.8f, true, x0, z); yield return W(0.3f); n++;
            }
        }

        /// <summary>Scoop ahead, back off with a raised bucket, tip on the windrow.</summary>
        IEnumerator Scoop(Machine m, float run, float step)
        {
            float x0 = m.transform.position.x, z = m.transform.position.z, off = 0f; m.armT = 0f; m.shovelT = 6f;
            while (true)
            {
                yield return Go(m, 3.4f, false, x0 + off + run, z); m.Dust(9); m.shovelT = -38f; m.bucketFill = 1f; yield return W(0.9f); m.armT = -16f; yield return W(0.7f);
                yield return Go(m, 3.2f, true, x0 + off + 1f, z); m.armT = -36f; yield return W(1.5f);
                yield return Go(m, 2.6f, false, x0 + off + run * 0.55f, z); m.shovelT = 42f; yield return W(0.5f); m.Spill(26); m.bucketFill = 0f; yield return W(0.8f); m.Dust(5);
                yield return Go(m, 2.8f, true, x0 + off + 0.5f, z); m.shovelT = 6f; m.armT = 0f; yield return W(1.5f); off = off > 0f ? 0f : step * 0.4f;
            }
        }

        // ------------------------------------------------------------------ driving help
        /// <summary>Is something in the way? 0 free, 1 a moving machine, 2 the player, 3 a machine standing at work.</summary>
        public int Blocked(Machine m, Vector3 dir)
        {
            Vector3 p = m.transform.position, side = new Vector3(dir.z, 0, -dir.x); float brake = m.Speed * m.Speed / 6.4f + m.Speed * 0.15f;   // real stopping distance
            if (player && pc && pc.enabled) { Vector3 d = player.position - p; float a = Vector3.Dot(d, dir); if (Mathf.Abs(d.y) < 3f && a > 0f && a < m.length * 0.5f + 3.5f + brake && Mathf.Abs(Vector3.Dot(d, side)) < 2f) return 2; }
            foreach (var o in all)
            {
                if (o == m || !o.gameObject.activeInHierarchy) continue; Vector3 d = o.transform.position - p; if (d.sqrMagnitude > 650f) continue; float a = Vector3.Dot(d, dir); if (a <= 0.5f) continue;
                Vector3 f = o.transform.forward, r = o.transform.right; float hl = o.length * 0.5f, along = Mathf.Abs(Vector3.Dot(f, dir)) * hl + Mathf.Abs(Vector3.Dot(r, dir)) * 1.35f, wide = Mathf.Abs(Vector3.Dot(f, side)) * hl + Mathf.Abs(Vector3.Dot(r, side)) * 1.35f;
                if (a - along < m.length * 0.5f + 1.2f + brake && Mathf.Abs(Vector3.Dot(d, side)) < wide + 1.3f) return o.Driving ? 1 : 3;
            }
            return 0;
        }

        /// <summary>Top of slab k (0 = ground slab).</summary>
        public float Slab(int k) => groundY + (k <= 0 ? 0f : 4.6f + (k - 1) * 3.4f);

        /// <summary>Height of the site's earth at a world point.</summary>
        public static float Ground(Vector3 p) => Instance && Instance.ground ? Instance.ground.SampleHeight(p) + Instance.ground.transform.position.y : Instance ? Instance.groundY : 0f;

        void KeepPlayerAbove()
        {
            if (!player || !cc || !cc.enabled || !ground || !Foot) return; Vector3 p = player.position, o = ground.transform.position; if (p.x < o.x || p.z < o.z || p.x > o.x + 93f || p.z > o.z + 93f) return;
            float feet = p.y + cc.center.y - cc.height * 0.5f, y = FloorAt(p, -1); if (feet < y - 0.15f && feet > y - 6f) { cc.enabled = false; player.position = new Vector3(p.x, p.y + y - feet + 0.05f, p.z); cc.enabled = true; }
        }

        /// <summary>When the ground changes nobody may end up inside a wall or outside the fence.</summary>
        void MovePlayer(bool first)
        {
            if (!player || !cc || !Foot) return; Vector3 p = player.position; bool outside = p.x < 17f || p.x > 108f || p.z < -108f || p.z > -17f; const float m = 3f;
            bool on = p.x > building.x - m - 3f && p.x < building.y + m + 3f && p.z > building.z - m - 3f && p.z < building.w + m + 3f;
            if (first && outside) { Vector3 at = Now.marks[0].y > 0.5f ? Landing(0) : Now.marks[0] + new Vector3(3f, 0, 5f); if (mode >= 2 && Now.marks[0].y <= 0.5f) at.z = Mathf.Max(at.z, -39f); at.y = Ground(at) + 0.1f; Warp(at, 180f); }
            else if (on && (mode >= 2 || first)) { Vector3 at = new Vector3(Mathf.Clamp(p.x, 40f, 78f), 0, -38.6f); at.y = Ground(at) + 0.1f; Warp(at, 180f); }
        }

        // ------------------------------------------------------------------ digging and filling
        TerrainData original, copy; float[,] target_, start; int bx0, bx1, bz0, bz1, chunk, digRoot; bool fill; float dug; const int CH = 10; Transform treads, stones;

        static float DigAt(int s, float q)
        {
            int a = SitePlan.Index("d.a"); if (SitePlan.Steps[s].root == 0) return s < a ? 0f : s == a ? q * 0.38f : s == a + 1 ? 0.38f + q * 0.24f : s == a + 2 ? 0.62f + q * 0.36f : 1f; int b = SitePlan.Index("b.fill"); return s < b ? 0f : s == b ? q * 1.02f : 1f;
        }

        /// <summary>The ground of a phase starts in its earlier shape and is worked towards the final one: cut (excavation) or filled (backfill).</summary>
        void StartDig(int rootIndex, bool filling)
        {
            if (!ground) return; fill = filling; digRoot = rootIndex; original = ground.terrainData; copy = Instantiate(original); copy.name = "Ground (working)"; ground.terrainData = copy; var tc = ground.GetComponent<TerrainCollider>(); if (tc) tc.terrainData = copy;
            int R = copy.heightmapResolution; target_ = copy.GetHeights(0, 0, R, R); start = (float[,])target_.Clone(); float cell = copy.size.x / (R - 1), H = copy.size.y, oy = ground.transform.position.y; Vector3 o = ground.transform.position;
            float[,] pit = null; if (fill) pit = cs.phases[1].root.transform.Find("Ground").GetComponent<Terrain>().terrainData.GetHeights(0, 0, R, R);
            bx0 = R; bz0 = R; bx1 = bz1 = 0;
            for (int j = 0; j < R; j++) for (int i = 0; i < R; i++)
                {
                    float x = o.x + i * cell, z = o.z + j * cell, h = target_[j, i] * H + oy; bool heap = x > 90f && z > -62f && h > groundY + 0.25f;
                    if (fill) { if (pit[j, i] < target_[j, i] - 0.08f / H && z > -94f && z < -30f && x < 93f) start[j, i] = pit[j, i]; else continue; }
                    else if (heap) start[j, i] = (groundY + 0.25f + (h - groundY - 0.25f) * 0.35f - oy) / H;
                    else if (h < groundY - 0.12f && z > -94f && z < -30f && x < 93f) start[j, i] = (groundY - 0.05f + (Mathf.PerlinNoise(x * 0.4f, z * 0.4f) - 0.5f) * 0.16f - oy) / H;
                    else continue;
                    bx0 = Mathf.Min(bx0, i); bx1 = Mathf.Max(bx1, i); bz0 = Mathf.Min(bz0, j); bz1 = Mathf.Max(bz1, j);
                }
            copy.SetHeights(0, 0, start); chunk = 0; dug = DigAt(step, 0f); var root = cs.phases[rootIndex].root.transform; treads = root.Find("Treads"); stones = root.Find("Stones"); if (treads) treads.gameObject.SetActive(false); if (stones) stones.gameObject.SetActive(false);
            if (dug > 0f) for (int i = 0; i < CH; i++) DigChunk(dug); foreach (var m in all) if (m.gameObject.activeSelf) m.Place(m.transform.position, m.transform.eulerAngles.y); for (int i = 0; i < crew.Length; i++) if (crew[i]) crew[i].Begin(i, this);
        }

        void Dig(float p) { if (copy && rate > 0.01f) DigChunk(p); }

        /// <summary>The cut sinks from east to west in a long gentle face, a strip at a time; the fill comes back from the west.</summary>
        void DigChunk(float p)
        {
            int R = copy.heightmapResolution, n = (bz1 - bz0) / CH + 1, z0 = bz0 + chunk * n, z1 = Mathf.Min(bz1, z0 + n - 1); chunk = (chunk + 1) % CH; if (z1 < z0) return;
            float cell = copy.size.x / (R - 1), H = copy.size.y; Vector3 o = ground.transform.position; var h = new float[z1 - z0 + 1, bx1 - bx0 + 1];
            for (int j = z0; j <= z1; j++) for (int i = bx0; i <= bx1; i++)
                {
                    float a = start[j, i], b = target_[j, i], v = a;
                    if (b < a)
                    {
                        float x = o.x + i * cell, z = o.z + j * cell; float w = p * 118f - (91f - x) + (Mathf.PerlinNoise(x * 0.16f, z * 0.16f) - 0.5f) * 12f, d = Mathf.Clamp01(w / 46f) * 3.4f;
                        float bite = d > 0.02f && d < 3.3f ? (Mathf.PerlinNoise(x * 0.9f + 40f, z * 0.9f) - 0.5f) * 0.28f : 0f; v = Mathf.Min(a, Mathf.Max(b, a - (d + bite * Mathf.Clamp01(d)) / H));
                    }
                    else if (b > a && fill)
                    {
                        float x = o.x + i * cell, z = o.z + j * cell, w = p * 105f - (x - 18f) + (Mathf.PerlinNoise(x * 0.2f, z * 0.2f) - 0.5f) * 10f, u = Mathf.Clamp01(w / 26f) * 3.6f; float lump = u > 0.05f && u < 3.4f ? (Mathf.PerlinNoise(x * 0.8f, z * 0.8f + 20f) - 0.5f) * 0.35f : 0f; v = Mathf.Max(a, Mathf.Min(b, a + (u + lump * Mathf.Clamp01(u)) / H));
                    }
                    else if (b > a) v = Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, p));
                    h[j - z0, i - bx0] = v;
                }
            copy.SetHeightsDelayLOD(bx0, z0, h); if (chunk == 0) copy.SyncHeightmap();
        }

        void RestoreGround()
        {
            if (!original) return; if (cs && cs.phases[digRoot].root) { var t = cs.phases[digRoot].root.transform.Find("Ground"); if (t) { t.GetComponent<Terrain>().terrainData = original; var tc = t.GetComponent<TerrainCollider>(); if (tc) tc.terrainData = original; } }
            if (treads) treads.gameObject.SetActive(true); if (stones) stones.gameObject.SetActive(true); if (copy) Destroy(copy); original = copy = null; target_ = start = null; dug = 0f;
        }

        // ------------------------------------------------------------------ UI
        void Marker(Vector3 w, string s, Color c, float VW, float VH, float size = 17f)
        {
            if (!cam) return; Vector3 v = cam.WorldToViewportPoint(w); if (v.z < 0f) { v.x = v.x < 0.5f ? 1f : 0f; v.y = 0.4f; } float tw = UI.Width(s, size, true) + 24f, x = Mathf.Clamp(v.x * VW, tw / 2f + 16f, VW - tw / 2f - 16f), y = Mathf.Clamp((1f - v.y) * VH, 224f, VH * 0.72f); var r = new Rect(x - tw / 2f, y - size * 2f, tw, size * 1.76f); UI.Fill(r, new Color(0f, 0f, 0f, 0.62f)); UI.Fill(new Rect(r.x, r.yMax, r.width, 3f), c); UI.Text(r, s, size, UI.White, true, UI.A.Center, true);
        }
        static string Dist(float m) => Mathf.RoundToInt(m) + UI.T(" م", " m");

        void OnGUI()
        {
            if (fade > 0f) { UI.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.02f, 0.025f, Mathf.SmoothStep(0f, 1f, fade))); }
            if (!Free || AmraHUD.CreditsOpen || !player) return; var bm = GUI.matrix; AmraHUD.BeginScaledGUI(); float VW = AmraHUD.VW, VH = AmraHUD.VH; float far = Vector3.Distance(player.position, cs.center);
            if (Near && Foot && !changing && !Active && Time.time > doneT + 6f)
                UI.Prompt("C", Left || Saved > 0 ? UI.T("كمّل بناء المبنى من المرحلة " + (SitePlan.Steps[Saved].stage + 1), "Carry on building from stage " + (SitePlan.Steps[Saved].stage + 1)) : UI.T("ابدأ بناء المبنى بإيدك من الصفر", "Build this block with your own hands"));
            if (!Active && !everDone && !Near && far < 1200f && !WaterStory.Owns && !WaterWork.Showing && !(WaterWork.Instance && WaterWork.Instance.Active)) Marker(cs.center + Vector3.up * 9f, UI.T("ورشة البناء  ", "Building site  ") + Dist(far), UI.Gold, VW, VH);
            if (Active && Foot && !changing)
            {
                if (target >= 0)
                {
                    Vector3 at = needLift ? Landing(PlayerLevel()) : MarkPos(target); float d = Vector3.Distance(at, player.position); int lv = Mathf.Max(0, Mathf.RoundToInt(Now.marks[target].y));
                    if (!Paused && d > 2.4f) Marker(at + Vector3.up * 1.5f, (needLift ? UI.T("المصعد  ", "Hoist  ") : UI.T("شغلك هون  ", "Your work  ")) + Dist(d), UI.Gold, VW, VH, 24f);
                    if (!needLift && !Paused && d < 2.3f) UI.Prompt("E", UI.T("اضغط مطولاً: ", "Hold: ") + UI.T(Now.ar, Now.en), hold / HoldTime);
                    else if (needLift && canLift) UI.Prompt("E", lv > 0 ? UI.T("اركب المصعد إلى الطابق " + lv, "Take the hoist to level " + lv) : UI.T("انزل بالمصعد إلى الأرض", "Take the hoist down"));
                }
                if (canLift && !needLift) UI.Prompt("E", PlayerLevel() > 0 ? UI.T("انزل بالمصعد إلى الأرض", "Take the hoist down") : UI.T("اصعد بالمصعد إلى أعلى طابق", "Take the hoist to the top"));
            }
            if (Active && far < 200f) DrawBoard(VW);
            if (Time.time - noteT < 4f) { float a = Mathf.Clamp01((4f - Time.time + noteT) / 0.6f) * Mathf.Clamp01((Time.time - noteT) / 0.25f), w = UI.Width(note, 26f, true) + 70f; var r = new Rect((VW - w) / 2f, 214f, w, 58f); UI.Fill(r, new Color(0f, 0f, 0f, 0.6f * a)); UI.Fill(new Rect(r.x, r.yMax - 3f, r.width, 3f), new Color(1f, 0.78f, 0.25f, a)); UI.Text(r, note, 26f, new Color(1, 1, 1, a), true, UI.A.Center, true); }
            if (!Working && (show > 0f || Time.time < doneT + 6f)) { string a = UI.T("اكتمل المبنى وتم التسليم", "The building is finished and handed over"), b = UI.T("بنيته من أول وتد حتى آخر نخلة", "Built from the first peg to the last palm"); float w = Mathf.Max(UI.Width(a, 32f, true), UI.Width(b, 19f)) + 90f; var r = new Rect((VW - w) / 2f, 40f, w, 104f); UI.Fill(r, new Color(0f, 0f, 0f, 0.6f)); UI.Text(new Rect(r.x, r.y + 8f, w, 50f), a, 32f, UI.Gold, true, UI.A.Center, true); UI.Text(new Rect(r.x, r.y + 60f, w, 32f), b, 19f, UI.Body, false, UI.A.Center, true); }
            GUI.matrix = bm;
        }

        void DrawBoard(float VW)
        {
            var s = Now; string a = UI.T("المرحلة ", "Stage ") + (s.stage + 1) + UI.T(" من ", " of ") + SitePlan.Stages + ": " + UI.T(SitePlan.StageAr[s.stage], SitePlan.StageEn[s.stage]); int n = 0; if (done != null) foreach (var d in done) if (d) n++;
            string b = Paused ? UI.T("العمل متوقف، C للمتابعة", "Paused, C to continue") : clearing ? UI.T("الفريق يخلي المنطقة قبل صب الخرسانة", "Everybody is leaving before the pour") : crewTurn ? UI.T("الفريق: " + s.busyAr, "Crew: " + s.busyEn) : UI.T("دورك: " + s.ar, "Your turn: " + s.en) + (done.Length > 1 ? "  (" + n + "/" + done.Length + ")" : "");
            string tip = Paused ? "" : !Foot ? UI.T("انزل من السيارة (F) لتكمّل الشغل", "Get out of the car (F) to carry on") : crewTurn ? UI.T("الفريق بيشتغل، تفرّج من برا المنطقة المسكّرة", "The crew is at work, watch from outside the closed area") : "";
            if (tip == "" && !Paused && target >= 0) { Vector3 at = needLift ? Landing(PlayerLevel()) : MarkPos(target); float d = new Vector2(at.x - player.position.x, at.z - player.position.z).magnitude; tip = d < 1.9f ? (needLift ? UI.T("اضغط E لركوب المصعد", "Press E to take the hoist") : UI.T("اضغط E مطولاً حتى يخلص الشريط", "Hold E until the bar is full")) : needLift ? UI.T("امشِ للمصعد عند السهم الذهبي (", "Walk to the hoist at the gold arrow (") + Dist(d) + ")" : UI.T("امشِ للسهم الذهبي (", "Walk to the gold arrow (") + Dist(d) + UI.T(") واضغط E مطولاً", ") and hold E"); }
            float w = Mathf.Max(600f, Mathf.Max(Mathf.Max(UI.Width(a, 22f, true) + 130f, UI.Width(tip, 20f, true) + 60f), UI.Width(b, 19f, true) + 60f)); var r = new Rect((VW - w) / 2f, 18f, w, 172f); UI.Fill(r, new Color(0f, 0f, 0f, 0.62f));
            UI.Text(UI.From(r, 20f, r.y + 8f, w - 130f, 32f), a, 22f, UI.White, true); UI.Text(UI.From(r, w - 100f, r.y + 8f, 80f, 32f), Mathf.FloorToInt(Progress * 100f) + "%", 22f, UI.Gold, true, UI.A.End);
            float seg = (w - 40f) / SitePlan.Stages; for (int i = 0; i < SitePlan.Stages; i++) { float k = i < s.stage ? 1f : i > s.stage ? 0f : StageFill(); UI.Fill(UI.From(r, 20f + i * seg + 1f, r.y + 46f, seg - 2f, 8f), new Color(1, 1, 1, 0.16f)); if (k > 0f) UI.Fill(UI.From(r, 20f + i * seg + 1f, r.y + 46f, (seg - 2f) * k, 8f), UI.Gold); }
            UI.Text(UI.From(r, 20f, r.y + 62f, w - 40f, 30f), b, 19f, crewTurn || Paused ? UI.Body : UI.Gold, true);
            UI.Fill(UI.From(r, 20f, r.y + 97f, w - 40f, 4f), new Color(1, 1, 1, 0.16f)); UI.Fill(UI.From(r, 20f, r.y + 97f, (w - 40f) * (crewTurn ? q : n / (float)Mathf.Max(1, done.Length)), 4f), crewTurn ? UI.Good : UI.Gold);
            UI.Text(UI.From(r, 20f, r.y + 106f, w - 40f, 32f), tip, 20f, UI.White, true); UI.Text(UI.From(r, 20f, r.y + 140f, w - 40f, 26f), UI.T("C لإيقاف العمل مؤقتاً، X للخروج من البناء، H لقائمة المفاتيح، والتقدم ينحفظ وحده", "C to pause, X to leave, H for the controls. Your progress is saved"), 15f, UI.Dim);
        }

        float StageFill() { float all = 0f, got = 0f; for (int i = 0; i < SitePlan.Count; i++) if (SitePlan.Steps[i].stage == Now.stage) { all += 1f; got += i < step ? 1f : i == step && crewTurn ? q : 0f; } return got / Mathf.Max(1f, all); }
    }
}
