using System.Collections.Generic;
using UnityEngine;

public struct FurnitureLootSpot
{
    public Vector3 Point;
    public bool Deep;
    public int Hops;
}

public partial class FacilityGenerator
{
    private enum CampTheme
    {
        DrillBay,
        OreSorting,
        BunkCamp,
        MessTent,
        GeneratorRoom,
        ToolStore,
        CartGraveyard,
        CrystalGrotto,
        FungusGarden,
        CollapsedDig
    }

    private enum Furniture
    {
        Shelf,
        Workbench,
        Bunk,
        Lockers,
        CrateStack,
        Barrels,
        OreBin,
        CableDrum,
        Sacks,
        Planter,
        RockHeap,
        ToolWall
    }

    public static readonly List<FurnitureLootSpot> FurnitureLootSpots = new List<FurnitureLootSpot>();

    private static readonly string[] ThemeSigns =
    {
        "DRILL BAY", "ORE SORTING", "BUNKS", "MESS", "POWER", "TOOLS", "CART YARD", "CRYSTAL CUT", "FARM", "DIG 7"
    };

    private Material sackMaterial;
    private Material paperMaterial;
    private Material blanketMaterial;
    private Material soilMaterial;
    private Material lampLensMaterial;
    private CavernChamber campChamber;
    private int campPieces;
    private bool stageUsed;

    private void BuildCampRooms()
    {
        FurnitureLootSpots.Clear();
        stageUsed = false;
        sackMaterial = RuntimeMaterials.Lit(new Color(0.42f, 0.4f, 0.34f), "Camp_Sack");
        paperMaterial = RuntimeMaterials.Lit(new Color(0.85f, 0.82f, 0.7f), "Camp_Paper");
        blanketMaterial = RuntimeMaterials.Lit(new Color(0.42f, 0.18f, 0.16f), "Camp_Blanket");
        soilMaterial = RuntimeMaterials.Lit(new Color(0.22f, 0.17f, 0.12f), "Camp_Soil");
        lampLensMaterial = RuntimeMaterials.Glow(new Color(1f, 0.68f, 0.38f), "Camp_Lens", 1.3f);

        List<CavernChamber> rooms = new List<CavernChamber>();
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (chamber.Room == null || chamber.Room.IsRoute || chamber.OpenSky || chamber.LowGravity)
            {
                continue;
            }

            switch (chamber.Kind)
            {
                case CavernChamberKind.Mouth:
                case CavernChamberKind.Sinkhole:
                case CavernChamberKind.Hollow:
                case CavernChamberKind.Chase:
                case CavernChamberKind.Hand:
                    continue;
            }

            rooms.Add(chamber);
        }

        int themeCount = System.Enum.GetValues(typeof(CampTheme)).Length;
        List<CampTheme> deck = new List<CampTheme>();
        foreach (CavernChamber chamber in rooms)
        {
            if (deck.Count == 0)
            {
                for (int i = 0; i < themeCount; i++)
                {
                    deck.Add((CampTheme)i);
                }

                for (int i = deck.Count - 1; i > 0; i--)
                {
                    int swap = dressRandom.Next(i + 1);
                    CampTheme held = deck[i];
                    deck[i] = deck[swap];
                    deck[swap] = held;
                }
            }

            CampTheme theme = deck[deck.Count - 1];
            deck.RemoveAt(deck.Count - 1);
            if (chamber.Kind == CavernChamberKind.Mine && theme != CampTheme.DrillBay && theme != CampTheme.CartGraveyard)
            {
                theme = dressRandom.Next(2) == 0 ? CampTheme.DrillBay : CampTheme.ToolStore;
            }

            if (chamber.Kind == CavernChamberKind.Geode)
            {
                theme = CampTheme.CrystalGrotto;
            }

            Material roomWood = woodMaterial;
            Material roomMetal = metalMaterial;
            int tone = dressRandom.Next(GroupWood.Length);
            woodMaterial = RuntimeMaterials.Lit(GroupWood[tone], "Camp_Wood" + tone);
            metalMaterial = RuntimeMaterials.Lit(GroupPaint[(tone + 2) % GroupPaint.Length], "Camp_Paint" + ((tone + 2) % GroupPaint.Length));
            BuildCampRoom(chamber, theme);
            woodMaterial = roomWood;
            metalMaterial = roomMetal;
        }

        BuildStationYard(Layout.Mouth, true);
        BuildStationYard(Layout.Exit, false);
    }

    private void BuildCampRoom(CavernChamber chamber, CampTheme theme)
    {
        campChamber = chamber;
        campPieces = 0;
        campKeepStart = keepClear.Count;
        ReserveDoorLanes(chamber);

        Vector3 anchorPoint = Vector3.zero;
        bool hasAnchor = false;
        float anchorRadius = AnchorRadius(theme);
        if (dressRandom.Next(100) < 45 && PickCampSpot(chamber, 0.5f, anchorRadius, out Vector2 anchorSpot))
        {
            AddKeepClear(anchorSpot, anchorRadius);
            anchorPoint = chamber.FloorPoint(anchorSpot);
            hasAnchor = true;
            BuildAnchor(theme, anchorPoint, DressRange(0f, 360f));
            if (!stageUsed && dressRandom.Next(4) == 0)
            {
                stageUsed = true;
                BuildAnchorStage(theme, anchorSpot, anchorPoint, anchorRadius);
            }

            campPieces += 3;
        }

        BuildCampGroups(chamber, theme);
        Furniture[] set = FurnitureFor(theme);
        float area = Mathf.PI * chamber.InnerRadius * chamber.InnerRadius;
        int wallSlots = Mathf.Clamp(Mathf.RoundToInt(chamber.InnerRadius * 1.1f), 6, 16);
        float start = DressRange(0f, Mathf.PI * 2f);
        for (int i = 0; i < wallSlots; i++)
        {
            float angle = start + i * Mathf.PI * 2f / wallSlots + DressRange(-0.15f, 0.15f);
            Furniture piece = set[dressRandom.Next(set.Length)];
            TryWallPiece(chamber, angle, piece);
        }

        if (hasAnchor)
        {
            ScatterAround(theme, anchorPoint, anchorRadius, 3 + dressRandom.Next(3));
        }

        BuildRoomLight(chamber, theme, hasAnchor, anchorPoint);
        float fillHeight = Mathf.Min(Layout.SampleCeiling(chamber.Center) - Layout.SampleFloor(chamber.Center) - 1.5f, 11f);
        AddLight(chamber.FloorPoint(chamber.Center) + Vector3.up * fillHeight, new Color(0.55f, 0.6f, 0.75f), chamber.InnerRadius * 2.2f, 1.7f);
        BuildThemeSign(chamber, theme);

        int target = Mathf.Clamp(Mathf.RoundToInt(area / 16f), 10, 34);
        for (int attempt = 0; attempt < 24 && campPieces < target; attempt++)
        {
            if (!PickDecorSpot(chamber, 0.3f, 0.9f, 1.3f, out Vector2 spot) || !FlatEnough(spot, 0.9f))
            {
                continue;
            }

            Vector3 floorPoint = chamber.FloorPoint(spot);
            float yaw = DressRange(0f, 360f);
            switch (dressRandom.Next(5))
            {
                case 0:
                    BuildCrateStack(floorPoint, yaw);
                    break;
                case 1:
                    BuildBarrelGroup(floorPoint);
                    break;
                case 2:
                    BuildSackPile(floorPoint, yaw);
                    break;
                case 3:
                    BuildRockHeap(floorPoint);
                    break;
                default:
                    ScatterAround(theme, floorPoint, 0.4f, 2);
                    break;
            }

            campPieces += 2;
        }
    }

    private void ReserveDoorLanes(CavernChamber chamber)
    {
        int index = Layout.Chambers.IndexOf(chamber);
        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            float s;
            if (tunnel.From == index)
            {
                s = 0f;
            }
            else if (tunnel.To == index)
            {
                s = tunnel.Length;
            }
            else
            {
                continue;
            }

            Vector2 end = tunnel.PointAt(s);
            Vector2 toCenter = chamber.Center - end;
            float length = toCenter.magnitude;
            if (length < 0.5f)
            {
                continue;
            }

            Vector2 direction = toCenter / length;
            for (float d = 0f; d < length * 0.45f; d += 1.5f)
            {
                AddKeepClear(end + direction * d, 1.5f);
            }
        }

        foreach (CavernLadder ladder in Layout.Ladders)
        {
            AddKeepClear(new Vector2(ladder.Foot.x, ladder.Foot.z), 1.4f);
            AddKeepClear(new Vector2(ladder.Top.x, ladder.Top.z), 1.4f);
        }
    }

    private bool FlatEnough(Vector2 spot, float reach)
    {
        if (!Layout.IsOpenAt(spot))
        {
            return false;
        }

        float center = Layout.SampleFloor(spot);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.PI * 0.5f;
            Vector2 probe = spot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
            if (!Layout.IsOpenAt(probe) || Mathf.Abs(Layout.SampleFloor(probe) - center) > 0.45f)
            {
                return false;
            }

            if (Layout.SampleCeiling(probe) - Layout.SampleFloor(probe) < 3.2f)
            {
                return false;
            }
        }

        return true;
    }

    private static readonly Color[] ThemeLight =
    {
        new Color(1f, 0.6f, 0.25f),
        new Color(0.85f, 0.9f, 1f),
        new Color(1f, 0.55f, 0.3f),
        new Color(1f, 0.85f, 0.5f),
        new Color(0.5f, 1f, 0.6f),
        new Color(0.6f, 0.75f, 1f),
        new Color(1f, 0.45f, 0.35f),
        new Color(0.75f, 0.6f, 1f),
        new Color(0.5f, 1f, 0.9f),
        new Color(1f, 0.5f, 0.2f)
    };

    private void BuildAnchorStage(CampTheme theme, Vector2 spot, Vector3 point, float radius)
    {
        Color color = ThemeLight[(int)theme];
        Material rope = RuntimeMaterials.Lit(new Color(0.62f, 0.55f, 0.4f), "Camp_Rope");
        Material shade = RuntimeMaterials.Glow(color, "Camp_HeroLamp" + (int)theme, 1.1f);
        float start = DressRange(0f, Mathf.PI * 2f);
        int posts = 6;
        Vector3[] tops = new Vector3[posts];
        for (int i = 0; i < posts; i++)
        {
            float angle = start + i * Mathf.PI * 2f / posts;
            Vector2 flat = spot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius - 0.15f);
            Vector3 foot = new Vector3(flat.x, Layout.SampleFloor(flat), flat.y);
            Transform post = NewProp("RopePost", foot, 0f);
            Prims.Box(post, "Post", new Vector3(0f, 0.45f, 0f), new Vector3(0.14f, 0.9f, 0.14f), woodMaterial, true);
            FinishProp(post);
            tops[i] = foot + Vector3.up * 0.82f;
        }

        Transform ropes = NewProp("RopeLine", point, 0f);
        for (int i = 0; i < posts; i++)
        {
            Vector3 a = tops[i];
            Vector3 b = tops[(i + 1) % posts];
            if (i == posts - 1)
            {
                continue;
            }

            GameObject line = Prims.Tube(ropes, "Rope", ropes.InverseTransformPoint((a + b) * 0.5f + Vector3.down * 0.06f), new Vector3(0.04f, Vector3.Distance(a, b) * 0.5f, 0.04f), rope);
            line.transform.rotation = Quaternion.FromToRotation(Vector3.up, b - a);
        }

        FinishProp(ropes);
        Vector2 poleFlat = spot + new Vector2(Mathf.Cos(start + Mathf.PI / posts), Mathf.Sin(start + Mathf.PI / posts)) * (radius - 0.1f);
        Vector3 poleFoot = new Vector3(poleFlat.x, Layout.SampleFloor(poleFlat), poleFlat.y);
        float height = Mathf.Min(Layout.SampleCeiling(spot) - point.y - 0.8f, 5f);
        if (height < 3f)
        {
            AddLight(point + Vector3.up * 2.5f, color, radius * 3f, 2.5f);
            return;
        }

        Vector3 toCenter = point - poleFoot;
        toCenter.y = 0f;
        Transform pole = NewProp("HeroLamp", poleFoot, Quaternion.LookRotation(toCenter).eulerAngles.y);
        Prims.Box(pole, "Post", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.2f, height, 0.2f), woodMaterial, true);
        Prims.Box(pole, "Arm", new Vector3(0f, height - 0.1f, toCenter.magnitude * 0.5f), new Vector3(0.14f, 0.14f, toCenter.magnitude + 0.2f), woodMaterial);
        Prims.Box(pole, "Brace", new Vector3(0f, height - 0.6f, 0.4f), new Vector3(0.1f, 0.1f, 1.1f), woodMaterial).transform.localRotation = Quaternion.Euler(-45f, 0f, 0f);
        Prims.Tube(pole, "Chain", new Vector3(0f, height - 0.45f, toCenter.magnitude), new Vector3(0.03f, 0.35f, 0.03f), cableMaterial);
        Prims.Ball(pole, "HeroShade", new Vector3(0f, height - 0.95f, toCenter.magnitude), new Vector3(0.55f, 0.32f, 0.55f), shade);
        FinishProp(pole);
        AddLight(new Vector3(point.x, poleFoot.y + height - 1.2f, point.z), color, radius * 3.2f, 3.2f);
    }

    private static float AnchorRadius(CampTheme theme)
    {
        switch (theme)
        {
            case CampTheme.MessTent:
                return 3.4f;
            case CampTheme.CartGraveyard:
            case CampTheme.OreSorting:
                return 3f;
            default:
                return 2.6f;
        }
    }

    private static Furniture[] FurnitureFor(CampTheme theme)
    {
        switch (theme)
        {
            case CampTheme.DrillBay:
                return new[] { Furniture.Workbench, Furniture.CableDrum, Furniture.ToolWall, Furniture.Barrels, Furniture.CrateStack };
            case CampTheme.OreSorting:
                return new[] { Furniture.OreBin, Furniture.Shelf, Furniture.Sacks, Furniture.CrateStack, Furniture.RockHeap };
            case CampTheme.BunkCamp:
                return new[] { Furniture.Bunk, Furniture.Bunk, Furniture.Lockers, Furniture.Shelf, Furniture.Sacks };
            case CampTheme.MessTent:
                return new[] { Furniture.Shelf, Furniture.Barrels, Furniture.CrateStack, Furniture.Sacks, Furniture.Workbench };
            case CampTheme.GeneratorRoom:
                return new[] { Furniture.CableDrum, Furniture.Barrels, Furniture.Lockers, Furniture.Workbench, Furniture.Shelf };
            case CampTheme.ToolStore:
                return new[] { Furniture.ToolWall, Furniture.Shelf, Furniture.Shelf, Furniture.Lockers, Furniture.CrateStack };
            case CampTheme.CartGraveyard:
                return new[] { Furniture.OreBin, Furniture.RockHeap, Furniture.Barrels, Furniture.CableDrum, Furniture.CrateStack };
            case CampTheme.CrystalGrotto:
                return new[] { Furniture.Shelf, Furniture.CrateStack, Furniture.Workbench, Furniture.RockHeap, Furniture.Sacks };
            case CampTheme.FungusGarden:
                return new[] { Furniture.Planter, Furniture.Planter, Furniture.Shelf, Furniture.Sacks, Furniture.Barrels };
            default:
                return new[] { Furniture.RockHeap, Furniture.RockHeap, Furniture.CrateStack, Furniture.ToolWall, Furniture.Sacks };
        }
    }

    private void TryWallPiece(CavernChamber chamber, float angle, Furniture piece)
    {
        if (!FindWall(chamber, angle, out Vector2 wall, out Vector2 inward))
        {
            return;
        }

        float depth = piece == Furniture.Bunk || piece == Furniture.Workbench ? 1.1f : 0.9f;
        Vector2 spot = wall + inward * (depth * 0.5f + 0.2f);
        float radius = piece == Furniture.Bunk ? 1.3f : 1.1f;
        if (!DecorFits(spot, radius) || !FlatEnough(spot, 0.6f))
        {
            return;
        }

        AddKeepClear(spot, radius);
        Vector3 floorPoint = new Vector3(spot.x, Layout.SampleFloor(spot), spot.y);
        float yaw = Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg;
        BuildFurniture(piece, floorPoint, yaw);
        campPieces += 2;
    }

    private void AddFurnitureLoot(Vector3 surface)
    {
        if (campChamber == null || campChamber.Room == null)
        {
            return;
        }

        FurnitureLootSpots.Add(new FurnitureLootSpot
        {
            Point = surface,
            Deep = Layout.IsDeep(campChamber.Center),
            Hops = campChamber.Room.Hops
        });
    }

    private void BuildFurniture(Furniture piece, Vector3 floorPoint, float yaw)
    {
        switch (piece)
        {
            case Furniture.Shelf:
                BuildShelfUnit(floorPoint, yaw);
                break;
            case Furniture.Workbench:
                BuildWorkbench(floorPoint, yaw);
                break;
            case Furniture.Bunk:
                BuildBunk(floorPoint, yaw);
                break;
            case Furniture.Lockers:
                BuildLockers(floorPoint, yaw);
                break;
            case Furniture.CrateStack:
                BuildCrateStack(floorPoint, yaw);
                break;
            case Furniture.Barrels:
                BuildBarrelGroup(floorPoint);
                break;
            case Furniture.OreBin:
                BuildOreBin(floorPoint, yaw);
                break;
            case Furniture.CableDrum:
                BuildCableDrum(floorPoint, yaw);
                break;
            case Furniture.Sacks:
                BuildSackPile(floorPoint, yaw);
                break;
            case Furniture.Planter:
                BuildPlanter(floorPoint, yaw);
                break;
            case Furniture.RockHeap:
                BuildRockHeap(floorPoint);
                break;
            default:
                BuildToolRack(floorPoint, yaw + 180f);
                break;
        }
    }

    private void BuildShelfUnit(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("Shelf", floorPoint, yaw);
        float width = DressRange(1.6f, 2.2f);
        for (int side = -1; side <= 1; side += 2)
        {
            Prims.Box(prop, "Post", new Vector3(side * width * 0.5f, 1f, 0.3f), new Vector3(0.09f, 2f, 0.09f), woodMaterial);
            Prims.Box(prop, "Post", new Vector3(side * width * 0.5f, 1f, -0.3f), new Vector3(0.09f, 2f, 0.09f), woodMaterial);
        }

        float[] levels = { 0.15f, 0.8f, 1.45f };
        for (int i = 0; i < levels.Length; i++)
        {
            Prims.Box(prop, "Board", new Vector3(0f, levels[i], 0f), new Vector3(width, 0.06f, 0.7f), woodMaterial, true);
            int things = i == levels.Length - 1 ? 0 : 1 + dressRandom.Next(3);
            for (int k = 0; k < things; k++)
            {
                float x = DressRange(-width * 0.4f, width * 0.4f);
                ShelfThing(prop, new Vector3(x, levels[i] + 0.03f, DressRange(-0.15f, 0.15f)));
            }
        }

        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(0f, 1.5f, 0f)));
    }

    private void ShelfThing(Transform parent, Vector3 basePoint)
    {
        switch (dressRandom.Next(5))
        {
            case 0:
                Prims.Tube(parent, "Jar", basePoint + Vector3.up * 0.14f, new Vector3(0.16f, 0.14f, 0.16f), metalMaterial);
                break;
            case 1:
                Prims.Box(parent, "Box", basePoint + Vector3.up * 0.13f, new Vector3(0.35f, 0.26f, 0.28f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, DressRange(-20f, 20f), 0f);
                break;
            case 2:
                Prims.Box(parent, "Papers", basePoint + Vector3.up * 0.04f, new Vector3(0.3f, 0.08f, 0.22f), paperMaterial).transform.localRotation = Quaternion.Euler(0f, DressRange(-30f, 30f), 0f);
                break;
            case 3:
                Prims.Tube(parent, "Can", basePoint + Vector3.up * 0.1f, new Vector3(0.12f, 0.1f, 0.12f), rustMaterial);
                break;
            default:
                Prims.Ball(parent, "Ore", basePoint + Vector3.up * 0.1f, new Vector3(0.26f, 0.2f, 0.24f), boulderMaterial);
                break;
        }
    }

    private void BuildWorkbench(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("Workbench", floorPoint, yaw);
        Prims.Box(prop, "Top", new Vector3(0f, 0.9f, 0f), new Vector3(2.2f, 0.1f, 0.9f), woodMaterial, true);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Prims.Box(prop, "Leg", new Vector3(sx * 0.98f, 0.43f, sz * 0.36f), new Vector3(0.1f, 0.86f, 0.1f), woodMaterial);
            }
        }

        Prims.Box(prop, "Undershelf", new Vector3(0f, 0.25f, 0f), new Vector3(2f, 0.05f, 0.75f), woodMaterial);
        Prims.Box(prop, "Vice", new Vector3(0.8f, 1.05f, -0.3f), new Vector3(0.25f, 0.2f, 0.2f), metalMaterial);
        Prims.Box(prop, "Hammer", new Vector3(-0.4f, 0.98f, -0.15f), new Vector3(0.45f, 0.05f, 0.05f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
        Prims.Box(prop, "Papers", new Vector3(0.1f, 0.97f, 0.15f), new Vector3(0.35f, 0.02f, 0.26f), paperMaterial).transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
        Prims.Tube(prop, "Mug", new Vector3(-0.85f, 1.02f, 0.2f), new Vector3(0.1f, 0.07f, 0.1f), metalMaterial);
        if (dressRandom.Next(2) == 0)
        {
            Prims.Box(prop, "Toolbox", new Vector3(0f, 0.38f, 0f), new Vector3(0.6f, 0.22f, 0.3f), paintMaterial);
        }

        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(0.3f, 0.98f, 0f)));
    }

    private void BuildBunk(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("Bunk", floorPoint, yaw);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Prims.Box(prop, "Post", new Vector3(sx * 1f, 0.9f, sz * 0.42f), new Vector3(0.09f, 1.8f, 0.09f), metalMaterial);
            }
        }

        float[] levels = { 0.4f, 1.35f };
        foreach (float level in levels)
        {
            Prims.Box(prop, "Frame", new Vector3(0f, level, 0f), new Vector3(2.05f, 0.08f, 0.9f), metalMaterial, true);
            Prims.Box(prop, "Mattress", new Vector3(0f, level + 0.1f, 0f), new Vector3(1.9f, 0.12f, 0.8f), canvasMaterial);
            Prims.Box(prop, "Blanket", new Vector3(DressRange(0f, 0.4f), level + 0.17f, 0f), new Vector3(1.1f, 0.06f, 0.84f), blanketMaterial).transform.localRotation = Quaternion.Euler(0f, DressRange(-8f, 8f), 0f);
            Prims.Box(prop, "Pillow", new Vector3(-0.75f, level + 0.2f, 0f), new Vector3(0.3f, 0.1f, 0.5f), paperMaterial);
        }

        Prims.Box(prop, "Boots", new Vector3(0.6f, 0.08f, -0.55f), new Vector3(0.3f, 0.16f, 0.25f), cableMaterial);
        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(0.3f, 1.55f, 0f)));
    }

    private void BuildLockers(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("Lockers", floorPoint, yaw);
        int count = 2 + dressRandom.Next(2);
        for (int i = 0; i < count; i++)
        {
            float x = (i - (count - 1) * 0.5f) * 0.62f;
            Prims.Box(prop, "Locker", new Vector3(x, 0.95f, 0f), new Vector3(0.58f, 1.9f, 0.55f), metalMaterial, true);
            Prims.Box(prop, "Vent", new Vector3(x, 1.6f, -0.28f), new Vector3(0.36f, 0.12f, 0.02f), cableMaterial);
            bool open = dressRandom.Next(3) == 0;
            GameObject door = Prims.Box(prop, "Door", new Vector3(x + (open ? -0.35f : 0f), 0.95f, open ? -0.5f : -0.29f), new Vector3(0.54f, 1.82f, 0.03f), rustMaterial);
            if (open)
            {
                door.transform.localRotation = Quaternion.Euler(0f, 70f, 0f);
            }
        }

        FinishProp(prop);
    }

    private void BuildCrateStack(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("CrateStack", floorPoint, yaw);
        int count = 2 + dressRandom.Next(3);
        float topY = 0f;
        for (int i = 0; i < count; i++)
        {
            float size = DressRange(0.7f, 1f);
            bool stack = i > 0 && i % 2 == 1;
            Vector3 local = stack ? new Vector3(DressRange(-0.15f, 0.15f), topY + size * 0.5f, DressRange(-0.15f, 0.15f)) : new Vector3(i * 0.55f - 0.4f, size * 0.5f, DressRange(-0.2f, 0.2f));
            GameObject crate = Prims.Box(prop, "Crate", local, new Vector3(size, size, size), woodMaterial, true);
            crate.transform.localRotation = Quaternion.Euler(0f, DressRange(-15f, 15f), 0f);
            Prims.Box(crate.transform, "Strap", Vector3.zero, new Vector3(1.04f, 0.12f, 1.04f), metalMaterial);
            topY = stack ? 0f : size;
        }

        FinishProp(prop);
        campPieces++;
    }

    private void BuildBarrelGroup(Vector3 floorPoint)
    {
        int count = 2 + dressRandom.Next(2);
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.1f + DressRange(0f, 0.5f);
            BuildBarrel(floorPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.5f);
        }

        if (dressRandom.Next(3) == 0)
        {
            Transform fallen = NewProp("FallenBarrel", floorPoint + new Vector3(0.9f, 0f, 0.6f), DressRange(0f, 360f));
            Prims.Tube(fallen, "Drum", new Vector3(0f, 0.4f, 0f), new Vector3(0.8f, 0.55f, 0.8f), rustMaterial, true).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            FinishProp(fallen);
        }
    }

    private void BuildOreBin(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("OreBin", floorPoint, yaw);
        Prims.Box(prop, "Floor", new Vector3(0f, 0.08f, 0f), new Vector3(1.8f, 0.16f, 1f), woodMaterial, true);
        Prims.Box(prop, "Back", new Vector3(0f, 0.55f, 0.46f), new Vector3(1.8f, 1f, 0.08f), woodMaterial, true);
        Prims.Box(prop, "SideL", new Vector3(-0.88f, 0.45f, 0f), new Vector3(0.08f, 0.8f, 1f), woodMaterial, true);
        Prims.Box(prop, "SideR", new Vector3(0.88f, 0.45f, 0f), new Vector3(0.08f, 0.8f, 1f), woodMaterial, true);
        Prims.Box(prop, "Front", new Vector3(0f, 0.25f, -0.46f), new Vector3(1.8f, 0.4f, 0.08f), woodMaterial, true);
        for (int i = 0; i < 6; i++)
        {
            Prims.Ball(prop, "Ore", new Vector3(DressRange(-0.6f, 0.6f), DressRange(0.3f, 0.55f), DressRange(-0.25f, 0.3f)), Vector3.one * DressRange(0.3f, 0.5f), boulderMaterial);
        }

        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(0f, 0.75f, 0f)));
    }

    private void BuildCableDrum(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("CableDrum", floorPoint, yaw);
        Prims.Tube(prop, "FlangeA", new Vector3(-0.4f, 0.65f, 0f), new Vector3(1.3f, 0.04f, 1.3f), woodMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Prims.Tube(prop, "FlangeB", new Vector3(0.4f, 0.65f, 0f), new Vector3(1.3f, 0.04f, 1.3f), woodMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Prims.Tube(prop, "Coil", new Vector3(0f, 0.65f, 0f), new Vector3(0.95f, 0.38f, 0.95f), cableMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Prims.Box(prop, "LooseEnd", new Vector3(0.2f, 0.04f, -0.9f), new Vector3(0.06f, 0.06f, 1.2f), cableMaterial).transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
        FinishProp(prop);
    }

    private void BuildSackPile(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("Sacks", floorPoint, yaw);
        int count = 3 + dressRandom.Next(3);
        for (int i = 0; i < count; i++)
        {
            bool top = i >= 3;
            Vector3 local = top ? new Vector3(DressRange(-0.3f, 0.3f), 0.6f, DressRange(-0.1f, 0.1f)) : new Vector3((i - 1) * 0.55f, 0.22f, DressRange(-0.1f, 0.1f));
            Prims.Ball(prop, "Sack", local * 0.85f, new Vector3(0.5f, 0.32f, 0.65f), sackMaterial, !top).transform.localRotation = Quaternion.Euler(0f, DressRange(-25f, 25f), 0f);
        }

        FinishProp(prop);
        campPieces++;
    }

    private void BuildPlanter(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("Planter", floorPoint, yaw);
        Prims.Box(prop, "Trough", new Vector3(0f, 0.3f, 0f), new Vector3(2f, 0.6f, 0.8f), woodMaterial, true);
        Prims.Box(prop, "Soil", new Vector3(0f, 0.58f, 0f), new Vector3(1.85f, 0.06f, 0.68f), soilMaterial);
        int caps = 4 + dressRandom.Next(4);
        for (int i = 0; i < caps; i++)
        {
            float x = DressRange(-0.8f, 0.8f);
            float z = DressRange(-0.25f, 0.25f);
            float height = DressRange(0.15f, 0.5f);
            Prims.Tube(prop, "Stem", new Vector3(x, 0.6f + height * 0.5f, z), new Vector3(0.05f, height * 0.5f, 0.05f), paperMaterial);
            Prims.Ball(prop, "Cap", new Vector3(x, 0.62f + height, z), new Vector3(0.26f, 0.12f, 0.26f), mushroomMaterial);
        }

        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(0f, 0.7f, 0f)));
    }

    private void BuildRockHeap(Vector3 floorPoint)
    {
        Transform prop = NewProp("RockHeap", floorPoint, DressRange(0f, 360f));
        int count = 4 + dressRandom.Next(4);
        for (int i = 0; i < count; i++)
        {
            float size = DressRange(0.4f, 1.1f);
            Prims.Box(prop, "Rubble", new Vector3(DressRange(-0.8f, 0.8f), size * 0.35f, DressRange(-0.8f, 0.8f)), new Vector3(size, size * 0.75f, size), boulderMaterial, size > 0.8f).transform.localRotation = Quaternion.Euler(DressRange(-20f, 20f), DressRange(0f, 360f), DressRange(-20f, 20f));
        }

        if (dressRandom.Next(2) == 0)
        {
            Prims.Box(prop, "Beam", new Vector3(0f, 0.5f, 0f), new Vector3(0.22f, 0.22f, 2.6f), woodMaterial).transform.localRotation = Quaternion.Euler(DressRange(10f, 25f), DressRange(0f, 360f), 0f);
        }

        FinishProp(prop);
        campPieces++;
    }

    private void BuildAnchor(CampTheme theme, Vector3 point, float yaw)
    {
        switch (theme)
        {
            case CampTheme.DrillBay:
                BuildDrillRig(point, yaw);
                break;
            case CampTheme.OreSorting:
                BuildSortingTable(point, yaw);
                break;
            case CampTheme.BunkCamp:
                BuildCampfire(point);
                BuildTent(point + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 2.4f), yaw);
                break;
            case CampTheme.MessTent:
                BuildMessTable(point, yaw);
                break;
            case CampTheme.GeneratorRoom:
                BuildGenerator(point, yaw);
                break;
            case CampTheme.ToolStore:
                BuildSortingTable(point, yaw);
                break;
            case CampTheme.CartGraveyard:
                BuildCartLine(point, yaw);
                break;
            case CampTheme.CrystalGrotto:
                BuildCrystalCluster(point, CrystalColors[dressRandom.Next(CrystalColors.Length)], true);
                BuildCrateStack(point + Quaternion.Euler(0f, yaw, 0f) * new Vector3(1.8f, 0f, 0f), yaw);
                break;
            case CampTheme.FungusGarden:
                BuildPlanter(point, yaw);
                BuildPlanter(point + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 1.4f), yaw);
                break;
            default:
                BuildCollapsedSupport(point, yaw);
                break;
        }
    }

    private void BuildDrillRig(Vector3 point, float yaw)
    {
        Transform prop = NewProp("DrillRig", point, yaw);
        Prims.Box(prop, "Skid", new Vector3(0f, 0.15f, 0f), new Vector3(2.4f, 0.3f, 1.6f), metalMaterial, true);
        Prims.Box(prop, "Engine", new Vector3(-0.5f, 0.7f, 0f), new Vector3(1f, 0.8f, 1.1f), paintMaterial, true);
        Prims.Box(prop, "Mast", new Vector3(0.6f, 1.6f, 0f), new Vector3(0.22f, 2.8f, 0.22f), metalMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
        Prims.Tube(prop, "Bit", new Vector3(0.95f, 0.45f, 0f), new Vector3(0.18f, 0.45f, 0.18f), rustMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
        Prims.Tube(prop, "Hose", new Vector3(-0.5f, 0.35f, -0.9f), new Vector3(0.12f, 0.6f, 0.12f), cableMaterial).transform.localRotation = Quaternion.Euler(90f, 30f, 0f);
        for (int i = 0; i < 3; i++)
        {
            Prims.Tube(prop, "SpareBit", new Vector3(-1.6f, 0.08f, -0.5f + i * 0.3f), new Vector3(0.12f, 0.7f, 0.12f), rustMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(-0.5f, 1.2f, 0f)));
    }

    private void BuildSortingTable(Vector3 point, float yaw)
    {
        Transform prop = NewProp("SortingTable", point, yaw);
        Prims.Box(prop, "Top", new Vector3(0f, 0.95f, 0f), new Vector3(3.2f, 0.1f, 1.3f), woodMaterial, true);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Prims.Box(prop, "Leg", new Vector3(sx * 1.45f, 0.45f, sz * 0.55f), new Vector3(0.12f, 0.9f, 0.12f), woodMaterial);
            }
        }

        Prims.Box(prop, "Rim", new Vector3(0f, 1.05f, 0.62f), new Vector3(3.2f, 0.12f, 0.06f), woodMaterial);
        for (int i = 0; i < 3; i++)
        {
            float x = -1.1f + i * 1.1f;
            Prims.Tube(prop, "Tray", new Vector3(x, 1.03f, 0.1f), new Vector3(0.6f, 0.05f, 0.6f), metalMaterial);
            Prims.Ball(prop, "Ore", new Vector3(x + 0.1f, 1.12f, 0.05f), new Vector3(0.24f, 0.18f, 0.2f), boulderMaterial);
        }

        Prims.Box(prop, "Ledger", new Vector3(1.2f, 1.02f, -0.4f), new Vector3(0.4f, 0.04f, 0.3f), paperMaterial).transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
        Prims.Tube(prop, "Bucket", new Vector3(-1.8f, 0.25f, -0.6f), new Vector3(0.4f, 0.25f, 0.4f), metalMaterial, true);
        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(0.6f, 1.05f, -0.2f)));
    }

    private void BuildMessTable(Vector3 point, float yaw)
    {
        Transform prop = NewProp("MessTent", point, yaw);
        Prims.Box(prop, "Table", new Vector3(0f, 0.8f, 0f), new Vector3(3f, 0.08f, 1.1f), woodMaterial, true);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Prims.Box(prop, "Trestle", new Vector3(sx * 1.2f, 0.4f, 0f), new Vector3(0.1f, 0.8f, 0.9f), woodMaterial);
            Prims.Box(prop, "Bench", new Vector3(0f, 0.45f, sx * 0.95f), new Vector3(2.8f, 0.07f, 0.35f), woodMaterial, true);
            Prims.Box(prop, "BenchLeg", new Vector3(-1.2f, 0.22f, sx * 0.95f), new Vector3(0.08f, 0.44f, 0.3f), woodMaterial);
            Prims.Box(prop, "BenchLeg", new Vector3(1.2f, 0.22f, sx * 0.95f), new Vector3(0.08f, 0.44f, 0.3f), woodMaterial);
        }

        for (int i = 0; i < 5; i++)
        {
            Vector3 at = new Vector3(DressRange(-1.3f, 1.3f), 0.86f, DressRange(-0.35f, 0.35f));
            if (dressRandom.Next(2) == 0)
            {
                Prims.Tube(prop, "Plate", at, new Vector3(0.3f, 0.015f, 0.3f), metalMaterial);
            }
            else
            {
                Prims.Tube(prop, "Mug", at + Vector3.up * 0.06f, new Vector3(0.1f, 0.07f, 0.1f), metalMaterial);
            }
        }

        Prims.Tube(prop, "Pot", new Vector3(0.4f, 0.98f, 0.1f), new Vector3(0.45f, 0.17f, 0.45f), rustMaterial);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Prims.Tube(prop, "Pole", new Vector3(sx * 1.8f, 1.4f, sz * 1.5f), new Vector3(0.08f, 1.4f, 0.08f), woodMaterial);
            }
        }

        Prims.Box(prop, "Canopy", new Vector3(0f, 2.82f, 0f), new Vector3(3.9f, 0.05f, 3.3f), canvasMaterial);
        Prims.Box(prop, "Lamp", new Vector3(0f, 2.5f, 0f), new Vector3(0.3f, 0.3f, 0.3f), metalMaterial);
        Prims.Ball(prop, "Bulb", new Vector3(0f, 2.3f, 0f), new Vector3(0.26f, 0.3f, 0.26f), oilMaterial);
        Prims.Box(prop, "Cord", new Vector3(0f, 2.66f, 0f), new Vector3(0.03f, 0.3f, 0.03f), cableMaterial);
        FinishProp(prop);
        AddLight(point + Vector3.up * 2.1f, oilColor, 13f, 4.5f);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(-0.8f, 0.88f, 0f)));
    }

    private void BuildGenerator(Vector3 point, float yaw)
    {
        Transform prop = NewProp("Generator", point, yaw);
        Prims.Box(prop, "Base", new Vector3(0f, 0.15f, 0f), new Vector3(2.6f, 0.3f, 1.4f), metalMaterial, true);
        Prims.Tube(prop, "Tank", new Vector3(-0.5f, 0.85f, 0f), new Vector3(1f, 0.7f, 1f), paintMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Prims.Box(prop, "Motor", new Vector3(0.75f, 0.8f, 0f), new Vector3(0.9f, 1f, 1.1f), rustMaterial, true);
        Prims.Tube(prop, "Exhaust", new Vector3(0.9f, 1.7f, 0.3f), new Vector3(0.14f, 0.5f, 0.14f), cableMaterial);
        Prims.Box(prop, "Panel", new Vector3(0.75f, 1f, -0.57f), new Vector3(0.5f, 0.4f, 0.04f), cableMaterial);
        Prims.Ball(prop, "Indicator", new Vector3(0.6f, 1.08f, -0.6f), new Vector3(0.08f, 0.08f, 0.04f), redGlowMaterial);
        for (int i = 0; i < 3; i++)
        {
            Prims.Box(prop, "Cable", new Vector3(1.6f + i * 0.5f, 0.04f, -0.2f + i * 0.25f), new Vector3(0.06f, 0.06f, 1.4f), cableMaterial).transform.localRotation = Quaternion.Euler(0f, 30f + i * 25f, 0f);
        }

        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(0.75f, 1.35f, 0f)));
    }

    private void BuildCartLine(Vector3 point, float yaw)
    {
        Transform prop = NewProp("CartStub", point, yaw);
        for (int side = -1; side <= 1; side += 2)
        {
            Prims.Box(prop, "Rail", new Vector3(side * 0.5f, 0.08f, 0f), new Vector3(0.08f, 0.1f, 5.4f), metalMaterial);
        }

        for (int i = 0; i < 9; i++)
        {
            Prims.Box(prop, "Tie", new Vector3(0f, 0.03f, -2.4f + i * 0.6f), new Vector3(1.4f, 0.08f, 0.22f), woodMaterial);
        }

        Prims.Box(prop, "Bumper", new Vector3(0f, 0.4f, 2.75f), new Vector3(1.4f, 0.6f, 0.3f), woodMaterial, true);
        FinishProp(prop);
        BuildBrokenCart(point + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -1.2f), yaw + 90f);
        Transform cart = NewProp("OreCart", point + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 1.4f), yaw);
        Prims.Box(cart, "Bed", new Vector3(0f, 0.75f, 0f), new Vector3(1.1f, 0.7f, 1.6f), rustMaterial, true);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Prims.Tube(cart, "Wheel", new Vector3(sx * 0.5f, 0.28f, sz * 0.5f), new Vector3(0.45f, 0.05f, 0.45f), metalMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }

        Prims.Ball(cart, "Ore", new Vector3(0f, 1.15f, 0f), new Vector3(0.9f, 0.4f, 1.3f), boulderMaterial);
        FinishProp(cart);
        AddFurnitureLoot(cart.TransformPoint(new Vector3(0f, 1.3f, 0f)));
    }

    private void BuildCollapsedSupport(Vector3 point, float yaw)
    {
        Transform prop = NewProp("CollapsedDig", point, yaw);
        Prims.Box(prop, "PostL", new Vector3(-1.3f, 1.3f, 0f), new Vector3(0.28f, 2.6f, 0.28f), woodMaterial, true);
        Prims.Box(prop, "PostR", new Vector3(1.4f, 0.9f, 0.2f), new Vector3(0.28f, 1.8f, 0.28f), woodMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
        Prims.Box(prop, "Cap", new Vector3(0.1f, 1.9f, 0f), new Vector3(3.2f, 0.28f, 0.28f), woodMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        for (int i = 0; i < 6; i++)
        {
            float size = DressRange(0.5f, 1.2f);
            Prims.Box(prop, "Rubble", new Vector3(DressRange(0f, 1.8f), size * 0.35f, DressRange(-0.8f, 0.8f)), new Vector3(size, size * 0.7f, size), boulderMaterial, size > 0.8f).transform.localRotation = Quaternion.Euler(DressRange(-15f, 15f), DressRange(0f, 360f), DressRange(-15f, 15f));
        }

        Prims.Box(prop, "Shovel", new Vector3(-0.6f, 0.05f, -0.9f), new Vector3(0.06f, 0.06f, 1.3f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
        Prims.Box(prop, "Blade", new Vector3(-0.2f, 0.05f, -0.45f), new Vector3(0.28f, 0.04f, 0.32f), metalMaterial).transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
        Prims.Ball(prop, "Helmet", new Vector3(-1.6f, 0.12f, -0.6f), new Vector3(0.36f, 0.24f, 0.4f), paintMaterial);
        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(-0.8f, 0.3f, 0.6f)));
    }

    private void ScatterAround(CampTheme theme, Vector3 center, float radius, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = DressRange(0f, Mathf.PI * 2f);
            Vector2 flat = new Vector2(center.x, center.z) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius + DressRange(0.4f, 1.4f));
            if (!Layout.IsOpenAt(flat) || DistanceToTunnels(flat) < 1.5f || InTrainCorridor(flat, 1.5f))
            {
                continue;
            }

            float floor = Layout.SampleFloor(flat);
            if (Mathf.Abs(floor - center.y) > 0.5f)
            {
                continue;
            }

            Transform prop = NewProp("Scatter", new Vector3(flat.x, floor, flat.y), DressRange(0f, 360f));
            switch ((dressRandom.Next(6) + (int)theme) % 6)
            {
                case 0:
                    Prims.Tube(prop, "Bucket", new Vector3(0f, 0.22f, 0f), new Vector3(0.38f, 0.22f, 0.38f), metalMaterial, true);
                    break;
                case 1:
                    Prims.Box(prop, "Pickaxe", new Vector3(0f, 0.05f, 0f), new Vector3(0.06f, 0.06f, 1f), woodMaterial);
                    Prims.Box(prop, "PickHead", new Vector3(0f, 0.06f, 0.48f), new Vector3(0.7f, 0.07f, 0.08f), metalMaterial);
                    break;
                case 2:
                    Prims.Ball(prop, "Helmet", new Vector3(0f, 0.12f, 0f), new Vector3(0.36f, 0.24f, 0.4f), paintMaterial);
                    Prims.Tube(prop, "HelmetLamp", new Vector3(0f, 0.2f, 0.19f), new Vector3(0.09f, 0.03f, 0.09f), metalMaterial).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case 3:
                    Prims.Box(prop, "Papers", new Vector3(0f, 0.02f, 0f), new Vector3(0.4f, 0.03f, 0.3f), paperMaterial);
                    Prims.Tube(prop, "Bottle", new Vector3(0.3f, 0.15f, 0.1f), new Vector3(0.09f, 0.15f, 0.09f), metalMaterial);
                    break;
                case 4:
                    Prims.Ball(prop, "Sack", new Vector3(0f, 0.22f, 0f), new Vector3(0.6f, 0.45f, 0.8f), sackMaterial, true);
                    break;
                default:
                    Prims.Box(prop, "Crate", new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.6f, 0.6f), woodMaterial, true);
                    Prims.Tube(prop, "Lantern", new Vector3(0f, 0.72f, 0f), new Vector3(0.14f, 0.12f, 0.14f), metalMaterial);
                    break;
            }

            FinishProp(prop);
            campPieces++;
        }
    }

    private void BuildRoomLight(CavernChamber chamber, CampTheme theme, bool hasAnchor, Vector3 anchorPoint)
    {
        int lights = chamber.InnerRadius > 9f ? 2 : 1;
        float range = Mathf.Clamp(chamber.InnerRadius * 1.4f, 12f, 20f);
        for (int i = 0; i < lights; i++)
        {
            Vector3 floorPoint;
            if (i == 0 && hasAnchor)
            {
                Vector2 offset = new Vector2(DressRange(-1f, 1f), DressRange(-1f, 1f)).normalized * 2.6f;
                Vector2 flat = new Vector2(anchorPoint.x, anchorPoint.z) + offset;
                if (!CampFits(flat, 0.6f) || Mathf.Abs(Layout.SampleFloor(flat) - anchorPoint.y) > 0.5f)
                {
                    if (!PickCampSpot(chamber, 0.6f, 0.8f, out flat))
                    {
                        continue;
                    }
                }
                else
                {
                    AddKeepClear(flat, 0.6f);
                }

                floorPoint = new Vector3(flat.x, Layout.SampleFloor(flat), flat.y);
            }
            else
            {
                if (!PickCampSpot(chamber, 0.8f, 0.8f, out Vector2 flat))
                {
                    continue;
                }

                AddKeepClear(flat, 0.8f);
                floorPoint = new Vector3(flat.x, Layout.SampleFloor(flat), flat.y);
            }

            BuildTripodLamp(floorPoint, DressRange(0f, 360f), theme == CampTheme.CrystalGrotto || theme == CampTheme.FungusGarden ? new Color(0.75f, 0.9f, 1f) : oilColor, range);
            campPieces++;
        }
    }

    private void BuildTripodLamp(Vector3 floorPoint, float yaw, Color color, float range)
    {
        Transform prop = NewProp("TripodLamp", floorPoint, yaw);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 120f;
            GameObject leg = Prims.Tube(prop, "Leg", Vector3.zero, new Vector3(0.09f, 1.15f, 0.09f), cableMaterial);
            leg.transform.localPosition = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 1.1f, 0.34f);
            leg.transform.localRotation = Quaternion.Euler(0f, angle, 0f) * Quaternion.Euler(-17f, 0f, 0f);
        }

        Prims.Box(prop, "Hub", new Vector3(0f, 2.2f, 0f), new Vector3(0.22f, 0.14f, 0.22f), cableMaterial);
        Prims.Tube(prop, "Mast", new Vector3(0f, 2.35f, 0f), new Vector3(0.09f, 0.2f, 0.09f), cableMaterial);
        Prims.Box(prop, "Head", new Vector3(0f, 2.6f, 0f), new Vector3(0.5f, 0.38f, 0.3f), paintMaterial);
        Prims.Box(prop, "Lens", new Vector3(0f, 2.6f, -0.16f), new Vector3(0.4f, 0.28f, 0.03f), lampLensMaterial);
        FinishProp(prop);
        AddLight(floorPoint + Vector3.up * 2.4f, color, range, 5.5f);
    }

    private void BuildThemeSign(CavernChamber chamber, CampTheme theme)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            if (!FindWall(chamber, DressRange(0f, Mathf.PI * 2f), out Vector2 wall, out Vector2 inward))
            {
                continue;
            }

            Vector2 spot = wall + inward * 0.4f;
            if (!DecorFits(spot, 0.5f))
            {
                continue;
            }

            AddKeepClear(spot, 0.5f);
            float yaw = Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg;
            BuildSign(new Vector3(spot.x, Layout.SampleFloor(spot), spot.y), yaw + 180f, ThemeSigns[(int)theme]);
            campPieces++;
            return;
        }
    }

    private void BuildStationYard(CavernChamber station, bool start)
    {
        if (station == null || station.Room == null || station.OpenSky || Layout.MainRailPoints.Count < 2)
        {
            return;
        }

        KitRoom room = station.Room;
        float direction = start ? -1f : 1f;
        float railEnd = start ? -12f : RoomKitEnd;
        Vector2 origin = room.ToWorld(Vector2.zero);
        Vector2 axis = room.ToWorld(new Vector2(direction, 0f)) - origin;
        Vector2 side = new Vector2(-axis.y, axis.x);
        Vector2 endFlat = room.ToWorld(new Vector2(railEnd, 0f));
        float floor = Layout.SampleFloor(endFlat);

        float wallU = 1.5f;
        for (float u = 1.5f; u < 12f; u += 0.5f)
        {
            if (!Layout.IsOpenAt(endFlat + axis * u))
            {
                break;
            }

            wallU = u;
        }

        wallU -= 0.7f;
        if (wallU < 1.8f)
        {
            return;
        }

        float yaw = Mathf.Atan2(-axis.x, -axis.y) * Mathf.Rad2Deg;
        Transform yard = NewProp(start ? "StationYardStart" : "StationYardEnd", new Vector3(endFlat.x, floor, endFlat.y), yaw);
        Material plank = woodMaterial;

        int boardIndex = 0;
        for (float z = -13f; z <= 13f; z += 1.1f, boardIndex++)
        {
            Vector2 flat = endFlat + axis * wallU + side * z;
            if (!Layout.IsOpenAt(flat) || DistanceToTunnels(flat) < 0.6f)
            {
                continue;
            }

            float ground = Layout.SampleFloor(flat);
            float height = Mathf.Min(3.4f, Layout.SampleCeiling(flat) - ground - 0.3f);
            if (height < 1.5f || Mathf.Abs(ground - floor) > 1.5f)
            {
                continue;
            }

            GameObject board = Prims.Box(yard, "BackWallBoard", Vector3.zero, new Vector3(1.14f, height, 0.12f), plank, true);
            board.transform.SetPositionAndRotation(new Vector3(flat.x, ground + height * 0.5f, flat.y), Quaternion.Euler(0f, yaw, DressRange(-1.5f, 1.5f)));
            if (boardIndex % 2 == 0)
            {
                GameObject post = Prims.Box(yard, "BackWallPost", Vector3.zero, new Vector3(0.22f, height + 0.2f, 0.22f), plank, true);
                post.transform.SetPositionAndRotation(new Vector3(flat.x, ground + (height + 0.2f) * 0.5f, flat.y) - new Vector3(axis.x, 0f, axis.y) * 0.15f, Quaternion.Euler(0f, yaw, 0f));
            }
        }

        Vector2 portal = endFlat + axis * (wallU - 0.25f);
        Transform gate = NewProp("SealedTunnel", new Vector3(portal.x, floor, portal.y), yaw + 180f);
        Prims.Box(gate, "PostL", new Vector3(-1.9f, 1.9f, 0f), new Vector3(0.32f, 3.8f, 0.32f), plank, true);
        Prims.Box(gate, "PostR", new Vector3(1.9f, 1.9f, 0f), new Vector3(0.32f, 3.8f, 0.32f), plank, true);
        Prims.Box(gate, "Cap", new Vector3(0f, 3.9f, 0f), new Vector3(4.4f, 0.36f, 0.36f), plank, true);
        Prims.Box(gate, "BoardA", new Vector3(0f, 1.6f, -0.12f), new Vector3(4.2f, 0.32f, 0.08f), plank).transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
        Prims.Box(gate, "BoardB", new Vector3(0f, 1.6f, -0.14f), new Vector3(4.2f, 0.32f, 0.08f), plank).transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
        Prims.Box(gate, "BoardC", new Vector3(0f, 2.9f, -0.16f), new Vector3(3.6f, 0.3f, 0.08f), plank).transform.localRotation = Quaternion.Euler(0f, 0f, 4f);
        Prims.Box(gate, "Warning", new Vector3(0f, 3.45f, -0.22f), new Vector3(2.2f, 0.4f, 0.04f), paintMaterial);
        TextMesh label = Prims.Label(gate, "Text", new Vector3(0f, 3.45f, -0.25f), 0.014f, new Color(0.1f, 0.08f, 0.05f), "OLD LINE - SEALED");
        label.transform.localRotation = Quaternion.identity;
        for (int i = 0; i < 4; i++)
        {
            Prims.Box(gate, "Rubble", new Vector3(DressRange(-1.4f, 1.4f), 0.2f, DressRange(-0.6f, -0.2f)), Vector3.one * DressRange(0.35f, 0.6f), boulderMaterial).transform.localRotation = Quaternion.Euler(DressRange(0f, 40f), DressRange(0f, 360f), 0f);
        }

        FinishProp(gate);

        float stubLength = Mathf.Max(0f, wallU - 0.6f);
        if (stubLength > 0.8f)
        {
            Vector2 stubMid = endFlat + axis * (stubLength * 0.5f + 0.2f);
            Transform stub = NewProp("RailStub", new Vector3(stubMid.x, floor, stubMid.y), yaw);
            for (int k = -1; k <= 1; k += 2)
            {
                Prims.Box(stub, "OldRail", new Vector3(k * 0.72f, 0.07f, 0f), new Vector3(0.09f, 0.1f, stubLength), rustMaterial);
            }

            for (float t = -stubLength * 0.5f + 0.3f; t < stubLength * 0.5f; t += 0.7f)
            {
                Prims.Box(stub, "Tie", new Vector3(0f, 0.03f, t), new Vector3(1.9f, 0.08f, 0.24f), woodMaterial);
            }

            FinishProp(stub);
        }

        AddKeepClear(portal, 2.4f);
        float midU = Mathf.Clamp(wallU * 0.5f, 1f, wallU - 1.2f);
        foreach (float lateral in new[] { 5.5f, -5.5f, 8.5f, -8.5f })
        {
            Vector2 spot = endFlat + axis * midU + side * lateral;
            if (!DecorFits(spot, 1.3f) || !FlatEnough(spot, 0.8f))
            {
                continue;
            }

            AddKeepClear(spot, 1.3f);
            Vector3 point = new Vector3(spot.x, Layout.SampleFloor(spot), spot.y);
            int pick = Mathf.Abs(Mathf.RoundToInt(lateral));
            if (pick == 5 && lateral > 0f)
            {
                BuildStationBooth(point, yaw + 180f);
            }
            else if (pick == 5)
            {
                BuildNoticeBoard(point, yaw + 180f);
            }
            else
            {
                BuildBench(point, yaw + 180f);
            }
        }
    }

    private const float RoomKitEnd = 9f;

    private void BuildStationBooth(Vector3 point, float yaw)
    {
        Transform prop = NewProp("StationBooth", point, yaw);
        Prims.Box(prop, "Back", new Vector3(0f, 1.2f, 0.9f), new Vector3(2.2f, 2.4f, 0.1f), woodMaterial, true);
        Prims.Box(prop, "SideL", new Vector3(-1.05f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 1.9f), woodMaterial, true);
        Prims.Box(prop, "SideR", new Vector3(1.05f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 1.9f), woodMaterial, true);
        Prims.Box(prop, "Counter", new Vector3(0f, 1f, -0.85f), new Vector3(2.2f, 0.12f, 0.4f), woodMaterial, true);
        Prims.Box(prop, "Front", new Vector3(0f, 0.5f, -0.9f), new Vector3(2.2f, 1f, 0.1f), woodMaterial, true);
        Prims.Box(prop, "Roof", new Vector3(0f, 2.5f, -0.1f), new Vector3(2.6f, 0.12f, 2.4f), rustMaterial).transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
        Prims.Box(prop, "Stool", new Vector3(0.3f, 0.35f, 0.2f), new Vector3(0.4f, 0.7f, 0.4f), metalMaterial);
        Prims.Box(prop, "Ledger", new Vector3(-0.4f, 1.08f, -0.85f), new Vector3(0.4f, 0.04f, 0.3f), paperMaterial);
        Prims.Box(prop, "Board", new Vector3(0f, 2.15f, -1f), new Vector3(1.6f, 0.36f, 0.05f), paintMaterial);
        TextMesh label = Prims.Label(prop, "Text", new Vector3(0f, 2.15f, -1.04f), 0.012f, new Color(0.1f, 0.08f, 0.05f), "STATION");
        label.transform.localRotation = Quaternion.identity;
        Prims.Ball(prop, "Lamp", new Vector3(0f, 2.25f, 0.2f), new Vector3(0.26f, 0.3f, 0.26f), oilMaterial);
        FinishProp(prop);
        AddLight(prop.TransformPoint(new Vector3(0f, 2f, -0.6f)), oilColor, 11f, 4f);
    }

    private void BuildNoticeBoard(Vector3 point, float yaw)
    {
        Transform prop = NewProp("NoticeBoard", point, yaw);
        Prims.Box(prop, "PostL", new Vector3(-0.8f, 0.9f, 0f), new Vector3(0.1f, 1.8f, 0.1f), woodMaterial, true);
        Prims.Box(prop, "PostR", new Vector3(0.8f, 0.9f, 0f), new Vector3(0.1f, 1.8f, 0.1f), woodMaterial, true);
        Prims.Box(prop, "Board", new Vector3(0f, 1.4f, 0f), new Vector3(1.7f, 0.9f, 0.06f), woodMaterial);
        for (int i = 0; i < 5; i++)
        {
            Prims.Box(prop, "Note", new Vector3(DressRange(-0.65f, 0.65f), DressRange(1.1f, 1.7f), -0.04f), new Vector3(DressRange(0.2f, 0.32f), DressRange(0.22f, 0.32f), 0.01f), paperMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, DressRange(-8f, 8f));
        }

        FinishProp(prop);
    }

    private void BuildBench(Vector3 point, float yaw)
    {
        Transform prop = NewProp("Bench", point, yaw);
        Prims.Box(prop, "Seat", new Vector3(0f, 0.48f, 0f), new Vector3(2f, 0.08f, 0.45f), woodMaterial, true);
        Prims.Box(prop, "Back", new Vector3(0f, 0.85f, 0.2f), new Vector3(2f, 0.4f, 0.06f), woodMaterial);
        Prims.Box(prop, "LegL", new Vector3(-0.85f, 0.24f, 0f), new Vector3(0.08f, 0.48f, 0.4f), metalMaterial);
        Prims.Box(prop, "LegR", new Vector3(0.85f, 0.24f, 0f), new Vector3(0.08f, 0.48f, 0.4f), metalMaterial);
        if (dressRandom.Next(2) == 0)
        {
            Prims.Box(prop, "Suitcase", new Vector3(0.5f, 0.68f, 0f), new Vector3(0.5f, 0.32f, 0.16f), sackMaterial);
        }

        FinishProp(prop);
    }
}
