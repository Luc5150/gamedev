using Unity.Netcode;

public class ElementalNet : NetworkBehaviour
{
    public static ElementalNet Instance { get; private set; }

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

    public void SendState(int index, int state)
    {
        if (IsServer && IsSpawned)
        {
            StateRpc(index, state);
        }
    }

    public void SendLootTaken(int index)
    {
        if (IsServer && IsSpawned)
        {
            LootTakenRpc(index);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void StateRpc(int index, int state)
    {
        ElementalPuzzles.ApplyState(index, state);
    }

    [Rpc(SendTo.Everyone)]
    private void LootTakenRpc(int index)
    {
        ElementalPuzzles.RemoveLoot(index);
    }
}
