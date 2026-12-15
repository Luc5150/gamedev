using System.Collections.Generic;
using UnityEngine;

public partial class FacilityGenerator
{
    private const float WarpLimit = 0.72f;
    private const int WarpPasses = 5;
    private const float SmoothAngle = 55f;

    private Vector2[,] shellWarp;

    private void ComputeShellWarp()
    {
        CavernLayout layout = Layout;
        int columns = layout.Columns;
        int rows = layout.Rows;
        shellWarp = new Vector2[columns, rows];
        bool[,] rim = new bool[columns, rows];
        bool[,] edge = new bool[columns, rows];
        Vector2[,] outward = new Vector2[columns, rows];
        for (int x = 1; x < columns - 1; x++)
        {
            for (int z = 1; z < rows - 1; z++)
            {
                bool open = layout.Open[x, z];
                Vector2 toClosed = Vector2.zero;
                bool mixed = false;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if ((dx != 0 || dz != 0) && layout.Open[x + dx, z + dz] != open)
                        {
                            mixed = true;
                            toClosed += open ? new Vector2(dx, dz) : -new Vector2(dx, dz);
                        }
                    }
                }

                if (!mixed)
                {
                    continue;
                }

                Vector2 point = CavernLayout.VertexPoint(x, z);
                if (open)
                {
                    edge[x, z] = !layout.InTrainCorridor(point, 2.5f);
                }
                else
                {
                    rim[x, z] = true;
                }

                outward[x, z] = toClosed.sqrMagnitude > 0.001f ? toClosed.normalized : Vector2.zero;
            }
        }

        Vector2[,] next = new Vector2[columns, rows];
        for (int pass = 0; pass < WarpPasses; pass++)
        {
            for (int x = 1; x < columns - 1; x++)
            {
                for (int z = 1; z < rows - 1; z++)
                {
                    next[x, z] = shellWarp[x, z];
                    bool[,] set = rim[x, z] ? rim : edge[x, z] ? edge : null;
                    if (set == null)
                    {
                        continue;
                    }

                    Vector2 own = CavernLayout.VertexPoint(x, z) + shellWarp[x, z];
                    Vector2 sum = Vector2.zero;
                    int count = 0;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if ((dx == 0 && dz == 0) || !set[x + dx, z + dz])
                            {
                                continue;
                            }

                            sum += CavernLayout.VertexPoint(x + dx, z + dz) + shellWarp[x + dx, z + dz];
                            count++;
                        }
                    }

                    if (count < 2)
                    {
                        continue;
                    }

                    Vector2 target = Vector2.Lerp(own, sum / count, 0.5f) - CavernLayout.VertexPoint(x, z);
                    if (set == edge && Vector2.Dot(target, outward[x, z]) < 0f)
                    {
                        target -= outward[x, z] * Vector2.Dot(target, outward[x, z]);
                    }

                    next[x, z] = Vector2.ClampMagnitude(target, WarpLimit);
                }
            }

            Vector2[,] swap = shellWarp;
            shellWarp = next;
            next = swap;
        }
    }

    private Vector2 WarpedPoint(Vector2Int cell)
    {
        Vector2 point = CavernLayout.VertexPoint(cell.x, cell.y);
        return shellWarp != null ? point + shellWarp[cell.x, cell.y] : point;
    }

    private static Vector3[] SmoothedNormals(List<Vector3> vertices, List<int> triangles)
    {
        Vector3[] faceNormals = new Vector3[triangles.Count / 3];
        for (int t = 0; t < faceNormals.Length; t++)
        {
            Vector3 a = vertices[triangles[t * 3]];
            Vector3 b = vertices[triangles[t * 3 + 1]];
            Vector3 c = vertices[triangles[t * 3 + 2]];
            faceNormals[t] = Vector3.Cross(b - a, c - a);
        }

        Dictionary<Vector3Int, List<int>> shared = new Dictionary<Vector3Int, List<int>>();
        int[] faceOf = new int[vertices.Count];
        for (int i = 0; i < triangles.Count; i++)
        {
            int index = triangles[i];
            faceOf[index] = i / 3;
            Vector3 v = vertices[index];
            Vector3Int key = new Vector3Int(Mathf.RoundToInt(v.x * 50f), Mathf.RoundToInt(v.y * 50f), Mathf.RoundToInt(v.z * 50f));
            if (!shared.TryGetValue(key, out List<int> list))
            {
                list = new List<int>(6);
                shared[key] = list;
            }

            list.Add(index);
        }

        float limit = Mathf.Cos(SmoothAngle * Mathf.Deg2Rad);
        Vector3[] normals = new Vector3[vertices.Count];
        foreach (List<int> group in shared.Values)
        {
            foreach (int index in group)
            {
                Vector3 own = faceNormals[faceOf[index]].normalized;
                Vector3 sum = Vector3.zero;
                foreach (int other in group)
                {
                    Vector3 face = faceNormals[faceOf[other]];
                    if (Vector3.Dot(face.normalized, own) >= limit)
                    {
                        sum += face;
                    }
                }

                normals[index] = sum.sqrMagnitude > 0.0001f ? sum.normalized : own;
            }
        }

        return normals;
    }
}
