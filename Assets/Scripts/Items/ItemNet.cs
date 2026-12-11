using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class ItemNet : NetworkBehaviour
{
    public const int FirstDynamicId = 100000;

    private const float PoseInterval = 0.1f;
    private const float PickupReach = 4.5f;
    private const float DecoyNoiseInterval = 0.8f;

    private readonly Dictionary<int, LootItem> items = new Dictionary<int, LootItem>();
    private readonly List<int> removeBuffer = new List<int>();
    private Transform looseRoot;
    private int nextDynamicId = FirstDynamicId;
    private float poseTimer;
    private float decoyTimer;
    private float laserNoiseTimer;

    public static ItemNet Instance { get; private set; }
    private readonly List<LootItem> pendingLures = new List<LootItem>();

    private void BlowPendingLures()
    {
        if (pendingLures.Count == 0)
        {
            return;
        }

        List<LootItem> lures = new List<LootItem>(pendingLures);
        pendingLures.Clear();
        foreach (LootItem item in lures)
        {
            if (item == null)
            {
                continue;
            }

            Vector3 at = item.transform.position;
            PlayerCarry loader = Net.FindSpawned<PlayerCarry>(item.LastHolderId);
            RemoveRpc(item.Id);
            if (HazardNet.Instance != null)
            {
                HazardNet.Instance.ServerLureFlash(at, loader);
            }
        }
    }
    public IEnumerable<LootItem> Items => items.Values;
    private static bool Authority => !Net.IsActive || Net.IsServer;

    private void Awake()
    {
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        Instance = this;
        looseRoot = new GameObject("LooseItems").transform;
        if (IsServer)
        {
            NetworkManager.OnClientConnectedCallback += OnClientConnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
        }

        foreach (LootItem item in items.Values)
        {
            if (item != null)
            {
                Destroy(item.gameObject);
            }
        }

        items.Clear();
        if (looseRoot != null)
        {
            Destroy(looseRoot.gameObject);
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public LootItem Find(int id)
    {
        return items.TryGetValue(id, out LootItem item) ? item : null;
    }

    public void Register(LootItem item)
    {
        if (item != null)
        {
            items[item.Id] = item;
        }
    }

    public void ClearRunItems()
    {
        removeBuffer.Clear();
        foreach (KeyValuePair<int, LootItem> pair in items)
        {
            LootItem item = pair.Value;
            bool keep = item != null && pair.Key >= FirstDynamicId && item.IsHeld;
            if (!keep)
            {
                removeBuffer.Add(pair.Key);
            }
        }

        foreach (int id in removeBuffer)
        {
            RemoveLocal(id);
        }
    }

    private void RemoveLocal(int id)
    {
        if (!items.TryGetValue(id, out LootItem item))
        {
            return;
        }

        items.Remove(id);
        if (item != null)
        {
            PlayerCarry holder = HolderOf(item);
            if (holder != null)
            {
                holder.LocalRemove(id);
            }

            Destroy(item.gameObject);
        }
    }

    public static PlayerCarry HolderOf(LootItem item)
    {
        if (item == null || !item.IsHeld)
        {
            return null;
        }

        return Net.FindSpawned<PlayerCarry>(item.HolderId);
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        TeamTrain train = TeamTrain.Current;
        decoyTimer -= deltaTime;
        bool decoyTick = decoyTimer <= 0f;
        if (decoyTick)
        {
            decoyTimer = DecoyNoiseInterval;
        }

        foreach (LootItem item in items.Values)
        {
            if (item == null || item.IsHeld || item.Stowed)
            {
                continue;
            }

            if (train != null && item.Def.Loot && !item.Body.isKinematic && train.InCargoBay(item.Body.worldCenterOfMass))
            {
                ServerStow(item, train);
                continue;
            }

            if (item.Kind == ItemKind.Decoy && item.Active && item.ActiveTimer > 0f && decoyTick)
            {
                Stealth.MakeNoise(item.transform.position, 26f);
                Stealth.Distract(item.transform.position);
                BeepRpc(item.Id);
            }

            if (item.transform.position.y < CavernLayout.BottomLimit - 25f)
            {
                item.Body.position = item.NetPosition + Vector3.up;
                item.Body.linearVelocity = Vector3.zero;
            }
        }

        BlowPendingLures();
        poseTimer -= deltaTime;
        if (poseTimer <= 0f)
        {
            poseTimer = PoseInterval;
            foreach (LootItem item in items.Values)
            {
                if (item == null || item.IsHeld || item.Stowed || item.Body.isKinematic)
                {
                    continue;
                }

                bool awake = !item.Body.IsSleeping();
                if (awake || item.WasAwake)
                {
                    PoseRpc(item.Id, item.transform.position, item.transform.rotation);
                }

                item.WasAwake = awake;
            }
        }
    }

    private void LateUpdate()
    {
        float blend = Mathf.Min(1f, Time.deltaTime * 12f);
        foreach (LootItem item in items.Values)
        {
            if (item == null)
            {
                continue;
            }

            if (item.IsHeld)
            {
                PlayerCarry holder = HolderOf(item);
                if (holder != null)
                {
                    holder.PoseHeld(item);
                }

                continue;
            }

            if (!Authority && !item.Stowed)
            {
                item.transform.SetPositionAndRotation(Vector3.Lerp(item.transform.position, item.NetPosition, blend), Quaternion.Slerp(item.transform.rotation, item.NetRotation, blend));
            }
        }
    }

    public LootItem SpawnLocal(int id, ItemKind kind, Vector3 position, Quaternion rotation, Transform parent)
    {
        RemoveLocal(id);
        LootItem item = LootItem.Create(id, kind, position, rotation, parent != null ? parent : looseRoot, Authority);
        items[id] = item;
        return item;
    }

    public void ServerSpawnGear(ItemKind kind, PlayerCarry holder, Vector3 fallbackPosition)
    {
        if (!IsServer)
        {
            return;
        }

        int id = nextDynamicId++;
        bool give = holder != null && holder.CanTake(ItemCatalog.Get(kind).Weight);
        ulong holderId = give ? holder.NetworkObjectId : LootItem.NoHolder;
        SpawnDynamicRpc(id, (byte)kind, holderId, fallbackPosition);
    }

    [Rpc(SendTo.Everyone)]
    private void SpawnDynamicRpc(int id, byte kind, ulong holderId, Vector3 position)
    {
        ApplySpawnDynamic(id, kind, holderId, position);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void SpawnDynamicToRpc(int id, byte kind, ulong holderId, Vector3 position, RpcParams rpcParams)
    {
        if (!IsServer)
        {
            ApplySpawnDynamic(id, kind, holderId, position);
        }
    }

    private void ApplySpawnDynamic(int id, byte kind, ulong holderId, Vector3 position)
    {
        if (id >= nextDynamicId)
        {
            nextDynamicId = id + 1;
        }

        LootItem item = SpawnLocal(id, (ItemKind)kind, position, Quaternion.identity, null);
        if (holderId != LootItem.NoHolder)
        {
            ApplyHeld(item, holderId);
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!IsServer || clientId == NetworkManager.ServerClientId)
        {
            return;
        }

        foreach (LootItem item in items.Values)
        {
            if (item != null && item.Id >= FirstDynamicId)
            {
                SpawnDynamicToRpc(item.Id, (byte)item.Kind, item.HolderId, item.transform.position, RpcTarget.Single(clientId, RpcTargetUse.Temp));
            }
        }
    }

    public void RequestPickup(PlayerCarry carry, int id)
    {
        if (Net.IsActive)
        {
            PickupRpc(id);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void PickupRpc(int id, RpcParams rpcParams = default)
    {
        PlayerCarry carry = CarryOf(rpcParams.Receive.SenderClientId);
        LootItem item = Find(id);
        if (carry == null || item == null || item.IsHeld || item.Stowed || !carry.CanAct)
        {
            return;
        }

        if (Vector3.Distance(item.transform.position, carry.transform.position + Vector3.up) > PickupReach)
        {
            return;
        }

        if (!carry.CanTake(item.Def.Weight))
        {
            carry.DenyRpc(1);
            return;
        }

        item.LastHolderId = carry.NetworkObjectId;
        HeldRpc(id, carry.NetworkObjectId);
    }

    [Rpc(SendTo.Everyone)]
    private void HeldRpc(int id, ulong holderId)
    {
        ApplyHeld(Find(id), holderId);
    }

    private void ApplyHeld(LootItem item, ulong holderId)
    {
        if (item == null)
        {
            return;
        }

        PlayerCarry holder = Net.FindSpawned<PlayerCarry>(holderId);
        if (holder == null)
        {
            return;
        }

        item.HolderId = holderId;
        item.SetPhysical(false, Authority);
        item.transform.SetParent(looseRoot, true);
        holder.LocalAdd(item.Id);
        SynthSounds.PlayAt("pop", item.transform.position, 0.4f, 1.2f, 12f);
    }

    public void ServerDropAll(PlayerCarry carry)
    {
        if (!IsServer || carry == null)
        {
            return;
        }

        foreach (int id in carry.HeldIds.ToArray())
        {
            LootItem item = Find(id);
            if (item != null)
            {
                Vector3 spot = carry.transform.position + Vector3.up * 1.1f + Random.insideUnitSphere * 0.3f;
                ReleasedRpc(id, spot, item.transform.rotation, Vector3.up * 1.5f + Random.insideUnitSphere, false);
            }
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void DropRpc(int id, Vector3 position, Vector3 velocity, bool thrown, RpcParams rpcParams = default)
    {
        PlayerCarry carry = CarryOf(rpcParams.Receive.SenderClientId);
        LootItem item = Find(id);
        if (carry == null || item == null || item.HolderId != carry.NetworkObjectId)
        {
            return;
        }

        if ((position - carry.transform.position).sqrMagnitude > 16f)
        {
            position = carry.transform.position + Vector3.up * 1.2f + carry.transform.forward * 0.6f;
        }

        velocity = Vector3.ClampMagnitude(velocity, 26f);
        ReleasedRpc(id, position, item.transform.rotation, velocity, thrown);
    }

    [Rpc(SendTo.Everyone)]
    private void ReleasedRpc(int id, Vector3 position, Quaternion rotation, Vector3 velocity, bool thrown)
    {
        LootItem item = Find(id);
        if (item == null)
        {
            return;
        }

        PlayerCarry holder = HolderOf(item);
        if (holder != null)
        {
            holder.LocalRemove(id);
        }

        item.HolderId = LootItem.NoHolder;
        item.SetShown(true);
        item.transform.SetParent(looseRoot, true);
        item.transform.SetPositionAndRotation(position, rotation);
        item.NetPosition = position;
        item.NetRotation = rotation;
        item.SetPhysical(true, Authority);
        Physics.SyncTransforms();
        if (Authority)
        {
            item.Body.linearVelocity = velocity;
            item.Body.angularVelocity = thrown ? Random.insideUnitSphere * 6f : Vector3.zero;
            item.WasAwake = true;
            if (thrown)
            {
                item.LastThrown = Time.time;
            }
        }

        if (thrown && item.Def.ThrowToUse)
        {
            item.Activate();
        }

        if (thrown)
        {
            SynthSounds.PlayAt("whoosh", position, 0.35f, 1.3f, 14f);
        }
    }

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
    private void PoseRpc(int id, Vector3 position, Quaternion rotation)
    {
        LootItem item = Find(id);
        if (item != null && !item.IsHeld && !item.Stowed)
        {
            item.NetPosition = position;
            item.NetRotation = rotation;
        }
    }

    [Rpc(SendTo.Everyone)]
    public void RemoveRpc(int id)
    {
        RemoveLocal(id);
    }

    public LootItem ServerFindLooseLoot(Vector3 near, float range)
    {
        LootItem best = null;
        float bestDistance = range;
        foreach (LootItem item in items.Values)
        {
            if (item == null || item.IsHeld || item.Stowed || !item.Def.Loot)
            {
                continue;
            }

            float distance = Vector3.Distance(item.transform.position, near);
            if (distance < bestDistance)
            {
                best = item;
                bestDistance = distance;
            }
        }

        return best;
    }

    public void ServerCreatureTake(int id, NetworkObject creature)
    {
        LootItem item = Find(id);
        if (!IsServer || item == null || item.IsHeld || item.Stowed || creature == null)
        {
            return;
        }

        CreatureTakeRpc(id, creature.NetworkObjectId);
    }

    [Rpc(SendTo.Everyone)]
    private void CreatureTakeRpc(int id, ulong creatureId)
    {
        LootItem item = Find(id);
        NetworkObject creature = Net.FindSpawned<NetworkObject>(creatureId);
        if (item == null || creature == null)
        {
            return;
        }

        item.Stowed = true;
        item.SetPhysical(false, Authority);
        item.transform.SetParent(creature.transform, false);
        item.transform.localPosition = new Vector3(0f, 1.9f, -0.6f);
        item.transform.localRotation = Quaternion.identity;
    }

    public void ServerCreatureDrop(int id, Vector3 position)
    {
        if (IsServer && Find(id) != null)
        {
            CreatureDropRpc(id, position);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void CreatureDropRpc(int id, Vector3 position)
    {
        LootItem item = Find(id);
        if (item == null)
        {
            return;
        }

        item.transform.SetParent(looseRoot, true);
        item.transform.position = position;
        item.NetPosition = position;
        item.NetRotation = item.transform.rotation;
        item.Stowed = false;
        item.SetPhysical(true, Authority);
    }

    public void ServerClank(int id, float loudness)
    {
        if (IsServer && IsSpawned)
        {
            ClankRpc(id, loudness);
        }
    }

    [Rpc(SendTo.Everyone, Delivery = RpcDelivery.Unreliable)]
    private void ClankRpc(int id, float loudness)
    {
        LootItem item = Find(id);
        if (item == null)
        {
            return;
        }

        bool heavy = item.Def.Weight >= 20f;
        GameSounds.PlayAt(heavy ? GameSounds.TrainLever : GameSounds.GrappleHook, item.transform.position, 0.3f + 0.6f * loudness, heavy ? 0.7f : 1.3f);
    }

    [Rpc(SendTo.Everyone, Delivery = RpcDelivery.Unreliable)]
    private void BeepRpc(int id)
    {
        LootItem item = Find(id);
        if (item != null)
        {
            SynthSounds.PlayAt("beep", item.transform.position, 0.8f, 1f, 40f);
        }
    }

    private void ServerStow(LootItem item, TeamTrain train)
    {
        if (item.Kind == ItemKind.Lure)
        {
            if (!pendingLures.Contains(item))
            {
                pendingLures.Add(item);
            }

            return;
        }

        Transform cargo = train.CargoCar;
        Vector3 localPosition = cargo.InverseTransformPoint(item.transform.position);
        Quaternion localRotation = Quaternion.Inverse(cargo.rotation) * item.transform.rotation;
        ApplyStow(item, localPosition, localRotation);
        StowRpc(item.Id, localPosition, localRotation);
    }

    public void ServerSellCargo()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        List<int> sold = new List<int>();
        foreach (LootItem item in items.Values)
        {
            if (item != null && item.Stowed)
            {
                sold.Add(item.Id);
            }
        }

        if (sold.Count > 0)
        {
            SellRpc(sold.ToArray());
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SellRpc(int[] ids)
    {
        foreach (int id in ids)
        {
            RemoveLocal(id);
        }
    }

    [Rpc(SendTo.NotServer)]
    private void StowRpc(int id, Vector3 localPosition, Quaternion localRotation)
    {
        ApplyStow(Find(id), localPosition, localRotation);
    }

    private void ApplyStow(LootItem item, Vector3 localPosition, Quaternion localRotation)
    {
        TeamTrain train = TeamTrain.Current;
        if (item == null || item.Stowed || train == null)
        {
            return;
        }

        item.Stowed = true;
        item.SetPhysical(false, Authority);
        item.Shape.enabled = true;
        item.transform.SetParent(train.CargoCar, false);
        item.transform.localPosition = localPosition;
        item.transform.localRotation = localRotation;
        train.AcceptCargo(item);
        SynthSounds.PlayAt("coin", item.transform.position, 0.5f, 1f, 20f);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void HonkRpc(int id, RpcParams rpcParams = default)
    {
        PlayerCarry carry = CarryOf(rpcParams.Receive.SenderClientId);
        LootItem item = Find(id);
        if (carry == null || item == null || item.HolderId != carry.NetworkObjectId || item.Kind != ItemKind.Megaphone)
        {
            return;
        }

        Stealth.MakeNoise(carry.transform.position, 34f);
        HonkEffectRpc(carry.NetworkObjectId);
    }

    [Rpc(SendTo.Everyone)]
    private void HonkEffectRpc(ulong holderId)
    {
        PlayerCarry carry = Net.FindSpawned<PlayerCarry>(holderId);
        if (carry != null)
        {
            SynthSounds.PlayAt("honk", carry.transform.position + Vector3.up * 1.6f, 1f, Random.Range(0.9f, 1.1f), 60f);
        }
    }

    public void ServerLaserNoise(Vector3 point)
    {
        laserNoiseTimer -= Time.deltaTime;
        if (laserNoiseTimer <= 0f)
        {
            laserNoiseTimer = 0.25f;
            Stealth.Distract(point);
        }
    }

    public static PlayerCarry CarryOf(ulong clientId)
    {
        foreach (PlayerNetwork player in PlayerNetwork.All)
        {
            if (player != null && player.OwnerClientId == clientId)
            {
                return player.GetComponent<PlayerCarry>();
            }
        }

        return null;
    }
}
