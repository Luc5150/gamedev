using System.Collections.Generic;
using UnityEngine;

public static class MiningScaffold
{
    private const float WalkWidth = 1.8f;
    private const float PlankThickness = 0.2f;
    private const float RailHeight = 1.05f;
    private const float RampAngle = 27f;

    private static readonly List<Vector3> highSpots = new List<Vector3>();
    private static Material plank;
    private static Material frame;
    private static Material ladderMaterial;

    public static IReadOnlyList<Vector3> HighSpots => highSpots;

    public static void Build(FacilityGenerator generator, CavernLayout layout, System.Random random, Transform parent)
    {
        highSpots.Clear();
        Transform root = new GameObject("MiningScaffold").transform;
        root.SetParent(parent, false);
        plank = RuntimeMaterials.Lit(new Color(0.55f, 0.36f, 0.2f), "ScaffoldPlank");
        frame = RuntimeMaterials.Lit(new Color(0.85f, 0.62f, 0.12f), "ScaffoldFrame");
        ladderMaterial = RuntimeMaterials.Lit(new Color(0.3f, 0.3f, 0.32f), "ScaffoldLadder");

        foreach (CavernChamber chamber in layout.Chambers)
        {
            if (chamber.OpenSky || chamber.Kind == CavernChamberKind.Geode || chamber.LowGravity)
            {
                continue;
            }

            Transform holder = new GameObject("Scaffold_" + chamber.Id).transform;
            holder.SetParent(root, false);
            float walkHeight = WallWalk(generator, chamber, random, holder);
            if (walkHeight > 0f && chamber.Radius >= 12.5f && random.Next(3) != 0)
            {
                Catwalk(generator, chamber, random, holder, walkHeight);
            }

            if (random.Next(2) == 0)
            {
                Tower(generator, chamber, random, holder);
            }
        }
    }

    private static float Ceiling(CavernChamber chamber, Vector2 point)
    {
        float distance = (point - chamber.Center).magnitude;
        return chamber.CeilingAt(distance, chamber.RadiusAt(point), CavernLayout.RockTop);
    }

    private static float WallWalk(FacilityGenerator generator, CavernChamber chamber, System.Random random, Transform holder)
    {
        float startAngle = (float)random.NextDouble() * Mathf.PI * 2f;
        float sweep = Mathf.Lerp(1.4f, 2.4f, (float)random.NextDouble());
        float lowestCeiling = float.MaxValue;
        const int probes = 10;
        for (int i = 0; i <= probes; i++)
        {
            float angle = startAngle + sweep * i / probes;
            Vector2 point = WallPoint(chamber, angle, 0.84f);
            lowestCeiling = Mathf.Min(lowestCeiling, Ceiling(chamber, point));
        }

        float height = Mathf.Min(4.2f, lowestCeiling - chamber.Floor - 2.9f);
        if (height < 2.4f)
        {
            return 0f;
        }

        Vector3 previous = Vector3.zero;
        bool hasPrevious = false;
        int segments = Mathf.Max(3, Mathf.CeilToInt(sweep * chamber.Radius * 0.84f / 2f));
        Vector3 firstPoint = Vector3.zero;
        Vector3 firstTangent = Vector3.zero;
        bool placedAny = false;
        for (int i = 0; i <= segments; i++)
        {
            float angle = startAngle + sweep * i / segments;
            Vector2 flat = WallPoint(chamber, angle, 0.84f);
            Vector3 point = new Vector3(flat.x, chamber.Floor + height, flat.y);
            if (generator.InTrainCorridor(flat, 2f))
            {
                hasPrevious = false;
                continue;
            }

            if (hasPrevious)
            {
                Vector3 inward = new Vector3(chamber.Center.x, point.y, chamber.Center.y) - (point + previous) * 0.5f;
                Plank(holder, previous, point, inward.normalized, true, false);
                if (!placedAny)
                {
                    firstPoint = previous;
                    firstTangent = (point - previous).normalized;
                }

                placedAny = true;
                if (i % 2 == 0)
                {
                    Post(holder, new Vector3(point.x, chamber.Floor, point.z), height);
                }
            }

            previous = point;
            hasPrevious = true;
        }

        if (!placedAny)
        {
            return 0f;
        }

        Vector3 toCenter = new Vector3(chamber.Center.x - firstPoint.x, 0f, chamber.Center.y - firstPoint.z).normalized;
        Vector3 rampOut = (toCenter - firstTangent * 0.6f).normalized;
        if (!RampHitsTrack(generator, firstPoint, rampOut, height))
        {
            Ramp(holder, firstPoint, rampOut, height);
        }
        else if (!RampHitsTrack(generator, firstPoint, -firstTangent, height))
        {
            Ramp(holder, firstPoint, -firstTangent, height);
        }
        else
        {
            Vector3 ladderTop = firstPoint + toCenter * (WalkWidth * 0.5f + 0.15f);
            if (!generator.InTrainCorridor(new Vector2(ladderTop.x, ladderTop.z), 1.5f))
            {
                Ladder(holder, ladderTop, -toCenter, height, chamber.Floor);
            }
        }
        Vector3 spot = previous + Vector3.up * 0.4f;
        highSpots.Add(spot);
        return height;
    }

    private static void Catwalk(FacilityGenerator generator, CavernChamber chamber, System.Random random, Transform holder, float height)
    {
        float angle = (float)random.NextDouble() * Mathf.PI;
        Vector2 a = WallPoint(chamber, angle, 0.8f);
        Vector2 b = WallPoint(chamber, angle + Mathf.PI, 0.8f);
        float middleCeiling = Ceiling(chamber, chamber.Center);
        float bridgeHeight = Mathf.Min(height + 1.5f, middleCeiling - chamber.Floor - 3f);
        bridgeHeight = Mathf.Max(bridgeHeight, height);
        if (generator.InTrainCorridor(a, 2f) || generator.InTrainCorridor(b, 2f))
        {
            return;
        }

        for (int i = 0; i <= 16; i++)
        {
            Vector2 point = Vector2.Lerp(a, b, i / 16f);
            if (generator.TrainFloorNear(point, 1.5f, out float trackFloor) && chamber.Floor + bridgeHeight < trackFloor + 5.2f)
            {
                return;
            }

            if (Ceiling(chamber, point) - chamber.Floor - bridgeHeight < 2.8f)
            {
                return;
            }
        }

        Vector3 start = new Vector3(a.x, chamber.Floor + bridgeHeight, a.y);
        Vector3 end = new Vector3(b.x, chamber.Floor + bridgeHeight, b.y);
        Plank(holder, start, end, Vector3.zero, true, true);
        Vector3 middle = (start + end) * 0.5f;
        highSpots.Add(middle + Vector3.up * 0.4f);
        for (int side = 0; side < 2; side++)
        {
            Vector3 end2 = side == 0 ? start : end;
            Vector3 toCenter = (middle - end2).normalized;
            Post(holder, new Vector3(end2.x, chamber.Floor, end2.z), bridgeHeight);
            Ladder(holder, end2 - toCenter * 0.2f, toCenter, bridgeHeight, chamber.Floor);
        }
    }

    private static void Tower(FacilityGenerator generator, CavernChamber chamber, System.Random random, Transform holder)
    {
        float angle = (float)random.NextDouble() * Mathf.PI * 2f;
        Vector2 flat = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * chamber.InnerRadius * 0.55f;
        if (generator.InTrainCorridor(flat, 3f))
        {
            return;
        }

        float height = Mathf.Min(5.5f, Ceiling(chamber, flat) - chamber.Floor - 3f);
        if (height < 2.5f)
        {
            return;
        }

        Vector3 basePoint = new Vector3(flat.x, chamber.Floor, flat.y);
        const float half = 1.3f;
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                Post(holder, basePoint + new Vector3(x * half, 0f, z * half), height);
            }
        }

        GameObject deck = Prims.Box(holder, "TowerDeck", Vector3.zero, new Vector3(half * 2f + 0.4f, PlankThickness, half * 2f + 0.4f), plank, true);
        deck.transform.position = basePoint + Vector3.up * (height - PlankThickness * 0.5f);
        for (int brace = 1; brace < Mathf.FloorToInt(height / 1.6f) + 1; brace++)
        {
            GameObject ring = Prims.Box(holder, "TowerBrace", Vector3.zero, new Vector3(half * 2f, 0.08f, 0.08f), frame);
            ring.transform.position = basePoint + new Vector3(0f, brace * 1.6f, half);
        }

        Vector3 face = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Ladder(holder, basePoint + face * (half + 0.15f) + Vector3.up * height, -face, height, chamber.Floor);
        highSpots.Add(basePoint + Vector3.up * (height + 0.4f));
    }

    private static Vector2 WallPoint(CavernChamber chamber, float angle, float fraction)
    {
        float radius = chamber.RadiusAtAngle(angle) * fraction;
        return chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    private static void Plank(Transform holder, Vector3 from, Vector3 to, Vector3 inward, bool rails, bool bothSides)
    {
        Vector3 along = to - from;
        float length = along.magnitude;
        if (length < 0.05f)
        {
            return;
        }

        Quaternion facing = Quaternion.LookRotation(along / length);
        GameObject deck = Prims.Box(holder, "Walkway", Vector3.zero, new Vector3(WalkWidth, PlankThickness, length + 0.3f), plank, true);
        deck.transform.SetPositionAndRotation((from + to) * 0.5f - Vector3.up * PlankThickness * 0.5f, facing);
        if (!rails)
        {
            return;
        }

        Vector3 right = facing * Vector3.right;
        for (int side = -1; side <= 1; side += 2)
        {
            if (!bothSides && Vector3.Dot(right * side, inward) <= 0f)
            {
                continue;
            }

            Vector3 offset = right * side * (WalkWidth * 0.5f - 0.05f);
            GameObject rail = Prims.Box(holder, "Railing", Vector3.zero, new Vector3(0.06f, 0.06f, length + 0.3f), frame, true);
            rail.transform.SetPositionAndRotation((from + to) * 0.5f + offset + Vector3.up * RailHeight, facing);
            GameObject guard = Prims.Box(holder, "RailGuard", Vector3.zero, new Vector3(0.05f, RailHeight, 0.05f), frame, true);
            guard.transform.position = from + offset + Vector3.up * RailHeight * 0.5f;
            GameObject collider = Prims.Box(holder, "RailBlock", Vector3.zero, new Vector3(0.1f, RailHeight, length + 0.3f), null, true);
            collider.transform.SetPositionAndRotation((from + to) * 0.5f + offset + Vector3.up * RailHeight * 0.5f, facing);
            collider.GetComponent<Renderer>().enabled = false;
        }
    }

    private static void Post(Transform holder, Vector3 bottom, float height)
    {
        GameObject post = Prims.Box(holder, "ScaffoldPost", Vector3.zero, new Vector3(0.14f, height, 0.14f), frame, true);
        post.transform.position = bottom + Vector3.up * (height * 0.5f - PlankThickness);
    }

    private static bool RampHitsTrack(FacilityGenerator generator, Vector3 top, Vector3 outward, float height)
    {
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f)
        {
            return true;
        }

        outward.Normalize();
        float run = height / Mathf.Tan(RampAngle * Mathf.Deg2Rad);
        for (int i = 0; i <= 8; i++)
        {
            Vector3 p = top + outward * (run * i / 8f);
            if (generator.InTrainCorridor(new Vector2(p.x, p.z), 1.5f))
            {
                return true;
            }
        }

        return false;
    }

    private static void Ramp(Transform holder, Vector3 top, Vector3 outward, float height)
    {
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f)
        {
            return;
        }

        outward.Normalize();
        float run = height / Mathf.Tan(RampAngle * Mathf.Deg2Rad);
        float length = Mathf.Sqrt(run * run + height * height);
        Vector3 bottom = top + outward * run - Vector3.up * height;
        Vector3 slope = (bottom - top).normalized;
        GameObject ramp = Prims.Box(holder, "ScaffoldStairs", Vector3.zero, new Vector3(WalkWidth, PlankThickness, length + 0.2f), plank, true);
        ramp.transform.SetPositionAndRotation((top + bottom) * 0.5f - Vector3.up * PlankThickness * 0.5f, Quaternion.LookRotation(slope));
        int steps = Mathf.FloorToInt(length / 0.45f);
        for (int i = 1; i < steps; i++)
        {
            GameObject step = Prims.Box(holder, "StairStep", Vector3.zero, new Vector3(WalkWidth, 0.06f, 0.08f), frame);
            step.transform.SetPositionAndRotation(Vector3.Lerp(top, bottom, i / (float)steps), Quaternion.LookRotation(slope));
        }
    }

    private static void Ladder(Transform holder, Vector3 top, Vector3 facing, float height, float floor)
    {
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.01f)
        {
            return;
        }

        facing.Normalize();
        Vector3 bottom = new Vector3(top.x, floor, top.z);
        GameObject board = Prims.Box(holder, "ScaffoldLadder", Vector3.zero, new Vector3(0.9f, height + 0.6f, 0.1f), ladderMaterial, true);
        board.transform.SetPositionAndRotation(bottom + Vector3.up * (height + 0.6f) * 0.5f, Quaternion.LookRotation(facing));
        board.AddComponent<Ladder>();
        for (float y = 0.3f; y < height + 0.5f; y += 0.35f)
        {
            GameObject rung = Prims.Box(holder, "Rung", Vector3.zero, new Vector3(0.85f, 0.05f, 0.05f), frame);
            rung.transform.SetPositionAndRotation(bottom + Vector3.up * y - facing * 0.08f, Quaternion.LookRotation(facing));
        }
    }
}
