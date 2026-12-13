using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public static class EnemyRoam
{
    private static readonly List<Vector3> points = new List<Vector3>();

    public static IReadOnlyList<Vector3> Points => points;

    public static void Clear()
    {
        points.Clear();
    }

    public static void Add(Vector3 point)
    {
        points.Add(point);
    }

    public static bool TryPick(Vector3 from, float minDistance, out Vector3 point, float maxDistance = float.MaxValue)
    {
        point = from;
        if (points.Count == 0)
        {
            return false;
        }

        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector3 candidate = points[Random.Range(0, points.Count)];
            Vector3 offset = candidate - from;
            offset.y = 0f;
            if ((offset.magnitude < minDistance || offset.magnitude > maxDistance) && attempt < 7)
            {
                continue;
            }

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 6f, NavMesh.AllAreas))
            {
                point = hit.position;
                return true;
            }
        }

        return false;
    }

    public static List<Vector3> Tour(Vector3 from, int count)
    {
        List<Vector3> tour = new List<Vector3>();
        Vector3 last = from;
        for (int i = 0; i < count; i++)
        {
            if (TryPick(last, 30f, out Vector3 next))
            {
                tour.Add(next);
                last = next;
            }
        }

        return tour;
    }
}
