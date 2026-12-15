using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[InitializeOnLoad]
public static class HandRoomPreview
{
    private const float DoorHeight = 4.2f;

    private class Entry
    {
        public int Hash;
        public Mesh Mesh;
    }

    private static readonly Dictionary<HandRoom, Entry> cache = new Dictionary<HandRoom, Entry>();
    private static Material[] materials;

    static HandRoomPreview()
    {
        RenderPipelineManager.beginCameraRendering += Draw;
    }

    private static void Draw(ScriptableRenderContext context, Camera camera)
    {
        if (Application.isPlaying || (camera.cameraType != CameraType.SceneView && camera.cameraType != CameraType.Game))
        {
            return;
        }

        foreach (HandRoom room in Object.FindObjectsByType<HandRoom>(FindObjectsSortMode.None))
        {
            if (!room.isActiveAndEnabled)
            {
                continue;
            }

            Mesh mesh = MeshFor(room);
            if (mesh == null)
            {
                continue;
            }

            Material[] set = Materials();
            for (int i = 0; i < mesh.subMeshCount && i < set.Length; i++)
            {
                Graphics.DrawMesh(mesh, room.transform.localToWorldMatrix, set[i], 0, camera, i);
            }
        }
    }

    private static Material[] Materials()
    {
        if (materials != null && materials[0] != null)
        {
            return materials;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        Color[] colors =
        {
            new Color(0.45f, 0.43f, 0.47f),
            new Color(0.75f, 0.62f, 0.38f),
            new Color(0.32f, 0.45f, 0.6f),
            new Color(0.3f, 0.29f, 0.33f)
        };

        materials = new Material[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            materials[i] = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, color = colors[i] };
        }

        return materials;
    }

    private static int HashOf(HandRoomData data)
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + data.Ceiling.GetHashCode();
            foreach (Vector2 point in data.Outline)
            {
                hash = hash * 31 + point.GetHashCode();
            }

            foreach (HandRoomArea area in data.Areas)
            {
                hash = hash * 31 + (int)area.Kind;
                hash = hash * 31 + area.Height.GetHashCode();
                foreach (Vector2 point in area.Outline)
                {
                    hash = hash * 31 + point.GetHashCode();
                }
            }

            foreach (HandRoomDoor door in data.Doors)
            {
                hash = hash * 31 + door.Local.GetHashCode();
                hash = hash * 31 + door.Width.GetHashCode();
            }

            return hash;
        }
    }

    private static Mesh MeshFor(HandRoom room)
    {
        HandRoomData data = room.ToData();
        if (data.Outline.Count < 3)
        {
            return null;
        }

        int hash = HashOf(data);
        if (cache.TryGetValue(room, out Entry entry) && entry.Hash == hash && entry.Mesh != null)
        {
            return entry.Mesh;
        }

        if (entry == null)
        {
            entry = new Entry();
            cache[room] = entry;
        }

        if (entry.Mesh != null)
        {
            Object.DestroyImmediate(entry.Mesh);
        }

        entry.Hash = hash;
        entry.Mesh = Build(data);
        return entry.Mesh;
    }

    private class Builder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<int>[] Parts = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, int part)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(normal, facing) < 0f)
            {
                Vector3 held = b;
                b = d;
                d = held;
            }

            int start = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Vertices.Add(d);
            List<int> list = Parts[part];
            list.Add(start);
            list.Add(start + 1);
            list.Add(start + 2);
            list.Add(start);
            list.Add(start + 2);
            list.Add(start + 3);
        }
    }

    private static Mesh Build(HandRoomData data)
    {
        float span = Mathf.Max(data.Size.x, data.Size.y);
        float step = Mathf.Clamp(span / 110f, 0.25f, 0.6f);
        int columns = Mathf.CeilToInt((data.Size.x + 2f) / step) + 1;
        int rows = Mathf.CeilToInt((data.Size.y + 2f) / step) + 1;
        Vector2 origin = data.Min - Vector2.one;
        bool[,] open = new bool[columns, rows];
        float[,] floor = new float[columns, rows];
        float[,] ceiling = new float[columns, rows];
        for (int x = 0; x < columns; x++)
        {
            for (int z = 0; z < rows; z++)
            {
                Vector2 point = origin + new Vector2((x + 0.5f) * step, (z + 0.5f) * step);
                open[x, z] = data.Sample(point, out floor[x, z], out ceiling[x, z]);
            }
        }

        Builder builder = new Builder();
        for (int x = 0; x < columns; x++)
        {
            for (int z = 0; z < rows; z++)
            {
                if (!open[x, z])
                {
                    continue;
                }

                float y = floor[x, z];
                Vector2 low = origin + new Vector2(x * step, z * step);
                Vector2 high = low + new Vector2(step, step);
                int part = y > 0.01f ? 1 : y < -0.01f ? 2 : 0;
                builder.Quad(new Vector3(low.x, y, low.y), new Vector3(low.x, y, high.y), new Vector3(high.x, y, high.y), new Vector3(high.x, y, low.y), Vector3.up, part);
                Edge(builder, data, open, floor, ceiling, x, z, x + 1, z, origin, step, columns, rows);
                Edge(builder, data, open, floor, ceiling, x, z, x - 1, z, origin, step, columns, rows);
                Edge(builder, data, open, floor, ceiling, x, z, x, z + 1, origin, step, columns, rows);
                Edge(builder, data, open, floor, ceiling, x, z, x, z - 1, origin, step, columns, rows);
            }
        }

        Mesh mesh = new Mesh { name = "RoomPreview", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(builder.Vertices);
        mesh.subMeshCount = builder.Parts.Length;
        for (int i = 0; i < builder.Parts.Length; i++)
        {
            mesh.SetTriangles(builder.Parts[i], i);
        }

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void Edge(Builder builder, HandRoomData data, bool[,] open, float[,] floor, float[,] ceiling, int x, int z, int nx, int nz, Vector2 origin, float step, int columns, int rows)
    {
        bool inside = nx >= 0 && nz >= 0 && nx < columns && nz < rows && open[nx, nz];
        Vector2 center = origin + new Vector2((x + 0.5f) * step, (z + 0.5f) * step);
        Vector2 direction = new Vector2(nx - x, nz - z);
        Vector2 middle = center + direction * step * 0.5f;
        Vector2 across = new Vector2(-direction.y, direction.x) * step * 0.5f;
        Vector2 a = middle - across;
        Vector2 b = middle + across;
        Vector3 facing = new Vector3(-direction.x, 0f, -direction.y);
        float bottom = floor[x, z];
        float top;
        if (inside)
        {
            if (floor[nx, nz] <= bottom + 0.01f)
            {
                return;
            }

            top = floor[nx, nz];
        }
        else
        {
            top = ceiling[x, z];
            if (InDoorway(data, middle))
            {
                bottom = bottom + DoorHeight;
                if (bottom >= top)
                {
                    return;
                }
            }
        }

        builder.Quad(new Vector3(a.x, bottom, a.y), new Vector3(a.x, top, a.y), new Vector3(b.x, top, b.y), new Vector3(b.x, bottom, b.y), facing, 3);
    }

    private static bool InDoorway(HandRoomData data, Vector2 point)
    {
        foreach (HandRoomDoor door in data.Doors)
        {
            if ((point - door.Local).magnitude <= door.Width * 0.5f + 0.3f)
            {
                return true;
            }
        }

        return false;
    }
}
