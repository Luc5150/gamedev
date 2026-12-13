using Unity.Netcode;
using UnityEngine;

public partial class TrainNet
{
    private readonly NetworkVariable<bool> handcar = new NetworkVariable<bool>(true);
    private readonly NetworkVariable<float> pumpSpeed = new NetworkVariable<float>(0f);
    private readonly NetworkVariable<int> pumpStrokes = new NetworkVariable<int>(0);

    public bool Handcar => handcar.Value;
    public float PumpSpeed => pumpSpeed.Value;
    public int PumpStrokes => pumpStrokes.Value;

    public void ServerSetHandcar(bool value)
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        handcar.Value = value;
        pumpSpeed.Value = 0f;
        pumpStrokes.Value = 0;
    }

    public void ServerSyncPump(float speed, int strokes)
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        if (pumpStrokes.Value != strokes)
        {
            pumpStrokes.Value = strokes;
        }

        if (Mathf.Abs(pumpSpeed.Value - speed) > 0.05f || (speed <= 0f && pumpSpeed.Value > 0f))
        {
            pumpSpeed.Value = speed;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void PumpRpc(int end, RpcParams rpcParams = default)
    {
        TeamTrain train = TeamTrain.Current;
        if (train == null)
        {
            return;
        }

        foreach (PlayerNetwork player in PlayerNetwork.All)
        {
            if (player != null && player.OwnerClientId == rpcParams.Receive.SenderClientId)
            {
                train.ServerPump(end, player.transform.position);
                return;
            }
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void BrakeRpc()
    {
        TeamTrain train = TeamTrain.Current;
        if (train != null)
        {
            train.ServerStopPump();
        }
    }
}
