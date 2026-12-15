using System.Collections.Generic;
using UnityEngine;

public enum RoomAreaKind
{
    Raised,
    Sunken,
    Pit,
    RockPillar,
    LowCeiling
}

public class HandRoomArea
{
    public RoomAreaKind Kind;
    public float Height;
    public readonly List<Vector2> Outline = new List<Vector2>();
}

public class HandRoomDoor
{
    public Vector2 Local;
    public Vector2 Outward;
    public float Width;
    public float Floor;
}

public class HandRoomData
{
    public const float MinCeiling = 3f;

    public int Index;
    public string Name;
    public float Ceiling;
    public readonly List<Vector2> Outline = new List<Vector2>();
    public readonly List<HandRoomArea> Areas = new List<HandRoomArea>();
    public readonly List<HandRoomDoor> Doors = new List<HandRoomDoor>();
    public Vector2 Min;
    public Vector2 Max;

    public Vector2 Size => Max - Min;
    public Vector2 Middle => (Min + Max) * 0.5f;

    public void FinishBounds()
    {
        Min = new Vector2(float.MaxValue, float.MaxValue);
        Max = new Vector2(float.MinValue, float.MinValue);
        foreach (Vector2 point in Outline)
        {
            Min = Vector2.Min(Min, point);
            Max = Vector2.Max(Max, point);
        }

        foreach (HandRoomDoor door in Doors)
        {
            Sample(door.Local - door.Outward * 1.2f, out door.Floor, out _);
        }
    }

    public bool Sample(Vector2 local, out float floor, out float ceiling)
    {
        floor = 0f;
        ceiling = Ceiling;
        if (!Inside(Outline, local))
        {
            return false;
        }

        float lowCeiling = float.MaxValue;
        foreach (HandRoomArea area in Areas)
        {
            if (!Inside(area.Outline, local))
            {
                continue;
            }

            switch (area.Kind)
            {
                case RoomAreaKind.Raised:
                    floor = area.Height;
                    break;
                case RoomAreaKind.Sunken:
                case RoomAreaKind.Pit:
                    floor = -area.Height;
                    break;
                case RoomAreaKind.RockPillar:
                    return false;
                case RoomAreaKind.LowCeiling:
                    lowCeiling = area.Height;
                    break;
            }
        }

        ceiling = Mathf.Max(Ceiling, floor + MinCeiling);
        if (lowCeiling < float.MaxValue)
        {
            ceiling = floor + Mathf.Max(MinCeiling, lowCeiling);
        }

        return true;
    }

    public static bool Inside(List<Vector2> polygon, Vector2 point)
    {
        bool inside = false;
        int count = polygon.Count;
        if (count < 3)
        {
            return false;
        }

        for (int i = 0, j = count - 1; i < count; j = i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[j];
            if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    public static float RayExit(List<Vector2> polygon, Vector2 origin, Vector2 direction)
    {
        float best = float.MaxValue;
        int count = polygon.Count;
        for (int i = 0, j = count - 1; i < count; j = i++)
        {
            Vector2 a = polygon[j];
            Vector2 edge = polygon[i] - a;
            float denominator = direction.x * edge.y - direction.y * edge.x;
            if (Mathf.Abs(denominator) < 0.00001f)
            {
                continue;
            }

            Vector2 offset = a - origin;
            float t = (offset.x * edge.y - offset.y * edge.x) / denominator;
            float u = (offset.x * direction.y - offset.y * direction.x) / denominator;
            if (t > 0.01f && u >= 0f && u <= 1f)
            {
                best = Mathf.Min(best, t);
            }
        }

        return best < float.MaxValue ? best : 0f;
    }
}

public class HandPlacement
{
    public HandRoomData Data;
    public KitRoom Room;
    public Vector2 Origin;
    public int Forward;
    public float Floor;
    public CavernChamber Chamber;
    public readonly List<Vector2> WorldOutline = new List<Vector2>();
    public readonly List<HandDoorSlot> Slots = new List<HandDoorSlot>();

    public Vector2 ToWorld(Vector2 local)
    {
        return Origin + CavernLayout.Turn(local, Forward);
    }

    public Vector2 ToLocal(Vector2 world)
    {
        return CavernLayout.Turn(world - Origin, (4 - Forward) % 4);
    }

    public float Yaw => -90f * Forward;

    public bool Sample(Vector2 world, out float floor, out float ceiling)
    {
        bool open = Data.Sample(ToLocal(world), out floor, out ceiling);
        floor += Floor;
        ceiling += Floor;
        return open;
    }

    public bool InsideOutline(Vector2 world)
    {
        return HandRoomData.Inside(WorldOutline, world);
    }
}
