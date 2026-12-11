using UnityEngine;

public class ElementLoot : MonoBehaviour
{
    private const float PickupRadius = 1.3f;
    private const float PickupHeight = 2f;
    private const float SpinSpeed = 90f;
    private const float BobHeight = 0.12f;
    private const float BobSpeed = 2.5f;

    private Transform visual;
    private Vector3 visualStart;
    private int index;
    private int points;
    private bool collected;

    public void Configure(int lootIndex, int lootPoints, Transform lootVisual)
    {
        index = lootIndex;
        points = lootPoints;
        visual = lootVisual;
        visualStart = visual.localPosition;
    }

    private void Update()
    {
        if (visual != null)
        {
            visual.Rotate(0f, SpinSpeed * Time.deltaTime, 0f, Space.World);
            visual.localPosition = visualStart + Vector3.up * Mathf.Sin((Time.time + index) * BobSpeed) * BobHeight;
        }

        if (collected || !Net.IsServer)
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
            if (offset.magnitude <= PickupRadius && heightDifference <= PickupHeight)
            {
                collected = true;
                ElementalPuzzles.ReportLoot(index, points);
                return;
            }
        }
    }
}
