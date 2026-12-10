using UnityEngine;

public class ReturnFlag : MonoBehaviour
{
    [SerializeField] private float deliverRadius = 2.5f;

    private void Update()
    {
        if (MissionState.Instance == null || !MissionState.Instance.PartCollected)
        {
            return;
        }

        foreach (ShipPartPickup pickup in ShipPartPickup.All)
        {
            PlayerMotor carrier = pickup.Carrier;
            if (carrier == null)
            {
                continue;
            }

            Vector3 offset = carrier.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude <= deliverRadius)
            {
                pickup.Deliver();
                MissionState.Instance.DeliverPart();
                return;
            }
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, deliverRadius);
    }
}
