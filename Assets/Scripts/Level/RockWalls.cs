using System.Collections.Generic;
using UnityEngine;

public partial class FacilityGenerator
{
    private const float WallSplitLength = 1.5f;
    private const float WallBulge = 0.45f;
    private const float WallBand = 3f;

    private readonly Dictionary<Vector2Int, Vector3> bulgeWeights = new Dictionary<Vector2Int, Vector3>();

    private void RoughenWalls(params MeshBuffer[] buffers)
    {
        for (int pass = 0; pass < 5; pass++)
        {
            HashSet<(Vector3Int, Vector3Int)> marked = new HashSet<(Vector3Int, Vector3Int)>();
            foreach (MeshBuffer buffer in buffers)
            {
                List<Vector3> v = buffer.Vertices;
                List<int> t = buffer.Triangles;
                for (int i = 0; i < t.Count; i += 3)
                {
                    for (int e = 0; e < 3; e++)
                    {
                        Vector3 p = v[t[i + e]];
                        Vector3 q = v[t[i + (e + 1) % 3]];
                        if (Mathf.Abs(p.y - q.y) > 0.8f && (p - q).magnitude > WallSplitLength)
                        {
                            marked.Add(EdgeKey(p, q));
                        }
                    }
                }
            }

            if (marked.Count == 0)
            {
                break;
            }

            foreach (MeshBuffer buffer in buffers)
            {
                SplitMarked(buffer, marked);
            }
        }

        bulgeWeights.Clear();
        foreach (MeshBuffer buffer in buffers)
        {
            List<Vector3> v = buffer.Vertices;
            for (int i = 0; i < v.Count; i++)
            {
                v[i] = Bulge(v[i]);
            }
        }
    }

    private Vector3 Bulge(Vector3 p)
    {
        float field = SampleWallField(new Vector2(p.x, p.z), out Vector2 normal);
        float band = Mathf.Abs(field);
        if (band >= WallBand || normal == Vector2.zero)
        {
            return p;
        }

        Vector2Int cell = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
        if (!bulgeWeights.TryGetValue(cell, out Vector3 rail))
        {
            rail = RailPush(new Vector2(cell.x + 0.5f, cell.y + 0.5f));
            bulgeWeights[cell] = rail;
        }

        float wave = (Mathf.PerlinNoise(p.x * 0.21f + p.y * 0.15f + 11.3f, p.z * 0.21f - p.y * 0.13f + 4.1f) - 0.5f) * 2f;
        float grain = (Mathf.PerlinNoise(p.x * 0.6f + p.y * 0.2f + 31f, p.y * 0.55f + p.z * 0.6f) - 0.5f) * 2f;
        float push = (wave + grain * 0.35f) * WallBulge;
        if (rail.z < 0.5f)
        {
            push = -Mathf.Abs(push);
        }

        float weight = 1f - band / WallBand;
        return p + new Vector3(normal.x, 0f, normal.y) * push * weight;
    }

    private Vector3 RailPush(Vector2 point)
    {
        float best = float.MaxValue;
        Vector2 nearest = point;
        foreach (List<CavernTunnel> group in new[] { Layout.RailLegs, Layout.CrossLegs })
        {
            foreach (CavernTunnel leg in group)
            {
                float distance = leg.DistanceTo(point, out float along);
                if (distance < best)
                {
                    best = distance;
                    nearest = leg.PointAt(along);
                }
            }
        }

        float corridor = CavernLayout.RailWidth * 0.5f + 3f;
        if (best >= corridor)
        {
            return new Vector3(0f, 0f, 1f);
        }

        Vector2 outward = best > 0.01f ? (point - nearest) / best : Vector2.zero;
        float weight = Mathf.Clamp01((best - 1.6f) / 1.5f);
        return new Vector3(outward.x, outward.y, -weight);
    }

    private static (Vector3Int, Vector3Int) EdgeKey(Vector3 p, Vector3 q)
    {
        Vector3Int a = new Vector3Int(Mathf.RoundToInt(p.x * 100f), Mathf.RoundToInt(p.y * 100f), Mathf.RoundToInt(p.z * 100f));
        Vector3Int b = new Vector3Int(Mathf.RoundToInt(q.x * 100f), Mathf.RoundToInt(q.y * 100f), Mathf.RoundToInt(q.z * 100f));
        bool swap = a.x > b.x || (a.x == b.x && (a.y > b.y || (a.y == b.y && a.z > b.z)));
        return swap ? (b, a) : (a, b);
    }

    private static void SplitMarked(MeshBuffer buffer, HashSet<(Vector3Int, Vector3Int)> marked)
    {
        List<Vector3> v = new List<Vector3>(buffer.Vertices);
        List<int> t = new List<int>(buffer.Triangles);
        buffer.Vertices.Clear();
        buffer.Triangles.Clear();
        for (int i = 0; i < t.Count; i += 3)
        {
            Vector3 a = v[t[i]];
            Vector3 b = v[t[i + 1]];
            Vector3 c = v[t[i + 2]];
            bool ab = marked.Contains(EdgeKey(a, b));
            bool bc = marked.Contains(EdgeKey(b, c));
            bool ca = marked.Contains(EdgeKey(c, a));
            int count = (ab ? 1 : 0) + (bc ? 1 : 0) + (ca ? 1 : 0);
            if (count == 0)
            {
                buffer.Add(a, b, c);
                continue;
            }

            if (count == 3)
            {
                Vector3 mab = (a + b) * 0.5f;
                Vector3 mbc = (b + c) * 0.5f;
                Vector3 mca = (c + a) * 0.5f;
                buffer.Add(a, mab, mca);
                buffer.Add(mab, b, mbc);
                buffer.Add(mca, mbc, c);
                buffer.Add(mab, mbc, mca);
                continue;
            }

            while (!ab)
            {
                Vector3 held = a;
                a = b;
                b = c;
                c = held;
                bool heldFlag = ab;
                ab = bc;
                bc = ca;
                ca = heldFlag;
            }

            Vector3 m = (a + b) * 0.5f;
            if (count == 1)
            {
                buffer.Add(a, m, c);
                buffer.Add(m, b, c);
            }
            else if (bc)
            {
                Vector3 n = (b + c) * 0.5f;
                buffer.Add(m, b, n);
                buffer.Add(a, m, n);
                buffer.Add(a, n, c);
            }
            else
            {
                Vector3 n = (c + a) * 0.5f;
                buffer.Add(a, m, n);
                buffer.Add(m, b, n);
                buffer.Add(n, b, c);
            }
        }
    }
}
