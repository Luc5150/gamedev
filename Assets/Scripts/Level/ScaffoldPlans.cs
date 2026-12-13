using System.Collections.Generic;
using UnityEngine;

public enum ScaffoldPieceKind
{
    Walk,
    Stair,
    Deck,
    Ladder,
    Rail,
    Post,
    HighSpot
}

public struct ScaffoldPiece
{
    public ScaffoldPieceKind Kind;
    public Vector3 A;
    public Vector3 B;
    public Vector2 Size;
}

public static class ScaffoldPlans
{
    public const float LaneHalfWidth = 6.2f;
    public const float LaneClearHeight = 4.4f;
    public const float WalkWidth = 1.8f;

    private static readonly Dictionary<RoomTemplate, List<ScaffoldPiece>> plans = new Dictionary<RoomTemplate, List<ScaffoldPiece>>();

    public static bool IsPlanned(RoomTemplate template)
    {
        return template == RoomTemplate.MineWorks || template == RoomTemplate.ScaffoldShaft || template == RoomTemplate.MineGallery;
    }

    public static readonly RoomTemplate[] All = { RoomTemplate.MineWorks, RoomTemplate.ScaffoldShaft, RoomTemplate.MineGallery };

    public static IReadOnlyList<ScaffoldPiece> For(RoomTemplate template)
    {
        if (!IsPlanned(template))
        {
            return System.Array.Empty<ScaffoldPiece>();
        }

        if (!plans.TryGetValue(template, out List<ScaffoldPiece> pieces))
        {
            pieces = new List<ScaffoldPiece>();
            switch (template)
            {
                case RoomTemplate.MineWorks:
                    MineWorks(pieces);
                    break;
                case RoomTemplate.ScaffoldShaft:
                    ScaffoldShaft(pieces);
                    break;
                case RoomTemplate.MineGallery:
                    MineGallery(pieces);
                    break;
            }

            plans[template] = pieces;
        }

        return pieces;
    }

    public static bool InLane(Vector2 local, float margin)
    {
        return Mathf.Abs(local.x) < LaneHalfWidth + margin || Mathf.Abs(local.y) < LaneHalfWidth + margin;
    }

    public static void Footprint(ScaffoldPiece piece, List<Vector2> points)
    {
        switch (piece.Kind)
        {
            case ScaffoldPieceKind.Walk:
            case ScaffoldPieceKind.Stair:
            case ScaffoldPieceKind.Rail:
                Vector2 a = new Vector2(piece.A.x, piece.A.z);
                Vector2 b = new Vector2(piece.B.x, piece.B.z);
                int steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 1.5f));
                for (int i = 0; i <= steps; i++)
                {
                    points.Add(Vector2.Lerp(a, b, i / (float)steps));
                }

                break;
            case ScaffoldPieceKind.Deck:
                for (int x = -1; x <= 1; x++)
                {
                    for (int z = -1; z <= 1; z++)
                    {
                        points.Add(new Vector2(piece.A.x + x * piece.Size.x * 0.5f, piece.A.z + z * piece.Size.y * 0.5f));
                    }
                }

                break;
            default:
                points.Add(new Vector2(piece.A.x, piece.A.z));
                break;
        }
    }

    private static void Walk(List<ScaffoldPiece> pieces, float x0, float z0, float x1, float z1, float height)
    {
        pieces.Add(new ScaffoldPiece { Kind = ScaffoldPieceKind.Walk, A = new Vector3(x0, height, z0), B = new Vector3(x1, height, z1) });
    }

    private static void Stair(List<ScaffoldPiece> pieces, float x0, float z0, float h0, float x1, float z1, float h1)
    {
        pieces.Add(new ScaffoldPiece { Kind = ScaffoldPieceKind.Stair, A = new Vector3(x0, h0, z0), B = new Vector3(x1, h1, z1) });
    }

    private static void Deck(List<ScaffoldPiece> pieces, float x, float z, float sizeX, float sizeZ, float height)
    {
        pieces.Add(new ScaffoldPiece { Kind = ScaffoldPieceKind.Deck, A = new Vector3(x, height, z), Size = new Vector2(sizeX, sizeZ) });
    }

    private static void Ladder(List<ScaffoldPiece> pieces, float x, float z, float faceX, float faceZ, float bottom, float top)
    {
        pieces.Add(new ScaffoldPiece { Kind = ScaffoldPieceKind.Ladder, A = new Vector3(x, bottom, z), B = new Vector3(faceX, top, faceZ) });
    }

    private static void Rail(List<ScaffoldPiece> pieces, float x0, float z0, float x1, float z1, float height)
    {
        Rail(pieces, x0, z0, height, x1, z1, height);
    }

    private static void Rail(List<ScaffoldPiece> pieces, float x0, float z0, float h0, float x1, float z1, float h1)
    {
        pieces.Add(new ScaffoldPiece { Kind = ScaffoldPieceKind.Rail, A = new Vector3(x0, h0, z0), B = new Vector3(x1, h1, z1) });
    }

    private static void Post(List<ScaffoldPiece> pieces, float x, float z, float height)
    {
        pieces.Add(new ScaffoldPiece { Kind = ScaffoldPieceKind.Post, A = new Vector3(x, height, z) });
    }

    private static void Spot(List<ScaffoldPiece> pieces, float x, float z, float height)
    {
        pieces.Add(new ScaffoldPiece { Kind = ScaffoldPieceKind.HighSpot, A = new Vector3(x, height, z) });
    }

    private static void MineWorks(List<ScaffoldPiece> p)
    {
        const float h = 5f;
        const float landing = 2.5f;
        Stair(p, 7.3f, 7f, 0f, 11.9f, 7f, landing);
        Deck(p, 12.8f, 8.15f, 1.8f, 4.1f, landing);
        Stair(p, 11.9f, 9.3f, landing, 7.3f, 9.3f, h);
        Walk(p, 7.3f, 9.3f, -11.6f, 9.3f, h);
        Deck(p, -12.9f, 8.3f, 2.6f, 3.6f, h);
        Walk(p, -12.9f, 6.5f, -12.9f, -6.5f, h);
        Deck(p, -12.9f, -8.3f, 2.6f, 3.6f, h);
        Walk(p, -11.6f, -9.3f, 7.5f, -9.3f, h);
        Deck(p, 9f, -9.3f, 3f, 2.6f, h);
        Ladder(p, 9f, -7.85f, 0f, -1f, 0f, h);
        Ladder(p, -11.45f, 7.6f, -1f, 0f, 0f, h);

        Rail(p, 7.3f, 6.1f, 0f, 11.9f, 6.1f, landing);
        Rail(p, 7.3f, 7.9f, 0f, 11.9f, 7.9f, landing);
        Rail(p, 13.7f, 6.1f, 13.7f, 10.2f, landing);
        Rail(p, 11.9f, 6.1f, 13.7f, 6.1f, landing);
        Rail(p, 11.9f, 10.2f, 13.7f, 10.2f, landing);
        Rail(p, 11.9f, 8.4f, landing, 7.3f, 8.4f, h);
        Rail(p, 11.9f, 10.2f, landing, 7.3f, 10.2f, h);
        Rail(p, 7.3f, 8.4f, -11.6f, 8.4f, h);
        Rail(p, 7.3f, 10.2f, -11.6f, 10.2f, h);
        Rail(p, -14.2f, 10.1f, -11.6f, 10.1f, h);
        Rail(p, -14.2f, 6.5f, -14.2f, 10.1f, h);
        Rail(p, -11.6f, 6.5f, -11.6f, 7f, h);
        Rail(p, -13.8f, 6.5f, -13.8f, -6.5f, h);
        Rail(p, -12f, 6.5f, -12f, -6.5f, h);
        Rail(p, -14.2f, -6.5f, -14.2f, -10.1f, h);
        Rail(p, -14.2f, -10.1f, -11.6f, -10.1f, h);
        Rail(p, -11.6f, -6.5f, -11.6f, -8.4f, h);
        Rail(p, -11.6f, -8.4f, 7.5f, -8.4f, h);
        Rail(p, -11.6f, -10.2f, 7.5f, -10.2f, h);
        Rail(p, 10.5f, -8f, 10.5f, -10.6f, h);
        Rail(p, 7.5f, -10.6f, 10.5f, -10.6f, h);
        Rail(p, 7.5f, -8f, 8.4f, -8f, h);
        Rail(p, 9.6f, -8f, 10.5f, -8f, h);

        Post(p, 7.3f, 9.3f, h);
        Post(p, 7.5f, -9.3f, h);
        Spot(p, -12.9f, 8.3f, h);
        Spot(p, -12.9f, -8.3f, h);
        Spot(p, 9.4f, -9.6f, h);
        Spot(p, 12.8f, 7f, landing);
    }

    private static void ScaffoldShaft(List<ScaffoldPiece> p)
    {
        const float h = 4.8f;
        const float top = 9.6f;
        const float r = 10.5f;
        const float half = 1.2f;
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                Deck(p, x * r, z * r, half * 2f, half * 2f, h);
            }
        }

        float inner = r - half;
        Walk(p, -inner, r, inner, r, h);
        Walk(p, -inner, -r, inner, -r, h);
        Walk(p, r, -inner, r, inner, h);
        Walk(p, -r, -inner, -r, inner, h);
        float edgeIn = r - WalkWidth * 0.5f;
        float edgeOut = r + WalkWidth * 0.5f;
        float cornerOut = r + half;
        Rail(p, -inner, edgeIn, 7.4f, edgeIn, h);
        Rail(p, 8.6f, edgeIn, inner, edgeIn, h);
        Rail(p, -inner, edgeOut, inner, edgeOut, h);
        Rail(p, -inner, -edgeIn, -8.6f, -edgeIn, h);
        Rail(p, -7.4f, -edgeIn, inner, -edgeIn, h);
        Rail(p, -inner, -edgeOut, inner, -edgeOut, h);
        Rail(p, edgeIn, -inner, edgeIn, inner, h);
        Rail(p, edgeOut, -inner, edgeOut, inner, h);
        Rail(p, -edgeIn, -inner, -edgeIn, inner, h);
        Rail(p, -edgeOut, -inner, -edgeOut, inner, h);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                Rail(p, x * cornerOut, z * inner, x * cornerOut, z * cornerOut, h);
                Rail(p, x * inner, z * cornerOut, x * cornerOut, z * cornerOut, h);
            }
        }

        Ladder(p, -8f, -(edgeIn - 0.15f), 0f, -1f, 0f, h);
        Ladder(p, 8f, edgeIn - 0.15f, 0f, 1f, 0f, h);

        Deck(p, -r, r, half * 2f, half * 2f, top);
        Ladder(p, -r + half + 0.15f, r, -1f, 0f, h, top);
        Rail(p, -cornerOut, inner, -cornerOut, cornerOut, top);
        Rail(p, -cornerOut, cornerOut, -inner, cornerOut, top);
        Rail(p, -cornerOut, inner, -inner, inner, top);
        Rail(p, -inner, cornerOut, -inner, r + 0.5f, top);
        Rail(p, -inner, inner, -inner, r - 0.5f, top);

        Post(p, -6.5f, r, h);
        Post(p, 6.5f, r, h);
        Post(p, -6.5f, -r, h);
        Post(p, 6.5f, -r, h);
        Post(p, r, -6.5f, h);
        Post(p, r, 6.5f, h);
        Post(p, -r, -6.5f, h);
        Post(p, -r, 6.5f, h);
        Spot(p, -r, r, top);
        Spot(p, r, -r, h);
        Spot(p, r, r, h);
    }

    private static void MineGallery(List<ScaffoldPiece> p)
    {
        const float low = 2.4f;
        const float h = 5.2f;
        Stair(p, 6.4f, 8.5f, 0f, 11f, 8.5f, low);
        Deck(p, 12.6f, 8.5f, 3.2f, 2.8f, low);
        Rail(p, 6.4f, 7.6f, 0f, 11f, 7.6f, low);
        Rail(p, 6.4f, 9.4f, 0f, 11f, 9.4f, low);
        Rail(p, 11f, 7.1f, 14.2f, 7.1f, low);
        Rail(p, 14.2f, 7.1f, 14.2f, 9.9f, low);
        Rail(p, 11f, 9.9f, 14.2f, 9.9f, low);

        Walk(p, 13f, 10f, -11.2f, 10f, h);
        Ladder(p, 12f, 8.95f, 0f, 1f, low, h);
        Rail(p, 13f, 10.9f, -11.2f, 10.9f, h);
        Rail(p, 13f, 9.1f, 12.6f, 9.1f, h);
        Rail(p, 11.4f, 9.1f, -11.2f, 9.1f, h);
        Rail(p, 13f, 9.1f, 13f, 10.9f, h);
        Post(p, 12.6f, 10f, h);
        Post(p, 6.5f, 10f, h);
        Post(p, -6.5f, 10f, h);

        Deck(p, -12.5f, 8.6f, 2.6f, 2.6f, h);
        Ladder(p, -12.5f, 7.15f, 0f, 1f, 0f, h);
        Rail(p, -13.8f, 7.3f, -13.8f, 9.9f, h);
        Rail(p, -13.8f, 9.9f, -11.2f, 9.9f, h);
        Rail(p, -13.8f, 7.3f, -13.1f, 7.3f, h);
        Rail(p, -11.9f, 7.3f, -11.2f, 7.3f, h);
        Rail(p, -11.2f, 7.3f, -11.2f, 9.1f, h);

        Stair(p, -6.4f, -8.5f, 0f, -11f, -8.5f, low);
        Deck(p, -12.6f, -8.5f, 3.2f, 2.8f, low);
        Rail(p, -6.4f, -7.6f, 0f, -11f, -7.6f, low);
        Rail(p, -6.4f, -9.4f, 0f, -11f, -9.4f, low);
        Rail(p, -11f, -7.1f, -14.2f, -7.1f, low);
        Rail(p, -14.2f, -7.1f, -14.2f, -9.9f, low);
        Rail(p, -14.2f, -9.9f, -11f, -9.9f, low);

        Spot(p, -12.5f, 8.6f, h);
        Spot(p, 13.2f, 8.5f, low);
        Spot(p, -13.2f, -8.5f, low);
        Spot(p, 0f, 10f, h);
    }
}
