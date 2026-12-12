using Unity.Netcode;
using UnityEngine;

public partial class TrainNet
{
    private readonly NetworkVariable<bool> fastThrottle = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<int> eventStage = new NetworkVariable<int>(0);
    private readonly NetworkVariable<float> eventProgress = new NetworkVariable<float>(0f);

    private readonly NetworkVariable<int> departLeft = new NetworkVariable<int>(0);

    public bool FastThrottle => fastThrottle.Value;
    public int DepartLeft => departLeft.Value;

    public void ServerSetDepartLeft(int seconds)
    {
        if (IsServer && IsSpawned && departLeft.Value != seconds)
        {
            departLeft.Value = seconds;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void DepartNowRpc()
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ServerDepartSoon();
        }
    }
    public int EventStage => eventStage.Value;
    public float EventProgress => eventProgress.Value;

    public void ServerResetEvents()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        fastThrottle.Value = false;
        eventStage.Value = 0;
        eventProgress.Value = 0f;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void ThrottleRpc()
    {
        if (TeamTrain.Current != null)
        {
            fastThrottle.Value = !fastThrottle.Value;
        }
    }

    public void ServerSetEventStage(int stage)
    {
        if (IsServer && IsSpawned && eventStage.Value != stage)
        {
            eventStage.Value = stage;
        }
    }

    public void ServerSetEventProgress(float progress)
    {
        if (IsServer && IsSpawned && !Mathf.Approximately(eventProgress.Value, progress))
        {
            eventProgress.Value = progress;
        }
    }

    public void ServerSetRunning(bool value)
    {
        if (IsServer && IsSpawned && running.Value != value)
        {
            running.Value = value;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    public void PushBoulderRpc(RpcParams rpcParams = default)
    {
        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.ServerPush(rpcParams.Receive.SenderClientId);
        }
    }

    public void ServerCompany(string line)
    {
        if (IsServer && IsSpawned)
        {
            CompanyRpc(line);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void CompanyRpc(string line)
    {
        TeamTrain.ShowCompanyLine(line);
    }

    public void ServerCrashFx(Vector3 at, float strength)
    {
        if (IsServer && IsSpawned)
        {
            CrashFxRpc(at, strength);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void CrashFxRpc(Vector3 at, float strength)
    {
        TeamTrain.PlayCrash(at, strength);
    }
}
