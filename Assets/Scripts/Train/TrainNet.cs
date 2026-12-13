using Unity.Netcode;
using UnityEngine;

public partial class TrainNet : NetworkBehaviour
{
    private const float SnapshotInterval = 0.2f;

    private readonly NetworkVariable<bool> running = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<int> direction = new NetworkVariable<int>(1);
    private readonly NetworkVariable<float> topSpeed = new NetworkVariable<float>(TrainSettings.DefaultTopSpeed);
    private readonly NetworkVariable<float> acceleration = new NetworkVariable<float>(TrainSettings.DefaultAcceleration);

    private readonly NetworkVariable<int> route = new NetworkVariable<int>(0);
    private readonly NetworkVariable<bool> stationOpen = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<bool> netOn = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<int> boarded = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> doorsClosed = new NetworkVariable<int>(0);
    private readonly float[] doorTimers = new float[BlastDoor.MaxDoors];
    private const float DoorCloseSeconds = 25f;
    private float snapshotTimer;

    public int DoorsClosed => doorsClosed.Value;

    public static TrainNet Instance { get; private set; }

    public bool Running => running.Value;
    public int RouteIndex => route.Value;
    public bool StationOpen => stationOpen.Value;
    public bool NetOn => netOn.Value;
    public int BoardedMask => boarded.Value;
    public int Direction => direction.Value;
    public float TopSpeed => topSpeed.Value;
    public float Acceleration => acceleration.Value;

    public override void OnNetworkSpawn()
    {
        Instance = this;
    }

    private float hornServerCooldown;

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void HornRpc()
    {
        TeamTrain train = TeamTrain.Current;
        if (train == null || (TeamTrain.OwnedUpgrades & TeamTrain.UpgradeHorn) == 0 || Time.time < hornServerCooldown)
        {
            return;
        }

        hornServerCooldown = Time.time + 3f;
        train.ServerHorn();
        HornSoundRpc();
    }

    [Rpc(SendTo.Everyone)]
    private void HornSoundRpc()
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.PlayHorn();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (IsSpawned)
        {
            BlastDoor.ApplyMask(doorsClosed.Value);
        }

        if (!IsServer || !IsSpawned)
        {
            return;
        }

        int mask = doorsClosed.Value;
        for (int i = 0; i < doorTimers.Length; i++)
        {
            if ((mask & (1 << i)) == 0)
            {
                continue;
            }

            doorTimers[i] -= Time.deltaTime;
            if (doorTimers[i] <= 0f || TeamTrain.Current == null)
            {
                mask &= ~(1 << i);
            }
        }

        if (mask != doorsClosed.Value)
        {
            doorsClosed.Value = mask;
        }

        float wantedSpeed = TrainSettings.TopSpeed;
        if (!Mathf.Approximately(topSpeed.Value, wantedSpeed))
        {
            topSpeed.Value = wantedSpeed;
        }

        float wantedAcceleration = TrainSettings.Acceleration;
        if (!Mathf.Approximately(acceleration.Value, wantedAcceleration))
        {
            acceleration.Value = wantedAcceleration;
        }

        TeamTrain train = TeamTrain.Current;
        if (train == null)
        {
            return;
        }

        snapshotTimer -= Time.deltaTime;
        if (snapshotTimer <= 0f)
        {
            snapshotTimer = SnapshotInterval;
            SnapshotRpc(train.Position, train.Speed, NetworkManager.ServerTime.Time, train.Route);
        }
    }

    public void ServerResetForRun()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        running.Value = false;
        direction.Value = 1;
        route.Value = 0;
        stationOpen.Value = false;
        netOn.Value = false;
        boarded.Value = 0;
        ServerResetEvents();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void SwitchRouteRpc()
    {
        TeamTrain train = TeamTrain.Current;
        if (train == null || !train.CanSwitchRoute())
        {
            return;
        }

        route.Value = 1 - route.Value;
    }

    public void ServerSetRoute(int index)
    {
        if (IsServer && IsSpawned && route.Value != index)
        {
            route.Value = index;
        }
    }

    public void ServerBoard(int index)
    {
        if (!IsServer || !IsSpawned || index < 0 || index > 30)
        {
            return;
        }

        boarded.Value |= 1 << index;
    }

    public void ServerOpenStation(int mass, int earned)
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        stationOpen.Value = true;
        netOn.Value = false;
        SoldRpc(mass, earned);
    }

    public void ServerNetOn()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        netOn.Value = true;
    }

    [Rpc(SendTo.Everyone)]
    private void SoldRpc(int mass, int earned)
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ClearCargo();
            SynthSounds.PlayAt("coin", TeamTrain.Current.CargoCar.position, 1f, 0.8f, 60f);
        }

        if (RunDirector.Instance != null)
        {
            RunDirector.Instance.ShowBanner("STATION 2!  Sold " + mass + " kg of cargo for " + earned + ".  The station shop is open on the platform.");
        }
    }

    public void ServerRespawnPop(Vector3 at)
    {
        if (IsServer && IsSpawned)
        {
            PopRpc(at);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void PopRpc(Vector3 at)
    {
        SynthSounds.PlayAt("pop", at + Vector3.up, 1f, 0.8f, 40f);
        SynthSounds.PlayAt("sparkle", at + Vector3.up, 0.8f, 1f, 40f);
    }

    public void ServerArrived()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        running.Value = false;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void ToggleRpc()
    {
        TeamTrain train = TeamTrain.Current;
        if (train == null)
        {
            return;
        }

        if (train.IsHandcar && !running.Value)
        {
            train.ServerStopPump();
            return;
        }

        bool next = !running.Value;
        if (next && (train.AtEnd(direction.Value) || train.EventHoldsTrain()))
        {
            return;
        }

        running.Value = next;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void ToggleDoorRpc(int index)
    {
        if (index < 0 || index >= BlastDoor.MaxDoors || TeamTrain.Current == null)
        {
            return;
        }

        int bit = 1 << index;
        if ((doorsClosed.Value & bit) == 0)
        {
            doorTimers[index] = DoorCloseSeconds;
        }

        doorsClosed.Value ^= bit;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void FlipRpc()
    {
        TeamTrain train = TeamTrain.Current;
        if (train == null || running.Value || Mathf.Abs(train.Speed) > 0.05f)
        {
            return;
        }

        direction.Value = -direction.Value;
        train.ServerStopPump();
    }

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
    private void SnapshotRpc(float position, float speed, double sentAt, int routeIndex)
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ApplySnapshot(position, speed, (float)(NetworkManager.ServerTime.Time - sentAt), routeIndex);
        }
    }

    public void SendRider(ulong playerObjectId, int car, Vector3 local)
    {
        if (IsSpawned)
        {
            RiderRpc(playerObjectId, (sbyte)car, local);
        }
    }

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    private void RiderRpc(ulong playerObjectId, sbyte car, Vector3 local)
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ApplyRemoteRider(playerObjectId, car, local);
        }
    }
}
