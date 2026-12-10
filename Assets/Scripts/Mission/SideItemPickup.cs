using UnityEngine;

public class SideItemPickup : MonoBehaviour
{
    [SerializeField] private int points = 1;
    [SerializeField] private float pickupRadius = 1.3f;
    [SerializeField] private float pickupHeight = 2f;
    [SerializeField] private float spinSpeed = 120f;
    [SerializeField] private float bobHeight = 0.15f;
    [SerializeField] private float bobSpeed = 3f;
    [SerializeField] private Transform visual;

    private Vector3 visualStartPosition;
    private float bobOffset;

    public void Configure(Transform itemVisual)
    {
        visual = itemVisual;
        visualStartPosition = visual.localPosition;
    }

    private void Start()
    {
        if (visual == null)
        {
            visual = transform;
        }

        visualStartPosition = visual.localPosition;
        bobOffset = Random.value * 10f;
    }

    private void Update()
    {
        visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        visual.localPosition = visualStartPosition + Vector3.up * Mathf.Sin((Time.time + bobOffset) * bobSpeed) * bobHeight;

        foreach (PlayerMotor player in PlayerMotor.All)
        {
            Vector3 offset = player.transform.position - transform.position;
            float heightDifference = Mathf.Abs(offset.y);
            offset.y = 0f;
            if (offset.magnitude <= pickupRadius && heightDifference <= pickupHeight)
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
            MissionState.Instance.AddScore(points);
        }

        Destroy(gameObject);
    }
}
