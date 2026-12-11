using System.Collections.Generic;
using UnityEngine;

public enum CavernChamberKind
{
    Mouth,
    Sinkhole,
    Hollow,
    Grotto,
    Spires,
    Boulders,
    Geode,
    Columns
}

public class CavernChamber
{
    public int Id;
    public CavernChamberKind Kind;
    public Vector2 Center;
    public float Radius;
    public float Floor;
    public float EdgeHeight;
    public float DomeHeight;
    public bool OpenSky;
    public float PhaseA;
    public float PhaseB;
    public bool LowGravity;

    public float OuterRadius => Radius * 1.23f;
    public float InnerRadius => Radius * 0.77f;

    public float RadiusAt(Vector2 point)
    {
        Vector2 offset = point - Center;
        float angle = Mathf.Atan2(offset.y, offset.x);
        return RadiusAtAngle(angle);
    }

    public float RadiusAtAngle(float angle)
    {
        return Radius * (1f + 0.14f * Mathf.Sin(3f * angle + PhaseA) + 0.08f * Mathf.Sin(5f * angle + PhaseB));
    }

    public float CeilingAt(float distance, float radius, float rockTop)
    {
        if (OpenSky)
        {
            return rockTop;
        }

        float t = Mathf.Clamp01(distance / Mathf.Max(0.01f, radius));
        return Floor + EdgeHeight + (DomeHeight - EdgeHeight) * Mathf.Sqrt(1f - t * t);
    }

    public Vector3 FloorPoint(Vector2 point)
    {
        return new Vector3(point.x, Floor, point.y);
    }
}

public class CavernTunnel
{
    public int From;
    public int To;
    public bool Cliff;
    public bool Rift;
    public bool Rail;
    public float Width;
    public float Headroom;
    public float FloorFrom;
    public float FloorTo;
    public float RampStart;
    public float RampEnd;
    public float Length;
    public readonly List<Vector2> Points = new List<Vector2>();
    public readonly List<float> Distances = new List<float>();

    public float FloorAt(float s)
    {
        if (Cliff)
        {
            return Mathf.Max(FloorFrom, FloorTo);
        }

        float u = RampProgress(s);
        float floor = Mathf.Lerp(FloorFrom, FloorTo, u);
        return floor;
    }

    public float CeilingAt(float s)
    {
        return FloorAt(s) + Headroom;
    }

    public float RampProgress(float s)
    {
        if (RampEnd - RampStart < 0.01f)
        {
            return s < Length * 0.5f ? 0f : 1f;
        }

        return Mathf.Clamp01((s - RampStart) / (RampEnd - RampStart));
    }

    public Vector2 PointAt(float s)
    {
        s = Mathf.Clamp(s, 0f, Length);
        for (int i = 1; i < Points.Count; i++)
        {
            if (s <= Distances[i] || i == Points.Count - 1)
            {
                float segment = Distances[i] - Distances[i - 1];
                float t = segment > 0.0001f ? (s - Distances[i - 1]) / segment : 0f;
                return Vector2.Lerp(Points[i - 1], Points[i], Mathf.Clamp01(t));
            }
        }

        return Points[Points.Count - 1];
    }

    public Vector2 DirectionAt(float s)
    {
        Vector2 a = PointAt(s - 0.5f);
        Vector2 b = PointAt(s + 0.5f);
        Vector2 direction = b - a;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
    }

    public float DistanceTo(Vector2 point, out float along)
    {
        float best = float.MaxValue;
        along = 0f;
        for (int i = 1; i < Points.Count; i++)
        {
            Vector2 a = Points[i - 1];
            Vector2 b = Points[i];
            Vector2 ab = b - a;
            float lengthSquared = ab.sqrMagnitude;
            float t = lengthSquared > 0.0001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSquared) : 0f;
            float distance = (point - (a + ab * t)).magnitude;
            if (distance < best)
            {
                best = distance;
                along = Distances[i - 1] + (Distances[i] - Distances[i - 1]) * t;
            }
        }

        return best;
    }
}

public struct CavernBridge
{
    public Vector3 Start;
    public Vector3 End;
    public float Width;
}

public struct CavernLedge
{
    public Vector3 Center;
    public Vector2 Direction;
}

public class CavernLayout
{
    public const float Width = 400f;
    public const float Depth = 130f;
    public const float Step = 1.5f;
    public const float RockTop = 42f;
    public const float BottomLimit = -16f;
    public const float Margin = 6f;
    public const float RiftFloor = -12f;
    public const float RailWidth = 8f;
    public const float RailHeadroom = 7.5f;
    public const float MouthWidth = 3.6f;
    public const float MouthDepth = 3.5f;
    public const float RailClearance = 6f;

    public readonly int Seed;
    public readonly int Columns;
    public readonly int Rows;
    public readonly float[,] Floor;
    public readonly float[,] Ceiling;
    public readonly bool[,] Open;
    public readonly bool[,] Sky;
    public readonly List<CavernChamber> Chambers = new List<CavernChamber>();
    public readonly List<CavernTunnel> Tunnels = new List<CavernTunnel>();
    public readonly List<CavernBridge> Bridges = new List<CavernBridge>();
    public readonly List<CavernLedge> Ledges = new List<CavernLedge>();
    public readonly List<CavernTunnel> RailLegs = new List<CavernTunnel>();
    private readonly List<Vector2> railGuide = new List<Vector2>();
    private readonly float[] railWiggle = { 1f, -1f };
    private const float RailWiggleAmplitude = 11f;
    private const float RailWiggleSpacing = 42f;
    private Vector2 railWaypoint;
    private Vector2 railWaypointDirection;
    private Vector2 railEnd;

    public CavernChamber Mouth { get; private set; }
    public CavernChamber Exit { get; private set; }
    public CavernChamber Midpoint { get; private set; }
    public float DeepStartX => Midpoint != null ? Midpoint.Center.x + Midpoint.OuterRadius : Width * 0.5f;

    public bool IsDeep(Vector3 position)
    {
        return position.x > DeepStartX;
    }

    public bool IsDeep(Vector2 point)
    {
        return point.x > DeepStartX;
    }

    private CavernLayout(int seed)
    {
        Seed = seed;
        Columns = Mathf.RoundToInt(Width / Step) + 1;
        Rows = Mathf.RoundToInt(Depth / Step) + 1;
        Floor = new float[Columns, Rows];
        Ceiling = new float[Columns, Rows];
        Open = new bool[Columns, Rows];
        Sky = new bool[Columns, Rows];
    }

    public static Vector2 VertexPoint(int column, int row)
    {
        return new Vector2(column * Step, row * Step);
    }

    public static CavernLayout Generate(int seed)
    {
        CavernLayout layout = new CavernLayout(seed);
        System.Random random = new System.Random(seed);
        layout.PlaceChambers(random);
        layout.ConnectChambers(random);
        layout.PickLowGravity(seed);
        layout.CarveField();
        layout.FindBridges();
        layout.FindLedges();
        return layout;
    }

    public CavernChamber LowGravityChamber { get; private set; }

    private void PickLowGravity(int seed)
    {
        if (!GameFeatures.GravityFeatures)
        {
            return;
        }

        System.Random random = new System.Random(seed ^ 0x2b3c4d5e);
        int mode = (seed >> 5) & 3;
        bool wanted = mode == 1 || ((mode == 0 || mode == 3) && random.Next(3) == 0);
        if (!wanted)
        {
            return;
        }

        List<CavernChamber> options = new List<CavernChamber>();
        foreach (CavernChamber chamber in Chambers)
        {
            if (chamber != Mouth && chamber != Exit && chamber != Midpoint && !chamber.OpenSky && chamber.Kind != CavernChamberKind.Geode)
            {
                options.Add(chamber);
            }
        }

        if (options.Count == 0)
        {
            return;
        }

        CavernChamber picked = options[random.Next(options.Count)];
        picked.LowGravity = true;
        picked.DomeHeight = Mathf.Min(Mathf.Max(picked.DomeHeight, picked.EdgeHeight) + 12f, RockTop - picked.Floor - 3f);
        LowGravityChamber = picked;
    }

    private static float Range(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    private CavernChamber AddChamber(CavernChamberKind kind, Vector2 center, float radius, float floor, float edge, float dome, System.Random random)
    {
        CavernChamber chamber = new CavernChamber
        {
            Id = Chambers.Count,
            Kind = kind,
            Center = center,
            Radius = radius,
            Floor = floor,
            EdgeHeight = edge,
            DomeHeight = dome,
            PhaseA = Range(random, 0f, Mathf.PI * 2f),
            PhaseB = Range(random, 0f, Mathf.PI * 2f)
        };
        Chambers.Add(chamber);
        return chamber;
    }

    private void PlaceChambers(System.Random random)
    {
        Mouth = AddChamber(CavernChamberKind.Mouth, new Vector2(17f, Range(random, 35f, Depth - 35f)), 10f, 16f, 6f, 12f, random);
        Exit = AddChamber(CavernChamberKind.Sinkhole, new Vector2(Width - 21f, Range(random, 35f, Depth - 35f)), 13f, 8f, 8f, 8f, random);
        Exit.OpenSky = true;
        CavernChamber hollow = AddChamber(CavernChamberKind.Hollow, new Vector2(Range(random, 188f, 208f), Range(random, 52f, 78f)), 22f, 0f, 8f, 34f, random);
        Midpoint = hollow;
        PlanRail(hollow, random);

        float split = hollow.Center.x;
        PlaceHalf(random, Margin + 2f, split - 20f);
        PlaceHalf(random, split + 20f, Width - Margin - 2f);
    }

    private void PlaceHalf(System.Random random, float minX, float maxX)
    {
        List<CavernChamberKind> kinds = new List<CavernChamberKind> { CavernChamberKind.Grotto, CavernChamberKind.Spires, CavernChamberKind.Boulders, CavernChamberKind.Geode, CavernChamberKind.Columns };
        Shuffle(kinds, random);
        kinds.Add(random.Next(2) == 0 ? CavernChamberKind.Spires : CavernChamberKind.Boulders);
        kinds.Add(random.Next(2) == 0 ? CavernChamberKind.Grotto : CavernChamberKind.Columns);
        float[] floors = { 0f, 4f, 8f, 12f, 14f };

        foreach (CavernChamberKind kind in kinds)
        {
            for (int attempt = 0; attempt < 400; attempt++)
            {
                float radius = kind == CavernChamberKind.Geode ? Range(random, 9f, 11f) : Range(random, 11f, 15f);
                float reach = radius * 1.23f + Margin + 2f;
                float low = Mathf.Max(reach, minX + radius);
                float high = Mathf.Min(Width - reach, maxX - radius);
                if (high <= low)
                {
                    break;
                }

                Vector2 center = new Vector2(Range(random, low, high), Range(random, reach, Depth - reach));
                bool clear = true;
                foreach (CavernChamber other in Chambers)
                {
                    if ((other.Center - center).magnitude < 1.23f * (other.Radius + radius) + 9f)
                    {
                        clear = false;
                        break;
                    }
                }

                if (!clear || DistanceToPolyline(center, railGuide) < radius * 1.23f + RailWidth * 0.5f + 3f)
                {
                    continue;
                }

                float floor = kind == CavernChamberKind.Geode ? -4f : floors[random.Next(floors.Length)];
                float edge = Range(random, 5f, 7f);
                float dome = kind == CavernChamberKind.Columns ? Range(random, 16f, 20f) : edge + Range(random, 4f, 9f);
                AddChamber(kind, center, radius, floor, edge, dome, random);
                break;
            }
        }
    }

    private bool InDeepHalf(CavernChamber chamber)
    {
        return chamber == Exit || (chamber != Midpoint && chamber.Center.x > Midpoint.Center.x);
    }

    private void ConnectChambers(System.Random random)
    {
        int count = Chambers.Count;
        List<Vector2Int> pairs = new List<Vector2Int>();
        for (int a = 0; a < count; a++)
        {
            for (int b = a + 1; b < count; b++)
            {
                pairs.Add(new Vector2Int(a, b));
            }
        }

        pairs.Sort((p, q) => PairDistance(p).CompareTo(PairDistance(q)));

        int[] groups = new int[count];
        for (int i = 0; i < count; i++)
        {
            groups[i] = i;
        }

        HashSet<long> linked = new HashSet<long>();
        List<Vector2Int> spare = new List<Vector2Int>();
        foreach (Vector2Int pair in pairs)
        {
            if (InDeepHalf(Chambers[pair.x]) != InDeepHalf(Chambers[pair.y]))
            {
                continue;
            }

            int groupA = Find(groups, pair.x);
            int groupB = Find(groups, pair.y);
            if (groupA == groupB)
            {
                spare.Add(pair);
                continue;
            }

            groups[groupA] = groupB;
            linked.Add(Key(pair.x, pair.y));
            AddTunnel(pair.x, pair.y, random);
        }

        int extra = 0;
        foreach (Vector2Int pair in spare)
        {
            if (extra >= 4 || PairDistance(pair) > 95f)
            {
                break;
            }

            if (Chambers[pair.x] == Mouth || Chambers[pair.y] == Mouth)
            {
                continue;
            }

            linked.Add(Key(pair.x, pair.y));
            AddTunnel(pair.x, pair.y, random);
            extra++;
        }

        AddRailLegs();
        AddRift(random, 42f, 80f);
        AddRift(random, Midpoint.Center.x + 60f, Midpoint.Center.x + 110f);
    }

    private void PlanRail(CavernChamber hollow, System.Random random)
    {
        Vector2 across = (Exit.Center - Mouth.Center).normalized;
        Vector2 side = new Vector2(-across.y, across.x) * (random.Next(2) == 0 ? 1f : -1f);
        railWaypoint = hollow.Center + side * 11f;
        railWaypointDirection = across;
        railEnd = Exit.Center + new Vector2(3f, random.Next(2) == 0 ? 6f : -6f);
        railWiggle[0] = random.Next(2) == 0 ? 1f : -1f;
        railWiggle[1] = random.Next(2) == 0 ? 1f : -1f;
        railGuide.Clear();
        railGuide.AddRange(RailLegPoints(true));
        railGuide.AddRange(RailLegPoints(false));
    }

    private List<Vector2> RailLegPoints(bool first)
    {
        List<Vector2> points = new List<Vector2>();
        Vector2 start = first ? Mouth.Center : railWaypoint;
        Vector2 end = first ? railWaypoint : railEnd;
        Vector2 startDirection = first ? Vector2.right : railWaypointDirection;
        Vector2 endDirection = first ? railWaypointDirection : Vector2.right;
        float reach = (end - start).magnitude / 3f;
        Vector2 c1 = start + startDirection * reach;
        Vector2 c2 = end - endDirection * reach;
        if (first)
        {
            for (int i = 0; i < 4; i++)
            {
                points.Add(Mouth.Center + new Vector2(-5f + i * 1.25f, 0f));
            }
        }

        const int samples = 120;
        float waves = Mathf.Max(2f, Mathf.Round((end - start).magnitude / RailWiggleSpacing));
        float sign = railWiggle[first ? 0 : 1];
        for (int i = 0; i <= samples; i++)
        {
            float t = i / (float)samples;
            float u = 1f - t;
            Vector2 point = u * u * u * start + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * end;
            Vector2 tangent = 3f * u * u * (c1 - start) + 6f * u * t * (c2 - c1) + 3f * t * t * (end - c2);
            if (tangent.sqrMagnitude > 0.0001f)
            {
                Vector2 normal = new Vector2(-tangent.y, tangent.x).normalized;
                float envelope = Mathf.Sin(Mathf.PI * t);
                point += normal * sign * RailWiggleAmplitude * envelope * Mathf.Sin(Mathf.PI * waves * t);
            }

            point.y = Mathf.Clamp(point.y, Margin + RailWidth, Depth - Margin - RailWidth);
            points.Add(point);
        }

        return points;
    }

    private void AddRailLegs()
    {
        CavernChamber hollow = Chambers[2];
        for (int leg = 0; leg < 2; leg++)
        {
            bool first = leg == 0;
            CavernTunnel tunnel = new CavernTunnel
            {
                From = first ? Mouth.Id : hollow.Id,
                To = first ? hollow.Id : Exit.Id,
                Rail = true,
                Width = RailWidth,
                Headroom = RailHeadroom,
                FloorFrom = first ? Mouth.Floor : hollow.Floor,
                FloorTo = first ? hollow.Floor : Exit.Floor
            };

            float total = 0f;
            foreach (Vector2 point in RailLegPoints(first))
            {
                if (tunnel.Points.Count > 0)
                {
                    total += (point - tunnel.Points[tunnel.Points.Count - 1]).magnitude;
                }

                tunnel.Points.Add(point);
                tunnel.Distances.Add(total);
            }

            tunnel.Length = total;
            tunnel.RampStart = 0f;
            tunnel.RampEnd = total;
            if (first)
            {
                for (float s = 0f; s <= total; s += 0.5f)
                {
                    if ((tunnel.PointAt(s) - Mouth.Center).magnitude >= Mouth.OuterRadius)
                    {
                        tunnel.RampStart = s;
                        break;
                    }
                }
            }
            else
            {
                for (float s = total; s >= 0f; s -= 0.5f)
                {
                    if ((tunnel.PointAt(s) - Exit.Center).magnitude >= Exit.OuterRadius)
                    {
                        tunnel.RampEnd = s;
                        break;
                    }
                }
            }

            Tunnels.Add(tunnel);
            RailLegs.Add(tunnel);
        }
    }

    private static float DistanceToPolyline(Vector2 point, List<Vector2> line)
    {
        float best = float.MaxValue;
        for (int i = 1; i < line.Count; i++)
        {
            Vector2 a = line[i - 1];
            Vector2 ab = line[i] - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, (point - (a + ab * t)).magnitude);
        }

        return best;
    }

    private bool BridgeBlocksRail(Vector3 start, Vector3 end)
    {
        float length = Vector3.Distance(start, end);
        for (float d = 0f; d <= length; d += 0.5f)
        {
            Vector3 point = Vector3.Lerp(start, end, length > 0.01f ? d / length : 0f);
            foreach (CavernTunnel leg in RailLegs)
            {
                if (leg.DistanceTo(new Vector2(point.x, point.z), out float along) < RailWidth * 0.5f + 1f && point.y < leg.FloorAt(along) + RailClearance)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void AddRift(System.Random random, float minX, float maxX)
    {
        CavernTunnel rift = new CavernTunnel
        {
            From = -1,
            To = -1,
            Rift = true,
            Width = 6.5f,
            Headroom = 9f,
            FloorFrom = RiftFloor,
            FloorTo = RiftFloor
        };

        float bestScore = float.MinValue;
        List<Vector2> bestPoints = null;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector2 a = new Vector2(Range(random, minX, maxX), Margin + 4f);
            Vector2 b = new Vector2(Range(random, minX, maxX), Depth - Margin - 4f);
            Vector2 control = new Vector2(Range(random, minX - 4f, maxX + 5f), Range(random, Depth * 0.3f, Depth * 0.7f));
            List<Vector2> points = new List<Vector2>();
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                points.Add((1f - t) * (1f - t) * a + 2f * (1f - t) * t * control + t * t * b);
            }

            float score = 0f;
            foreach (Vector2 point in points)
            {
                foreach (CavernChamber chamber in Chambers)
                {
                    if ((point - chamber.Center).magnitude < chamber.OuterRadius + 2f)
                    {
                        score -= 3f;
                    }
                }
            }

            foreach (CavernTunnel tunnel in Tunnels)
            {
                if (PolylinesCross(points, tunnel.Points))
                {
                    score += 15f;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestPoints = points;
            }
        }

        float total = 0f;
        for (int i = 0; i < bestPoints.Count; i++)
        {
            if (i > 0)
            {
                total += (bestPoints[i] - bestPoints[i - 1]).magnitude;
            }

            rift.Points.Add(bestPoints[i]);
            rift.Distances.Add(total);
        }

        rift.Length = total;
        rift.RampStart = 0f;
        rift.RampEnd = total;
        Tunnels.Add(rift);
    }

    private static bool PolylinesCross(List<Vector2> first, List<Vector2> second)
    {
        for (int i = 1; i < first.Count; i++)
        {
            for (int j = 1; j < second.Count; j++)
            {
                Vector2 a = first[i - 1];
                Vector2 b = first[i];
                Vector2 c = second[j - 1];
                Vector2 d = second[j];
                float d1 = Cross(b - a, c - a);
                float d2 = Cross(b - a, d - a);
                float d3 = Cross(d - c, a - c);
                float d4 = Cross(d - c, b - c);
                if (d1 * d2 < 0f && d3 * d4 < 0f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static float Cross(Vector2 u, Vector2 v)
    {
        return u.x * v.y - u.y * v.x;
    }

    private float PairDistance(Vector2Int pair)
    {
        return (Chambers[pair.x].Center - Chambers[pair.y].Center).magnitude;
    }

    private void AddTunnel(int from, int to, System.Random random)
    {
        CavernChamber a = Chambers[from];
        CavernChamber b = Chambers[to];
        CavernTunnel tunnel = new CavernTunnel
        {
            From = from,
            To = to,
            Width = Range(random, 5f, 7f),
            Headroom = Range(random, 4.5f, 6.5f),
            FloorFrom = a.Floor,
            FloorTo = b.Floor
        };

        Vector2 delta = b.Center - a.Center;
        Vector2 side = new Vector2(-delta.y, delta.x).normalized;
        Vector2 control = (a.Center + b.Center) * 0.5f + side * delta.magnitude * Range(random, -0.25f, 0.25f);
        control.x = Mathf.Clamp(control.x, Margin + 6f, Width - Margin - 6f);
        control.y = Mathf.Clamp(control.y, Margin + 6f, Depth - Margin - 6f);

        const int samples = 16;
        float total = 0f;
        for (int i = 0; i <= samples; i++)
        {
            float t = i / (float)samples;
            Vector2 point = (1f - t) * (1f - t) * a.Center + 2f * (1f - t) * t * control + t * t * b.Center;
            if (i > 0)
            {
                total += (point - tunnel.Points[i - 1]).magnitude;
            }

            tunnel.Points.Add(point);
            tunnel.Distances.Add(total);
        }

        tunnel.Length = total;
        tunnel.RampStart = 0f;
        for (float s = 0f; s <= total; s += 0.5f)
        {
            if ((tunnel.PointAt(s) - a.Center).magnitude >= a.OuterRadius)
            {
                tunnel.RampStart = s;
                break;
            }
        }

        tunnel.RampEnd = total;
        for (float s = total; s >= 0f; s -= 0.5f)
        {
            if ((tunnel.PointAt(s) - b.Center).magnitude >= b.OuterRadius)
            {
                tunnel.RampEnd = s;
                break;
            }
        }

        float run = tunnel.RampEnd - tunnel.RampStart;
        float rise = Mathf.Abs(a.Floor - b.Floor);
        if (rise > 0.5f && (run < 8f || rise / Mathf.Max(0.01f, run) > 0.62f || (rise >= 6f && rise <= 12f && random.NextDouble() < 0.35)))
        {
            tunnel.Cliff = true;
        }

        Tunnels.Add(tunnel);
    }

    private void CarveField()
    {
        for (int column = 0; column < Columns; column++)
        {
            for (int row = 0; row < Rows; row++)
            {
                CarveVertex(column, row);
            }
        }

        float[,] rockValue = new float[Columns, Rows];
        for (int column = 0; column < Columns; column++)
        {
            for (int row = 0; row < Rows; row++)
            {
                if (Open[column, row])
                {
                    continue;
                }

                float minCeiling = float.MaxValue;
                float maxFloor = float.MinValue;
                bool any = false;
                bool skyNear = false;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int x = column + dx;
                        int z = row + dz;
                        if (x < 0 || z < 0 || x >= Columns || z >= Rows || !Open[x, z])
                        {
                            continue;
                        }

                        any = true;
                        skyNear |= Sky[x, z];
                        minCeiling = Mathf.Min(minCeiling, Ceiling[x, z]);
                        maxFloor = Mathf.Max(maxFloor, Floor[x, z]);
                    }
                }

                rockValue[column, row] = !any || skyNear ? RockTop : Mathf.Max(minCeiling, maxFloor);
            }
        }

        for (int column = 0; column < Columns; column++)
        {
            for (int row = 0; row < Rows; row++)
            {
                if (!Open[column, row])
                {
                    Floor[column, row] = rockValue[column, row];
                    Ceiling[column, row] = rockValue[column, row];
                }
            }
        }
    }

    private void CarveVertex(int column, int row)
    {
        Vector2 point = VertexPoint(column, row);
        if (point.x < Margin || point.y < Margin || point.x > Width - Margin || point.y > Depth - Margin)
        {
            return;
        }

        bool inChamber = false;
        bool sky = false;
        float chamberFloor = float.MaxValue;
        float chamberCeiling = float.MinValue;
        foreach (CavernChamber chamber in Chambers)
        {
            float distance = (point - chamber.Center).magnitude;
            if (distance > chamber.OuterRadius)
            {
                continue;
            }

            float radius = chamber.RadiusAt(point);
            if (distance > radius)
            {
                continue;
            }

            inChamber = true;
            sky |= chamber.OpenSky;
            chamberFloor = Mathf.Min(chamberFloor, chamber.Floor);
            chamberCeiling = Mathf.Max(chamberCeiling, chamber.CeilingAt(distance, radius, RockTop));
        }

        bool nearMouth = false;
        if (!inChamber)
        {
            foreach (CavernChamber chamber in Chambers)
            {
                float gap = (point - chamber.Center).magnitude - chamber.RadiusAt(point);
                if (gap > 0f && gap < MouthDepth)
                {
                    nearMouth = true;
                    break;
                }
            }
        }

        bool inTunnel = false;
        float tunnelFloor = float.MaxValue;
        float tunnelCeiling = float.MinValue;
        foreach (CavernTunnel tunnel in Tunnels)
        {
            float distance = tunnel.DistanceTo(point, out float along);
            float half = tunnel.Width * 0.5f;
            if (nearMouth && !tunnel.Rail && !tunnel.Rift)
            {
                half = Mathf.Min(half, MouthWidth * 0.5f);
            }

            if (distance > half)
            {
                continue;
            }

            inTunnel = true;
            tunnelFloor = Mathf.Min(tunnelFloor, tunnel.FloorAt(along));
            tunnelCeiling = Mathf.Max(tunnelCeiling, tunnel.CeilingAt(along));
        }

        if (!inChamber && !inTunnel)
        {
            return;
        }

        float floor = inChamber ? chamberFloor : tunnelFloor;
        float ceiling = inChamber ? Mathf.Max(chamberCeiling, inTunnel ? tunnelCeiling : float.MinValue) : tunnelCeiling;
        floor = Mathf.Max(floor, BottomLimit);
        if (sky)
        {
            ceiling = RockTop;
        }
        else
        {
            ceiling = Mathf.Clamp(Mathf.Max(ceiling, floor + 3f), floor + 3f, RockTop - 0.5f);
        }

        Open[column, row] = true;
        Sky[column, row] = sky;
        Floor[column, row] = floor;
        Ceiling[column, row] = ceiling;
    }

    public float SampleFloor(Vector2 point)
    {
        float fx = Mathf.Clamp(point.x / Step, 0f, Columns - 1.001f);
        float fz = Mathf.Clamp(point.y / Step, 0f, Rows - 1.001f);
        int x = Mathf.FloorToInt(fx);
        int z = Mathf.FloorToInt(fz);
        float tx = fx - x;
        float tz = fz - z;
        if (tz >= tx)
        {
            return Floor[x, z] + (Floor[x + 1, z + 1] - Floor[x, z + 1]) * tx + (Floor[x, z + 1] - Floor[x, z]) * tz;
        }

        return Floor[x, z] + (Floor[x + 1, z] - Floor[x, z]) * tx + (Floor[x + 1, z + 1] - Floor[x + 1, z]) * tz;
    }

    public float SampleCeiling(Vector2 point)
    {
        float fx = Mathf.Clamp(point.x / Step, 0f, Columns - 1.001f);
        float fz = Mathf.Clamp(point.y / Step, 0f, Rows - 1.001f);
        int x = Mathf.FloorToInt(fx);
        int z = Mathf.FloorToInt(fz);
        float tx = fx - x;
        float tz = fz - z;
        if (tz >= tx)
        {
            return Ceiling[x, z] + (Ceiling[x + 1, z + 1] - Ceiling[x, z + 1]) * tx + (Ceiling[x, z + 1] - Ceiling[x, z]) * tz;
        }

        return Ceiling[x, z] + (Ceiling[x + 1, z] - Ceiling[x, z]) * tx + (Ceiling[x + 1, z + 1] - Ceiling[x + 1, z]) * tz;
    }

    public bool IsOpenAt(Vector2 point)
    {
        int x = Mathf.RoundToInt(point.x / Step);
        int z = Mathf.RoundToInt(point.y / Step);
        return x >= 0 && z >= 0 && x < Columns && z < Rows && Open[x, z];
    }

    private void FindBridges()
    {
        foreach (CavernTunnel tunnel in Tunnels)
        {
            if (tunnel.Rift || tunnel.Rail)
            {
                continue;
            }

            float gapStart = -1f;
            for (float s = 0f; s <= tunnel.Length; s += 0.5f)
            {
                float wanted = tunnel.FloorAt(s);
                float actual = SampleFloor(tunnel.PointAt(s));
                if (gapStart < 0f && actual < wanted - 2.5f)
                {
                    gapStart = s;
                }
                else if (gapStart >= 0f && actual >= wanted - 1.2f)
                {
                    if (actual <= wanted + 1.2f && s - gapStart <= 48f && gapStart > 1f)
                    {
                        float from = gapStart - 1.5f;
                        float to = s + 1f;
                        Vector2 a = tunnel.PointAt(from);
                        Vector2 b = tunnel.PointAt(to);
                        if (BridgeBlocksRail(new Vector3(a.x, tunnel.FloorAt(from), a.y), new Vector3(b.x, tunnel.FloorAt(to), b.y)))
                        {
                            gapStart = -1f;
                            continue;
                        }

                        Bridges.Add(new CavernBridge
                        {
                            Start = new Vector3(a.x, tunnel.FloorAt(from), a.y),
                            End = new Vector3(b.x, tunnel.FloorAt(to), b.y),
                            Width = 2.6f
                        });
                    }

                    gapStart = -1f;
                }
            }
        }
    }

    private void FindLedges()
    {
        foreach (CavernTunnel tunnel in Tunnels)
        {
            if (!tunnel.Cliff)
            {
                continue;
            }

            bool lowAtEnd = tunnel.FloorTo < tunnel.FloorFrom;
            float high = Mathf.Max(tunnel.FloorFrom, tunnel.FloorTo);
            float low = Mathf.Min(tunnel.FloorFrom, tunnel.FloorTo);
            if (high - low < 5f)
            {
                continue;
            }

            float direction = lowAtEnd ? 1f : -1f;
            float s = lowAtEnd ? 0f : tunnel.Length;
            float limit = lowAtEnd ? tunnel.Length : 0f;
            float edge = -1f;
            while ((lowAtEnd && s <= limit) || (!lowAtEnd && s >= limit))
            {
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

            int steps = Mathf.FloorToInt((high - low) / 5f);
            for (int i = 1; i <= steps; i++)
            {
                float height = high - i * (high - low) / (steps + 1);
                float wall = edge;
                for (float probe = edge - direction * 2f; Mathf.Abs(probe - edge) <= 4f; probe += direction * 0.1f)
                {
                    if (SampleFloor(tunnel.PointAt(probe)) <= height)
                    {
                        wall = probe;
                        break;
                    }
                }

                Vector2 outward = tunnel.DirectionAt(wall) * direction;
                Vector2 spot = tunnel.PointAt(wall) + outward * 0.7f;
                Ledges.Add(new CavernLedge { Center = new Vector3(spot.x, height, spot.y), Direction = outward });
            }
        }
    }

    private static int Find(int[] groups, int id)
    {
        while (groups[id] != id)
        {
            id = groups[id];
        }

        return id;
    }

    private static long Key(int a, int b)
    {
        int low = Mathf.Min(a, b);
        int high = Mathf.Max(a, b);
        return ((long)low << 32) | (uint)high;
    }

    public static void Shuffle<T>(List<T> list, System.Random random)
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
