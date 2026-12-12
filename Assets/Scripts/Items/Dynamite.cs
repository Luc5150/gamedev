using UnityEngine;

public static class Dynamite
{
    public const float FuseSeconds = 4f;
    public const float Radius = 6.5f;

    public static void ServerTick(ItemNet net, LootItem item)
    {
        if (item == null || item.Kind != ItemKind.Dynamite || !item.Active || item.ActiveTimer > 0f)
        {
            return;
        }

        Vector3 at = item.transform.position;
        PlayerStats stats = PlayerStats.For(item.LastHolderId);
        if (stats != null)
        {
            stats.Blasts++;
        }

        net.RemoveRpc(item.Id);
        if (HazardNet.Instance != null)
        {
            HazardNet.Instance.ServerDynamite(at);
        }
    }
}
