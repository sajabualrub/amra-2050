using UnityEngine;

namespace Amra
{
    /// <summary>A water worker: walks between the work places of the current step, does the job there, keeps clear of walls, machines, people and the player.</summary>
    public class WaterCrew : MonoBehaviour
    {
        public Animator anim; public GameObject hammer, load, tablet; public bool boss, carrier; public int index;
        WaterWork site; WorkPose pose; Vector3 goal; float wait, speed, yaw, clock, slow, side = 1f; bool full; WorkAct act; static readonly int Speed = Animator.StringToHash("Speed"); static readonly Collider[] hits = new Collider[16];

        public void Init(WaterWork w) { site = w; pose = new WorkPose(anim, transform); clock = index * 1.7f; side = index % 2 == 0 ? 1f : -1f; Place(); }
        public void Place() { goal = Pick(); transform.position = goal; wait = Random.Range(0f, 3f); speed = 0f; yaw = Bearing(site.Look); transform.rotation = Quaternion.Euler(0, yaw, 0); }
        public void Hurry() { wait = Mathf.Min(wait, index * 0.25f); }
        float Bearing(Vector3 t) { Vector3 d = t - transform.position; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }

        Vector3 Pick()
        {
            if (site.Welder(this)) return Weld(); if (index == 2 && site.Now.key == "p.weld") { var s = new Vector3(254f, 0, -3.2f); s.y = site.Height(s); return s; } Vector4 a = site.Now.work; if (site.Emergency) a = new Vector4(site.LeakX - 3.5f, site.LeakX + 3.5f, -3.4f, -2f); Vector3 p = Vector3.zero;
            for (int i = 0; i < 12; i++) { p = new Vector3(Random.Range(a.x, a.y), 0, Random.Range(a.z, a.w)); p.y = site.Height(p); if (Free(p) && site.Apart(this, p) == p) break; } return p;
        }
        Vector3 Weld() { var w = new Vector3(site.WeldX, 0, -4.95f); w.y = site.Height(w); return w; }
        bool Free(Vector3 p)
        {
            if (site.Welder(this) || site.Height(transform.position) < WaterGround.H - 0.8f) return true;
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.65f, p + Vector3.up * 1.5f, 0.28f, hits, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (!site.IsGround(hits[i]) && !hits[i].GetComponent<WaterCrew>() && !(hits[i] is CharacterController)) return false;
            return !site.Shut(p) && site.Height(p) > WaterGround.H - 0.7f;
        }

        void Update()
        {
            if (!site) return; float dt = Time.deltaTime; clock += dt; Vector3 p = transform.position, d = goal - p; d.y = 0f; bool live = site.Working && !site.Paused, welds = site.Welder(this), inside = !welds && site.Shut(p); if (welds && (goal - Weld()).sqrMagnitude > 0.2f) { goal = Weld(); wait = 0f; d = goal - p; d.y = 0f; } if (inside && wait > 0f) { wait = 0f; goal = Pick(); }
            bool walk = live && wait <= 0f && d.magnitude > 0.3f; float want = walk ? (site.Emergency && d.magnitude > 4f ? 3.6f : welds ? 3.1f : inside || d.magnitude > 10f ? 2.6f : carrier && full ? 1.3f : 1.55f) : 0f; float to = walk ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : Bearing(site.Look);
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) > 70f) want *= 0.3f; speed = Mathf.MoveTowards(speed, want, dt * 3.5f); yaw = Mathf.LerpAngle(yaw, to, 1f - Mathf.Exp(-(walk ? 6f : 3f) * dt));
            if (speed > 0.01f)
            {
                Vector3 step = Quaternion.Euler(0, yaw, 0) * Vector3.forward * speed * dt, q = p + step; bool moved = Free(q) || !Free(p); if (!moved) foreach (float a in new[] { 40f, 80f, 115f, -40f, -80f }) { q = p + Quaternion.Euler(0, a * side, 0) * step; if (Free(q)) { moved = true; break; } }
                if (moved) p = q; slow = moved && (q - p - step).sqrMagnitude < 0.01f && speed > 0.4f ? Mathf.Max(0f, slow - dt * 0.2f) : slow + dt; if (slow > 3f) { slow = 0f; side = -side; goal = Pick(); }
            }
            p = site.Apart(this, p); float y = site.Height(p); p.y = Mathf.Abs(y - p.y) < 0.6f ? Mathf.Lerp(p.y, y, 1f - Mathf.Exp(-14f * dt)) : y; transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); anim.SetFloat(Speed, speed * 1.75f, 0.1f, dt);
            if (live) { if (wait > 0f) { wait -= dt; if (wait <= 0f) goal = Pick(); } else if (d.magnitude <= 0.45f) { wait = Random.Range(4f, 8f); if (carrier) { full = !full; wait = 1.8f; } } }
            bool busy = live && wait > 0f && speed < 0.15f; act = carrier ? (full ? WorkAct.Carry : WorkAct.Idle) : !busy ? WorkAct.Idle : boss ? (index % 2 == 0 ? WorkAct.Inspect : WorkAct.Point) : site.CrewTurn || site.Now.act != WorkAct.Point ? site.Now.act : WorkAct.Idle;
            Show(hammer, act == WorkAct.Hammer || act == WorkAct.Drill); Show(load, act == WorkAct.Carry); Show(tablet, act == WorkAct.Inspect);
        }
        static void Show(GameObject g, bool on) { if (g && g.activeSelf != on) g.SetActive(on); }

        void LateUpdate()
        {
            if (pose == null || !site) return; pose.Apply(act, site.Look, clock, Time.deltaTime);
            if (hammer && hammer.activeSelf) hammer.transform.SetPositionAndRotation(pose.RightHand.position, Quaternion.LookRotation(pose.RightDir, transform.up));
            if (tablet && tablet.activeSelf) tablet.transform.SetPositionAndRotation(pose.LeftHand.position + transform.forward * 0.08f + Vector3.up * 0.03f, transform.rotation * Quaternion.Euler(-35f, 0, 0));
            if (load && load.activeSelf) load.transform.SetPositionAndRotation((pose.RightHand.position + pose.LeftHand.position) * 0.5f + Vector3.up * 0.06f + transform.forward * 0.05f, transform.rotation);
        }
    }
}
