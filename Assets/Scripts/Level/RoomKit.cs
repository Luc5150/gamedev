using System.Collections.Generic;
using UnityEngine;

public partial class CavernLayout
{
    private const float HalfCell = Cell * 0.5f;
    public const int RowA = 1;
    public const int RowB = 3;
    public const int MiddleRow = 2;
    public const float MaxLegDrop = 13f;
    public const float EndFloor = 0f;
    public const float StationEnd = 9f;
    public const float TollLead = 38f;
    private const float RailEdge = RailWidth * 0.5f - 0.4f;
    private const float OverlapDistance = 7f;
    private const float StopWidth = 13f;
    private const float SideRoomScale = 0.97f;
    private KitRoom[,] grid;

    public KitRoom CrossRoom { get; private set; }
    public readonly List<CavernTunnel> CrossLegs = new List<CavernTunnel>();
    public readonly List<Vector3> MainRailPoints = new List<Vector3>();
    public readonly List<Vector3> KnownRailPoints = new List<Vector3>();
    public readonly List<Vector3> PassengerPoints = new List<Vector3>();
    public readonly List<Vector3> TollPoints = new List<Vector3>();
    public Vector3 JunctionPoint { get; private set; }
    public Vector3 MergePoint { get; private set; }
    public Vector3 TopEndPoint { get; private set; }
    public Vector3 StationStopPoint { get; private set; }
    public Vector3 ChuteGatePoint { get; private set; }
    public Vector3 ChuteEndPoint { get; private set; }
    public Vector3 VipGatePoint { get; private set; }
    private readonly List<Vector2> mainPath = new List<Vector2>();

    public static Vector2 Turn(Vector2 v, int quarterTurns)
    {
        switch (((quarterTurns % 4) + 4) % 4)
        {
            case 1: return new Vector2(-v.y, v.x);
            case 2: return new Vector2(-v.x, -v.y);
            case 3: return new Vector2(v.y, -v.x);
            default: return v;
        }
    }

    public static Vector2 DirectionVector(int direction)
    {
        return Turn(Vector2.right, direction);
    }

    public static Vector2 CellCenter(int column, int row)
    {
        return new Vector2(Margin + Cell * (column + 0.5f), Margin + Cell * (row + 0.5f));
    }

    public KitRoom RoomAt(int column, int row)
    {
        if (grid == null || column < 0 || row < 0 || column >= GridColumns || row >= GridRows)
        {
            return null;
        }

        return grid[column, row];
    }

    public KitRoom RoomContaining(Vector2 point)
    {
        foreach (KitRoom room in Rooms)
        {
            if (room.Contains(point))
            {
                return room;
            }
        }

        return null;
    }

    private static void AddArm(List<Vector2Int> cells, int armRow, int outerRow, bool eastward, System.Random random)
    {
        int last = GridColumns - 1;
        int detourStart = -1;
        int detourLength = 0;
        if (random.Next(100) < 65)
        {
            detourLength = 1 + random.Next(last >= 6 ? 2 : 1);
            detourStart = 2 + random.Next(Mathf.Max(1, last - 2 - detourLength - 1));
        }

        List<Vector2Int> arm = new List<Vector2Int>();
        int column = 0;
        while (column <= last)
        {
            if (column == detourStart)
            {
                arm.Add(new Vector2Int(column, armRow));
                for (int c = column; c <= column + detourLength; c++)
                {
                    arm.Add(new Vector2Int(c, outerRow));
                }

                column += detourLength;
                arm.Add(new Vector2Int(column, armRow));
                column++;
                continue;
            }

            arm.Add(new Vector2Int(column, armRow));
            column++;
        }

        if (!eastward)
        {
            arm.Reverse();
        }

        cells.AddRange(arm);
    }

    private List<Vector2Int> RouteCells(System.Random random)
    {
        List<Vector2Int> cells = new List<Vector2Int>();
        AddArm(cells, RowA, 0, true, random);
        for (int row = RowA + 1; row < RowB; row++)
        {
            cells.Add(new Vector2Int(GridColumns - 1, row));
        }

        AddArm(cells, RowB, RowB + 1, false, random);
        int ending = random.Next(3);
        if (ending == 0)
        {
            cells.Add(new Vector2Int(0, MiddleRow));
        }
        else if (ending == 2)
        {
            cells.Add(new Vector2Int(0, RowB + 1));
        }

        StationTwoBend = ending == 0 ? -1 : (ending == 2 ? 1 : 0);
        return cells;
    }

    public int StationTwoBend { get; private set; }
    public int DomeIndex { get; private set; }
    public int MergeIndex { get; private set; }
    public float TotalDrop { get; private set; }

    private float[] RouteFloors(List<Vector2Int> cells, System.Random random)
    {
        int count = cells.Count;
        int legs = count - 1;
        float[] drops = new float[legs];
        float[] weights = new float[legs];
        bool[] free = new bool[legs];
        TotalDrop = Range(random, 58f, 72f);
        float remaining = TotalDrop;
        for (int i = 0; i < legs; i++)
        {
            if (i == 0 || i == legs - 1)
            {
                drops[i] = 8f;
                remaining -= drops[i];
            }
            else if (i == DomeIndex || i + 1 == DomeIndex)
            {
                drops[i] = 1.2f;
                remaining -= drops[i];
            }
            else
            {
                free[i] = true;
                int roll = random.Next(100);
                weights[i] = roll < 30 ? 0.08f : (roll < 70 ? 1f : 2.6f);
            }
        }

        for (int pass = 0; pass < 6 && remaining > 0.01f; pass++)
        {
            float sum = 0f;
            for (int i = 0; i < legs; i++)
            {
                if (free[i] && drops[i] < MaxLegDrop)
                {
                    sum += weights[i];
                }
            }

            if (sum <= 0f)
            {
                break;
            }

            float handed = 0f;
            for (int i = 0; i < legs; i++)
            {
                if (!free[i] || drops[i] >= MaxLegDrop)
                {
                    continue;
                }

                float add = Mathf.Min(remaining * weights[i] / sum, MaxLegDrop - drops[i]);
                drops[i] += add;
                handed += add;
            }

            remaining -= handed;
            for (int i = 0; i < legs; i++)
            {
                if (free[i] && weights[i] < 0.5f)
                {
                    weights[i] = Mathf.Max(weights[i], 0.3f);
                }
            }
        }

        float[] floors = new float[count];
        floors[count - 1] = EndFloor;
        for (int i = legs - 1; i >= 0; i--)
        {
            floors[i] = floors[i + 1] + drops[i];
        }

        TotalDrop = floors[0] - EndFloor;
        return floors;
    }

    private static int DirectionBetween(Vector2Int from, Vector2Int to)
    {
        Vector2Int step = to - from;
        if (step.x > 0)
        {
            return 0;
        }

        if (step.y > 0)
        {
            return 1;
        }

        return step.x < 0 ? 2 : 3;
    }

    private static bool IsChamberRoom(KitRoom room)
    {
        return room != null && room.Parts.Count > 0;
    }

    private void BuildRoomKit(System.Random random)
    {
        grid = new KitRoom[GridColumns, GridRows];
        PlaceRouteRooms(random);
        PlaceSideRooms(random);
        CountHops();
        LinkStrandedRooms();
        CountHops();

        foreach (KitRoom room in Rooms)
        {
            BuildRoomParts(room, random);
        }

        BuildMergeHalls(random);

        BuildRail();
        BuildRoutePoints();
        ConnectDoorways(random);
        SealUnusedDoorways(random);
        PlanDoorLandings(new System.Random(Seed ^ 0x5A17D00B));
    }

    public readonly List<CavernTunnel> DoorTunnels = new List<CavernTunnel>();
    public readonly List<float> DoorAlong = new List<float>();

    private const float DoorLanding = 4.6f;
    private const float DoorMaxSlope = 0.5f;

    private float ChamberGap(Vector2 point)
    {
        float gap = float.MaxValue;
        foreach (CavernChamber chamber in Chambers)
        {
            gap = Mathf.Min(gap, (point - chamber.Center).magnitude - chamber.RadiusAt(point));
        }

        return gap;
    }

    private bool DoorPointClear(CavernTunnel tunnel, float s)
    {
        Vector2 point = tunnel.PointAt(s);
        return ChamberGap(point) >= MouthDepth + 1.6f && !InTrainCorridor(point, 5f);
    }

    private void PlanDoorLandings(System.Random random)
    {
        DoorTunnels.Clear();
        DoorAlong.Clear();
        List<CavernTunnel> order = new List<CavernTunnel>(Tunnels);
        Shuffle(order, random);
        foreach (CavernTunnel tunnel in order)
        {
            bool startSide = random.Next(2) == 0;
            if (tunnel.Rail || tunnel.Rift || tunnel.Cliff || tunnel.Profile != null || tunnel == RavineBypass || tunnel.Width > 6.5f || tunnel.Length < 10f || tunnel.Headroom < CaveDoorLimits.OpeningHeight + 0.5f)
            {
                continue;
            }

            float fromStart = -1f;
            for (float s = 1f; s < tunnel.Length - 1f; s += 0.5f)
            {
                if (DoorPointClear(tunnel, s) && DoorPointClear(tunnel, s + 1.5f))
                {
                    fromStart = s + 0.5f;
                    break;
                }
            }

            float fromEnd = -1f;
            for (float s = tunnel.Length - 1f; s > 1f; s -= 0.5f)
            {
                if (DoorPointClear(tunnel, s) && DoorPointClear(tunnel, s - 1.5f))
                {
                    fromEnd = s - 0.5f;
                    break;
                }
            }

            float rise = Mathf.Abs(tunnel.FloorTo - tunnel.FloorFrom);
            bool flat = rise < 0.05f;
            bool startOk = fromStart > 0f && (flat || (tunnel.RampEnd - Mathf.Max(tunnel.RampStart, fromStart + DoorLanding) > 0.5f && rise / (tunnel.RampEnd - Mathf.Max(tunnel.RampStart, fromStart + DoorLanding)) <= DoorMaxSlope));
            bool endOk = fromEnd > 0f && (flat || (Mathf.Min(tunnel.RampEnd, fromEnd - DoorLanding) - tunnel.RampStart > 0.5f && rise / (Mathf.Min(tunnel.RampEnd, fromEnd - DoorLanding) - tunnel.RampStart) <= DoorMaxSlope));
            if (startOk && endOk)
            {
                endOk = !startSide;
                startOk = startSide;
            }

            if (startOk)
            {
                if (!flat)
                {
                    tunnel.RampStart = Mathf.Max(tunnel.RampStart, fromStart + DoorLanding);
                }

                DoorTunnels.Add(tunnel);
                DoorAlong.Add(fromStart);
            }
            else if (endOk)
            {
                if (!flat)
                {
                    tunnel.RampEnd = Mathf.Min(tunnel.RampEnd, fromEnd - DoorLanding);
                }

                DoorTunnels.Add(tunnel);
                DoorAlong.Add(fromEnd);
            }
        }
    }

    private void LinkStrandedRooms()
    {
        foreach (KitRoom room in Rooms)
        {
            if (room.Hops >= 0)
            {
                continue;
            }

            for (int direction = 0; direction < 4; direction++)
            {
                Vector2Int step = Vector2Int.RoundToInt(DirectionVector(direction));
                KitRoom other = RoomAt(room.Column + step.x, room.Row + step.y);
                if (other == null || !other.IsRoute || other.Template == RoomTemplate.Station || other.Template == RoomTemplate.Dome)
                {
                    continue;
                }

                room.Doors[direction] = true;
                other.Doors[(direction + 2) % 4] = true;
                break;
            }
        }
    }

    private void CountHops()
    {
        Queue<KitRoom> queue = new Queue<KitRoom>();
        foreach (KitRoom room in Rooms)
        {
            room.Hops = room.IsRoute || room == CrossRoom ? 0 : -1;
            if (room.Hops == 0)
            {
                queue.Enqueue(room);
            }
        }

        while (queue.Count > 0)
        {
            KitRoom room = queue.Dequeue();
            for (int direction = 0; direction < 4; direction++)
            {
                if (!room.Doors[direction])
                {
                    continue;
                }

                Vector2Int step = Vector2Int.RoundToInt(DirectionVector(direction));
                KitRoom other = RoomAt(room.Column + step.x, room.Row + step.y);
                if (other == null || other.Hops >= 0 || !other.Doors[(direction + 2) % 4])
                {
                    continue;
                }

                other.Hops = room.Hops + 1;
                queue.Enqueue(other);
            }
        }
    }

    private void PlaceRouteRooms(System.Random random)
    {
        List<Vector2Int> cells = RouteCells(random);
        int last = cells.Count - 1;
        DomeIndex = cells.IndexOf(new Vector2Int(GridColumns - 1, MiddleRow));
        MergeIndex = cells.LastIndexOf(new Vector2Int(1, RowB));
        int junctionIndex = cells.IndexOf(new Vector2Int(1, RowA));
        float[] floors = RouteFloors(cells, random);
        int stopA = Mathf.Max(junctionIndex + 1, DomeIndex - 4);
        int stopB = Mathf.Min(MergeIndex - 1, DomeIndex + 4);
        bool[] riftUsed = new bool[2];

        for (int i = 0; i < cells.Count; i++)
        {
            Vector2Int cell = cells[i];
            int incoming = i > 0 ? DirectionBetween(cells[i - 1], cell) : DirectionBetween(cell, cells[i + 1]);
            int outgoing = i < last ? DirectionBetween(cell, cells[i + 1]) : incoming;
            KitRoom room = new KitRoom
            {
                Column = cell.x,
                Row = cell.y,
                Center = CellCenter(cell.x, cell.y),
                Floor = floors[i],
                RouteIndex = i,
                Forward = incoming
            };

            if (i == 0 || i == last)
            {
                room.Template = RoomTemplate.Station;
            }
            else if (i == junctionIndex || i == MergeIndex)
            {
                room.Template = RoomTemplate.Junction;
            }
            else if (incoming != outgoing)
            {
                room.Template = RoomTemplate.Bend;
                room.LeftTurn = outgoing == (incoming + 1) % 4;
            }
            else if (i == DomeIndex)
            {
                room.Template = RoomTemplate.Dome;
            }
            else
            {
                int arm = i < DomeIndex ? 0 : 1;
                int fromEnd = Mathf.Min(i, last - i);
                bool stopCell = Mathf.Abs(i - stopA) <= 1 || Mathf.Abs(i - stopB) <= 1 || Mathf.Abs(i - DomeIndex) <= 1;
                bool steep = Mathf.Abs(floors[i - 1] - floors[i]) > 4f || Mathf.Abs(floors[i] - floors[i + 1]) > 4f;
                if (!riftUsed[arm] && fromEnd >= 3 && !stopCell && !steep && random.Next(4) == 0)
                {
                    riftUsed[arm] = true;
                    room.Template = RoomTemplate.RiftCrossing;
                }
                else
                {
                    room.Template = RoomTemplate.Passage;
                }
            }

            AddRoom(room);
            Route.Add(room);
            if (i > 0)
            {
                room.Doors[(incoming + 2) % 4] = true;
            }

            if (i < last)
            {
                room.Doors[outgoing] = true;
            }
        }

        if (TrainEvents.FromSeed(Seed) == TrainEventKind.Ravine && !riftUsed[0] && !riftUsed[1])
        {
            int offset = Route.Count - cells.Count;
            bool forced = false;
            for (int pass = 0; pass < 2 && !forced; pass++)
            {
                for (int i = 2; i < cells.Count - 2; i++)
                {
                    KitRoom room = Route[offset + i];
                    int fromEnd = Mathf.Min(i, last - i);
                    bool stopCell = pass == 0 ? (Mathf.Abs(i - stopA) <= 1 || Mathf.Abs(i - stopB) <= 1 || Mathf.Abs(i - DomeIndex) <= 1) : (i == stopA || i == stopB || Mathf.Abs(i - DomeIndex) <= 1);
                    float steepLimit = pass == 0 ? 4f : 7f;
                    bool steep = Mathf.Abs(floors[i - 1] - floors[i]) > steepLimit || Mathf.Abs(floors[i] - floors[i + 1]) > steepLimit;
                    if (room.Template == RoomTemplate.Passage && fromEnd >= (pass == 0 ? 3 : 2) && !stopCell && !steep)
                    {
                        room.Template = RoomTemplate.RiftCrossing;
                        forced = true;
                        break;
                    }
                }
            }
        }

        StopIndexA = stopA;
        StopIndexB = stopB;
    }

    public int BrokenBridges { get; private set; }
    public int StopIndexA { get; private set; }
    public int StopIndexB { get; private set; }

    private bool Free(int column, int row)
    {
        return RoomAt(column, row) == null && column >= 0 && row >= 0 && column < GridColumns && row < GridRows;
    }

    private void AddRoom(KitRoom room)
    {
        grid[room.Column, room.Row] = room;
        Rooms.Add(room);
    }

    private static RoomTemplate TakeTemplate(List<RoomTemplate> pool, System.Random random, bool allowChase)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            int index = random.Next(pool.Count);
            RoomTemplate pick = pool[index];
            if (pick == RoomTemplate.BoulderChase && !allowChase)
            {
                continue;
            }

            if (pick == RoomTemplate.BoulderChase || pick == RoomTemplate.AbyssRoom)
            {
                pool.RemoveAt(index);
            }

            return pick;
        }

        return RoomTemplate.BoulderField;
    }

    private const float MaxLinkRise = 12f;

    private struct MazeLink
    {
        public KitRoom A;
        public KitRoom B;
        public int Direction;
        public float Weight;
    }

    private static bool CanLinkRoute(KitRoom room)
    {
        return room != null && room.IsRoute && room.Template != RoomTemplate.Station && room.Template != RoomTemplate.Dome && room.Template != RoomTemplate.RiftCrossing;
    }

    private void PlaceSideRooms(System.Random random)
    {
        KitRoom crossSouth = RoomAt(1, RowA);
        KitRoom crossNorth = RoomAt(1, RowB);
        CrossRoom = new KitRoom
        {
            Column = 1,
            Row = MiddleRow,
            Center = CellCenter(1, MiddleRow),
            Floor = (crossSouth.Floor + crossNorth.Floor) * 0.5f,
            Template = RoomTemplate.CrossTunnel,
            Forward = 1
        };
        CrossRoom.Doors[1] = true;
        CrossRoom.Doors[3] = true;
        AddRoom(CrossRoom);

        List<RoomTemplate> pool = new List<RoomTemplate>
        {
            RoomTemplate.Geode, RoomTemplate.SpirePocket, RoomTemplate.BoulderField, RoomTemplate.CrystalPocket,
            RoomTemplate.AbyssRoom, RoomTemplate.BoulderChase, RoomTemplate.Grotto, RoomTemplate.PillarHall,
            RoomTemplate.Gallery, RoomTemplate.SpireCave
        };

        List<Vector2Int> cells = new List<Vector2Int>();
        for (int row = 0; row < GridRows; row++)
        {
            for (int column = 0; column < GridColumns; column++)
            {
                if (!Free(column, row) || (row == MiddleRow && column == 0))
                {
                    continue;
                }

                cells.Add(new Vector2Int(column, row));
            }
        }

        Shuffle(cells, random);
        List<KitRoom> side = new List<KitRoom>();
        for (int i = 0; i < cells.Count; i++)
        {
            Vector2Int cell = cells[i];
            KitRoom room = new KitRoom
            {
                Column = cell.x,
                Row = cell.y,
                Center = CellCenter(cell.x, cell.y),
                Floor = float.NaN,
                Template = RoomTemplate.BoulderField
            };
            AddRoom(room);
            side.Add(room);
        }

        AssignSideFloors(side, random);
        foreach (KitRoom room in side)
        {
            int chaseDoor = ChaseDoor(room);
            bool allowChase = chaseDoor >= 0 && room.Floor >= NeighbourFloor(room, chaseDoor) - 1f;
            room.Template = TakeTemplate(pool, random, allowChase);
            if (room.Template == RoomTemplate.BoulderChase)
            {
                KitRoom arm = Neighbour(room, chaseDoor);
                room.Floor = arm.Floor + (random.Next(2) == 0 ? 2f : 4f);
                room.Forward = (chaseDoor + 2) % 4;
                room.Doors[chaseDoor] = true;
                arm.Doors[(chaseDoor + 2) % 4] = true;
                continue;
            }

            if (room.Template == RoomTemplate.Geode)
            {
                room.Floor -= 3f;
            }

            room.Forward = random.Next(4);
        }

        PlaceScaffoldRooms(side, random);
        PlaceHandRooms(side, new System.Random(Seed ^ 0x48A2D5E1));
        MergeSideCaves(side, random);
        LinkMaze(side, random);
    }

    private static bool CanMerge(KitRoom room)
    {
        return room != null && !room.IsRoute && room.Template != RoomTemplate.BoulderChase && room.Template != RoomTemplate.AbyssRoom && room.Template != RoomTemplate.Geode && room.Template != RoomTemplate.CrossTunnel && room.Template != RoomTemplate.HandMade && !ScaffoldPlans.IsPlanned(room.Template);
    }

    private void PlaceScaffoldRooms(List<KitRoom> side, System.Random random)
    {
        List<KitRoom> options = new List<KitRoom>();
        foreach (KitRoom room in side)
        {
            if (room.Template != RoomTemplate.BoulderChase && room.Template != RoomTemplate.AbyssRoom && room.Template != RoomTemplate.Geode)
            {
                options.Add(room);
            }
        }

        Shuffle(options, random);
        int wanted = Mathf.Min(options.Count, 2 + random.Next(2));
        int first = random.Next(ScaffoldPlans.All.Length);
        List<KitRoom> picked = new List<KitRoom>();
        foreach (KitRoom room in options)
        {
            if (picked.Count >= wanted)
            {
                break;
            }

            bool crowded = false;
            foreach (KitRoom other in picked)
            {
                if (Mathf.Abs(other.Column - room.Column) + Mathf.Abs(other.Row - room.Row) < 2)
                {
                    crowded = true;
                    break;
                }
            }

            if (crowded)
            {
                continue;
            }

            room.Template = ScaffoldPlans.All[(first + picked.Count) % ScaffoldPlans.All.Length];
            picked.Add(room);
        }
    }

    private void MergeSideCaves(List<KitRoom> side, System.Random random)
    {
        List<KitRoom> order = new List<KitRoom>(side);
        Shuffle(order, random);
        HashSet<KitRoom> used = new HashSet<KitRoom>();
        int target = Mathf.Max(2, Mathf.RoundToInt(side.Count * 0.6f));
        int merged = 0;
        foreach (KitRoom room in order)
        {
            if (merged >= target || used.Contains(room) || !CanMerge(room))
            {
                continue;
            }

            List<KitRoom> group = new List<KitRoom> { room };
            int size = random.Next(100) < 40 ? 3 : 2;
            while (group.Count < size)
            {
                KitRoom grow = group[group.Count - 1];
                List<int> directions = new List<int> { 0, 1, 2, 3 };
                Shuffle(directions, random);
                KitRoom found = null;
                int foundDirection = -1;
                foreach (int direction in directions)
                {
                    KitRoom other = Neighbour(grow, direction);
                    if (!CanMerge(other) || used.Contains(other) || group.Contains(other) || Mathf.Abs(other.Floor - room.Floor) > 10f)
                    {
                        continue;
                    }

                    found = other;
                    foundDirection = direction;
                    break;
                }

                if (found == null)
                {
                    break;
                }

                grow.Merged.Add(found);
                found.Merged.Add(grow);
                grow.Doors[foundDirection] = true;
                found.Doors[(foundDirection + 2) % 4] = true;
                group.Add(found);
            }

            if (group.Count < 2)
            {
                continue;
            }

            float floor = 0f;
            foreach (KitRoom member in group)
            {
                floor += member.Floor;
                used.Add(member);
            }

            floor = Mathf.Round(floor / group.Count);
            foreach (KitRoom member in group)
            {
                member.Floor = floor;
            }

            merged += group.Count;
        }

        foreach (KitRoom room in order)
        {
            for (int direction = 0; direction < 2; direction++)
            {
                KitRoom other = Neighbour(room, direction);
                if (!CanMerge(room) || !CanMerge(other) || room.Merged.Contains(other) || Mathf.Abs(other.Floor - room.Floor) > MaxLinkRise || random.Next(100) >= 70)
                {
                    continue;
                }

                room.Wide.Add(other);
                other.Wide.Add(room);
                room.Doors[direction] = true;
                other.Doors[direction + 2] = true;
            }
        }
    }

    private void BuildMergeHalls(System.Random random)
    {
        foreach (KitRoom room in Rooms)
        {
            foreach (KitRoom other in room.Merged)
            {
                if (other.Column < room.Column || (other.Column == room.Column && other.Row < room.Row) || room.Parts.Count == 0 || room.Template == RoomTemplate.HandMade)
                {
                    continue;
                }

                Vector2 middle = (room.Center + other.Center) * 0.5f;
                Vector2 axis = other.Center - room.Center;
                CavernChamber hall = new CavernChamber
                {
                    Id = Chambers.Count,
                    Kind = room.Parts[0].Kind,
                    Shape = CavernShape.Oval,
                    Center = middle,
                    HalfX = Range(random, 16f, 18f),
                    HalfZ = Range(random, 9.5f, 12f),
                    Yaw = Mathf.Atan2(axis.y, axis.x),
                    Floor = room.Floor,
                    EdgeHeight = 6f,
                    DomeHeight = Range(random, 11f, 15f),
                    PhaseA = Range(random, 0f, Mathf.PI * 2f),
                    PhaseB = Range(random, 0f, Mathf.PI * 2f),
                    Room = room
                };
                hall.Radius = Mathf.Max(hall.HalfX, hall.HalfZ);
                Chambers.Add(hall);
                room.Parts.Add(hall);
            }
        }
    }

    private KitRoom Neighbour(KitRoom room, int direction)
    {
        Vector2Int step = Vector2Int.RoundToInt(DirectionVector(direction));
        return RoomAt(room.Column + step.x, room.Row + step.y);
    }

    private float NeighbourFloor(KitRoom room, int direction)
    {
        KitRoom other = Neighbour(room, direction);
        return other != null ? other.Floor : room.Floor;
    }

    private int ChaseDoor(KitRoom room)
    {
        int found = -1;
        for (int direction = 0; direction < 4; direction++)
        {
            KitRoom other = Neighbour(room, direction);
            if (other == null)
            {
                continue;
            }

            if (!CanLinkRoute(other) || Mathf.Abs(other.Floor - room.Floor) > 4f)
            {
                return -1;
            }

            if (found >= 0)
            {
                return -1;
            }

            found = direction;
        }

        return found;
    }

    private void AssignSideFloors(List<KitRoom> side, System.Random random)
    {
        float[] offsets = { -6f, -3f, 0f, 3f, 6f };
        List<float> routeFloors = new List<float>();
        for (int pass = 0; pass < 8; pass++)
        {
            bool changed = false;
            foreach (KitRoom room in side)
            {
                if (!float.IsNaN(room.Floor))
                {
                    continue;
                }

                float sum = 0f;
                int count = 0;
                routeFloors.Clear();
                int routeCount = 0;
                for (int direction = 0; direction < 4; direction++)
                {
                    KitRoom other = Neighbour(room, direction);
                    if (other == null || other == CrossRoom || float.IsNaN(other.Floor))
                    {
                        continue;
                    }

                    if (other.IsRoute)
                    {
                        routeFloors.Add(other.Floor);
                        routeCount++;
                    }

                    sum += other.Floor;
                    count++;
                }

                if (count == 0)
                {
                    continue;
                }

                float baseFloor = routeCount > 0 ? routeFloors[random.Next(routeCount)] : sum / count;
                room.Floor = baseFloor + offsets[random.Next(offsets.Length)];
                changed = true;
            }

            if (!changed)
            {
                break;
            }
        }

        foreach (KitRoom room in side)
        {
            if (float.IsNaN(room.Floor))
            {
                room.Floor = Route.Count > 0 ? Route[Route.Count / 2].Floor : 0f;
            }
        }
    }

    private void LinkMaze(List<KitRoom> side, System.Random random)
    {
        Dictionary<KitRoom, int> group = new Dictionary<KitRoom, int>();
        int next = 1;
        foreach (KitRoom room in Rooms)
        {
            if (room.IsRoute || room == CrossRoom)
            {
                group[room] = 0;
            }
        }

        foreach (KitRoom room in side)
        {
            group[room] = room.Template == RoomTemplate.BoulderChase ? 0 : next++;
        }

        bool joined = true;
        while (joined)
        {
            joined = false;
            foreach (KitRoom room in side)
            {
                List<KitRoom> open = new List<KitRoom>(room.Merged);
                open.AddRange(room.Wide);
                foreach (KitRoom other in open)
                {
                    int low = Mathf.Min(group[room], group[other]);
                    if (group[room] != low || group[other] != low)
                    {
                        group[room] = low;
                        group[other] = low;
                        joined = true;
                    }
                }
            }
        }

        List<MazeLink> links = new List<MazeLink>();
        foreach (KitRoom room in side)
        {
            if (room.Template == RoomTemplate.BoulderChase)
            {
                continue;
            }

            for (int direction = 0; direction < 4; direction++)
            {
                KitRoom other = Neighbour(room, direction);
                if (other == null || other == CrossRoom || other.Template == RoomTemplate.BoulderChase || room.Merged.Contains(other))
                {
                    continue;
                }

                if (!HandAllows(room, direction) || !HandAllows(other, (direction + 2) % 4))
                {
                    continue;
                }

                bool otherSide = !other.IsRoute;
                if (otherSide && direction >= 2)
                {
                    continue;
                }

                if (!otherSide && !CanLinkRoute(other))
                {
                    continue;
                }

                float rise = Mathf.Abs(room.Floor - other.Floor);
                links.Add(new MazeLink
                {
                    A = room,
                    B = other,
                    Direction = direction,
                    Weight = (float)random.NextDouble() + rise * 0.06f + (otherSide ? 0f : 0.35f) + (rise > MaxLinkRise ? 100f : 0f)
                });
            }
        }

        links.Sort((x, y) => x.Weight.CompareTo(y.Weight));
        List<MazeLink> spare = new List<MazeLink>();
        foreach (MazeLink link in links)
        {
            int ga = group[link.A];
            int gb = group[link.B];
            if (ga == gb)
            {
                if (link.Weight < 100f)
                {
                    spare.Add(link);
                }

                continue;
            }

            OpenLink(link);
            int from = Mathf.Max(ga, gb);
            int to = Mathf.Min(ga, gb);
            List<KitRoom> keys = new List<KitRoom>(group.Keys);
            foreach (KitRoom key in keys)
            {
                if (group[key] == from)
                {
                    group[key] = to;
                }
            }
        }

        foreach (MazeLink link in links)
        {
            if (link.Weight < 100f && link.B.IsRoute && !HasSideDoor(link.B))
            {
                OpenLink(link);
            }
        }

        Shuffle(spare, random);
        Dictionary<KitRoom, int> routeLinks = new Dictionary<KitRoom, int>();
        foreach (MazeLink link in spare)
        {
            bool toRoute = link.B.IsRoute;
            int chance = toRoute ? 75 : 95;
            if (toRoute)
            {
                routeLinks.TryGetValue(link.B, out int used);
                if (used >= 2)
                {
                    chance = 35;
                }
            }

            if (random.Next(100) < chance)
            {
                OpenLink(link);
                if (toRoute)
                {
                    routeLinks.TryGetValue(link.B, out int used);
                    routeLinks[link.B] = used + 1;
                }
            }
        }
    }

    private bool HasSideDoor(KitRoom room)
    {
        for (int direction = 0; direction < 4; direction++)
        {
            if (!room.Doors[direction])
            {
                continue;
            }

            KitRoom other = Neighbour(room, direction);
            if (other != null && !other.IsRoute && other != CrossRoom)
            {
                return true;
            }
        }

        return false;
    }

    private static void OpenLink(MazeLink link)
    {
        link.A.Doors[link.Direction] = true;
        link.B.Doors[(link.Direction + 2) % 4] = true;
    }

    private CavernChamber AddPart(KitRoom room, CavernChamberKind kind, CavernShape shape, Vector2 local, float halfX, float halfZ, float floorOffset, float edge, float dome, System.Random random)
    {
        if (!room.IsRoute && kind != CavernChamberKind.Mine && kind != CavernChamberKind.Chase && room.Template != RoomTemplate.AbyssRoom)
        {
            halfX *= SideRoomScale;
            halfZ *= SideRoomScale;
        }

        Vector2 center = room.ToWorld(local);
        float radius = shape == CavernShape.Round ? halfX : Mathf.Max(halfX, halfZ);
        CavernChamber chamber = new CavernChamber
        {
            Id = Chambers.Count,
            Kind = kind,
            Shape = shape,
            Center = center,
            Radius = radius,
            HalfX = halfX,
            HalfZ = halfZ,
            Yaw = room.Forward * Mathf.PI * 0.5f,
            Floor = room.Floor + floorOffset,
            EdgeHeight = edge,
            DomeHeight = dome,
            PhaseA = Range(random, 0f, Mathf.PI * 2f),
            PhaseB = Range(random, 0f, Mathf.PI * 2f),
            Room = room
        };

        Chambers.Add(chamber);
        room.Parts.Add(chamber);
        return chamber;
    }

    private void BuildRoomParts(KitRoom room, System.Random random)
    {
        switch (room.Template)
        {
            case RoomTemplate.Station:
                bool start = room.RouteIndex == 0;
                CavernChamber station = AddPart(room, start ? CavernChamberKind.Mouth : CavernChamberKind.Sinkhole, CavernShape.Hall, Vector2.zero, 15f, 12f, 0f, 7f, 11f, random);
                if (start)
                {
                    Mouth = station;
                }
                else
                {
                    Exit = station;
                }

                break;
            case RoomTemplate.Gallery:
                AddPart(room, CavernChamberKind.Boulders, CavernShape.Hall, Vector2.zero, 16f, 11.5f, 0f, 6f, 6f + Range(random, 4f, 7f), random);
                break;
            case RoomTemplate.PillarHall:
                AddPart(room, CavernChamberKind.Columns, CavernShape.Hall, Vector2.zero, 16f, 13f, 0f, 8f, Range(random, 16f, 19f), random);
                break;
            case RoomTemplate.Grotto:
                AddPart(room, CavernChamberKind.Grotto, CavernShape.Round, Vector2.zero, 14.5f, 14.5f, 0f, Range(random, 5.5f, 7f), Range(random, 11f, 14f), random);
                break;
            case RoomTemplate.SpireCave:
                AddPart(room, CavernChamberKind.Spires, CavernShape.Oval, Vector2.zero, 16.5f, 13.5f, 0f, 6f, Range(random, 12f, 15f), random);
                break;
            case RoomTemplate.RiftCrossing:
                AddRoomRift(room, 10f, RailWidth * 0.5f + 1.5f, 6f, random);
                if (TrainEvents.FromSeed(Seed) == TrainEventKind.Ravine && room == FirstRiftRoom())
                {
                    AddRavineBypass(room);
                }

                break;
            case RoomTemplate.Dome:
                CavernChamber dome = AddPart(room, CavernChamberKind.Hollow, CavernShape.Round, Vector2.zero, 17f, 17f, 0f, 8f, Range(random, 26f, 30f), random);
                Midpoint = dome;
                break;
            case RoomTemplate.Geode:
                AddPart(room, CavernChamberKind.Geode, CavernShape.Round, Vector2.zero, 11f, 11f, 0f, 5f, Range(random, 9f, 11f), random);
                break;
            case RoomTemplate.SpirePocket:
                AddPart(room, CavernChamberKind.Spires, CavernShape.Round, Vector2.zero, 13f, 13f, 0f, 6f, Range(random, 11f, 15f), random);
                break;
            case RoomTemplate.BoulderField:
                AddPart(room, CavernChamberKind.Boulders, CavernShape.Round, Vector2.zero, 14f, 14f, 0f, 6f, Range(random, 10f, 14f), random);
                break;
            case RoomTemplate.CrystalPocket:
                AddPart(room, CavernChamberKind.Grotto, CavernShape.Oval, Vector2.zero, 13.5f, 10.5f, 0f, 5.5f, Range(random, 10f, 13f), random);
                break;
            case RoomTemplate.AbyssRoom:
                AddPart(room, CavernChamberKind.Columns, CavernShape.Hall, Vector2.zero, 15f, 12f, 0f, 7f, Range(random, 13f, 16f), random);
                AddRoomRift(room, 2.5f, 12f, 7f, random);
                float bridgeZ = Range(random, -6f, 6f);
                Vector2 bridgeA = room.ToWorld(new Vector2(-4.5f, bridgeZ));
                Vector2 bridgeB = room.ToWorld(new Vector2(9.5f, bridgeZ + Range(random, -1.5f, 1.5f)));
                if (random.Next(2) == 0)
                {
                    Vector2 gapA = Vector2.Lerp(bridgeA, bridgeB, 0.36f);
                    Vector2 gapB = Vector2.Lerp(bridgeA, bridgeB, 0.66f);
                    Bridges.Add(new CavernBridge { Start = new Vector3(bridgeA.x, room.Floor, bridgeA.y), End = new Vector3(gapA.x, room.Floor, gapA.y), Width = 1.8f });
                    Bridges.Add(new CavernBridge { Start = new Vector3(gapB.x, room.Floor, gapB.y), End = new Vector3(bridgeB.x, room.Floor, bridgeB.y), Width = 1.8f });
                    BrokenBridges++;
                }
                else
                {
                    Bridges.Add(new CavernBridge { Start = new Vector3(bridgeA.x, room.Floor, bridgeA.y), End = new Vector3(bridgeB.x, room.Floor, bridgeB.y), Width = 1.8f });
                }
                break;
            case RoomTemplate.MineWorks:
                AddPart(room, CavernChamberKind.Mine, CavernShape.Hall, Vector2.zero, 18.5f, 14f, 0f, 9f, Range(random, 17f, 19f), random);
                break;
            case RoomTemplate.ScaffoldShaft:
                AddPart(room, CavernChamberKind.Mine, CavernShape.Hall, Vector2.zero, 15.5f, 15.5f, 0f, 9f, Range(random, 24f, 26f), random);
                break;
            case RoomTemplate.MineGallery:
                AddPart(room, CavernChamberKind.Mine, CavernShape.Hall, Vector2.zero, 19f, 13.5f, 0f, 7.5f, Range(random, 14f, 16f), random);
                break;
            case RoomTemplate.HandMade:
                if (room.Hand != null)
                {
                    AddHandPart(room);
                }

                break;
            case RoomTemplate.BoulderChase:
                AddPart(room, CavernChamberKind.Chase, CavernShape.Hall, new Vector2(1.5f, 0f), 16.5f, 4.5f, 0f, 5f, 7f, random);
                break;
        }
    }


    public CavernTunnel RavineBypass { get; private set; }

    private KitRoom FirstRiftRoom()
    {
        foreach (KitRoom room in Route)
        {
            if (room.Template == RoomTemplate.RiftCrossing)
            {
                return room;
            }
        }

        return null;
    }

    private void AddRavineBypass(KitRoom room)
    {
        float side = (Seed & 0x4000) != 0 ? 1f : -1f;
        KitRoom next = room.RouteIndex + 1 < Route.Count ? Route[room.RouteIndex + 1] : room;
        Vector2[] local =
        {
            new Vector2(-1f, side * 1.5f),
            new Vector2(1.5f, side * 11f),
            new Vector2(5f, side * 15.5f),
            new Vector2(8.5f, side * 11f),
            new Vector2(11f, side * 15.5f),
            new Vector2(14f, side * 11.5f),
            new Vector2(17.5f, side * 15f),
            new Vector2(19.5f, side * 9f),
            new Vector2(21f, side * 1.5f)
        };

        CavernTunnel bypass = new CavernTunnel
        {
            From = -1,
            To = -1,
            Width = 6.4f,
            Headroom = 7.5f,
            FloorFrom = room.Floor,
            FloorTo = room.Floor + (next.Floor - room.Floor) * (21f / Cell)
        };

        float total = 0f;
        for (int i = 0; i < local.Length; i++)
        {
            Vector2 point = room.ToWorld(local[i]);
            if (i > 0)
            {
                total += (point - bypass.Points[i - 1]).magnitude;
            }

            bypass.Points.Add(point);
            bypass.Distances.Add(total);
        }

        bypass.Length = total;
        bypass.RampStart = 0f;
        bypass.RampEnd = total;
        Tunnels.Add(bypass);
        RavineBypass = bypass;
    }

    private void AddRoomRift(KitRoom room, float localX, float halfSpan, float width, System.Random random)
    {
        CavernTunnel rift = new CavernTunnel
        {
            From = room.Parts.Count > 0 ? room.Parts[0].Id : -1,
            To = -1,
            Rift = true,
            Width = width,
            Headroom = room.Floor - RiftFloor + 5f,
            FloorFrom = RiftFloor,
            FloorTo = RiftFloor
        };

        float bend = Range(random, -2.5f, 2.5f);
        float total = 0f;
        const int samples = 12;
        for (int i = 0; i <= samples; i++)
        {
            float t = i / (float)samples;
            float z = Mathf.Lerp(-halfSpan - 2f, halfSpan + 2f, t);
            Vector2 point = room.ToWorld(new Vector2(localX + bend * Mathf.Sin(Mathf.PI * t), z));
            if (i > 0)
            {
                total += (point - rift.Points[i - 1]).magnitude;
            }

            rift.Points.Add(point);
            rift.Distances.Add(total);
        }

        rift.Length = total;
        rift.RampStart = 0f;
        rift.RampEnd = total;
        Tunnels.Add(rift);
    }

    private List<Vector2> RoomRailPath(KitRoom room, float wiggle)
    {
        List<Vector2> local = new List<Vector2>();
        int index = room.RouteIndex;
        bool first = index == 0;
        bool last = index == Route.Count - 1;
        if (room.Template == RoomTemplate.Bend)
        {
            float side = room.LeftTurn ? 1f : -1f;
            const int steps = 24;
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.PI * 0.5f * i / steps;
                local.Add(new Vector2(-HalfCell + HalfCell * Mathf.Sin(angle), side * (HalfCell - HalfCell * Mathf.Cos(angle))));
            }

            room.RailMid = room.ToWorld(local[steps / 2]);
        }
        else
        {
            float from = first ? -12f : -HalfCell;
            float to = last ? StationEnd : HalfCell;
            int steps = Mathf.CeilToInt((to - from) / 1.5f);
            for (int i = 0; i <= steps; i++)
            {
                float x = Mathf.Lerp(from, to, i / (float)steps);
                float wave = Mathf.Sin(Mathf.PI * (x + HalfCell) / Cell);
                float bow = room.Template == RoomTemplate.Station ? 0f : wiggle * wave * wave;
                local.Add(new Vector2(x, bow));
            }

            room.RailMid = room.ToWorld(first ? local[0] : (last ? local[local.Count - 1] : new Vector2(0f, wiggle)));
        }

        List<Vector2> world = new List<Vector2>();
        foreach (Vector2 point in local)
        {
            world.Add(room.ToWorld(point));
        }

        return world;
    }

    private void BuildRail()
    {
        List<Vector2> path = new List<Vector2>();
        List<int> mids = new List<int>();
        float sign = 1f;
        foreach (KitRoom room in Route)
        {
            float amplitude = room.Template == RoomTemplate.Dome ? 3f : (room.Template == RoomTemplate.RiftCrossing ? 2f : (room.Template == RoomTemplate.Junction ? -2.5f : 4f));
            List<Vector2> part = RoomRailPath(room, amplitude * sign);
            if (room.Template == RoomTemplate.Junction)
            {
                part = RoomRailPath(room, amplitude);
            }
            else if (room.Template != RoomTemplate.Station && room.Template != RoomTemplate.Bend)
            {
                sign = -sign;
            }

            int start = path.Count > 0 ? 1 : 0;
            int bestIndex = 0;
            float best = float.MaxValue;
            for (int i = start; i < part.Count; i++)
            {
                path.Add(part[i]);
                float distance = (part[i] - room.RailMid).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    bestIndex = path.Count - 1;
                }
            }

            mids.Add(bestIndex);
        }

        mainPath.Clear();
        mainPath.AddRange(path);
        for (int k = 0; k < Route.Count - 1; k++)
        {
            KitRoom a = Route[k];
            KitRoom b = Route[k + 1];
            CavernTunnel leg = new CavernTunnel
            {
                From = IsChamberRoom(a) ? a.Parts[0].Id : -1,
                To = IsChamberRoom(b) ? b.Parts[0].Id : -1,
                Rail = true,
                Width = RailWidth,
                Headroom = RailHeadroom,
                FloorFrom = a.Floor,
                FloorTo = b.Floor
            };

            float total = 0f;
            for (int i = mids[k]; i <= mids[k + 1]; i++)
            {
                if (leg.Points.Count > 0)
                {
                    total += (path[i] - leg.Points[leg.Points.Count - 1]).magnitude;
                }

                leg.Points.Add(path[i]);
                leg.Distances.Add(total);
            }

            leg.Length = total;
            SetRamp(leg, a, b);
            Tunnels.Add(leg);
            RailLegs.Add(leg);
        }
    }

    private static void SetRamp(CavernTunnel tunnel, KitRoom a, KitRoom b)
    {
        tunnel.RampStart = 0f;
        for (float s = 0f; s <= tunnel.Length; s += 0.5f)
        {
            if (!a.Contains(tunnel.PointAt(s)))
            {
                tunnel.RampStart = s;
                break;
            }
        }

        tunnel.RampEnd = tunnel.Length;
        for (float s = tunnel.Length; s >= 0f; s -= 0.5f)
        {
            if (!b.Contains(tunnel.PointAt(s)))
            {
                tunnel.RampEnd = s;
                break;
            }
        }

        if (tunnel.RampEnd < tunnel.RampStart)
        {
            float middle = (tunnel.RampStart + tunnel.RampEnd) * 0.5f;
            tunnel.RampStart = middle;
            tunnel.RampEnd = middle;
        }
    }

    private void ConnectDoorways(System.Random random)
    {
        foreach (KitRoom room in Rooms)
        {
            for (int direction = 0; direction < 2; direction++)
            {
                if (!room.Doors[direction])
                {
                    continue;
                }

                Vector2Int step = direction == 0 ? new Vector2Int(1, 0) : new Vector2Int(0, 1);
                KitRoom other = RoomAt(room.Column + step.x, room.Row + step.y);
                if (other == null || !other.Doors[direction + 2])
                {
                    continue;
                }

                if (room.IsRoute && other.IsRoute)
                {
                    continue;
                }

                if (room == CrossRoom || other == CrossRoom || room.Merged.Contains(other))
                {
                    continue;
                }

                AddDoorway(room, other, random);
            }
        }
    }

    private Vector2 DoorAnchor(KitRoom room, Vector2 toward)
    {
        if (IsChamberRoom(room))
        {
            return room.Center;
        }

        Vector2 offset = toward - room.RailMid;
        return room.RailMid + (offset.sqrMagnitude > 0.01f ? offset.normalized : Vector2.up) * RailEdge;
    }

    private void AddDoorway(KitRoom a, KitRoom b, System.Random random)
    {
        bool wide = a.Wide.Contains(b);
        HandDoorSlot slotA = HandSlotToward(a, b);
        HandDoorSlot slotB = HandSlotToward(b, a);
        KitRoom mainA = a.Main;
        KitRoom mainB = b.Main;
        CavernTunnel tunnel = new CavernTunnel
        {
            From = IsChamberRoom(mainA) ? mainA.Parts[0].Id : -1,
            To = IsChamberRoom(mainB) ? mainB.Parts[0].Id : -1,
            Width = wide ? Range(random, 13f, 17f) : Range(random, 4.2f, 5.6f),
            Headroom = wide ? Range(random, 7f, 9f) : Range(random, 3.8f, 5f),
            FloorFrom = slotA != null ? mainA.Floor + slotA.Door.Floor : a.Floor,
            FloorTo = slotB != null ? mainB.Floor + slotB.Door.Floor : b.Floor
        };

        if (slotA != null || slotB != null)
        {
            float width = Mathf.Min(slotA != null ? slotA.Door.Width : float.MaxValue, slotB != null ? slotB.Door.Width : float.MaxValue);
            tunnel.Width = width;
            tunnel.Headroom = Mathf.Max(tunnel.Headroom, 4.2f);
        }

        Vector2 start = slotA != null ? slotA.World : DoorAnchor(a, b.Center);
        Vector2 end = slotB != null ? slotB.World : DoorAnchor(b, a.Center);
        bool planned = ScaffoldPlans.IsPlanned(a.Template) || ScaffoldPlans.IsPlanned(b.Template);
        List<Vector2> path = null;
        if (slotA != null || slotB != null)
        {
            path = HandDoorPath(start, slotA, end, slotB);
        }
        else if (!planned && !wide)
        {
            path = CurvedDoorPath(a, b, start, end, tunnel.Width, random);
        }

        if (path == null)
        {
            path = new List<Vector2>();
            Vector2 across = new Vector2(-(end - start).y, (end - start).x).normalized;
            float bend = planned ? 0f : wide ? Range(random, -1f, 1f) : Range(random, -3f, 3f);
            const int samples = 16;
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                path.Add(Vector2.Lerp(start, end, t) + across * bend * Mathf.Sin(Mathf.PI * t));
            }
        }

        float total = 0f;
        for (int i = 0; i < path.Count; i++)
        {
            if (i > 0)
            {
                total += (path[i] - path[i - 1]).magnitude;
            }

            tunnel.Points.Add(path[i]);
            tunnel.Distances.Add(total);
        }

        tunnel.Length = total;
        SetRamp(tunnel, mainA, mainB);
        float run = tunnel.RampEnd - tunnel.RampStart;
        float rise = Mathf.Abs(tunnel.FloorFrom - tunnel.FloorTo);
        if (rise > 0.5f && (run < 6f || rise / Mathf.Max(0.01f, run) > 0.62f))
        {
            tunnel.Cliff = true;
        }

        Tunnels.Add(tunnel);
    }

    private Vector2Int CellIndex(Vector2 point)
    {
        return new Vector2Int(Mathf.FloorToInt((point.x - Margin) / Cell), Mathf.FloorToInt((point.y - Margin) / Cell));
    }

    private bool CellAllowed(Vector2 point, KitRoom a, KitRoom b)
    {
        Vector2Int cell = CellIndex(point);
        KitRoom owner = RoomAt(cell.x, cell.y);
        return owner != null && (owner == a || owner == b || a.Merged.Contains(owner) || b.Merged.Contains(owner));
    }

    private List<Vector2> CurvedDoorPath(KitRoom a, KitRoom b, Vector2 start, Vector2 end, float width, System.Random random)
    {
        Vector2 span = end - start;
        float length = span.magnitude;
        if (length < 8f)
        {
            return null;
        }

        Vector2 forward = span / length;
        Vector2 across = new Vector2(-forward.y, forward.x);
        float swingA = Range(random, 0.18f, 0.42f) * (random.Next(2) == 0 ? -1f : 1f);
        float swingB = Range(random, 0.1f, 0.4f) * (random.Next(3) == 0 ? Mathf.Sign(swingA) : -Mathf.Sign(swingA));
        float leadA = Range(random, 0.22f, 0.4f);
        float leadB = Range(random, 0.22f, 0.4f);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            float scale = 1f - attempt * 0.2f;
            Vector2 c1 = start + forward * length * leadA + across * length * swingA * scale;
            Vector2 c2 = end - forward * length * leadB + across * length * swingB * scale;
            List<Vector2> path = new List<Vector2>();
            const int samples = 24;
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                float u = 1f - t;
                path.Add(u * u * u * start + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * end);
            }

            if (DoorPathFits(path, a, b, width))
            {
                return path;
            }
        }

        return null;
    }

    private bool DoorPathFits(List<Vector2> path, KitRoom a, KitRoom b, float width)
    {
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 point = path[i];
            float t = i / (float)(path.Count - 1);
            if (!CellAllowed(point, a, b))
            {
                return false;
            }

            if (point.x < Margin + width || point.y < Margin + width || point.x > Width - Margin - width || point.y > Depth - Margin - width)
            {
                return false;
            }

            bool nearOwnRail = (a.IsRoute && t < 0.2f) || (b.IsRoute && t > 0.8f);
            if (!nearOwnRail && InTrainCorridor(point, width * 0.5f + 1.5f))
            {
                return false;
            }

            foreach (CavernTunnel other in Tunnels)
            {
                if (other.Rail || other.Rift)
                {
                    continue;
                }

                float distance = other.DistanceTo(point, out _);
                if (distance < (other.Width + width) * 0.5f + 1f && t > 0.15f && t < 0.85f)
                {
                    return false;
                }
            }

            foreach (CavernChamber chamber in Chambers)
            {
                if (chamber.Room == a || chamber.Room == b || (chamber.Room != null && (a.Merged.Contains(chamber.Room) || b.Merged.Contains(chamber.Room))))
                {
                    continue;
                }

                if ((point - chamber.Center).magnitude < chamber.RadiusAt(point) + width * 0.5f + 2f)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void AddPoint(List<Vector3> points, Vector3 point)
    {
        if (points.Count == 0 || (points[points.Count - 1] - point).sqrMagnitude > 0.0025f)
        {
            points.Add(point);
        }
    }

    private static List<Vector2> JunctionArc(KitRoom room, bool fromSide)
    {
        List<Vector2> points = new List<Vector2>();
        const int steps = 24;
        for (int i = 0; i <= steps; i++)
        {
            float angle = Mathf.PI * 0.5f * (fromSide ? steps - i : i) / steps;
            points.Add(room.ToWorld(new Vector2(HalfCell - HalfCell * Mathf.Sin(angle), HalfCell - HalfCell * Mathf.Cos(angle))));
        }

        return points;
    }

    private static List<float> Cumulative(List<Vector3> points)
    {
        List<float> distances = new List<float> { 0f };
        for (int i = 1; i < points.Count; i++)
        {
            distances.Add(distances[i - 1] + (points[i] - points[i - 1]).magnitude);
        }

        return distances;
    }

    private static int IndexAtDistance(List<float> distances, float target)
    {
        for (int i = 0; i < distances.Count; i++)
        {
            if (distances[i] >= target)
            {
                return i;
            }
        }

        return distances.Count - 1;
    }

    private float MainHeightNear(Vector2 point, out float distance)
    {
        distance = float.MaxValue;
        float height = 0f;
        for (int i = 1; i < MainRailPoints.Count; i++)
        {
            Vector3 a3 = MainRailPoints[i - 1];
            Vector3 b3 = MainRailPoints[i];
            Vector2 a = new Vector2(a3.x, a3.z);
            Vector2 ab = new Vector2(b3.x, b3.z) - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            float d = (point - (a + ab * t)).magnitude;
            if (d < distance)
            {
                distance = d;
                height = Mathf.Lerp(a3.y, b3.y, t);
            }
        }

        return height;
    }

    private CavernTunnel ProfileTunnel(List<Vector3> points, float width, float headroom)
    {
        CavernTunnel tunnel = new CavernTunnel
        {
            From = -1,
            To = -1,
            Rail = true,
            Width = width,
            Headroom = headroom,
            Profile = new List<float>()
        };

        float total = 0f;
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 flat = new Vector2(points[i].x, points[i].z);
            if (i > 0)
            {
                total += (flat - tunnel.Points[i - 1]).magnitude;
            }

            tunnel.Points.Add(flat);
            tunnel.Distances.Add(total);
            tunnel.Profile.Add(points[i].y);
        }

        tunnel.Length = total;
        tunnel.FloorFrom = points[0].y;
        tunnel.FloorTo = points[points.Count - 1].y;
        tunnel.RampStart = 0f;
        tunnel.RampEnd = total;
        return tunnel;
    }

    private void Widen(List<Vector3> main, List<float> distances, float center, float half)
    {
        int from = IndexAtDistance(distances, center - half);
        int to = IndexAtDistance(distances, center + half);
        if (to - from < 2)
        {
            return;
        }

        Tunnels.Add(ProfileTunnel(main.GetRange(from, to - from + 1), StopWidth, RailHeadroom));
    }

    private void BuildRoutePoints()
    {
        MainRailPoints.Clear();
        KnownRailPoints.Clear();
        PassengerPoints.Clear();
        TollPoints.Clear();
        foreach (CavernTunnel leg in RailLegs)
        {
            for (int i = 0; i < leg.Points.Count; i++)
            {
                Vector2 point = leg.Points[i];
                AddPoint(MainRailPoints, new Vector3(point.x, leg.FloorAt(leg.Distances[i]), point.y));
            }
        }

        KitRoom station = Route[Route.Count - 1];
        Vector2 stop = station.ToWorld(new Vector2(StationEnd - 2f, 0f));
        StationStopPoint = new Vector3(stop.x, station.Floor, stop.y);

        List<float> distances = Cumulative(MainRailPoints);
        int top = DomeIndex;
        int[] stopRooms = { top, StopIndexB, StopIndexA };
        foreach (int index in stopRooms)
        {
            int nearest = NearestIndex(MainRailPoints, Route[index].RailMid);
            PassengerPoints.Add(MainRailPoints[nearest]);
            float tollAt = distances[nearest] - TollLead;
            TollPoints.Add(MainRailPoints[IndexAtDistance(distances, Mathf.Max(0f, tollAt))]);
            if (index != top)
            {
                Widen(MainRailPoints, distances, distances[nearest], 9f);
            }

            Widen(MainRailPoints, distances, Mathf.Max(0f, tollAt), 7f);
        }

        float domeS = distances[NearestIndex(MainRailPoints, Route[top].RailMid)];
        VipGatePoint = MainRailPoints[IndexAtDistance(distances, domeS + 27f)];

        KitRoom south = RoomAt(1, RowA);
        KitRoom north = RoomAt(1, RowB);
        KitRoom dome = Route[top];
        Vector2 junction = south.ToWorld(new Vector2(HalfCell, 0f));
        Vector2 merge = north.ToWorld(new Vector2(HalfCell, 0f));
        Vector2 topEnd = dome.ToWorld(new Vector2(HalfCell, 0f));
        int junctionIndex = NearestIndex(MainRailPoints, junction);
        int mergeIndex = NearestIndex(MainRailPoints, merge);
        int topEndIndex = NearestIndex(MainRailPoints, topEnd);
        JunctionPoint = MainRailPoints[junctionIndex];
        MergePoint = MainRailPoints[mergeIndex];
        TopEndPoint = MainRailPoints[topEndIndex];

        List<Vector2> chute = new List<Vector2>();
        chute.AddRange(JunctionArc(south, false));
        Vector2 crossBottom = CrossRoom.ToWorld(new Vector2(-HalfCell, 0f));
        Vector2 crossTop = CrossRoom.ToWorld(new Vector2(HalfCell, 0f));
        Vector2 crossSide = new Vector2(-(crossTop - crossBottom).y, (crossTop - crossBottom).x).normalized;
        for (int i = 1; i < 26; i++)
        {
            float t = i / 26f;
            chute.Add(Vector2.Lerp(crossBottom, crossTop, t) + crossSide * 9f * Mathf.Sin(Mathf.PI * 2f * t));
        }

        chute.AddRange(JunctionArc(north, true));
        chute[0] = new Vector2(JunctionPoint.x, JunctionPoint.z);
        chute[chute.Count - 1] = new Vector2(MergePoint.x, MergePoint.z);

        float[] heights = new float[chute.Count];
        bool[] fixedHeight = new bool[chute.Count];
        for (int i = 0; i < chute.Count; i++)
        {
            heights[i] = MainHeightNear(chute[i], out float distance);
            fixedHeight[i] = distance < OverlapDistance;
        }

        int firstFree = 1;
        while (firstFree < chute.Count - 1 && fixedHeight[firstFree])
        {
            firstFree++;
        }

        int lastFree = chute.Count - 2;
        while (lastFree > firstFree && fixedHeight[lastFree])
        {
            lastFree--;
        }

        int anchorA = firstFree - 1;
        int anchorB = lastFree + 1;
        float chuteLength = 0f;
        float[] along = new float[chute.Count];
        for (int i = 1; i < chute.Count; i++)
        {
            along[i] = along[i - 1] + (chute[i] - chute[i - 1]).magnitude;
        }

        chuteLength = along[anchorB] - along[anchorA];
        for (int i = anchorA + 1; i < anchorB; i++)
        {
            float t = Mathf.Clamp01((along[i] - along[anchorA]) / Mathf.Max(0.01f, chuteLength));
            float smooth = Mathf.Lerp(t, t * t * (3f - 2f * t), 0.45f);
            heights[i] = Mathf.Lerp(heights[anchorA], heights[anchorB], smooth);
        }

        List<Vector3> chute3 = new List<Vector3>();
        for (int i = 0; i < chute.Count; i++)
        {
            chute3.Add(new Vector3(chute[i].x, heights[i], chute[i].y));
        }

        ChuteGatePoint = chute3[Mathf.Min(anchorA + 1, chute3.Count - 1)];
        ChuteEndPoint = chute3[anchorB];
        CavernTunnel chuteTunnel = ProfileTunnel(chute3, RailWidth, RailHeadroom + 3f);
        Tunnels.Add(chuteTunnel);
        CrossLegs.Add(chuteTunnel);

        for (int i = MainRailPoints.Count - 1; i >= mergeIndex; i--)
        {
            AddPoint(KnownRailPoints, MainRailPoints[i]);
        }

        for (int i = chute3.Count - 1; i >= 0; i--)
        {
            AddPoint(KnownRailPoints, chute3[i]);
        }

        for (int i = junctionIndex; i <= topEndIndex; i++)
        {
            AddPoint(KnownRailPoints, MainRailPoints[i]);
        }
    }

    private void SealUnusedDoorways(System.Random random)
    {
        foreach (KitRoom room in Rooms)
        {
            if (!IsChamberRoom(room) || room.Template == RoomTemplate.BoulderChase || room.Template == RoomTemplate.HandMade)
            {
                continue;
            }

            for (int direction = 0; direction < 4; direction++)
            {
                Vector2Int step = Vector2Int.RoundToInt(DirectionVector(direction));
                int column = room.Column + step.x;
                int row = room.Row + step.y;
                bool inside = column >= 0 && row >= 0 && column < GridColumns && row < GridRows;
                if (room.Doors[direction] || (!inside && random.Next(3) != 0) || (inside && random.Next(5) < 2))
                {
                    continue;
                }

                AddSeal(room, direction);
            }
        }
    }

    private void AddSeal(KitRoom room, int direction)
    {
        Vector2 outward = DirectionVector(direction);
        Vector2 start = room.Center;
        float edge = 0f;
        for (float d = 0f; d <= HalfCell; d += 0.5f)
        {
            if (!room.Contains(start + outward * d))
            {
                edge = d;
                break;
            }
        }

        if (edge <= 0f || edge > HalfCell - 3f)
        {
            return;
        }

        Vector2 sealPoint = start + outward * (edge + 1.2f);
        if (DistanceToPolylineList(sealPoint, RailLegs) < RailWidth * 0.5f + 3f || DistanceToPolylineList(sealPoint, CrossLegs) < RailWidth * 0.5f + 3f)
        {
            return;
        }

        foreach (CavernTunnel tunnel in Tunnels)
        {
            if (tunnel.Rift && tunnel.DistanceTo(sealPoint, out _) < tunnel.Width * 0.5f + 2.5f)
            {
                return;
            }
        }

        CavernTunnel stub = new CavernTunnel
        {
            From = room.Parts[0].Id,
            To = -1,
            Width = MouthWidth,
            Headroom = 4.2f,
            FloorFrom = room.Floor,
            FloorTo = room.Floor
        };

        Vector2 end = start + outward * (edge + 2.6f);
        stub.Points.Add(start);
        stub.Points.Add(end);
        stub.Distances.Add(0f);
        stub.Distances.Add((end - start).magnitude);
        stub.Length = (end - start).magnitude;
        stub.RampStart = 0f;
        stub.RampEnd = stub.Length;
        SealedStubs.Add(stub);
        Seals.Add(new CavernSeal { Position = new Vector3(sealPoint.x, room.Floor, sealPoint.y), Direction = outward });
    }

    private static int NearestIndex(List<Vector3> points, Vector2 target)
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < points.Count; i++)
        {
            float distance = (new Vector2(points[i].x, points[i].z) - target).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    private static float DistanceToPolylineList(Vector2 point, List<CavernTunnel> tunnels)
    {
        float best = float.MaxValue;
        foreach (CavernTunnel tunnel in tunnels)
        {
            best = Mathf.Min(best, tunnel.DistanceTo(point, out _));
        }

        return best;
    }
}
