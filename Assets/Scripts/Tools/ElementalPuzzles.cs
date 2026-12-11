using System.Collections.Generic;
using UnityEngine;

public static class ElementalPuzzles
{
    public const float VaultHalf = 2.5f;
    public const float VaultHeight = 3f;
    public const float VaultWall = 0.4f;
    public const float DoorHalfWidth = 1f;
    public const float DoorHeight = 2.4f;
    public const float WaterHalf = 4.5f;
    public const float IslandHalf = 1.5f;

    private static readonly List<ElementTarget> targets = new List<ElementTarget>();
    private static readonly List<ElementLoot> loot = new List<ElementLoot>();
    private static Material template;
    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    public static IReadOnlyList<ElementTarget> Targets => targets;

    public static void SetTemplate(Material wallMaterial)
    {
        if (wallMaterial != null)
        {
            template = wallMaterial;
        }
    }

    public static void Build(int seed, Transform parent, List<Pose> spots, Material wallMaterial)
    {
        Clear();
        if (spots == null || spots.Count == 0 || parent == null)
        {
            return;
        }

        template = wallMaterial;
        System.Random random = new System.Random(seed ^ 0x2545F491);
        List<int> order = new List<int>();
        for (int i = 0; i < spots.Count; i++)
        {
            order.Add(i);
        }

        for (int i = order.Count - 1; i > 0; i--)
        {
            int swap = random.Next(i + 1);
            int temporary = order[i];
            order[i] = order[swap];
            order[swap] = temporary;
        }

        Element[][] pairs =
        {
            new[] { Element.Heat, Element.Shock },
            new[] { Element.Cold, Element.Shock },
            new[] { Element.Cold, Element.Heat }
        };
        Element[] comboPair = pairs[random.Next(pairs.Length)];

        Transform root = new GameObject("ElementalPuzzles").transform;
        root.SetParent(parent, false);

        int count = Mathf.Min(4, order.Count);
        for (int i = 0; i < count; i++)
        {
            Pose spot = spots[order[i]];
            switch (i)
            {
                case 0:
                    BuildWater(root, spot);
                    break;
                case 1:
                    BuildHeatVault(root, spot);
                    break;
                case 2:
                    BuildShockVault(root, spot);
                    break;
                default:
                    BuildComboVault(root, spot, comboPair[0], comboPair[1]);
                    break;
            }
        }

        Debug.Log("Element puzzles placed: " + count + " (combo vault needs " + Elements.NameOf(comboPair[0]) + " + " + Elements.NameOf(comboPair[1]) + ").");
    }

    public static void Clear()
    {
        targets.Clear();
        loot.Clear();
    }

    public static ElementTarget TargetContaining(Vector3 point)
    {
        foreach (ElementTarget target in targets)
        {
            if (target != null && target.Contains(point))
            {
                return target;
            }
        }

        return null;
    }

    public static void ReportState(int index, int state)
    {
        if (!Net.IsServer)
        {
            return;
        }

        if (ElementalNet.Instance != null && ElementalNet.Instance.IsSpawned)
        {
            ElementalNet.Instance.SendState(index, state);
        }
        else
        {
            ApplyState(index, state);
        }
    }

    public static void ApplyState(int index, int state)
    {
        if (index >= 0 && index < targets.Count && targets[index] != null)
        {
            targets[index].ApplyState(state);
        }
    }

    public static void ReportLoot(int index, int points)
    {
        if (!Net.IsServer)
        {
            return;
        }

        if (MissionState.Instance != null)
        {
            MissionState.Instance.AddScore(points);
        }

        if (ElementalNet.Instance != null && ElementalNet.Instance.IsSpawned)
        {
            ElementalNet.Instance.SendLootTaken(index);
        }
        else
        {
            RemoveLoot(index);
        }
    }

    public static void RemoveLoot(int index)
    {
        if (index >= 0 && index < loot.Count && loot[index] != null)
        {
            Object.Destroy(loot[index].gameObject);
            loot[index] = null;
        }
    }

    private static T Register<T>(T target) where T : ElementTarget
    {
        target.Index = targets.Count;
        targets.Add(target);
        return target;
    }

    private static void AddLoot(Transform parent, Vector3 localPosition, int points, Color color, float size)
    {
        GameObject item = new GameObject("ElementLoot_" + loot.Count);
        item.transform.SetParent(parent, false);
        item.transform.localPosition = localPosition;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        RemoveCollider(visual);
        visual.transform.SetParent(item.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        visual.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        visual.transform.localScale = Vector3.one * size;
        visual.GetComponent<Renderer>().sharedMaterial = Tinted(color, "LootGold" + points);

        ElementLoot pickup = item.AddComponent<ElementLoot>();
        pickup.Configure(loot.Count, points, visual.transform);
        loot.Add(pickup);
    }

    private static void BuildWater(Transform root, Pose spot)
    {
        Transform pool = MakeRoot(root, "FrozenPathPool", spot);

        GameObject water = Block(pool, "Water", new Vector3(0f, 0.135f, 0f), new Vector3(WaterHalf * 2f, 0.25f, WaterHalf * 2f), Tinted(new Color(0.1f, 0.35f, 0.85f), "ElementWater"));
        RemoveCollider(water);

        Block(pool, "Island", new Vector3(0f, 0.18f, 0f), new Vector3(IslandHalf * 2f, 0.36f, IslandHalf * 2f), Tinted(new Color(0.35f, 0.33f, 0.3f), "ElementIsland"));

        GameObject ice = Block(pool, "Ice", new Vector3(0f, 0.155f, 0f), new Vector3(WaterHalf * 2f, 0.29f, WaterHalf * 2f), Tinted(new Color(0.85f, 0.95f, 1f), "ElementIce"));
        ice.SetActive(false);

        FreezableWater target = Register(pool.gameObject.AddComponent<FreezableWater>());
        target.Configure(water.GetComponent<Renderer>(), ice, WaterHalf, IslandHalf);

        AddLoot(pool, new Vector3(0f, 0.36f, 0f), 4, new Color(1f, 0.8f, 0.15f), 0.45f);
    }

    private static void BuildHeatVault(Transform root, Pose spot)
    {
        Transform vault = MakeRoot(root, "HeatVault", spot);
        BuildVaultShell(vault, SurfaceKit.Tinted(SurfaceKit.HullPanel, new Color(0.42f, 0.4f, 0.38f), "VaultWall", Tinted(new Color(0.42f, 0.4f, 0.38f), "VaultWall")));

        Transform door = new GameObject("MeltDoor").transform;
        door.SetParent(vault, false);
        door.localPosition = new Vector3(0f, 0f, VaultHalf - VaultWall * 0.5f);
        GameObject slab = Block(door, "Slab", new Vector3(0f, DoorHeight * 0.5f, 0f), new Vector3(DoorHalfWidth * 2f, DoorHeight, VaultWall - 0.1f), Tinted(new Color(0.45f, 0.2f, 0.08f), "MeltDoor"));
        MeltableDoor target = Register(door.gameObject.AddComponent<MeltableDoor>());
        target.Configure(slab);

        AddLoot(vault, new Vector3(0f, 0f, -0.8f), 3, new Color(1f, 0.8f, 0.15f), 0.45f);
    }

    private static void BuildShockVault(Transform root, Pose spot)
    {
        Transform vault = MakeRoot(root, "ShockVault", spot);
        BuildVaultShell(vault, SurfaceKit.Tinted(SurfaceKit.HullPanel, new Color(0.42f, 0.4f, 0.38f), "VaultWall", Tinted(new Color(0.42f, 0.4f, 0.38f), "VaultWall")));

        float front = VaultHalf - VaultWall * 0.5f;
        GameObject gate = Block(vault, "PowerGate", new Vector3(0f, DoorHeight * 0.5f, front), new Vector3(DoorHalfWidth * 2f, DoorHeight, 0.12f), Tinted(Elements.ColorOf(Element.Shock), "PowerGate"));

        Transform switchRoot = new GameObject("ShockSwitch").transform;
        switchRoot.SetParent(vault, false);
        switchRoot.localPosition = new Vector3(1.75f, 0f, VaultHalf);
        Block(switchRoot, "SwitchBox", new Vector3(0f, 1.4f, 0.145f), new Vector3(0.6f, 0.8f, 0.28f), Tinted(new Color(0.2f, 0.2f, 0.24f), "SwitchBox"));
        GameObject lamp = Block(switchRoot, "SwitchLamp", new Vector3(0f, 1.95f, 0.11f), new Vector3(0.3f, 0.14f, 0.2f), Tinted(new Color(0.9f, 0.15f, 0.1f), "SwitchLamp"));
        RemoveCollider(lamp);

        ShockSwitch target = Register(switchRoot.gameObject.AddComponent<ShockSwitch>());
        target.Configure(gate, lamp.GetComponent<Renderer>());

        AddLoot(vault, new Vector3(0f, 0f, -0.8f), 3, new Color(1f, 0.8f, 0.15f), 0.45f);
    }

    private static void BuildComboVault(Transform root, Pose spot, Element first, Element second)
    {
        Transform vault = MakeRoot(root, "ComboVault", spot);
        BuildVaultShell(vault, SurfaceKit.Tinted(SurfaceKit.HullPanel, new Color(0.25f, 0.22f, 0.32f), "ComboVaultWall", Tinted(new Color(0.25f, 0.22f, 0.32f), "ComboVaultWall")));

        Transform door = new GameObject("ComboDoor").transform;
        door.SetParent(vault, false);
        door.localPosition = new Vector3(0f, 0f, VaultHalf - VaultWall * 0.5f);
        GameObject slab = Block(door, "Slab", new Vector3(0f, DoorHeight * 0.5f, 0f), new Vector3(DoorHalfWidth * 2f, DoorHeight, VaultWall - 0.1f), Tinted(new Color(0.18f, 0.18f, 0.22f), "ComboDoor"));

        float lampZ = (VaultWall - 0.1f) * 0.5f;
        GameObject lampA = Block(slab.transform.parent, "LampA", new Vector3(-0.45f, 1.75f, lampZ), new Vector3(0.45f, 0.45f, 0.08f), Tinted(Dim(Elements.ColorOf(first)), "ComboLampOff" + first));
        GameObject lampB = Block(slab.transform.parent, "LampB", new Vector3(0.45f, 1.75f, lampZ), new Vector3(0.45f, 0.45f, 0.08f), Tinted(Dim(Elements.ColorOf(second)), "ComboLampOff" + second));

        ComboLock target = Register(door.gameObject.AddComponent<ComboLock>());
        target.Configure(first, second, slab, lampA.GetComponent<Renderer>(), lampB.GetComponent<Renderer>());

        AddLoot(vault, new Vector3(0f, 0f, -0.8f), 10, new Color(1f, 0.55f, 1f), 0.6f);
    }

    private static void BuildVaultShell(Transform vault, Material wall)
    {
        float inner = VaultHalf - VaultWall;
        float edge = VaultHalf - VaultWall * 0.5f;
        float sideWidth = VaultHalf - DoorHalfWidth;
        Block(vault, "BackWall", new Vector3(0f, VaultHeight * 0.5f, -edge), new Vector3(VaultHalf * 2f, VaultHeight, VaultWall), wall);
        Block(vault, "LeftWall", new Vector3(-edge, VaultHeight * 0.5f, 0f), new Vector3(VaultWall, VaultHeight, inner * 2f), wall);
        Block(vault, "RightWall", new Vector3(edge, VaultHeight * 0.5f, 0f), new Vector3(VaultWall, VaultHeight, inner * 2f), wall);
        Block(vault, "FrontWall", new Vector3(-(DoorHalfWidth + sideWidth * 0.5f), VaultHeight * 0.5f, edge), new Vector3(sideWidth, VaultHeight, VaultWall), wall);
        Block(vault, "FrontWall", new Vector3(DoorHalfWidth + sideWidth * 0.5f, VaultHeight * 0.5f, edge), new Vector3(sideWidth, VaultHeight, VaultWall), wall);
        Block(vault, "Lintel", new Vector3(0f, (VaultHeight + DoorHeight) * 0.5f, edge), new Vector3(DoorHalfWidth * 2f, VaultHeight - DoorHeight, VaultWall), wall);
        Block(vault, "Roof", new Vector3(0f, VaultHeight + 0.15f, 0f), new Vector3(VaultHalf * 2f, 0.3f, VaultHalf * 2f), wall);
    }

    private static void RemoveCollider(GameObject block)
    {
        Collider collider = block.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
            Object.Destroy(collider);
        }
    }

    private static Transform MakeRoot(Transform root, string name, Pose spot)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(root, false);
        child.SetPositionAndRotation(spot.position, spot.rotation);
        return child;
    }

    private static GameObject Block(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = localPosition;
        block.transform.localRotation = Quaternion.identity;
        block.transform.localScale = scale;
        if (material != null)
        {
            block.GetComponent<Renderer>().sharedMaterial = material;
            SurfaceKit.FitCube(block);
        }

        return block;
    }

    private static Color Dim(Color color)
    {
        return new Color(color.r * 0.35f, color.g * 0.35f, color.b * 0.35f, 1f);
    }

    public static Material Tinted(Color color, string name)
    {
        if (materials.TryGetValue(name, out Material cached) && cached != null)
        {
            return cached;
        }

        Material material;
        if (template != null)
        {
            material = new Material(template);
        }
        else
        {
            material = new Material(RuntimeMaterials.Lit(color, name));
        }

        material.name = name;
        color.a = 1f;
        material.color = color;
        materials[name] = material;
        return material;
    }
}
