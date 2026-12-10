using UnityEngine;

public class ShipPartPickup : MonoBehaviour
{
    [SerializeField] private float pickupRadius = 1.5f;
    [SerializeField] private float spinSpeed = 90f;
    [SerializeField] private float bobHeight = 0.2f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private Transform visual;

    private Vector3 visualStartPosition;

    private void Awake()
    {
        if (visual == null)
        {
            visual = transform;
        }

        visualStartPosition = visual.localPosition;
    }

    private void Update()
    {
        visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        visual.localPosition = visualStartPosition + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;

        foreach (PlayerMotor player in PlayerMotor.All)
        {
            Vector3 offset = player.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude <= pickupRadius)
            {
                Collect();
                return;
            }
        }
    }

    private void Collect()
    {
        if (MissionState.Instance != null)
        {
            MissionState.Instance.CollectPart();
        }
        else
        {
            Debug.LogWarning("ShipPartPickup was collected but there is no MissionState in the scene.");
        }

        gameObject.SetActive(false);
    }
}
