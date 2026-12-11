using Unity.Netcode;
using UnityEngine;

public class TrainNet : NetworkBehaviour
{
    private const float SnapshotInterval = 0.2f;
    private const float OreInterval = 0.1f;

    private readonly NetworkVariable<bool> running = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<int> direction = new NetworkVariable<int>(1);
    private readonly NetworkVariable<float> topSpeed = new NetworkVariable<float>(TrainSettings.DefaultTopSpeed);
    private readonly NetworkVariable<float> acceleration = new NetworkVariable<float>(TrainSettings.DefaultAcceleration);

    private float snapshotTimer;
    private float oreTimer;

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

        oreTimer -= Time.deltaTime;
        if (oreTimer <= 0f)
        {
            oreTimer = OreInterval;
            for (int i = 0; i < train.OreCount; i++)
            {
                if (train.OreNeedsSync(i, out Vector3 position, out Quaternion rotation))
                {
                    OreRpc((byte)i, position, rotation);
                }
            }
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
        direction.Value = -direction.Value;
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
            direction.Value = -direction.Value;
        }

        running.Value = next;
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

    public void SendHold(int ore, Vector3 target)
    {
        if (IsSpawned)
        {
            HoldRpc((byte)ore, target);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    private void HoldRpc(byte ore, Vector3 target, RpcParams rpcParams = default)
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ServerHold(ore, rpcParams.Receive.SenderClientId, target);
        }
    }

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
    private void OreRpc(byte ore, Vector3 position, Quaternion rotation)
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ApplyOrePose(ore, position, rotation);
        }
    }

    public void SendStow(int ore, Vector3 localPosition, Quaternion localRotation)
    {
        if (IsServer && IsSpawned)
        {
            StowRpc((byte)ore, localPosition, localRotation);
        }
    }

    [Rpc(SendTo.NotServer)]
    private void StowRpc(byte ore, Vector3 localPosition, Quaternion localRotation)
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ApplyStow(ore, localPosition, localRotation);
        }
    }
}
