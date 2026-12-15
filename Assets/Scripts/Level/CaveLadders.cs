using System.Collections.Generic;
using UnityEngine;

public struct CavernLadder
{
    public Vector3 Foot;
    public Vector3 Top;
    public int Chamber;
}

public partial class CavernLayout
{
    private const float LadderFootReach = 1.7f;
    private const float LadderTopReach = 1.9f;
    private const float LadderFloorTolerance = 0.9f;

    public readonly List<CavernLadder> Ladders = new List<CavernLadder>();

    private void PlanLadder(Vector3 foot, Vector3 top, int chamber)
    {
        Ladders.Add(new CavernLadder { Foot = foot, Top = top, Chamber = chamber });
    }

    private void PlanPassageLadders()
    {
        foreach (CavernNook nook in Nooks)
        {
            if (!nook.Raised)
            {
                continue;
            }

            CavernTunnel tunnel = nook.Tunnel;
            float floor = tunnel.FloorFrom;
            float rim = -1f;
            for (float d = 0f; d < tunnel.Length; d += 0.2f)
            {
                if (SampleFloor(tunnel.PointAt(d)) >= floor - 0.25f)
                {
                    rim = d;
                    break;
                }
            }

            if (rim <= 0f)
            {
                continue;
            }

            Vector2 foot = tunnel.PointAt(Mathf.Max(0f, rim - 3f));
            Vector2 top = tunnel.PointAt(rim + 1.2f);
            PlanLadder(new Vector3(foot.x, nook.RailFloor, foot.y), new Vector3(top.x, floor, top.y), -1);
        }

        foreach (CavernTunnel tunnel in Tunnels)
        {
            if (!tunnel.Cliff)
            {
                continue;
            }

            bool lowAtEnd = tunnel.FloorTo < tunnel.FloorFrom;
            float high = Mathf.Max(tunnel.FloorFrom, tunnel.FloorTo);
            float low = Mathf.Min(tunnel.FloorFrom, tunnel.FloorTo);
            if (high - low < 2.5f)
            {
                continue;
            }

            float direction = lowAtEnd ? 1f : -1f;
            float s = lowAtEnd ? 0f : tunnel.Length;
            float edge = -1f;
            for (int i = 0; i < 4000; i++)
            {
                if (s < -0.01f || s > tunnel.Length + 0.01f)
                {
                    break;
                }

                if (SampleFloor(tunnel.PointAt(s)) < high - 1f)
                {
                    edge = s;
                    break;
                }

                s += direction * 0.25f;
            }

            if (edge < 0f)
            {
                continue;
            }

            float bottom = edge;
            for (int i = 0; i < 80; i++)
            {
                float next = bottom + direction * 0.25f;
                Vector2 point = PointAlong(tunnel, next);
                if (!IsOpenAt(point) || SampleFloor(point) <= low + 0.3f)
                {
                    bottom = next;
                    break;
                }

                bottom = next;
            }

            Vector2 foot = PointAlong(tunnel, bottom + direction * 1.2f);
            Vector2 top = PointAlong(tunnel, edge - direction * 1.4f);
            if (IsOpenAt(foot) && IsOpenAt(top))
            {
                PlanLadder(new Vector3(foot.x, SampleFloor(foot), foot.y), new Vector3(top.x, high, top.y), -1);
            }
        }
    }

    private static Vector2 PointAlong(CavernTunnel tunnel, float s)
    {
        if (s >= 0f && s <= tunnel.Length)
        {
            return tunnel.PointAt(s);
        }

        float end = s < 0f ? 0f : tunnel.Length;
        Vector2 direction = tunnel.DirectionAt(end);
        return tunnel.PointAt(end) + direction * (s - end);
    }

    private void LadderCells(Vector3 anchor, float reach, int minX, int maxX, int minZ, int maxZ, List<Vector2Int> cells)
    {
        cells.Clear();
        Vector2 flat = new Vector2(anchor.x, anchor.z);
        int fromX = Mathf.Max(minX, Mathf.FloorToInt((flat.x - reach) / Step));
        int toX = Mathf.Min(maxX, Mathf.CeilToInt((flat.x + reach) / Step));
        int fromZ = Mathf.Max(minZ, Mathf.FloorToInt((flat.y - reach) / Step));
        int toZ = Mathf.Min(maxZ, Mathf.CeilToInt((flat.y + reach) / Step));
        for (int x = fromX; x <= toX; x++)
        {
            for (int z = fromZ; z <= toZ; z++)
            {
                if (Open[x, z] && (VertexPoint(x, z) - flat).magnitude <= reach && Mathf.Abs(Floor[x, z] - anchor.y) <= LadderFloorTolerance)
                {
                    cells.Add(new Vector2Int(x, z));
                }
            }
        }
    }

    private bool SpreadByLadders(int ladderStart, int minX, int maxX, int minZ, int maxZ, bool[,] seen, Queue<Vector2Int> queue)
    {
        bool spread = false;
        List<Vector2Int> foot = new List<Vector2Int>();
        List<Vector2Int> top = new List<Vector2Int>();
        for (int i = ladderStart; i < Ladders.Count; i++)
        {
            LadderCells(Ladders[i].Foot, LadderFootReach, minX, maxX, minZ, maxZ, foot);
            LadderCells(Ladders[i].Top, LadderTopReach, minX, maxX, minZ, maxZ, top);
            if (foot.Count == 0 || top.Count == 0)
            {
                continue;
            }

            bool footSeen = foot.Exists(cell => seen[cell.x - minX, cell.y - minZ]);
            bool topSeen = top.Exists(cell => seen[cell.x - minX, cell.y - minZ]);
            if (footSeen == topSeen)
            {
                continue;
            }

            foreach (Vector2Int cell in footSeen ? top : foot)
            {
                if (!seen[cell.x - minX, cell.y - minZ])
                {
                    seen[cell.x - minX, cell.y - minZ] = true;
                    queue.Enqueue(cell);
                    spread = true;
                }
            }
        }

        return spread;
    }

    private const float MapWalkStep = 1.6f;
    private const float MaxLadderRise = 40f;

    private bool MapCellWalkable(int x, int z)
    {
        return Open[x, z] && Floor[x, z] > RiftFloor + 1f && Ceiling[x, z] - Floor[x, z] >= 2.8f;
    }

    private bool MapTarget(int x, int z)
    {
        if (!MapCellWalkable(x, z))
        {
            return false;
        }

        Vector2 point = VertexPoint(x, z);
        foreach (CavernChamber chamber in Chambers)
        {
            if (chamber.Room == null || chamber.Room.IsRoute)
            {
                continue;
            }

            if ((point - chamber.Center).magnitude <= chamber.OuterRadius && Inside(chamber, point, 1.6f) && !OnWalkwayIsland(chamber, point))
            {
                return true;
            }
        }

        return false;
    }

    private void MapFill(bool[,] seen, Queue<Vector2Int> queue)
    {
        List<Vector2Int> foot = new List<Vector2Int>();
        List<Vector2Int> top = new List<Vector2Int>();
        bool more = true;
        while (more)
        {
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int step in WalkSteps)
                {
                    int x = cell.x + step.x;
                    int z = cell.y + step.y;
                    if (x < 0 || z < 0 || x >= Columns || z >= Rows || seen[x, z] || !MapCellWalkable(x, z) || Mathf.Abs(Floor[x, z] - Floor[cell.x, cell.y]) > MapWalkStep)
                    {
                        continue;
                    }

                    seen[x, z] = true;
                    queue.Enqueue(new Vector2Int(x, z));
                }
            }

            more = false;
            foreach (CavernLadder ladder in Ladders)
            {
                LadderCells(ladder.Foot, LadderFootReach, 0, Columns - 1, 0, Rows - 1, foot);
                LadderCells(ladder.Top, LadderTopReach, 0, Columns - 1, 0, Rows - 1, top);
                if (foot.Count == 0 || top.Count == 0)
                {
                    continue;
                }

                bool footSeen = foot.Exists(c => seen[c.x, c.y]);
                bool topSeen = top.Exists(c => seen[c.x, c.y]);
                if (footSeen == topSeen)
                {
                    continue;
                }

                foreach (Vector2Int c in footSeen ? top : foot)
                {
                    if (!seen[c.x, c.y] && MapCellWalkable(c.x, c.y))
                    {
                        seen[c.x, c.y] = true;
                        queue.Enqueue(c);
                        more = true;
                    }
                }
            }

            for (int i = 0; i < Bridges.Count; i++)
            {
                more |= LinkCells(Bridges[i].Start, Bridges[i].End, seen, queue);
                if (i + 1 < Bridges.Count && (Bridges[i].End - Bridges[i + 1].Start).magnitude < 5.5f)
                {
                    more |= LinkCells(Bridges[i].Start, Bridges[i + 1].End, seen, queue);
                }
            }
        }
    }

    private bool NearWalkableCell(Vector3 anchor, out Vector2Int cell)
    {
        cell = Vector2Int.zero;
        float best = float.MaxValue;
        int cx = Mathf.RoundToInt(anchor.x / Step);
        int cz = Mathf.RoundToInt(anchor.z / Step);
        for (int x = Mathf.Max(0, cx - 2); x <= Mathf.Min(Columns - 1, cx + 2); x++)
        {
            for (int z = Mathf.Max(0, cz - 2); z <= Mathf.Min(Rows - 1, cz + 2); z++)
            {
                float distance = (VertexPoint(x, z) - new Vector2(anchor.x, anchor.z)).magnitude;
                if (MapCellWalkable(x, z) && Mathf.Abs(Floor[x, z] - anchor.y) <= 1.5f && distance < best)
                {
                    best = distance;
                    cell = new Vector2Int(x, z);
                }
            }
        }

        return best < float.MaxValue;
    }

    private bool LinkCells(Vector3 from, Vector3 to, bool[,] seen, Queue<Vector2Int> queue)
    {
        if (!NearWalkableCell(from, out Vector2Int a) || !NearWalkableCell(to, out Vector2Int b) || seen[a.x, a.y] == seen[b.x, b.y])
        {
            return false;
        }

        Vector2Int next = seen[a.x, a.y] ? b : a;
        seen[next.x, next.y] = true;
        queue.Enqueue(next);
        return true;
    }

    public int UnreachedMapCells { get; private set; }

    public void SeedRailCells(CavernTunnel leg, float s, bool[,] seen, Queue<Vector2Int> queue)
    {
        Vector2 point = leg.PointAt(s);
        float railFloor = leg.FloorAt(s);
        float reach = RailWidth * 0.5f + 1.5f;
        int fromX = Mathf.Max(0, Mathf.FloorToInt((point.x - reach) / Step));
        int toX = Mathf.Min(Columns - 1, Mathf.CeilToInt((point.x + reach) / Step));
        int fromZ = Mathf.Max(0, Mathf.FloorToInt((point.y - reach) / Step));
        int toZ = Mathf.Min(Rows - 1, Mathf.CeilToInt((point.y + reach) / Step));
        for (int x = fromX; x <= toX; x++)
        {
            for (int z = fromZ; z <= toZ; z++)
            {
                if (!seen[x, z] && MapCellWalkable(x, z) && (VertexPoint(x, z) - point).magnitude <= reach && Mathf.Abs(Floor[x, z] - railFloor) <= 2f)
                {
                    seen[x, z] = true;
                    queue.Enqueue(new Vector2Int(x, z));
                }
            }
        }
    }

    private void ConnectWholeMap()
    {
        bool[,] target = new bool[Columns, Rows];
        for (int x = 0; x < Columns; x++)
        {
            for (int z = 0; z < Rows; z++)
            {
                target[x, z] = MapTarget(x, z);
            }
        }

        for (int round = 0; round < 40; round++)
        {
            bool[,] seen = new bool[Columns, Rows];
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            foreach (List<CavernTunnel> legs in new[] { RailLegs, CrossLegs })
            {
                foreach (CavernTunnel leg in legs)
                {
                    for (float s = 0f; s <= leg.Length; s += 1f)
                    {
                        SeedRailCells(leg, s, seen, queue);
                    }
                }
            }

            MapFill(seen, queue);
            int[,] group = new int[Columns, Rows];
            List<bool> wanted = new List<bool> { false };
            HashSet<int> linked = new HashSet<int>();
            int missing = 0;
            for (int x = 0; x < Columns; x++)
            {
                for (int z = 0; z < Rows; z++)
                {
                    if (seen[x, z] || group[x, z] != 0 || !MapCellWalkable(x, z))
                    {
                        continue;
                    }

                    int id = wanted.Count;
                    bool hasTarget = false;
                    Queue<Vector2Int> fill = new Queue<Vector2Int>();
                    fill.Enqueue(new Vector2Int(x, z));
                    group[x, z] = id;
                    while (fill.Count > 0)
                    {
                        Vector2Int cell = fill.Dequeue();
                        hasTarget |= target[cell.x, cell.y];
                        foreach (Vector2Int step in WalkSteps)
                        {
                            int nx = cell.x + step.x;
                            int nz = cell.y + step.y;
                            if (nx < 0 || nz < 0 || nx >= Columns || nz >= Rows || seen[nx, nz] || group[nx, nz] != 0 || !MapCellWalkable(nx, nz) || Mathf.Abs(Floor[nx, nz] - Floor[cell.x, cell.y]) > MapWalkStep)
                            {
                                continue;
                            }

                            group[nx, nz] = id;
                            fill.Enqueue(new Vector2Int(nx, nz));
                        }
                    }

                    wanted.Add(hasTarget);
                }
            }

            for (int x = 0; x < Columns; x++)
            {
                for (int z = 0; z < Rows; z++)
                {
                    if (target[x, z] && !seen[x, z])
                    {
                        missing++;
                    }
                }
            }

            for (int pass = 0; pass < 12; pass++)
            {
                linked.Clear();
                for (int x = 0; x < Columns; x++)
                {
                    for (int z = 0; z < Rows; z++)
                    {
                        if (group[x, z] == 0 || wanted[group[x, z]])
                        {
                            continue;
                        }

                        foreach (Vector2Int step in WalkSteps)
                        {
                            for (int k = 1; k <= 4; k++)
                            {
                                int nx = x + step.x * k;
                                int nz = z + step.y * k;
                                if (nx < 0 || nz < 0 || nx >= Columns || nz >= Rows || seen[nx, nz])
                                {
                                    break;
                                }

                                if (group[nx, nz] != 0 && group[nx, nz] != group[x, z] && wanted[group[nx, nz]])
                                {
                                    linked.Add(group[x, z]);
                                    break;
                                }
                            }
                        }
                    }
                }

                if (linked.Count == 0)
                {
                    break;
                }

                foreach (int id in linked)
                {
                    wanted[id] = true;
                }
            }

            UnreachedMapCells = missing;
            if (missing == 0 || !AddMapLadder(seen, group, wanted))
            {
                return;
            }
        }
    }

    private bool AddMapLadder(bool[,] seen, int[,] group, List<bool> wanted)
    {
        float bestScore = float.MaxValue;
        Vector2Int bestLow = Vector2Int.zero;
        Vector2Int bestHigh = Vector2Int.zero;
        for (int x = 1; x < Columns - 1; x++)
        {
            for (int z = 1; z < Rows - 1; z++)
            {
                if (!seen[x, z])
                {
                    continue;
                }

                foreach (Vector2Int step in WalkSteps)
                {
                    for (int k = 1; k <= 4; k++)
                    {
                        int nx = x + step.x * k;
                        int nz = z + step.y * k;
                        if (nx < 1 || nz < 1 || nx >= Columns - 1 || nz >= Rows - 1 || seen[nx, nz])
                        {
                            break;
                        }

                        if (group[nx, nz] == 0 || !wanted[group[nx, nz]])
                        {
                            continue;
                        }

                        float rise = Mathf.Abs(Floor[nx, nz] - Floor[x, z]);
                        float score = rise + k * 0.75f;
                        if (score >= bestScore || rise > MaxLadderRise)
                        {
                            break;
                        }

                        bool upward = Floor[nx, nz] > Floor[x, z];
                        Vector2Int low = upward ? new Vector2Int(x, z) : new Vector2Int(nx, nz);
                        Vector2Int high = upward ? new Vector2Int(nx, nz) : new Vector2Int(x, z);
                        Vector2Int up = upward ? step : -step;
                        Vector2Int stand = low - up;
                        Vector2Int land = high + up;
                        if (stand.x < 0 || stand.y < 0 || land.x < 0 || land.y < 0 || stand.x >= Columns || land.x >= Columns || stand.y >= Rows || land.y >= Rows)
                        {
                            break;
                        }

                        if (!MapCellWalkable(stand.x, stand.y) || !MapCellWalkable(land.x, land.y) || Mathf.Abs(Floor[stand.x, stand.y] - Floor[low.x, low.y]) > MapWalkStep || Mathf.Abs(Floor[land.x, land.y] - Floor[high.x, high.y]) > MapWalkStep)
                        {
                            break;
                        }

                        bool clear = true;
                        for (int i = 0; i <= k; i++)
                        {
                            int cx = x + step.x * i;
                            int cz = z + step.y * i;
                            if (!Open[cx, cz])
                            {
                                clear = false;
                                break;
                            }
                        }

                        if (clear)
                        {
                            bestScore = score;
                            bestLow = low;
                            bestHigh = high;
                        }

                        break;
                    }
                }
            }
        }

        if (bestScore == float.MaxValue)
        {
            return false;
        }

        Vector2 lowPoint = VertexPoint(bestLow.x, bestLow.y);
        Vector2 highPoint = VertexPoint(bestHigh.x, bestHigh.y);
        Vector2 direction = (highPoint - lowPoint).normalized;
        Vector2 foot = lowPoint - direction * 0.6f;
        Vector2 top = highPoint + direction * 0.9f;
        PlanLadder(new Vector3(foot.x, Floor[bestLow.x, bestLow.y], foot.y), new Vector3(top.x, Floor[bestHigh.x, bestHigh.y], top.y), -1);
        return true;
    }
}
