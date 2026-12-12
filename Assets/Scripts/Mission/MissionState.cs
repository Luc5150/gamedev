using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class MissionState : NetworkBehaviour
{
    [SerializeField] private int pointsPerPart = 5;
    [SerializeField] private float resetDelay = 2f;
    [SerializeField] private int scoreToReturnToShip = 1;

    private readonly NetworkVariable<int> score = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> partsDelivered = new NetworkVariable<int>(0);
    private readonly NetworkVariable<bool> partCollected = new NetworkVariable<bool>(false);
    private bool resetting;

    public static MissionState Instance { get; private set; }

    public bool PartCollected => partCollected.Value;
    public int PartsDelivered => partsDelivered.Value;
    public int Score => score.Value;
    public int ScoreToFinishRun => scoreToReturnToShip;
    public bool RunGoalReached => Score >= scoreToReturnToShip;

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

    public void CollectPart()
    {
        if (!IsServer || partCollected.Value)
        {
            return;
        }

        partCollected.Value = true;
        if (HazardNet.Instance != null)
        {
            foreach (ShipPartPickup part in ShipPartPickup.All)
            {
                if (part != null)
                {
                    HazardNet.Instance.ServerPartGrabbed(part.transform.position);
                    break;
                }
            }
        }
        Debug.Log("Train part collected. Enemies are now faster! Bring it back to the flag.");
    }

    public void DropPart()
    {
        if (IsServer)
        {
            partCollected.Value = false;
        }
    }

    public bool DeliverPart()
    {
        if (!IsServer || !partCollected.Value)
        {
            return false;
        }

        partCollected.Value = false;
        partsDelivered.Value++;
        Debug.Log("Train part delivered! Total delivered: " + partsDelivered.Value + ". Enemies are back to normal speed.");
        AddScore(pointsPerPart);
        return true;
    }

    public void AddScore(int amount)
    {
        if (!IsServer || amount <= 0)
        {
            return;
        }

        score.Value += amount;
    }

    public bool SpendScore(int amount)
    {
        if (!IsServer || amount <= 0 || score.Value < amount)
        {
            return false;
        }

        score.Value -= amount;
        return true;
    }

    public void ResetForNewRun()
    {
        if (!IsServer)
        {
            return;
        }

        StopAllCoroutines();
        resetting = false;
        score.Value = 0;
        partsDelivered.Value = 0;
        partCollected.Value = false;
    }

    public void CompleteRun()
    {
        if (!IsServer || resetting || RunDirector.Instance == null)
        {
            return;
        }

        RunDirector.Instance.EndRun(true);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestReturnToShipRpc()
    {
        if (RunGoalReached && ReturnFlag.AnyPlayerAtAnyFlag())
        {
            CompleteRun();
        }
    }

    public void ReportPlayerDown()
    {
        if (!IsServer || resetting)
        {
            return;
        }

        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (!player.IsDown)
            {
                return;
            }
        }

        resetting = true;
        Debug.Log("Everyone is down. Going back to the ship in " + resetDelay + " seconds.");
        StartCoroutine(ResetAfterDelay());
    }

    private IEnumerator ResetAfterDelay()
    {
        yield return new WaitForSeconds(resetDelay);
        resetting = false;
        if (RunDirector.Instance != null)
        {
            RunDirector.Instance.EndRun(false);
        }
    }
}
