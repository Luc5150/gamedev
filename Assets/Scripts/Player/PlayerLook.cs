using UnityEngine;

public class PlayerLook : MonoBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private float minPitch = -89f;
    [SerializeField] private float maxPitch = 89f;

    private float pitch;

    private void Awake()
    {
        if (input == null)
        {
            input = GetComponent<PlayerInputReader>();
        }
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
        cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
}
