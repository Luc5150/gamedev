using System.Collections.Generic;
using UnityEngine;

public class Doorway : MonoBehaviour
{
    private static readonly List<Doorway> all = new List<Doorway>();

    [SerializeField] private RoomArea roomA;
    [SerializeField] private RoomArea roomB;

    public static IReadOnlyList<Doorway> All => all;
    public RoomArea RoomA => roomA;
    public RoomArea RoomB => roomB;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetList()
    {
        all.Clear();
    }

    private void OnEnable()
    {
        if (!all.Contains(this))
        {
            all.Add(this);
        }
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    public bool Connects(RoomArea room)
    {
        return room != null && (room == roomA || room == roomB);
    }

    public RoomArea Other(RoomArea room)
    {
        return room == roomA ? roomB : roomA;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position + Vector3.up, 0.5f);
        if (roomA != null)
        {
            Gizmos.DrawLine(transform.position + Vector3.up, roomA.transform.position + Vector3.up);
        }

        if (roomB != null)
        {
            Gizmos.DrawLine(transform.position + Vector3.up, roomB.transform.position + Vector3.up);
        }
    }
}
