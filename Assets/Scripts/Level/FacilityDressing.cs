using System.Collections.Generic;
using UnityEngine;

public partial class FacilityGenerator
{
    private enum CaveZone
    {
        MiningCamp,
        CrystalGrotto,
        Flooded,
        Collapsed,
        Plain
    }

    private static readonly List<Vector3> bonusLootSpots = new List<Vector3>();
    public static IReadOnlyList<Vector3> BonusLootSpots => bonusLootSpots;

    private System.Random dressRandom;
    private Transform dressRoot;
    private Material woodMaterial;
    private Material rustMaterial;
    private Material metalMaterial;
    private Material canvasMaterial;
    private Material paintMaterial;
    private Material fireMaterial;
    private Material oilMaterial;
    private Material cableMaterial;
    private Material waterMaterial;
    private Material blueGlowMaterial;
    private Material redGlowMaterial;
    private readonly Color oilColor = new Color(1f, 0.68f, 0.32f);
    private readonly Color fireColor = new Color(1f, 0.5f, 0.2f);

    private float DressRange(float low, float high)
    {
        return Mathf.Lerp(low, high, (float)dressRandom.NextDouble());
    }

    private void BuildDressing(int layoutSeed)
    {
        bonusLootSpots.Clear();
        dressRandom = new System.Random(layoutSeed ^ 0x2c1b3c6d);
        dressRoot = new GameObject("Dressing").transform;
        dressRoot.SetParent(geometryRoot, false);
        woodMaterial = RuntimeMaterials.Lit(new Color(0.4f, 0.27f, 0.15f), "Dress_Wood");
        rustMaterial = RuntimeMaterials.Lit(new Color(0.5f, 0.27f, 0.14f), "Dress_Rust");
        metalMaterial = RuntimeMaterials.Lit(new Color(0.24f, 0.25f, 0.27f), "Dress_Metal");
        canvasMaterial = RuntimeMaterials.Lit(new Color(0.62f, 0.57f, 0.42f), "Dress_Canvas");
        paintMaterial = RuntimeMaterials.Lit(new Color(0.9f, 0.68f, 0.1f), "Dress_Paint");
        fireMaterial = RuntimeMaterials.Glow(new Color(1f, 0.45f, 0.12f), "Dress_Fire", 1.5f);
        oilMaterial = RuntimeMaterials.Glow(new Color(1f, 0.72f, 0.35f), "Dress_Oil", 1.8f);
        cableMaterial = RuntimeMaterials.Lit(new Color(0.12f, 0.12f, 0.13f), "Dress_Cable");
        waterMaterial = RuntimeMaterials.Glow(new Color(0.08f, 0.24f, 0.36f), "Dress_Water", 0.5f);
        blueGlowMaterial = RuntimeMaterials.Glow(new Color(0.4f, 0.8f, 1f), "Dress_BlueGlow", 2.2f);
        redGlowMaterial = RuntimeMaterials.Glow(new Color(1f, 0.2f, 0.1f), "Dress_RedGlow", 2.2f);

        List<CavernChamber> candidates = new List<CavernChamber>();
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (chamber.OpenSky || chamber.Room == null)
            {
                continue;
            }

            switch (chamber.Kind)
            {
                case CavernChamberKind.Boulders:
                case CavernChamberKind.Grotto:
                case CavernChamberKind.Spires:
                case CavernChamberKind.Columns:
                case CavernChamberKind.Geode:
                    candidates.Add(chamber);
                    break;
            }
        }

        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int swap = dressRandom.Next(i + 1);
            CavernChamber held = candidates[i];
            candidates[i] = candidates[swap];
            candidates[swap] = held;
        }

        bool[] landmarkDone = new bool[4];
        for (int i = 0; i < candidates.Count; i++)
        {
            CaveZone zone = i < 4 ? (CaveZone)i : (dressRandom.Next(100) < 70 ? (CaveZone)dressRandom.Next(4) : CaveZone.Plain);
            if (zone == CaveZone.Plain)
            {
                if (dressRandom.Next(2) == 0)
                {
                    BuildStringLights(candidates[i]);
                }

                continue;
            }

            bool landmark = !landmarkDone[(int)zone];
            landmarkDone[(int)zone] = true;
            BuildZone(candidates[i], zone, landmark);
        }

        BuildTunnelDressing();
        BuildBypassDressing();
        BuildReliefDressing();
        BuildCampRooms();
    }

    private void BuildZone(CavernChamber chamber, CaveZone zone, bool landmark)
    {
        switch (zone)
        {
            case CaveZone.MiningCamp:
                BuildMiningCamp(chamber, landmark);
                BuildStringLights(chamber);
                break;
            case CaveZone.CrystalGrotto:
                BuildCrystalZone(chamber, landmark);
                break;
            case CaveZone.Flooded:
                BuildFloodedZone(chamber, landmark);
                break;
            case CaveZone.Collapsed:
                BuildCollapsedZone(chamber, landmark);
                break;
        }
    }

    private GameObject DressBlock(string name, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material, bool collider)
    {
        GameObject block = Prims.Box(parent, name, Vector3.zero, scale, material, collider);
        block.transform.position = position;
        block.transform.rotation = Quaternion.Euler(euler);
        return block;
    }

    private GameObject DressTube(string name, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material, bool collider)
    {
        GameObject tube = Prims.Tube(parent, name, Vector3.zero, scale, material, collider);
        tube.transform.position = position;
        tube.transform.rotation = Quaternion.Euler(euler);
        return tube;
    }

    private Transform NewProp(string name, Vector3 position, float yaw)
    {
        Transform prop = new GameObject(name).transform;
        prop.SetParent(dressRoot, false);
        prop.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return prop;
    }

    private void FinishProp(Transform prop)
    {
        Prims.SetLayers(prop, CaveLightLayer);
    }

    private void BuildCrate(Vector3 floorPoint, float yaw, float size)
    {
        Transform prop = NewProp("Crate", floorPoint, yaw);
        Prims.Box(prop, "Box", new Vector3(0f, size * 0.5f, 0f), new Vector3(size, size, size), woodMaterial, true);
        Prims.Box(prop, "Strap", new Vector3(0f, size * 0.5f, 0f), new Vector3(size * 1.04f, size * 0.12f, size * 1.04f), metalMaterial);
        if (dressRandom.Next(3) == 0)
        {
            Prims.Box(prop, "Top", new Vector3(size * 0.1f, size * 1.4f, 0f), new Vector3(size * 0.7f, size * 0.7f, size * 0.7f), woodMaterial, true).transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
        }

        FinishProp(prop);
    }

    private void BuildBarrel(Vector3 floorPoint)
    {
        Transform prop = NewProp("Barrel", floorPoint, 0f);
        Prims.Tube(prop, "Drum", new Vector3(0f, 0.55f, 0f), new Vector3(0.8f, 0.55f, 0.8f), rustMaterial, true);
        Prims.Tube(prop, "Band", new Vector3(0f, 0.55f, 0f), new Vector3(0.84f, 0.06f, 0.84f), metalMaterial);
        FinishProp(prop);
    }

    private void BuildOilLamp(Vector3 floorPoint, float height)
    {
        Transform prop = NewProp("OilLamp", floorPoint, 0f);
        if (height > 0.3f)
        {
            Prims.Tube(prop, "Post", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.1f, height * 0.5f, 0.1f), woodMaterial);
        }

        Prims.Tube(prop, "Base", new Vector3(0f, height + 0.08f, 0f), new Vector3(0.22f, 0.08f, 0.22f), metalMaterial);
        Prims.Ball(prop, "Flame", new Vector3(0f, height + 0.25f, 0f), new Vector3(0.22f, 0.3f, 0.22f), oilMaterial);
        Prims.Box(prop, "Hook", new Vector3(0f, height + 0.5f, 0f), new Vector3(0.03f, 0.18f, 0.03f), metalMaterial);
        FinishProp(prop);
        AddLight(floorPoint + Vector3.up * (height + 0.45f), oilColor, 12f, 5f);
    }

    private void BuildCampfire(Vector3 floorPoint)
    {
        Transform prop = NewProp("Campfire", floorPoint, 0f);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f * Mathf.Deg2Rad;
            Prims.Ball(prop, "Stone", new Vector3(Mathf.Cos(angle) * 0.55f, 0.12f, Mathf.Sin(angle) * 0.55f), new Vector3(0.3f, 0.22f, 0.3f), metalMaterial);
        }

        Prims.Ball(prop, "Flame", new Vector3(0f, 0.3f, 0f), new Vector3(0.36f, 0.55f, 0.36f), fireMaterial);
        Prims.Ball(prop, "Flame", new Vector3(0.12f, 0.22f, 0.05f), new Vector3(0.2f, 0.36f, 0.2f), fireMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
        Prims.Ball(prop, "Flame", new Vector3(-0.1f, 0.2f, -0.07f), new Vector3(0.18f, 0.32f, 0.18f), fireMaterial).transform.localRotation = Quaternion.Euler(10f, 0f, 12f);
        Prims.Box(prop, "Log", new Vector3(0f, 0.12f, 0f), new Vector3(0.9f, 0.14f, 0.14f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
        FinishProp(prop);
        AddLight(floorPoint + Vector3.up * 1f, fireColor, 14f, 7f);
    }

    private void BuildTent(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("Tent", floorPoint, yaw);
        Prims.Box(prop, "SideA", new Vector3(0f, 0.85f, 0.55f), new Vector3(2.4f, 0.06f, 1.9f), canvasMaterial).transform.localRotation = Quaternion.Euler(-48f, 0f, 0f);
        Prims.Box(prop, "SideB", new Vector3(0f, 0.85f, -0.55f), new Vector3(2.4f, 0.06f, 1.9f), canvasMaterial).transform.localRotation = Quaternion.Euler(48f, 0f, 0f);
        Prims.Box(prop, "Ridge", new Vector3(0f, 1.5f, 0f), new Vector3(2.5f, 0.08f, 0.08f), woodMaterial);
        FinishProp(prop);
    }

    private void BuildToolRack(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("ToolRack", floorPoint, yaw);
        Prims.Box(prop, "PostL", new Vector3(-0.9f, 0.9f, 0f), new Vector3(0.1f, 1.8f, 0.1f), woodMaterial);
        Prims.Box(prop, "PostR", new Vector3(0.9f, 0.9f, 0f), new Vector3(0.1f, 1.8f, 0.1f), woodMaterial);
        Prims.Box(prop, "Beam", new Vector3(0f, 1.5f, 0f), new Vector3(1.9f, 0.1f, 0.1f), woodMaterial);
        for (int i = 0; i < 4; i++)
        {
            float x = -0.65f + i * 0.45f;
            Prims.Box(prop, "Handle", new Vector3(x, 0.9f, 0.08f), new Vector3(0.05f, 1.2f, 0.05f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, DressRange(-6f, 6f));
            Prims.Box(prop, "Head", new Vector3(x, 1.45f, 0.08f), new Vector3(0.28f, 0.1f, 0.06f), metalMaterial);
        }

        FinishProp(prop);
    }

    private void BuildSign(Vector3 floorPoint, float yaw, string text)
    {
        Transform prop = NewProp("Sign", floorPoint, yaw);
        Prims.Box(prop, "Post", new Vector3(0f, 1f, 0f), new Vector3(0.12f, 2f, 0.12f), woodMaterial);
        Prims.Box(prop, "Board", new Vector3(0f, 1.7f, 0f), new Vector3(2f, 0.7f, 0.06f), paintMaterial);
        Prims.Label(prop, "Text", new Vector3(0f, 1.7f, -0.05f), 0.022f, new Color(0.1f, 0.08f, 0.05f), text);
        Prims.Box(prop, "LampArm", new Vector3(0f, 2.15f, -0.2f), new Vector3(0.05f, 0.05f, 0.4f), metalMaterial);
        AddLight(prop.TransformPoint(new Vector3(0f, 2.1f, -0.6f)), new Color(1f, 0.85f, 0.6f), 4f, 1.5f);
        FinishProp(prop);
    }

    private void BuildBrokenCart(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("BrokenCart", floorPoint, yaw);
        Transform body = new GameObject("Body").transform;
        body.SetParent(prop, false);
        body.localPosition = new Vector3(0f, 0.55f, 0f);
        body.localRotation = Quaternion.Euler(0f, 0f, 18f);
        Prims.Box(body, "Bed", Vector3.zero, new Vector3(1.8f, 0.7f, 1.1f), rustMaterial, true);
        Prims.Tube(prop, "Wheel", new Vector3(0.7f, 0.3f, 0.65f), new Vector3(0.6f, 0.05f, 0.6f), metalMaterial).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Prims.Tube(prop, "SpareWheel", new Vector3(-1.5f, 0.05f, 0.4f), new Vector3(0.6f, 0.05f, 0.6f), metalMaterial).transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        Prims.Box(prop, "Ore", new Vector3(0.1f, 1.0f, 0f), new Vector3(0.7f, 0.4f, 0.6f), boulderMaterial).transform.localRotation = Quaternion.Euler(0f, 20f, 18f);
        FinishProp(prop);
    }

    private void BuildStringLights(CavernChamber chamber)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            float angle = DressRange(0f, Mathf.PI);
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float reach = chamber.InnerRadius * 0.75f;
            Vector2 a = chamber.Center + direction * reach * DressRange(0.5f, 1f);
            Vector2 b = chamber.Center - direction * reach * DressRange(0.5f, 1f);
            if ((b - a).magnitude < 5f || !DecorFits(a, 0.5f) || !DecorFits(b, 0.5f))
            {
                continue;
            }

            float poleA = DressRange(3.2f, 3.8f);
            float poleB = DressRange(3.2f, 3.8f);
            Vector3 footA = new Vector3(a.x, Layout.SampleFloor(a), a.y);
            Vector3 footB = new Vector3(b.x, Layout.SampleFloor(b), b.y);
            Vector3 topA = footA + Vector3.up * poleA;
            Vector3 topB = footB + Vector3.up * poleB;
            bool clear = true;
            for (int i = 0; i <= 8 && clear; i++)
            {
                float t = i / 8f;
                Vector2 flat = Vector2.Lerp(a, b, t);
                float height = Mathf.Lerp(topA.y, topB.y, t) + 0.3f;
                clear = Layout.IsOpenAt(flat) && Layout.SampleCeiling(flat) > height + 0.5f && Layout.SampleFloor(flat) < height - 2.6f;
            }

            if (!clear)
            {
                continue;
            }

            AddKeepClear(a, 0.5f);
            AddKeepClear(b, 0.5f);
            Transform prop = NewProp("StringLights", footA, 0f);
            foreach (Vector3 foot in new[] { footA, footB })
            {
                float pole = foot == footA ? poleA : poleB;
                GameObject post = Prims.Tube(prop, "Pole", Vector3.zero, new Vector3(0.1f, pole * 0.5f, 0.1f), woodMaterial, true);
                post.transform.position = foot + Vector3.up * pole * 0.5f;
                GameObject cap = Prims.Box(prop, "Crossbar", Vector3.zero, new Vector3(0.5f, 0.08f, 0.08f), woodMaterial);
                cap.transform.position = foot + Vector3.up * (pole - 0.1f);
                for (int k = 0; k < 3; k++)
                {
                    float footAngle = k * 120f * Mathf.Deg2Rad;
                    GameObject rock = Prims.Ball(prop, "Rubble", Vector3.zero, new Vector3(0.3f, 0.2f, 0.3f), boulderMaterial);
                    rock.transform.position = foot + new Vector3(Mathf.Cos(footAngle), 0.05f, Mathf.Sin(footAngle)) * 0.22f;
                }
            }

            int bulbs = 5 + dressRandom.Next(3);
            Vector3 previous = topA;
            for (int i = 1; i <= bulbs + 1; i++)
            {
                float t = i / (float)(bulbs + 1);
                Vector3 point = Vector3.Lerp(topA, topB, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.9f;
                Vector3 along = point - previous;
                GameObject cable = Prims.Box(prop, "Cable", Vector3.zero, new Vector3(0.04f, 0.04f, along.magnitude), cableMaterial);
                cable.transform.SetPositionAndRotation((previous + point) * 0.5f, Quaternion.LookRotation(along));
                previous = point;
                if (i <= bulbs)
                {
                    Prims.Ball(prop, "Bulb", Vector3.zero, new Vector3(0.13f, 0.17f, 0.13f), oilMaterial).transform.position = point + Vector3.down * 0.12f;
                    if (i % 2 == 1)
                    {
                        AddLight(point + Vector3.down * 0.4f, oilColor, 10f, 4f);
                    }
                }
            }

            FinishProp(prop);
            return;
        }
    }

    private bool SpotInZone(CavernChamber chamber, float minFraction, float maxFraction, float radius, out Vector3 floorPoint, out float yaw)
    {
        yaw = DressRange(0f, 360f);
        if (!PickDecorSpot(chamber, minFraction, maxFraction, radius, out Vector2 spot))
        {
            floorPoint = Vector3.zero;
            return false;
        }

        floorPoint = chamber.FloorPoint(spot);
        return true;
    }

    private void BuildMiningCamp(CavernChamber chamber, bool landmark)
    {
        if (SpotInZone(chamber, 0f, 0.35f, 3f, out Vector3 fire, out float fireYaw))
        {
            BuildCampfire(fire);
            bonusLootSpots.Add(fire + Vector3.right * 1.6f + Vector3.up * 0.6f);
            Vector3 tentSpot = fire + Quaternion.Euler(0f, fireYaw, 0f) * Vector3.forward * 3.2f;
            if (Layout.IsOpenAt(new Vector2(tentSpot.x, tentSpot.z)))
            {
                tentSpot.y = Layout.SampleFloor(new Vector2(tentSpot.x, tentSpot.z));
                BuildTent(tentSpot, fireYaw + 90f);
            }
        }

        if (SpotInZone(chamber, 0.2f, 0.8f, 2f, out Vector3 crates, out float crateYaw))
        {
            BuildCrate(crates, crateYaw, 1.1f);
            BuildCrate(crates + Quaternion.Euler(0f, crateYaw, 0f) * new Vector3(1.3f, 0f, 0.3f), crateYaw + 20f, 0.9f);
            BuildBarrel(crates + Quaternion.Euler(0f, crateYaw, 0f) * new Vector3(-1.1f, 0f, 0.4f));
        }

        if (SpotInZone(chamber, 0.3f, 0.85f, 1.5f, out Vector3 lampSpot, out _))
        {
            BuildOilLamp(lampSpot, 1.2f);
        }

        if (SpotInZone(chamber, 0.3f, 0.85f, 1.5f, out Vector3 rack, out float rackYaw))
        {
            BuildToolRack(rack, rackYaw);
        }

        if (SpotInZone(chamber, 0.4f, 0.9f, 2f, out Vector3 cart, out float cartYaw))
        {
            BuildBrokenCart(cart, cartYaw);
        }

        if (SpotInZone(chamber, 0.5f, 0.9f, 1f, out Vector3 sign, out float signYaw))
        {
            string[] texts = { "CAMP 4", "ORE >>", "NO ENTRY", "DANGER" };
            BuildSign(sign, signYaw, texts[dressRandom.Next(texts.Length)]);
        }

        if (landmark && SpotInZone(chamber, 0.05f, 0.5f, 4.5f, out Vector3 drill, out float drillYaw))
        {
            BuildDrillLandmark(drill, drillYaw);
        }
    }

    private void BuildDrillLandmark(Vector3 floorPoint, float yaw)
    {
        float available = Layout.SampleCeiling(new Vector2(floorPoint.x, floorPoint.z)) - floorPoint.y;
        float height = Mathf.Clamp(available - 1.5f, 6f, 14f);
        Transform prop = NewProp("GiantDrill", floorPoint, yaw);
        Prims.Box(prop, "Base", new Vector3(0f, 0.6f, 0f), new Vector3(5f, 1.2f, 4f), metalMaterial, true);
        Prims.Box(prop, "Cab", new Vector3(1.6f, 2.2f, 0f), new Vector3(1.6f, 1.6f, 2.4f), paintMaterial, true);
        Prims.Tube(prop, "Mast", new Vector3(-0.6f, 1.2f + height * 0.5f, 0f), new Vector3(1.3f, height * 0.5f, 1.3f), paintMaterial, true);
        for (int i = 0; i < 6; i++)
        {
            float y = 1.4f + i * (height / 6f);
            float shrink = 1f - i * 0.1f;
            Prims.Tube(prop, "Ring", new Vector3(-0.6f, y, 0f), new Vector3(1.8f * shrink, 0.08f, 1.8f * shrink), metalMaterial);
        }

        Prims.Box(prop, "BraceA", new Vector3(-1.4f, 3.5f, 0.9f), new Vector3(0.18f, 5.5f, 0.18f), metalMaterial).transform.localRotation = Quaternion.Euler(25f, 0f, 15f);
        Prims.Box(prop, "BraceB", new Vector3(-1.4f, 3.5f, -0.9f), new Vector3(0.18f, 5.5f, 0.18f), metalMaterial).transform.localRotation = Quaternion.Euler(-25f, 0f, 15f);
        Prims.Ball(prop, "Beacon", new Vector3(-0.6f, 1.6f + height, 0f), new Vector3(0.7f, 0.7f, 0.7f), redGlowMaterial);
        FinishProp(prop);
        AddLight(floorPoint + Vector3.up * (1.6f + height), new Color(1f, 0.35f, 0.2f), 24f, 14f);
    }

    private void BuildCrystalZone(CavernChamber chamber, bool landmark)
    {
        Color color = CrystalColors[dressRandom.Next(CrystalColors.Length)];
        for (int i = 0; i < 3; i++)
        {
            if (SpotInZone(chamber, 0.2f, 0.9f, 2f, out Vector3 spot, out _))
            {
                BuildCrystalCluster(spot, color, true);
            }
        }

        BuildStringLights(chamber);
        if (landmark && SpotInZone(chamber, 0f, 0.35f, 4f, out Vector3 giant, out float yaw))
        {
            BuildHugeCrystal(giant, color, yaw);
        }
    }

    private void BuildHugeCrystal(Vector3 floorPoint, Color color, float yaw)
    {
        float available = Layout.SampleCeiling(new Vector2(floorPoint.x, floorPoint.z)) - floorPoint.y;
        float top = Mathf.Clamp(available - 1f, 6f, 13f);
        Material crystal = CrystalFor(color);
        Transform prop = NewProp("HugeCrystal", floorPoint, yaw);
        for (int i = 0; i < 5; i++)
        {
            float height = i == 0 ? top : top * DressRange(0.35f, 0.75f);
            float thickness = i == 0 ? 2.6f : DressRange(1.1f, 1.8f);
            Vector3 lean = i == 0 ? Vector3.zero : new Vector3(DressRange(-24f, 24f), 0f, DressRange(-24f, 24f));
            Quaternion tilt = Quaternion.Euler(lean);
            Vector3 offset = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(i * 1.3f) * 2.2f, 0f, Mathf.Sin(i * 1.3f) * 2.2f);
            GameObject shard = Prims.Box(prop, "Shard", offset + tilt * (Vector3.up * height * 0.5f) + Vector3.down * 0.2f, new Vector3(thickness, height, thickness), crystal, true);
            shard.transform.localRotation = tilt * Quaternion.Euler(0f, 18f * i, 0f);
        }

        FinishProp(prop);
        AddLight(floorPoint + Vector3.up * top * 0.6f, color, 24f, 12f);
    }

    private void BuildFloodedZone(CavernChamber chamber, bool landmark)
    {
        if (SpotInZone(chamber, 0f, 0.25f, 6f, out Vector3 pool, out float poolYaw))
        {
            Transform prop = NewProp("FloodPool", pool, poolYaw);
            Prims.Box(prop, "Water", new Vector3(0f, 0.05f, 0f), new Vector3(DressRange(8f, 12f), 0.08f, DressRange(7f, 10f)), waterMaterial);
            Prims.Box(prop, "DockA", new Vector3(5.2f, 0.18f, 0f), new Vector3(3.2f, 0.12f, 1.4f), woodMaterial, true);
            Prims.Box(prop, "DockB", new Vector3(3.4f, 0.18f, 0.5f), new Vector3(1.2f, 0.12f, 1f), woodMaterial, true);
            Prims.Tube(prop, "Barrel", new Vector3(-1.5f, 0.15f, 1.2f), new Vector3(0.8f, 0.45f, 0.8f), rustMaterial).transform.localRotation = Quaternion.Euler(15f, 0f, 70f);
            Prims.Box(prop, "SunkenCrate", new Vector3(1.4f, 0.1f, -1.6f), new Vector3(1f, 0.8f, 1f), woodMaterial).transform.localRotation = Quaternion.Euler(8f, 30f, 12f);
            FinishProp(prop);
            Vector3 dock = prop.TransformPoint(new Vector3(5.2f, 0.9f, 0f));
            bonusLootSpots.Add(dock);
            AddLight(pool + Vector3.up * 1.2f, new Color(0.4f, 0.75f, 1f), 14f, 4f);
            BuildOilLamp(prop.TransformPoint(new Vector3(6.2f, 0.12f, 0.5f)), 1.1f);
        }

        if (SpotInZone(chamber, 0.3f, 0.85f, 1.5f, out Vector3 lamp, out _))
        {
            BuildOilLamp(lamp, 0.6f);
        }

        if (landmark && SpotInZone(chamber, 0.4f, 0.9f, 3.5f, out Vector3 tower, out float towerYaw))
        {
            BuildPumpTower(tower, towerYaw);
        }
    }

    private void BuildPumpTower(Vector3 floorPoint, float yaw)
    {
        float available = Layout.SampleCeiling(new Vector2(floorPoint.x, floorPoint.z)) - floorPoint.y;
        float height = Mathf.Clamp(available - 2f, 5f, 11f);
        Transform prop = NewProp("PumpTower", floorPoint, yaw);
        foreach (float x in new[] { -1.4f, 1.4f })
        {
            foreach (float z in new[] { -1.4f, 1.4f })
            {
                Prims.Box(prop, "Leg", new Vector3(x, height * 0.5f, z), new Vector3(0.25f, height, 0.25f), rustMaterial, true);
            }
        }

        Prims.Tube(prop, "Tank", new Vector3(0f, height + 0.9f, 0f), new Vector3(3.6f, 1f, 3.6f), rustMaterial, true);
        Prims.Ball(prop, "Lamp", new Vector3(0f, height + 2.3f, 0f), new Vector3(0.6f, 0.6f, 0.6f), blueGlowMaterial);
        Prims.Tube(prop, "Pipe", new Vector3(2.4f, height * 0.4f, 0f), new Vector3(0.35f, height * 0.4f, 0.35f), metalMaterial);
        FinishProp(prop);
        AddLight(floorPoint + Vector3.up * (height + 2.3f), new Color(0.45f, 0.8f, 1f), 24f, 14f);
    }

    private void BuildCollapsedZone(CavernChamber chamber, bool landmark)
    {
        ScatterBoulders(chamber, 6, 1.6f, 4f, 0.1f, 0.9f);
        for (int i = 0; i < 3; i++)
        {
            if (SpotInZone(chamber, 0.2f, 0.9f, 2.5f, out Vector3 beam, out float yaw))
            {
                Transform prop = NewProp("FallenBeam", beam, yaw);
                Prims.Box(prop, "Beam", new Vector3(0f, 0.5f, 0f), new Vector3(0.35f, 0.35f, DressRange(4f, 6.5f)), woodMaterial, true).transform.localRotation = Quaternion.Euler(DressRange(-18f, 18f), 0f, DressRange(-10f, 10f));
                Prims.Box(prop, "Splinter", new Vector3(0.5f, 0.2f, 1f), new Vector3(0.15f, 0.15f, 1.6f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 40f, 6f);
                FinishProp(prop);
            }
        }

        if (SpotInZone(chamber, 0.45f, 0.85f, 2.5f, out Vector3 nook, out float nookYaw))
        {
            Transform prop = NewProp("Barricade", nook, nookYaw);
            for (int i = 0; i < 4; i++)
            {
                Prims.Box(prop, "Plank", new Vector3(0f, 0.4f + i * 0.4f, 0f), new Vector3(2.6f, 0.2f, 0.12f), woodMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, DressRange(-12f, 12f));
            }

            Prims.Box(prop, "BraceA", new Vector3(0f, 0.9f, 0.05f), new Vector3(0.14f, 2.4f, 0.1f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
            Prims.Box(prop, "BraceB", new Vector3(0f, 0.9f, 0.05f), new Vector3(0.14f, 2.4f, 0.1f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            FinishProp(prop);
            BuildCrate(nook + Quaternion.Euler(0f, nookYaw, 0f) * new Vector3(0f, 0f, 1.6f), nookYaw, 0.9f);
            bonusLootSpots.Add(nook + Quaternion.Euler(0f, nookYaw, 0f) * new Vector3(0.8f, 0.6f, 2.1f));
        }

        if (SpotInZone(chamber, 0.3f, 0.85f, 1.5f, out Vector3 lamp, out _))
        {
            BuildOilLamp(lamp, 0.5f);
        }

        if (landmark && SpotInZone(chamber, 0.1f, 0.6f, 5f, out Vector3 crane, out float craneYaw))
        {
            BuildFallenCrane(crane, craneYaw);
        }
    }

    private void BuildFallenCrane(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("FallenCrane", floorPoint, yaw);
        Prims.Box(prop, "Chassis", new Vector3(0f, 0.8f, 0f), new Vector3(3.2f, 1.2f, 6f), paintMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
        Prims.Box(prop, "Cab", new Vector3(0.3f, 2f, 1.8f), new Vector3(2f, 1.6f, 1.8f), metalMaterial, true).transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
        Prims.Box(prop, "Boom", new Vector3(0f, 3.4f, -7.5f), new Vector3(0.9f, 0.9f, 13f), paintMaterial, true).transform.localRotation = Quaternion.Euler(-16f, 0f, 10f);
        Prims.Box(prop, "Cable", new Vector3(0f, 1.2f, -13.5f), new Vector3(0.06f, 0.06f, 4f), cableMaterial).transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
        Prims.Box(prop, "Hook", new Vector3(0f, 0.4f, -15.5f), new Vector3(0.5f, 0.8f, 0.5f), metalMaterial, true);
        Prims.Ball(prop, "Warning", new Vector3(0.3f, 3.1f, 1.8f), new Vector3(0.4f, 0.4f, 0.4f), redGlowMaterial);
        FinishProp(prop);
        AddLight(floorPoint + Vector3.up * 3.4f, new Color(1f, 0.35f, 0.2f), 20f, 10f);
    }

    private void BuildTunnelDressing()
    {
        Transform lamps = new GameObject("TunnelLamps").transform;
        lamps.SetParent(dressRoot, false);
        Material housing = RuntimeMaterials.Lit(new Color(0.25f, 0.25f, 0.27f), "Lamp_Housing");
        Material bulb = RuntimeMaterials.Glow(new Color(0.85f, 0.95f, 1f), "Lamp_Tube", 2.2f);
        Material dead = RuntimeMaterials.Lit(new Color(0.35f, 0.37f, 0.38f), "Lamp_TubeOff");
        Color white = new Color(0.82f, 0.93f, 1f);
        int placed = 0;
        foreach (CavernTunnel leg in Layout.RailLegs)
        {
            for (float s = 38f; s < leg.Length - 12f; s += 48f)
            {
                AddWorkLamp(lamps, leg.PointAt(s), housing, bulb, dead, white, dressRandom.Next(3) == 0);
            }

            for (float s = 14f + DressRange(0f, 8f); s < leg.Length - 8f && placed < 60; s += DressRange(16f, 30f))
            {
                Vector2 center = leg.PointAt(s);
                Vector2 ahead = leg.PointAt(Mathf.Min(leg.Length, s + 1f));
                Vector2 forward = (ahead - center).normalized;
                if (forward.sqrMagnitude < 0.01f)
                {
                    continue;
                }

                Vector2 side = new Vector2(-forward.y, forward.x) * (dressRandom.Next(2) == 0 ? 1f : -1f);
                float lateral = leg.Width * 0.5f + DressRange(2.5f, 4.5f);
                Vector2 spot = center + side * lateral;
                if (!Layout.IsOpenAt(spot) || InTrainCorridor(spot, 1.5f) || DistanceToKeepClear(spot) < 1.5f)
                {
                    continue;
                }

                Vector3 floorPoint = new Vector3(spot.x, Layout.SampleFloor(spot), spot.y);
                float yaw = Mathf.Atan2(forward.x, forward.y) * Mathf.Rad2Deg;
                AddKeepClear(spot, 1.6f);
                placed++;
                switch (dressRandom.Next(6))
                {
                    case 0:
                        BuildCrate(floorPoint, yaw + DressRange(-20f, 20f), 1f);
                        BuildBarrel(floorPoint + new Vector3(side.x, 0f, side.y) * 1.2f);
                        break;
                    case 1:
                        BuildOilLamp(floorPoint, 1.3f);
                        break;
                    case 2:
                        BuildToolRack(floorPoint, yaw + 90f);
                        break;
                    case 3:
                        string[] texts = { "KEEP LEFT", "MIND THE GAP", "ORE >>", "NO ENTRY" };
                        BuildSign(floorPoint, yaw + 90f, texts[dressRandom.Next(texts.Length)]);
                        break;
                    case 4:
                        BuildBrokenCart(floorPoint, yaw);
                        break;
                    default:
                        BuildCrate(floorPoint, yaw, 1.1f);
                        BuildOilLamp(floorPoint + new Vector3(0f, 1.1f, 0f), 0f);
                        break;
                }
            }
        }
    }

    private void BuildBypassDressing()
    {
        CavernTunnel bypass = Layout.RavineBypass;
        if (bypass == null)
        {
            return;
        }

        Transform lamps = new GameObject("BypassLamps").transform;
        lamps.SetParent(dressRoot, false);
        Material housing = RuntimeMaterials.Lit(new Color(0.25f, 0.25f, 0.27f), "Lamp_Housing");
        Material bulb = RuntimeMaterials.Glow(new Color(0.85f, 0.95f, 1f), "Lamp_Tube", 2.2f);
        Material dead = RuntimeMaterials.Lit(new Color(0.35f, 0.37f, 0.38f), "Lamp_TubeOff");
        for (float s = 6f; s < bypass.Length - 4f; s += 13f)
        {
            AddWorkLamp(lamps, bypass.PointAt(s), housing, bulb, dead, new Color(1f, 0.85f, 0.6f), false);
        }

        float middle = bypass.Length * 0.5f;
        Vector2 center = bypass.PointAt(middle);
        Vector2 ahead = bypass.PointAt(middle + 1f);
        Vector2 forward = (ahead - center).normalized;
        Vector2 side = new Vector2(-forward.y, forward.x);
        float yaw = Mathf.Atan2(forward.x, forward.y) * Mathf.Rad2Deg;
        Vector2 firePoint = center + side * 1.9f;
        if (Layout.IsOpenAt(firePoint))
        {
            Vector3 fire = new Vector3(firePoint.x, Layout.SampleFloor(firePoint), firePoint.y);
            BuildCampfire(fire);
            bonusLootSpots.Add(fire + Vector3.up * 0.6f + new Vector3(forward.x, 0f, forward.y) * 1.8f);
            bonusLootSpots.Add(fire + Vector3.up * 0.6f - new Vector3(forward.x, 0f, forward.y) * 1.8f);
        }

        Vector2 tentPoint = center - side * 2.3f;
        if (Layout.IsOpenAt(tentPoint))
        {
            BuildTent(new Vector3(tentPoint.x, Layout.SampleFloor(tentPoint), tentPoint.y), yaw);
        }

        Vector2 cratePoint = center + side * 2.4f + forward * 3.5f;
        if (Layout.IsOpenAt(cratePoint))
        {
            Vector3 crates = new Vector3(cratePoint.x, Layout.SampleFloor(cratePoint), cratePoint.y);
            BuildCrate(crates, yaw, 1.1f);
            BuildOilLamp(crates + Vector3.up * 1.1f, 0f);
            bonusLootSpots.Add(crates + Vector3.up * 1.8f);
        }

        Vector2 signPoint = bypass.PointAt(Mathf.Min(bypass.Length, 7f)) + side * 2.3f;
        if (Layout.IsOpenAt(signPoint))
        {
            BuildSign(new Vector3(signPoint.x, Layout.SampleFloor(signPoint), signPoint.y), yaw + 90f, "BRIDGE OUT");
        }
    }
}
