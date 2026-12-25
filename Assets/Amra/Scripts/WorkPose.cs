using UnityEngine;

namespace Amra
{
    /// <summary>Working poses laid over the walking animation: hammering, tying steel, carrying, raking, drilling. Used by the crew and the player.</summary>
    public class WorkPose
    {
        readonly Transform root, spine, ru, rl, rh, lu, ll, lh; float k; WorkAct shown;
        public Transform RightHand => rh; public Transform LeftHand => lh;
        public Vector3 RightDir => rh && rl ? (rh.position - rl.position).normalized : Vector3.forward;

        public WorkPose(Animator a, Transform root)
        {
            this.root = root; Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
            spine = B(HumanBodyBones.Spine); ru = B(HumanBodyBones.RightUpperArm); rl = B(HumanBodyBones.RightLowerArm); rh = B(HumanBodyBones.RightHand); lu = B(HumanBodyBones.LeftUpperArm); ll = B(HumanBodyBones.LeftLowerArm); lh = B(HumanBodyBones.LeftHand);
        }

        static void Aim(Transform a, Transform b, Vector3 dir, float k) { var q = Quaternion.FromToRotation(b.position - a.position, dir) * a.rotation; a.rotation = Quaternion.Slerp(a.rotation, q, k); }

        /// <summary>Call from LateUpdate. t: a running clock of this person.</summary>
        public void Apply(WorkAct act, Vector3 look, float t, float dt)
        {
            if (!ru || !lu) return;
            bool on = act != WorkAct.Idle; if (on && act != shown && k > 0.05f) { k = Mathf.MoveTowards(k, 0f, dt * 5f); } else { if (on) shown = act; k = Mathf.MoveTowards(k, on ? 1f : 0f, dt * 3.5f); }
            if (k <= 0.001f) return; float w = Mathf.SmoothStep(0f, 1f, k); Vector3 f = root.forward, u = Vector3.up, r = root.right;
            void Bend(float deg) { if (spine) spine.rotation = Quaternion.AngleAxis(deg * w, r) * spine.rotation; }
            void R(Vector3 a, Vector3 b) { Aim(ru, rl, a, w); Aim(rl, rh, b, w); }
            void L(Vector3 a, Vector3 b) { Aim(lu, ll, a, w); Aim(ll, lh, b, w); }
            switch (shown)
            {
                case WorkAct.Hammer:
                    { float s = Mathf.Repeat(t * 1.5f, 1f); s = s < 0.62f ? Mathf.SmoothStep(1f, 0f, s / 0.62f) : Mathf.Pow((s - 0.62f) / 0.38f, 2f); Bend(24f + 9f * s); R(Vector3.Lerp(f * 0.55f + u * 0.45f + r * 0.3f, f * 0.85f - u * 0.55f, s), Vector3.Lerp(u * 0.95f - f * 0.1f, f * 0.75f - u * 0.7f, s)); L(f * 0.55f - u * 0.8f, f * 0.8f - u * 0.45f + r * 0.35f); break; }
                case WorkAct.Tie:
                    { float a = Mathf.Sin(t * 7f) * 0.13f, b = Mathf.Cos(t * 6.1f) * 0.12f; Bend(46f + 4f * Mathf.Sin(t * 0.9f)); R(f * 0.5f - u * 0.85f + r * a, f * (0.55f + b) - u * 0.8f - r * 0.35f); L(f * 0.5f - u * 0.85f - r * a, f * (0.55f - b) - u * 0.8f + r * 0.35f); break; }
                case WorkAct.Carry:
                    Bend(-3f); R(-u * 0.93f + f * 0.12f + r * 0.18f, f * 0.95f + u * 0.12f - r * 0.12f); L(-u * 0.93f + f * 0.12f - r * 0.18f, f * 0.95f + u * 0.12f + r * 0.12f); break;
                case WorkAct.Point:
                    { Vector3 d = look + u * 1.2f - ru.position; d.y = Mathf.Clamp(d.y / Mathf.Max(1f, d.magnitude), -0.3f, 0.25f) * d.magnitude; d.Normalize(); d = Vector3.Slerp(f, d, 0.75f); float wave = Mathf.Sin(t * 2.6f) * 0.16f; R(d + u * wave, d + u * wave * 1.6f); break; }
                case WorkAct.Inspect:
                    { float a = Mathf.Sin(t * 2.2f) * 0.1f; Bend(7f); L(-u * 0.85f + f * 0.35f, f * 0.85f + u * 0.38f + r * 0.3f); R(-u * 0.8f + f * 0.4f, f * 0.8f + u * (0.4f + a) - r * (0.42f + a)); break; }
                case WorkAct.Rake:
                    { float s = Mathf.Sin(t * 2.4f) * 0.5f + 0.5f; Bend(20f + 12f * s); R(f * Mathf.Lerp(0.1f, 0.75f, s) - u * 0.8f, f * 0.8f - u * 0.5f - r * 0.2f); L(f * Mathf.Lerp(0.3f, 0.95f, s) - u * 0.6f, f * 0.9f - u * 0.45f + r * 0.2f); break; }
                case WorkAct.Drill:
                    { float j = Mathf.Sin(t * 43f) * 0.018f; Bend(8f); R(f * 0.75f - u * 0.35f + r * 0.1f, f + u * (0.22f + j) - r * 0.18f); L(f * 0.8f - u * 0.25f, f * 0.95f + u * (0.2f + j) + r * 0.3f); break; }
            }
        }
    }
}
