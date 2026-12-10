using System.Collections.Generic;
using UnityEngine;

public enum FacilityRoomKind
{
    Start,
    Plain,
    Pillars,
    Crates,
    Hall,
    Stairwell,
    Ladder,
    LadderTop,
    DropHole,
    Atrium,
    Pit,
    Maze,
    Platforms
}

public class FacilityRoom
{
    public int Id;
    public FacilityRoomKind Kind;
    public int Floor;
    public int Height = 1;
    public int Rotation;
    public bool IsUpperStairwell;
    public readonly List<Vector2Int> Cells = new List<Vector2Int>();

    public int TopFloor => Floor + Height - 1;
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
    public Vector2Int StartCell { get; private set; }
    public Vector2Int EndCell { get; private set; }

    private readonly FacilityRoom[,,] roomAt;
    private readonly bool[,,] active;
    private readonly HashSet<long> doorKeys = new HashSet<long>();

    private static readonly FacilityRoomKind[] FillerKinds =
    {
        FacilityRoomKind.Plain,
        FacilityRoomKind.Pillars,
        FacilityRoomKind.Crates,
        FacilityRoomKind.Maze,
        FacilityRoomKind.Platforms
    };

    private FacilityLayout(int columns, int rows, int floors, int seed)
    {
        Columns = columns;
        Rows = rows;
        Floors = floors;
        Seed = seed;
        roomAt = new FacilityRoom[columns, rows, floors];
        active = new bool[columns, rows, floors];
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

    public static FacilityLayout Generate(int seed, int columns, int rows, int floors, int hallsPerFloor, int atriums, float dropHoleChance, float extraDoorChance, int branchesPerFloor)
    {
        FacilityLayout layout = new FacilityLayout(columns, rows, floors, seed);
        System.Random random = new System.Random(seed);

        layout.CarvePath(random, branchesPerFloor);
        layout.AddRoom(FacilityRoomKind.Start, 0, 0, 1, layout.StartCell);
        layout.AddRoom(FacilityRoomKind.Start, 0, 0, 1, layout.EndCell);

        for (int floor = 0; floor < floors - 1; floor++)
        {
            if (layout.TryPickFreeCell(floor, 2, random, out Vector2Int rampCell))
            {
                int rotation = random.Next(4);
                layout.AddRoom(FacilityRoomKind.Stairwell, floor, rotation, 1, rampCell);
                FacilityRoom upper = layout.AddRoom(FacilityRoomKind.Stairwell, floor + 1, rotation, 1, rampCell);
                upper.IsUpperStairwell = true;
            }

            if (layout.TryPickFreeCell(floor, 2, random, out Vector2Int ladderCell))
            {
                int rotation = random.Next(4);
                layout.AddRoom(FacilityRoomKind.Ladder, floor, rotation, 1, ladderCell);
                layout.AddRoom(FacilityRoomKind.LadderTop, floor + 1, rotation, 1, ladderCell);
            }
        }

        for (int i = 0; i < atriums; i++)
        {
            int height = floors >= 3 && random.Next(2) == 0 ? 3 : 2;
            int baseFloor = random.Next(Mathf.Max(1, floors - height + 1));
            if (layout.TryPickFreeCell(baseFloor, height, random, out Vector2Int atriumCell))
            {
                layout.AddRoom(FacilityRoomKind.Atrium, baseFloor, random.Next(4), height, atriumCell);
            }
        }

        if (layout.TryPickFreeCell(0, 1, random, out Vector2Int pitCell))
        {
            layout.AddRoom(FacilityRoomKind.Pit, 0, random.Next(2), 1, pitCell);
        }

        for (int floor = 1; floor < floors; floor++)
        {
            if (random.NextDouble() >= dropHoleChance)
            {
                continue;
            }

            List<Vector2Int> free = layout.FreeCells(floor, 1);
            Shuffle(free, random);
            foreach (Vector2Int cell in free)
            {
                FacilityRoom below = layout.roomAt[cell.x, cell.y, floor - 1];
                if (below == null || below.Kind == FacilityRoomKind.Pit || below.Kind == FacilityRoomKind.Start)
                {
                    continue;
                }

                layout.AddRoom(FacilityRoomKind.DropHole, floor, random.Next(4), 1, cell);
                break;
            }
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
                    if (!layout.active[column, row, floor] || layout.roomAt[column, row, floor] != null)
                    {
                        continue;
                    }

                    FacilityRoomKind kind = FillerKinds[random.Next(FillerKinds.Length)];
                    layout.AddRoom(kind, floor, random.Next(4), 1, new Vector2Int(column, row));
                }
            }

            layout.ConnectFloor(floor, random, extraDoorChance);
        }

        return layout;
    }

    private void CarvePath(System.Random random, int branchesPerFloor)
    {
        int row = random.Next(Rows);
        StartCell = new Vector2Int(0, row);
        List<Vector2Int> path = new List<Vector2Int> { StartCell };

        for (int column = 1; column < Columns; column++)
        {
            if (column < Columns - 1 && random.NextDouble() < 0.45)
            {
                int step = random.Next(2) == 0 ? -1 : 1;
                if (row + step < 0 || row + step >= Rows)
                {
                    step = -step;
                }

                row += step;
                path.Add(new Vector2Int(column - 1, row));
            }

            path.Add(new Vector2Int(column, row));
        }

        EndCell = new Vector2Int(Columns - 1, row);

        for (int floor = 0; floor < Floors; floor++)
        {
            foreach (Vector2Int cell in path)
            {
                bool endColumn = cell.x == 0 || cell.x == Columns - 1;
                if (floor == 0 || !endColumn)
                {
                    active[cell.x, cell.y, floor] = true;
                }
            }

            List<Vector2Int> directions = new List<Vector2Int> { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            int added = 0;
            for (int attempt = 0; attempt < 40 && added < branchesPerFloor; attempt++)
            {
                Vector2Int from = path[random.Next(path.Count)];
                if (!active[from.x, from.y, floor] || from == StartCell || from == EndCell)
                {
                    continue;
                }

                Shuffle(directions, random);
                foreach (Vector2Int direction in directions)
                {
                    Vector2Int cell = from + direction;
                    if (cell.x <= 0 || cell.y < 0 || cell.x >= Columns - 1 || cell.y >= Rows || active[cell.x, cell.y, floor])
                    {
                        continue;
                    }

                    active[cell.x, cell.y, floor] = true;
                    added++;
                    Vector2Int further = cell + direction;
                    if (random.Next(3) == 0 && further.x > 0 && further.y >= 0 && further.x < Columns - 1 && further.y < Rows)
                    {
                        active[further.x, further.y, floor] = true;
                    }

                    break;
                }
            }
        }
    }

    private List<Vector2Int> FreeCells(int floor, int height)
    {
        List<Vector2Int> free = new List<Vector2Int>();
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                bool ok = true;
                for (int level = floor; level < floor + height; level++)
                {
                    if (level >= Floors || !active[column, row, level] || roomAt[column, row, level] != null)
                    {
                        ok = false;
                        break;
                    }
                }

                if (ok)
                {
                    free.Add(new Vector2Int(column, row));
                }
            }
        }

        return free;
    }

    private bool TryPickFreeCell(int floor, int height, System.Random random, out Vector2Int cell)
    {
        List<Vector2Int> free = FreeCells(floor, height);
        cell = Vector2Int.zero;
        if (free.Count == 0)
        {
            return false;
        }

        cell = free[random.Next(free.Count)];
        return true;
    }

    private FacilityRoom AddRoom(FacilityRoomKind kind, int floor, int rotation, int height, params Vector2Int[] cells)
    {
        FacilityRoom room = new FacilityRoom
        {
            Id = Rooms.Count,
            Kind = kind,
            Floor = floor,
            Height = height,
            Rotation = rotation
        };

        foreach (Vector2Int cell in cells)
        {
            room.Cells.Add(cell);
            for (int level = floor; level < floor + height; level++)
            {
                roomAt[cell.x, cell.y, level] = room;
            }
        }

        Rooms.Add(room);
        return room;
    }

    private void TryAddHall(int floor, System.Random random)
    {
        List<Vector2Int> free = FreeCells(floor, 1);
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

                if (!active[other.x, other.y, floor] || roomAt[other.x, other.y, floor] != null)
                {
                    continue;
                }

                AddRoom(FacilityRoomKind.Hall, floor, 0, 1, cell, other);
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
                if (here == null)
                {
                    continue;
                }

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
