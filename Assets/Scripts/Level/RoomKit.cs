using System.Collections.Generic;
using UnityEngine;

public partial class CavernLayout
{
    private const float HalfCell = Cell * 0.5f;
    private KitRoom[,] grid;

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

    private static List<Vector2Int> RouteCells()
    {
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int column = 0; column < GridColumns; column++)
        {
            cells.Add(new Vector2Int(column, 0));
        }

        for (int row = 1; row < GridRows; row++)
        {
            cells.Add(new Vector2Int(GridColumns - 1, row));
        }

        for (int column = GridColumns - 2; column >= 0; column--)
        {
            cells.Add(new Vector2Int(column, GridRows - 1));
        }

        return cells;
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

    private void BuildRoomKit(System.Random random)
    {
        grid = new KitRoom[GridColumns, GridRows];
        PlaceRouteRooms(random);
        PlaceSideRooms(random);

        foreach (KitRoom room in Rooms)
        {
            BuildRoomParts(room, random);
        }

        BuildRail();
        ConnectDoorways(random);
        SealUnusedDoorways(random);
    }

    private void PlaceRouteRooms(System.Random random)
    {
        List<Vector2Int> cells = RouteCells();
        int top = GridColumns - 1 + (GridRows - 1) / 2;
        RoomTemplate[] straights = { RoomTemplate.Gallery, RoomTemplate.PillarHall, RoomTemplate.Grotto, RoomTemplate.SpireCave };
        bool[] riftUsed = new bool[2];
        RoomTemplate previous = RoomTemplate.Station;
        float floor = 0f;
        float[] steps = { -2f, 0f, 0f, 2f };

        for (int i = 0; i < cells.Count; i++)
        {
            Vector2Int cell = cells[i];
            int incoming = i > 0 ? DirectionBetween(cells[i - 1], cell) : DirectionBetween(cell, cells[i + 1]);
            int outgoing = i < cells.Count - 1 ? DirectionBetween(cell, cells[i + 1]) : incoming;
            KitRoom room = new KitRoom
            {
                Column = cell.x,
                Row = cell.y,
                Center = CellCenter(cell.x, cell.y),
                Floor = floor,
                RouteIndex = i,
                Forward = incoming
            };

            if (i == 0 || i == cells.Count - 1)
            {
                room.Template = RoomTemplate.Station;
            }
            else if (incoming != outgoing)
            {
                room.Template = RoomTemplate.Bend;
                room.LeftTurn = outgoing == (incoming + 1) % 4;
            }
            else if (i == top)
            {
                room.Template = RoomTemplate.Dome;
            }
            else
            {
                int arm = i < top ? 0 : 1;
                int fromEnd = Mathf.Min(i, cells.Count - 1 - i);
                if (!riftUsed[arm] && fromEnd >= 3 && random.Next(4) == 0)
                {
                    riftUsed[arm] = true;
                    room.Template = RoomTemplate.RiftCrossing;
                }
                else
                {
                    RoomTemplate pick;
                    do
                    {
                        pick = straights[random.Next(straights.Length)];
                    }
                    while (pick == previous);
                    room.Template = pick;
                }
            }

            previous = room.Template;
            AddRoom(room);
            Route.Add(room);
            if (i > 0)
            {
                room.Doors[(incoming + 2) % 4] = true;
            }

            if (i < cells.Count - 1)
            {
                room.Doors[outgoing] = true;
            }
        }

        for (int i = 1; i < Route.Count; i++)
        {
            float gap = Cell - Reach(Route[i - 1].Template) - Reach(Route[i].Template);
            floor = gap >= 5f ? Mathf.Clamp(floor + steps[random.Next(steps.Length)], -4f, 8f) : floor;
            Route[i].Floor = floor;
        }
    }

    private static float Reach(RoomTemplate template)
    {
        switch (template)
        {
            case RoomTemplate.Station: return 15.5f;
            case RoomTemplate.Gallery: return 16.5f;
            case RoomTemplate.PillarHall: return 16.5f;
            case RoomTemplate.RiftCrossing: return 16.5f;
            case RoomTemplate.Grotto: return 17.8f;
            case RoomTemplate.SpireCave: return 17.5f;
            default: return HalfCell;
        }
    }

    private void AddRoom(KitRoom room)
    {
        grid[room.Column, room.Row] = room;
        Rooms.Add(room);
    }

    private void PlaceSideRooms(System.Random random)
    {
        int middle = (GridRows - 1) / 2;
        List<int> columns = new List<int>();
        for (int column = 1; column < GridColumns - 1; column++)
        {
            columns.Add(column);
        }

        Shuffle(columns, random);
        int count = Mathf.Min(columns.Count, 4 + random.Next(2));
        List<RoomTemplate> pool = new List<RoomTemplate> { RoomTemplate.Geode, RoomTemplate.SpirePocket, RoomTemplate.BoulderField, RoomTemplate.CrystalPocket, RoomTemplate.AbyssRoom, RoomTemplate.BoulderChase };
        Shuffle(pool, random);

        for (int i = 0; i < count; i++)
        {
            int column = columns[i];
            RoomTemplate template = pool[i % pool.Count];
            KitRoom south = RoomAt(column, middle - 1);
            KitRoom north = RoomAt(column, middle + 1);
            int roll = random.Next(100);
            bool toSouth = roll < 45 || roll >= 80;
            bool toNorth = roll >= 45;
            if (template == RoomTemplate.BoulderChase && toSouth && toNorth)
            {
                toNorth = false;
            }

            if (south != null && south.Template == RoomTemplate.RiftCrossing && toNorth)
            {
                toSouth = false;
            }

            if (north != null && north.Template == RoomTemplate.RiftCrossing && toSouth)
            {
                toNorth = false;
            }

            float baseFloor = toSouth && toNorth ? (south.Floor + north.Floor) * 0.5f : (toSouth ? south.Floor : north.Floor);
            float[] offsets = template == RoomTemplate.BoulderChase ? new[] { 2f, 4f } : (toSouth && toNorth ? new[] { -4f, 0f, 4f } : new[] { -8f, -4f, 0f, 4f, 8f });
            float floor = Mathf.Clamp(baseFloor + offsets[random.Next(offsets.Length)] + (template == RoomTemplate.Geode ? -3f : 0f), -8f, 16f);

            KitRoom room = new KitRoom
            {
                Column = column,
                Row = middle,
                Center = CellCenter(column, middle),
                Floor = floor,
                Template = template
            };

            room.Doors[3] = toSouth;
            room.Doors[1] = toNorth;
            if (toSouth)
            {
                south.Doors[1] = true;
            }

            if (toNorth)
            {
                north.Doors[3] = true;
            }

            room.Forward = toSouth ? 1 : 3;
            if (template != RoomTemplate.AbyssRoom && template != RoomTemplate.BoulderChase && random.Next(2) == 0)
            {
                room.Forward = random.Next(4);
            }

            AddRoom(room);
        }

        for (int column = 0; column < GridColumns - 1; column++)
        {
            KitRoom a = RoomAt(column, middle);
            KitRoom b = RoomAt(column + 1, middle);
            if (a == null || b == null || a.IsRoute || b.IsRoute || a.Template == RoomTemplate.BoulderChase || b.Template == RoomTemplate.BoulderChase || random.Next(2) == 0)
            {
                continue;
            }

            a.Doors[0] = true;
            b.Doors[2] = true;
        }
    }

    private CavernChamber AddPart(KitRoom room, CavernChamberKind kind, CavernShape shape, Vector2 local, float halfX, float halfZ, float floorOffset, float edge, float dome, System.Random random)
    {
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
                AddPart(room, CavernChamberKind.Boulders, CavernShape.Hall, Vector2.zero, 16f, 13f, 0f, 8f, Range(random, 14f, 17f), random);
                AddRoomRift(room, 0f, 13f, 6f, random);
                Vector2 walkA = room.ToWorld(new Vector2(-6.5f, 9.5f));
                Vector2 walkB = room.ToWorld(new Vector2(6.5f, 9.5f));
                Bridges.Add(new CavernBridge { Start = new Vector3(walkA.x, room.Floor, walkA.y), End = new Vector3(walkB.x, room.Floor, walkB.y), Width = 2.6f });
                break;
            case RoomTemplate.Bend:
                AddPart(room, random.Next(2) == 0 ? CavernChamberKind.Boulders : CavernChamberKind.Grotto, CavernShape.Round, new Vector2(-5f, room.LeftTurn ? 5f : -5f), 14f, 14f, 0f, 6.5f, Range(random, 11f, 14f), random);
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
                Bridges.Add(new CavernBridge { Start = new Vector3(bridgeA.x, room.Floor, bridgeA.y), End = new Vector3(bridgeB.x, room.Floor, bridgeB.y), Width = 1.8f });
                break;
            case RoomTemplate.BoulderChase:
                AddPart(room, CavernChamberKind.Chase, CavernShape.Hall, new Vector2(1.5f, 0f), 16.5f, 4.5f, 0f, 5f, 7f, random);
                break;
        }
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
            float to = last ? 12f : HalfCell;
            int steps = Mathf.CeilToInt((to - from) / 1.5f);
            for (int i = 0; i <= steps; i++)
            {
                float x = Mathf.Lerp(from, to, i / (float)steps);
                float bow = room.Template == RoomTemplate.Station ? 0f : wiggle * Mathf.Sin(Mathf.PI * (x + HalfCell) / Cell);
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
            float amplitude = room.Template == RoomTemplate.Dome ? 3f : (room.Template == RoomTemplate.RiftCrossing ? 2f : 5f);
            List<Vector2> part = RoomRailPath(room, amplitude * sign);
            if (room.Template != RoomTemplate.Station && room.Template != RoomTemplate.Bend)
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

        for (int k = 0; k < Route.Count - 1; k++)
        {
            KitRoom a = Route[k];
            KitRoom b = Route[k + 1];
            CavernTunnel leg = new CavernTunnel
            {
                From = a.Parts[0].Id,
                To = b.Parts[0].Id,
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

                if (room.IsRoute && other.IsRoute && Mathf.Abs(room.RouteIndex - other.RouteIndex) == 1)
                {
                    continue;
                }

                AddDoorway(room, other, random);
            }
        }
    }

    private void AddDoorway(KitRoom a, KitRoom b, System.Random random)
    {
        CavernTunnel tunnel = new CavernTunnel
        {
            From = a.Parts[0].Id,
            To = b.Parts[0].Id,
            Width = Range(random, 5f, 6.5f),
            Headroom = Range(random, 4.5f, 6f),
            FloorFrom = a.Floor,
            FloorTo = b.Floor
        };

        Vector2 start = a.Center;
        Vector2 end = b.Center;
        const int samples = 16;
        float total = 0f;
        for (int i = 0; i <= samples; i++)
        {
            Vector2 point = Vector2.Lerp(start, end, i / (float)samples);
            if (i > 0)
            {
                total += (point - tunnel.Points[i - 1]).magnitude;
            }

            tunnel.Points.Add(point);
            tunnel.Distances.Add(total);
        }

        tunnel.Length = total;
        SetRamp(tunnel, a, b);
        float run = tunnel.RampEnd - tunnel.RampStart;
        float rise = Mathf.Abs(a.Floor - b.Floor);
        if (rise > 0.5f && (run < 6f || rise / Mathf.Max(0.01f, run) > 0.62f))
        {
            tunnel.Cliff = true;
        }

        Tunnels.Add(tunnel);
    }

    private void SealUnusedDoorways(System.Random random)
    {
        foreach (KitRoom room in Rooms)
        {
            if (room.Template == RoomTemplate.BoulderChase)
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
        if (DistanceToPolylineList(sealPoint, RailLegs) < RailWidth * 0.5f + 3f)
        {
            return;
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
