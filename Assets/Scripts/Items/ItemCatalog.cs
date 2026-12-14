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
    Relic,
    Pebble,
    Boulder,
    GravityPearl,
    Dynamite,
    KnockbackGun,
    MoonMushroom,
    MeteorShard,
    AlienIdol,
    FossilSkull,
    AncientEngine,
    TrainPart,
    BigHammer,
    HammerStick,
    Crate,
    LooseRock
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
    public bool LowGrip;
}

public static class ItemCatalog
{
    public const int Slots = 4;

    public static int SlotsOf(ItemKind kind)
    {
        float weight = Get(kind).Weight;
        if (weight >= 90f)
        {
            return 3;
        }

        return weight >= 40f ? 2 : 1;
    }

    public static float VisualScale(ItemKind kind)
    {
        ItemDef def = Get(kind);
        if (!def.Loot)
        {
            return 1f;
        }

        return Mathf.Lerp(1.35f, 1.9f, Mathf.Clamp01(def.Weight / 95f));
    }

    public static ItemDef Get(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.MoonOre: return new ItemDef { Name = "Moon ore", Value = 20, Weight = 20f, Size = 0.8f, Loot = true };
            case ItemKind.Crystal: return new ItemDef { Name = "Glowing crystal", Value = 8, Weight = 8f, Size = 0.5f, Loot = true };
            case ItemKind.Sample: return new ItemDef { Name = "Organic sample", Value = 5, Weight = 5f, Size = 0.4f, Loot = true };
            case ItemKind.Electronic: return new ItemDef { Name = "Electronic part", Value = 6, Weight = 6f, Size = 0.45f, Loot = true };
            case ItemKind.Lure: return new ItemDef { Name = "Little glowing thing", Value = 2, Weight = 2f, Size = 0.3f, Loot = true };
            case ItemKind.Flare: return new ItemDef { Name = "Flare", Value = 0, Weight = 1f, Size = 0.3f, ThrowToUse = true };
            case ItemKind.Decoy: return new ItemDef { Name = "Noisy decoy", Value = 0, Weight = 2f, Size = 0.35f, ThrowToUse = true };
            case ItemKind.Megaphone: return new ItemDef { Name = "Megaphone", Value = 0, Weight = 3f, Size = 0.45f, UseInHand = true };
            case ItemKind.LaserPointer: return new ItemDef { Name = "Laser pointer", Value = 0, Weight = 0.5f, Size = 0.25f, UseInHand = true };
            case ItemKind.Relic: return new ItemDef { Name = "Golden relic", Value = 60, Weight = 60f, Size = 0.5f, Loot = true };
            case ItemKind.Pebble: return new ItemDef { Name = "Moon pebble", Value = 3, Weight = 3f, Size = 0.3f, Loot = true };
            case ItemKind.Boulder: return new ItemDef { Name = "Ore boulder", Value = 45, Weight = 45f, Size = 1.1f, Loot = true };
            case ItemKind.GravityPearl: return new ItemDef { Name = "Gravity pearl", Value = 2, Weight = 2f, Size = 0.3f, Loot = true };
            case ItemKind.Dynamite: return new ItemDef { Name = "Dynamite", Value = 0, Weight = 1f, Size = 0.3f, ThrowToUse = true };
            case ItemKind.KnockbackGun: return new ItemDef { Name = "Knockback gun", Value = 0, Weight = 2f, Size = 0.4f, UseInHand = true };
            case ItemKind.MoonMushroom: return new ItemDef { Name = "Moon mushroom", Value = 4, Weight = 4f, Size = 0.35f, Loot = true };
            case ItemKind.MeteorShard: return new ItemDef { Name = "Meteor shard", Value = 14, Weight = 14f, Size = 0.55f, Loot = true };
            case ItemKind.AlienIdol: return new ItemDef { Name = "Alien idol", Value = 25, Weight = 25f, Size = 0.6f, Loot = true };
            case ItemKind.FossilSkull: return new ItemDef { Name = "Giant fossil skull", Value = 70, Weight = 70f, Size = 1.3f, Loot = true };
            case ItemKind.AncientEngine: return new ItemDef { Name = "Ancient engine", Value = 95, Weight = 95f, Size = 1.4f, Loot = true };
            case ItemKind.TrainPart: return new ItemDef { Name = "Spare drive gear", Value = 0, Weight = 10f, Size = 0.7f };
            case ItemKind.BigHammer: return new ItemDef { Name = "Big Hammer", Value = 0, Weight = 4f, Size = 0.8f, UseInHand = true, LowGrip = true };
            case ItemKind.HammerStick: return new ItemDef { Name = "Hammer stick", Value = 0, Weight = 0.5f, Size = 0.6f, LowGrip = true };
            case ItemKind.Crate: return new ItemDef { Name = "Old supply crate", Value = 0, Weight = 28f, Size = 0.9f };
            case ItemKind.LooseRock: return new ItemDef { Name = "Loose rock", Value = 0, Weight = 34f, Size = 0.8f };
            default: return new ItemDef { Name = "Thing", Value = 0, Weight = 1f, Size = 0.3f };
        }
    }

    public static int ValueOf(ItemKind kind, int id)
    {
        if (kind == ItemKind.GravityPearl)
        {
            return Mathf.RoundToInt(Get(kind).Weight * GravityPearl.TrainWeightFactor);
        }

        return Mathf.RoundToInt(Get(kind).Weight);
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
