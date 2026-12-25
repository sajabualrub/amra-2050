using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    public enum MachineKind { Excavator, Bulldozer, Loader, Backhoe, Tipper, Mixer, Pump }

    /// <summary>
    /// One construction machine: hinged parts, hydraulic rams that stay connected, rolling wheels,
    /// path driving on the real ground (forward and reverse) and dust. SiteWork tells it what to do.
    /// </summary>
    public class Machine : MonoBehaviour
    {
        [System.Serializable] public class Ram { public Transform barrel, rod; [System.NonSerialized] public Vector3 bDir, rDir; [System.NonSerialized] public Quaternion bRot, rRot; }

        public MachineKind kind;
        public string credit;
        public float wheelRadius, length = 7f;
        public Transform[] wheels;
        public Transform swing, boom, stick, bucket, arm, shovel, blade, bed, drum, rearBoom;
        public Ram[] rams;
        public Transform bedLoad, bucketLoad;      // soil that appears when loaded
        public ParticleSystem dust, spill;         // driving / digging dust, falling soil

        // targets in degrees (0 = as modelled); parts move towards them at a hydraulic pace
        [System.NonSerialized] public float swingT, boomT, stickT, bucketT, armT, shovelT, bladeT, bedT, rearT;
        [System.NonSerialized] public float load, bucketFill, drumSpeed;
        float swingA, boomA, stickA, bucketA, armA, shovelA, bladeA, bedA, rearA, swingV, boomV, stickV, bucketV, armV, shovelV, bladeV, bedV, rearV, loadA, fillA, roll, drumA;
        Quaternion drumRest; Vector3 bedLoadS, bucketLoadS;

        // driving
        readonly List<Vector3> path = new List<Vector3>(); float along, total, speed, maxSpeed; bool reverse; float yaw, blocked;
        public bool Driving => path.Count > 1;
        public float Speed => speed;
        public Transform Bed => bed;
        bool ready;

        void Awake() { Init(); }

        public void Init()
        {
            if (ready) return; ready = true;
            if (rams != null) foreach (var r in rams)
                {
                    r.bRot = r.barrel.localRotation; r.rRot = r.rod.localRotation;
                    r.bDir = r.barrel.parent.InverseTransformDirection(r.rod.position - r.barrel.position); r.rDir = r.rod.parent.InverseTransformDirection(r.barrel.position - r.rod.position);
                }
            if (drum) drumRest = drum.localRotation;
            if (bedLoad) bedLoadS = bedLoad.localScale; if (bucketLoad) bucketLoadS = bucketLoad.localScale;
            yaw = transform.eulerAngles.y;
        }

        /// <summary>Puts the machine on the ground at once.</summary>
        public void Place(Vector3 p, float heading) { Init(); path.Clear(); speed = 0f; yaw = heading; transform.position = p; Settle(true); }

        /// <summary>Drive through the points (smoothed). back: tail first.</summary>
        public void Drive(float max, bool back, params Vector3[] pts)
        {
            path.Clear(); var c = new List<Vector3> { transform.position }; c.AddRange(pts); float d = 0f;
            for (int i = 0; i < c.Count - 1; i++)
            {
                // the first tangent follows the current heading, so a machine never snaps round
                Vector3 b = c[i], e = c[i + 1]; float L = Mathf.Max(0.1f, Vector3.Distance(b, e));
                Vector3 h = Quaternion.Euler(0, yaw, 0) * Vector3.forward * (back ? -1f : 1f);
                Vector3 m0 = i == 0 ? h * L : (c[i + 1] - c[i - 1]).normalized * L, m1 = i + 2 < c.Count ? (c[i + 2] - c[i]).normalized * L : (e - b).normalized * L;
                if (i == c.Count - 2 && i > 0) m1 = ((e - b).normalized * 1.6f - (c[i + 1] - c[i - 1]).normalized * 0.6f).normalized * L;
                int n = Mathf.Max(3, Mathf.CeilToInt(L / 0.5f));
                for (int k = i == 0 ? 0 : 1; k <= n; k++) { float t = k / (float)n, t2 = t * t, t3 = t2 * t; path.Add(b * (2 * t3 - 3 * t2 + 1) + m0 * (t3 - 2 * t2 + t) + e * (3 * t2 - 2 * t3) + m1 * (t3 - t2)); }
            }
            for (int i = 1; i < path.Count; i++) d += Flat(path[i] - path[i - 1]).magnitude;
            total = d; along = 0f; maxSpeed = max; reverse = back; blocked = 0f;
        }

        public void Stop() { path.Clear(); speed = 0f; }
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        Vector3 At(float s, out Vector3 tan)
        {
            for (int i = 1; i < path.Count; i++) { Vector3 v = Flat(path[i] - path[i - 1]); float L = v.magnitude; if (s <= L || i == path.Count - 1) { tan = L > 1e-4f ? v / L : transform.forward; return path[i - 1] + v * (L > 1e-4f ? Mathf.Clamp01(s / L) : 0f); } s -= L; }
            tan = transform.forward; return path[path.Count - 1];
        }

        /// <summary>Set for the machines of the water project; the others belong to the building site.</summary>
        [System.NonSerialized] public WaterWork water;
        float Ground(Vector3 p) => water ? water.Height(p) : SiteWork.Ground(p);
        void Update() { Tick(Time.deltaTime * (water ? water.Rate : SiteWork.Rate)); }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            float moved = 0f;
            if (Driving)
            {
                float want = Mathf.Min(maxSpeed, Mathf.Sqrt(2f * 1.6f * Mathf.Max(0f, total - along)) + 0.15f);
                int b = water ? water.Blocked(this, reverse ? -transform.forward : transform.forward) : SiteWork.Instance ? SiteWork.Instance.Blocked(this, reverse ? -transform.forward : transform.forward) : 0;
                // two moving machines facing each other give way after 7 s; behind one that stands and works (3) the queue is patient
                if (b == 2 || (b == 1 && blocked < 7f) || (b == 3 && blocked < 7f)) { want = 0f; if (b != 2) blocked += b == 3 ? dt * 0.25f : dt; } else if (blocked > 0f) blocked = blocked >= 7f && blocked < 11f ? blocked + dt : 0f;
                speed = Mathf.MoveTowards(speed, want, (want < speed ? 3.2f : 1.5f) * dt);
                along += speed * dt; moved = speed * dt * (reverse ? -1f : 1f);
                Vector3 p = At(along, out Vector3 tan); if (reverse) tan = -tan;
                float ty = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; yaw = Mathf.MoveTowardsAngle(yaw, ty, (20f + 25f * speed) * dt);
                transform.position = new Vector3(p.x, transform.position.y, p.z);
                if (along >= total - 0.05f) Stop();
            }
            Settle(false);
            if (wheelRadius > 0.05f && moved != 0f) { roll = Mathf.Repeat(roll + moved / wheelRadius * Mathf.Rad2Deg, 360f); foreach (var w in wheels) if (w) w.localRotation = Quaternion.Euler(roll, 0f, 0f); }
            Pose(dt, false);
            if (dust) { var em = dust.emission; em.rateOverTimeMultiplier = Mathf.Abs(speed) > 0.4f ? 4f + speed * 3f : 0f; }
        }

        /// <summary>Moves the joints towards their targets (now = at once).</summary>
        public void Pose(float dt, bool now)
        {
            Init();
            void J(ref float a, float t, ref float v, float smooth, float max) { a = now ? t : Mathf.SmoothDamp(a, t, ref v, smooth, max, dt); }
            J(ref swingA, swingT, ref swingV, 0.45f, 75f); J(ref boomA, boomT, ref boomV, 0.4f, 32f); J(ref stickA, stickT, ref stickV, 0.35f, 50f); J(ref bucketA, bucketT, ref bucketV, 0.3f, 90f);
            J(ref armA, armT, ref armV, 0.5f, 26f); J(ref shovelA, shovelT, ref shovelV, 0.4f, 50f); J(ref bladeA, bladeT, ref bladeV, 0.3f, 12f); J(ref bedA, bedT, ref bedV, 0.8f, 17f); J(ref rearA, rearT, ref rearV, 0.6f, 25f);
            loadA = now ? load : Mathf.MoveTowards(loadA, load, dt * 0.7f); fillA = now ? bucketFill : Mathf.MoveTowards(fillA, bucketFill, dt * 1.8f);
            if (swing) swing.localRotation = Quaternion.Euler(0, swingA, 0);
            if (boom) boom.localRotation = Quaternion.Euler(boomA, 0, 0);
            if (stick) stick.localRotation = Quaternion.Euler(stickA, 0, 0);
            if (bucket) bucket.localRotation = Quaternion.Euler(bucketA, 0, 0);
            if (arm) arm.localRotation = Quaternion.Euler(armA, 0, 0);
            if (shovel) shovel.localRotation = Quaternion.Euler(shovelA, 0, 0);
            if (blade) blade.localRotation = Quaternion.Euler(bladeA, 0, 0);
            if (bed) bed.localRotation = Quaternion.Euler(-bedA, 0, 0);
            if (rearBoom) rearBoom.localRotation = Quaternion.Euler(0, rearA, 0);
            if (drum) { drumA = Mathf.Repeat(drumA + drumSpeed * dt, 360f); drum.localRotation = drumRest * Quaternion.Euler(0, 0, drumA); }
            if (bedLoad) { bedLoad.gameObject.SetActive(loadA > 0.02f); bedLoad.localScale = new Vector3(bedLoadS.x * Mathf.Lerp(0.6f, 1f, loadA), bedLoadS.y * loadA, bedLoadS.z * Mathf.Lerp(0.5f, 1f, loadA)); }
            if (bucketLoad) { bucketLoad.gameObject.SetActive(fillA > 0.02f); bucketLoad.localScale = bucketLoadS * fillA; }
            if (rams != null) foreach (var r in rams)
                {
                    r.barrel.localRotation = Quaternion.FromToRotation(r.bDir, r.barrel.parent.InverseTransformDirection(r.rod.position - r.barrel.position)) * r.bRot;
                    r.rod.localRotation = Quaternion.FromToRotation(r.rDir, r.rod.parent.InverseTransformDirection(r.barrel.position - r.rod.position)) * r.rRot;
                }
        }

        /// <summary>Stands the machine on the ground under its four corners.</summary>
        void Settle(bool now)
        {
            Vector3 p = transform.position; var q = Quaternion.Euler(0, yaw, 0);
            Vector3 f = q * Vector3.forward * 1.9f, r = q * Vector3.right * 1.05f; float a = Ground(p + f - r), b = Ground(p + f + r), c = Ground(p - f - r), d = Ground(p - f + r);
            Vector3 up = Vector3.Cross((p + f + Vector3.up * (a + b) / 2) - (p - f + Vector3.up * (c + d) / 2), (p + r + Vector3.up * (b + d) / 2) - (p - r + Vector3.up * (a + c) / 2)).normalized;
            float y = (a + b + c + d) / 4f - 0.03f; var rot = Quaternion.FromToRotation(Vector3.up, up) * q; float k = now ? 1f : 1f - Mathf.Exp(-6f * Time.deltaTime);
            p.y = Mathf.Lerp(p.y, y, k); transform.SetPositionAndRotation(p, now ? rot : Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-9f * Time.deltaTime)));
        }

        public void Dust(int n) { if (dust) dust.Emit(n); }
        public void Spill(int n) { if (spill) spill.Emit(n); }
    }
}
