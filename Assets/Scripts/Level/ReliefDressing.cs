using System.Collections.Generic;
using UnityEngine;

public partial class FacilityGenerator
{
    private Material ladderWood;
    private Material mushroomMaterial;

    private void ReserveRelief()
    {
        foreach (CavernRelief relief in Layout.Reliefs)
        {
            Vector2 center = new Vector2(relief.Center.x, relief.Center.z);
            switch (relief.Kind)
            {
                case CavernReliefKind.Pillar:
                    AddKeepClear(center, relief.Radius + 1.2f);
                    break;
                case CavernReliefKind.Mesa:
                    AddKeepClear(center, relief.Radius + 1f);
                    AddKeepClear(new Vector2(relief.ClimbFoot.x, relief.ClimbFoot.z), 1.2f);
                    break;
                case CavernReliefKind.Shelf:
                    AddKeepClear(new Vector2(relief.ClimbFoot.x, relief.ClimbFoot.z), 1.4f);
                    AddKeepClear(new Vector2(relief.ClimbTop.x, relief.ClimbTop.z), 1.2f);
                    break;
            }
        }

        foreach (CavernGimmick gimmick in Layout.Gimmicks)
        {
            AddKeepClear(new Vector2(gimmick.Mouth.x, gimmick.Mouth.z), gimmick.Radius + 1.2f);
            AddKeepClear(new Vector2(gimmick.Prize.x, gimmick.Prize.z), 1.6f);
            if (gimmick.Kind == CavernGimmickKind.PlankPit || gimmick.Kind == CavernGimmickKind.Collapse)
            {
                AddKeepClear(new Vector2(gimmick.PlankA.x, gimmick.PlankA.z), 1.6f);
                AddKeepClear(new Vector2(gimmick.PlankB.x, gimmick.PlankB.z), 1.6f);
            }
        }

        foreach (CavernTier tier in Layout.Tiers)
        {
            AddKeepClear(new Vector2(tier.Low.x, tier.Low.z), 1.3f);
            AddKeepClear(new Vector2(tier.High.x, tier.High.z), 1.3f);
        }

        foreach (CavernNook nook in Layout.Nooks)
        {
            for (float s = CavernLayout.RailWidth * 0.5f; s <= nook.Tunnel.Length; s += 2f)
            {
                AddKeepClear(nook.Tunnel.PointAt(s), nook.Tunnel.Width * 0.5f);
            }
        }
    }

    private void BuildReliefDressing()
    {
        ladderWood = RuntimeMaterials.Lit(new Color(0.36f, 0.25f, 0.15f), "Relief_Ladder");
        mushroomMaterial = RuntimeMaterials.Glow(new Color(0.35f, 0.95f, 0.85f), "Relief_Mushroom", 0.45f);
        foreach (CavernRelief relief in Layout.Reliefs)
        {
            switch (relief.Kind)
            {
                case CavernReliefKind.Mesa:
                    DressMesa(relief);
                    break;
                case CavernReliefKind.Shelf:
                    DressShelf(relief);
                    break;
                case CavernReliefKind.Pit:
                    DressPit(relief);
                    break;
                case CavernReliefKind.Pillar:
                    DressPillar(relief);
                    break;
                case CavernReliefKind.LowRoof:
                    DressLowRoof(relief);
                    break;
            }
        }

        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (!CavernLayout.TakesRelief(chamber))
            {
                continue;
            }

            int wallClusters = 2 + dressRandom.Next(2);
            Color color = CrystalColors[dressRandom.Next(CrystalColors.Length)];
            for (int i = 0; i < wallClusters; i++)
            {
                BuildWallCrystals(chamber, color, i < 2);
            }

            if (DoorCount(chamber.Room) >= 3)
            {
                BuildHangingLantern(chamber);
            }

            ScatterStalagmites(chamber, 3, 1.5f, 4f);
            ScatterBoulders(chamber, 3, 0.6f, 1.4f, 0.3f, 0.95f);
        }

        BuildRoomGimmicks();
        BuildPlannedLadders();
        BuildNookDressing();
        BuildDoorwayMarkers();
        BuildTrackSupports();
    }

    private static int DoorCount(KitRoom room)
    {
        int count = 0;
        if (room == null)
        {
            return count;
        }

        for (int direction = 0; direction < 4; direction++)
        {
            if (room.Doors[direction])
            {
                count++;
            }
        }

        return count;
    }

    private bool FloorNear(Vector3 point, float tolerance)
    {
        Vector2 flat = new Vector2(point.x, point.z);
        return Layout.IsOpenAt(flat) && Mathf.Abs(Layout.SampleFloor(flat) - point.y) <= tolerance;
    }

    private void DressMesa(CavernRelief relief)
    {
        Vector3 top = relief.Center;
        bonusLootSpots.Add(top + Vector3.up * 0.6f);
        if (dressRandom.Next(2) == 0)
        {
            BuildOilLamp(top + new Vector3(DressRange(-1f, 1f), 0f, DressRange(-1f, 1f)), 0.7f);
        }
        else
        {
            BuildSmallCrystals(top + new Vector3(DressRange(-1.2f, 1.2f), 0f, DressRange(-1.2f, 1.2f)), CrystalColors[dressRandom.Next(CrystalColors.Length)], true);
        }
    }

    private void DressShelf(CavernRelief relief)
    {
        Vector2 lip = new Vector2(relief.ClimbTop.x, relief.ClimbTop.z);
        CavernChamber chamber = Layout.Chambers[relief.Chamber];
        Vector2 outward = (lip - chamber.Center).normalized;
        Vector2 back = lip + outward * Mathf.Clamp(relief.Radius * 0.5f, 1f, 2.5f);
        Vector3 shelfPoint = new Vector3(back.x, relief.Center.y, back.y);
        if (FloorNear(shelfPoint, 0.4f))
        {
            BuildOilLamp(shelfPoint, 1.1f);
            bonusLootSpots.Add(shelfPoint + Vector3.up * 0.6f + new Vector3(-outward.y, 0f, outward.x) * 1.4f);
            if (dressRandom.Next(2) == 0)
            {
                BuildCrate(shelfPoint + new Vector3(outward.y, 0f, -outward.x) * 1.6f, DressRange(0f, 360f), 0.9f);
            }
        }
    }

    private void DressPit(CavernRelief relief)
    {
        Vector3 bottom = relief.Center;
        bonusLootSpots.Add(bottom + Vector3.up * 0.6f);
        Transform prop = NewProp("PitMushrooms", bottom, DressRange(0f, 360f));
        int caps = 4 + dressRandom.Next(4);
        for (int i = 0; i < caps; i++)
        {
            float angle = DressRange(0f, Mathf.PI * 2f);
            float reach = DressRange(0.8f, relief.Radius * 0.55f);
            Vector2 flat = new Vector2(bottom.x + Mathf.Cos(angle) * reach, bottom.z + Mathf.Sin(angle) * reach);
            float y = Layout.SampleFloor(flat) - bottom.y;
            float stem = DressRange(0.25f, 0.7f);
            Vector3 local = Quaternion.Inverse(prop.rotation) * new Vector3(flat.x - bottom.x, y, flat.y - bottom.z);
            Prims.Tube(prop, "Stem", local + Vector3.up * stem * 0.5f, new Vector3(0.12f, stem * 0.5f, 0.12f), canvasMaterial);
            Prims.Ball(prop, "Cap", local + Vector3.up * stem, new Vector3(0.5f, 0.22f, 0.5f) * DressRange(0.7f, 1.4f), mushroomMaterial);
        }

        FinishProp(prop);
        AddLight(bottom + Vector3.up * 1.2f, new Color(0.35f, 0.95f, 0.85f), 8f, 1.6f);
    }

    private void DressPillar(CavernRelief relief)
    {
        CavernChamber chamber = Layout.Chambers[relief.Chamber];
        Vector2 center = new Vector2(relief.Center.x, relief.Center.z);
        Vector2 toRoom = chamber.Center - center;
        if (toRoom.sqrMagnitude < 0.01f)
        {
            return;
        }

        toRoom.Normalize();
        Vector2 face = center + toRoom * (relief.Radius + 0.6f);
        if (!Layout.IsOpenAt(face))
        {
            return;
        }

        float floor = Layout.SampleFloor(face);
        float height = Mathf.Min(DressRange(0.9f, 2f), Layout.SampleCeiling(face) - floor - 1f);
        if (height > 0.8f && dressRandom.Next(2) == 0)
        {
            BuildWallShards(new Vector3(face.x, floor + height, face.y), new Vector3(toRoom.x, 0f, toRoom.y), CrystalColors[dressRandom.Next(CrystalColors.Length)], false);
        }
        else
        {
            Transform prop = NewProp("PillarBrace", new Vector3(face.x, floor, face.y), Mathf.Atan2(toRoom.x, toRoom.y) * Mathf.Rad2Deg);
            Prims.Box(prop, "Post", new Vector3(0f, 1.6f, 0f), new Vector3(0.3f, 3.2f, 0.3f), woodMaterial, true);
            Prims.Box(prop, "Brace", new Vector3(0f, 2.6f, -0.45f), new Vector3(0.18f, 1.4f, 0.18f), woodMaterial).transform.localRotation = Quaternion.Euler(-40f, 0f, 0f);
            FinishProp(prop);
            BuildOilLamp(new Vector3(face.x, floor, face.y) + new Vector3(toRoom.x, 0f, toRoom.y) * 0.3f + Vector3.up * 2.2f, 0f);
        }
    }

    private void DressLowRoof(CavernRelief relief)
    {
        Vector2 flat = new Vector2(relief.Center.x, relief.Center.z);
        if (!Layout.IsOpenAt(flat))
        {
            return;
        }

        float floor = Layout.SampleFloor(flat);
        float ceiling = Layout.SampleCeiling(flat);
        Transform prop = NewProp("LowRoofRoots", new Vector3(flat.x, ceiling, flat.y), DressRange(0f, 360f));
        for (int i = 0; i < 5; i++)
        {
            float hang = DressRange(0.5f, Mathf.Max(0.6f, (ceiling - floor) * 0.35f));
            Vector3 local = new Vector3(DressRange(-1.8f, 1.8f), -hang * 0.5f, DressRange(-1.8f, 1.8f));
            Prims.Box(prop, "Root", local, new Vector3(0.08f, hang, 0.08f), cableMaterial).transform.localRotation = Quaternion.Euler(DressRange(-12f, 12f), 0f, DressRange(-12f, 12f));
        }

        FinishProp(prop);
        bonusLootSpots.Add(new Vector3(flat.x, floor + 0.6f, flat.y));
    }

    private void BuildPlannedLadders()
    {
        foreach (CavernLadder ladder in Layout.Ladders)
        {
            BuildClimbLadder(ladder.Foot, ladder.Top);
        }
    }

    private void BuildClimbLadder(Vector3 foot, Vector3 top)
    {
        Vector2 footFlat = new Vector2(foot.x, foot.z);
        Vector2 topFlat = new Vector2(top.x, top.z);
        float low = Layout.IsOpenAt(footFlat) ? Layout.SampleFloor(footFlat) : foot.y;
        float high = Layout.IsOpenAt(topFlat) ? Layout.SampleFloor(topFlat) : top.y;
        if (high - low < 1.2f || (topFlat - footFlat).sqrMagnitude < 0.01f)
        {
            return;
        }

        Vector2 direction = (topFlat - footFlat).normalized;
        float span = (topFlat - footFlat).magnitude;
        float bottomAt = 0f;
        float rimAt = -1f;
        for (float d = 0f; d <= span; d += 0.1f)
        {
            float floor = Layout.SampleFloor(footFlat + direction * d);
            if (rimAt < 0f && floor <= low + 0.25f)
            {
                bottomAt = d;
            }

            if (rimAt < 0f && floor >= high - 0.25f)
            {
                rimAt = d;
            }
        }

        if (rimAt <= bottomAt)
        {
            rimAt = span;
        }

        Vector3 flat = new Vector3(direction.x, 0f, direction.y);
        float rise = high + 0.5f - low;
        float run = rimAt - bottomAt + 0.3f;
        bool landing = Mathf.Atan2(rise, run) * Mathf.Rad2Deg < 66f;
        Vector2 startFlat = footFlat + direction * (bottomAt - 0.3f);
        Vector2 endFlat = landing ? startFlat + direction * (rise / Mathf.Tan(78f * Mathf.Deg2Rad)) : footFlat + direction * rimAt;
        Vector3 start = new Vector3(startFlat.x, low, startFlat.y);
        Vector3 end = new Vector3(endFlat.x, high + 0.5f, endFlat.y);
        Vector3 along = end - start;
        Vector3 up = along.normalized;
        Vector3 outward = -flat - Vector3.Dot(-flat, up) * up;
        outward.Normalize();
        Quaternion rotation = Quaternion.LookRotation(outward, up);
        Transform holder = NewProp("ClimbLadder", start, 0f);
        GameObject board = Prims.Box(holder, "Ladder", Vector3.zero, new Vector3(0.9f, along.magnitude, 0.1f), ladderWood, true);
        board.transform.SetPositionAndRotation(start + along * 0.5f + outward * 0.22f, rotation);
        board.AddComponent<Ladder>();
        GameObject railLeft = Prims.Tube(holder, "Rail", Vector3.zero, new Vector3(0.09f, along.magnitude * 0.5f, 0.09f), woodMaterial);
        railLeft.transform.SetPositionAndRotation(start + along * 0.5f + outward * 0.3f + Vector3.Cross(up, outward) * 0.42f, rotation);
        GameObject railRight = Prims.Tube(holder, "Rail", Vector3.zero, new Vector3(0.09f, along.magnitude * 0.5f, 0.09f), woodMaterial);
        railRight.transform.SetPositionAndRotation(start + along * 0.5f + outward * 0.3f - Vector3.Cross(up, outward) * 0.42f, rotation);
        for (float d = 0.35f; d < along.magnitude - 0.1f; d += 0.4f)
        {
            GameObject rung = Prims.Tube(holder, "Rung", Vector3.zero, new Vector3(0.06f, 0.42f, 0.06f), woodMaterial);
            rung.transform.SetPositionAndRotation(start + up * d + outward * 0.3f, rotation * Quaternion.Euler(0f, 0f, 90f));
        }

        if (landing)
        {
            Vector2 rimFlat = footFlat + direction * (rimAt + 0.8f);
            Vector3 deckFrom = new Vector3(endFlat.x, high, endFlat.y) - flat * 0.2f;
            Vector3 deckTo = new Vector3(rimFlat.x, high, rimFlat.y);
            Vector3 deckAlong = deckTo - deckFrom;
            if (deckAlong.sqrMagnitude > 0.04f)
            {
                GameObject deck = Prims.Box(holder, "LadderLanding", Vector3.zero, new Vector3(1.2f, 0.12f, deckAlong.magnitude), woodMaterial, true);
                deck.transform.SetPositionAndRotation((deckFrom + deckTo) * 0.5f + Vector3.down * 0.06f, Quaternion.LookRotation(deckAlong));
            }
        }

        FinishProp(holder);
        AddKeepClear(startFlat, 1f);
    }

    private bool FindWall(CavernChamber chamber, float angle, out Vector2 wall, out Vector2 inward)
    {
        Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        inward = -direction;
        wall = chamber.Center;
        float baseFloor = Layout.SampleFloor(chamber.Center);
        for (float d = 2f; d < chamber.OuterRadius + 2f; d += 0.5f)
        {
            Vector2 point = chamber.Center + direction * d;
            if (!Layout.IsOpenAt(point) || Layout.SampleFloor(point) > baseFloor + 2.5f)
            {
                if (d < 4f)
                {
                    return false;
                }

                wall = chamber.Center + direction * (d - 0.9f);
                return Layout.IsOpenAt(wall) && !InTrainCorridor(wall, 2f) && DistanceToTunnels(wall) > 1f;
            }
        }

        return false;
    }

    private void BuildWallCrystals(CavernChamber chamber, Color color, bool withLight)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            if (!FindWall(chamber, DressRange(0f, Mathf.PI * 2f), out Vector2 wall, out Vector2 inward))
            {
                continue;
            }

            float floor = Layout.SampleFloor(wall);
            float ceiling = Layout.SampleCeiling(wall);
            float height = Mathf.Min(DressRange(0.9f, 2.2f), ceiling - floor - 1f);
            if (height < 1.2f)
            {
                continue;
            }

            BuildWallShards(new Vector3(wall.x, floor + height, wall.y), new Vector3(inward.x, 0f, inward.y), color, withLight);
            return;
        }
    }

    private void BuildWallShards(Vector3 basePoint, Vector3 inward, Color color, bool withLight)
    {
        Material material = CrystalFor(color);
        Physics.SyncTransforms();
        if (!Physics.Raycast(basePoint + inward * 3f, -inward, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore) || Vector3.Dot(hit.normal, inward) < 0.4f || hit.collider.attachedRigidbody != null || hit.collider.GetComponentInParent<MeshCollider>() == null)
        {
            return;
        }

        basePoint = hit.point + inward * 0.1f;

        Transform prop = NewProp("WallCrystals", basePoint, 0f);
        Prims.Box(prop, "Boulder", Vector3.zero, new Vector3(1.1f, 0.8f, 1.1f), boulderMaterial).transform.SetPositionAndRotation(basePoint - inward * 0.35f, Quaternion.Euler(DressRange(0f, 30f), DressRange(0f, 360f), 0f));
        int shards = 3 + dressRandom.Next(3);
        for (int i = 0; i < shards; i++)
        {
            Vector3 direction = Quaternion.Euler(DressRange(-50f, 10f), DressRange(-40f, 40f), 0f) * Quaternion.LookRotation(inward) * Vector3.forward;
            float length = DressRange(0.7f, 1.8f);
            float thickness = DressRange(0.3f, 0.55f);
            GameObject shard = Prims.Box(prop, "Shard", Vector3.zero, new Vector3(thickness, length, thickness), material);
            shard.transform.SetPositionAndRotation(basePoint - inward * 0.2f + direction * length * 0.45f + Vector3.up * DressRange(-0.4f, 0.4f), Quaternion.FromToRotation(Vector3.up, direction));
        }

        FinishProp(prop);
        if (withLight)
        {
            AddLight(basePoint + inward * 1.2f, color, 9f, 2f);
        }
    }

    private void BuildHangingLantern(CavernChamber chamber)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            float angle = DressRange(0f, Mathf.PI * 2f);
            float reach = chamber.RadiusAtAngle(angle) * DressRange(0.05f, 0.3f);
            Vector2 spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
            if (!Layout.IsOpenAt(spot))
            {
                continue;
            }

            float floor = Layout.SampleFloor(spot);
            float ceiling = Layout.SampleCeiling(spot);
            if (ceiling - floor < 6.5f || ceiling > CavernLayout.RockTop - 1f)
            {
                continue;
            }

            float bottom = Mathf.Max(floor + 4f, ceiling - DressRange(2.5f, 4.5f));
            Transform prop = NewProp("HangingLantern", new Vector3(spot.x, bottom, spot.y), 0f);
            float chain = ceiling - bottom;
            Prims.Box(prop, "Chain", new Vector3(0f, chain * 0.5f + 0.3f, 0f), new Vector3(0.05f, chain, 0.05f), cableMaterial);
            Prims.Box(prop, "Cage", new Vector3(0f, 0f, 0f), new Vector3(0.36f, 0.5f, 0.36f), metalMaterial);
            Prims.Ball(prop, "Flame", new Vector3(0f, 0f, 0f), new Vector3(0.28f, 0.36f, 0.28f), oilMaterial);
            FinishProp(prop);
            AddLight(new Vector3(spot.x, bottom - 0.2f, spot.y), oilColor, 11f, 3f);
            return;
        }
    }

    private void BuildNookDressing()
    {
        foreach (CavernNook nook in Layout.Nooks)
        {
            CavernTunnel tunnel = nook.Tunnel;
            float floor = tunnel.FloorFrom;
            Vector2 endFlat = tunnel.PointAt(tunnel.Length - 2.2f);
            Vector2 direction = tunnel.DirectionAt(tunnel.Length - 2.2f);
            Vector2 side = new Vector2(-direction.y, direction.x);
            Vector3 end = new Vector3(endFlat.x, floor, endFlat.y);
            bonusLootSpots.Add(end + Vector3.up * 0.6f);
            Vector2 lampFlat = endFlat + side * (tunnel.Width * 0.5f - 0.8f);
            BuildOilLamp(new Vector3(lampFlat.x, floor, lampFlat.y), 1.2f);
            float yaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
            Vector2 propFlat = endFlat - side * (tunnel.Width * 0.5f - 0.9f) - direction * 1.2f;
            Vector3 propPoint = new Vector3(propFlat.x, floor, propFlat.y);
            switch (dressRandom.Next(4))
            {
                case 0:
                    BuildCrate(propPoint, yaw, 1f);
                    break;
                case 1:
                    BuildBarrel(propPoint);
                    break;
                case 2:
                    BuildSmallCrystals(propPoint, CrystalColors[dressRandom.Next(CrystalColors.Length)], false);
                    break;
                default:
                    BuildToolRack(propPoint, yaw + 90f);
                    break;
            }
        }
    }

    private void BuildDoorwayMarkers()
    {
        Material arrow = RuntimeMaterials.Glow(new Color(1f, 0.75f, 0.3f), "Marker_Arrow", 1.4f);
        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            if (tunnel.Rail || tunnel.Rift || tunnel == Layout.RavineBypass || tunnel.Profile != null || (tunnel.From != -1 && tunnel.To != -1))
            {
                continue;
            }

            bool atStart = tunnel.From == -1;
            float s = atStart ? 0.5f : tunnel.Length - 0.5f;
            Vector2 mouth = tunnel.PointAt(s);
            Vector2 inward = tunnel.DirectionAt(s) * (atStart ? 1f : -1f);
            Vector2 side = new Vector2(-inward.y, inward.x);
            Vector2 post = mouth + side * (tunnel.Width * 0.5f + 0.5f) - inward * 0.6f;
            if (!Layout.IsOpenAt(post) || InTrainCorridor(post, -1.6f))
            {
                post = mouth - side * (tunnel.Width * 0.5f + 0.5f) - inward * 0.6f;
                if (!Layout.IsOpenAt(post) || InTrainCorridor(post, -1.6f))
                {
                    continue;
                }
            }

            float floor = Layout.SampleFloor(post);
            float yaw = Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg;
            Transform prop = NewProp("PathMarker", new Vector3(post.x, floor, post.y), yaw);
            Prims.Box(prop, "Post", new Vector3(0f, 1.3f, 0f), new Vector3(0.14f, 2.6f, 0.14f), woodMaterial);
            Prims.Box(prop, "Arm", new Vector3(0f, 2.45f, 0.35f), new Vector3(0.08f, 0.08f, 0.8f), woodMaterial);
            Prims.Box(prop, "ArrowShaft", new Vector3(0f, 1.6f, 0.25f), new Vector3(0.12f, 0.12f, 0.6f), arrow);
            Prims.Box(prop, "ArrowHead", new Vector3(0f, 1.6f, 0.6f), new Vector3(0.3f, 0.3f, 0.12f), arrow).transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Prims.Ball(prop, "Lantern", new Vector3(0f, 2.15f, 0.7f), new Vector3(0.26f, 0.34f, 0.26f), oilMaterial);
            FinishProp(prop);
            AddLight(new Vector3(post.x, floor + 2.1f, post.y) + new Vector3(inward.x, 0f, inward.y) * 0.9f, oilColor, 9f, 2.6f);
        }
    }

    private bool NearTrackStop(Vector2 point, float radius)
    {
        foreach (List<Vector3> group in new[] { Layout.TollPoints, Layout.PassengerPoints })
        {
            foreach (Vector3 stop in group)
            {
                if ((new Vector2(stop.x, stop.z) - point).magnitude < radius)
                {
                    return true;
                }
            }
        }

        foreach (Vector3 stop in new[] { Layout.JunctionPoint, Layout.MergePoint, Layout.StationStopPoint, Layout.VipGatePoint, Layout.ChuteGatePoint, Layout.TopEndPoint })
        {
            if ((new Vector2(stop.x, stop.z) - point).magnitude < radius)
            {
                return true;
            }
        }

        return false;
    }

    private bool ClearOfSidePaths(Vector2 point, float margin)
    {
        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            if (!tunnel.Rail && tunnel.DistanceTo(point, out _) < tunnel.Width * 0.5f + margin)
            {
                return false;
            }
        }

        foreach (CavernNook nook in Layout.Nooks)
        {
            if (nook.Tunnel.DistanceTo(point, out _) < nook.Tunnel.Width * 0.5f + margin)
            {
                return false;
            }
        }

        return true;
    }

    private void BuildTrackSupports()
    {
        foreach (CavernTunnel leg in Layout.RailLegs)
        {
            for (float s = 9f; s < leg.Length - 9f; s += 13f)
            {
                Vector2 center = leg.PointAt(s);
                if (NearStation(center, 12f) || NearTrackStop(center, 12f))
                {
                    continue;
                }

                Vector2 forward = leg.DirectionAt(s);
                Vector2 side = new Vector2(-forward.y, forward.x);
                float floor = leg.FloorAt(s);
                float yaw = Mathf.Atan2(forward.x, forward.y) * Mathf.Rad2Deg;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector2 post = center + side * sign * (CavernLayout.RailWidth * 0.5f - 0.35f);
                    if (!Layout.IsOpenAt(post) || Mathf.Abs(Layout.SampleFloor(post) - floor) > 0.35f || !ClearOfSidePaths(post, 1.5f))
                    {
                        continue;
                    }

                    float height = Mathf.Min(Layout.SampleCeiling(post) - floor - 0.2f, 5.4f);
                    if (height < 3.5f)
                    {
                        continue;
                    }

                    Transform prop = NewProp("TrackSupport", new Vector3(post.x, floor, post.y), yaw);
                    Prims.Box(prop, "Post", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.32f, height, 0.32f), woodMaterial, true);
                    Prims.Box(prop, "Brace", new Vector3(-sign * 0.35f, height - 0.55f, 0f), new Vector3(0.18f, 1.1f, 0.18f), woodMaterial).transform.localRotation = Quaternion.Euler(0f, 0f, sign * 40f);
                    if (dressRandom.Next(3) == 0)
                    {
                        Prims.Box(prop, "Cable", new Vector3(0f, height - 0.9f, 0f), new Vector3(0.06f, 0.06f, 13f), cableMaterial);
                    }

                    FinishProp(prop);
                }
            }
        }
    }
}
