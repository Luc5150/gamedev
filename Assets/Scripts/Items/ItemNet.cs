using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public partial class ItemNet : NetworkBehaviour
{
    public const int FirstDynamicId = 100000;

    private const float PoseInterval = 0.1f;
    private const float PickupReach = 4.5f;
    private const float DecoyNoiseInterval = 0.8f;

    private readonly Dictionary<int, LootItem> items = new Dictionary<int, LootItem>();
    private readonly List<LootItem> litDynamite = new List<LootItem>();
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
            if (item == null)
            {
                continue;
            }

            bool inBay = train != null && !item.IsHeld && !item.Stowed && item.Def.Loot && !item.Body.isKinematic && train.InCargoBay(item.Body.worldCenterOfMass);
            if (inBay && item.Kind == ItemKind.Lure)
            {
                ServerStow(item, train);
                inBay = false;
            }

            if (inBay != item.InCargo)
            {
                if (inBay && !item.CreditedCargo)
                {
                    item.CreditedCargo = true;
                    PlayerStats stats = PlayerStats.For(item.LastHolderId);
                    if (stats != null)
                    {
                        stats.MassLoaded += item.Def.Weight * (item.Kind == ItemKind.GravityPearl ? GravityPearl.TrainWeightFactor : 1f);
                    }
                }

                SetCargo(item, inBay);
                Transform car = train != null ? train.CargoCar : null;
                Vector3 local = car != null ? car.InverseTransformPoint(item.transform.position) : item.transform.position;
                Quaternion localRotation = car != null ? Quaternion.Inverse(car.rotation) * item.transform.rotation : item.transform.rotation;
                CargoRpc(item.Id, inBay, local, localRotation, item.transform.position, item.transform.rotation);
            }

            if (item.Kind == ItemKind.Dynamite && item.Active && item.ActiveTimer <= 0f)
            {
                litDynamite.Add(item);
                continue;
            }

            if (item.IsHeld || item.Stowed)
            {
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
        ServerBeams();
        ServerCheckTeamLifts(deltaTime);
        if (litDynamite.Count > 0)
        {
            foreach (LootItem stick in litDynamite)
            {
                Dynamite.ServerTick(this, stick);
            }

            litDynamite.Clear();
        }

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
                if (item.InCargo && train != null)
                {
                    if (awake || item.WasAwake)
                    {
                        Transform car = train.CargoCar;
                        CargoPoseRpc(item.Id, car.InverseTransformPoint(item.transform.position), Quaternion.Inverse(car.rotation) * item.transform.rotation);
                    }
                }
                else if (awake || item.WasAwake)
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

            TeamTrain cargoTrain = TeamTrain.Current;
            if (!Authority && item.InCargo && !item.Stowed && cargoTrain != null)
            {
                Transform car = cargoTrain.CargoCar;
                Vector3 local = Vector3.Lerp(car.InverseTransformPoint(item.transform.position), item.CargoLocal, blend);
                Quaternion localRotation = Quaternion.Slerp(Quaternion.Inverse(car.rotation) * item.transform.rotation, item.CargoRotation, blend);
                item.transform.SetPositionAndRotation(car.TransformPoint(local), car.rotation * localRotation);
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
        bool give = holder != null && holder.CanTake(ItemCatalog.Get(kind).Weight, ItemCatalog.SlotsOf(kind));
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

        if (!carry.CanTake(item.Def.Weight, ItemCatalog.SlotsOf(item.Kind)))
        {
            PlayerCarry helper = TeamLifter(carry, item.transform.position, TeamLiftReach);
            if (helper == null || !carry.CanTakeWithHelp(item.Def.Weight, helper, ItemCatalog.SlotsOf(item.Kind)))
            {
                carry.DenyRpc(item.Def.Weight > carry.Capacity - carry.HeldWeight() ? (byte)2 : (byte)1);
                return;
            }

            helper.DenyRpc(3);
        }

        item.LoneTimer = 0f;
        item.LastHolderId = carry.NetworkObjectId;
        HeldRpc(id, carry.NetworkObjectId);
    }

    public const float TeamLiftReach = 3.5f;
    private const float TeamLiftKeep = 4.5f;
    private const float TeamLiftGrace = 1.5f;
    private readonly List<LootItem> loneDrops = new List<LootItem>();

    public static PlayerCarry TeamLifter(PlayerCarry holder, Vector3 near, float range)
    {
        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            if (motor == null || motor.IsGhost)
            {
                continue;
            }

            PlayerCarry other = motor.GetComponent<PlayerCarry>();
            if (other == null || other == holder || !other.CanAct || other.IsCarryingPlayer || other.OverCapacity)
            {
                continue;
            }

            if (Vector3.Distance(other.transform.position, near) <= range)
            {
                return other;
            }
        }

        return null;
    }

    private readonly HashSet<PlayerCarry> partnered = new HashSet<PlayerCarry>();

    private void ServerCheckTeamLifts(float deltaTime)
    {
        loneDrops.Clear();
        partnered.Clear();
        foreach (LootItem item in items.Values)
        {
            if (item == null || !item.IsHeld)
            {
                continue;
            }

            PlayerCarry holder = HolderOf(item);
            if (holder == null || !holder.OverCapacity || item.Def.Weight <= holder.Capacity * 0.5f)
            {
                item.LoneTimer = 0f;
                continue;
            }

            PlayerCarry helper = StickyPartner(holder);
            if (helper != null)
            {
                item.LoneTimer = 0f;
                partnered.Add(holder);
                partnered.Add(helper);
                holder.ServerSetPartner(helper.NetworkObjectId);
                helper.ServerSetPartner(holder.NetworkObjectId);
                continue;
            }

            item.LoneTimer += deltaTime;
            if (item.LoneTimer >= TeamLiftGrace)
            {
                loneDrops.Add(item);
            }
        }

        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            PlayerCarry carry = motor != null ? motor.GetComponent<PlayerCarry>() : null;
            if (carry != null && !partnered.Contains(carry))
            {
                carry.ServerSetPartner(ulong.MaxValue);
            }
        }

        foreach (LootItem item in loneDrops)
        {
            PlayerCarry holder = HolderOf(item);
            item.LoneTimer = 0f;
            if (holder != null)
            {
                holder.DenyRpc(4);
                Vector3 spot = holder.transform.position + holder.transform.forward * 1.1f + Vector3.up * 0.9f;
                ReleasedRpc(item.Id, spot, item.transform.rotation, Vector3.down, false);
            }
        }
    }

    private PlayerCarry StickyPartner(PlayerCarry holder)
    {
        PlayerCarry current = holder.LiftPartnerId != ulong.MaxValue ? Net.FindSpawned<PlayerCarry>(holder.LiftPartnerId) : null;
        if (current != null && current != holder && current.CanAct && !current.IsCarryingPlayer && !current.OverCapacity && !current.Motor.IsGhost && !partnered.Contains(current) && Vector3.Distance(current.transform.position, holder.transform.position) <= TeamLiftKeep)
        {
            return current;
        }

        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            if (motor == null || motor.IsGhost)
            {
                continue;
            }

            PlayerCarry other = motor.GetComponent<PlayerCarry>();
            if (other == null || other == holder || partnered.Contains(other) || !other.CanAct || other.IsCarryingPlayer || other.OverCapacity)
            {
                continue;
            }

            if (Vector3.Distance(other.transform.position, holder.transform.position) <= TeamLiftKeep)
            {
                return other;
            }
        }

        return null;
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
        float heft = Mathf.Clamp01(item.Def.Weight / 60f);
        SynthSounds.PlayAt("pop", item.transform.position, 0.4f, Mathf.Lerp(1.2f, 0.6f, heft), 12f);
        if (item.Def.Weight >= CarryFeel.TwoHandKg)
        {
            SynthSounds.PlayAt("heave", item.transform.position, Mathf.Lerp(0.3f, 0.6f, heft), Mathf.Lerp(1.15f, 0.7f, heft), 16f);
        }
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

        float allowed = thrown ? CarryFeel.ThrowSpeed(item.Def.Weight, carry.ThrowPower) + 10f : 12f;
        velocity = Vector3.ClampMagnitude(velocity, Mathf.Min(26f, allowed));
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
            if (holder.Feel != null)
            {
                holder.Feel.Released(item.Def.Weight, thrown);
            }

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
            item.Body.angularVelocity = thrown ? Random.insideUnitSphere * (6f / (1f + item.Def.Weight / 8f)) : Vector3.zero;
            item.WasAwake = true;
            if (thrown)
            {
                item.LastThrown = Time.time;
            }
        }

        if (item.Def.ThrowToUse && (thrown || item.Kind == ItemKind.Flare))
        {
            item.Activate();
        }

        float released = Mathf.Clamp01(item.Def.Weight / 60f);
        if (thrown)
        {
            SynthSounds.PlayAt("whoosh", position, Mathf.Lerp(0.35f, 0.55f, released), Mathf.Lerp(1.3f, 0.6f, released), 14f);
            if (item.Def.Weight >= CarryFeel.TwoHandKg)
            {
                SynthSounds.PlayAt("heave", position, 0.45f, Mathf.Lerp(1.3f, 0.9f, released), 14f);
            }
        }
        else if (holder != null && item.Def.Weight >= 4f)
        {
            SynthSounds.PlayAt("setdown", position, Mathf.Lerp(0.25f, 0.7f, released), Mathf.Lerp(1.4f, 0.7f, released), 16f);
        }
    }

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
    private void PoseRpc(int id, Vector3 position, Quaternion rotation)
    {
        LootItem item = Find(id);
        if (item != null && !item.IsHeld && !item.Stowed && !item.InCargo)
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
        GameSounds.PlayAt(heavy ? GameSounds.TrainLever : GameSounds.GrappleHook, item.transform.position, 0.3f + 0.6f * loudness, Mathf.Lerp(1.4f, 0.55f, Mathf.Clamp01(item.Def.Weight / 70f)));
        if (heavy)
        {
            SynthSounds.PlayAt("thud", item.transform.position, 0.4f + 0.6f * loudness, 0.6f, 25f);
        }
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

    private void SetCargo(LootItem item, bool inCargo)
    {
        item.InCargo = inCargo;
        TeamTrain train = TeamTrain.Current;
        if (train != null)
        {
            train.CargoChanged(item, inCargo);
        }
    }

    [Rpc(SendTo.NotServer)]
    private void CargoRpc(int id, bool inCargo, Vector3 local, Quaternion localRotation, Vector3 world, Quaternion worldRotation)
    {
        LootItem item = Find(id);
        if (item == null)
        {
            return;
        }

        SetCargo(item, inCargo);
        item.CargoLocal = local;
        item.CargoRotation = localRotation;
        item.NetPosition = world;
        item.NetRotation = worldRotation;
    }

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
    private void CargoPoseRpc(int id, Vector3 local, Quaternion localRotation)
    {
        LootItem item = Find(id);
        if (item != null && item.InCargo && !item.IsHeld)
        {
            item.CargoLocal = local;
            item.CargoRotation = localRotation;
        }
    }

    public float CargoMass(out int ore)
    {
        float mass = 0f;
        ore = 0;
        foreach (LootItem item in items.Values)
        {
            if (item != null && (item.InCargo || item.Stowed && item.transform.parent != null && TeamTrain.Current != null && item.transform.parent == TeamTrain.Current.CargoCar))
            {
                mass += item.Def.Weight * (item.Kind == ItemKind.GravityPearl ? GravityPearl.TrainWeightFactor : 1f);
                if (item.Kind == ItemKind.MoonOre)
                {
                    ore++;
                }
            }
        }

        return mass;
    }

    public void CarryCargo(Vector3 oldPosition, Quaternion oldRotation, Vector3 newPosition, Quaternion newRotation)
    {
        if (!Authority)
        {
            return;
        }

        Quaternion turn = newRotation * Quaternion.Inverse(oldRotation);
        foreach (LootItem item in items.Values)
        {
            if (item == null || !item.InCargo || item.IsHeld || item.Stowed || item.Body.isKinematic)
            {
                continue;
            }

            Vector3 moved = newPosition + turn * (item.Body.position - oldPosition);
            Quaternion spun = turn * item.Body.rotation;
            item.Body.position = moved;
            item.Body.rotation = spun;
            item.transform.SetPositionAndRotation(moved, spun);
            item.Body.linearVelocity = turn * item.Body.linearVelocity;
        }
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
            if (item != null && (item.Stowed || item.InCargo) && !item.IsHeld && item.Def.Loot)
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

    private readonly Dictionary<int, int> knockShots = new Dictionary<int, int>();
    private readonly Dictionary<int, Vector3> beamTargets = new Dictionary<int, Vector3>();
    private readonly Dictionary<int, float> beamTimes = new Dictionary<int, float>();
    private readonly List<int> beamExpired = new List<int>();

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    public void BeamRpc(int id, Vector3 hold, RpcParams rpcParams = default)
    {
        PlayerCarry carry = CarryOf(rpcParams.Receive.SenderClientId);
        LootItem item = Find(id);
        if (carry == null || item == null || item.IsHeld || item.Stowed || item.Def.Weight > LiftBeam.MaxWeight || Vector3.Distance(carry.transform.position, item.transform.position) > 20f)
        {
            return;
        }

        beamTargets[id] = hold;
        beamTimes[id] = Time.time;
        item.LastHolderId = carry.NetworkObjectId;
    }

    private void ServerBeams()
    {
        if (beamTargets.Count == 0)
        {
            return;
        }

        beamExpired.Clear();
        foreach (KeyValuePair<int, Vector3> pair in beamTargets)
        {
            LootItem item = Find(pair.Key);
            if (item == null || item.IsHeld || item.Stowed || item.Body.isKinematic || Time.time - beamTimes[pair.Key] > 0.3f)
            {
                beamExpired.Add(pair.Key);
                continue;
            }

            Vector3 offset = pair.Value - item.Body.position;
            Vector3 wanted = Vector3.ClampMagnitude(offset * 6f, 9f);
            item.Body.linearVelocity = Vector3.Lerp(item.Body.linearVelocity, wanted, Mathf.Min(1f, Time.deltaTime * 8f));
            item.Body.angularVelocity *= 0.9f;
            item.WasAwake = true;
        }

        foreach (int id in beamExpired)
        {
            beamTargets.Remove(id);
            beamTimes.Remove(id);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void KnockShotRpc(int id, Vector3 origin, Vector3 direction, RpcParams rpcParams = default)
    {
        PlayerCarry carry = CarryOf(rpcParams.Receive.SenderClientId);
        LootItem item = Find(id);
        if (carry == null || item == null || item.HolderId != carry.NetworkObjectId || item.Kind != ItemKind.KnockbackGun || direction.sqrMagnitude < 0.01f)
        {
            return;
        }

        direction.Normalize();
        knockShots.TryGetValue(id, out int fired);
        int shot = fired % 3;
        knockShots[id] = fired + 1;
        Stealth.MakeNoise(carry.transform.position, 18f);
        bool backfire = shot == 2;
        Vector3 hitPoint = origin + direction * 20f;
        if (backfire)
        {
            MechBody self = carry.GetComponent<MechBody>();
            if (self != null)
            {
                self.ShoveRpc(-direction * 24f + Vector3.up * 8f, true);
            }
        }
        else
        {
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.6f, direction, 20f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(carry.transform))
                {
                    continue;
                }

                hitPoint = hit.point;
                MechBody mech = hit.collider.GetComponentInParent<MechBody>();
                if (mech != null)
                {
                    mech.ShoveRpc(direction * 16f + Vector3.up * 5f, true);
                    break;
                }

                EnemyChaser enemy = hit.collider.GetComponentInParent<EnemyChaser>();
                if (enemy != null)
                {
                    enemy.Knockback(direction * 18f + Vector3.up * 6f);
                    break;
                }

                Rigidbody body = hit.rigidbody;
                if (body != null && !body.isKinematic)
                {
                    body.AddForceAtPosition(direction * 14f * Mathf.Max(0.35f, CarryFeel.PushScale(body.mass)), hit.point, ForceMode.VelocityChange);
                    break;
                }

                break;
            }
        }

        KnockFxRpc(id, origin, hitPoint, backfire, (fired + 1) % 3);
    }

    [Rpc(SendTo.Everyone)]
    private void KnockFxRpc(int id, Vector3 origin, Vector3 hitPoint, bool backfire, int used)
    {
        SynthSounds.PlayAt(backfire ? "boom" : "whoosh", origin, backfire ? 0.8f : 0.9f, backfire ? 1.5f : 0.6f, 40f);
        SynthSounds.PlayAt("thud", hitPoint, 0.7f, 1.3f, 30f);
        LootItem item = Find(id);
        if (item != null)
        {
            item.ShowShotsLeft(3 - used);
        }

        GameObject beam = new GameObject("KnockBlast");
        LineRenderer line = beam.AddComponent<LineRenderer>();
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.startWidth = backfire ? 0.6f : 0.35f;
        line.endWidth = 0.08f;
        line.sharedMaterial = RuntimeMaterials.Ghost(backfire ? new Color(1f, 0.5f, 0.2f) : new Color(0.4f, 0.75f, 1f), backfire ? "KnockBackfire" : "KnockBlast", 0.55f);
        line.SetPosition(0, origin);
        line.SetPosition(1, backfire ? origin - (hitPoint - origin).normalized * 1.5f : hitPoint);
        Destroy(beam, 0.15f);
        if (backfire && PlayerNetwork.Local != null && Vector3.Distance(PlayerNetwork.Local.transform.position, origin) < 3f)
        {
            HazardFx.Popup("BACKFIRE!", new Color(1f, 0.6f, 0.3f));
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
