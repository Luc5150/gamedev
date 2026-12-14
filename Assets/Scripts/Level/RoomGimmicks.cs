using System.Collections.Generic;
using UnityEngine;

public struct LevelItemSpot
{
    public Vector3 Point;
    public ItemKind Kind;
    public float Yaw;
}

public partial class FacilityGenerator
{
    public static readonly List<LevelItemSpot> PrizeSpots = new List<LevelItemSpot>();
    public static readonly List<LevelItemSpot> ClutterSpots = new List<LevelItemSpot>();

    private void BuildRoomGimmicks()
    {
        PrizeSpots.Clear();
        ClutterSpots.Clear();
        foreach (CavernGimmick gimmick in Layout.Gimmicks)
        {
            switch (gimmick.Kind)
            {
                case CavernGimmickKind.PlankPit:
                    BuildPlankPit(gimmick);
                    break;
                case CavernGimmickKind.Collapse:
                    BuildCollapsePit(gimmick);
                    break;
                case CavernGimmickKind.Squeeze:
                    BuildSqueeze(gimmick, false);
                    break;
                case CavernGimmickKind.CrateWall:
                    BuildSqueeze(gimmick, true);
                    break;
                case CavernGimmickKind.RockPile:
                    BuildRockPile(gimmick);
                    break;
            }
        }

        foreach (CavernTier tier in Layout.Tiers)
        {
            DressTier(tier);
        }

        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (CavernLayout.TakesRelief(chamber))
            {
                ScatterClutter(chamber);
            }
        }
    }

    private void AddPrize(Vector3 floorPoint, ItemKind kind)
    {
        PrizeSpots.Add(new LevelItemSpot { Point = floorPoint + Vector3.up * 0.7f, Kind = kind, Yaw = DressRange(0f, 360f) });
        AddKeepClear(new Vector2(floorPoint.x, floorPoint.z), 1.5f);
    }

    private void AddClutter(Vector3 floorPoint, ItemKind kind)
    {
        ClutterSpots.Add(new LevelItemSpot { Point = floorPoint + Vector3.up * 0.55f, Kind = kind, Yaw = DressRange(0f, 360f) });
    }

    private void BuildPlankPit(CavernGimmick gimmick)
    {
        Vector3 along = gimmick.PlankB - gimmick.PlankA;
        Vector3 middle = (gimmick.PlankA + gimmick.PlankB) * 0.5f + Vector3.up * 0.12f;
        Quaternion facing = Quaternion.LookRotation(new Vector3(along.x, 0f, along.z));
        Quaternion sag = facing * Quaternion.Euler(0f, 0f, DressRange(-4f, 4f));
        CreateBlock("PitPlank", geometryRoot, middle, sag, new Vector3(1.1f, 0.16f, along.magnitude), woodMaterial, CaveLightLayer);
        CreateBlock("PitPlankEnd", geometryRoot, gimmick.PlankA + Vector3.up * 0.08f, facing, new Vector3(1.6f, 0.3f, 0.6f), boulderMaterial, CaveLightLayer);
        CreateBlock("PitPlankEnd", geometryRoot, gimmick.PlankB + Vector3.up * 0.08f, facing, new Vector3(1.6f, 0.3f, 0.6f), boulderMaterial, CaveLightLayer);
        AddPrize(gimmick.Prize, dressRandom.Next(2) == 0 ? ItemKind.AlienIdol : ItemKind.MeteorShard);
        if (dressRandom.Next(100) < 45)
        {
            Vector2 center = new Vector2(gimmick.Mouth.x, gimmick.Mouth.z);
            Vector2 side = new Vector2(-gimmick.Facing.y, gimmick.Facing.x);
            Vector2 foot = center + side * (gimmick.Radius - 1.2f);
            Vector2 top = center + side * (gimmick.Radius + 1.2f);
            BuildClimbLadder(new Vector3(foot.x, gimmick.Prize.y, foot.y), new Vector3(top.x, gimmick.Mouth.y, top.y));
        }

        AddLight(gimmick.Prize + Vector3.up * 1.4f, new Color(0.5f, 0.85f, 1f), 6f, 1.1f);
    }

    private void BuildCollapsePit(CavernGimmick gimmick)
    {
        Vector3 along = gimmick.PlankB - gimmick.PlankA;
        float length = new Vector2(along.x, along.z).magnitude;
        GameObject root = new GameObject("CollapsingWalkway");
        root.transform.SetParent(doorRoot, false);
        root.transform.SetPositionAndRotation(gimmick.PlankA, Quaternion.LookRotation(new Vector3(along.x, 0f, along.z)));
        int boards = Mathf.Max(4, Mathf.RoundToInt(length / 0.55f));
        for (int i = 0; i < boards; i++)
        {
            float z = (i + 0.5f) * length / boards;
            GameObject board = Prims.Box(root.transform, "WalkBoard", new Vector3(DressRange(-0.05f, 0.05f), 0.1f, z), new Vector3(1.4f, 0.1f, length / boards - 0.06f), woodMaterial, true);
            board.transform.localRotation = Quaternion.Euler(0f, DressRange(-3f, 3f), DressRange(-2f, 2f));
        }

        Prims.Box(root.transform, "WalkRope", new Vector3(0.72f, 0.75f, length * 0.5f), new Vector3(0.05f, 0.05f, length), cableMaterial);
        Prims.Box(root.transform, "WalkRope", new Vector3(-0.72f, 0.75f, length * 0.5f), new Vector3(0.05f, 0.05f, length), cableMaterial);
        Prims.SetLayers(root.transform, CaveLightLayer);
        CollapsingWalkway walkway = root.AddComponent<CollapsingWalkway>();
        walkway.Setup(length, 1.6f);
        CreateBlock("IslandCap", geometryRoot, gimmick.Prize + Vector3.down * 0.25f, Quaternion.Euler(0f, DressRange(0f, 90f), 0f), new Vector3(2.4f, 0.6f, 2.4f), boulderMaterial, CaveLightLayer);
        AddPrize(gimmick.Prize, ItemKind.AlienIdol);
        BuildOilLamp(gimmick.PlankA + new Vector3(-gimmick.Facing.y, 0f, gimmick.Facing.x) * 1.3f, 1.1f);
    }

    private void BuildSqueeze(CavernGimmick gimmick, bool blocked)
    {
        Vector3 mouth = gimmick.Mouth;
        Vector3 facing = new Vector3(gimmick.Facing.x, 0f, gimmick.Facing.y);
        Vector3 side = new Vector3(-facing.z, 0f, facing.x);
        float ceiling = Layout.SampleCeiling(new Vector2(mouth.x, mouth.z));
        if (ceiling - mouth.y > 4.5f)
        {
            float beam = Mathf.Min(ceiling - 0.3f, mouth.y + 3.6f);
            CreateBlock("SqueezeBeam", geometryRoot, new Vector3(mouth.x, beam, mouth.z), Quaternion.LookRotation(side), new Vector3(0.35f, 0.35f, 3.8f), woodMaterial, CaveLightLayer);
            CreateBlock("SqueezePost", geometryRoot, mouth + side * 1.5f + Vector3.up * (beam - mouth.y) * 0.5f, Quaternion.identity, new Vector3(0.3f, beam - mouth.y, 0.3f), woodMaterial, CaveLightLayer);
            CreateBlock("SqueezePost", geometryRoot, mouth - side * 1.5f + Vector3.up * (beam - mouth.y) * 0.5f, Quaternion.identity, new Vector3(0.3f, beam - mouth.y, 0.3f), woodMaterial, CaveLightLayer);
        }

        if (blocked)
        {
            AddPrize(gimmick.Prize + side * 0.9f, ItemKind.MeteorShard);
            AddPrize(gimmick.Prize - side * 0.9f, ItemKind.AlienIdol);
            Vector3 inner = mouth + facing * 0.6f;
            AddClutter(inner + side * 0.8f, ItemKind.Crate);
            AddClutter(inner - side * 0.8f, ItemKind.Crate);
            AddClutter(inner + Vector3.up * 0.75f, ItemKind.Crate);
            AddClutter(inner - facing * 1.2f, ItemKind.Crate);
        }
        else
        {
            AddPrize(gimmick.Prize, ItemKind.FossilSkull);
            BuildSmallCrystals(gimmick.Prize - facing * 1.6f + side * 1.4f, CrystalColors[dressRandom.Next(CrystalColors.Length)], true);
        }
    }

    private void BuildRockPile(CavernGimmick gimmick)
    {
        Vector3 center = gimmick.Prize;
        AddPrize(center, ItemKind.Relic);
        int ring = 5;
        float turn = DressRange(0f, 360f);
        for (int i = 0; i < ring; i++)
        {
            Vector3 offset = Quaternion.Euler(0f, turn + i * 360f / ring, 0f) * Vector3.forward * 1.25f;
            AddClutter(center + offset, ItemKind.LooseRock);
        }

        for (int i = 0; i < 3; i++)
        {
            Vector3 offset = Quaternion.Euler(0f, turn + 36f + i * 120f, 0f) * Vector3.forward * 0.6f;
            AddClutter(center + offset + Vector3.up * 0.85f, ItemKind.LooseRock);
        }

        AddClutter(center + Vector3.up * 1.6f, ItemKind.LooseRock);
    }

    private void DressTier(CavernTier tier)
    {
        if (!FloorNear(tier.Spot, 0.6f))
        {
            return;
        }

        if (tier.Raised)
        {
            bonusLootSpots.Add(tier.Spot + Vector3.up * 0.6f);
            if (!tier.Ramp && dressRandom.Next(100) < 50)
            {
                BuildClimbLadder(tier.Low, tier.High);
            }
        }
        else
        {
            bonusLootSpots.Add(tier.Spot + Vector3.up * 0.6f);
            if (dressRandom.Next(100) < 35)
            {
                BuildOilLamp(tier.Spot + new Vector3(DressRange(-1.5f, 1.5f), 0f, DressRange(-1.5f, 1.5f)), 0.8f);
            }
        }
    }

    private void ScatterClutter(CavernChamber chamber)
    {
        int clusters = 1 + dressRandom.Next(2);
        for (int c = 0; c < clusters; c++)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float angle = DressRange(0f, Mathf.PI * 2f);
                Vector2 anchor = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * chamber.RadiusAtAngle(angle) * DressRange(0.5f, 0.78f);
                if (!Layout.IsOpenAt(anchor) || DistanceToKeepClear(anchor) < 2.5f || Mathf.Abs(Layout.SampleFloor(anchor) - chamber.Floor) > 0.6f)
                {
                    continue;
                }

                Vector3 basePoint = new Vector3(anchor.x, Layout.SampleFloor(anchor), anchor.y);
                int count = 2 + dressRandom.Next(2);
                ItemKind kind = dressRandom.Next(2) == 0 ? ItemKind.Crate : ItemKind.LooseRock;
                for (int i = 0; i < count; i++)
                {
                    Vector3 offset = new Vector3(DressRange(-1.3f, 1.3f), i == count - 1 && kind == ItemKind.Crate ? 0.8f : 0f, DressRange(-1.3f, 1.3f));
                    if (i == count - 1 && kind == ItemKind.Crate)
                    {
                        offset = new Vector3(offset.x * 0.2f, offset.y, offset.z * 0.2f);
                    }

                    AddClutter(basePoint + offset, kind);
                }

                AddKeepClear(anchor, 2f);
                break;
            }
        }
    }
}
