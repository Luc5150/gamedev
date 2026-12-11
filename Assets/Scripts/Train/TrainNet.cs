using Unity.Netcode;
using UnityEngine;

public class TrainNet : NetworkBehaviour
{
    private const float SnapshotInterval = 0.2f;

    private readonly NetworkVariable<bool> running = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<int> direction = new NetworkVariable<int>(1);
    private readonly NetworkVariable<float> topSpeed = new NetworkVariable<float>(TrainSettings.DefaultTopSpeed);
    private readonly NetworkVariable<float> acceleration = new NetworkVariable<float>(TrainSettings.DefaultAcceleration);

    private float snapshotTimer;

    public static TrainNet Instance { get; private set; }

    public bool Running => running.Value;
    public int Direction => direction.Value;
    public float TopSpeed => topSpeed.Value;
    public float Acceleration => acceleration.Value;

    public override void OnNetworkSpawn()
    {
        Instance = this;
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
        if (!IsServer || !IsSpawned)
        {
            return;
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
            SnapshotRpc(train.Position, train.Speed, NetworkManager.ServerTime.Time);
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

        bool next = !running.Value;
        if (next && train.AtEnd(direction.Value))
        {
            return;
        }

        running.Value = next;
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
    }

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
    private void SnapshotRpc(float position, float speed, double sentAt)
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ApplySnapshot(position, speed, (float)(NetworkManager.ServerTime.Time - sentAt));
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
