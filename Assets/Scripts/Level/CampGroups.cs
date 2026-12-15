using UnityEngine;

public partial class FacilityGenerator
{
    private int hardKeepCount;
    private int reliefKeepStart;
    private int reliefKeepEnd;
    private int campKeepStart;

    private enum CampGroup
    {
        Cook,
        Sleep,
        Work,
        Store,
        Ore,
        Garden
    }

    private void BuildCampGroups(CavernChamber chamber, CampTheme theme)
    {
        CampGroup[] wanted = GroupsFor(theme);
        int groups = chamber.InnerRadius > 9f ? 4 : 3;
        float start = DressRange(0f, Mathf.PI * 2f);
        int built = 0;
        for (int attempt = 0; attempt < 24 && built < groups; attempt++)
        {
            float angle = start + (built + attempt * 0.37f) * Mathf.PI * 2f / groups;
            float limit = chamber.RadiusAtAngle(angle) - 1f;
            for (int ring = 0; ring < 3; ring++)
            {
                float distance = limit * (0.62f - ring * 0.12f) - 2.2f;
                if (distance < 1f)
                {
                    continue;
                }

                Vector2 spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                if (!CampFits(spot, 2.4f) || !FlatEnough(spot, 2f))
                {
                    continue;
                }

                AddKeepClear(spot, 2.6f);
                BuildCampGroup(wanted[built % wanted.Length], chamber.FloorPoint(spot), Mathf.Atan2(chamber.Center.x - spot.x, chamber.Center.y - spot.y) * Mathf.Rad2Deg);
                built++;
                campPieces += 5;
                break;
            }
        }
    }

    private bool PickCampSpot(CavernChamber chamber, float maxFraction, float radius, out Vector2 spot)
    {
        for (int attempt = 0; attempt < 40; attempt++)
        {
            float angle = DressRange(0f, Mathf.PI * 2f);
            spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * chamber.RadiusAtAngle(angle) * maxFraction * Mathf.Sqrt(DressRange(0f, 1f));
            if (CampFits(spot, radius) && FlatEnough(spot, radius * 0.6f))
            {
                return true;
            }
        }

        spot = chamber.Center;
        return false;
    }

    private float DistanceToOuterTunnels(Vector2 point)
    {
        float best = float.MaxValue;
        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            float distance = tunnel.DistanceTo(point, out float along) - tunnel.Width * 0.5f;
            Vector2 nearest = tunnel.PointAt(along);
            if (campChamber != null && (nearest - campChamber.Center).magnitude < campChamber.RadiusAt(nearest) - 1.5f)
            {
                continue;
            }

            best = Mathf.Min(best, distance);
        }

        return best;
    }

    private bool CampFits(Vector2 spot, float radius)
    {
        if (!Layout.IsOpenAt(spot) || DistanceToOuterTunnels(spot) < radius + 0.5f || DistanceToBridges(spot) < radius + 0.5f || InTrainCorridor(spot, radius))
        {
            return false;
        }

        for (int i = 0; i < keepClear.Count; i++)
        {
            if ((i >= hardKeepCount && i < campKeepStart) || (i >= reliefKeepStart && i < reliefKeepEnd))
            {
                continue;
            }

            Vector3 circle = keepClear[i];
            if ((new Vector2(circle.x, circle.y) - spot).magnitude < circle.z + (i >= reliefKeepEnd && i < hardKeepCount ? 0.3f : i < hardKeepCount ? radius * 0.5f : radius))
            {
                return false;
            }
        }

        Physics.SyncTransforms();
        float floor = Layout.SampleFloor(spot);
        return !Physics.CheckBox(new Vector3(spot.x, floor + 1.5f, spot.y), new Vector3(radius * 0.8f, 1f, radius * 0.8f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
    }

    private static CampGroup[] GroupsFor(CampTheme theme)
    {
        switch (theme)
        {
            case CampTheme.BunkCamp:
                return new[] { CampGroup.Sleep, CampGroup.Cook, CampGroup.Sleep, CampGroup.Store };
            case CampTheme.MessTent:
                return new[] { CampGroup.Cook, CampGroup.Store, CampGroup.Sleep, CampGroup.Cook };
            case CampTheme.DrillBay:
            case CampTheme.GeneratorRoom:
                return new[] { CampGroup.Work, CampGroup.Store, CampGroup.Ore, CampGroup.Cook };
            case CampTheme.ToolStore:
                return new[] { CampGroup.Store, CampGroup.Work, CampGroup.Store, CampGroup.Sleep };
            case CampTheme.FungusGarden:
                return new[] { CampGroup.Garden, CampGroup.Store, CampGroup.Garden, CampGroup.Cook };
            case CampTheme.CrystalGrotto:
                return new[] { CampGroup.Work, CampGroup.Ore, CampGroup.Store, CampGroup.Sleep };
            default:
                return new[] { CampGroup.Ore, CampGroup.Work, CampGroup.Store, CampGroup.Cook };
        }
    }

    private void BuildCampGroup(CampGroup group, Vector3 center, float facing)
    {
        Quaternion turn = Quaternion.Euler(0f, facing, 0f);
        Material baseWood = woodMaterial;
        Material baseMetal = metalMaterial;
        woodMaterial = RuntimeMaterials.Lit(GroupWood[(int)group], "Camp_Wood" + (int)group);
        metalMaterial = RuntimeMaterials.Lit(GroupPaint[(int)group], "Camp_Paint" + (int)group);
        BuildGroupPieces(group, center, turn);
        woodMaterial = baseWood;
        metalMaterial = baseMetal;
    }

    private static readonly Color[] GroupWood =
    {
        new Color(0.3f, 0.19f, 0.11f),
        new Color(0.6f, 0.48f, 0.33f),
        new Color(0.45f, 0.3f, 0.17f),
        new Color(0.46f, 0.43f, 0.38f),
        new Color(0.26f, 0.2f, 0.15f),
        new Color(0.5f, 0.45f, 0.3f)
    };

    private static readonly Color[] GroupPaint =
    {
        new Color(0.22f, 0.22f, 0.24f),
        new Color(0.27f, 0.36f, 0.22f),
        new Color(0.62f, 0.16f, 0.1f),
        new Color(0.2f, 0.32f, 0.55f),
        new Color(0.45f, 0.26f, 0.14f),
        new Color(0.72f, 0.6f, 0.15f)
    };

    private void BuildGroupPieces(CampGroup group, Vector3 center, Quaternion turn)
    {
        if (group != CampGroup.Cook)
        {
            GroupPiece(center, turn, 330f, 1.1f, p => BuildLanternPost(p.Item1));
        }

        switch (group)
        {
            case CampGroup.Cook:
                BuildCampfire(center);
                GroupPiece(center, turn, 0f, 1.6f, p => BuildBench(p.Item1, p.Item2));
                GroupPiece(center, turn, 120f, 1.6f, p => BuildBench(p.Item1, p.Item2));
                GroupPiece(center, turn, 240f, 1.7f, p => BuildOpenCrate(p.Item1, p.Item2));
                GroupPiece(center, turn, 200f, 2.6f, p => BuildBarrelGroup(p.Item1));
                break;
            case CampGroup.Sleep:
                GroupPiece(center, turn, 150f, 1.5f, p => BuildBunk(p.Item1, p.Item2));
                GroupPiece(center, turn, 210f, 1.5f, p => BuildBunk(p.Item1, p.Item2));
                GroupPiece(center, turn, 90f, 1.6f, p => BuildLockers(p.Item1, p.Item2));
                GroupPiece(center, turn, 0f, 0f, p => BuildOpenCrate(p.Item1, p.Item2));
                break;
            case CampGroup.Work:
                GroupPiece(center, turn, 180f, 1.5f, p => BuildWorkbench(p.Item1, p.Item2));
                GroupPiece(center, turn, 100f, 1.7f, p => BuildShelfUnit(p.Item1, p.Item2));
                GroupPiece(center, turn, 260f, 1.7f, p => BuildToolRack(p.Item1, p.Item2 + 180f));
                GroupPiece(center, turn, 30f, 1.4f, p => BuildOpenCrate(p.Item1, p.Item2));
                break;
            case CampGroup.Store:
                GroupPiece(center, turn, 150f, 1.6f, p => BuildShelfUnit(p.Item1, p.Item2));
                GroupPiece(center, turn, 210f, 1.6f, p => BuildShelfUnit(p.Item1, p.Item2));
                GroupPiece(center, turn, 90f, 1.5f, p => BuildCrateStack(p.Item1, p.Item2));
                GroupPiece(center, turn, 270f, 1.5f, p => BuildOpenCrate(p.Item1, p.Item2));
                GroupPiece(center, turn, 0f, 1.2f, p => BuildSackPile(p.Item1, p.Item2));
                break;
            case CampGroup.Ore:
                GroupPiece(center, turn, 180f, 1.4f, p => BuildOreBin(p.Item1, p.Item2));
                GroupPiece(center, turn, 90f, 1.6f, p => BuildBrokenCart(p.Item1, p.Item2));
                GroupPiece(center, turn, 270f, 1.6f, p => BuildOpenCrate(p.Item1, p.Item2));
                GroupPiece(center, turn, 20f, 1.4f, p => BuildSackPile(p.Item1, p.Item2));
                break;
            default:
                GroupPiece(center, turn, 150f, 1.4f, p => BuildPlanter(p.Item1, p.Item2));
                GroupPiece(center, turn, 210f, 1.4f, p => BuildPlanter(p.Item1, p.Item2));
                GroupPiece(center, turn, 90f, 1.6f, p => BuildShelfUnit(p.Item1, p.Item2));
                GroupPiece(center, turn, 0f, 1.2f, p => BuildSackPile(p.Item1, p.Item2));
                break;
        }
    }

    private void GroupPiece(Vector3 center, Quaternion turn, float angle, float distance, System.Action<(Vector3, float)> build)
    {
        Vector3 offset = turn * Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
        Vector2 spot = new Vector2(center.x + offset.x, center.z + offset.z);
        if (!Layout.IsOpenAt(spot) || Mathf.Abs(Layout.SampleFloor(spot) - center.y) > 0.4f)
        {
            return;
        }

        float yaw = distance < 0.1f ? turn.eulerAngles.y + DressRange(-20f, 20f) : Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
        build((new Vector3(spot.x, Layout.SampleFloor(spot), spot.y), yaw));
    }

    private void BuildLanternPost(Vector3 floorPoint)
    {
        Transform prop = NewProp("LanternPost", floorPoint, DressRange(0f, 360f));
        Prims.Box(prop, "Post", new Vector3(0f, 1.1f, 0f), new Vector3(0.14f, 2.2f, 0.14f), woodMaterial, true);
        Prims.Box(prop, "Foot", new Vector3(0f, 0.08f, 0f), new Vector3(0.5f, 0.16f, 0.5f), woodMaterial);
        Prims.Box(prop, "Arm", new Vector3(0f, 2.1f, 0.22f), new Vector3(0.06f, 0.06f, 0.5f), metalMaterial);
        Prims.Box(prop, "Cap", new Vector3(0f, 1.98f, 0.42f), new Vector3(0.2f, 0.05f, 0.2f), metalMaterial);
        Prims.Tube(prop, "Glass", new Vector3(0f, 1.82f, 0.42f), new Vector3(0.15f, 0.13f, 0.15f), lampLensMaterial);
        FinishProp(prop);
        AddLight(prop.TransformPoint(new Vector3(0f, 1.75f, 0.42f)), new Color(1f, 0.78f, 0.5f), 8f, 2.6f);
    }

    private void BuildOpenCrate(Vector3 floorPoint, float yaw)
    {
        Transform prop = NewProp("OpenCrate", floorPoint, yaw);
        Prims.Box(prop, "Base", new Vector3(0f, 0.05f, 0f), new Vector3(1f, 0.1f, 0.8f), woodMaterial, true);
        Prims.Box(prop, "WallF", new Vector3(0f, 0.35f, -0.37f), new Vector3(1f, 0.6f, 0.06f), woodMaterial, true);
        Prims.Box(prop, "WallB", new Vector3(0f, 0.35f, 0.37f), new Vector3(1f, 0.6f, 0.06f), woodMaterial, true);
        Prims.Box(prop, "WallL", new Vector3(-0.47f, 0.35f, 0f), new Vector3(0.06f, 0.6f, 0.8f), woodMaterial, true);
        Prims.Box(prop, "WallR", new Vector3(0.47f, 0.35f, 0f), new Vector3(0.06f, 0.6f, 0.8f), woodMaterial, true);
        Prims.Box(prop, "Lid", new Vector3(0.75f, 0.06f, 0.1f), new Vector3(0.9f, 0.06f, 0.75f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
        Prims.Box(prop, "Straw", new Vector3(0f, 0.2f, 0f), new Vector3(0.86f, 0.12f, 0.66f), sackMaterial);
        FinishProp(prop);
        AddFurnitureLoot(prop.TransformPoint(new Vector3(0f, 0.45f, 0f)));
    }
}
