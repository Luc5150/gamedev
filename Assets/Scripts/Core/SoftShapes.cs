using System.Collections.Generic;
using UnityEngine;

public static class SoftShapes
{
    private const int FaceSteps = 6;
    private const float MaxRound = 0.6f;
    private const float RoundShare = 0.32f;
    private const int RockVariants = 8;

    private static readonly Dictionary<Vector3Int, Mesh> boxes = new Dictionary<Vector3Int, Mesh>();
    private static Mesh[] rocks;
    private static Mesh cubeMesh;
    private static readonly string[] KeepSharp = { "Crystal", "Shard", "Gem", "Geode", "Text", "Label", "Screen", "Hud", "Laser", "Beam_Shaft", "Crate", "Strap" };
    private static readonly string[] RockWords = { "Boulder", "Rubble", "Stalag", "Stalactite", "RockColumn", "Needle", "Mound", "LooseRock" };

    private static Mesh CubeMesh()
    {
        if (cubeMesh == null)
        {
            GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeMesh = probe.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(probe);
        }

        return cubeMesh;
    }

    private static Mesh crystalMesh;

    public static Mesh CrystalMesh()
    {
        if (crystalMesh != null)
        {
            return crystalMesh;
        }

        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        Vector3[] ring = new Vector3[6];
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI / 3f;
            ring[i] = new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
        }

        Vector3 low = Vector3.up * -0.5f;
        Vector3 shoulder = Vector3.up * 0.18f;
        Vector3 tip = new Vector3(0.06f, 0.5f, -0.04f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 a = ring[i];
            Vector3 b = ring[(i + 1) % 6];
            AddFlat(vertices, triangles, a + low, b + shoulder * 1.08f, b + low);
            AddFlat(vertices, triangles, a + low, a + shoulder * (i % 2 == 0 ? 0.9f : 1.08f), b + shoulder * 1.08f);
            AddFlat(vertices, triangles, a + shoulder * (i % 2 == 0 ? 0.9f : 1.08f), tip, b + shoulder * 1.08f);
            AddFlat(vertices, triangles, low, b + low, a + low);
        }

        crystalMesh = new Mesh { name = "CrystalFacets" };
        crystalMesh.SetVertices(vertices);
        crystalMesh.SetTriangles(triangles, 0);
        crystalMesh.RecalculateNormals();
        crystalMesh.RecalculateBounds();
        return crystalMesh;
    }

    private static readonly Dictionary<int, Mesh> spires = new Dictionary<int, Mesh>();

    public static Mesh SpireMesh(bool pillar, int variant)
    {
        int key = variant * 2 + (pillar ? 1 : 0);
        if (spires.TryGetValue(key, out Mesh cached))
        {
            return cached;
        }

        const int Sides = 12;
        const int Rings = 10;
        System.Random random = new System.Random(key * 7919 + 17);
        float[] lumps = new float[Sides * (Rings + 1)];
        for (int i = 0; i < lumps.Length; i++)
        {
            lumps[i] = 0.82f + (float)random.NextDouble() * 0.36f;
        }

        float lean = ((float)random.NextDouble() - 0.5f) * 0.16f;
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        for (int ring = 0; ring <= Rings; ring++)
        {
            float t = ring / (float)Rings;
            float radius = pillar ? 0.5f * (0.62f + 0.38f * Mathf.Pow(Mathf.Abs(2f * t - 1f), 1.6f)) : 0.5f * Mathf.Pow(1f - t, 1.25f) * (t < 0.15f ? 1f + (0.15f - t) * 2.2f : 1f);
            radius = Mathf.Max(radius, pillar ? 0.2f : 0.015f);
            for (int side = 0; side < Sides; side++)
            {
                float angle = side * Mathf.PI * 2f / Sides;
                float bump = (lumps[ring * Sides + side] + lumps[ring * Sides + (side + 1) % Sides] + lumps[Mathf.Max(0, ring - 1) * Sides + side]) / 3f;
                float r = radius * bump;
                vertices.Add(new Vector3(Mathf.Cos(angle) * r + lean * t, t - 0.5f, Mathf.Sin(angle) * r + lean * t * 0.5f));
            }
        }

        for (int ring = 0; ring < Rings; ring++)
        {
            for (int side = 0; side < Sides; side++)
            {
                int a = ring * Sides + side;
                int b = ring * Sides + (side + 1) % Sides;
                int c = a + Sides;
                int d = b + Sides;
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(d);
            }
        }

        int top = vertices.Count;
        vertices.Add(new Vector3(lean, 0.5f + (pillar ? 0f : 0.02f), lean * 0.5f));
        for (int side = 0; side < Sides; side++)
        {
            triangles.Add(Rings * Sides + side);
            triangles.Add(top);
            triangles.Add(Rings * Sides + (side + 1) % Sides);
        }

        Mesh mesh = new Mesh { name = pillar ? "RockPillar" : "RockSpire" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        Vector2[] uvs = new Vector2[vertices.Count];
        for (int i = 0; i < uvs.Length; i++)
        {
            uvs[i] = new Vector2(Mathf.Atan2(vertices[i].z, vertices[i].x) * 0.6f, vertices[i].y * 2f);
        }

        mesh.uv = uvs;
        spires[key] = mesh;
        return mesh;
    }

    private static void AddFlat(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
    }

    private static readonly string[] KeepFlat = { "Bridge", "Plank", "Island", "Plug", "Ledge", "Mesa", "Band", "Deck", "Floor", "Step" };

    public static bool RockShaped(string name, bool rockMaterial)
    {
        return !HasWord(name, KeepFlat) && (rockMaterial || HasWord(name, RockWords));
    }

    public static void ApplyTo(GameObject block, bool rock, bool swapCollider)
    {
        if (block == null || !block.TryGetComponent(out MeshFilter filter) || filter.sharedMesh != CubeMesh() || HasWord(block.name, KeepSharp))
        {
            return;
        }

        if (!rock)
        {
            filter.sharedMesh = RoundedBox(block.transform.lossyScale);
            return;
        }

        Vector3 at = block.transform.position;
        Mesh mesh = Rock(Mathf.RoundToInt(at.x * 7.3f + at.y * 3.1f + at.z * 13.7f));
        filter.sharedMesh = mesh;
        if (swapCollider && block.GetComponentInParent<Rigidbody>() == null && block.TryGetComponent(out BoxCollider box) && !box.isTrigger)
        {
            Object.DestroyImmediate(box);
            MeshCollider hull = block.AddComponent<MeshCollider>();
            hull.sharedMesh = mesh;
            hull.convex = true;
        }
    }

    public static void Soften(Transform root, ICollection<Material> rockMaterials = null, bool swapRockColliders = false)
    {
        if (root == null)
        {
            return;
        }

        CubeMesh();

        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == cubeMesh && (filter.name == "Crystal" || filter.name == "Shard"))
            {
                filter.sharedMesh = CrystalMesh();
                continue;
            }

            if (filter.sharedMesh == cubeMesh && (filter.name == "RockSpire" || filter.name == "RockPillar"))
            {
                Vector3 at = filter.transform.position;
                Mesh spire = SpireMesh(filter.name == "RockPillar", Mathf.Abs(Mathf.RoundToInt(at.x * 7.3f + at.z * 13.7f)) % 6);
                filter.sharedMesh = spire;
                if (filter.TryGetComponent(out BoxCollider box) && !box.isTrigger)
                {
                    Object.DestroyImmediate(box);
                    MeshCollider hull = filter.gameObject.AddComponent<MeshCollider>();
                    hull.sharedMesh = spire;
                    hull.convex = true;
                }

                continue;
            }

            if (filter.sharedMesh != cubeMesh || HasWord(filter.name, KeepSharp))
            {
                continue;
            }

            Renderer renderer = filter.GetComponent<Renderer>();
            if (renderer == null || renderer.renderingLayerMask == Prims.ViewLayer)
            {
                continue;
            }

            Material material = renderer.sharedMaterial;
            if (material != null && HasWord(material.name, KeepSharp))
            {
                continue;
            }

            bool rock = RockShaped(filter.name, rockMaterials != null && material != null && rockMaterials.Contains(material));
            ApplyTo(filter.gameObject, rock, swapRockColliders);
        }
    }

    private static bool HasWord(string name, string[] words)
    {
        foreach (string word in words)
        {
            if (name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    public static Mesh RoundedBox(Vector3 scale)
    {
        Vector3 size = new Vector3(Mathf.Max(0.001f, Mathf.Abs(scale.x)), Mathf.Max(0.001f, Mathf.Abs(scale.y)), Mathf.Max(0.001f, Mathf.Abs(scale.z)));
        float smallest = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
        float round = Mathf.Min(MaxRound, smallest * RoundShare);
        Vector3 radius = new Vector3(Mathf.Min(0.5f, round / size.x), Mathf.Min(0.5f, round / size.y), Mathf.Min(0.5f, round / size.z));
        Vector3Int key = new Vector3Int(Mathf.RoundToInt(radius.x * 40f), Mathf.RoundToInt(radius.y * 40f), Mathf.RoundToInt(radius.z * 40f));
        Vector3Int ratioKey = new Vector3Int(key.x * 10000 + Mathf.RoundToInt(Mathf.Log(size.x / smallest + 1f) * 8f), key.y * 10000 + Mathf.RoundToInt(Mathf.Log(size.y / smallest + 1f) * 8f), key.z * 10000 + Mathf.RoundToInt(Mathf.Log(size.z / smallest + 1f) * 8f));
        if (boxes.TryGetValue(ratioKey, out Mesh cached) && cached != null)
        {
            return cached;
        }

        Vector3 snapped = new Vector3(key.x / 40f, key.y / 40f, key.z / 40f);
        Vector3 normalScale = new Vector3(size.x / smallest, size.y / smallest, size.z / smallest);
        Mesh mesh = BuildRoundedBox(snapped, normalScale);
        boxes[ratioKey] = mesh;
        return mesh;
    }

    private static Mesh BuildRoundedBox(Vector3 radius, Vector3 normalScale)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        Vector3 inner = new Vector3(0.5f - radius.x, 0.5f - radius.y, 0.5f - radius.z);
        Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 face in faces)
        {
            Vector3 axisA = face.x != 0f ? Vector3.forward : Vector3.right;
            Vector3 axisB = Vector3.Cross(face, axisA);
            int start = vertices.Count;
            for (int i = 0; i <= FaceSteps; i++)
            {
                for (int j = 0; j <= FaceSteps; j++)
                {
                    float u = i / (float)FaceSteps - 0.5f;
                    float v = j / (float)FaceSteps - 0.5f;
                    Vector3 surface = face * 0.5f + axisA * u + axisB * v;
                    Vector3 core = new Vector3(Mathf.Clamp(surface.x, -inner.x, inner.x), Mathf.Clamp(surface.y, -inner.y, inner.y), Mathf.Clamp(surface.z, -inner.z, inner.z));
                    Vector3 offset = surface - core;
                    Vector3 direction = new Vector3(radius.x > 0.0001f ? offset.x / radius.x : 0f, radius.y > 0.0001f ? offset.y / radius.y : 0f, radius.z > 0.0001f ? offset.z / radius.z : 0f);
                    if (direction.sqrMagnitude < 0.0001f)
                    {
                        direction = face;
                    }

                    direction.Normalize();
                    vertices.Add(core + Vector3.Scale(direction, radius));
                    normals.Add(Vector3.Scale(direction, normalScale).normalized);
                    uvs.Add(new Vector2(u + 0.5f, v + 0.5f));
                }
            }

            for (int i = 0; i < FaceSteps; i++)
            {
                for (int j = 0; j < FaceSteps; j++)
                {
                    int a = start + i * (FaceSteps + 1) + j;
                    int b = a + 1;
                    int c = a + FaceSteps + 1;
                    int d = c + 1;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(d);
                    triangles.Add(a);
                    triangles.Add(d);
                    triangles.Add(c);
                }
            }
        }

        Mesh mesh = new Mesh { name = "SoftBox" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        FixWinding(mesh);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void FixWinding(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        int[] triangles = mesh.triangles;
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector3 a = vertices[triangles[t]];
            Vector3 b = vertices[triangles[t + 1]];
            Vector3 c = vertices[triangles[t + 2]];
            Vector3 face = Vector3.Cross(b - a, c - a);
            Vector3 wanted = normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]];
            if (Vector3.Dot(face, wanted) < 0f)
            {
                int swap = triangles[t + 1];
                triangles[t + 1] = triangles[t + 2];
                triangles[t + 2] = swap;
            }
        }

        mesh.triangles = triangles;
    }

    public static Mesh Rock(int seed)
    {
        if (rocks == null)
        {
            rocks = new Mesh[RockVariants];
            for (int i = 0; i < RockVariants; i++)
            {
                rocks[i] = BuildRock(i * 7919 + 13);
            }
        }

        return rocks[Mathf.Abs(seed) % RockVariants];
    }

    private static Mesh BuildRock(int seed)
    {
        System.Random random = new System.Random(seed);
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        List<Vector3> vertices = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        for (int i = 0; i < vertices.Count; i++)
        {
            vertices[i] = vertices[i].normalized;
        }

        List<int> triangles = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        for (int level = 0; level < 2; level++)
        {
            Dictionary<long, int> middles = new Dictionary<long, int>();
            List<int> next = new List<int>();
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];
                int ab = Middle(a, b, vertices, middles);
                int bc = Middle(b, c, vertices, middles);
                int ca = Middle(c, a, vertices, middles);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }

            triangles = next;
        }

        Vector3[] bumps = new Vector3[5];
        float[] strength = new float[5];
        for (int i = 0; i < bumps.Length; i++)
        {
            bumps[i] = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f).normalized;
            strength[i] = 0.06f + (float)random.NextDouble() * 0.12f;
        }

        float flatten = 0.78f + (float)random.NextDouble() * 0.2f;
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 direction = vertices[i];
            float radius = 1f;
            for (int b = 0; b < bumps.Length; b++)
            {
                radius += strength[b] * (Vector3.Dot(direction, bumps[b]) * 2f - 1f) * 0.5f;
            }

            radius += ((float)random.NextDouble() - 0.5f) * 0.05f;
            Vector3 point = direction * radius * 0.5f;
            point.y *= flatten;
            if (point.y < -0.38f)
            {
                point.y = -0.38f - (point.y + 0.38f) * 0.3f;
            }

            vertices[i] = point;
        }

        List<Vector2> uvs = new List<Vector2>(vertices.Count);
        foreach (Vector3 point in vertices)
        {
            uvs.Add(new Vector2(Mathf.Atan2(point.z, point.x) / Mathf.PI + 1f, point.y + 0.5f));
        }

        Mesh mesh = new Mesh { name = "SoftRock" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static int Middle(int a, int b, List<Vector3> vertices, Dictionary<long, int> cache)
    {
        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        if (cache.TryGetValue(key, out int index))
        {
            return index;
        }

        vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
        index = vertices.Count - 1;
        cache[key] = index;
        return index;
    }
}
