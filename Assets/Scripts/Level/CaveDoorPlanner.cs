using System.Collections.Generic;
using UnityEngine;

public static class CaveDoorPlanner
{
    public const float MinSpacing = 14f;

    public static List<Vector4> PickSpots(CavernLayout layout, List<CavernTunnel> doorTunnels)
    {
        doorTunnels.Clear();
        List<Vector4> spots = new List<Vector4>();
        for (int i = 0; i < layout.DoorTunnels.Count; i++)
        {
            if (spots.Count >= CaveDoorLimits.MaxDoors)
            {
                break;
            }

            CavernTunnel tunnel = layout.DoorTunnels[i];
            float along = layout.DoorAlong[i];
            float inward = along < tunnel.Length * 0.5f ? 1f : -1f;
            bool good = false;
            Vector3 point = Vector3.zero;
            float yaw = 0f;
            for (float shift = 0f; shift <= 2.01f && !good; shift += 0.5f)
            {
                good = GoodSpot(layout, tunnel, along + shift * inward, out point, out yaw);
            }

            if (!good)
            {
                continue;
            }

            Vector4 best = new Vector4(point.x, point.y, point.z, yaw);
            bool crowded = false;
            foreach (Vector4 other in spots)
            {
                if ((new Vector3(other.x, other.y, other.z) - new Vector3(best.x, best.y, best.z)).sqrMagnitude < MinSpacing * MinSpacing)
                {
                    crowded = true;
                    break;
                }
            }

            if (crowded)
            {
                continue;
            }

            spots.Add(best);
            doorTunnels.Add(tunnel);
        }

        return spots;
    }

    private static bool GoodSpot(CavernLayout layout, CavernTunnel tunnel, float s, out Vector3 point, out float yaw)
    {
        point = Vector3.zero;
        yaw = 0f;
        Vector2 flat = tunnel.PointAt(s);
        float level = tunnel.FloorAt(s);
        for (float along = -2f; along <= 2f; along += 0.5f)
        {
            if (Mathf.Abs(tunnel.FloorAt(Mathf.Clamp(s + along, 0f, tunnel.Length)) - level) > 0.05f)
            {
                return false;
            }
        }

        if (layout.InTrainCorridor(flat, 5f))
        {
            return false;
        }

        foreach (CavernChamber chamber in layout.Chambers)
        {
            if ((flat - chamber.Center).magnitude < chamber.RadiusAt(flat) + CavernLayout.MouthDepth + 1f)
            {
                return false;
            }
        }

        float floor = tunnel.FloorAt(s);
        Vector2 direction = tunnel.DirectionAt(s);
        Vector2 across = new Vector2(-direction.y, direction.x);
        for (float along = -2f; along <= 2f; along += 1f)
        {
            for (float side = -1f; side <= 1f; side += 1f)
            {
                Vector2 probe = flat + direction * along + across * side * (CaveDoorLimits.OpeningWidth * 0.5f);
                float tolerance = side == 0f ? 0.2f : CaveDoorLimits.LeafGap;
                if (!layout.IsOpenAt(probe) || Mathf.Abs(layout.SampleFloor(probe) - floor) > tolerance || layout.SampleCeiling(probe) - floor < CaveDoorLimits.OpeningHeight + 0.4f)
                {
                    return false;
                }
            }
        }

        point = new Vector3(flat.x, floor, flat.y);
        yaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        return true;
    }
}

public static class CaveDoorLimits
{
    public const int MaxDoors = 24;
    public const float OpeningWidth = 2.2f;
    public const float LeafGap = 0.3f;
    public const float OpeningHeight = 3.1f;
}
