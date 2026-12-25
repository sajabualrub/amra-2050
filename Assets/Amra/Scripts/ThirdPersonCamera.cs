using UnityEngine;

namespace Amra
{
    /// <summary>Orbit camera that follows the player or a vehicle and avoids clipping into buildings.</summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 5f;
        public float height = 1.6f;
        public float minDistance = 2f, maxDistance = 14f;
        public float pitch = 15f;
        public bool autoAlign;          // swing behind a moving vehicle
        public LayerMask collisionMask = Physics.DefaultRaycastLayers;

        float yaw, currentDist;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Start()
        {
            currentDist = distance;
            if (target) yaw = target.eulerAngles.y;
            LockCursor(true);
        }

        static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void SetTarget(Transform t, float dist, float h, bool align)
        {
            target = t; distance = dist; height = h; autoAlign = align;
            if (t) yaw = t.eulerAngles.y;
        }

        /// <summary>Turns the view smoothly towards a point.</summary>
        public void TurnTo(Vector3 at, float speed)
        {
            if (!target) return; Vector3 d = at - (target.position + Vector3.up * height); float k = 1f - Mathf.Exp(-speed * Time.deltaTime); yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, k); pitch = Mathf.Lerp(pitch, Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -20f, 75f), k);
        }

        void LateUpdate()
        {
            if (AmraInput.EscapePressed) LockCursor(false);
            else if (AmraInput.ClickPressed && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);
            if (!target) return;

            Vector2 look = AmraInput.Look;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -20f, 75f);
            distance = Mathf.Clamp(distance - AmraInput.Zoom * 0.01f, minDistance, maxDistance);

            if (autoAlign && look.sqrMagnitude < 0.0001f)
            {
                var rb = target.GetComponent<Rigidbody>();
                if (rb && rb.linearVelocity.magnitude > 3f)
                    yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, 2.5f * Time.deltaTime);
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = target.position + Vector3.up * height;
            Vector3 dir = rot * Vector3.back;

            float d = distance;
            int n = Physics.SphereCastNonAlloc(pivot, 0.3f, dir, hits, distance, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].transform.IsChildOf(target) || hits[i].distance <= 0f) continue;
                d = Mathf.Min(d, Mathf.Max(0.6f, hits[i].distance));
            }
            currentDist = d < currentDist ? d : Mathf.Lerp(currentDist, d, 4f * Time.deltaTime);

            transform.SetPositionAndRotation(pivot + dir * currentDist, rot);
        }
    }
}
