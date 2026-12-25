using System;
using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    public enum SignalPlan { FixedEqual, Webster, Adaptive, NoLeftTurns }

    [Serializable]
    public struct SimResults
    {
        public float avgDelay, avgDelayEW, avgDelayNS;
        public float throughputPerHour, idleCo2KgPerHour, avgCycle;
        public int maxQueue, vehicles, completed;
        public string los;
    }

    /// <summary>
    /// Microscopic traffic simulation of the central signalised intersection.
    /// Cars follow the Intelligent Driver Model (IDM); arrivals are random (Poisson) but seeded,
    /// so every signal plan is tested against exactly the same traffic.
    /// Approaches: 0 = from South (northbound), 1 = from West, 2 = from North, 3 = from East.
    /// Lanes per approach: 0 = inner (left turn), 1-2 = through. Right-hand traffic.
    /// </summary>
    public class TrafficSim : MonoBehaviour
    {
        [Header("Geometry (metres)")]
        public Vector3 center = Vector3.zero;
        public float spawnDist = 105f, stopDist = 17f, boxHalf = 11f, roadY = 0.1f;
        public float[] laneOffsets = { 2.67f, 6f, 9.33f };

        [Header("Peak-hour demand (veh/h per approach)")]
        public float ewThrough = 1250f, ewLeft = 250f, nsThrough = 550f, nsLeft = 150f;

        [Header("Intelligent Driver Model")]
        public float v0 = 13.9f, v0Turn = 9f, aMax = 1.5f, bComf = 2f, minGap = 2.5f, timeHeadway = 1.4f, carLength = 4.5f;

        [Header("Signals (seconds)")]
        public float amber = 3f, allRed = 2f, fixedGreen = 25f, minGreen = 7f, maxGreen = 45f, detectorLength = 30f;
        [Tooltip("Measured discharge rate of the IDM queue at the stop line (veh/h/lane)")]
        public float saturationFlow = 1650f;
        public float turnSaturationFactor = 0.9f;
        [Tooltip("Adaptive plan: max green = Webster green x this factor")]
        public float adaptiveMaxFactor = 1.3f;
        [Tooltip("Extra travel time for a left-turner rerouted around the block (s)")]
        public float detourPenalty = 90f;
        public bool idleCycle = true;

        [Header("Visuals")]
        public Material[] carMaterials;
        public Material cabinMaterial, lampOff, lampRed, lampAmber, lampGreen;
        [Tooltip("Detailed car prefabs (CarVisual + LODGroup). Used before carMeshes when set.")]
        public GameObject[] carPrefabs;
        [Tooltip("Generated car meshes (CarModelBuilder, sub-meshes by CarSlot). Empty = simple boxes.")]
        public Mesh[] carMeshes;
        [Tooltip("One material per CarSlot; slot 0 (paint) is replaced by a random carMaterials entry.")]
        public Material[] carSlotMaterials;
        public Transform signalRoot;
        public int poolSize = 240;

        public static readonly string[] ApproachNames = { "South", "West", "North", "East" };

        class Vehicle
        {
            public Lane lane;
            public float s, v, acc, arrival, stopped;
            public bool committed;
            public Transform view;
        }

        class Lane
        {
            public int approach, index;
            public bool left, detour;
            public float rate, v0, length, sStop;
            public Vector3[] pts;
            public float[] cum;
            public readonly List<Vehicle> cars = new List<Vehicle>();
            public readonly Queue<float> pending = new Queue<float>();
            public double nextArrival;
            public System.Random rng;
            public int Movement => approach * 2 + (left ? 1 : 0);
        }

        readonly List<Lane> lanes = new List<Lane>();
        readonly List<int[]> phases = new List<int[]>();
        readonly List<string> phaseNames = new List<string>();
        readonly List<float> greens = new List<float>();
        readonly List<float> maxGreens = new List<float>();
        readonly Stack<Transform> pool = new Stack<Transform>();
        readonly int[] queueNow = new int[4];
        Renderer[,,] lamps;
        Transform poolRoot;

        SignalPlan plan;
        int phase, stage, cyclesDone;
        float stageTimer, lastWrapTime;

        double sumDelay, sumDelayEW, sumDelayNS, sumStopped;
        int done, doneEW, doneNS, maxQueue;

        public bool Running { get; private set; }
        public float SimTime { get; private set; }
        public SignalPlan Plan => plan;
        public float Cycle { get; private set; }
        public int InNetwork { get; private set; }
        public string PhaseName => phases.Count == 0 ? "" : phaseNames[phase] + (stage == 0 ? " - green" : stage == 1 ? " - amber" : " - all red");
        public IReadOnlyList<float> Greens => greens;

        void Awake()
        {
            BuildPool();
            FindLamps();
            Configure(SignalPlan.FixedEqual);
        }

        void Update()
        {
            if (!Running && idleCycle) SignalStep(Time.deltaTime);
            UpdateLamps();
        }

        // ---------------------------------------------------------------- setup

        void BuildPool()
        {
            poolRoot = new GameObject("SimVehicles").transform;
            poolRoot.SetParent(transform, false);
            for (int i = 0; i < poolSize; i++)
            {
                var root = new GameObject("SimCar").transform;
                root.SetParent(poolRoot, false);
                if (carPrefabs != null && carPrefabs.Length > 0 && carPrefabs[i % carPrefabs.Length])
                {
                    var model = Instantiate(carPrefabs[i % carPrefabs.Length], root, false);
                    model.name = "Body";
                    model.transform.localPosition = new Vector3(0f, 0f, -carLength / 2f);
                    root.gameObject.SetActive(false);
                    pool.Push(root);
                    continue;
                }
                if (carMeshes != null && carMeshes.Length > 0 && carSlotMaterials != null && carSlotMaterials.Length > 0)
                {
                    var model = new GameObject("Body");
                    model.transform.SetParent(root, false);
                    model.transform.localPosition = new Vector3(0f, 0f, -carLength / 2f);
                    model.AddComponent<MeshFilter>().sharedMesh = carMeshes[i % carMeshes.Length];
                    var mr = model.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = (Material[])carSlotMaterials.Clone();
                    root.gameObject.SetActive(false);
                    pool.Push(root);
                    continue;
                }
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(body.GetComponent<Collider>());
                body.name = "Body";
                body.transform.SetParent(root, false);
                body.transform.localPosition = new Vector3(0f, 0.6f, -carLength / 2f);
                body.transform.localScale = new Vector3(1.8f, 0.7f, carLength - 0.2f);
                var cab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(cab.GetComponent<Collider>());
                cab.name = "Cabin";
                cab.transform.SetParent(root, false);
                cab.transform.localPosition = new Vector3(0f, 1.18f, -carLength / 2f - 0.2f);
                cab.transform.localScale = new Vector3(1.6f, 0.5f, 2.2f);
                if (cabinMaterial) cab.GetComponent<Renderer>().sharedMaterial = cabinMaterial;
                root.gameObject.SetActive(false);
                pool.Push(root);
            }
        }

        void FindLamps()
        {
            lamps = new Renderer[4, 2, 3];
            if (!signalRoot) return;
            string[] cols = { "Red", "Amber", "Green" };
            for (int a = 0; a < 4; a++)
                for (int h = 0; h < 2; h++)
                {
                    var head = signalRoot.Find("Head_" + a + "_" + (h == 0 ? "S" : "L"));
                    if (!head) continue;
                    for (int c = 0; c < 3; c++)
                    {
                        var t = head.Find(cols[c]);
                        if (t) lamps[a, h, c] = t.GetComponent<Renderer>();
                    }
                }
        }

        public void Configure(SignalPlan p)
        {
            plan = p;
            lanes.Clear(); phases.Clear(); phaseNames.Clear(); greens.Clear(); maxGreens.Clear();
            bool noLeft = p == SignalPlan.NoLeftTurns;
            for (int a = 0; a < 4; a++)
            {
                bool ew = a == 1 || a == 3;
                float thr = ew ? ewThrough : nsThrough, lt = ew ? ewLeft : nsLeft;
                for (int i = 0; i < 3; i++)
                {
                    var ln = new Lane { approach = a, index = i, left = i == 0 && !noLeft, detour = i == 0 && noLeft };
                    ln.rate = (i == 0 ? lt : thr / 2f) / 3600f;
                    ln.v0 = ln.left ? v0Turn : v0;
                    BuildPath(ln);
                    lanes.Add(ln);
                }
            }
            if (noLeft)
            {
                AddPhase(new[] { 2, 6 }, "E-W through");
                AddPhase(new[] { 0, 4 }, "N-S through");
            }
            else
            {
                AddPhase(new[] { 2, 6 }, "E-W through");
                AddPhase(new[] { 3, 7 }, "E-W left");
                AddPhase(new[] { 0, 4 }, "N-S through");
                AddPhase(new[] { 1, 5 }, "N-S left");
            }

            if (p == SignalPlan.FixedEqual) for (int i = 0; i < phases.Count; i++) greens.Add(fixedGreen);
            else Webster();
            // adaptive control: actuated around the Webster plan, never longer than maxGreen
            foreach (var g in greens) maxGreens.Add(Mathf.Min(maxGreen * 2f, Mathf.Max(minGreen + 5f, g * adaptiveMaxFactor)));

            float sum = 0f;
            foreach (var g in greens) sum += g + amber + allRed;
            Cycle = sum;
            phase = 0; stage = 0; stageTimer = 0f; cyclesDone = 0; lastWrapTime = 0f;
        }

        void AddPhase(int[] movements, string name) { phases.Add(movements); phaseNames.Add(name); }

        /// <summary>Webster's optimum cycle and proportional green split.</summary>
        void Webster()
        {
            int n = phases.Count;
            var y = new float[n];
            float Y = 0f;
            for (int p = 0; p < n; p++)
            {
                foreach (var ln in lanes)
                    if (Contains(p, ln.Movement))
                        y[p] = Mathf.Max(y[p], ln.rate * 3600f / (saturationFlow * (ln.left ? turnSaturationFactor : 1f)));
                Y += y[p];
            }
            float lost = n * 4f;
            float c = Y >= 0.95f ? 150f : Mathf.Clamp((1.5f * lost + 5f) / (1f - Y), 40f, 150f);
            float effective = c - n * (amber + allRed);
            for (int p = 0; p < n; p++) greens.Add(Mathf.Max(minGreen, effective * y[p] / Mathf.Max(Y, 0.01f)));
        }

        void BuildPath(Lane ln)
        {
            float o = laneOffsets[ln.index];
            var pts = new List<Vector3>();
            if (!ln.left)
            {
                pts.Add(new Vector3(o, 0f, -spawnDist));
                pts.Add(new Vector3(o, 0f, spawnDist));
            }
            else
            {
                pts.Add(new Vector3(o, 0f, -spawnDist));
                Vector3 p0 = new Vector3(o, 0f, -boxHalf), c = new Vector3(o, 0f, o), p2 = new Vector3(-boxHalf, 0f, o);
                pts.Add(p0);
                for (int k = 1; k <= 12; k++)
                {
                    float t = k / 12f;
                    pts.Add((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * c + t * t * p2);
                }
                pts.Add(new Vector3(-spawnDist, 0f, o));
            }
            Quaternion q = Quaternion.Euler(0f, 90f * ln.approach, 0f);
            ln.pts = new Vector3[pts.Count];
            ln.cum = new float[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                ln.pts[i] = center + q * pts[i] + Vector3.up * roadY;
                if (i > 0) ln.cum[i] = ln.cum[i - 1] + Vector3.Distance(ln.pts[i - 1], ln.pts[i]);
            }
            ln.length = ln.cum[pts.Count - 1];
            ln.sStop = spawnDist - stopDist;
        }

        // ---------------------------------------------------------------- run control

        public void Begin(SignalPlan p, int seed)
        {
            Clear();
            Configure(p);
            foreach (var ln in lanes)
            {
                ln.rng = new System.Random(seed * 31 + ln.approach * 7 + ln.index);
                ln.nextArrival = Exp(ln.rng, ln.rate);
            }
            SimTime = 0f;
            sumDelay = sumDelayEW = sumDelayNS = sumStopped = 0;
            done = doneEW = doneNS = maxQueue = 0;
            Running = true;
        }

        public void Halt() { Running = false; }

        public void StopAndClear()
        {
            Clear();
            Running = false;
            Configure(SignalPlan.FixedEqual);
        }

        void Clear()
        {
            foreach (var ln in lanes)
            {
                foreach (var c in ln.cars) Return(c.view);
                ln.cars.Clear();
                ln.pending.Clear();
            }
            InNetwork = 0;
        }

        static double Exp(System.Random r, float rate) => rate <= 0f ? double.MaxValue : -Math.Log(1.0 - r.NextDouble()) / rate;

        Transform Take()
        {
            if (pool.Count == 0) return null;
            var t = pool.Pop();
            if (carMaterials != null && carMaterials.Length > 0)
            {
                var body = t.Find("Body");
                var paint = carMaterials[UnityEngine.Random.Range(0, carMaterials.Length)];
                var cv = body.GetComponent<CarVisual>();
                var r = body.GetComponent<Renderer>();
                if (cv) cv.SetPaint(paint);
                else if (r && r.sharedMaterials.Length > 1)
                {
                    var mats = r.sharedMaterials;
                    mats[0] = paint;
                    r.sharedMaterials = mats;
                }
                else if (r) r.sharedMaterial = paint;
            }
            t.gameObject.SetActive(true);
            return t;
        }

        void Return(Transform t)
        {
            if (!t) return;
            t.gameObject.SetActive(false);
            pool.Push(t);
        }

        // ---------------------------------------------------------------- simulation step

        public void Step(float dt)
        {
            if (!Running) return;
            SimTime += dt;
            SignalStep(dt);

            // arrivals and entry into the network
            foreach (var ln in lanes)
            {
                while (ln.nextArrival <= SimTime)
                {
                    ln.pending.Enqueue((float)ln.nextArrival);
                    ln.nextArrival += Exp(ln.rng, ln.rate);
                }
                if (ln.pending.Count > 0)
                {
                    Vehicle last = ln.cars.Count > 0 ? ln.cars[ln.cars.Count - 1] : null;
                    if (last == null || last.s - carLength > minGap + 3f)
                    {
                        float v = last == null ? ln.v0 * 0.8f : Mathf.Min(last.v, ln.v0 * 0.8f);
                        ln.cars.Add(new Vehicle { lane = ln, s = 0f, v = v, arrival = ln.pending.Dequeue(), view = Take() });
                    }
                }
            }

            // accelerations (IDM against leader and, when needed, the stop line)
            for (int a = 0; a < 4; a++) queueNow[a] = 0;
            int inNet = 0;
            foreach (var ln in lanes)
            {
                int m = ln.Movement;
                for (int i = 0; i < ln.cars.Count; i++)
                {
                    var car = ln.cars[i];
                    float gap = 1e6f, dv = 0f;
                    if (i > 0)
                    {
                        var lead = ln.cars[i - 1];
                        gap = lead.s - carLength - car.s;
                        dv = car.v - lead.v;
                    }
                    float acc = Idm(car.v, ln.v0, gap, dv);

                    if (car.s < ln.sStop && !car.committed)
                    {
                        if (IsGreen(m)) { }
                        else
                        {
                            float d = ln.sStop - car.s;
                            bool canStop = d > car.v * car.v / (2f * 4f);
                            if (stage == 1 && Contains(phase, m) && !canStop) car.committed = true;
                            else acc = Mathf.Min(acc, Idm(car.v, ln.v0, Mathf.Max(0.05f, d - 0.5f), car.v));
                        }
                        if (car.v < 1f) queueNow[ln.approach]++;
                    }
                    car.acc = acc;
                    inNet++;
                }
            }
            InNetwork = inNet;

            // integrate, then remove vehicles that left the network
            foreach (var ln in lanes)
            {
                for (int i = 0; i < ln.cars.Count; i++)
                {
                    var car = ln.cars[i];
                    car.v = Mathf.Max(0f, car.v + car.acc * dt);
                    float ns = car.s + car.v * dt;
                    if (i > 0) ns = Mathf.Min(ns, ln.cars[i - 1].s - carLength - 0.3f);
                    car.s = Mathf.Max(car.s, ns);
                    if (car.s >= ln.sStop) car.committed = true;
                    if (car.v < 0.5f) car.stopped += dt;
                }
                while (ln.cars.Count > 0 && ln.cars[0].s >= ln.length)
                {
                    Complete(ln.cars[0]);
                    ln.cars.RemoveAt(0);
                }
            }

            for (int a = 0; a < 4; a++)
            {
                int q = queueNow[a];
                foreach (var ln in lanes) if (ln.approach == a) q += ln.pending.Count;
                if (q > maxQueue) maxQueue = q;
            }
        }

        float Idm(float v, float vDesired, float gap, float dv)
        {
            float sStar = minGap + Mathf.Max(0f, v * timeHeadway + v * dv / (2f * Mathf.Sqrt(aMax * bComf)));
            float g = Mathf.Max(gap, 0.1f);
            float r = v / vDesired;
            float acc = aMax * (1f - r * r * r * r - (sStar / g) * (sStar / g));
            return Mathf.Clamp(acc, -9f, aMax);
        }

        void Complete(Vehicle car)
        {
            var ln = car.lane;
            double delay = Math.Max(0.0, (SimTime - car.arrival) - ln.length / ln.v0) + (ln.detour ? detourPenalty : 0f);
            sumDelay += delay;
            if (ln.approach % 2 == 1) { sumDelayEW += delay; doneEW++; } else { sumDelayNS += delay; doneNS++; }
            sumStopped += car.stopped;
            done++;
            Return(car.view);
        }

        // ---------------------------------------------------------------- signals

        bool Contains(int p, int movement)
        {
            foreach (var m in phases[p]) if (m == movement) return true;
            return false;
        }

        bool IsGreen(int movement) => stage == 0 && Contains(phase, movement);

        bool Demand(int p, float zone)
        {
            foreach (var ln in lanes)
            {
                if (!Contains(p, ln.Movement)) continue;
                if (zone > 100f && ln.pending.Count > 0) return true;
                foreach (var c in ln.cars)
                    if (c.s < ln.sStop && c.s >= ln.sStop - zone) return true;
            }
            return false;
        }

        void SignalStep(float dt)
        {
            if (phases.Count == 0) return;
            stageTimer += dt;
            if (stage == 0)
            {
                bool end = plan == SignalPlan.Adaptive && Running
                    ? stageTimer >= maxGreens[phase] || (stageTimer >= minGreen && !Demand(phase, detectorLength))
                    : stageTimer >= greens[phase];
                if (end) { stage = 1; stageTimer = 0f; }
            }
            else if (stage == 1 && stageTimer >= amber) { stage = 2; stageTimer = 0f; }
            else if (stage == 2 && stageTimer >= allRed) { stage = 0; stageTimer = 0f; NextPhase(); }
        }

        void NextPhase()
        {
            int n = phases.Count;
            int next = (phase + 1) % n;
            if (plan == SignalPlan.Adaptive && Running)
                for (int k = 0; k < n; k++)
                {
                    int c = (phase + 1 + k) % n;
                    if (Demand(c, 120f)) { next = c; break; }
                }
            if (next <= phase) { cyclesDone++; lastWrapTime = SimTime; }
            phase = next;
        }

        void UpdateLamps()
        {
            if (lamps == null || lampOff == null) return;
            bool noLeft = plan == SignalPlan.NoLeftTurns;
            for (int a = 0; a < 4; a++)
                for (int h = 0; h < 2; h++)
                {
                    int m = a * 2 + (h == 1 && !noLeft ? 1 : 0);
                    int lit = IsGreen(m) ? 2 : (stage == 1 && Contains(phase, m)) ? 1 : 0;
                    for (int c = 0; c < 3; c++)
                    {
                        var r = lamps[a, h, c];
                        if (!r) continue;
                        Material target = c != lit ? lampOff : c == 0 ? lampRed : c == 1 ? lampAmber : lampGreen;
                        if (r.sharedMaterial != target) r.sharedMaterial = target;
                    }
                }
        }

        // ---------------------------------------------------------------- visuals & results

        public void UpdateVisuals()
        {
            foreach (var ln in lanes)
                foreach (var car in ln.cars)
                {
                    if (!car.view) continue;
                    Sample(ln, car.s, out Vector3 pos, out Vector3 dir);
                    car.view.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
                }
        }

        static void Sample(Lane ln, float s, out Vector3 pos, out Vector3 dir)
        {
            int i = 1;
            while (i < ln.cum.Length - 1 && ln.cum[i] < s) i++;
            float segLen = ln.cum[i] - ln.cum[i - 1];
            float t = segLen > 0f ? Mathf.Clamp01((s - ln.cum[i - 1]) / segLen) : 0f;
            pos = Vector3.Lerp(ln.pts[i - 1], ln.pts[i], t);
            dir = (ln.pts[i] - ln.pts[i - 1]).normalized;
        }

        public static string Los(float delay)
        {
            if (delay <= 10f) return "A";
            if (delay <= 20f) return "B";
            if (delay <= 35f) return "C";
            if (delay <= 55f) return "D";
            if (delay <= 80f) return "E";
            return "F";
        }

        public SimResults GetResults()
        {
            double sum = sumDelay, sumEW = sumDelayEW, sumNS = sumDelayNS, stopped = sumStopped;
            int n = done, nEW = doneEW, nNS = doneNS;
            foreach (var ln in lanes)
            {
                bool ew = ln.approach % 2 == 1;
                float penalty = ln.detour ? detourPenalty : 0f;
                foreach (var car in ln.cars)
                {
                    double d = Math.Max(0.0, (SimTime - car.arrival) - car.s / ln.v0) + penalty;
                    sum += d; n++; stopped += car.stopped;
                    if (ew) { sumEW += d; nEW++; } else { sumNS += d; nNS++; }
                }
                foreach (var t in ln.pending)
                {
                    double d = SimTime - t + penalty;
                    sum += d; n++; stopped += SimTime - t;
                    if (ew) { sumEW += d; nEW++; } else { sumNS += d; nNS++; }
                }
            }
            var r = new SimResults
            {
                avgDelay = n > 0 ? (float)(sum / n) : 0f,
                avgDelayEW = nEW > 0 ? (float)(sumEW / nEW) : 0f,
                avgDelayNS = nNS > 0 ? (float)(sumNS / nNS) : 0f,
                throughputPerHour = SimTime > 0f ? done / (SimTime / 3600f) : 0f,
                idleCo2KgPerHour = SimTime > 0f ? (float)(stopped * 0.4 / 1000.0 / (SimTime / 3600.0)) : 0f,
                avgCycle = plan == SignalPlan.Adaptive && cyclesDone > 0 ? lastWrapTime / cyclesDone : Cycle,
                maxQueue = maxQueue,
                vehicles = n,
                completed = done,
            };
            r.los = Los(r.avgDelay);
            return r;
        }
    }
}
