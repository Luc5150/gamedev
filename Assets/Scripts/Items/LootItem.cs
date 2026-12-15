using UnityEngine;

public class LootItem : MonoBehaviour
{
    public const ulong NoHolder = ulong.MaxValue;

    private static readonly Color OreColor = new Color(1f, 0.55f, 0.15f);

    public int Id { get; private set; }
    public bool WasSpotted { get; set; }
    public ItemKind Kind { get; private set; }
    public int Value { get; private set; }
    public ItemDef Def { get; private set; }
    public Rigidbody Body { get; private set; }
    public Collider Shape { get; private set; }
    public ulong HolderId { get; set; } = NoHolder;
    public bool Stowed { get; set; }
    public bool InCargo { get; set; }
    public bool CreditedCargo { get; set; }
    public Vector3 CargoLocal { get; set; }
    public Quaternion CargoRotation { get; set; } = Quaternion.identity;
    public ulong LastHolderId { get; set; } = NoHolder;
    public bool Active { get; set; }
    public float ActiveTimer { get; set; }
    public Vector3 NetPosition { get; set; }
    public Quaternion NetRotation { get; set; }
    public bool WasAwake { get; set; }
    public float LoneTimer { get; set; }
    public float LastClank { get; set; }
    public float LastThrown { get; set; } = -10f;
    private bool inView;

    public bool IsHeld => HolderId != NoHolder;
    public Transform Visual => visual;

    private Transform visual;
    private float swingTimer;
    private Light glow;
    private float glowBase;
    private Renderer blinker;
    private AudioSource loop;

    public static LootItem Create(int id, ItemKind kind, Vector3 position, Quaternion rotation, Transform parent, bool authority)
    {
        GameObject root = new GameObject(kind + "_" + id);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(position, rotation);
        LootItem item = root.AddComponent<LootItem>();
        item.Setup(id, kind, authority);
        return item;
    }

    private void Setup(int id, ItemKind kind, bool authority)
    {
        Id = id;
        Kind = kind;
        Def = ItemCatalog.Get(kind);
        Value = ItemCatalog.ValueOf(kind, id);
        NetPosition = transform.position;
        NetRotation = transform.rotation;
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        BuildVisual();
        SoftShapes.Soften(visual);
        visual.localScale = Vector3.one * ItemCatalog.VisualScale(Kind);

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        Bounds bounds = VisualBounds();
        box.center = transform.InverseTransformPoint(bounds.center);
        box.size = Vector3.Max(bounds.size, Vector3.one * 0.2f);
        Shape = box;

        Body = gameObject.AddComponent<Rigidbody>();
        Body.mass = Mathf.Max(0.5f, Def.Weight);
        Body.angularDamping = Mathf.Lerp(0.5f, 3f, Mathf.Clamp01(Def.Weight / 60f));
        box.sharedMaterial = CarryFeel.Surface(Def.Weight);
        if (authority)
        {
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        else
        {
            Body.isKinematic = true;
        }

        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            renderer.renderingLayerMask = uint.MaxValue;
        }
    }

    private Bounds VisualBounds()
    {
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(transform.position, Vector3.one * 0.2f);
        bool first = true;
        foreach (Renderer renderer in renderers)
        {
            if (first)
            {
                bounds = renderer.bounds;
                first = false;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return bounds;
    }

    private void BuildVisual()
    {
        switch (Kind)
        {
            case ItemKind.MoonOre:
            {
                Material ore = RuntimeMaterials.Glow(OreColor, "Item_Ore", 0.6f);
                Prims.Box(visual, "Chunk", Vector3.zero, new Vector3(0.75f, 0.55f, 0.65f), ore);
                GameObject bump = Prims.Box(visual, "Chunk", new Vector3(0.16f, 0.24f, -0.08f), new Vector3(0.36f, 0.32f, 0.36f), ore);
                bump.transform.localRotation = Quaternion.Euler(20f, 35f, 10f);
                AddGlow(OreColor, 3.5f, 1.2f);
                break;
            }
            case ItemKind.Crystal:
            {
                Color color = Id % 2 == 0 ? new Color(0.35f, 0.9f, 1f) : new Color(0.8f, 0.45f, 1f);
                Material crystal = RuntimeMaterials.Glow(color, "Item_Crystal" + (Id % 2), 2f);
                GameObject shard = Prims.Box(visual, "Shard", new Vector3(0f, 0.1f, 0f), new Vector3(0.18f, 0.5f, 0.18f), crystal);
                shard.transform.localRotation = Quaternion.Euler(10f, 45f, 12f);
                GameObject small = Prims.Box(visual, "Shard", new Vector3(0.12f, 0f, 0.05f), new Vector3(0.12f, 0.3f, 0.12f), crystal);
                small.transform.localRotation = Quaternion.Euler(-25f, 20f, -30f);
                AddGlow(color, 3f, 1.4f);
                break;
            }
            case ItemKind.Sample:
            {
                Material glass = RuntimeMaterials.Lit(new Color(0.75f, 0.85f, 0.85f), "Item_Jar");
                Material goo = RuntimeMaterials.Glow(new Color(0.45f, 1f, 0.3f), "Item_Goo", 1.2f);
                Prims.Tube(visual, "Jar", Vector3.zero, new Vector3(0.26f, 0.18f, 0.26f), glass);
                Prims.Ball(visual, "Goo", new Vector3(0f, 0.02f, 0f), new Vector3(0.2f, 0.24f, 0.2f), goo);
                Prims.Tube(visual, "Lid", new Vector3(0f, 0.2f, 0f), new Vector3(0.28f, 0.03f, 0.28f), RuntimeMaterials.Lit(new Color(0.2f, 0.2f, 0.22f), "Item_Lid"));
                AddGlow(new Color(0.45f, 1f, 0.3f), 2.2f, 0.8f);
                break;
            }
            case ItemKind.Electronic:
            {
                int type = Mathf.Abs(Id * 31) % 4;
                if (type == 0)
                {
                    Prims.Box(visual, "Board", Vector3.zero, new Vector3(0.45f, 0.04f, 0.3f), RuntimeMaterials.Lit(new Color(0.1f, 0.45f, 0.2f), "Item_Board"));
                    Prims.Box(visual, "Chip", new Vector3(0.08f, 0.04f, 0.04f), new Vector3(0.12f, 0.04f, 0.12f), RuntimeMaterials.Lit(new Color(0.1f, 0.1f, 0.1f), "Item_Chip"));
                    Prims.Box(visual, "Chip", new Vector3(-0.12f, 0.04f, -0.06f), new Vector3(0.08f, 0.04f, 0.08f), RuntimeMaterials.Lit(new Color(0.1f, 0.1f, 0.1f), "Item_Chip"));
                }
                else if (type == 1)
                {
                    Prims.Tube(visual, "Battery", Vector3.zero, new Vector3(0.16f, 0.2f, 0.16f), RuntimeMaterials.Lit(new Color(0.9f, 0.75f, 0.1f), "Item_Battery"));
                    Prims.Tube(visual, "Cap", new Vector3(0f, 0.21f, 0f), new Vector3(0.07f, 0.02f, 0.07f), RuntimeMaterials.Lit(new Color(0.6f, 0.6f, 0.6f), "Item_Cap"));
                }
                else if (type == 2)
                {
                    Prims.Box(visual, "Base", Vector3.zero, new Vector3(0.22f, 0.12f, 0.22f), RuntimeMaterials.Lit(new Color(0.4f, 0.42f, 0.45f), "Item_Metal"));
                    Prims.Tube(visual, "Rod", new Vector3(0f, 0.25f, 0f), new Vector3(0.03f, 0.2f, 0.03f), RuntimeMaterials.Lit(new Color(0.75f, 0.75f, 0.78f), "Item_Rod"));
                    Prims.Ball(visual, "Tip", new Vector3(0f, 0.46f, 0f), Vector3.one * 0.07f, RuntimeMaterials.Glow(new Color(1f, 0.2f, 0.2f), "Item_RedTip", 2f));
                }
                else
                {
                    Prims.Box(visual, "Chip", Vector3.zero, new Vector3(0.22f, 0.06f, 0.22f), RuntimeMaterials.Glow(new Color(0.3f, 0.6f, 1f), "Item_GlowChip", 1.5f));
                    AddGlow(new Color(0.3f, 0.6f, 1f), 1.8f, 0.6f);
                }

                break;
            }
            case ItemKind.Lure:
            {
                Color color = new Color(1f, 0.85f, 0.55f);
                Prims.Ball(visual, "Body", Vector3.zero, new Vector3(0.3f, 0.26f, 0.3f), RuntimeMaterials.Glow(color, "Item_Lure", 2.2f));
                Material eye = RuntimeMaterials.Lit(new Color(0.05f, 0.05f, 0.05f), "Item_Eye");
                Prims.Ball(visual, "Eye", new Vector3(-0.06f, 0.04f, 0.13f), Vector3.one * 0.05f, eye);
                Prims.Ball(visual, "Eye", new Vector3(0.06f, 0.04f, 0.13f), Vector3.one * 0.05f, eye);
                AddGlow(color, 4f, 1.6f);
                break;
            }
            case ItemKind.Flare:
            {
                Prims.Tube(visual, "Stick", Vector3.zero, new Vector3(0.06f, 0.14f, 0.06f), RuntimeMaterials.Lit(new Color(0.85f, 0.15f, 0.1f), "Item_Flare"));
                Prims.Tube(visual, "Cap", new Vector3(0f, 0.15f, 0f), new Vector3(0.065f, 0.02f, 0.065f), RuntimeMaterials.Lit(new Color(0.95f, 0.95f, 0.9f), "Item_FlareCap"));
                AddGlow(new Color(1f, 0.25f, 0.15f), 14f, 0f);
                break;
            }
            case ItemKind.Decoy:
            {
                Prims.Box(visual, "Box", Vector3.zero, new Vector3(0.22f, 0.16f, 0.14f), RuntimeMaterials.Lit(new Color(0.95f, 0.6f, 0.1f), "Item_Decoy"));
                Prims.Tube(visual, "Antenna", new Vector3(0.07f, 0.16f, 0f), new Vector3(0.02f, 0.1f, 0.02f), RuntimeMaterials.Lit(new Color(0.2f, 0.2f, 0.2f), "Item_DecoyRod"));
                blinker = Prims.Ball(visual, "Blink", new Vector3(-0.05f, 0.1f, 0.075f), Vector3.one * 0.05f, RuntimeMaterials.Glow(new Color(0.2f, 1f, 0.3f), "Item_Blink", 2.5f)).GetComponent<Renderer>();
                break;
            }
            case ItemKind.Megaphone:
            {
                Material white = RuntimeMaterials.Lit(new Color(0.92f, 0.92f, 0.9f), "Item_Mega");
                GameObject horn = Prims.Tube(visual, "Horn", new Vector3(0f, 0f, 0.12f), new Vector3(0.22f, 0.12f, 0.22f), white);
                horn.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prims.Box(visual, "Handle", new Vector3(0f, -0.1f, 0f), new Vector3(0.05f, 0.16f, 0.06f), RuntimeMaterials.Lit(new Color(0.9f, 0.45f, 0.1f), "Item_MegaHandle"));
                break;
            }
            case ItemKind.Relic:
            {
                Color gold = new Color(1f, 0.78f, 0.25f);
                Material shine = RuntimeMaterials.Glow(gold, "Item_Relic", 1.2f);
                Prims.Box(visual, "Base", new Vector3(0f, -0.12f, 0f), new Vector3(0.34f, 0.12f, 0.34f), shine);
                Prims.Box(visual, "Body", new Vector3(0f, 0.06f, 0f), new Vector3(0.24f, 0.26f, 0.2f), shine);
                Prims.Ball(visual, "Head", new Vector3(0f, 0.3f, 0f), Vector3.one * 0.22f, shine);
                Material eye = RuntimeMaterials.Glow(new Color(0.3f, 1f, 0.9f), "Item_RelicEye", 3f);
                Prims.Ball(visual, "Eye", new Vector3(-0.05f, 0.32f, 0.1f), Vector3.one * 0.05f, eye);
                Prims.Ball(visual, "Eye", new Vector3(0.05f, 0.32f, 0.1f), Vector3.one * 0.05f, eye);
                AddGlow(gold, 4f, 1.6f);
                break;
            }
            case ItemKind.Pebble:
            {
                Color blue = new Color(0.35f, 0.75f, 1f);
                Prims.Ball(visual, "Pebble", Vector3.zero, Vector3.one * 0.3f, RuntimeMaterials.Glow(blue, "Item_Pebble", 1.4f));
                AddGlow(blue, 2.5f, 1f);
                break;
            }
            case ItemKind.Boulder:
            {
                Material ore = RuntimeMaterials.Glow(OreColor, "Item_Ore", 0.6f);
                Material rock = RuntimeMaterials.Lit(new Color(0.42f, 0.4f, 0.38f), "Item_BoulderRock");
                Prims.Box(visual, "Rock", Vector3.zero, new Vector3(1.05f, 0.8f, 0.9f), rock);
                GameObject vein = Prims.Box(visual, "Vein", new Vector3(0.2f, 0.25f, -0.1f), new Vector3(0.55f, 0.45f, 0.5f), ore);
                vein.transform.localRotation = Quaternion.Euler(15f, 30f, 8f);
                GameObject vein2 = Prims.Box(visual, "Vein", new Vector3(-0.3f, -0.1f, 0.25f), new Vector3(0.4f, 0.35f, 0.4f), ore);
                vein2.transform.localRotation = Quaternion.Euler(-10f, 50f, 20f);
                AddGlow(OreColor, 4.5f, 1.4f);
                break;
            }
            case ItemKind.MoonMushroom:
            {
                Color cap = new Color(0.55f, 0.95f, 0.85f);
                Prims.Tube(visual, "Stem", Vector3.zero, new Vector3(0.1f, 0.12f, 0.1f), RuntimeMaterials.Lit(new Color(0.85f, 0.85f, 0.78f), "Item_MushStem"));
                Prims.Box(visual, "Cap", new Vector3(0f, 0.14f, 0f), new Vector3(0.32f, 0.1f, 0.32f), RuntimeMaterials.Glow(cap, "Item_MushCap", 1.6f));
                AddGlow(cap, 2.2f, 0.8f);
                break;
            }
            case ItemKind.MeteorShard:
            {
                Material dark = RuntimeMaterials.Lit(new Color(0.2f, 0.18f, 0.2f), "Item_Meteor");
                Material hot = RuntimeMaterials.Glow(new Color(1f, 0.45f, 0.15f), "Item_MeteorHot", 1.8f);
                GameObject rock = Prims.Box(visual, "Rock", Vector3.zero, new Vector3(0.5f, 0.38f, 0.42f), dark);
                rock.transform.localRotation = Quaternion.Euler(12f, 25f, 8f);
                GameObject crack = Prims.Box(visual, "Crack", new Vector3(0f, 0.05f, 0f), new Vector3(0.52f, 0.06f, 0.2f), hot);
                crack.transform.localRotation = Quaternion.Euler(12f, 25f, 8f);
                AddGlow(new Color(1f, 0.45f, 0.15f), 2.5f, 1f);
                break;
            }
            case ItemKind.AlienIdol:
            {
                Material jade = RuntimeMaterials.Lit(new Color(0.25f, 0.6f, 0.45f), "Item_Idol");
                Material glowEye = RuntimeMaterials.Glow(new Color(1f, 0.3f, 0.9f), "Item_IdolEye", 3f);
                Prims.Box(visual, "Base", new Vector3(0f, -0.2f, 0f), new Vector3(0.4f, 0.12f, 0.4f), jade);
                Prims.Box(visual, "Body", new Vector3(0f, 0.02f, 0f), new Vector3(0.26f, 0.34f, 0.22f), jade);
                Prims.Box(visual, "Head", new Vector3(0f, 0.3f, 0f), new Vector3(0.34f, 0.24f, 0.28f), jade);
                Prims.Box(visual, "Eye", new Vector3(0f, 0.32f, 0.145f), new Vector3(0.12f, 0.08f, 0.02f), glowEye);
                AddGlow(new Color(1f, 0.3f, 0.9f), 2.5f, 0.9f);
                break;
            }
            case ItemKind.FossilSkull:
            {
                Material bone = RuntimeMaterials.Lit(new Color(0.86f, 0.82f, 0.7f), "Item_Bone");
                Material socket = RuntimeMaterials.Lit(new Color(0.1f, 0.08f, 0.06f), "Item_BoneDark");
                Prims.Box(visual, "Skull", Vector3.zero, new Vector3(1.1f, 0.75f, 0.9f), bone);
                Prims.Box(visual, "Snout", new Vector3(0f, -0.12f, 0.6f), new Vector3(0.7f, 0.45f, 0.5f), bone);
                Prims.Box(visual, "SocketL", new Vector3(-0.28f, 0.1f, 0.46f), new Vector3(0.2f, 0.18f, 0.04f), socket);
                Prims.Box(visual, "SocketR", new Vector3(0.28f, 0.1f, 0.46f), new Vector3(0.2f, 0.18f, 0.04f), socket);
                GameObject hornL = Prims.Box(visual, "Horn", new Vector3(-0.45f, 0.45f, 0f), new Vector3(0.14f, 0.45f, 0.14f), bone);
                hornL.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
                GameObject hornR = Prims.Box(visual, "Horn", new Vector3(0.45f, 0.45f, 0f), new Vector3(0.14f, 0.45f, 0.14f), bone);
                hornR.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
                break;
            }
            case ItemKind.AncientEngine:
            {
                Material metal = RuntimeMaterials.Lit(new Color(0.38f, 0.36f, 0.33f), "Item_EngineMetal");
                Material rust = RuntimeMaterials.Lit(new Color(0.5f, 0.27f, 0.12f), "Item_EngineRust");
                Color core = new Color(0.3f, 0.8f, 1f);
                Prims.Box(visual, "Block", Vector3.zero, new Vector3(1.2f, 0.7f, 0.8f), metal);
                Prims.Tube(visual, "Cylinder", new Vector3(-0.3f, 0.5f, 0f), new Vector3(0.3f, 0.2f, 0.3f), rust);
                Prims.Tube(visual, "Cylinder", new Vector3(0.3f, 0.5f, 0f), new Vector3(0.3f, 0.2f, 0.3f), rust);
                Prims.Box(visual, "Core", new Vector3(0f, 0f, 0.41f), new Vector3(0.4f, 0.3f, 0.04f), RuntimeMaterials.Glow(core, "Item_EngineCore", 2.5f));
                Prims.Box(visual, "Handle", new Vector3(0.66f, 0.1f, 0f), new Vector3(0.1f, 0.12f, 0.6f), rust);
                Prims.Box(visual, "Handle", new Vector3(-0.66f, 0.1f, 0f), new Vector3(0.1f, 0.12f, 0.6f), rust);
                AddGlow(core, 3f, 1.2f);
                break;
            }
            case ItemKind.GravityPearl:
            {
                Color violet = new Color(0.75f, 0.45f, 1f);
                Prims.Ball(visual, "Pearl", Vector3.zero, Vector3.one * 0.3f, RuntimeMaterials.Glow(violet, "Item_GravityPearl", 3f));
                Prims.Ball(visual, "Core", Vector3.zero, Vector3.one * 0.16f, RuntimeMaterials.Glow(Color.white, "Item_GravityPearlCore", 4f));
                AddGlow(violet, 6f, 2.2f);
                break;
            }
            case ItemKind.Dynamite:
            {
                Material red = RuntimeMaterials.Lit(new Color(0.85f, 0.12f, 0.08f), "Item_Dynamite");
                foreach (float x in new[] { -0.06f, 0f, 0.06f })
                {
                    Prims.Tube(visual, "Stick", new Vector3(x, 0f, 0f), new Vector3(0.055f, 0.14f, 0.055f), red);
                }

                Prims.Box(visual, "Tape", new Vector3(0f, 0.02f, 0f), new Vector3(0.2f, 0.04f, 0.08f), RuntimeMaterials.Lit(new Color(0.15f, 0.15f, 0.15f), "Item_DynamiteTape"));
                Prims.Tube(visual, "Fuse", new Vector3(0f, 0.18f, 0f), new Vector3(0.012f, 0.05f, 0.012f), RuntimeMaterials.Lit(new Color(0.9f, 0.85f, 0.7f), "Item_Fuse"));
                AddGlow(new Color(1f, 0.6f, 0.2f), 2f, 0f);
                break;
            }
            case ItemKind.KnockbackGun:
            {
                Material body = RuntimeMaterials.Lit(new Color(0.2f, 0.55f, 0.95f), "Item_KnockGun");
                Material dark = RuntimeMaterials.Lit(new Color(0.12f, 0.12f, 0.14f), "Item_KnockGunGrip");
                GameObject barrel = Prims.Tube(visual, "Barrel", new Vector3(0f, 0.04f, 0.12f), new Vector3(0.1f, 0.16f, 0.1f), body);
                barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                GameObject mouth = Prims.Tube(visual, "Mouth", new Vector3(0f, 0.04f, 0.3f), new Vector3(0.16f, 0.03f, 0.16f), dark);
                mouth.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prims.Box(visual, "Grip", new Vector3(0f, -0.08f, 0f), new Vector3(0.06f, 0.16f, 0.08f), dark);
                foreach (float z in new[] { 0.02f, 0.1f, 0.18f })
                {
                    Prims.Ball(visual, "ShotLight", new Vector3(0.07f, 0.1f, z), Vector3.one * 0.035f, RuntimeMaterials.Glow(new Color(0.3f, 1f, 0.4f), "Item_KnockGunLight", 3f));
                }

                break;
            }
            case ItemKind.TrainPart:
            {
                Material steel = RuntimeMaterials.Lit(new Color(0.55f, 0.57f, 0.6f), "Item_GearSteel");
                Material paint = RuntimeMaterials.Glow(new Color(0.95f, 0.6f, 0.12f), "Item_GearPaint", 0.8f);
                GameObject hub = Prims.Tube(visual, "GearHub", Vector3.zero, new Vector3(0.62f, 0.09f, 0.62f), steel);
                hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                for (int i = 0; i < 8; i++)
                {
                    GameObject tooth = Prims.Box(visual, "GearTooth", Quaternion.Euler(0f, 0f, i * 45f) * new Vector3(0f, 0.36f, 0f), new Vector3(0.12f, 0.14f, 0.16f), steel);
                    tooth.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
                }

                GameObject axle = Prims.Tube(visual, "GearAxle", Vector3.zero, new Vector3(0.16f, 0.16f, 0.16f), paint);
                axle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                AddGlow(new Color(0.95f, 0.6f, 0.12f), 3f, 1.2f);
                break;
            }
            case ItemKind.BigHammer:
            case ItemKind.HammerStick:
            {
                Material wood = RuntimeMaterials.Lit(new Color(0.55f, 0.36f, 0.2f), "Item_HammerWood");
                Prims.Tube(visual, "HammerHandle", new Vector3(0f, -0.05f, 0f), new Vector3(0.07f, 0.42f, 0.07f), wood);
                if (Kind == ItemKind.BigHammer)
                {
                    Material head = RuntimeMaterials.Lit(new Color(0.32f, 0.33f, 0.36f), "Item_HammerHead");
                    Material band = RuntimeMaterials.Glow(new Color(1f, 0.85f, 0.25f), "Item_HammerBand", 0.6f);
                    Prims.Box(visual, "HammerHead", new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.36f, 0.36f), head);
                    Prims.Box(visual, "HammerBand", new Vector3(0f, 0.45f, 0f), new Vector3(0.2f, 0.38f, 0.38f), band);
                    Prims.Box(visual, "HammerFace", new Vector3(0.33f, 0.45f, 0f), new Vector3(0.05f, 0.3f, 0.3f), band);
                    Prims.Box(visual, "HammerFace", new Vector3(-0.33f, 0.45f, 0f), new Vector3(0.05f, 0.3f, 0.3f), band);
                }
                else
                {
                    GameObject stub = Prims.Box(visual, "HammerSplinter", new Vector3(0.02f, 0.38f, 0f), new Vector3(0.09f, 0.1f, 0.09f), wood);
                    stub.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
                }

                break;
            }
            case ItemKind.Crate:
            {
                Material wood = RuntimeMaterials.Lit(new Color(0.42f, 0.29f, 0.17f), "Item_CrateWood");
                Material strap = RuntimeMaterials.Lit(new Color(0.25f, 0.24f, 0.23f), "Item_CrateStrap");
                Prims.Box(visual, "CrateBody", Vector3.zero, new Vector3(0.9f, 0.7f, 0.7f), wood);
                Prims.Box(visual, "CrateStrap", new Vector3(0.28f, 0f, 0f), new Vector3(0.08f, 0.72f, 0.72f), strap);
                Prims.Box(visual, "CrateStrap", new Vector3(-0.28f, 0f, 0f), new Vector3(0.08f, 0.72f, 0.72f), strap);
                break;
            }
            case ItemKind.LooseRock:
            {
                Material rock = RuntimeMaterials.Lit(new Color(0.4f, 0.39f, 0.4f), "Item_LooseRock");
                GameObject main = Prims.Box(visual, "RockMain", Vector3.zero, new Vector3(0.85f, 0.62f, 0.72f), rock);
                main.transform.localRotation = Quaternion.Euler(8f, 20f, -6f);
                GameObject lump = Prims.Box(visual, "RockLump", new Vector3(0.18f, 0.2f, -0.1f), new Vector3(0.45f, 0.36f, 0.42f), rock);
                lump.transform.localRotation = Quaternion.Euler(-15f, 40f, 12f);
                break;
            }
            case ItemKind.LaserPointer:
            {
                GameObject body = Prims.Tube(visual, "Body", Vector3.zero, new Vector3(0.04f, 0.1f, 0.04f), RuntimeMaterials.Lit(new Color(0.12f, 0.12f, 0.14f), "Item_Laser"));
                body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prims.Ball(visual, "Tip", new Vector3(0f, 0f, 0.1f), Vector3.one * 0.035f, RuntimeMaterials.Glow(new Color(1f, 0.1f, 0.1f), "Item_LaserTip", 3f));
                break;
            }
        }
    }

    private void AddGlow(Color color, float range, float intensity)
    {
        glow = Prims.PointLight(visual, Vector3.up * 0.35f, color, range, intensity);
        glowBase = intensity;
        glow.enabled = intensity > 0f;
    }

    public void ShowShotsLeft(int left)
    {
        int index = 0;
        foreach (Transform child in visual)
        {
            if (child.name == "ShotLight")
            {
                child.gameObject.SetActive(index < left);
                index++;
            }
        }
    }

    public void SetInView(bool value)
    {
        if (value == inView)
        {
            return;
        }

        inView = value;
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            renderer.renderingLayerMask = value ? Prims.ViewLayer : uint.MaxValue;
        }
    }

    public void SetShown(bool shown)
    {
        if (visual.gameObject.activeSelf != shown)
        {
            visual.gameObject.SetActive(shown);
        }
    }

    public void SetPhysical(bool physical, bool authority)
    {
        Shape.enabled = physical;
        if (!authority)
        {
            Body.isKinematic = true;
            return;
        }

        if (physical)
        {
            Body.isKinematic = false;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.WakeUp();
        }
        else
        {
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }

            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.None;
        }
    }

    public void Activate()
    {
        if (Active)
        {
            return;
        }

        Active = true;
        if (Kind == ItemKind.Flare)
        {
            ActiveTimer = 45f;
            if (glow != null)
            {
                glow.intensity = 3.5f;
                glow.enabled = true;
            }

            Stealth.AddMovingLight(transform);
            loop = SynthSounds.Loop(gameObject, "hum", 10f);
            loop.pitch = 3f;
            loop.volume = 0.12f;
        }
        else if (Kind == ItemKind.Decoy)
        {
            ActiveTimer = 15f;
        }
        else if (Kind == ItemKind.Dynamite)
        {
            ActiveTimer = Dynamite.FuseSeconds;
            if (glow != null)
            {
                glow.intensity = 2f;
                glow.enabled = true;
            }

            loop = SynthSounds.Loop(gameObject, "hum", 6f);
            loop.pitch = 4f;
            loop.volume = 0.15f;
        }
    }

    public void Swing()
    {
        swingTimer = 0.35f;
    }

    private void Update()
    {
        if (inView && !IsHeld)
        {
            SetInView(false);
        }

        if (swingTimer > 0f && visual != null)
        {
            swingTimer -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(swingTimer / 0.35f);
            float angle = t < 0.35f ? Mathf.Lerp(0f, -50f, t / 0.35f) : Mathf.Lerp(-50f, 95f, Mathf.Clamp01((t - 0.35f) / 0.25f)) * (1f - Mathf.Clamp01((t - 0.8f) / 0.2f));
            visual.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }

        if (Kind == ItemKind.Lure && visual != null && !IsHeld)
        {
            visual.localPosition = Vector3.up * (0.08f + Mathf.Sin(Time.time * 2.4f + Id) * 0.06f);
            if (glow != null)
            {
                glow.intensity = glowBase * (0.8f + 0.2f * Mathf.Sin(Time.time * 3f + Id));
            }
        }

        if (!Active)
        {
            return;
        }

        ActiveTimer -= Time.deltaTime;
        if (Kind == ItemKind.Flare && glow != null)
        {
            glow.intensity = ActiveTimer > 0f ? 3.2f + Mathf.PerlinNoise(Time.time * 8f, Id) * 1.2f : 0f;
            glow.enabled = ActiveTimer > 0f;
            if (ActiveTimer <= 0f && loop != null)
            {
                Destroy(loop);
                loop = null;
            }
        }

        if (Kind == ItemKind.Dynamite && glow != null)
        {
            glow.intensity = 1.5f + Mathf.PerlinNoise(Time.time * 20f, Id) * 2f;
        }

        if (Kind == ItemKind.Decoy && blinker != null)
        {
            bool on = ActiveTimer > 0f && Mathf.Repeat(Time.time, 0.8f) < 0.2f;
            blinker.enabled = on || ActiveTimer <= 0f;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!Net.IsServer && Net.IsActive)
        {
            return;
        }

        float speed = collision.relativeVelocity.magnitude;
        if (speed < 3f || Time.time - LastClank < 0.3f || IsHeld)
        {
            return;
        }

        LastClank = Time.time;
        float loud = Mathf.Clamp01(speed / 12f);
        float radius = (Def.Weight >= 20f ? 15f : 8f) * (0.5f + loud);
        Stealth.MakeNoise(transform.position, radius);
        if (Time.time - LastThrown < 4f)
        {
            Stealth.Distract(transform.position);
        }

        if (ItemNet.Instance != null)
        {
            ItemNet.Instance.ServerClank(Id, loud);
        }
    }
}
