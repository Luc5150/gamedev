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
    Columns,
    Chase,
    Mine
}

public enum CavernShape
{
    Round,
    Hall,
    Oval
}

public enum RoomTemplate
{
    Station,
    Gallery,
    PillarHall,
    Grotto,
    SpireCave,
    RiftCrossing,
    Bend,
    Dome,
    Geode,
    SpirePocket,
    BoulderField,
    CrystalPocket,
    AbyssRoom,
    BoulderChase,
    Junction,
    CrossTunnel,
    Passage,
    MineWorks,
    ScaffoldShaft,
    MineGallery
}

public class KitRoom
{
    public int Column;
    public int Row;
    public RoomTemplate Template;
    public int Forward;
    public bool LeftTurn;
    public Vector2 Center;
    public float Floor;
    public int RouteIndex = -1;
    public int Hops = -1;
    public Vector2 RailMid;
    public readonly bool[] Doors = new bool[4];
    public readonly List<CavernChamber> Parts = new List<CavernChamber>();
    public readonly List<KitRoom> Merged = new List<KitRoom>();
    public readonly List<KitRoom> Wide = new List<KitRoom>();
    public bool IsRoute => RouteIndex >= 0;

    public Vector2 ToWorld(Vector2 local)
    {
        return Center + CavernLayout.Turn(local, Forward);
    }

    public Vector2 ToLocal(Vector2 world)
    {
        return CavernLayout.Turn(world - Center, (4 - Forward) % 4);
    }

    public bool Contains(Vector2 point)
    {
        foreach (CavernChamber part in Parts)
        {
            if ((point - part.Center).magnitude <= part.RadiusAt(point))
            {
                return true;
            }
        }

        return false;
    }
}

public struct CavernSeal
{
    public Vector3 Position;
    public Vector2 Direction;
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
    public CavernShape Shape;
    public float HalfX;
    public float HalfZ;
    public float Yaw;
    public KitRoom Room;

    public float OuterRadius => Radius * 1.23f;
    public float InnerRadius => Shape == CavernShape.Round ? Radius * 0.77f : Mathf.Min(HalfX, HalfZ) * 0.8f;

    public float RadiusAt(Vector2 point)
    {
        Vector2 offset = point - Center;
        float angle = Mathf.Atan2(offset.y, offset.x);
        return RadiusAtAngle(angle);
    }

    public float RadiusAtAngle(float angle)
    {
        if (Shape == CavernShape.Round)
        {
            return Radius * (1f + 0.14f * Mathf.Sin(3f * angle + PhaseA) + 0.08f * Mathf.Sin(5f * angle + PhaseB));
        }

        float local = angle - Yaw;
        float power = Shape == CavernShape.Hall ? 6f : 2f;
        float cx = Mathf.Abs(Mathf.Cos(local)) / Mathf.Max(0.1f, HalfX);
        float cz = Mathf.Abs(Mathf.Sin(local)) / Mathf.Max(0.1f, HalfZ);
        float sum = Mathf.Pow(cx, power) + Mathf.Pow(cz, power);
        float edge = sum > 0f ? Mathf.Pow(sum, -1f / power) : Mathf.Max(HalfX, HalfZ);
        return edge * (1f + 0.035f * Mathf.Sin(7f * angle + PhaseA) + 0.02f * Mathf.Sin(11f * angle + PhaseB));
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

    public CavernLayout Owner;

    public Vector3 FloorPoint(Vector2 point)
    {
        if (Owner != null && Owner.IsOpenAt(point))
        {
            return new Vector3(point.x, Owner.SampleFloor(point), point.y);
        }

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
    public List<float> Profile;

    public float FloorAt(float s)
    {
        if (Profile != null && Profile.Count == Points.Count)
        {
            return ProfileAt(s);
        }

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

    private float ProfileAt(float s)
    {
        if (s <= 0f)
        {
            return Profile[0];
        }

        for (int i = 1; i < Points.Count; i++)
        {
            if (s <= Distances[i])
            {
                float segment = Distances[i] - Distances[i - 1];
                float t = segment > 0.0001f ? (s - Distances[i - 1]) / segment : 0f;
                return Mathf.Lerp(Profile[i - 1], Profile[i], t);
            }
        }

        return Profile[Profile.Count - 1];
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

public partial class CavernLayout
{
    public const float Cell = 39f;
    public const int GridColumns = 7;
    public const int GridRows = 5;
    public const float Width = 6f * 2f + Cell * GridColumns;
    public const float Depth = 6f * 2f + Cell * GridRows;
    public const float Step = 1.5f;
    public const float RockTop = 150f;
    public const float BottomLimit = -16f;
    public const float Margin = 6f;
    public const float RiftFloor = -12f;
    public const float RailWidth = 7.2f;
    public const float RailHeadroom = 6.2f;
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
    public readonly List<KitRoom> Rooms = new List<KitRoom>();
    public readonly List<KitRoom> Route = new List<KitRoom>();
    public readonly List<CavernTunnel> SealedStubs = new List<CavernTunnel>();
    public readonly List<CavernSeal> Seals = new List<CavernSeal>();

    public CavernChamber Mouth { get; private set; }
    public CavernChamber Exit { get; private set; }
    public CavernChamber Midpoint { get; private set; }
    public bool ExitOutdoors => Exit != null && Exit.OpenSky;
    public float DeepStartZ => Margin + Cell * RowB;

    public bool IsDeep(Vector3 position)
    {
        return IsDeep(new Vector2(position.x, position.z));
    }

    public bool IsDeep(Vector2 point)
    {
        return point.y > DeepStartZ - 2f && point.x > Margin + Cell * 1.2f;
    }

    public bool IsAbyss(Vector2 point)
    {
        return IsOpenAt(point) && SampleFloor(point) <= RiftFloor + 1f;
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
        layout.BuildRoomKit(random);
        layout.AddTrackNooks(new System.Random(seed ^ 0x4B1D2C3E));
        layout.PickLowGravity(seed);
        layout.CarveField();
        foreach (CavernChamber chamber in layout.Chambers)
        {
            chamber.Owner = layout;
        }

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
            if (chamber != Mouth && chamber != Exit && chamber != Midpoint && !chamber.OpenSky && chamber.Kind != CavernChamberKind.Geode && chamber.Kind != CavernChamberKind.Mine)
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

    private void CarveField()
    {
        for (int column = 0; column < Columns; column++)
        {
            for (int row = 0; row < Rows; row++)
            {
                CarveVertex(column, row);
            }
        }

        ShapeRelief();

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
        bool inRift = false;
        float tunnelFloor = float.MaxValue;
        float tunnelCeiling = float.MinValue;
        foreach (CavernTunnel tunnel in CarvedTunnels())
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
            inRift |= tunnel.Rift;
            tunnelFloor = Mathf.Min(tunnelFloor, tunnel.FloorAt(along));
            tunnelCeiling = Mathf.Max(tunnelCeiling, tunnel.CeilingAt(along));
        }

        if (!inChamber && !inTunnel)
        {
            return;
        }

        float floor = inChamber ? (inRift ? RiftFloor : chamberFloor) : tunnelFloor;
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

    private IEnumerable<CavernTunnel> CarvedTunnels()
    {
        foreach (CavernTunnel tunnel in Tunnels)
        {
            yield return tunnel;
        }

        foreach (CavernTunnel stub in SealedStubs)
        {
            yield return stub;
        }

        foreach (CavernNook nook in Nooks)
        {
            yield return nook.Tunnel;
        }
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

    public bool InTrainCorridor(Vector2 point, float margin)
    {
        foreach (List<CavernTunnel> group in new[] { RailLegs, CrossLegs })
        {
            foreach (CavernTunnel leg in group)
            {
                if (leg.DistanceTo(point, out _) < RailWidth * 0.5f + margin)
                {
                    return true;
                }
            }
        }

        return false;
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
