using UnityEngine;

public class PlayerLook : MonoBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private float minPitch = -89f;
    [SerializeField] private float maxPitch = 89f;

    private float pitch;
    private PlayerMotor motor;

    private void Awake()
    {
        if (input == null)
        {
            input = GetComponent<PlayerInputReader>();
        }

        motor = GetComponent<PlayerMotor>();
    }

    private void Update()
    {
        if (input == null || cameraRoot == null)
        {
            return;
        }

        Vector2 look = input.Current.Look;
        transform.Rotate(0f, look.x, 0f, Space.Self);
        pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
        float roll = motor != null ? motor.CameraRoll : 0f;
        cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, roll);
    }
}
