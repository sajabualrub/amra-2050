using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Arcade vehicle with raycast suspension (handles curbs smoothly).
    /// Wheel points order: FL, FR, RL, RR.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ArcadeCar : MonoBehaviour
    {
        public Transform[] wheelPoints = new Transform[4];
        public Transform[] wheelVisuals = new Transform[4];

        [Header("Suspension")]
        public float restLength = 0.3f;
        public float wheelRadius = 0.35f;
        public float springStrength = 30000f;
        public float damper = 3000f;

        [Header("Driving")]
        public float motorForce = 9000f;
        public float brakeForce = 14000f;
        public float maxSpeed = 33f;        // m/s (~120 km/h)
        public float maxReverse = 8f;
        public float maxSteer = 32f;
        public float grip = 0.5f;
        public float rollingResistance = 0.5f;
        public float downforce = 3f;

        [HideInInspector] public bool controlled;

        Rigidbody rb;
        float steer, spin;

        public float SpeedKmh => rb ? rb.linearVelocity.magnitude * 3.6f : 0f;
        public float ForwardSpeed => rb ? Vector3.Dot(rb.linearVelocity, transform.forward) : 0f;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.centerOfMass = new Vector3(0f, 0.2f, 0f);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        void Update()
        {
            if (controlled && AmraInput.ResetPressed)
            {
                transform.SetPositionAndRotation(transform.position + Vector3.up * 1.5f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 inp = controlled ? AmraInput.Move : Vector2.zero;
            bool handbrake = !controlled || AmraInput.Brake;
            float fwdSpeed = ForwardSpeed;
            float speedFactor = Mathf.Clamp01(Mathf.Abs(fwdSpeed) / maxSpeed);

            float targetSteer = inp.x * maxSteer * Mathf.Lerp(1f, 0.35f, speedFactor);
            steer = Mathf.MoveTowards(steer, targetSteer, 120f * dt);
            spin += fwdSpeed / wheelRadius * Mathf.Rad2Deg * dt;

            float quarterMass = rb.mass * 0.25f;
            for (int i = 0; i < 4; i++)
            {
                Transform w = wheelPoints[i];
                if (!w) continue;
                bool front = i < 2;
                Quaternion wheelRot = transform.rotation * (front ? Quaternion.Euler(0f, steer, 0f) : Quaternion.identity);
                Vector3 origin = w.position;
                Vector3 visualPos = origin - transform.up * restLength;

                if (Physics.Raycast(origin, -transform.up, out RaycastHit hit, restLength + wheelRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    Vector3 pv = rb.GetPointVelocity(origin);
                    float compression = restLength - (hit.distance - wheelRadius);
                    float spring = compression * springStrength - Vector3.Dot(transform.up, pv) * damper;
                    rb.AddForceAtPosition(transform.up * Mathf.Max(0f, spring), origin);

                    Vector3 right = wheelRot * Vector3.right;
                    Vector3 fwd = wheelRot * Vector3.forward;

                    // lateral grip (less on rear wheels while handbraking = drift)
                    float g = (!front && handbrake && controlled) ? grip * 0.35f : grip;
                    float sideVel = Vector3.Dot(right, pv);
                    rb.AddForceAtPosition(-right * sideVel * g * quarterMass / dt, origin);

                    float wheelFwdVel = Vector3.Dot(fwd, pv);
                    if (handbrake)
                    {
                        rb.AddForceAtPosition(-fwd * Mathf.Clamp(wheelFwdVel * quarterMass / dt, -brakeForce * 0.25f, brakeForce * 0.25f), origin);
                    }
                    else if (Mathf.Abs(inp.y) > 0.05f)
                    {
                        bool braking = Mathf.Abs(fwdSpeed) > 0.5f && Mathf.Sign(inp.y) != Mathf.Sign(fwdSpeed);
                        if (braking)
                            rb.AddForceAtPosition(-fwd * Mathf.Sign(fwdSpeed) * brakeForce * 0.25f * Mathf.Abs(inp.y), origin);
                        else
                        {
                            float limit = inp.y > 0f ? maxSpeed : maxReverse;
                            float taper = 1f - Mathf.Clamp01(Mathf.Abs(fwdSpeed) / limit);
                            rb.AddForceAtPosition(fwd * inp.y * motorForce * 0.25f * taper, origin);
                        }
                    }
                    else
                    {
                        rb.AddForceAtPosition(-fwd * wheelFwdVel * rollingResistance * quarterMass, origin);
                    }

                    visualPos = origin - transform.up * (hit.distance - wheelRadius);
                }

                if (i < wheelVisuals.Length && wheelVisuals[i])
                    wheelVisuals[i].SetPositionAndRotation(visualPos, wheelRot * Quaternion.Euler(spin, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f));
            }

            rb.AddForce(-transform.up * fwdSpeed * fwdSpeed * downforce);
        }
    }
}
