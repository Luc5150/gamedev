using System.Collections.Generic;
using UnityEngine;

public partial class FacilityGenerator
{
    private const float RimWarpLimit = 0.7f;
    private const float StepWarpLimit = 0.42f;
    private const int StepWarpPasses = 4;
    private const float SmoothAngle = 55f;
    private const int FieldReach = 3;
    private const float CoveFloorBand = 1.3f;
    private const float CoveCeilingBand = 3.2f;
    private const float CoveMeetHeight = 3.5f;
    private const float StepHeight = 0.9f;

    private Vector2[,] shellWarp;
    private float[,] wallField;
    private Vector2[,] wallGradient;
    private float[,] meshFloor;
    private float[,] meshCeiling;

    private void ComputeShellWarp()
    {
        CavernLayout layout = Layout;
        int columns = layout.Columns;
        int rows = layout.Rows;
        shellWarp = new Vector2[columns, rows];
        BuildWallField();
        BuildCove();

        for (int x = 1; x < columns - 1; x++)
        {
            for (int z = 1; z < rows - 1; z++)
            {
                if (layout.Open[x, z] || !TouchesOpen(x, z))
                {
                    continue;
                }

                Vector2 gradient = wallGradient[x, z];
                float field = wallField[x, z];
                if (gradient.sqrMagnitude < 0.0001f || field >= 0f)
                {
                    continue;
                }

                shellWarp[x, z] = Vector2.ClampMagnitude(gradient * -field, RimWarpLimit);
            }
        }

        SmoothSteps();
    }

    private bool TouchesOpen(int x, int z)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                if (Layout.Open[x + dx, z + dz])
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void BuildWallField()
    {
        CavernLayout layout = Layout;
        int columns = layout.Columns;
        int rows = layout.Rows;
        float[,] raw = new float[columns, rows];
        float far = FieldReach * CavernLayout.Step;
        for (int x = 0; x < columns; x++)
        {
            for (int z = 0; z < rows; z++)
            {
                bool open = layout.Open[x, z];
                float best = far + CavernLayout.Step * 0.5f;
                for (int dx = -FieldReach; dx <= FieldReach; dx++)
                {
                    for (int dz = -FieldReach; dz <= FieldReach; dz++)
                    {
                        int nx = x + dx;
                        int nz = z + dz;
                        if (nx < 0 || nz < 0 || nx >= columns || nz >= rows || layout.Open[nx, nz] == open)
                        {
                            continue;
                        }

                        best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz) * CavernLayout.Step);
                    }
                }

                float distance = best - CavernLayout.Step * 0.5f;
                raw[x, z] = open ? distance : -distance;
            }
        }

        for (int pass = 0; pass < 2; pass++)
        {
            raw = BlurField(raw, true);
            raw = BlurField(raw, false);
        }

        wallField = raw;
        wallGradient = new Vector2[columns, rows];
        for (int x = 1; x < columns - 1; x++)
        {
            for (int z = 1; z < rows - 1; z++)
            {
                Vector2 gradient = new Vector2(raw[x + 1, z] - raw[x - 1, z], raw[x, z + 1] - raw[x, z - 1]);
                wallGradient[x, z] = gradient.sqrMagnitude > 0.000001f ? gradient.normalized : Vector2.zero;
            }
        }
    }

    private static float[,] BlurField(float[,] source, bool alongX)
    {
        int columns = source.GetLength(0);
        int rows = source.GetLength(1);
        float[,] result = new float[columns, rows];
        for (int x = 0; x < columns; x++)
        {
            for (int z = 0; z < rows; z++)
            {
                int ax = alongX ? Mathf.Max(0, x - 1) : x;
                int bx = alongX ? Mathf.Min(columns - 1, x + 1) : x;
                int az = alongX ? z : Mathf.Max(0, z - 1);
                int bz = alongX ? z : Mathf.Min(rows - 1, z + 1);
                result[x, z] = (source[ax, az] + source[x, z] * 2f + source[bx, bz]) * 0.25f;
            }
        }

        return result;
    }

    private float RailDistance(Vector2 point)
    {
        float best = float.MaxValue;
        foreach (List<CavernTunnel> group in new[] { Layout.RailLegs, Layout.CrossLegs })
        {
            foreach (CavernTunnel leg in group)
            {
                best = Mathf.Min(best, leg.DistanceTo(point, out _));
            }
        }

        return best;
    }

    private float CoveMeet(int x, int z)
    {
        float floor = Layout.Floor[x, z];
        float height = Layout.Ceiling[x, z] - floor;
        return floor + Mathf.Min(height * 0.45f, CoveMeetHeight);
    }

    private void BuildCove()
    {
        CavernLayout layout = Layout;
        int columns = layout.Columns;
        int rows = layout.Rows;
        meshFloor = (float[,])layout.Floor.Clone();
        meshCeiling = (float[,])layout.Ceiling.Clone();
        float railKeep = CavernLayout.RailWidth * 0.5f - 0.4f;
        for (int x = 1; x < columns - 1; x++)
        {
            for (int z = 1; z < rows - 1; z++)
            {
                if (!layout.Open[x, z] || layout.Sky[x, z])
                {
                    continue;
                }

                float field = wallField[x, z];
                if (field >= CoveCeilingBand)
                {
                    continue;
                }

                if (RailDistance(CavernLayout.VertexPoint(x, z)) < railKeep)
                {
                    continue;
                }

                float floor = layout.Floor[x, z];
                float ceiling = layout.Ceiling[x, z];
                float height = ceiling - floor;
                float meet = CoveMeet(x, z);
                float t = Mathf.Clamp01(1f - field / CoveFloorBand);
                float u = Mathf.Clamp01(1f - field / CoveCeilingBand);
                float newFloor = floor + (meet - floor) * t * t;
                float newCeiling = ceiling - (ceiling - meet) * Mathf.Pow(u, 1.5f);
                newCeiling = Mathf.Max(newCeiling, newFloor + Mathf.Min(height - 0.2f, 3f));
                meshFloor[x, z] = newFloor;
                meshCeiling[x, z] = Mathf.Min(newCeiling, ceiling);
            }
        }

        for (int x = 1; x < columns - 1; x++)
        {
            for (int z = 1; z < rows - 1; z++)
            {
                if (layout.Open[x, z])
                {
                    continue;
                }

                float sum = 0f;
                int count = 0;
                float highest = float.MinValue;
                bool sky = false;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int nx = x + dx;
                        int nz = z + dz;
                        if (!layout.Open[nx, nz])
                        {
                            continue;
                        }

                        sky |= layout.Sky[nx, nz];
                        sum += CoveMeet(nx, nz);
                        highest = Mathf.Max(highest, meshFloor[nx, nz]);
                        count++;
                    }
                }

                if (count == 0 || sky)
                {
                    continue;
                }

                float rim = Mathf.Max(sum / count, highest + 0.3f);
                meshFloor[x, z] = rim;
                meshCeiling[x, z] = rim;
            }
        }
    }

    private void SmoothSteps()
    {
        CavernLayout layout = Layout;
        int columns = layout.Columns;
        int rows = layout.Rows;
        sbyte[,] side = new sbyte[columns, rows];
        for (int x = 1; x < columns - 1; x++)
        {
            for (int z = 1; z < rows - 1; z++)
            {
                if (!layout.Open[x, z] || TouchesClosed(x, z))
                {
                    continue;
                }

                bool higher = false;
                bool lower = false;
                float own = layout.Floor[x, z];
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        float other = layout.Floor[x + dx, z + dz];
                        higher |= other < own - StepHeight;
                        lower |= other > own + StepHeight;
                    }
                }

                side[x, z] = higher && !lower ? (sbyte)1 : lower && !higher ? (sbyte)-1 : (sbyte)0;
            }
        }

        Vector2[,] next = new Vector2[columns, rows];
        for (int pass = 0; pass < StepWarpPasses; pass++)
        {
            for (int x = 1; x < columns - 1; x++)
            {
                for (int z = 1; z < rows - 1; z++)
                {
                    next[x, z] = shellWarp[x, z];
                    sbyte own = side[x, z];
                    if (own == 0)
                    {
                        continue;
                    }

                    Vector2 sum = Vector2.zero;
                    int count = 0;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if ((dx == 0 && dz == 0) || side[x + dx, z + dz] != own)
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

                    Vector2 point = CavernLayout.VertexPoint(x, z);
                    Vector2 target = Vector2.Lerp(point + shellWarp[x, z], sum / count, 0.5f) - point;
                    next[x, z] = Vector2.ClampMagnitude(target, StepWarpLimit);
                }
            }

            Vector2[,] swap = shellWarp;
            shellWarp = next;
            next = swap;
        }
    }

    private bool TouchesClosed(int x, int z)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!Layout.Open[x + dx, z + dz])
                {
                    return true;
                }
            }
        }

        return false;
    }

    private float SampleWallField(Vector2 point, out Vector2 gradient)
    {
        gradient = Vector2.zero;
        if (wallField == null)
        {
            return float.MaxValue;
        }

        float gx = point.x / CavernLayout.Step;
        float gz = point.y / CavernLayout.Step;
        int x = Mathf.FloorToInt(gx);
        int z = Mathf.FloorToInt(gz);
        if (x < 1 || z < 1 || x >= Layout.Columns - 2 || z >= Layout.Rows - 2)
        {
            return float.MaxValue;
        }

        float fx = gx - x;
        float fz = gz - z;
        float a = Mathf.Lerp(wallField[x, z], wallField[x + 1, z], fx);
        float b = Mathf.Lerp(wallField[x, z + 1], wallField[x + 1, z + 1], fx);
        Vector2 ga = Vector2.Lerp(wallGradient[x, z], wallGradient[x + 1, z], fx);
        Vector2 gb = Vector2.Lerp(wallGradient[x, z + 1], wallGradient[x + 1, z + 1], fx);
        Vector2 g = Vector2.Lerp(ga, gb, fz);
        gradient = g.sqrMagnitude > 0.0001f ? g.normalized : Vector2.zero;
        return Mathf.Lerp(a, b, fz);
    }

    private Vector2 WarpedPoint(Vector2Int cell)
    {
        Vector2 point = CavernLayout.VertexPoint(cell.x, cell.y);
        return shellWarp != null ? point + shellWarp[cell.x, cell.y] : point;
    }

    private float MeshFloorAt(Vector2Int cell)
    {
        return meshFloor != null ? meshFloor[cell.x, cell.y] : Layout.Floor[cell.x, cell.y];
    }

    private float MeshCeilingAt(Vector2Int cell)
    {
        return meshCeiling != null ? meshCeiling[cell.x, cell.y] : Layout.Ceiling[cell.x, cell.y];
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
