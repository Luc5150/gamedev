using System.Collections.Generic;
using UnityEngine;

public class HandDoorSlot
{
    public Vector2Int Cell;
    public int Direction;
    public HandRoomDoor Door;
    public Vector2 World;
    public Vector2 Outward;
}

public partial class CavernLayout
{
    public const int MaxHandRoomsPerLevel = 3;
    private const float HandCellMargin = 6f;

    public static List<HandRoomData> HandLibrary = new List<HandRoomData>();

    public readonly List<HandPlacement> HandPlacements = new List<HandPlacement>();

    private static bool HandCellFree(KitRoom room, HashSet<KitRoom> taken)
    {
        if (room == null || room.IsRoute || taken.Contains(room) || ScaffoldPlans.IsPlanned(room.Template))
        {
            return false;
        }

        switch (room.Template)
        {
            case RoomTemplate.BoulderChase:
            case RoomTemplate.AbyssRoom:
            case RoomTemplate.Geode:
            case RoomTemplate.CrossTunnel:
            case RoomTemplate.HandMade:
                return false;
        }

        return true;
    }

    private void PlaceHandRooms(List<KitRoom> side, System.Random random)
    {
        HandPlacements.Clear();
        if (HandLibrary == null || HandLibrary.Count == 0)
        {
            return;
        }

        List<HandRoomData> order = new List<HandRoomData>(HandLibrary);
        Shuffle(order, random);
        HashSet<KitRoom> taken = new HashSet<KitRoom>();
        foreach (KitRoom room in Rooms)
        {
            if (room == CrossRoom)
            {
                taken.Add(room);
            }
        }

        int wanted = Mathf.Min(order.Count, MaxHandRoomsPerLevel);
        foreach (HandRoomData data in order)
        {
            if (HandPlacements.Count >= wanted)
            {
                break;
            }

            TryPlaceHand(data, side, taken, random);
        }
    }

    private bool TryPlaceHand(HandRoomData data, List<KitRoom> side, HashSet<KitRoom> taken, System.Random random)
    {
        List<int> turns = new List<int> { 0, 1, 2, 3 };
        Shuffle(turns, random);
        List<KitRoom> anchors = new List<KitRoom>(side);
        Shuffle(anchors, random);
        foreach (int forward in turns)
        {
            Vector2 size = forward % 2 == 0 ? data.Size : new Vector2(data.Size.y, data.Size.x);
            int wide = size.x + HandCellMargin <= Cell ? 1 : size.x + HandCellMargin <= Cell * 2f ? 2 : 0;
            int tall = size.y + HandCellMargin <= Cell ? 1 : size.y + HandCellMargin <= Cell * 2f ? 2 : 0;
            if (wide == 0 || tall == 0)
            {
                continue;
            }

            foreach (KitRoom anchor in anchors)
            {
                List<KitRoom> block = new List<KitRoom>();
                for (int dx = 0; dx < wide; dx++)
                {
                    for (int dz = 0; dz < tall; dz++)
                    {
                        KitRoom cell = RoomAt(anchor.Column + dx, anchor.Row + dz);
                        if (!HandCellFree(cell, taken))
                        {
                            block = null;
                            break;
                        }

                        block.Add(cell);
                    }

                    if (block == null)
                    {
                        break;
                    }
                }

                if (block == null)
                {
                    continue;
                }

                HandPlacement placement = BuildPlacement(data, block, forward);
                if (placement.Data.Doors.Count == 0 || CountUsableSlots(placement, block) == 0)
                {
                    continue;
                }

                CommitHand(placement, block, taken);
                return true;
            }
        }

        return false;
    }

    private HandPlacement BuildPlacement(HandRoomData data, List<KitRoom> block, int forward)
    {
        Vector2 center = Vector2.zero;
        foreach (KitRoom cell in block)
        {
            center += CellCenter(cell.Column, cell.Row);
        }

        center /= block.Count;
        HandPlacement placement = new HandPlacement
        {
            Data = data,
            Room = block[0],
            Forward = forward,
            Floor = block[0].Floor,
            Origin = center - Turn(data.Middle, forward)
        };

        foreach (Vector2 point in data.Outline)
        {
            placement.WorldOutline.Add(placement.ToWorld(point));
        }

        foreach (HandRoomDoor door in data.Doors)
        {
            Vector2 world = placement.ToWorld(door.Local);
            Vector2 outward = Turn(door.Outward, forward);
            int direction = 0;
            float best = float.MinValue;
            for (int d = 0; d < 4; d++)
            {
                float dot = Vector2.Dot(outward, DirectionVector(d));
                if (dot > best)
                {
                    best = dot;
                    direction = d;
                }
            }

            Vector2Int cell = CellIndex(world);
            KitRoom nearest = block[0];
            float nearestDistance = float.MaxValue;
            foreach (KitRoom member in block)
            {
                float distance = (CellCenter(member.Column, member.Row) - world).sqrMagnitude;
                if (member.Column == cell.x && member.Row == cell.y)
                {
                    distance = -1f;
                }

                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = member;
                }
            }

            placement.Slots.Add(new HandDoorSlot
            {
                Cell = new Vector2Int(nearest.Column, nearest.Row),
                Direction = direction,
                Door = door,
                World = world,
                Outward = outward
            });
        }

        return placement;
    }

    private int CountUsableSlots(HandPlacement placement, List<KitRoom> block)
    {
        int usable = 0;
        foreach (HandDoorSlot slot in placement.Slots)
        {
            Vector2Int step = Vector2Int.RoundToInt(DirectionVector(slot.Direction));
            KitRoom other = RoomAt(slot.Cell.x + step.x, slot.Cell.y + step.y);
            if (other != null && !block.Contains(other) && other != CrossRoom && other.Template != RoomTemplate.Station && other.Template != RoomTemplate.Dome)
            {
                usable++;
            }
        }

        return usable;
    }

    private void CommitHand(HandPlacement placement, List<KitRoom> block, HashSet<KitRoom> taken)
    {
        KitRoom main = block[0];
        main.Template = RoomTemplate.HandMade;
        main.Hand = placement;
        main.Forward = placement.Forward;
        Vector2 center = Vector2.zero;
        foreach (KitRoom cell in block)
        {
            center += CellCenter(cell.Column, cell.Row);
        }

        main.Center = center / block.Count;
        foreach (KitRoom cell in block)
        {
            taken.Add(cell);
            if (cell != main)
            {
                cell.Template = RoomTemplate.HandMade;
                cell.HandOwner = main;
                cell.Floor = main.Floor;
            }

            foreach (KitRoom other in block)
            {
                if (other == cell || cell.Merged.Contains(other))
                {
                    continue;
                }

                cell.Merged.Add(other);
                int direction = DirectionBetween(new Vector2Int(cell.Column, cell.Row), new Vector2Int(other.Column, other.Row));
                if (direction >= 0 && Mathf.Abs(cell.Column - other.Column) + Mathf.Abs(cell.Row - other.Row) == 1)
                {
                    cell.Doors[direction] = true;
                }
            }
        }

        HandPlacements.Add(placement);
    }

    private static bool IsHandRoom(KitRoom room)
    {
        return room != null && room.Main.Hand != null;
    }

    private bool HandAllows(KitRoom room, int direction)
    {
        if (!IsHandRoom(room))
        {
            return true;
        }

        foreach (HandDoorSlot slot in room.Main.Hand.Slots)
        {
            if (slot.Direction == direction && slot.Cell.x == room.Column && slot.Cell.y == room.Row)
            {
                return true;
            }
        }

        return false;
    }

    private HandDoorSlot HandSlotToward(KitRoom room, KitRoom other)
    {
        if (!IsHandRoom(room))
        {
            return null;
        }

        int direction = DirectionBetween(new Vector2Int(room.Column, room.Row), new Vector2Int(other.Column, other.Row));
        HandDoorSlot fallback = null;
        float fallbackDistance = float.MaxValue;
        foreach (HandDoorSlot slot in room.Main.Hand.Slots)
        {
            if (slot.Direction == direction && slot.Cell.x == room.Column && slot.Cell.y == room.Row)
            {
                return slot;
            }

            float distance = (slot.World - other.Center).sqrMagnitude - (slot.Direction == direction ? 10000f : 0f);
            if (distance < fallbackDistance)
            {
                fallbackDistance = distance;
                fallback = slot;
            }
        }

        return fallback;
    }

    private void AddHandPart(KitRoom room)
    {
        HandPlacement placement = room.Hand;
        float radius = 1f;
        foreach (Vector2 point in placement.WorldOutline)
        {
            radius = Mathf.Max(radius, (point - room.Center).magnitude);
        }

        Vector2 size = placement.Forward % 2 == 0 ? placement.Data.Size : new Vector2(placement.Data.Size.y, placement.Data.Size.x);
        CavernChamber chamber = new CavernChamber
        {
            Id = Chambers.Count,
            Kind = CavernChamberKind.Hand,
            Shape = CavernShape.Polygon,
            Center = room.Center,
            Radius = radius / 1.2f,
            HalfX = size.x * 0.5f,
            HalfZ = size.y * 0.5f,
            Yaw = 0f,
            Floor = placement.Floor,
            EdgeHeight = placement.Data.Ceiling,
            DomeHeight = placement.Data.Ceiling,
            Room = room,
            Hand = placement
        };

        placement.Chamber = chamber;
        Chambers.Add(chamber);
        room.Parts.Add(chamber);
    }

    private List<Vector2> HandDoorPath(Vector2 start, HandDoorSlot slotA, Vector2 end, HandDoorSlot slotB)
    {
        List<Vector2> path = new List<Vector2> { start };
        Vector2 leadA = slotA != null ? start + slotA.Outward * 3f : start;
        Vector2 leadB = slotB != null ? end + slotB.Outward * 3f : end;
        if (slotA != null)
        {
            path.Add(leadA);
        }

        const int samples = 8;
        for (int i = 1; i < samples; i++)
        {
            path.Add(Vector2.Lerp(leadA, leadB, i / (float)samples));
        }

        if (slotB != null)
        {
            path.Add(leadB);
        }

        path.Add(end);
        return path;
    }
}
