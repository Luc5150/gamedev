using System.Collections.Generic;
using UnityEngine;

public class SpawnPoint : MonoBehaviour
{
    private static readonly List<SpawnPoint> all = new List<SpawnPoint>();

    [SerializeField] private int playerIndex;
    [SerializeField] private Color gizmoColor = Color.green;

    public static IReadOnlyList<SpawnPoint> All => all;
    public int PlayerIndex => playerIndex;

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

    public static SpawnPoint GetForPlayer(int index)
    {
        if (all.Count == 0)
        {
            return null;
        }

        foreach (SpawnPoint point in all)
        {
            if (point.playerIndex == index)
            {
                return point;
            }
        }

        return all[Mathf.Abs(index) % all.Count];
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = gizmoColor;
        Vector3 bottom = transform.position;
        Gizmos.DrawWireSphere(bottom + Vector3.up * 0.5f, 0.5f);
        Gizmos.DrawWireSphere(bottom + Vector3.up * 1.5f, 0.5f);
        Vector3 chest = bottom + Vector3.up * 1f;
        Gizmos.DrawLine(chest, chest + transform.forward * 1.5f);
    }
}
