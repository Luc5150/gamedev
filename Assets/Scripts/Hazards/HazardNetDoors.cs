using Unity.Netcode;
using UnityEngine;

public partial class HazardNet
{
    private readonly NetworkVariable<int> caveDoorsOpen = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> caveDoorsSide = new NetworkVariable<int>(0);
    private bool doorListening;

    public int DoorOpenMask => caveDoorsOpen.Value;
    public int DoorSideMask => caveDoorsSide.Value;

    private void ListenForDoors()
    {
        if (doorListening)
        {
            return;
        }

        doorListening = true;
        caveDoorsOpen.OnValueChanged += OnDoorsChanged;
        caveDoorsSide.OnValueChanged += OnDoorsChanged;
        CaveDoor.ApplyState(caveDoorsOpen.Value, caveDoorsSide.Value, true);
    }

    private void StopListeningForDoors()
    {
        if (!doorListening)
        {
            return;
        }

        doorListening = false;
        caveDoorsOpen.OnValueChanged -= OnDoorsChanged;
        caveDoorsSide.OnValueChanged -= OnDoorsChanged;
    }

    private void OnDoorsChanged(int previous, int current)
    {
        CaveDoor.ApplyState(caveDoorsOpen.Value, caveDoorsSide.Value, false);
    }

    private void ResetCaveDoors()
    {
        if (IsSpawned && IsServer)
        {
            caveDoorsOpen.Value = 0;
            caveDoorsSide.Value = 0;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestCaveDoorRpc(int index, bool open, bool positiveSide, bool slam, RpcParams rpcParams = default)
    {
        if (index < 0 || index >= CaveDoor.MaxDoors || index >= CaveDoor.All.Count)
        {
            return;
        }

        ServerSetCaveDoor(index, open, positiveSide, slam);
    }

    public void ServerSetCaveDoor(int index, bool open, bool positiveSide, bool slam)
    {
        if (!IsServer || index < 0 || index >= CaveDoor.MaxDoors)
        {
            return;
        }

        int bit = 1 << index;
        bool wasOpen = (caveDoorsOpen.Value & bit) != 0;
        if (wasOpen == open)
        {
            return;
        }

        int side = positiveSide ? caveDoorsSide.Value | bit : caveDoorsSide.Value & ~bit;
        if (open)
        {
            caveDoorsSide.Value = side;
        }

        caveDoorsOpen.Value = open ? caveDoorsOpen.Value | bit : caveDoorsOpen.Value & ~bit;
        foreach (CaveDoor door in CaveDoor.All)
        {
            if (door != null && door.Index == index)
            {
                Stealth.MakeNoise(door.transform.position + Vector3.up, slam ? 14f : 6f);
                if (slam)
                {
                    DoorSlamRpc(door.transform.position + Vector3.up * 1.5f);
                }

                break;
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void DoorSlamRpc(Vector3 at)
    {
        SynthSounds.PlayAt("crack", at, 0.7f, 0.8f, 35f);
    }
}
