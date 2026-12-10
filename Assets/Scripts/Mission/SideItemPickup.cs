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
    private bool collected;

    public int Index { get; private set; }

    public void Configure(Transform itemVisual, int index)
    {
        visual = itemVisual;
        visualStartPosition = visual.localPosition;
        Index = index;
        bobOffset = index * 1.7f;
    }

    private void Update()
    {
        if (visual != null)
        {
            visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            visual.localPosition = visualStartPosition + Vector3.up * Mathf.Sin((Time.time + bobOffset) * bobSpeed) * bobHeight;
        }

        if (collected || !Net.IsServer || RunDirector.Instance == null)
        {
            return;
        }

        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (player.IsDown || player.IsGhost)
            {
                continue;
            }

            Vector3 offset = player.transform.position - transform.position;
            float heightDifference = Mathf.Abs(offset.y);
            offset.y = 0f;
            if (offset.magnitude <= pickupRadius && heightDifference <= pickupHeight)
            {
                collected = true;
                RunDirector.Instance.ReportSideItemCollected(Index, points);
                return;
            }
        }
    }
}
