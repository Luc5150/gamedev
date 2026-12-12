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
        new Batch { Kind = ItemKind.Lure, FirstHalf = 2, DeepHalf = 1 }
    };

    public static int Spawn(FacilityGenerator generator, System.Random random, Transform parent)
    {
        ItemNet net = ItemNet.Instance;
        if (net == null || generator.Layout == null)
        {
            return 0;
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
                    bool heavy = batch.Kind != ItemKind.Lure && batch.Kind != ItemKind.Sample;
                    Vector3 point = generator.RandomFloorPoint(deep, heavy ? 2 : 1, random);
                    float yaw = (float)random.NextDouble() * 360f;
                    int itemId = id++;
                    if (point == Vector3.zero || generator.InTrainCorridor(new Vector2(point.x, point.z), 0.5f))
                    {
                        continue;
                    }

                    net.SpawnLocal(itemId, batch.Kind, point + Vector3.up * 0.6f, Quaternion.Euler(0f, yaw, 0f), parent);
                    if (batch.Kind == ItemKind.MoonOre)
                    {
                        ore++;
                    }
                }
            }
        }

        ItemKind[] highLoot = { ItemKind.Crystal, ItemKind.Electronic, ItemKind.Sample };
        int highId = 900;
        foreach (Vector3 spot in LowGravityZone.HighSpots)
        {
            ItemKind kind = highLoot[(highId - 900) % highLoot.Length];
            net.SpawnLocal(highId++, kind, spot + Vector3.up * 0.4f, Quaternion.identity, parent);
        }

        ItemKind[] scaffoldLoot = { ItemKind.Electronic, ItemKind.Crystal, ItemKind.MoonOre, ItemKind.Sample };
        int scaffoldId = 1000;
        foreach (Vector3 spot in MiningScaffold.HighSpots)
        {
            KitRoom room = generator.Layout.RoomContaining(new Vector2(spot.x, spot.z));
            if (room == null || room.Hops < 1)
            {
                scaffoldId++;
                continue;
            }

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
            Vector3 pearlSpot = generator.RandomFloorPoint(i % 2 == 0, 3, random);
            if (pearlSpot != Vector3.zero)
            {
                net.SpawnLocal(1500 + i, ItemKind.GravityPearl, pearlSpot + Vector3.up * 0.5f, Quaternion.identity, parent);
            }
        }

        ItemKind[] gear = { ItemKind.Dynamite, ItemKind.Dynamite, ItemKind.KnockbackGun };
        for (int i = 0; i < gear.Length; i++)
        {
            Vector3 gearSpot = generator.RandomFloorPoint(i % 2 == 1, 1, random);
            if (gearSpot != Vector3.zero)
            {
                net.SpawnLocal(1520 + i, gear[i], gearSpot + Vector3.up * 0.5f, Quaternion.identity, parent);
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
