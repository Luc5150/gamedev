using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCarry : NetworkBehaviour
{
    public const byte TetherNone = 0;
    public const byte TetherTeammate = 1;
    public const byte TetherGrabber = 2;
    public const byte TetherSpider = 3;
    public const byte TetherWeb = 4;
    public const byte TetherRivetWall = 5;
    public const byte TetherRivetFriend = 6;
    public const byte TetherRivetEnemy = 7;
    public const byte TetherStalker = 8;
    public const byte TetherRivetFlight = 9;
    public const byte TetherSlime = 10;

    private const float AimReach = 3.2f;
    private const float LiftReach = 2.8f;
    private const float CarryHeight = 2.35f;
    private const float ReleaseGuard = 0.35f;
    private const ulong Nobody = ulong.MaxValue;

    private readonly NetworkVariable<byte> activeSlot = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<ulong> carrying = new NetworkVariable<ulong>(Nobody);
    private readonly NetworkVariable<byte> tetherKind = new NetworkVariable<byte>(TetherNone);
    private readonly NetworkVariable<ulong> tetherObject = new NetworkVariable<ulong>(Nobody);
    private readonly NetworkVariable<Vector3> tetherOffset = new NetworkVariable<Vector3>(Vector3.zero);
    private readonly NetworkVariable<ulong> liftPartner = new NetworkVariable<ulong>(Nobody);

    private GUIStyle kgStyle;
    private readonly List<int> heldIds = new List<int>();
    private PlayerMotor motor;
    private PlayerHealth health;
    private PlayerInputReader input;
    private PlayerGear gear;
    private Transform view;
    private InputAction dropAction;
    private InputAction liftAction;
    private InputAction flopAction;
    private InputAction scrollAction;
    private InputAction[] slotActions;
    private InputAction emptyAction;
    private float releaseGuard;
    private int wiggles;
    private string prompt;
    private string denyText;
    private float denyTimer;
    private bool laserOn;
    private float laserSendTimer;
    private LineRenderer laserLine;
    private Transform laserDot;
    private Vector3 remoteLaserPoint;
    private float remoteLaserTimer;
    private float lastLaserSent;
    private GUIStyle promptStyle;
    private GUIStyle slotStyle;

    public static PlayerCarry Local { get; private set; }
    public List<int> HeldIds => heldIds;
    public const byte Fists = 200;
    public const byte EmptyHands = 201;
    public bool FistsOut => activeSlot.Value == Fists;
    public bool EmptyHanded => activeSlot.Value == EmptyHands;
    public int ActiveSlot => Mathf.Clamp(activeSlot.Value, 0, ItemCatalog.Slots - 1);
    public bool IsCarryingPlayer => carrying.Value != Nobody;
    public ulong CarryingId => carrying.Value;
    public byte TetherKind => tetherKind.Value;
    public bool IsTethered => tetherKind.Value != TetherNone;
    public bool HoldingPart => PartHeldBy(this) != null;
    public bool HandsBusy => IsCarryingPlayer || HoldingPart || ActiveItem() != null;
    public bool CanAct => (health == null || !health.IsDown) && (!IsTethered || tetherKind.Value == TetherRivetFriend || tetherKind.Value == TetherTeammate) && (motor == null || !motor.IsGhost);
    public bool OnShoulders => tetherKind.Value == TetherTeammate && tetherOffset.Value.y > 1.8f;
    public PlayerMotor Motor => motor;
    public CarryFeel Feel { get; private set; }
    public ulong LiftPartnerId => liftPartner.Value;
    public float ThrowPower => gear != null ? gear.ThrowPower : 1f;

    public int HoldStyle
    {
        get
        {
            if (health != null && health.IsDown)
            {
                return 0;
            }

            if (liftPartner.Value != Nobody)
            {
                return 2;
            }

            LootItem item = ActiveItem();
            if (item == null || IsCarryingPlayer || HoldingPart)
            {
                return 0;
            }

            return CarryFeel.TwoHanded(item.Def) ? 2 : 1;
        }
    }

    public void ServerSetPartner(ulong partnerId)
    {
        if (IsServer && liftPartner.Value != partnerId)
        {
            liftPartner.Value = partnerId;
        }
    }

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        health = GetComponent<PlayerHealth>();
        input = GetComponent<PlayerInputReader>();
        gear = GetComponent<PlayerGear>();
        view = transform.Find("CameraRoot");
        Feel = GetComponent<CarryFeel>();
        if (Feel == null)
        {
            Feel = gameObject.AddComponent<CarryFeel>();
        }

        dropAction = new InputAction("Drop", InputActionType.Button, "<Keyboard>/g");
        liftAction = new InputAction("Lift", InputActionType.Button, "<Keyboard>/x");
        flopAction = new InputAction("Flop", InputActionType.Button, "<Keyboard>/h");
        scrollAction = new InputAction("Slots", InputActionType.PassThrough, "<Mouse>/scroll/y");
        slotActions = new InputAction[ItemCatalog.Slots];
        for (int i = 0; i < slotActions.Length; i++)
        {
            slotActions[i] = new InputAction("Slot" + (i + 1), InputActionType.Button, "<Keyboard>/" + (i + 1));
        }

        emptyAction = new InputAction("EmptyHands", InputActionType.Button, "<Keyboard>/0");
        emptyAction.AddBinding("<Keyboard>/backquote");
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            Local = this;
            SetInput(true);
        }

        if (IsServer && health != null)
        {
            health.Downed += OnServerDowned;
        }
    }

    public override void OnNetworkDespawn()
    {
        SetInput(false);
        if (health != null)
        {
            health.Downed -= OnServerDowned;
        }

        if (Local == this)
        {
            Local = null;
        }
    }

    public override void OnDestroy()
    {
        dropAction.Dispose();
        liftAction.Dispose();
        flopAction.Dispose();
        scrollAction.Dispose();
        emptyAction.Dispose();
        foreach (InputAction action in slotActions)
        {
            action.Dispose();
        }

        base.OnDestroy();
    }

    private void SetInput(bool enabled)
    {
        List<InputAction> actions = new List<InputAction> { dropAction, liftAction, scrollAction, flopAction, emptyAction };
        actions.AddRange(slotActions);
        foreach (InputAction action in actions)
        {
            if (enabled)
            {
                action.Enable();
            }
            else
            {
                action.Disable();
            }
        }
    }

    public void LocalAdd(int id)
    {
        if (!heldIds.Contains(id))
        {
            heldIds.Add(id);
            LootItem picked = ItemNet.Instance != null ? ItemNet.Instance.Find(id) : null;
            if (picked != null && Feel != null)
            {
                Feel.Picked(picked.Def.Weight);
            }

            if (IsOwner)
            {
                activeSlot.Value = (byte)(heldIds.Count - 1);
            }
        }
    }

    public void LocalRemove(int id)
    {
        heldIds.Remove(id);
        if (IsOwner && activeSlot.Value < Fists && activeSlot.Value >= heldIds.Count && heldIds.Count > 0)
        {
            activeSlot.Value = (byte)(heldIds.Count - 1);
        }
    }

    public float HeldWeight()
    {
        float total = 0f;
        foreach (int id in heldIds)
        {
            LootItem item = ItemNet.Instance != null ? ItemNet.Instance.Find(id) : null;
            if (item != null)
            {
                total += item.Def.Weight;
            }
        }

        return total;
    }

    public float Capacity => gear != null ? gear.CarryCapacity : 40f;

    public int SlotsUsed()
    {
        int total = 0;
        foreach (int id in heldIds)
        {
            LootItem item = ItemNet.Instance != null ? ItemNet.Instance.Find(id) : null;
            total += item != null ? ItemCatalog.SlotsOf(item.Kind) : 1;
        }

        return total;
    }

    public bool CanTake(float weight, int slots = 1)
    {
        return SlotsUsed() + slots <= ItemCatalog.Slots && HeldWeight() + weight <= Capacity + 0.01f && !IsCarryingPlayer;
    }

    public bool CanTakeWithHelp(float weight, PlayerCarry helper, int slots = 1)
    {
        float spare = helper != null ? Mathf.Max(0f, helper.Capacity - helper.HeldWeight()) : 0f;
        return SlotsUsed() + slots <= ItemCatalog.Slots && HeldWeight() + weight <= Capacity + spare + 0.01f && !IsCarryingPlayer;
    }

    public bool OverCapacity => HeldWeight() > Capacity + 0.01f;

    public LootItem ActiveItem()
    {
        if (heldIds.Count == 0 || ItemNet.Instance == null || activeSlot.Value >= Fists)
        {
            return null;
        }

        int slot = Mathf.Clamp(activeSlot.Value, 0, heldIds.Count - 1);
        return ItemNet.Instance.Find(heldIds[slot]);
    }

    public static ShipPartPickup PartHeldBy(PlayerCarry carry)
    {
        foreach (ShipPartPickup part in ShipPartPickup.All)
        {
            if (part != null && part.Carrier != null && part.Carrier == carry.motor)
            {
                return part;
            }
        }

        return null;
    }

    public void PoseHeld(LootItem item)
    {
        bool usable = !IsCarryingPlayer && !HoldingPart && (health == null || !health.IsDown);
        PlayerCarry partner = liftPartner.Value != Nobody ? Net.FindSpawned<PlayerCarry>(liftPartner.Value) : null;
        if (partner != null && usable && OverCapacity && item.Def.Weight > Capacity * 0.5f)
        {
            item.SetShown(true);
            Vector3 mine = transform.position + transform.forward * 0.7f + Vector3.up * 1.2f;
            Vector3 theirs = partner.transform.position + partner.transform.forward * 0.7f + Vector3.up * 1.2f;
            Vector3 across = theirs - mine;
            across.y = 0f;
            Quaternion facing = across.sqrMagnitude > 0.01f ? Quaternion.LookRotation(across) : transform.rotation;
            item.SetInView(false);
            Feel.PoseWorld(item, (mine + theirs) * 0.5f, facing);
            return;
        }

        bool helping = partner != null && !OverCapacity;
        bool active = item == ActiveItem() && usable && !helping;
        item.SetShown(active);
        if (!active)
        {
            item.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(0f, 1.2f, 0f)), transform.rotation);
            return;
        }

        bool firstPerson = IsOwner && view != null && (gear == null || !gear.ThirdPerson);
        item.SetInView(firstPerson);
        float heft = Feel.Heft(item.Def.Weight);
        if (firstPerson)
        {
            Feel.Pose(item, view, CarryFeel.ViewHoldPoint(item.Def, heft), CarryFeel.ViewHoldRotation(item.Def), true);
            return;
        }

        Feel.Pose(item, transform, CarryFeel.BodyHoldPoint(item.Def, heft), CarryFeel.BodyHoldRotation(item.Def), false);
    }

    private void OnServerDowned()
    {
        if (ItemNet.Instance != null)
        {
            ItemNet.Instance.ServerDropAll(this);
        }

        if (IsCarryingPlayer)
        {
            PlayerCarry other = Net.FindSpawned<PlayerCarry>(carrying.Value);
            if (other != null)
            {
                other.ServerRelease(Vector3.up * 2f, false);
            }

            carrying.Value = Nobody;
        }
    }

    private void Update()
    {
        if (!IsSpawned)
        {
            return;
        }

        if (denyTimer > 0f)
        {
            denyTimer -= Time.deltaTime;
        }

        if (IsServer)
        {
            ServerTick();
        }

        if (IsOwner)
        {
            OwnerTether();
            OwnerInput();
        }

        UpdateLaser();
    }

    private void ServerTick()
    {
        if (IsCarryingPlayer)
        {
            PlayerCarry other = Net.FindSpawned<PlayerCarry>(carrying.Value);
            if (other == null || other.tetherObject.Value != NetworkObjectId)
            {
                carrying.Value = Nobody;
            }
        }

        if (tetherKind.Value == TetherTeammate)
        {
            PlayerCarry holder = Net.FindSpawned<PlayerCarry>(tetherObject.Value);
            if (holder == null || holder.carrying.Value != NetworkObjectId)
            {
                ServerRelease(Vector3.zero, false);
            }
        }
        else if (tetherKind.Value != TetherNone && tetherKind.Value != TetherWeb && tetherKind.Value != TetherRivetWall && tetherKind.Value != TetherRivetFlight)
        {
            NetworkObject holder = Net.FindSpawned<NetworkObject>(tetherObject.Value);
            if (holder == null || !holder.IsSpawned)
            {
                ServerRelease(Vector3.zero, false);
            }
        }
    }

    private void OwnerTether()
    {
        if (releaseGuard > 0f)
        {
            releaseGuard -= Time.deltaTime;
            return;
        }

        bool tethered = tetherKind.Value != TetherNone && motor != null && !motor.IsGhost;
        if (!tethered)
        {
            if (motor != null && motor.Tethered)
            {
                motor.SetTethered(false);
            }

            wiggles = 0;
            return;
        }

        if (!motor.Tethered)
        {
            motor.SetTethered(true);
        }

        Vector3 target;
        if (tetherKind.Value == TetherRivetFlight)
        {
            motor.MoveTetheredLinear(tetherOffset.Value, RivetFlight.Speed);
            return;
        }

        if (tetherKind.Value == TetherWeb || tetherKind.Value == TetherRivetWall)
        {
            target = tetherOffset.Value;
        }
        else
        {
            NetworkObject holder = Net.FindSpawned<NetworkObject>(tetherObject.Value);
            if (holder == null)
            {
                return;
            }

            target = holder.transform.TransformPoint(tetherOffset.Value);
        }

        motor.MoveTethered(target, tetherKind.Value == TetherGrabber ? 4f : 22f);
        if (input != null && input.enabled && input.Current.Jump && tetherKind.Value != TetherRivetFriend && tetherKind.Value != TetherStalker)
        {
            wiggles++;
            SynthSounds.PlayAt("thud", transform.position + Vector3.up, 0.25f, 1.6f, 10f);
            WiggleRpc();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void WiggleRpc()
    {
        if (tetherKind.Value == TetherTeammate && OnShoulders)
        {
            PlayerCarry holder = Net.FindSpawned<PlayerCarry>(tetherObject.Value);
            if (holder != null)
            {
                holder.carrying.Value = Nobody;
            }

            ServerRelease(transform.forward * 2.5f + Vector3.up * 9.5f, false);
        }
        else if (tetherKind.Value == TetherTeammate)
        {
            wigglesServer++;
            if (wigglesServer >= 4)
            {
                PlayerCarry holder = Net.FindSpawned<PlayerCarry>(tetherObject.Value);
                if (holder != null)
                {
                    holder.carrying.Value = Nobody;
                }

                ServerRelease(Vector3.up * 3f, false);
            }
        }
        else if (tetherKind.Value == TetherSlime)
        {
            wigglesServer++;
            if (wigglesServer >= 9)
            {
                ServerRelease(transform.forward * -3f + Vector3.up * 5f, false);
            }
        }
        else if (tetherKind.Value == TetherSpider)
        {
            wigglesServer++;
            if (wigglesServer >= 10)
            {
                ServerRelease(transform.forward * -2f + Vector3.up * 3f, false);
            }
        }
        else if (tetherKind.Value == TetherGrabber)
        {
            wigglesServer++;
            if (wigglesServer >= 7)
            {
                ServerRelease(Vector3.down * 2f, false);
            }
        }
        else if (tetherKind.Value == TetherRivetWall || tetherKind.Value == TetherRivetEnemy)
        {
            wigglesServer++;
            if (wigglesServer >= 6)
            {
                ServerRelease(Vector3.up * 2f, false);
            }
        }
        else if (tetherKind.Value == TetherWeb && HazardNet.Instance != null)
        {
            HazardNet.Instance.ServerWebWiggle(this);
        }
    }

    private int wigglesServer;
    private int slimePulls;
    private float cutTimer;

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void CutWebRpc(ulong victimId)
    {
        PlayerCarry victim = Net.FindSpawned<PlayerCarry>(victimId);
        if (victim != null && victim.TetherKind == TetherSlime && CanAct && Vector3.Distance(victim.transform.position, transform.position) < 4.5f)
        {
            victim.slimePulls++;
            if (victim.slimePulls >= 5)
            {
                victim.slimePulls = 0;
                Vector3 out2 = victim.transform.position - transform.position;
                out2.y = 0f;
                victim.ServerRelease(-out2.normalized * 4f + Vector3.up * 4f, false);
            }

            return;
        }

        if (victim != null && CanAct && HazardNet.Instance != null && Vector3.Distance(victim.transform.position, transform.position) < 4.5f)
        {
            HazardNet.Instance.ServerWebCut(victim);
        }
    }

    public void ServerTether(NetworkObject holder, Vector3 offset, byte kind)
    {
        if (!IsServer || holder == null)
        {
            return;
        }

        if (IsCarryingPlayer)
        {
            PlayerCarry other = Net.FindSpawned<PlayerCarry>(carrying.Value);
            carrying.Value = Nobody;
            if (other != null)
            {
                other.ServerRelease(Vector3.up, false);
            }
        }

        if (ItemNet.Instance != null && kind != TetherTeammate && kind != TetherRivetFriend)
        {
            ItemNet.Instance.ServerDropAll(this);
        }

        ShipPartPickup part = PartHeldBy(this);
        if (part != null && kind != TetherTeammate && kind != TetherRivetFriend)
        {
            part.ServerThrow(transform.position + Vector3.up * 1.2f, Vector3.up * 2f);
        }

        wigglesServer = 0;
        tetherObject.Value = holder.NetworkObjectId;
        tetherOffset.Value = offset;
        tetherKind.Value = kind;
    }

    public void ServerTetherPoint(Vector3 point, byte kind)
    {
        if (!IsServer)
        {
            return;
        }

        wigglesServer = 0;
        tetherObject.Value = Nobody;
        tetherOffset.Value = point;
        tetherKind.Value = kind;
    }

    public void ServerRelease(Vector3 impulse, bool knockDown)
    {
        if (!IsServer)
        {
            return;
        }

        tetherKind.Value = TetherNone;
        tetherObject.Value = Nobody;
        wigglesServer = 0;
        ReleasedRpc(impulse, knockDown);
    }

    [Rpc(SendTo.Owner)]
    private void ReleasedRpc(Vector3 impulse, bool knockDown)
    {
        releaseGuard = ReleaseGuard;
        wiggles = 0;
        if (motor == null)
        {
            return;
        }

        motor.SetTethered(false);
        if (impulse.sqrMagnitude > 0.01f)
        {
            motor.AddImpulse(impulse, knockDown);
        }
    }

    [Rpc(SendTo.Owner)]
    public void TeleportRpc(Vector3 position)
    {
        PlayerNetwork network = GetComponent<PlayerNetwork>();
        if (network != null)
        {
            network.TeleportOwner(position);
        }
    }

    [Rpc(SendTo.Owner)]
    public void DenyRpc(byte reason)
    {
        denyText = reason == 1 ? "Too heavy or hands full. Upgrade arms in the ship shop to carry more."
            : reason == 2 ? "Too heavy for one mech! Get a teammate right next to you to lift it together, or upgrade arms in the ship shop."
            : reason == 3 ? "You're helping a teammate lift something heavy. Stay close to them!"
            : reason == 4 ? "Your helper walked away, so you dropped it."
            : "Can't do that right now.";
        denyTimer = 2.5f;
    }

    private void OwnerInput()
    {
        prompt = string.Empty;
        bool focused = Cursor.lockState == CursorLockMode.Locked && input != null && input.enabled;
        if (!focused || motor == null || motor.IsGhost || view == null)
        {
            return;
        }

        if ((flopAction.WasPressedThisFrame() || GamepadInput.Flop) && !IsTethered && (health == null || !health.IsDown))
        {
            motor.SetFlop(!motor.Flopped);
        }

        if (motor.Flopped)
        {
            prompt = motor.Gripping ? "GRIPPING! Teammates can walk across you. Let go of right mouse to drop" : "Flopped over. Hold right mouse to grip what you touch. H or Space to get up";
            return;
        }

        if (OnShoulders)
        {
            prompt = "On a teammate's shoulders. Space to jump off high. X to lift someone else up here";
            bool liftUp = liftAction.WasPressedThisFrame();
            if (liftUp)
            {
                PlayerCarry below = Net.FindSpawned<PlayerCarry>(tetherObject.Value);
                PlayerCarry nearest = null;
                float nearestDistance = LiftReach + 1.5f;
                foreach (PlayerNetwork player in PlayerNetwork.All)
                {
                    PlayerCarry other = player != null ? player.GetComponent<PlayerCarry>() : null;
                    if (other == null || other == this || other == below || other.IsTethered)
                    {
                        continue;
                    }

                    float distance = Vector3.Distance(other.transform.position, transform.position);
                    if (distance < nearestDistance + 2.5f)
                    {
                        nearestDistance = distance;
                        nearest = other;
                    }
                }

                if (nearest != null)
                {
                    LiftRpc(nearest.NetworkObjectId, false);
                }
            }

            return;
        }

        if (IsTethered)
        {
            prompt = tetherKind.Value == TetherRivetFlight ? "RIVETED!" : tetherKind.Value == TetherStalker ? "Something is dragging you away... your team can hit it" : tetherKind.Value == TetherRivetFriend ? "Riveted to your teammate until the level ends!" : tetherKind.Value == TetherRivetWall ? "Riveted to the wall! Mash Space" : tetherKind.Value == TetherRivetEnemy ? "Riveted to a monster! Mash Space" : tetherKind.Value == TetherSpider ? "A spider has you! Mash Space, or your team hits it" : tetherKind.Value == TetherSlime ? "ABSORBED by a slime! Mash Space, or a teammate holds E on you" : tetherKind.Value == TetherWeb ? "Webbed to the wall! Mash Space, or a teammate holds E on you" : "Mash Space to wriggle free";
            return;
        }

        if (health != null && health.IsDown)
        {
            return;
        }

        if (!GameFeatures.ElementalTools)
        {
            float scroll = scrollAction.ReadValue<float>();
            for (int i = 0; i < slotActions.Length; i++)
            {
                if (slotActions[i].WasPressedThisFrame() && i < Mathf.Max(1, heldIds.Count))
                {
                    activeSlot.Value = activeSlot.Value == i ? Fists : (byte)i;
                }
            }

            if (emptyAction.WasPressedThisFrame() || GamepadInput.EmptyHands)
            {
                activeSlot.Value = EmptyHanded ? Fists : EmptyHands;
            }

            if (GamepadInput.SlotNext)
            {
                scroll = -1f;
            }
            else if (GamepadInput.SlotPrevious)
            {
                scroll = 1f;
            }

            if (Mathf.Abs(scroll) > 0.1f)
            {
                int count = heldIds.Count + 2;
                int current = EmptyHanded ? count - 1 : FistsOut || heldIds.Count == 0 ? count - 2 : ActiveSlot;
                int next = (current + (scroll < 0f ? 1 : -1) + count) % count;
                activeSlot.Value = next == count - 1 ? EmptyHands : next == count - 2 ? Fists : (byte)next;
            }
        }

        bool attack = input.Current.Attack;
        bool interact = input.Current.Interact;
        bool drop = dropAction.WasPressedThisFrame() || GamepadInput.Drop;
        bool lift = liftAction.WasPressedThisFrame() || GamepadInput.Lift;

        if (IsCarryingPlayer)
        {
            prompt = "Click to THROW your teammate   G or X to put them down";
            if (attack)
            {
                ThrowPlayerRpc(view.forward);
            }
            else if (drop || lift)
            {
                PutDownRpc();
            }

            return;
        }

        ShipPartPickup part = PartHeldBy(this);
        if (part != null)
        {
            prompt = "Carrying the TRAIN PART   Click to throw   G to drop";
            if (attack)
            {
                PartThrowRpc(view.position + view.forward * 0.8f, view.forward * 11f * (gear != null ? gear.ThrowPower : 1f) + Vector3.up * 3f);
            }
            else if (drop)
            {
                PartThrowRpc(view.position + view.forward * 0.8f, transform.forward * 1.5f);
            }

            return;
        }

        LootItem active = ActiveItem();
        if (active != null)
        {
            HandleActiveItem(active, attack, drop);
        }

        Aim(interact, lift);
    }

    private float hammerReady;

    private void HandleActiveItem(LootItem active, bool attack, bool drop)
    {
        ItemNet net = ItemNet.Instance;
        if (net == null)
        {
            return;
        }

        if (drop)
        {
            laserOn = false;
            float lowered = Feel.Heft(active.Def.Weight);
            net.DropRpc(active.Id, view.position + view.forward * (0.7f + active.Def.Size * 0.4f) + Vector3.down * (0.3f + 0.5f * lowered), motor.Velocity * 0.5f, false);
            return;
        }

        if (!attack)
        {
            return;
        }

        if (active.Kind == ItemKind.Megaphone)
        {
            net.HonkRpc(active.Id);
            return;
        }

        if (active.Kind == ItemKind.BigHammer)
        {
            if (Time.time >= hammerReady)
            {
                hammerReady = Time.time + 0.8f;
                net.HammerSwingRpc(active.Id, view.position, view.forward);
            }

            return;
        }

        if (active.Kind == ItemKind.KnockbackGun)
        {
            net.KnockShotRpc(active.Id, view.position + view.forward * 0.6f, view.forward);
            return;
        }

        if (active.Kind == ItemKind.LaserPointer)
        {
            laserOn = !laserOn;
            SynthSounds.PlayAt("click", transform.position + Vector3.up * 1.5f, 0.4f);
            return;
        }

        float weight = active.Def.Weight;
        float speed = CarryFeel.ThrowSpeed(weight, ThrowPower);
        Vector3 velocity = view.forward * speed + Vector3.up * CarryFeel.ThrowLift(weight) + motor.Velocity * 0.5f;
        net.DropRpc(active.Id, view.position + view.forward * (0.8f + active.Def.Size * 0.3f), velocity, true);
        if (weight >= 8f)
        {
            Vector3 back = -view.forward;
            back.y = 0f;
            motor.AddImpulse(back.normalized * Mathf.Min(3f, weight * 0.045f), false);
        }
    }

    private void Aim(bool interact, bool lift)
    {
        foreach (PlayerHealth teammate in PlayerHealth.All)
        {
            PlayerCarry webbed = teammate != null ? teammate.GetComponent<PlayerCarry>() : null;
            if (webbed == null || webbed == this || (webbed.TetherKind != TetherWeb && webbed.TetherKind != TetherSlime) || Vector3.Distance(webbed.transform.position, transform.position) > 3.2f)
            {
                continue;
            }

            prompt = webbed.TetherKind == TetherSlime ? "Hold E to pull your teammate out of the slime" : "Hold E to cut your teammate free";
            cutTimer -= Time.deltaTime;
            if (input != null && input.Current.InteractHeld && cutTimer <= 0f)
            {
                cutTimer = 0.25f;
                CutWebRpc(webbed.NetworkObjectId);
                SynthSounds.PlayAt("crack", webbed.transform.position + Vector3.up, 0.25f, 1.8f, 12f);
            }

            return;
        }

        RaycastHit[] hits = Physics.RaycastAll(view.position, view.forward, AimReach, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            LootItem item = hit.collider.GetComponentInParent<LootItem>();
            if (item != null)
            {
                if (item.Stowed)
                {
                    return;
                }

                if (item.IsHeld)
                {
                    return;
                }

                string value = item.Def.Loot ? "  (" + Mathf.RoundToInt(item.Def.Weight) + " kg of mass)" : string.Empty;
                if (item.Def.Weight > Capacity - HeldWeight() + 0.01f && item.Def.Loot)
                {
                    value += "  TWO-MECH LIFT: a teammate must stand next to you";
                }
                prompt = "E: pick up " + ItemCatalog.Describe(item.Kind, item.Id) + value;
                if (interact && ItemNet.Instance != null)
                {
                    ItemNet.Instance.RequestPickup(this, item.Id);
                }

                return;
            }

            ShipPartPickup part = hit.collider.GetComponentInParent<ShipPartPickup>();
            if (part != null && !part.IsCarried)
            {
                prompt = "E: pick up the TRAIN PART (monsters get restless)";
                if (interact)
                {
                    PartPickupRpc(part.NetworkObjectId);
                }

                return;
            }

            PlayerCarry other = hit.collider.GetComponentInParent<PlayerCarry>();
            if (other != null && other != this)
            {
                MechBody body = other.GetComponent<MechBody>();
                bool knocked = body != null && body.KnockedSynced;
                bool headAim = hit.point.y - other.transform.position.y > 1.6f;
                prompt = other.IsTethered && other.TetherKind == TetherWeb ? "Hold E to cut your teammate free" : knocked ? "E: help up   X: haul them (pulls the whole human chain up)" : headAim ? "X: grab them by the head" : "X: lift teammate onto your shoulders";
                if (other.IsTethered && other.TetherKind == TetherWeb)
                {
                    cutTimer -= Time.deltaTime;
                    if (input != null && input.Current.InteractHeld && cutTimer <= 0f)
                    {
                        cutTimer = 0.25f;
                        CutWebRpc(other.NetworkObjectId);
                        SynthSounds.PlayAt("crack", other.transform.position + Vector3.up, 0.25f, 1.8f, 12f);
                    }

                    return;
                }

                if (interact && knocked)
                {
                    HelpUpRpc(other.NetworkObjectId);
                }

                if (lift && knocked)
                {
                    HaulChainRpc(other.NetworkObjectId);
                }
                else if (lift)
                {
                    LiftRpc(other.NetworkObjectId, headAim);
                }

                return;
            }

            if (hit.collider.GetComponentInParent<EnemyHealth>() == null)
            {
                break;
            }
        }

        ShipPartPickup nearPart = NearestFreePart();
        if (nearPart != null)
        {
            prompt = "E: pick up the TRAIN PART (monsters get restless)";
            if (interact)
            {
                PartPickupRpc(nearPart.NetworkObjectId);
            }
        }
    }

    private ShipPartPickup NearestFreePart()
    {
        foreach (ShipPartPickup part in ShipPartPickup.All)
        {
            if (part == null || part.IsCarried)
            {
                continue;
            }

            Vector3 center = part.transform.position + Vector3.up;
            Vector3 toPart = center - view.position;
            if (Vector3.Distance(part.transform.position, transform.position) < 1.8f || (toPart.magnitude < 3.8f && Vector3.Angle(view.forward, toPart) < 25f))
            {
                return part;
            }
        }

        return null;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void PartPickupRpc(ulong partId)
    {
        ShipPartPickup part = Net.FindSpawned<ShipPartPickup>(partId);
        if (part == null || part.IsCarried || !CanAct || IsCarryingPlayer || Vector3.Distance(part.transform.position, transform.position) > 5f)
        {
            return;
        }

        part.GiveTo(GetComponent<PlayerNetwork>());
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void PartThrowRpc(Vector3 origin, Vector3 velocity)
    {
        ShipPartPickup part = PartHeldBy(this);
        if (part == null)
        {
            return;
        }

        if ((origin - transform.position).sqrMagnitude > 16f)
        {
            origin = transform.position + Vector3.up * 1.5f;
        }

        part.ServerThrow(origin, Vector3.ClampMagnitude(velocity, 20f));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void LiftRpc(ulong targetId, bool byHead)
    {
        PlayerCarry other = Net.FindSpawned<PlayerCarry>(targetId);
        if (other == null || other == this || !CanAct || (IsTethered && !OnShoulders) || IsCarryingPlayer || other.IsTethered || other.IsCarryingPlayer || HoldingPart)
        {
            return;
        }

        if (other.motor != null && other.motor.IsGhost)
        {
            return;
        }

        if (Vector3.Distance(other.transform.position, transform.position) > LiftReach + 1.5f)
        {
            return;
        }

        carrying.Value = other.NetworkObjectId;
        other.ServerTether(NetworkObject, byHead ? new Vector3(0f, 0.35f, 1.25f) : new Vector3(0f, CarryHeight, 0.1f), TetherTeammate);
        LiftSoundRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void HaulChainRpc(ulong targetId)
    {
        MechBody first = Net.FindSpawned<MechBody>(targetId);
        if (first == null || !CanAct || Vector3.Distance(first.transform.position, transform.position) > LiftReach + 1.5f)
        {
            return;
        }

        List<MechBody> chain = new List<MechBody> { first };
        for (int i = 0; i < chain.Count; i++)
        {
            foreach (PlayerNetwork player in PlayerNetwork.All)
            {
                MechBody body = player != null ? player.GetComponent<MechBody>() : null;
                if (body == null || chain.Contains(body) || body.gameObject == gameObject || !body.KnockedSynced)
                {
                    continue;
                }

                if (Vector3.Distance(body.transform.position, chain[i].transform.position) < 3.2f)
                {
                    chain.Add(body);
                }
            }
        }

        foreach (MechBody body in chain)
        {
            Vector3 toward = transform.position - body.transform.position;
            toward.y = 0f;
            Vector3 pull = (toward.sqrMagnitude > 0.01f ? toward.normalized : transform.forward) * Mathf.Clamp(toward.magnitude * 1.6f, 4f, 11f);
            body.HaulRpc(pull + Vector3.up * 8.5f);
        }

        LiftSoundRpc();
        Stealth.MakeNoise(transform.position, 8f);
    }

    [Rpc(SendTo.Everyone)]
    private void LiftSoundRpc()
    {
        GameSounds.PlayAt(GameSounds.TrainLever, transform.position + Vector3.up * 2f, 0.5f, 1.4f);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ThrowPlayerRpc(Vector3 direction)
    {
        PlayerCarry other = Net.FindSpawned<PlayerCarry>(carrying.Value);
        carrying.Value = Nobody;
        if (other == null)
        {
            return;
        }

        direction.y = Mathf.Max(direction.y, 0f);
        direction = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
        float power = gear != null ? gear.ThrowPower : 1f;
        other.ServerRelease(direction * 13f * power + Vector3.up * 7f, true);
        Stealth.MakeNoise(transform.position, 10f);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void PutDownRpc()
    {
        PlayerCarry other = Net.FindSpawned<PlayerCarry>(carrying.Value);
        carrying.Value = Nobody;
        if (other != null)
        {
            other.ServerRelease(transform.forward * 2.5f + Vector3.up * 2f, false);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void HelpUpRpc(ulong targetId)
    {
        MechBody other = Net.FindSpawned<MechBody>(targetId);
        if (other != null && Vector3.Distance(other.transform.position, transform.position) < LiftReach + 1.5f)
        {
            other.GetUpRpc();
        }
    }

    public bool LaserShown => laserDot != null && laserDot.gameObject.activeInHierarchy;
    public Vector3 LaserPoint => laserDot != null ? laserDot.position : transform.position;

    private void UpdateLaser()
    {
        LootItem active = ActiveItem();
        bool holdingLaser = active != null && active.Kind == ItemKind.LaserPointer && !IsCarryingPlayer && !HoldingPart;
        Vector3 start = active != null ? active.transform.position : transform.position + Vector3.up * 1.2f;
        Vector3 point = Vector3.zero;
        bool show = false;
        if (IsOwner)
        {
            if (!holdingLaser)
            {
                laserOn = false;
            }

            if (laserOn && view != null)
            {
                point = Physics.Raycast(view.position, view.forward, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : view.position + view.forward * 60f;
                show = true;
                laserSendTimer -= Time.deltaTime;
                if (laserSendTimer <= 0f)
                {
                    laserSendTimer = 1f / 12f;
                    LaserRpc(point);
                    lastLaserSent = Time.time;
                }
            }
        }
        else if (remoteLaserTimer > 0f && holdingLaser)
        {
            remoteLaserTimer -= Time.deltaTime;
            point = remoteLaserPoint;
            show = true;
        }

        if (show && laserLine == null)
        {
            BuildLaser();
        }

        if (laserLine != null)
        {
            laserLine.enabled = show;
            laserDot.gameObject.SetActive(show);
            if (show)
            {
                laserLine.SetPosition(0, start);
                laserLine.SetPosition(1, point);
                laserDot.position = point;
            }
        }
    }

    private void BuildLaser()
    {
        GameObject holder = new GameObject("LaserBeam");
        holder.transform.SetParent(transform, false);
        laserLine = holder.AddComponent<LineRenderer>();
        laserLine.positionCount = 2;
        laserLine.useWorldSpace = true;
        laserLine.startWidth = 0.012f;
        laserLine.endWidth = 0.012f;
        laserLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laserLine.sharedMaterial = RuntimeMaterials.Unlit(new Color(1f, 0.1f, 0.1f), "LaserRed");
        laserDot = Prims.Ball(null, "LaserDot", Vector3.zero, Vector3.one * 0.08f, RuntimeMaterials.Unlit(new Color(1f, 0.15f, 0.15f), "LaserRed")).transform;
        laserDot.SetParent(holder.transform, true);
        Prims.PointLight(laserDot, Vector3.zero, new Color(1f, 0.1f, 0.1f), 1.5f, 1.5f);
    }

    [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable)]
    private void LaserRpc(Vector3 point)
    {
        remoteLaserPoint = point;
        remoteLaserTimer = 0.3f;
        if (IsServer && ItemNet.Instance != null)
        {
            ItemNet.Instance.ServerLaserNoise(point);
        }
    }

    private void OnGUI()
    {
        if (!IsSpawned || !IsOwner)
        {
            return;
        }

        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 17 };
            kgStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = 15, fontStyle = FontStyle.Bold };
            slotStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 12, wordWrap = true };
        }

        string line = PadPrompts.Translate(denyTimer > 0f ? denyText : prompt);
        if (!string.IsNullOrEmpty(line))
        {
            float textWidth = Mathf.Min(600f, promptStyle.CalcSize(new GUIContent(line)).x + 24f);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(width * 0.5f - textWidth * 0.5f, height * 0.55f, textWidth, 28f), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(width * 0.5f - 300f, height * 0.55f, 600f, 28f), line, promptStyle);
        }

        if (motor != null && motor.IsGhost)
        {
            return;
        }

        float slotWidth = 92f;
        float slotHeight = 44f;
        float left = width - 20f - ItemCatalog.Slots * (slotWidth + 6f);
        float top = height - 20f - slotHeight;
        float capacity = gear != null ? gear.CarryCapacity : 40f;
        GUI.Label(new Rect(left, top - 22f, ItemCatalog.Slots * (slotWidth + 6f), 20f), Mathf.RoundToInt(HeldWeight()) + " / " + Mathf.RoundToInt(capacity) + " kg", kgStyle);
        int cursor = 0;
        for (int i = 0; i < heldIds.Count && cursor < ItemCatalog.Slots; i++)
        {
            LootItem item = ItemNet.Instance != null ? ItemNet.Instance.Find(heldIds[i]) : null;
            int span = item != null ? Mathf.Min(ItemCatalog.SlotsOf(item.Kind), ItemCatalog.Slots - cursor) : 1;
            string text = (i + 1) + "\n" + (item != null ? ItemCatalog.Describe(item.Kind, item.Id) : "?");
            Color previous = GUI.color;
            if (activeSlot.Value < Fists && i == ActiveSlot)
            {
                GUI.color = new Color(1f, 0.85f, 0.3f);
            }

            GUI.Box(new Rect(left + cursor * (slotWidth + 6f), top, slotWidth * span + 6f * (span - 1), slotHeight), text, slotStyle);
            GUI.color = previous;
            cursor += span;
        }

        for (; cursor < ItemCatalog.Slots; cursor++)
        {
            GUI.Box(new Rect(left + cursor * (slotWidth + 6f), top, slotWidth, slotHeight), string.Empty, slotStyle);
        }

        string handText = EmptyHanded ? "0\nEmpty hands" : FistsOut || heldIds.Count == 0 ? "Weapon out" : string.Empty;
        if (!string.IsNullOrEmpty(handText))
        {
            Color before = GUI.color;
            GUI.color = new Color(1f, 0.85f, 0.3f);
            GUI.Box(new Rect(left - slotWidth - 6f, top, slotWidth, slotHeight), handText, slotStyle);
            GUI.color = before;
        }
    }
}
