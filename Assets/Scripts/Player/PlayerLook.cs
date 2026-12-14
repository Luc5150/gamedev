using UnityEngine;

public class PlayerLook : MonoBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private float minPitch = -89f;
    [SerializeField] private float maxPitch = 89f;

    private const float KnockedPitch = 80f;
    private const float OrbitMinPitch = -60f;
    private const float OrbitMaxPitch = 75f;
    private const float TurnToViewSpeed = 720f;

    private float pitch;
    private float orbitYaw;
    private bool wasOrbiting;
    private PlayerMotor motor;
    private PlayerGear gear;

    public bool Orbiting => wasOrbiting;
    public float OrbitYawOffset => orbitYaw;

    private void Awake()
    {
        if (input == null)
        {
            input = GetComponent<PlayerInputReader>();
        }

        motor = GetComponent<PlayerMotor>();
        gear = GetComponent<PlayerGear>();
    }

    public void ResetView()
    {
        pitch = 0f;
        orbitYaw = 0f;
        if (cameraRoot != null)
        {
            cameraRoot.localRotation = Quaternion.identity;
        }
    }

    private void OnDisable()
    {
        EndOrbit();
    }

    private void Update()
    {
        if (input == null || cameraRoot == null)
        {
            return;
        }

        Vector2 look = input.Current.Look * (motor != null ? motor.LookScale : 1f);
        bool orbit = gear != null && gear.ThirdPerson && (motor == null || !motor.IsGhost);
        if (orbit != wasOrbiting)
        {
            if (!orbit)
            {
                EndOrbit();
            }

            wasOrbiting = orbit;
        }

        if (!orbit)
        {
            transform.Rotate(0f, look.x, 0f, Space.Self);
            pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            float lying = motor != null ? motor.KnockLying : 0f;
            float shownPitch = Mathf.Lerp(pitch, KnockedPitch, lying) + (motor != null ? motor.CarryPitch * (1f - lying) : 0f);
            float roll = motor != null ? motor.CameraRoll + motor.CarryRoll * (1f - lying) : 0f;
            cameraRoot.localRotation = Quaternion.Euler(shownPitch, 0f, roll);
            if (motor != null)
            {
                motor.ViewYaw = null;
            }

            return;
        }

        orbitYaw = Mathf.DeltaAngle(0f, orbitYaw + look.x);
        pitch = Mathf.Clamp(pitch - look.y, OrbitMinPitch, OrbitMaxPitch);
        PlayerInputState state = input.Current;
        bool knocked = motor != null && (motor.IsKnockedDown || motor.IsDown || motor.Tethered);
        bool wantsFacing = !knocked && (state.Move.sqrMagnitude > 0.01f || state.Attack || state.Climb || state.Grapple || state.Interact || (motor != null && motor.IsClimbing));
        if (wantsFacing && Mathf.Abs(orbitYaw) > 0.01f)
        {
            float turn = Mathf.MoveTowards(0f, orbitYaw, TurnToViewSpeed * Time.deltaTime);
            if (state.Attack || state.Grapple || state.Interact)
            {
                turn = orbitYaw;
            }

            transform.Rotate(0f, turn, 0f, Space.Self);
            orbitYaw -= turn;
        }

        cameraRoot.localRotation = Quaternion.Euler(pitch, orbitYaw, 0f);
        if (motor != null)
        {
            motor.ViewYaw = transform.eulerAngles.y + orbitYaw;
        }
    }

    private void EndOrbit()
    {
        if (Mathf.Abs(orbitYaw) > 0.01f)
        {
            transform.Rotate(0f, orbitYaw, 0f, Space.Self);
        }

        orbitYaw = 0f;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        wasOrbiting = false;
        if (motor != null)
        {
            motor.ViewYaw = null;
        }
    }
}
