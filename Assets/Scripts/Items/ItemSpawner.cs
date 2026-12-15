using System.Collections.Generic;
using UnityEngine;

public static class ItemSpawner
{
    private struct Batch
    {
        public ItemKind Kind;
        public int FirstHalf;
        public int DeepHalf;
    }

    private static readonly Batch[] Batches =
    {
        new Batch { Kind = ItemKind.MoonOre, FirstHalf = 4, DeepHalf = 5 },
        new Batch { Kind = ItemKind.Boulder, FirstHalf = 1, DeepHalf = 3 },
        new Batch { Kind = ItemKind.Crystal, FirstHalf = 3, DeepHalf = 4 },
        new Batch { Kind = ItemKind.Sample, FirstHalf = 2, DeepHalf = 3 },
        new Batch { Kind = ItemKind.Electronic, FirstHalf = 2, DeepHalf = 4 },
        new Batch { Kind = ItemKind.Lure, FirstHalf = 2, DeepHalf = 1 },
        new Batch { Kind = ItemKind.MoonMushroom, FirstHalf = 3, DeepHalf = 2 },
        new Batch { Kind = ItemKind.MeteorShard, FirstHalf = 2, DeepHalf = 3 },
        new Batch { Kind = ItemKind.AlienIdol, FirstHalf = 0, DeepHalf = 1 },
        new Batch { Kind = ItemKind.FossilSkull, FirstHalf = 0, DeepHalf = 1 },
        new Batch { Kind = ItemKind.AncientEngine, FirstHalf = 0, DeepHalf = 1 }
    };

    public const float MinSpacing = 7f;
    private const float HazardClearance = 4.5f;
    private static readonly List<Vector3> placed = new List<Vector3>();

    public static bool SpotIsClear(Vector3 point, float spacing)
    {
        foreach (Vector3 other in placed)
        {
            Vector3 offset = other - point;
            if (new Vector2(offset.x, offset.z).magnitude < spacing && Mathf.Abs(offset.y) < 6f)
            {
                return false;
            }
        }

        foreach (Mine mine in Mine.All)
        {
            if (mine != null && (mine.transform.position - point).magnitude < HazardClearance)
            {
                return false;
            }
        }

        foreach (LaserTrap laser in LaserTrap.All)
        {
            if (laser != null && (laser.transform.position - point).magnitude < HazardClearance)
            {
                return false;
            }
        }

        return true;
    }

    private static Vector3 SpreadPoint(FacilityGenerator generator, bool deep, int minHops, System.Random random)
    {
        Vector3 fallback = Vector3.zero;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector3 point = generator.RandomFloorPoint(deep, minHops, random);
            if (point == Vector3.zero)
            {
                continue;
            }

            if (SpotIsClear(point, attempt < 7 ? MinSpacing : MinSpacing * 0.5f))
            {
                return point;
            }

            fallback = point;
        }

        return SpotIsClear(fallback, 2.5f) ? fallback : Vector3.zero;
    }

    private static readonly List<FurnitureLootSpot> furnitureLeft = new List<FurnitureLootSpot>();

    private static bool TakeFurnitureSpot(bool deep, int minHops, System.Random random, out Vector3 point)
    {
        point = Vector3.zero;
        for (int hops = minHops; hops >= 1; hops--)
        {
            List<int> options = new List<int>();
            for (int i = 0; i < furnitureLeft.Count; i++)
            {
                FurnitureLootSpot spot = furnitureLeft[i];
                if (spot.Deep == deep && spot.Hops >= hops && SpotIsClear(spot.Point, MinSpacing * 0.6f))
                {
                    options.Add(i);
                }
            }

            if (options.Count > 0)
            {
                int pick = options[random.Next(options.Count)];
                point = furnitureLeft[pick].Point;
                furnitureLeft.RemoveAt(pick);
                return true;
            }
        }

        return false;
    }

    public static int Spawn(FacilityGenerator generator, System.Random random, Transform parent)
    {
        ItemNet net = ItemNet.Instance;
        if (net == null || generator.Layout == null)
        {
            return 0;
        }

        placed.Clear();
        furnitureLeft.Clear();
        furnitureLeft.AddRange(FacilityGenerator.FurnitureLootSpots);
        foreach (Vector3 spot in FacilityGenerator.GroupLootSpots)
        {
            placed.Add(spot);
        }

        foreach (BoulderChase chase in BoulderChase.All)
        {
            placed.Add(chase.RelicSpot);
        }

        int prizeId = 3000;
        foreach (LevelItemSpot spot in FacilityGenerator.PrizeSpots)
        {
            int itemId = prizeId++;
            placed.Add(spot.Point);
            net.SpawnLocal(itemId, spot.Kind, spot.Point, Quaternion.Euler(0f, spot.Yaw, 0f), parent);
        }

        List<ItemKind> handKinds = new List<ItemKind>();
        foreach (Batch batch in Batches)
        {
            if (ItemCatalog.Get(batch.Kind).Weight < 60f && !handKinds.Contains(batch.Kind))
            {
                handKinds.Add(batch.Kind);
            }
        }

        int handId = 4000;
        foreach (Vector3 spot in FacilityGenerator.HandLootSpots)
        {
            if (handKinds.Count == 0)
            {
                break;
            }

            int itemId = handId++;
            ItemKind kind = handKinds[random.Next(handKinds.Count)];
            placed.Add(spot);
            net.SpawnLocal(itemId, kind, spot + Vector3.up * 0.6f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), parent);
        }

        int clutterId = 2000;
        foreach (LevelItemSpot spot in FacilityGenerator.ClutterSpots)
        {
            int itemId = clutterId++;
            if (generator.InTrainCorridor(new Vector2(spot.Point.x, spot.Point.z), 1f))
            {
                continue;
            }

            net.SpawnLocal(itemId, spot.Kind, spot.Point, Quaternion.Euler(0f, spot.Yaw, 0f), parent);
        }

        int id = 1;
        int ore = 0;
        foreach (Batch batch in Batches)
        {
            foreach (bool deep in new[] { false, true })
            {
                int count = deep ? batch.DeepHalf : batch.FirstHalf;
                for (int i = 0; i < count; i++)
                {
                    bool heavy = batch.Kind != ItemKind.Lure && batch.Kind != ItemKind.Sample && batch.Kind != ItemKind.MoonMushroom;
                    bool huge = ItemCatalog.Get(batch.Kind).Weight >= 60f;
                    Vector3 point = Vector3.zero;
                    bool onFurniture = !huge && random.Next(100) < 60 && TakeFurnitureSpot(deep, huge ? 3 : heavy ? 2 : 1, random, out point);
                    if (!onFurniture)
                    {
                        point = SpreadPoint(generator, deep, huge ? 3 : heavy ? 2 : 1, random);
                    }
                    float yaw = (float)random.NextDouble() * 360f;
                    int itemId = id++;
                    if (point == Vector3.zero || generator.InTrainCorridor(new Vector2(point.x, point.z), 0.5f))
                    {
                        continue;
                    }

                    placed.Add(point);
                    net.SpawnLocal(itemId, batch.Kind, point + Vector3.up * (huge ? 0.9f : 0.6f), Quaternion.Euler(0f, yaw, 0f), parent);
                    if (batch.Kind == ItemKind.MoonOre)
                    {
                        ore++;
                    }
                }
            }
        }

        ItemKind[] bonusKinds = { ItemKind.Crystal, ItemKind.MeteorShard, ItemKind.Electronic, ItemKind.AlienIdol };
        int bonusId = 700;
        foreach (Vector3 spot in FacilityGenerator.BonusLootSpots)
        {
            ItemKind kind = bonusKinds[(bonusId - 700) % bonusKinds.Length];
            int itemId = bonusId++;
            if (!SpotIsClear(spot, 2.5f) || generator.InTrainCorridor(new Vector2(spot.x, spot.z), 0.5f))
            {
                continue;
            }

            placed.Add(spot);
            net.SpawnLocal(itemId, kind, spot, Quaternion.identity, parent);
        }

        ItemKind[] highLoot = { ItemKind.Crystal, ItemKind.Electronic, ItemKind.Sample };
        int highId = 900;
        foreach (Vector3 spot in LowGravityZone.HighSpots)
        {
            if (!SpotIsClear(spot, MinSpacing))
            {
                highId++;
                continue;
            }

            placed.Add(spot);
            ItemKind kind = highLoot[(highId - 900) % highLoot.Length];
            net.SpawnLocal(highId++, kind, spot + Vector3.up * 0.4f, Quaternion.identity, parent);
        }

        ItemKind[] scaffoldLoot = { ItemKind.AlienIdol, ItemKind.MeteorShard, ItemKind.Electronic, ItemKind.Crystal };
        int scaffoldId = 1000;
        foreach (Vector3 spot in MiningScaffold.HighSpots)
        {
            KitRoom room = generator.Layout.RoomContaining(new Vector2(spot.x, spot.z));
            if (room == null || room.Hops < 1 || !SpotIsClear(spot, MinSpacing))
            {
                scaffoldId++;
                continue;
            }

            placed.Add(spot);

            ItemKind kind = scaffoldLoot[(scaffoldId - 1000) % scaffoldLoot.Length];
            net.SpawnLocal(scaffoldId++, kind, spot + Vector3.up * 0.4f, Quaternion.identity, parent);
            if (kind == ItemKind.MoonOre)
            {
                ore++;
            }
        }

        int pearls = FacilityGenerator.CurrentLevel >= 3 ? 2 : 1;
        for (int i = 0; i < pearls; i++)
        {
            Vector3 pearlSpot = SpreadPoint(generator, i % 2 == 0, 3, random);
            if (pearlSpot != Vector3.zero)
            {
                placed.Add(pearlSpot);
                net.SpawnLocal(1500 + i, ItemKind.GravityPearl, pearlSpot + Vector3.up * 0.5f, Quaternion.identity, parent);
            }
        }

        ItemKind[] gear = { ItemKind.Dynamite, ItemKind.Dynamite, ItemKind.KnockbackGun };
        for (int i = 0; i < gear.Length; i++)
        {
            Vector3 gearSpot = SpreadPoint(generator, i % 2 == 1, 1, random);
            if (gearSpot != Vector3.zero)
            {
                placed.Add(gearSpot);
                net.SpawnLocal(1520 + i, gear[i], gearSpot + Vector3.up * 0.5f, Quaternion.identity, parent);
            }
        }

        if (TrainEvents.Active == TrainEventKind.LostPart)
        {
            Vector3 spareSpot = Vector3.zero;
            for (int hops = 4; hops >= 1 && spareSpot == Vector3.zero; hops--)
            {
                spareSpot = SpreadPoint(generator, true, hops, random);
            }

            if (spareSpot == Vector3.zero)
            {
                spareSpot = generator.RandomFloorPoint(false, 1, random);
            }

            if (spareSpot != Vector3.zero)
            {
                placed.Add(spareSpot);
                net.SpawnLocal(TrainEvents.SparePartId, ItemKind.TrainPart, spareSpot + Vector3.up * 0.6f, Quaternion.identity, parent);
            }
        }

        int stackId = 1700;
        foreach (Vector3 spot in FacilityGenerator.GroupLootSpots)
        {
            net.SpawnLocal(stackId++, ItemKind.Boulder, spot + new Vector3(0.6f, 0.2f, 0f), Quaternion.identity, parent);
            net.SpawnLocal(stackId++, ItemKind.Relic, spot + new Vector3(-0.8f, 0.2f, 0.4f), Quaternion.identity, parent);
        }

        foreach (BoulderChase chase in BoulderChase.All)
        {
            net.SpawnLocal(chase.RelicId, ItemKind.Relic, chase.RelicSpot, Quaternion.identity, parent);
        }

        return ore;
    }
}
