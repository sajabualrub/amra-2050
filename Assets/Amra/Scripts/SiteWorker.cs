using UnityEngine;

namespace Amra
{
    /// <summary>
    /// An engineer or worker with a real job: SiteWork tells each one what this step needs (tie steel, hammer formwork,
    /// carry material from the yard, rake concrete, guide the trucks, check the drawings) and where. They walk between
    /// their work places, take the hoist to the upper storeys and keep clear of moving machines.
    /// </summary>
    public class SiteWorker : MonoBehaviour
    {
        public enum Role { Engineer, Surveyor, Signal, Builder, Carrier }
        public Role role;
        public Animator anim;
        public GameObject hammer, load, tablet;

        Vector3 goal; float wait, speed, yaw, clock, seed, stuck, turnT; bool full; int level = -1, tries; WorkAct act; SiteWork site; WorkPose pose; int index;
        static readonly int Speed = Animator.StringToHash("Speed"); float side = 1f, best = 1e9f, slow; Vector3 aim;

        void Awake() { seed = Mathf.Abs(name.GetHashCode() % 1000) * 0.37f; if (anim) pose = new WorkPose(anim, transform); }
        void OnEnable() { if (anim && anim.isActiveAndEnabled) anim.Play(0, 0, Mathf.Repeat(seed, 1f)); }

        /// <summary>Stands the person at the work place at once (start of a stage behind the fade).</summary>
        public void Begin(int i, SiteWork s)
        {
            index = i; site = s; var j = s.JobFor(role, i, false); level = j.level; clock = seed; full = false; wait = Mathf.Repeat(seed, 3f); speed = 0f; act = WorkAct.Idle;
            goal = Spot(j); transform.position = Floor(goal); yaw = Bearing(j.look); transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        public int Level => level;

        /// <summary>The step changed: go to the new place soon.</summary>
        public void Hurry() { wait = Mathf.Min(wait, Mathf.Repeat(seed * 3.1f, 1.6f)); }

        static Vector3 Pick(SiteWork.Job j) => new Vector3(Random.Range(j.area.x, j.area.y), 0f, Random.Range(j.area.z, j.area.w));
        /// <summary>A free place to work at, not inside a column, a prop or a machine.</summary>
        Vector3 Spot(SiteWork.Job j) { Vector3 g = Pick(j); for (int i = 0; i < 10 && site.Solids && !site.Solids.Free(Floor(g)); i++) g = Pick(j); return g; }
        float Bearing(Vector3 t) { Vector3 d = t - transform.position; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        Vector3 Floor(Vector3 p) { p.y = site.FloorAt(p, level) + 0.01f; return p; }
        Vector3 Door() => new Vector3(site.hoistDoor.x + Mathf.Sin(seed) * 0.8f, 0f, level <= 0 ? site.hoistDoor.z + 1.4f : site.hoistDoor.y - 1.2f);

        void Update()
        {
            if (!site || !anim) return; float dt = Time.deltaTime; clock += dt; bool live = site.Working && !site.Paused; var j = site.JobFor(role, index, full); Vector3 pos = transform.position;
            if (!live) { speed = Mathf.MoveTowards(speed, 0f, dt * 3.5f); anim.SetFloat(Speed, speed * 1.75f, 0.1f, dt); act = WorkAct.Idle; Tools(); return; }
            bool lift = (j.level > 0 || level > 0) && j.level != level; if (!lift) level = j.level; if (lift) goal = Door();
            Vector3 d = goal - pos; d.y = 0f; bool going = (wait <= 0f || lift) && d.magnitude > 0.3f, walk = going;
            if (walk && site.MachineAhead(pos, d.normalized)) { walk = false; stuck += dt; if (stuck > 6f && !lift) { goal = pos; stuck = 0f; } } else if (walk) stuck = 0f;
            float want = walk ? (full ? 1.3f : d.magnitude > 9f ? 2.5f : 1.55f) : 0f; if (Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) > 70f) want *= 0.3f; speed = Mathf.MoveTowards(speed, want, dt * 3.5f);
            float turn = going ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : Bearing(j.look); yaw = Mathf.LerpAngle(yaw, turn, 1f - Mathf.Exp(-(walk ? 6f : 3f) * dt));
            if (speed > 0.01f) { Vector3 to = pos + Quaternion.Euler(0, yaw, 0) * Vector3.forward * speed * dt; pos = site.Solids ? site.Solids.Walk(pos, to, side) : to; }
            if (site.Solids) pos = site.Solids.Apart(this, pos);
            if (goal != aim) { aim = goal; best = 1e9f; slow = 0f; } if (walk) { if (d.magnitude < best - 0.15f) { best = d.magnitude; slow = 0f; } else slow += dt; }      // no way through: other side, then another place
            if (slow > 4f) { side = -side; best = 1e9f; slow = 0f; if (++tries > 2) { tries = 0; if (lift) pos = Door(); else goal = pos; } }
            if (level >= 0) pos = site.RoundColumns(pos);
            if (lift && d.magnitude < 0.6f) { level = j.level; pos = Door(); goal = Spot(j); wait = 0f; }
            pos = Floor(pos); if (!lift && Mathf.Abs(pos.y - transform.position.y) < 0.6f) pos.y = Mathf.Lerp(transform.position.y, pos.y, 1f - Mathf.Exp(-14f * dt));
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0)); anim.SetFloat(Speed, speed * 1.75f, 0.1f, dt);

            bool arrived = !lift && d.magnitude <= 0.45f;
            if (arrived && wait <= 0f) { wait = role == Role.Carrier ? 1.6f : role == Role.Builder ? Random.Range(4f, 8f) : Random.Range(3f, 6f); if (role == Role.Carrier) full = !full; }
            else if (wait > 0f) { wait -= dt; if (wait <= 0f) { tries = 0; goal = Spot(site.JobFor(role, index, full)); } }
            act = role == Role.Carrier ? (full ? WorkAct.Carry : WorkAct.Idle) : wait > 0f && speed < 0.15f && !lift ? j.act : WorkAct.Idle; Tools();
        }

        void Tools() { if (hammer) Show(hammer, act == WorkAct.Hammer || act == WorkAct.Drill); if (load) Show(load, act == WorkAct.Carry); if (tablet) Show(tablet, act == WorkAct.Inspect); }
        static void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }

        void LateUpdate()
        {
            if (pose == null || !site) return; pose.Apply(act, site.JobFor(role, index, full).look, clock, Time.deltaTime);
            if (hammer && hammer.activeSelf) hammer.transform.SetPositionAndRotation(pose.RightHand.position, Quaternion.LookRotation(pose.RightDir, transform.up));
            if (tablet && tablet.activeSelf) tablet.transform.SetPositionAndRotation(pose.LeftHand.position + transform.forward * 0.08f + Vector3.up * 0.03f, transform.rotation * Quaternion.Euler(-35f, 0, 0));
            if (load && load.activeSelf) load.transform.SetPositionAndRotation((pose.RightHand.position + pose.LeftHand.position) * 0.5f + Vector3.up * 0.06f + transform.forward * 0.05f, transform.rotation);
        }
    }
}
