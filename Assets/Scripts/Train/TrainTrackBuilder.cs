using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class TrainTrackBuilder
{
    public const float BedTop = 0.1f;
    public const float BedBottom = -0.5f;
    public const float BedHalfWidth = 1.3f;
    public const float RailGauge = 0.75f;
    public const float RailTop = 0.34f;
    private const float RailBottom = 0.18f;
    private const float RailHalfWidth = 0.06f;
    private const float SleeperBottom = 0.06f;
    private const float SleeperTop = 0.22f;
    private const float SleeperSpacing = 0.9f;
    private const float StationStep = 1f;
    private const float PillarSpacing = 4f;

    private class Buffer
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int start = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Vertices.Add(d);
            Triangles.Add(start);
            Triangles.Add(start + 1);
            Triangles.Add(start + 2);
            Triangles.Add(start);
            Triangles.Add(start + 2);
            Triangles.Add(start + 3);
        }

        public void Box(Vector3 center, Quaternion rotation, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rotation * new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));
            Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1));
            Quad(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1));
        }
    }

    public static void Build(TrainTrack track, CavernLayout layout, Transform parent)
    {
        Build(track, layout, parent, 0f, track.Length, true, true);
    }

    public static void Build(TrainTrack track, CavernLayout layout, Transform parent, float fromS, float toS, bool bufferStart, bool bufferEnd)
    {
        fromS = Mathf.Clamp(fromS, 0f, track.Length);
        toS = Mathf.Clamp(toS, fromS, track.Length);
        float span = toS - fromS;
        Material bedMaterial = ElementalPuzzles.Tinted(new Color(0.3f, 0.28f, 0.27f), "Train_TrackBed");
        Material railMaterial = ElementalPuzzles.Tinted(new Color(0.62f, 0.64f, 0.68f), "Train_Rail");
        Material sleeperMaterial = ElementalPuzzles.Tinted(new Color(0.36f, 0.26f, 0.18f), "Train_Sleeper");
        Material pillarMaterial = ElementalPuzzles.Tinted(new Color(0.42f, 0.42f, 0.46f), "Train_Pillar");
        Material bufferMaterial = ElementalPuzzles.Tinted(new Color(0.9f, 0.75f, 0.1f), "Train_Buffer");

        Buffer[] beds = { new Buffer(), new Buffer() };
        Buffer[] rails = { new Buffer(), new Buffer() };
        Buffer[] sleepers = { new Buffer(), new Buffer() };

        int stations = Mathf.Max(1, Mathf.CeilToInt(span / StationStep));
        for (int i = 0; i < stations; i++)
        {
            float s0 = fromS + i * StationStep;
            float s1 = Mathf.Min(toS, fromS + (i + 1) * StationStep);
            int zone = IsOutdoors(layout, track.PointAt((s0 + s1) * 0.5f)) ? 1 : 0;
            AddBedSegment(beds[zone], track, s0, s1, i == 0 && bufferStart, i == stations - 1 && bufferEnd);
            foreach (float side in new[] { -1f, 1f })
            {
                AddRailSegment(rails[zone], track, s0, s1, side * RailGauge);
            }
        }

        for (float s = fromS + SleeperSpacing * 0.5f; s < toS; s += SleeperSpacing)
        {
            Vector3 point = track.PointAt(s);
            Quaternion facing = Quaternion.LookRotation(track.TangentAt(s), Vector3.up);
            int zone = IsOutdoors(layout, point) ? 1 : 0;
            sleepers[zone].Box(point + Vector3.up * ((SleeperBottom + SleeperTop) * 0.5f), facing, new Vector3(2.2f, SleeperTop - SleeperBottom, 0.25f));
        }

        for (int zone = 0; zone < 2; zone++)
        {
            uint layers = zone == 1 ? FacilityGenerator.OutdoorLightLayers : FacilityGenerator.CaveLightLayer;
            MakeMesh("TrackBed", beds[zone], bedMaterial, parent, layers, true);
            MakeMesh("TrackRails", rails[zone], railMaterial, parent, layers, false);
            MakeMesh("TrackSleepers", sleepers[zone], sleeperMaterial, parent, layers, false);
        }

        for (float s = fromS + 2f; s < toS - 1f; s += PillarSpacing)
        {
            Vector3 point = track.PointAt(s);
            Vector3 right = track.FlatRightAt(s);
            Quaternion facing = Quaternion.LookRotation(new Vector3(-right.z, 0f, right.x), Vector3.up);
            uint layers = IsOutdoors(layout, point) ? FacilityGenerator.OutdoorLightLayers : FacilityGenerator.CaveLightLayer;
            bool any = false;
            float lowest = point.y;
            foreach (float side in new[] { -0.9f, 0.9f })
            {
                Vector3 foot = point + right * side;
                float ground = layout.SampleFloor(new Vector2(foot.x, foot.z));
                if (point.y - ground < 0.45f)
                {
                    continue;
                }

                any = true;
                lowest = Mathf.Min(lowest, ground);
                float bottom = ground - 0.3f;
                float top = point.y + BedBottom + 0.05f;
                Block("TrackPillar", parent, new Vector3(foot.x, (bottom + top) * 0.5f, foot.z), facing, new Vector3(0.35f, top - bottom, 0.35f), pillarMaterial, layers, true);
            }

            if (any && point.y - lowest > 2.5f)
            {
                float beamY = point.y + BedBottom - 0.2f;
                Block("TrackBeam", parent, new Vector3(point.x, beamY, point.z), facing, new Vector3(2.1f, 0.25f, 0.22f), pillarMaterial, layers, false);
            }
        }

        foreach (bool atStart in new[] { true, false })
        {
            if ((atStart && !bufferStart) || (!atStart && !bufferEnd))
            {
                continue;
            }

            float s = atStart ? fromS + 0.3f : toS - 0.3f;
            Vector3 point = track.PointAt(s);
            Quaternion facing = Quaternion.LookRotation(track.TangentAt(s), Vector3.up);
            uint layers = IsOutdoors(layout, point) ? FacilityGenerator.OutdoorLightLayers : FacilityGenerator.CaveLightLayer;
            Block("TrackBufferStop", parent, point + Vector3.up * 0.7f, facing, new Vector3(2.6f, 1.2f, 0.5f), bufferMaterial, layers, true);
        }
    }

    public static bool IsOutdoors(CavernLayout layout, Vector3 point)
    {
        return layout.ExitOutdoors && (new Vector2(point.x, point.z) - layout.Exit.Center).magnitude <= layout.Exit.OuterRadius + 3f;
    }

    private static void AddBedSegment(Buffer buffer, TrainTrack track, float s0, float s1, bool capStart, bool capEnd)
    {
        Vector3 a = track.PointAt(s0);
        Vector3 b = track.PointAt(s1);
        Vector3 ra = track.FlatRightAt(s0) * BedHalfWidth;
        Vector3 rb = track.FlatRightAt(s1) * BedHalfWidth;
        Vector3 top = Vector3.up * BedTop;
        Vector3 bottom = Vector3.up * BedBottom;

        Vector3 aLT = a - ra + top, aRT = a + ra + top, aLB = a - ra + bottom, aRB = a + ra + bottom;
        Vector3 bLT = b - rb + top, bRT = b + rb + top, bLB = b - rb + bottom, bRB = b + rb + bottom;

        buffer.Quad(aLT, bLT, bRT, aRT);
        buffer.Quad(aRT, bRT, bRB, aRB);
        buffer.Quad(aLB, bLB, bLT, aLT);
        buffer.Quad(aRB, bRB, bLB, aLB);
        if (capStart)
        {
            buffer.Quad(aLB, aLT, aRT, aRB);
        }

        if (capEnd)
        {
            buffer.Quad(bRB, bRT, bLT, bLB);
        }
    }

    private static void AddRailSegment(Buffer buffer, TrainTrack track, float s0, float s1, float offset)
    {
        Vector3 ra = track.FlatRightAt(s0);
        Vector3 rb = track.FlatRightAt(s1);
        Vector3 a = track.PointAt(s0) + ra * offset;
        Vector3 b = track.PointAt(s1) + rb * offset;
        Vector3 wa = ra * RailHalfWidth;
        Vector3 wb = rb * RailHalfWidth;
        Vector3 top = Vector3.up * RailTop;
        Vector3 low = Vector3.up * RailBottom;

        buffer.Quad(a - wa + top, b - wb + top, b + wb + top, a + wa + top);
        buffer.Quad(a + wa + top, b + wb + top, b + wb + low, a + wa + low);
        buffer.Quad(a - wa + low, b - wb + low, b - wb + top, a - wa + top);
    }

    private static void MakeMesh(string name, Buffer buffer, Material material, Transform parent, uint layers, bool withCollider)
    {
        if (buffer.Triangles.Count == 0)
        {
            return;
        }

        Mesh mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(buffer.Vertices);
        mesh.SetTriangles(buffer.Triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = holder.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderingLayerMask = layers;
        if (withCollider)
        {
            holder.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        holder.AddComponent<MeshCleanup>().Track(mesh);
    }

    public static GameObject Block(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, Material material, uint layers, bool withCollider)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.SetPositionAndRotation(position, rotation);
        block.transform.localScale = scale;
        if (!withCollider)
        {
            Object.Destroy(block.GetComponent<Collider>());
        }

        Renderer renderer = block.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.renderingLayerMask = layers;
        return block;
    }
}
