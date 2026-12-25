using UnityEngine;

namespace Amra
{
    /// <summary>Third-person on-foot movement: walk, run, jump, camera-relative.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 4f;
        public float runSpeed = 8f;
        public float jumpHeight = 1.2f;
        public float gravity = -20f;
        public float turnSpeed = 12f;

        public float CurrentSpeed { get; private set; }

        CharacterController cc;
        Transform cam;
        float verticalVel;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            var c = FindFirstObjectByType<ThirdPersonCamera>();
            if (c) cam = c.transform;
        }

        void Update()
        {
            Vector2 m = AmraInput.Move;
            float yaw = cam ? cam.eulerAngles.y : 0f;
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * new Vector3(m.x, 0f, m.y);
            Vector3 horiz = dir * (AmraInput.Sprint ? runSpeed : walkSpeed);

            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);

            if (cc.isGrounded)
            {
                if (verticalVel < 0f) verticalVel = -2f;
                if (AmraInput.JumpPressed) verticalVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            verticalVel += gravity * Time.deltaTime;

            cc.Move((horiz + Vector3.up * verticalVel) * Time.deltaTime);
            CurrentSpeed = horiz.magnitude;
        }
    }
}
