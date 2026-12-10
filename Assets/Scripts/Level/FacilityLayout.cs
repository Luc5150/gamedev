using System.Collections.Generic;
using UnityEngine;

public enum FacilityRoomKind
{
    Start,
    Plain,
    Pillars,
    Crates,
    Hall,
    Stairwell
}

public class FacilityRoom
{
    public int Id;
    public FacilityRoomKind Kind;
    public int Floor;
    public int Rotation;
    public bool IsUpperStairwell;
    public readonly List<Vector2Int> Cells = new List<Vector2Int>();
}

public struct FacilityDoor
{
    public int Floor;
    public Vector2Int Cell;
    public bool AlongX;
}

public class FacilityLayout
{
    public readonly int Columns;
    public readonly int Rows;
    public readonly int Floors;
    public readonly int Seed;
    public readonly List<FacilityRoom> Rooms = new List<FacilityRoom>();
    public readonly List<FacilityDoor> Doors = new List<FacilityDoor>();

    private readonly FacilityRoom[,,] roomAt;
    private readonly HashSet<long> doorKeys = new HashSet<long>();

    private FacilityLayout(int columns, int rows, int floors, int seed)
    {
        Columns = columns;
        Rows = rows;
        Floors = floors;
        Seed = seed;
        roomAt = new FacilityRoom[columns, rows, floors];
    }

    public FacilityRoom RoomAt(int column, int row, int floor)
    {
        if (column < 0 || row < 0 || floor < 0 || column >= Columns || row >= Rows || floor >= Floors)
        {
            return null;
        }

        return roomAt[column, row, floor];
    }

    public bool HasDoor(int floor, Vector2Int cell, bool alongX)
    {
        return doorKeys.Contains(DoorKey(floor, cell, alongX));
    }

    public static FacilityLayout Generate(int seed, int columns, int rows, int stairwells, int hallsPerFloor, float extraDoorChance)
    {
        const int floors = 2;
        FacilityLayout layout = new FacilityLayout(columns, rows, floors, seed);
        System.Random random = new System.Random(seed);

        layout.AddRoom(FacilityRoomKind.Start, 0, 0, new Vector2Int(0, 0));

        List<Vector2Int> stairCandidates = new List<Vector2Int>();
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (column != 0 || row != 0)
                {
                    stairCandidates.Add(new Vector2Int(column, row));
                }
            }
        }

        Shuffle(stairCandidates, random);
        int stairCount = Mathf.Clamp(stairwells, 1, stairCandidates.Count);
        for (int i = 0; i < stairCount; i++)
        {
            int rotation = random.Next(4);
            layout.AddRoom(FacilityRoomKind.Stairwell, 0, rotation, stairCandidates[i]);
            FacilityRoom upper = layout.AddRoom(FacilityRoomKind.Stairwell, 1, rotation, stairCandidates[i]);
            upper.IsUpperStairwell = true;
        }

        for (int floor = 0; floor < floors; floor++)
        {
            for (int i = 0; i < hallsPerFloor; i++)
            {
                layout.TryAddHall(floor, random);
            }

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    if (layout.roomAt[column, row, floor] != null)
                    {
                        continue;
                    }

                    FacilityRoomKind kind = (FacilityRoomKind)((int)FacilityRoomKind.Plain + random.Next(3));
                    layout.AddRoom(kind, floor, random.Next(4), new Vector2Int(column, row));
                }
            }

            layout.ConnectFloor(floor, random, extraDoorChance);
        }

        return layout;
    }

    private FacilityRoom AddRoom(FacilityRoomKind kind, int floor, int rotation, params Vector2Int[] cells)
    {
        FacilityRoom room = new FacilityRoom
        {
            Id = Rooms.Count,
            Kind = kind,
            Floor = floor,
            Rotation = rotation
        };

        foreach (Vector2Int cell in cells)
        {
            room.Cells.Add(cell);
            roomAt[cell.x, cell.y, floor] = room;
        }

        Rooms.Add(room);
        return room;
    }

    private void TryAddHall(int floor, System.Random random)
    {
        List<Vector2Int> free = new List<Vector2Int>();
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                if (roomAt[column, row, floor] == null)
                {
                    free.Add(new Vector2Int(column, row));
                }
            }
        }

        Shuffle(free, random);
        List<Vector2Int> directions = new List<Vector2Int> { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        foreach (Vector2Int cell in free)
        {
            Shuffle(directions, random);
            foreach (Vector2Int direction in directions)
            {
                Vector2Int other = cell + direction;
                if (other.x < 0 || other.y < 0 || other.x >= Columns || other.y >= Rows)
                {
                    continue;
                }

                if (roomAt[other.x, other.y, floor] != null)
                {
                    continue;
                }

                AddRoom(FacilityRoomKind.Hall, floor, 0, cell, other);
                return;
            }
        }
    }

    private void ConnectFloor(int floor, System.Random random, float extraDoorChance)
    {
        List<FacilityDoor> candidates = new List<FacilityDoor>();
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                FacilityRoom here = roomAt[column, row, floor];
                FacilityRoom east = RoomAt(column + 1, row, floor);
                FacilityRoom north = RoomAt(column, row + 1, floor);

                if (east != null && east != here)
                {
                    candidates.Add(new FacilityDoor { Floor = floor, Cell = new Vector2Int(column, row), AlongX = true });
                }

                if (north != null && north != here)
                {
                    candidates.Add(new FacilityDoor { Floor = floor, Cell = new Vector2Int(column, row), AlongX = false });
                }
            }
        }

        Shuffle(candidates, random);

        Dictionary<int, int> groups = new Dictionary<int, int>();
        foreach (FacilityRoom room in Rooms)
        {
            groups[room.Id] = room.Id;
        }

        HashSet<long> linkedPairs = new HashSet<long>();
        List<FacilityDoor> unused = new List<FacilityDoor>();

        foreach (FacilityDoor door in candidates)
        {
            FacilityRoom a = roomAt[door.Cell.x, door.Cell.y, floor];
            FacilityRoom b = NeighbourRoom(door);
            int groupA = FindGroup(groups, a.Id);
            int groupB = FindGroup(groups, b.Id);
            if (groupA == groupB)
            {
                unused.Add(door);
                continue;
            }

            groups[groupA] = groupB;
            AddDoor(door, a, b, linkedPairs);
        }

        foreach (FacilityDoor door in unused)
        {
            FacilityRoom a = roomAt[door.Cell.x, door.Cell.y, floor];
            FacilityRoom b = NeighbourRoom(door);
            if (linkedPairs.Contains(PairKey(a, b)))
            {
                continue;
            }

            if (random.NextDouble() < extraDoorChance)
            {
                AddDoor(door, a, b, linkedPairs);
            }
        }
    }

    private void AddDoor(FacilityDoor door, FacilityRoom a, FacilityRoom b, HashSet<long> linkedPairs)
    {
        Doors.Add(door);
        doorKeys.Add(DoorKey(door.Floor, door.Cell, door.AlongX));
        linkedPairs.Add(PairKey(a, b));
    }

    private FacilityRoom NeighbourRoom(FacilityDoor door)
    {
        Vector2Int other = door.Cell + (door.AlongX ? Vector2Int.right : Vector2Int.up);
        return roomAt[other.x, other.y, door.Floor];
    }

    private static int FindGroup(Dictionary<int, int> groups, int id)
    {
        while (groups[id] != id)
        {
            id = groups[id];
        }

        return id;
    }

    private static long PairKey(FacilityRoom a, FacilityRoom b)
    {
        int low = Mathf.Min(a.Id, b.Id);
        int high = Mathf.Max(a.Id, b.Id);
        return ((long)low << 32) | (uint)high;
    }

    private static long DoorKey(int floor, Vector2Int cell, bool alongX)
    {
        return ((long)floor << 40) | ((long)cell.x << 24) | ((long)cell.y << 8) | (alongX ? 1L : 0L);
    }

    private static void Shuffle<T>(List<T> list, System.Random random)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            T temporary = list[i];
            list[i] = list[j];
            list[j] = temporary;
        }
    }
}
