using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public static class CollisionAudit
{
    public static string LastSummary { get; private set; } = "";

    private static readonly string[] IgnoredNames = { "TrackPillar", "TrackBeam", "TrackBufferStop", "TrackBed", "AbyssKillZone" };

    public static string Run()
    {
        TeamTrain train = TeamTrain.Current;
        StringBuilder report = new StringBuilder();
        report.AppendLine("COLLISION AUDIT " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        int problems = 0;
        if (train == null || train.MainTrack == null)
        {
            LastSummary = "Collision audit: start a run first (no train in this level).";
            return LastSummary;
        }

        Dictionary<string, string> hits = new Dictionary<string, string>();
        Dictionary<string, int> counts = new Dictionary<string, int>();
        Sweep(train, train.MainTrack, "main track", hits, counts);
        if (train.KnownTrack != null)
        {
            Sweep(train, train.KnownTrack, "known track", hits, counts);
        }

        report.AppendLine();
        report.AppendLine("THINGS INSIDE THE TRAIN'S PATH (the train would drive through them):");
        foreach (KeyValuePair<string, string> hit in hits)
        {
            report.AppendLine("  " + hit.Key + "  x" + counts[hit.Key] + "  first at " + hit.Value);
            problems++;
        }

        if (hits.Count == 0)
        {
            report.AppendLine("  none");
        }

        report.AppendLine();
        report.AppendLine("LOOT STUCK INSIDE SOLID THINGS:");
        int stuck = 0;
        foreach (LootItem item in Object.FindObjectsByType<LootItem>(FindObjectsSortMode.None))
        {
            Collider own = item.GetComponentInChildren<Collider>();
            Vector3 center = own != null ? own.bounds.center : item.transform.position;
            foreach (Collider other in Physics.OverlapSphere(center, 0.12f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (other.transform.IsChildOf(item.transform) || other.attachedRigidbody != null && !other.attachedRigidbody.isKinematic)
                {
                    continue;
                }

                report.AppendLine("  " + item.name + " inside " + other.name + " at " + Format(center));
                stuck++;
                break;
            }
        }

        if (stuck == 0)
        {
            report.AppendLine("  none");
        }

        problems += stuck;
        string path = Path.Combine(Application.persistentDataPath, "collision_audit.txt");
        File.WriteAllText(path, report.ToString());
        Debug.Log(report.ToString());
        LastSummary = "Collision audit: " + hits.Count + " things in the train path, " + stuck + " stuck loot. Report: " + path;
        return LastSummary;
    }

    private static void Sweep(TeamTrain train, TrainTrack track, string label, Dictionary<string, string> hits, Dictionary<string, int> counts)
    {
        for (float s = 0f; s <= track.Length; s += 1f)
        {
            Vector3 point = track.PointAt(s);
            Vector3 tangent = track.TangentAt(s);
            if (tangent.sqrMagnitude < 0.0001f)
            {
                continue;
            }

            Quaternion facing = Quaternion.LookRotation(tangent);
            Vector3 center = point + Vector3.up * 2.2f;
            Vector3 half = new Vector3(1.45f, 1.6f, 0.5f);
            foreach (Collider other in Physics.OverlapBox(center, half, facing, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Ignored(train, other))
                {
                    continue;
                }

                string key = label + ": " + PathOf(other.transform);
                if (!hits.ContainsKey(key))
                {
                    hits[key] = Format(other.ClosestPoint(center)) + " (track s " + s.ToString("F0") + ")";
                    counts[key] = 0;
                }

                counts[key]++;
            }
        }
    }

    private static bool Ignored(TeamTrain train, Collider other)
    {
        if (other.transform.IsChildOf(train.transform) || other is MeshCollider || other is CharacterController)
        {
            return true;
        }

        if (other.attachedRigidbody != null && !other.attachedRigidbody.isKinematic)
        {
            return true;
        }

        if (other.GetComponentInParent<PlayerMotor>() != null || other.GetComponentInParent<EnemyHealth>() != null || other.GetComponentInParent<LootItem>() != null)
        {
            return true;
        }

        foreach (string name in IgnoredNames)
        {
            if (other.name.StartsWith(name))
            {
                return true;
            }
        }

        return false;
    }

    private static string PathOf(Transform t)
    {
        string path = t.name;
        if (t.parent != null)
        {
            path = t.parent.name + "/" + path;
        }

        return path;
    }

    private static string Format(Vector3 p)
    {
        return "(" + p.x.ToString("F1") + ", " + p.y.ToString("F1") + ", " + p.z.ToString("F1") + ")";
    }
}
