using Unity.Netcode;
using UnityEngine;

public partial class ItemNet
{
    public const float HammerReach = 2.8f;
    private const float CargoGrip = 2f;
    private const float HopThreshold = 1.4f;
    private const float MaxCargoAccel = 14f;
    private const float HeldCrashShare = 0.15f;
    private const float GravityFloorPull = 9.81f;
    private const float GravityFloorDamping = 2.5f;

    public void ServerGravityFloor(float deltaTime)
    {
        TeamTrain train = TeamTrain.Current;
        if (!Authority || train == null || train.CargoCar == null)
        {
            return;
        }

        Vector3 up = train.CargoCar.up;
        float damp = Mathf.Exp(-GravityFloorDamping * deltaTime);
        foreach (LootItem item in items.Values)
        {
            if (item == null || !item.InCargo || item.IsHeld || item.Stowed || item.Body.isKinematic)
            {
                continue;
            }

            if (!train.InGravityField(item.Body.worldCenterOfMass))
            {
                continue;
            }

            Vector3 velocity = item.Body.linearVelocity;
            Vector3 vertical = Vector3.Project(velocity, up);
            item.Body.linearVelocity = (velocity - vertical) * damp + vertical - up * GravityFloorPull * deltaTime;
            item.Body.angularVelocity *= damp;
        }
    }

    public int ServerSpillCargo(Vector3 acceleration, float deltaTime, float trainSpeed, float rattleSpeed)
    {
        if (!Authority)
        {
            return 0;
        }

        Vector3 flat = new Vector3(acceleration.x, 0f, acceleration.z);
        float strength = Mathf.Min(flat.magnitude, MaxCargoAccel);
        float over = strength - CargoGrip;
        bool rattling = Mathf.Abs(trainSpeed) > rattleSpeed;
        if (over <= 0f && !rattling)
        {
            return 0;
        }

        int moved = 0;
        Vector3 push = strength > 0.001f ? -flat / strength : Vector3.zero;
        TeamTrain train = TeamTrain.Current;
        foreach (LootItem item in items.Values)
        {
            if (item == null || !item.InCargo || item.IsHeld || item.Stowed || item.Body.isKinematic)
            {
                continue;
            }

            if (train != null && train.InGravityField(item.Body.worldCenterOfMass))
            {
                continue;
            }

            float lightness = Mathf.Lerp(1.15f, 0.7f, Mathf.Clamp01(item.Def.Weight / 60f));
            if (over > 0f)
            {
                item.Body.linearVelocity += push * over * lightness * deltaTime * 1.6f;
                if (over > HopThreshold && Random.value < (over - HopThreshold) * 0.9f * deltaTime)
                {
                    item.Body.linearVelocity += push * Random.Range(1f, 2.2f) * lightness + Vector3.up * Random.Range(2.4f, 4.2f) * lightness;
                    item.Body.angularVelocity += Random.insideUnitSphere * 4f;
                    moved++;
                }

                item.Body.WakeUp();
            }

            if (rattling && Random.value < 0.9f * deltaTime)
            {
                float excess = Mathf.Clamp01((Mathf.Abs(trainSpeed) - rattleSpeed) / Mathf.Max(0.5f, rattleSpeed));
                Vector2 side = Random.insideUnitCircle * (0.8f + 1.4f * excess);
                item.Body.linearVelocity += new Vector3(side.x, Random.Range(1.6f, 2.8f + 2.2f * excess) * lightness, side.y);
                item.Body.angularVelocity += Random.insideUnitSphere * 3f;
                item.Body.WakeUp();
                moved++;
            }
        }

        if (moved > 0 && Random.value < 0.5f)
        {
            ServerClatter();
        }

        return moved;
    }

    public void ServerCrashCargo(Vector3 velocityChange)
    {
        if (!Authority)
        {
            return;
        }

        TeamTrain train = TeamTrain.Current;
        foreach (LootItem item in items.Values)
        {
            if (item == null || !item.InCargo || item.IsHeld || item.Stowed || item.Body.isKinematic)
            {
                continue;
            }

            if (train != null && train.InGravityField(item.Body.worldCenterOfMass))
            {
                item.Body.linearVelocity += velocityChange * HeldCrashShare;
                item.Body.WakeUp();
                continue;
            }

            float lightness = Mathf.Lerp(1.1f, 0.65f, Mathf.Clamp01(item.Def.Weight / 60f));
            item.Body.linearVelocity += velocityChange * Random.Range(0.75f, 1.05f) + Vector3.up * Random.Range(2.5f, 5f) * lightness + Random.insideUnitSphere * 1.2f;
            item.Body.angularVelocity += Random.insideUnitSphere * 6f;
            item.Body.WakeUp();
        }

        ServerClatter();
    }

    private float clatterCooldown;

    private void ServerClatter()
    {
        TeamTrain train = TeamTrain.Current;
        if (train == null || Time.time < clatterCooldown || !IsSpawned)
        {
            return;
        }

        clatterCooldown = Time.time + 0.6f;
        ClatterRpc(train.CargoCar.position + Vector3.up * 1.5f);
    }

    [Rpc(SendTo.Everyone, Delivery = RpcDelivery.Unreliable)]
    private void ClatterRpc(Vector3 at)
    {
        SynthSounds.PlayAt("clatter", at, 0.7f, Random.Range(0.85f, 1.15f), 30f);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void HammerSwingRpc(int id, Vector3 origin, Vector3 direction, RpcParams rpcParams = default)
    {
        PlayerCarry carry = CarryOf(rpcParams.Receive.SenderClientId);
        LootItem item = Find(id);
        if (carry == null || item == null || item.HolderId != carry.NetworkObjectId || item.Kind != ItemKind.BigHammer || direction.sqrMagnitude < 0.01f)
        {
            return;
        }

        direction.Normalize();
        if ((origin - carry.transform.position).magnitude > 4f)
        {
            origin = carry.transform.position + Vector3.up * 1.6f;
        }

        RaycastHit[] hits = Physics.SphereCastAll(origin, 0.45f, direction, HammerReach, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(carry.transform) || hit.collider.transform.IsChildOf(item.transform))
            {
                continue;
            }

            Vector3 point = hit.point == Vector3.zero ? origin + direction * hit.distance : hit.point;
            MechBody mech = hit.collider.GetComponentInParent<MechBody>();
            if (mech != null)
            {
                Stealth.MakeNoise(point, 22f);
                HammerFxRpc(id, point, direction, 1);
                mech.PancakeRpc(4.5f);
                return;
            }

            EnemyHealth enemy = hit.collider.GetComponentInParent<EnemyHealth>();
            if (enemy != null && !enemy.IsDead)
            {
                Stealth.MakeNoise(point, 18f);
                HammerFxRpc(id, point, direction, 2);
                RemoveRpc(id);
                ServerSpawnGear(ItemKind.HammerStick, carry, carry.transform.position + Vector3.up * 1.2f);
                return;
            }

            Stealth.MakeNoise(point, 10f);
            HammerFxRpc(id, point, direction, 0);
            return;
        }

        HammerFxRpc(id, origin + direction * HammerReach, direction, -1);
    }

    [Rpc(SendTo.Everyone)]
    private void HammerFxRpc(int id, Vector3 point, Vector3 direction, int target)
    {
        LootItem item = Find(id);
        if (item != null)
        {
            item.Swing();
        }

        switch (target)
        {
            case 1:
                SynthSounds.PlayAt("anvil", point, 1f, 1f, 50f);
                SynthSounds.PlayAt("boing", point, 0.7f, 1f, 35f);
                BigHammer.Stars(point);
                break;
            case 2:
                SynthSounds.PlayAt("anvil", point, 0.8f, 1.7f, 40f);
                BigHammer.FreezeAndShatter(point, direction);
                break;
            case 0:
                SynthSounds.PlayAt("thud", point, 0.8f, 0.8f, 30f);
                break;
            default:
                SynthSounds.PlayAt("whoosh", point, 0.6f, 0.7f, 20f);
                break;
        }
    }
}
