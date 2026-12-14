using Unity.Netcode;
using UnityEngine;

public partial class ItemNet
{
    private const float SpotReach = 80f;

    public void RequestSpot(int id)
    {
        if (Net.IsActive && IsSpawned)
        {
            SpotRpc(id);
            return;
        }

        PlayerNetwork local = PlayerNetwork.Local;
        if (local != null)
        {
            ShowSpot(id, local);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SpotRpc(int id, RpcParams rpcParams = default)
    {
        ulong sender = rpcParams.Receive.SenderClientId;
        PlayerNetwork spotter = null;
        foreach (PlayerNetwork player in PlayerNetwork.All)
        {
            if (player != null && player.OwnerClientId == sender)
            {
                spotter = player;
                break;
            }
        }

        LootItem item = Find(id);
        if (spotter == null || item == null || item.IsHeld || item.Stowed)
        {
            return;
        }

        if (Vector3.Distance(item.transform.position, spotter.transform.position) > SpotReach)
        {
            return;
        }

        SpottedRpc(id, spotter.NetworkObjectId);
    }

    [Rpc(SendTo.Everyone)]
    private void SpottedRpc(int id, ulong spotterObjectId)
    {
        PlayerNetwork spotter = Net.FindSpawned<PlayerNetwork>(spotterObjectId);
        if (spotter != null)
        {
            ShowSpot(id, spotter);
        }
    }

    private void ShowSpot(int id, PlayerNetwork spotter)
    {
        LootItem item = Find(id);
        if (item == null)
        {
            return;
        }

        LootMarker.Show(item, PlayerNetwork.ColorFor(spotter.PlayerIndex));
        if (spotter.TryGetComponent(out EyePilot eye))
        {
            eye.Focus(item.transform, 2.5f);
        }
    }
}
