using System.Collections.Generic;
using UnityEngine;

public class RoomArea : MonoBehaviour
{
    private static readonly List<RoomArea> all = new List<RoomArea>();

    [SerializeField] private Vector3 size = new Vector3(20f, 4f, 20f);

    public static IReadOnlyList<RoomArea> All => all;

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

    public bool Contains(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        return Mathf.Abs(offset.x) <= size.x * 0.5f && Mathf.Abs(offset.z) <= size.z * 0.5f;
    }

    public static RoomArea Find(Vector3 point)
    {
        foreach (RoomArea room in all)
        {
            if (room.Contains(point))
            {
                return room;
            }
        }

        return null;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.6f, 1f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * size.y * 0.5f, size);
    }
}
