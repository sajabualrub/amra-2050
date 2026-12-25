using UnityEngine;

namespace Amra
{
    /// <summary>Lets the player get in/out of nearby vehicles (F key / gamepad Y).</summary>
    [RequireComponent(typeof(PlayerController))]
    public class VehicleInteraction : MonoBehaviour
    {
        public float enterRange = 5f;
        public float maxExitSpeedKmh = 15f;

        public ArcadeCar NearbyCar { get; private set; }
        public ArcadeCar Current { get; private set; }
        public bool InVehicle => Current != null;

        PlayerController pc;
        CharacterController cc;
        ThirdPersonCamera cam;

        void Awake()
        {
            pc = GetComponent<PlayerController>();
            cc = GetComponent<CharacterController>();
            cam = FindFirstObjectByType<ThirdPersonCamera>();
        }

        void Update()
        {
            if (Current == null)
            {
                NearbyCar = null;
                float best = enterRange;
                foreach (var c in FindObjectsByType<ArcadeCar>(FindObjectsSortMode.None))
                {
                    float d = Vector3.Distance(transform.position, c.transform.position);
                    if (d < best) { best = d; NearbyCar = c; }
                }
                if (NearbyCar && AmraInput.InteractPressed) Enter(NearbyCar);
            }
            else
            {
                transform.position = Current.transform.position;
                if (AmraInput.InteractPressed && Current.SpeedKmh < maxExitSpeedKmh) Exit();
            }
        }

        void Enter(ArcadeCar car)
        {
            Current = car;
            car.controlled = true;
            pc.enabled = false;
            cc.enabled = false;
            SetVisible(false);
            if (cam) cam.SetTarget(car.transform, 8f, 1.8f, true);
        }

        void Exit()
        {
            var car = Current;
            Current = null;
            car.controlled = false;
            transform.SetPositionAndRotation(car.transform.position - car.transform.right * 2.3f + Vector3.up * 0.6f,
                Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f));
            cc.enabled = true;
            pc.enabled = true;
            SetVisible(true);
            if (cam) cam.SetTarget(transform, 5f, 1.6f, false);
        }

        void SetVisible(bool v)
        {
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = v;
        }
    }
}
