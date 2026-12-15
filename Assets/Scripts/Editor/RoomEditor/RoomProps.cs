using UnityEditor;
using UnityEngine;

public static class RoomProps
{
    private static Material Paint(string name, Color color, bool glow = false)
    {
        GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Material material = GreyboxMaterials.GetOrCreate(name, color, probe.GetComponent<Renderer>());
        Object.DestroyImmediate(probe);
        if (glow)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 2f);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
        }

        return material;
    }

    private static GameObject Piece(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject piece = GameObject.CreatePrimitive(type);
        piece.name = name;
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localScale = scale;
        piece.GetComponent<Renderer>().sharedMaterial = material;
        return piece;
    }

    public static GameObject Rock(Vector3 size)
    {
        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.name = "Rock";
        Object.DestroyImmediate(rock.GetComponent<BoxCollider>());
        rock.AddComponent<MeshCollider>();
        rock.transform.localScale = size;
        rock.GetComponent<Renderer>().sharedMaterial = Paint("Room_Rock", new Color(0.4f, 0.39f, 0.43f));
        RoomRock shape = rock.AddComponent<RoomRock>();
        shape.Shape = Random.Range(0, 1000);
        shape.Apply();
        return rock;
    }

    public static GameObject Crate()
    {
        GameObject root = new GameObject("Crate");
        Piece(PrimitiveType.Cube, "Crate", root.transform, new Vector3(0f, 0.5f, 0f), Vector3.one, Paint("Room_Wood", new Color(0.5f, 0.36f, 0.22f)));
        return root;
    }

    public static GameObject CrateStack()
    {
        GameObject root = new GameObject("Crate Stack");
        Material wood = Paint("Room_Wood", new Color(0.5f, 0.36f, 0.22f));
        Piece(PrimitiveType.Cube, "Crate", root.transform, new Vector3(-0.55f, 0.5f, 0f), Vector3.one, wood);
        Piece(PrimitiveType.Cube, "Crate", root.transform, new Vector3(0.55f, 0.45f, 0.1f), Vector3.one * 0.9f, wood);
        Piece(PrimitiveType.Cube, "Crate", root.transform, new Vector3(0f, 1.4f, 0.05f), Vector3.one * 0.85f, wood).transform.localRotation = Quaternion.Euler(0f, 12f, 0f);
        return root;
    }

    public static GameObject Barrel()
    {
        GameObject root = new GameObject("Barrel");
        Piece(PrimitiveType.Cylinder, "Barrel", root.transform, new Vector3(0f, 0.6f, 0f), new Vector3(0.8f, 0.6f, 0.8f), Paint("Room_Barrel", new Color(0.35f, 0.4f, 0.32f)));
        return root;
    }

    public static GameObject Shelf()
    {
        GameObject root = new GameObject("Shelf");
        Material wood = Paint("Room_Wood", new Color(0.5f, 0.36f, 0.22f));
        Piece(PrimitiveType.Cube, "Side", root.transform, new Vector3(-1f, 1f, 0f), new Vector3(0.08f, 2f, 0.5f), wood);
        Piece(PrimitiveType.Cube, "Side", root.transform, new Vector3(1f, 1f, 0f), new Vector3(0.08f, 2f, 0.5f), wood);
        for (int i = 0; i < 4; i++)
        {
            Piece(PrimitiveType.Cube, "Board", root.transform, new Vector3(0f, 0.15f + i * 0.6f, 0f), new Vector3(2f, 0.06f, 0.5f), wood);
        }

        return root;
    }

    public static GameObject Workbench()
    {
        GameObject root = new GameObject("Workbench");
        Material wood = Paint("Room_Wood", new Color(0.5f, 0.36f, 0.22f));
        Piece(PrimitiveType.Cube, "Top", root.transform, new Vector3(0f, 0.95f, 0f), new Vector3(2.2f, 0.12f, 0.9f), wood);
        foreach (Vector2 corner in new[] { new Vector2(-1f, -0.35f), new Vector2(1f, -0.35f), new Vector2(-1f, 0.35f), new Vector2(1f, 0.35f) })
        {
            Piece(PrimitiveType.Cube, "Leg", root.transform, new Vector3(corner.x, 0.45f, corner.y), new Vector3(0.1f, 0.9f, 0.1f), wood);
        }

        return root;
    }

    public static GameObject LampPost()
    {
        GameObject root = new GameObject("Lamp Post");
        Piece(PrimitiveType.Cube, "Post", root.transform, new Vector3(0f, 1.5f, 0f), new Vector3(0.15f, 3f, 0.15f), Paint("Room_Wood", new Color(0.5f, 0.36f, 0.22f)));
        GameObject bulb = Piece(PrimitiveType.Sphere, "Bulb", root.transform, new Vector3(0f, 3.1f, 0f), Vector3.one * 0.35f, Paint("Room_LampGlow", new Color(1f, 0.75f, 0.45f), true));
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        AddLight(bulb.transform, 10f);
        return root;
    }

    public static GameObject HangingLamp(float ceiling)
    {
        GameObject root = new GameObject("Hanging Lamp");
        float hang = Mathf.Max(2.6f, ceiling - 1.2f);
        GameObject chain = Piece(PrimitiveType.Cylinder, "Chain", root.transform, new Vector3(0f, (hang + ceiling + 1f) * 0.5f, 0f), new Vector3(0.05f, (ceiling + 1f - hang) * 0.5f, 0.05f), Paint("Room_Metal", new Color(0.2f, 0.2f, 0.22f)));
        Object.DestroyImmediate(chain.GetComponent<Collider>());
        GameObject bulb = Piece(PrimitiveType.Sphere, "Bulb", root.transform, new Vector3(0f, hang, 0f), new Vector3(0.5f, 0.3f, 0.5f), Paint("Room_LampGlow", new Color(1f, 0.75f, 0.45f), true));
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        AddLight(bulb.transform, 12f);
        return root;
    }

    public static GameObject Ladder(float height)
    {
        GameObject root = new GameObject("Ladder");
        root.AddComponent<global::Ladder>();
        Material wood = Paint("Room_LadderWood", new Color(0.55f, 0.42f, 0.26f));
        GameObject board = Piece(PrimitiveType.Cube, "Ladder", root.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(0.9f, height, 0.1f), wood);
        board.GetComponent<Renderer>().enabled = false;
        foreach (float side in new[] { -0.42f, 0.42f })
        {
            GameObject rail = Piece(PrimitiveType.Cube, "Rail", root.transform, new Vector3(side, height * 0.5f, -0.08f), new Vector3(0.09f, height, 0.09f), wood);
            Object.DestroyImmediate(rail.GetComponent<Collider>());
        }
        for (float y = 0.35f; y < height - 0.1f; y += 0.4f)
        {
            GameObject rung = Piece(PrimitiveType.Cube, "Rung", root.transform, new Vector3(0f, y, -0.08f), new Vector3(0.84f, 0.06f, 0.06f), wood);
            Object.DestroyImmediate(rung.GetComponent<Collider>());
        }

        return root;
    }

    private static void AddLight(Transform at, float range)
    {
        GameObject holder = new GameObject("Light");
        holder.transform.SetParent(at.parent, false);
        holder.transform.localPosition = at.localPosition + Vector3.down * 0.3f;
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.78f, 0.5f);
        light.range = range;
        light.intensity = 2.5f;
        light.shadows = LightShadows.None;
    }
}
