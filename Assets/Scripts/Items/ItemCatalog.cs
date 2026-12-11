using UnityEngine;

public enum ItemKind : byte
{
    MoonOre,
    Crystal,
    Sample,
    Electronic,
    Lure,
    Flare,
    Decoy,
    Megaphone,
    LaserPointer,
    Relic
}

public struct ItemDef
{
    public string Name;
    public int Value;
    public float Weight;
    public float Size;
    public bool Loot;
    public bool ThrowToUse;
    public bool UseInHand;
}

public static class ItemCatalog
{
    public const int Slots = 4;

    public static ItemDef Get(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.MoonOre: return new ItemDef { Name = "Moon ore", Value = 3, Weight = 30f, Size = 0.8f, Loot = true };
            case ItemKind.Crystal: return new ItemDef { Name = "Glowing crystal", Value = 2, Weight = 6f, Size = 0.5f, Loot = true };
            case ItemKind.Sample: return new ItemDef { Name = "Organic sample", Value = 2, Weight = 4f, Size = 0.4f, Loot = true };
            case ItemKind.Electronic: return new ItemDef { Name = "Electronic part", Value = 2, Weight = 5f, Size = 0.45f, Loot = true };
            case ItemKind.Lure: return new ItemDef { Name = "Little glowing thing", Value = 3, Weight = 1f, Size = 0.3f, Loot = true };
            case ItemKind.Flare: return new ItemDef { Name = "Flare", Value = 0, Weight = 1f, Size = 0.3f, ThrowToUse = true };
            case ItemKind.Decoy: return new ItemDef { Name = "Noisy decoy", Value = 0, Weight = 2f, Size = 0.35f, ThrowToUse = true };
            case ItemKind.Megaphone: return new ItemDef { Name = "Megaphone", Value = 0, Weight = 3f, Size = 0.45f, UseInHand = true };
            case ItemKind.LaserPointer: return new ItemDef { Name = "Laser pointer", Value = 0, Weight = 0.5f, Size = 0.25f, UseInHand = true };
            case ItemKind.Relic: return new ItemDef { Name = "Golden relic", Value = 10, Weight = 14f, Size = 0.5f, Loot = true };
            default: return new ItemDef { Name = "Thing", Value = 0, Weight = 1f, Size = 0.3f };
        }
    }

    public static int ElectronicValue(int id)
    {
        return 1 + Mathf.Abs(id * 7919) % 4;
    }

    public static int ValueOf(ItemKind kind, int id)
    {
        return kind == ItemKind.Electronic ? ElectronicValue(id) : Get(kind).Value;
    }

    public static string Describe(ItemKind kind, int id)
    {
        if (kind == ItemKind.Electronic)
        {
            string[] names = { "Circuit board", "Old battery", "Antenna", "Glowing chip" };
            return names[Mathf.Abs(id * 31) % names.Length];
        }

        return Get(kind).Name;
    }
}
