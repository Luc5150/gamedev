using System.Collections.Generic;
using UnityEngine;

public static class MiningScaffold
{
    private const float WalkWidth = ScaffoldPlans.WalkWidth;
    private const float PlankThickness = 0.2f;
    private const float RailHeight = 1.05f;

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

        foreach (KitRoom room in layout.Rooms)
        {
            if (!ScaffoldPlans.IsPlanned(room.Template))
            {
                continue;
            }

            Transform holder = new GameObject("Scaffold_" + room.Template + "_" + room.Column + "_" + room.Row).transform;
            holder.SetParent(root, false);
            foreach (ScaffoldPiece piece in ScaffoldPlans.For(room.Template))
            {
                if (TouchesTrack(generator, room, piece))
                {
                    continue;
                }

                BuildPiece(holder, room, piece);
            }
        }
    }

    public static void Footprint(CavernLayout layout, List<Vector2> points)
    {
        List<Vector2> local = new List<Vector2>();
        foreach (KitRoom room in layout.Rooms)
        {
            if (!ScaffoldPlans.IsPlanned(room.Template))
            {
                continue;
            }

            foreach (ScaffoldPiece piece in ScaffoldPlans.For(room.Template))
            {
                if (piece.Kind == ScaffoldPieceKind.HighSpot)
                {
                    continue;
                }

                local.Clear();
                ScaffoldPlans.Footprint(piece, local);
                foreach (Vector2 point in local)
                {
                    points.Add(room.ToWorld(point));
                }
            }
        }
    }

    private static bool TouchesTrack(FacilityGenerator generator, KitRoom room, ScaffoldPiece piece)
    {
        List<Vector2> local = new List<Vector2>();
        ScaffoldPlans.Footprint(piece, local);
        foreach (Vector2 point in local)
        {
            if (generator.InTrainCorridor(room.ToWorld(point), 1.5f))
            {
                return true;
            }
        }

        return false;
    }

    private static Vector3 World(KitRoom room, Vector3 local)
    {
        Vector2 flat = room.ToWorld(new Vector2(local.x, local.z));
        return new Vector3(flat.x, room.Floor + local.y, flat.y);
    }

    private static Vector3 WorldDirection(KitRoom room, float x, float z)
    {
        Vector2 flat = CavernLayout.Turn(new Vector2(x, z), room.Forward);
        return new Vector3(flat.x, 0f, flat.y);
    }

    private static void BuildPiece(Transform holder, KitRoom room, ScaffoldPiece piece)
    {
        switch (piece.Kind)
        {
            case ScaffoldPieceKind.Walk:
                Plank(holder, World(room, piece.A), World(room, piece.B));
                break;
            case ScaffoldPieceKind.Stair:
                Stair(holder, World(room, piece.A), World(room, piece.B));
                break;
            case ScaffoldPieceKind.Deck:
                Deck(holder, room, piece);
                break;
            case ScaffoldPieceKind.Ladder:
                Vector3 bottom = World(room, piece.A);
                Ladder(holder, bottom, WorldDirection(room, piece.B.x, piece.B.z), piece.B.y - piece.A.y);
                break;
            case ScaffoldPieceKind.Rail:
                Rail(holder, World(room, piece.A), World(room, piece.B));
                break;
            case ScaffoldPieceKind.Post:
                Vector3 top = World(room, piece.A);
                Post(holder, new Vector3(top.x, room.Floor, top.z), piece.A.y);
                break;
            case ScaffoldPieceKind.HighSpot:
                highSpots.Add(World(room, piece.A) + Vector3.up * 0.4f);
                break;
        }
    }

    private static void Deck(Transform holder, KitRoom room, ScaffoldPiece piece)
    {
        Vector3 center = World(room, piece.A);
        Quaternion facing = Quaternion.LookRotation(WorldDirection(room, 0f, 1f));
        GameObject deck = Prims.Box(holder, "ScaffoldDeck", Vector3.zero, new Vector3(piece.Size.x, PlankThickness, piece.Size.y), plank, true);
        deck.transform.SetPositionAndRotation(center - Vector3.up * PlankThickness * 0.5f, facing);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = World(room, piece.A + new Vector3(x * (piece.Size.x * 0.5f - 0.1f), 0f, z * (piece.Size.y * 0.5f - 0.1f)));
                Post(holder, new Vector3(corner.x, room.Floor, corner.z), piece.A.y);
            }
        }
    }

    private static void Rail(Transform holder, Vector3 from, Vector3 to)
    {
        Vector3 along = to - from;
        float length = along.magnitude;
        if (length < 0.05f)
        {
            return;
        }

        Quaternion facing = Quaternion.LookRotation(along / length);
        Vector3 middle = (from + to) * 0.5f;
        GameObject rail = Prims.Box(holder, "Railing", Vector3.zero, new Vector3(0.06f, 0.06f, length + 0.06f), frame, true);
        rail.transform.SetPositionAndRotation(middle + Vector3.up * RailHeight, facing);
        GameObject mid = Prims.Box(holder, "RailMid", Vector3.zero, new Vector3(0.04f, 0.04f, length), frame);
        mid.transform.SetPositionAndRotation(middle + Vector3.up * RailHeight * 0.5f, facing);
        foreach (Vector3 end in new[] { from, to })
        {
            GameObject guard = Prims.Box(holder, "RailGuard", Vector3.zero, new Vector3(0.06f, RailHeight, 0.06f), frame, true);
            guard.transform.position = end + Vector3.up * RailHeight * 0.5f;
        }

        GameObject blocker = Prims.Box(holder, "RailBlock", Vector3.zero, new Vector3(0.1f, RailHeight, length), null, true);
        blocker.transform.SetPositionAndRotation(middle + Vector3.up * RailHeight * 0.5f, facing);
        blocker.GetComponent<Renderer>().enabled = false;
    }

    private static void Stair(Transform holder, Vector3 bottom, Vector3 top)
    {
        Vector3 slope = top - bottom;
        float length = slope.magnitude;
        if (length < 0.1f)
        {
            return;
        }

        slope /= length;
        GameObject ramp = Prims.Box(holder, "ScaffoldStairs", Vector3.zero, new Vector3(WalkWidth, PlankThickness, length + 0.2f), plank, true);
        ramp.transform.SetPositionAndRotation((top + bottom) * 0.5f - Vector3.up * PlankThickness * 0.5f, Quaternion.LookRotation(slope));
        int steps = Mathf.FloorToInt(length / 0.45f);
        for (int i = 1; i < steps; i++)
        {
            GameObject step = Prims.Box(holder, "StairStep", Vector3.zero, new Vector3(WalkWidth, 0.06f, 0.08f), frame);
            step.transform.SetPositionAndRotation(Vector3.Lerp(bottom, top, i / (float)steps), Quaternion.LookRotation(slope));
        }

        if (top.y - bottom.y > 1f)
        {
            Vector3 flat = new Vector3(slope.x, 0f, slope.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, flat);
            for (int side = -1; side <= 1; side += 2)
            {
                Post(holder, new Vector3(top.x, bottom.y, top.z) + right * side * (WalkWidth * 0.5f - 0.1f) - flat * 0.1f, top.y - bottom.y);
            }
        }
    }

    private static void Plank(Transform holder, Vector3 from, Vector3 to)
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
    }

    private static void Post(Transform holder, Vector3 bottom, float height)
    {
        GameObject post = Prims.Box(holder, "ScaffoldPost", Vector3.zero, new Vector3(0.14f, height, 0.14f), frame, true);
        post.transform.position = bottom + Vector3.up * (height * 0.5f - PlankThickness);
    }

    private static void Ladder(Transform holder, Vector3 bottom, Vector3 facing, float height)
    {
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.01f || height < 0.5f)
        {
            return;
        }

        facing.Normalize();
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
