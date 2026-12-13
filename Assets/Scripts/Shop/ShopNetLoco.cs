using Unity.Netcode;
using UnityEngine;

public partial class ShopNet
{
    public const string LocoPartsKey = "Shop_LocoParts";

    private readonly NetworkVariable<int> locoParts = new NetworkVariable<int>(0);

    public int LocoParts => locoParts.Value;

    public int ServerAddLocoPart()
    {
        if (!IsServer || !IsSpawned)
        {
            return locoParts.Value;
        }

        if (locoParts.Value < TeamTrain.LocoPartsNeeded)
        {
            locoParts.Value += 1;
            Save();
        }

        return locoParts.Value;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void DevSetLocoPartsRpc(int parts)
    {
        locoParts.Value = Mathf.Clamp(parts, 0, TeamTrain.LocoPartsNeeded);
        Save();
    }
}
