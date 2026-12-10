using UnityEngine;

public class ReturnFlag : MonoBehaviour
{
    [SerializeField] private float deliverRadius = 2.5f;
    [SerializeField] private float deliverHeight = 2f;

    private void Update()
    {
        MissionState mission = MissionState.Instance;
        if (mission == null)
        {
            return;
        }

        if (mission.PartCollected)
        {
            TryDeliverPart(mission);
        }

        if (mission.RunGoalReached && AnyPlayerAtFlag())
        {
            mission.CompleteRun();
        }
    }

    private void TryDeliverPart(MissionState mission)
    {
        foreach (ShipPartPickup pickup in ShipPartPickup.All)
        {
            PlayerMotor carrier = pickup.Carrier;
            if (carrier != null && IsAtFlag(carrier.transform.position))
            {
                pickup.Deliver();
                mission.DeliverPart();
                return;
            }
        }
    }

    private bool AnyPlayerAtFlag()
    {
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (IsAtFlag(player.transform.position))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsAtFlag(Vector3 position)
    {
        Vector3 offset = position - transform.position;
        float heightDifference = Mathf.Abs(offset.y);
        offset.y = 0f;
        return offset.magnitude <= deliverRadius && heightDifference <= deliverHeight;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, deliverRadius);
    }
}
