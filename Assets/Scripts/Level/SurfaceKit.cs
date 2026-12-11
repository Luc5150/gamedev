using System.Collections.Generic;
using UnityEngine;

public static class SurfaceKit
{
    public const string CaveFloor = "CaveFloorRock";
    public const string CaveWall = "CaveWallRock";
    public const string HullPanel = "HullPanel";
    public const string TreadPlate = "TreadPlate";

    private const float TintLift = 1.55f;

    private static readonly Dictionary<string, Material> sources = new Dictionary<string, Material>();
    private static readonly Dictionary<string, Material> tinted = new Dictionary<string, Material>();

    public static Material Source(string surface)
    {
        if (!sources.TryGetValue(surface, out Material material) || material == null)
        {
            material = Resources.Load<Material>("Surfaces/" + surface);
            sources[surface] = material;
        }

        return material;
    }

    public static Color Lift(Color color)
    {
        return new Color(Mathf.Min(1f, color.r * TintLift), Mathf.Min(1f, color.g * TintLift), Mathf.Min(1f, color.b * TintLift), 1f);
    }

    public static Material Tinted(string surface, Color color, string name, Material fallback)
    {
        string key = surface + "/" + name;
        if (tinted.TryGetValue(key, out Material cached) && cached != null)
        {
            return cached;
        }

        Material source = Source(surface);
        Material material;
        if (source != null)
        {
            material = new Material(source);
            material.color = Lift(color);
        }
        else if (fallback != null)
        {
            material = new Material(fallback);
            color.a = 1f;
            material.color = color;
        }
        else
        {
            return null;
        }

        material.name = name;
        tinted[key] = material;
        return material;
    }

    public static bool IsTextured(Material material)
    {
        return material != null && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") != null;
    }

    public static Vector2 Planar(Vector3 point, Vector3 normal)
    {
        float ax = Mathf.Abs(normal.x);
        float ay = Mathf.Abs(normal.y);
        float az = Mathf.Abs(normal.z);
        if (ay >= ax && ay >= az)
        {
            return new Vector2(point.x, point.z);
        }

        if (ax >= az)
        {
            return new Vector2(point.z, point.y);
        }

        return new Vector2(point.x, point.y);
    }

    public static void AddPlanarUVs(Mesh mesh, List<Vector3> vertices, List<int> triangles)
    {
        Vector2[] uvs = new Vector2[vertices.Count];
        for (int i = 0; i + 2 < triangles.Count; i += 3)
        {
            int ia = triangles[i];
            int ib = triangles[i + 1];
            int ic = triangles[i + 2];
            Vector3 normal = Vector3.Cross(vertices[ib] - vertices[ia], vertices[ic] - vertices[ia]);
            uvs[ia] = Planar(vertices[ia], normal);
            uvs[ib] = Planar(vertices[ib], normal);
            uvs[ic] = Planar(vertices[ic], normal);
        }

        mesh.uv = uvs;
        mesh.RecalculateTangents();
    }

    public static void FitCube(GameObject block)
    {
        if (block == null)
        {
            return;
        }

        MeshFilter filter = block.GetComponent<MeshFilter>();
        Renderer renderer = block.GetComponent<Renderer>();
        if (filter == null || renderer == null || filter.sharedMesh == null || !IsTextured(renderer.sharedMaterial))
        {
            return;
        }

        Transform frame = block.transform;
        Mesh source = filter.sharedMesh;
        Vector3[] vertices = source.vertices;
        Vector3[] normals = source.normals;
        Vector2[] uvs = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            uvs[i] = Planar(frame.TransformPoint(vertices[i]), frame.TransformDirection(normals[i]));
        }

        Mesh mesh = Object.Instantiate(source);
        mesh.name = source.name + "_Surface";
        mesh.uv = uvs;
        mesh.RecalculateTangents();
        filter.sharedMesh = mesh;
        block.AddComponent<MeshCleanup>().Track(mesh);
    }
}
