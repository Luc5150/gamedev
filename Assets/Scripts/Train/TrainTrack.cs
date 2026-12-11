using System.Collections.Generic;
using UnityEngine;

public class TrainTrack
{
    public const float Step = 0.5f;

    private readonly List<Vector3> points = new List<Vector3>();

    public float Length { get; private set; }
    public int Count => points.Count;

    public static TrainTrack FromLayout(CavernLayout layout)
    {
        List<Vector3> raw = new List<Vector3>();
        foreach (CavernTunnel leg in layout.RailLegs)
        {
            for (int i = 0; i < leg.Points.Count; i++)
            {
                if (raw.Count > 0 && i == 0)
                {
                    continue;
                }

                Vector2 point = leg.Points[i];
                raw.Add(new Vector3(point.x, leg.FloorAt(leg.Distances[i]), point.y));
            }
        }

        TrainTrack track = new TrainTrack();
        track.Resample(raw);
        return track;
    }

    public static TrainTrack FromPoints(List<Vector3> raw)
    {
        TrainTrack track = new TrainTrack();
        track.Resample(raw);
        return track;
    }

    public float NearestS(Vector3 position)
    {
        DistanceTo(position, out float along);
        float best = float.MaxValue;
        float result = along;
        for (float s = Mathf.Max(0f, along - 2f); s <= Mathf.Min(Length, along + 2f); s += 0.1f)
        {
            float distance = (PointAt(s) - position).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                result = s;
            }
        }

        return result;
    }

    private void Resample(List<Vector3> raw)
    {
        points.Clear();
        if (raw.Count < 2)
        {
            Length = 0f;
            return;
        }

        List<float> distances = new List<float> { 0f };
        for (int i = 1; i < raw.Count; i++)
        {
            distances.Add(distances[i - 1] + Vector3.Distance(raw[i - 1], raw[i]));
        }

        float total = distances[distances.Count - 1];
        int segment = 1;
        for (float s = 0f; s < total; s += Step)
        {
            while (segment < raw.Count - 1 && distances[segment] < s)
            {
                segment++;
            }

            float span = distances[segment] - distances[segment - 1];
            float t = span > 0.0001f ? (s - distances[segment - 1]) / span : 0f;
            points.Add(Vector3.Lerp(raw[segment - 1], raw[segment], Mathf.Clamp01(t)));
        }

        points.Add(raw[raw.Count - 1]);
        Length = (points.Count - 2) * Step + Vector3.Distance(points[points.Count - 2], points[points.Count - 1]);
    }

    public Vector3 PointAt(float s)
    {
        if (points.Count == 0)
        {
            return Vector3.zero;
        }

        float f = Mathf.Clamp(s, 0f, Length) / Step;
        int index = Mathf.Min(Mathf.FloorToInt(f), points.Count - 2);
        return Vector3.Lerp(points[index], points[index + 1], Mathf.Clamp01(f - index));
    }

    public Vector3 TangentAt(float s)
    {
        Vector3 direction = PointAt(s + 0.75f) - PointAt(s - 0.75f);
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.right;
    }

    public Vector3 FlatRightAt(float s)
    {
        Vector3 tangent = TangentAt(s);
        Vector3 right = new Vector3(tangent.z, 0f, -tangent.x);
        return right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.forward;
    }

    public float DistanceTo(Vector3 position, out float along)
    {
        float best = float.MaxValue;
        along = 0f;
        for (int i = 0; i < points.Count; i += 2)
        {
            float distance = (points[i] - position).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                along = i * Step;
            }
        }

        return Mathf.Sqrt(best);
    }
}
