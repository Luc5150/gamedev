using System.Collections.Generic;
using UnityEngine;

public enum CavernReliefKind
{
    Shelf,
    Mesa,
    Pit,
    Pillar,
    LowRoof
}

public struct CavernRelief
{
    public CavernReliefKind Kind;
    public Vector3 Center;
    public float Radius;
    public int Chamber;
    public Vector3 ClimbFoot;
    public Vector3 ClimbTop;
}

public struct CavernNook
{
    public CavernTunnel Tunnel;
    public float RailFloor;
    public bool Raised;
    public Vector2 Mouth;
}

public partial class CavernLayout
{
    private const float WalkStep = 1.15f;
    private const float ShelfMin = 4.2f;

    public readonly List<CavernRelief> Reliefs = new List<CavernRelief>();
    public readonly List<CavernNook> Nooks = new List<CavernNook>();
    public int ReliefChambers { get; private set; }
    public int ReliefReverts { get; private set; }

    private bool[,] reliefGuard;
    private bool[,] reliefTouched;

    public static bool TakesRelief(CavernChamber chamber)
    {
        if (chamber.Room == null || chamber.Room.IsRoute || chamber.OpenSky || chamber.LowGravity)
        {
            return false;
        }

        switch (chamber.Kind)
        {
            case CavernChamberKind.Mine:
            case CavernChamberKind.Hand:
            case CavernChamberKind.Chase:
            case CavernChamberKind.Mouth:
            case CavernChamberKind.Sinkhole:
            case CavernChamberKind.Hollow:
                return false;
        }

        return chamber.Room.Template != RoomTemplate.AbyssRoom && chamber.Room.Template != RoomTemplate.RiftCrossing;
    }

    private void ShapeRelief()
    {
        System.Random random = new System.Random(Seed ^ 0x6E1A3F21);
        reliefGuard = new bool[Columns, Rows];
        reliefTouched = new bool[Columns, Rows];
        List<CavernChamber> shaped = new List<CavernChamber>(Chambers);
        foreach (CavernChamber chamber in shaped)
        {
            if (TakesRelief(chamber))
            {
                ShapeChamber(chamber, random);
            }
        }

        reliefGuard = null;
        reliefTouched = null;
    }

    private void Bounds(CavernChamber chamber, out int minX, out int maxX, out int minZ, out int maxZ)
    {
        float reach = chamber.OuterRadius + 2f;
        minX = Mathf.Max(1, Mathf.FloorToInt((chamber.Center.x - reach) / Step));
        maxX = Mathf.Min(Columns - 2, Mathf.CeilToInt((chamber.Center.x + reach) / Step));
        minZ = Mathf.Max(1, Mathf.FloorToInt((chamber.Center.y - reach) / Step));
        maxZ = Mathf.Min(Rows - 2, Mathf.CeilToInt((chamber.Center.y + reach) / Step));
    }

    private bool Inside(CavernChamber chamber, Vector2 point, float shrink)
    {
        return (point - chamber.Center).magnitude <= chamber.RadiusAt(point) - shrink;
    }

    private bool GuardedPoint(CavernChamber chamber, Vector2 point, bool centre = true)
    {
        if (centre && (point - chamber.Center).magnitude < chamber.RadiusAt(point) * 0.3f)
        {
            return true;
        }

        if (InTrainCorridor(point, 3f))
        {
            return true;
        }

        foreach (CavernTunnel tunnel in CarvedTunnels())
        {
            if (tunnel.DistanceTo(point, out _) < tunnel.Width * 0.5f + 2f)
            {
                return true;
            }
        }

        foreach (CavernBridge bridge in Bridges)
        {
            Vector2 a = new Vector2(bridge.Start.x, bridge.Start.z);
            Vector2 b = new Vector2(bridge.End.x, bridge.End.z);
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            if ((point - (a + ab * t)).magnitude < bridge.Width + 3f)
            {
                return true;
            }
        }

        foreach (CavernChamber other in Chambers)
        {
            if (other != chamber && other.Room != chamber.Room && (point - other.Center).magnitude < other.RadiusAt(point) + 3f)
            {
                return true;
            }
        }

        return false;
    }

    private void ShapeChamber(CavernChamber chamber, System.Random random)
    {
        Bounds(chamber, out int minX, out int maxX, out int minZ, out int maxZ);
        int width = maxX - minX + 1;
        int depth = maxZ - minZ + 1;
        float[,] floorBackup = new float[width, depth];
        float[,] ceilingBackup = new float[width, depth];
        bool[,] openBackup = new bool[width, depth];
        bool[,] touchedBackup = new bool[width, depth];
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                floorBackup[x - minX, z - minZ] = Floor[x, z];
                ceilingBackup[x - minX, z - minZ] = Ceiling[x, z];
                openBackup[x - minX, z - minZ] = Open[x, z];
                touchedBackup[x - minX, z - minZ] = reliefTouched[x, z];
                Vector2 point = VertexPoint(x, z);
                if (!Open[x, z] || reliefTouched[x, z] || !Inside(chamber, point, 0f))
                {
                    continue;
                }

                reliefGuard[x, z] = GuardedPoint(chamber, point);
                if (!reliefGuard[x, z])
                {
                    cells.Add(new Vector2Int(x, z));
                }
            }
        }

        if (cells.Count < 40)
        {
            return;
        }

        int reliefStart = Reliefs.Count;
        int gimmickStart = Gimmicks.Count;
        int tierStart = Tiers.Count;
        int ladderStart = Ladders.Count;
        int turnStart = gimmickTurn;
        float size = chamber.Shape == CavernShape.Round ? chamber.Radius : Mathf.Min(chamber.HalfX, chamber.HalfZ) * 1.15f;
        for (int pass = 0; pass < 2; pass++)
        {
            bool full = pass == 0;
            List<Vector3> placed = new List<Vector3>();
            ShapeGimmick(chamber, random, placed);
            bool deepPit = Gimmicks.Count > gimmickStart && (Gimmicks[Gimmicks.Count - 1].Kind == CavernGimmickKind.PlankPit || Gimmicks[Gimmicks.Count - 1].Kind == CavernGimmickKind.Collapse);
            int pillars = size > 12.5f ? 3 : 2;
            for (int i = 0; i < pillars; i++)
            {
                TryPillar(chamber, random, placed);
            }

            if (full)
            {
                ShapeTiers(chamber, random, placed);
                if (!deepPit && random.Next(100) < 45)
                {
                    TryPit(chamber, random, placed);
                }

                TryShelf(chamber, random, placed);
                TryMesa(chamber, random, placed);
            }

            ShapeMounds(chamber, random, placed);
            if (full && random.Next(100) < 50)
            {
                TryLowRoof(chamber, random);
            }

            if (ChamberReachable(chamber, minX, maxX, minZ, maxZ, ladderStart))
            {
                ReliefChambers++;
                return;
            }

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    Floor[x, z] = floorBackup[x - minX, z - minZ];
                    Ceiling[x, z] = ceilingBackup[x - minX, z - minZ];
                    Open[x, z] = openBackup[x - minX, z - minZ];
                    reliefTouched[x, z] = touchedBackup[x - minX, z - minZ];
                }
            }

            Reliefs.RemoveRange(reliefStart, Reliefs.Count - reliefStart);
            Gimmicks.RemoveRange(gimmickStart, Gimmicks.Count - gimmickStart);
            Tiers.RemoveRange(tierStart, Tiers.Count - tierStart);
            Ladders.RemoveRange(ladderStart, Ladders.Count - ladderStart);
            gimmickTurn = turnStart;
            ReliefReverts++;
        }
    }

    private bool PickReliefSpot(CavernChamber chamber, System.Random random, float minFraction, float maxFraction, float radius, float freeRadius, List<Vector3> placed, out Vector2 spot)
    {
        for (int attempt = 0; attempt < 24; attempt++)
        {
            float angle = Range(random, 0f, Mathf.PI * 2f);
            float limit = chamber.RadiusAtAngle(angle);
            float distance = Range(random, minFraction, maxFraction) * limit;
            spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            if (distance + radius > limit - 1f)
            {
                continue;
            }

            bool clash = false;
            foreach (Vector3 other in placed)
            {
                if ((new Vector2(other.x, other.y) - spot).magnitude < other.z + radius + 3f)
                {
                    clash = true;
                    break;
                }
            }

            if (!clash && AreaFree(chamber, spot, freeRadius))
            {
                return true;
            }
        }

        spot = Vector2.zero;
        return false;
    }

    private bool AreaFree(CavernChamber chamber, Vector2 spot, float radius)
    {
        ForCells(spot, radius, (x, z, distance) => true, out bool blocked, chamber);
        return !blocked;
    }

    private delegate bool CellCheck(int x, int z, float distance);

    private void ForCells(Vector2 spot, float radius, CellCheck visit, out bool blocked, CavernChamber chamber)
    {
        blocked = false;
        int minX = Mathf.Max(0, Mathf.FloorToInt((spot.x - radius) / Step));
        int maxX = Mathf.Min(Columns - 1, Mathf.CeilToInt((spot.x + radius) / Step));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((spot.y - radius) / Step));
        int maxZ = Mathf.Min(Rows - 1, Mathf.CeilToInt((spot.y + radius) / Step));
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                float distance = (VertexPoint(x, z) - spot).magnitude;
                if (distance > radius)
                {
                    continue;
                }

                if (!Open[x, z] || reliefGuard[x, z] || reliefTouched[x, z] || !Inside(chamber, VertexPoint(x, z), 0f))
                {
                    blocked = true;
                    continue;
                }

                visit(x, z, distance);
            }
        }
    }

    private void TryPillar(CavernChamber chamber, System.Random random, List<Vector3> placed)
    {
        float radius = Range(random, 1.7f, 2.9f);
        if (!PickReliefSpot(chamber, random, 0.32f, 0.85f, radius, radius + 1.6f, placed, out Vector2 spot))
        {
            return;
        }

        ForCells(spot, radius, (x, z, distance) =>
        {
            Open[x, z] = false;
            reliefTouched[x, z] = true;
            return true;
        }, out _, chamber);
        placed.Add(new Vector3(spot.x, spot.y, radius));
        Reliefs.Add(new CavernRelief { Kind = CavernReliefKind.Pillar, Center = new Vector3(spot.x, chamber.Floor, spot.y), Radius = radius, Chamber = chamber.Id });
    }

    private void TryMesa(CavernChamber chamber, System.Random random, List<Vector3> placed)
    {
        float radius = Range(random, 2.6f, 4.2f);
        if (!PickReliefSpot(chamber, random, 0.3f, 0.7f, radius, 1.6f, placed, out Vector2 spot))
        {
            return;
        }

        float height = Range(random, ShelfMin, 5.2f);
        float top = chamber.Floor + height;
        ForCells(spot, radius, (x, z, distance) =>
        {
            Floor[x, z] = top;
            Ceiling[x, z] = Mathf.Max(Ceiling[x, z], top + 3.6f);
            reliefTouched[x, z] = true;
            return true;
        }, out _, chamber);
        placed.Add(new Vector3(spot.x, spot.y, radius));
        Vector2 outward = (spot - chamber.Center).normalized;
        Vector2 foot = spot - outward * (radius + 0.9f);
        Vector2 lip = spot - outward * Mathf.Max(0.3f, radius - 0.9f);
        Reliefs.Add(new CavernRelief
        {
            Kind = CavernReliefKind.Mesa,
            Center = new Vector3(spot.x, top, spot.y),
            Radius = radius,
            Chamber = chamber.Id,
            ClimbFoot = new Vector3(foot.x, chamber.Floor, foot.y),
            ClimbTop = new Vector3(lip.x, top, lip.y)
        });
    }

    private void TryPit(CavernChamber chamber, System.Random random, List<Vector3> placed)
    {
        float radius = Range(random, 2.8f, 4.4f);
        if (!PickReliefSpot(chamber, random, 0.25f, 0.8f, radius, radius * 0.6f, placed, out Vector2 spot))
        {
            return;
        }

        float deepest = Mathf.Min(Range(random, 1.6f, 2.4f), radius * 0.48f);
        ForCells(spot, radius, (x, z, distance) =>
        {
            float drop = deepest * 0.5f * (1f + Mathf.Cos(Mathf.PI * distance / radius));
            Floor[x, z] = chamber.Floor - drop;
            reliefTouched[x, z] = true;
            return true;
        }, out _, chamber);
        placed.Add(new Vector3(spot.x, spot.y, radius));
        Reliefs.Add(new CavernRelief { Kind = CavernReliefKind.Pit, Center = new Vector3(spot.x, chamber.Floor - deepest, spot.y), Radius = radius, Chamber = chamber.Id });
    }

    private void TryShelf(CavernChamber chamber, System.Random random, List<Vector3> placed)
    {
        float startAngle = Range(random, 0f, Mathf.PI * 2f);
        float span = Range(random, 70f, 120f) * Mathf.Deg2Rad;
        float inner = Range(random, 0.6f, 0.72f);
        float height = Range(random, ShelfMin, 5.4f);
        bool ramp = random.Next(100) < 55;
        float rampSpan = 38f * Mathf.Deg2Rad;
        Bounds(chamber, out int minX, out int maxX, out int minZ, out int maxZ);
        List<Vector2Int> band = new List<Vector2Int>();
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                if (!Open[x, z] || reliefGuard[x, z] || reliefTouched[x, z])
                {
                    continue;
                }

                Vector2 point = VertexPoint(x, z);
                Vector2 offset = point - chamber.Center;
                float angle = Mathf.Atan2(offset.y, offset.x);
                float progress = Mathf.Repeat(angle - startAngle, Mathf.PI * 2f);
                if (progress > span)
                {
                    continue;
                }

                float edge = chamber.RadiusAtAngle(angle);
                float fraction = offset.magnitude / edge;
                if (fraction < inner || fraction > 1f)
                {
                    continue;
                }

                bool near = false;
                foreach (Vector3 other in placed)
                {
                    if ((new Vector2(other.x, other.y) - point).magnitude < other.z + 2.5f)
                    {
                        near = true;
                        break;
                    }
                }

                if (!near)
                {
                    band.Add(new Vector2Int(x, z));
                }
            }
        }

        if (band.Count < 12)
        {
            return;
        }

        Vector2 highSpot = Vector2.zero;
        Vector2 footSpot = Vector2.zero;
        int highCount = 0;
        foreach (Vector2Int cell in band)
        {
            Vector2 point = VertexPoint(cell.x, cell.y);
            Vector2 offset = point - chamber.Center;
            float progress = Mathf.Repeat(Mathf.Atan2(offset.y, offset.x) - startAngle, Mathf.PI * 2f);
            float lift = ramp && progress < rampSpan ? height * Mathf.SmoothStep(0f, 1f, progress / rampSpan) : height;
            Floor[cell.x, cell.y] = chamber.Floor + lift;
            Ceiling[cell.x, cell.y] = Mathf.Max(Ceiling[cell.x, cell.y], Floor[cell.x, cell.y] + 3.6f);
            reliefTouched[cell.x, cell.y] = true;
            if (lift >= height - 0.01f)
            {
                highSpot += point;
                highCount++;
            }
        }

        if (highCount == 0)
        {
            return;
        }

        highSpot /= highCount;
        float midAngle = startAngle + span * (ramp ? 0.65f : 0.5f);
        Vector2 direction = new Vector2(Mathf.Cos(midAngle), Mathf.Sin(midAngle));
        float rim = chamber.RadiusAtAngle(midAngle);
        footSpot = chamber.Center + direction * (rim * inner - 1.1f);
        Vector2 lip = chamber.Center + direction * (rim * inner + 1.2f);

        Reliefs.Add(new CavernRelief
        {
            Kind = CavernReliefKind.Shelf,
            Center = new Vector3(lip.x, chamber.Floor + height, lip.y),
            Radius = rim * (1f - inner),
            Chamber = chamber.Id,
            ClimbFoot = new Vector3(footSpot.x, chamber.Floor, footSpot.y),
            ClimbTop = new Vector3(lip.x, chamber.Floor + height, lip.y)
        });
        placed.Add(new Vector3(lip.x, lip.y, 1.5f));
    }

    private void TryLowRoof(CavernChamber chamber, System.Random random)
    {
        float startAngle = Range(random, 0f, Mathf.PI * 2f);
        float span = Range(random, 50f, 90f) * Mathf.Deg2Rad;
        float clearance = Range(random, 3.4f, 4.2f);
        Bounds(chamber, out int minX, out int maxX, out int minZ, out int maxZ);
        int changed = 0;
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                if (!Open[x, z] || reliefGuard[x, z] || reliefTouched[x, z])
                {
                    continue;
                }

                Vector2 offset = VertexPoint(x, z) - chamber.Center;
                float angle = Mathf.Atan2(offset.y, offset.x);
                if (Mathf.Repeat(angle - startAngle, Mathf.PI * 2f) > span)
                {
                    continue;
                }

                float fraction = offset.magnitude / chamber.RadiusAtAngle(angle);
                if (fraction < 0.55f || fraction > 1f)
                {
                    continue;
                }

                float blend = Mathf.InverseLerp(0.55f, 0.75f, fraction);
                float low = Floor[x, z] + Mathf.Lerp(Ceiling[x, z] - Floor[x, z], clearance, blend);
                if (low < Ceiling[x, z])
                {
                    Ceiling[x, z] = low;
                    changed++;
                }
            }
        }

        if (changed > 0)
        {
            float midAngle = startAngle + span * 0.5f;
            Vector2 spot = chamber.Center + new Vector2(Mathf.Cos(midAngle), Mathf.Sin(midAngle)) * chamber.RadiusAtAngle(midAngle) * 0.8f;
            Reliefs.Add(new CavernRelief { Kind = CavernReliefKind.LowRoof, Center = new Vector3(spot.x, chamber.Floor, spot.y), Radius = 3f, Chamber = chamber.Id });
        }
    }

    private bool OnWalkwayIsland(CavernChamber chamber, Vector2 point)
    {
        foreach (CavernGimmick gimmick in Gimmicks)
        {
            if (gimmick.Chamber == chamber.Id && gimmick.Kind == CavernGimmickKind.Collapse && (new Vector2(gimmick.Mouth.x, gimmick.Mouth.z) - point).magnitude < 2.4f)
            {
                return true;
            }
        }

        return false;
    }

    public static bool Passable(float fromFloor, float toFloor)
    {
        return Mathf.Abs(toFloor - fromFloor) <= WalkStep;
    }

    private bool ChamberReachable(CavernChamber chamber, int minX, int maxX, int minZ, int maxZ, int ladderStart)
    {
        int width = maxX - minX + 1;
        int depth = maxZ - minZ + 1;
        bool[,] seen = new bool[width, depth];
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        int startX = Mathf.Clamp(Mathf.RoundToInt(chamber.Center.x / Step), minX, maxX);
        int startZ = Mathf.Clamp(Mathf.RoundToInt(chamber.Center.y / Step), minZ, maxZ);
        if (!Open[startX, startZ])
        {
            return false;
        }

        queue.Enqueue(new Vector2Int(startX, startZ));
        seen[startX - minX, startZ - minZ] = true;
        for (int added = 0; added <= 10; added++)
        {
            WalkFill(minX, maxX, minZ, maxZ, ladderStart, seen, queue);
            if (!HasUnreached(chamber, minX, maxX, minZ, maxZ, seen))
            {
                return true;
            }

            if (added == 10 || !AddBridgingLadder(chamber, minX, maxX, minZ, maxZ, seen))
            {
                return false;
            }

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (seen[x - minX, z - minZ])
                    {
                        queue.Enqueue(new Vector2Int(x, z));
                    }
                }
            }
        }

        return false;
    }

    private static readonly Vector2Int[] WalkSteps = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

    private void WalkFill(int minX, int maxX, int minZ, int maxZ, int ladderStart, bool[,] seen, Queue<Vector2Int> queue)
    {
        while (queue.Count > 0 || SpreadByLadders(ladderStart, minX, maxX, minZ, maxZ, seen, queue))
        {
            Vector2Int cell = queue.Dequeue();
            foreach (Vector2Int step in WalkSteps)
            {
                int x = cell.x + step.x;
                int z = cell.y + step.y;
                if (x < minX || x > maxX || z < minZ || z > maxZ || seen[x - minX, z - minZ] || !Open[x, z])
                {
                    continue;
                }

                if (!Passable(Floor[cell.x, cell.y], Floor[x, z]) || Ceiling[x, z] - Floor[x, z] < 2.8f)
                {
                    continue;
                }

                seen[x - minX, z - minZ] = true;
                queue.Enqueue(new Vector2Int(x, z));
            }
        }
    }

    private bool HasUnreached(CavernChamber chamber, int minX, int maxX, int minZ, int maxZ, bool[,] seen)
    {
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                if (Open[x, z] && !seen[x - minX, z - minZ] && Inside(chamber, VertexPoint(x, z), 1.6f) && !OnWalkwayIsland(chamber, VertexPoint(x, z)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool AddBridgingLadder(CavernChamber chamber, int minX, int maxX, int minZ, int maxZ, bool[,] seen)
    {
        float bestScore = float.MinValue;
        Vector2 bestLow = Vector2.zero;
        Vector2 bestHigh = Vector2.zero;
        for (int x = minX + 1; x < maxX; x++)
        {
            for (int z = minZ + 1; z < maxZ; z++)
            {
                if (!Open[x, z] || !seen[x - minX, z - minZ])
                {
                    continue;
                }

                foreach (Vector2Int step in WalkSteps)
                {
                    int nx = x + step.x;
                    int nz = z + step.y;
                    if (nx <= minX || nx >= maxX || nz <= minZ || nz >= maxZ || !Open[nx, nz] || seen[nx - minX, nz - minZ] || OnWalkwayIsland(chamber, VertexPoint(nx, nz)))
                    {
                        continue;
                    }

                    float rise = Floor[nx, nz] - Floor[x, z];
                    float size = Mathf.Abs(rise);
                    if (size < 1.2f || size > 7.5f)
                    {
                        continue;
                    }

                    Vector2Int low = rise > 0f ? new Vector2Int(x, z) : new Vector2Int(nx, nz);
                    Vector2Int high = rise > 0f ? new Vector2Int(nx, nz) : new Vector2Int(x, z);
                    Vector2Int up = high - low;
                    Vector2Int stand = low - up;
                    Vector2Int land = high + up;
                    if (!Open[stand.x, stand.y] || !Open[land.x, land.y] || Mathf.Abs(Floor[stand.x, stand.y] - Floor[low.x, low.y]) > 0.6f || Mathf.Abs(Floor[land.x, land.y] - Floor[high.x, high.y]) > 0.6f)
                    {
                        continue;
                    }

                    if (Ceiling[low.x, low.y] - Floor[high.x, high.y] < 2.4f || Ceiling[land.x, land.y] - Floor[land.x, land.y] < 2.8f || Ceiling[stand.x, stand.y] - Floor[stand.x, stand.y] < 2.8f)
                    {
                        continue;
                    }

                    Vector2 lowPoint = VertexPoint(low.x, low.y);
                    Vector2 highPoint = VertexPoint(high.x, high.y);
                    if (!Inside(chamber, VertexPoint(stand.x, stand.y), 0.6f) || !Inside(chamber, VertexPoint(land.x, land.y), 0.6f))
                    {
                        continue;
                    }

                    float score = Mathf.Min(size, 4f) - (lowPoint - chamber.Center).magnitude * 0.05f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestLow = lowPoint;
                        bestHigh = highPoint;
                    }
                }
            }
        }

        if (bestScore == float.MinValue)
        {
            return false;
        }

        Vector2 direction = (bestHigh - bestLow).normalized;
        Vector2 foot = bestLow - direction * 0.6f;
        Vector2 top = bestHigh + direction * 0.9f;
        PlanLadder(new Vector3(foot.x, SampleFloor(foot), foot.y), new Vector3(top.x, SampleFloor(top), top.y), chamber.Id);
        return true;
    }

    private void AddTrackNooks(System.Random random)
    {
        Nooks.Clear();
        List<Vector3> avoid = new List<Vector3>();
        foreach (List<Vector3> group in new[] { TollPoints, PassengerPoints })
        {
            avoid.AddRange(group);
        }

        avoid.Add(JunctionPoint);
        avoid.Add(MergePoint);
        avoid.Add(StationStopPoint);
        avoid.Add(VipGatePoint);
        avoid.Add(ChuteGatePoint);
        avoid.Add(TopEndPoint);
        foreach (CavernTunnel leg in RailLegs)
        {
            for (float s = Range(random, 6f, 12f); s < leg.Length - 6f && Nooks.Count < 24; s += Range(random, 9f, 16f))
            {
                float floor = leg.FloorAt(s);
                if (Mathf.Abs(leg.FloorAt(s - 4f) - floor) > 1.2f || Mathf.Abs(leg.FloorAt(s + 4f) - floor) > 1.2f)
                {
                    continue;
                }

                Vector2 center = leg.PointAt(s);
                bool clash = false;
                foreach (Vector3 point in avoid)
                {
                    if ((new Vector2(point.x, point.z) - center).magnitude < 12f)
                    {
                        clash = true;
                        break;
                    }
                }

                if (clash || (Mouth != null && (Mouth.Center - center).magnitude < 34f) || (Exit != null && (Exit.Center - center).magnitude < 34f))
                {
                    continue;
                }

                if (TryNook(leg, s, floor, random))
                {
                    s += 14f;
                }
            }
        }
    }

    private bool TryNook(CavernTunnel leg, float s, float floor, System.Random random)
    {
        Vector2 rail = leg.PointAt(s);
        Vector2 along = leg.DirectionAt(s);
        Vector2 normal = new Vector2(-along.y, along.x) * (random.Next(2) == 0 ? 1f : -1f);
        float width = Range(random, 3.6f, 4.8f);
        bool raised = random.Next(100) < 40;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            float turn = Range(random, 22f, 60f) * (random.Next(2) == 0 ? 1f : -1f) * Mathf.Deg2Rad;
            Vector2 heading = new Vector2(normal.x * Mathf.Cos(turn) - normal.y * Mathf.Sin(turn), normal.x * Mathf.Sin(turn) + normal.y * Mathf.Cos(turn));
            Vector2 center = rail + normal * (RailWidth * 0.5f - 0.4f);
            Vector2 side = new Vector2(-heading.y, heading.x);
            float length = Range(random, 8f, 14f);
            Vector2 control = center + heading * length * 0.55f + side * Range(random, -3f, 3f);
            Vector2 end = center + heading * length + side * Range(random, -2.5f, 2.5f);
            CavernTunnel nook = new CavernTunnel
            {
                From = -1,
                To = -1,
                Width = width,
                Headroom = Range(random, 3.9f, 4.8f),
                FloorFrom = floor + (raised ? Range(random, 4.2f, 4.8f) : 0f)
            };
            nook.FloorTo = nook.FloorFrom;
            float total = 0f;
            const int samples = 12;
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                float u = 1f - t;
                Vector2 point = u * u * center + 2f * u * t * control + t * t * end;
                if (i > 0)
                {
                    total += (point - nook.Points[i - 1]).magnitude;
                }

                nook.Points.Add(point);
                nook.Distances.Add(total);
            }

            nook.Length = total;
            nook.RampStart = 0f;
            nook.RampEnd = 0f;
            if (NookFits(nook, leg))
            {
                Nooks.Add(new CavernNook { Tunnel = nook, RailFloor = floor, Raised = raised, Mouth = center });
                return true;
            }
        }

        return false;
    }

    private bool NookFits(CavernTunnel nook, CavernTunnel leg)
    {
        float clearOfRail = RailWidth * 0.5f + nook.Width * 0.5f + 0.5f;
        for (float s = 0f; s <= nook.Length; s += 0.75f)
        {
            Vector2 point = nook.PointAt(s);
            if (point.x < Margin + nook.Width + 1f || point.y < Margin + nook.Width + 1f || point.x > Width - Margin - nook.Width - 1f || point.y > Depth - Margin - nook.Width - 1f)
            {
                return false;
            }

            float limit = s < nook.Width * 0.5f + 1f ? -1f : s < nook.Width + 3f ? RailWidth * 0.5f + 0.2f : clearOfRail;
            foreach (List<CavernTunnel> group in new[] { RailLegs, CrossLegs })
            {
                foreach (CavernTunnel rail in group)
                {
                    if (rail.DistanceTo(point, out _) < limit)
                    {
                        return false;
                    }
                }
            }

            foreach (CavernTunnel tunnel in CarvedTunnels())
            {
                if (tunnel.Rail)
                {
                    continue;
                }

                if (tunnel.DistanceTo(point, out _) < (tunnel.Width + nook.Width) * 0.5f + 2.5f)
                {
                    return false;
                }
            }

            foreach (CavernNook other in Nooks)
            {
                if (other.Tunnel.DistanceTo(point, out _) < (other.Tunnel.Width + nook.Width) * 0.5f + 3f)
                {
                    return false;
                }
            }

            foreach (CavernChamber chamber in Chambers)
            {
                if ((point - chamber.Center).magnitude < chamber.RadiusAt(point) + nook.Width * 0.5f + 3f)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
