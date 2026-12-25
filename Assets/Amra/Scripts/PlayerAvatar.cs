using UnityEngine;

namespace Amra
{
    /// <summary>Drives the Mixamo character's Animator from the on-foot controller (Speed + Grounded) and shows hand work on the building site.</summary>
    public class PlayerAvatar : MonoBehaviour
    {
        public Animator anim;
        public GameObject hammer;                       // appears in the hand while working
        public GameObject[] gear;                       // helmet, vest and work trousers, worn on the building site
        public SkinnedMeshRenderer hair; public Mesh hairFull, hairTrimmed; public Renderer shorts; public Material shortsCasual, shortsWork; bool geared;
        [System.NonSerialized] public WorkAct work; [System.NonSerialized] public Vector3 workLook;
        PlayerController pc;
        CharacterController cc;
        WorkPose pose;
        float speedSm, airTime, clock;

        void Awake()
        {
            pc = GetComponentInParent<PlayerController>();
            cc = GetComponentInParent<CharacterController>();
            if (!anim) anim = GetComponent<Animator>();
            if (anim && anim.isHuman) pose = new WorkPose(anim, transform);
        }

        void Update()
        {
            if (!pc || !anim) return;
            float target = pc.enabled ? pc.CurrentSpeed : 0f;
            speedSm = Mathf.MoveTowards(speedSm, target, Time.deltaTime * 18f);
            anim.SetFloat("Speed", speedSm);
            var site = SiteWork.Instance; var wet = WaterWork.Instance; bool on = site && site.Active && site.PlayerNear || wet && wet.Active && wet.PlayerNear;
            if (on != geared && gear != null && gear.Length > 0) { geared = on; foreach (var g in gear) if (g) g.SetActive(on); if (hair) hair.sharedMesh = on ? hairTrimmed : hairFull; if (shorts) shorts.sharedMaterial = on ? shortsWork : shortsCasual; }
            bool grounded = !cc || !cc.enabled || !pc.enabled || cc.isGrounded;
            airTime = grounded ? 0f : airTime + Time.deltaTime;
            anim.SetBool("Grounded", airTime < 0.12f);
        }

        void LateUpdate()
        {
            if (pose == null) return; clock += Time.deltaTime; pose.Apply(work, workLook, clock, Time.deltaTime);
            bool h = work == WorkAct.Hammer || work == WorkAct.Drill || work == WorkAct.Tie; if (hammer) { if (hammer.activeSelf != h) hammer.SetActive(h); if (h) hammer.transform.SetPositionAndRotation(pose.RightHand.position, Quaternion.LookRotation(pose.RightDir, transform.up)); }
        }
    }
}
