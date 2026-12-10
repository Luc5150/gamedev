using UnityEngine;

public class PartSpawner : MonoBehaviour
{
    [SerializeField] private ShipPartPickup pickup;
    [SerializeField] private Transform[] spawnPoints;

    private int lastIndex = -1;

    public void Configure(ShipPartPickup partPickup, Transform[] points)
    {
        pickup = partPickup;
        spawnPoints = points;
    }

    private void Start()
    {
        if (MissionState.Instance != null)
        {
            MissionState.Instance.PartDelivered += SpawnNext;
        }

        SpawnNext();
    }

    private void OnDestroy()
    {
        if (MissionState.Instance != null)
        {
            MissionState.Instance.PartDelivered -= SpawnNext;
        }
    }

    private void SpawnNext()
    {
        if (pickup == null || spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("PartSpawner needs a pickup and at least one spawn point.");
            return;
        }

        int index = Random.Range(0, spawnPoints.Length);
        if (spawnPoints.Length > 1 && index == lastIndex)
        {
            index = (index + Random.Range(1, spawnPoints.Length)) % spawnPoints.Length;
        }

        lastIndex = index;
        pickup.PlaceAt(spawnPoints[index].position);
        Debug.Log("A new ship part appeared in " + spawnPoints[index].name + ".");
    }

    private void OnDrawGizmos()
    {
        if (spawnPoints == null)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        foreach (Transform point in spawnPoints)
        {
            if (point != null)
            {
                Gizmos.DrawWireCube(point.position + Vector3.up, Vector3.one * 0.6f);
            }
        }
    }
}
