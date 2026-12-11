using Unity.Netcode;
using UnityEngine;

public class RunDirector : NetworkBehaviour
{
    private readonly NetworkVariable<int> activeSeed = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> runsCompleted = new NetworkVariable<int>(0);
    private int appliedSeed;

    public static RunDirector Instance { get; private set; }

    public bool RunInProgress => activeSeed.Value != 0;
    public int RunsCompleted => runsCompleted.Value;

    public override void OnNetworkSpawn()
    {
        Instance = this;

        if (IsServer)
        {
            runsCompleted.Value = RunCounter.Completed;
        }

        activeSeed.OnValueChanged += OnSeedChanged;
        ApplySeed(activeSeed.Value);
    }

    public override void OnNetworkDespawn()
    {
        activeSeed.OnValueChanged -= OnSeedChanged;
        if (Instance == this)
        {
            Instance = null;
        }

        if (FacilityGenerator.Instance != null)
        {
            FacilityGenerator.Instance.ClearRun();
        }

        appliedSeed = 0;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestLaunchRpc()
    {
        if (RunInProgress)
        {
            return;
        }

        if (MissionState.Instance != null)
        {
            MissionState.Instance.ResetForNewRun();
        }

        int seed = (Random.Range(1, int.MaxValue >> 7) << 7) | (DevSettings.LowGravityMode << 5) | Mathf.Clamp(DevSettings.Turrets, 0, 31);
        Debug.Log("Run " + (RunCounter.Completed + 1) + " started with layout seed " + seed + ".");
        activeSeed.Value = seed;
    }

    public void EndRun(bool completed)
    {
        if (!IsServer || !RunInProgress)
        {
            return;
        }

        HazardNet.CountLevelPlayed();
        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            PlayerCarry carry = motor != null ? motor.GetComponent<PlayerCarry>() : null;
            if (carry != null && carry.IsTethered)
            {
                carry.ServerRelease(Vector3.zero, false);
            }
        }

        int finalScore = MissionState.Instance != null ? MissionState.Instance.Score : 0;
        if (completed)
        {
            RunCounter.AddCompletedRun();
            runsCompleted.Value = RunCounter.Completed;
            if (ShopNet.Instance != null)
            {
                ShopNet.Instance.ServerRunEnded(true, finalScore, RunCounter.Completed);
            }
            Debug.Log("Run complete! Runs completed so far: " + RunCounter.Completed + ". Back to the ship.");
        }
        else
        {
            if (ShopNet.Instance != null)
            {
                ShopNet.Instance.ServerRunEnded(false, finalScore, RunCounter.Completed);
            }

            Debug.Log("Everyone is down. Back to the ship.");
        }

        if (MissionState.Instance != null)
        {
            MissionState.Instance.ResetForNewRun();
        }

        foreach (PlayerHealth player in PlayerHealth.All)
        {
            player.ReviveFull();
            MechBody mech = player.GetComponent<MechBody>();
            if (mech != null)
            {
                mech.ServerRepair();
            }
        }

        activeSeed.Value = 0;
    }

    public void ReportSideItemCollected(int index, int points)
    {
        if (!IsServer)
        {
            return;
        }

        if (MissionState.Instance != null)
        {
            MissionState.Instance.AddScore(points);
        }

        SideItemCollectedRpc(index);
    }

    public void ReportTurretState(int index, int state, ulong targetId)
    {
        if (IsServer && IsSpawned)
        {
            TurretStateRpc(index, state, targetId);
        }
    }

    public void ReportTurretShot(int index, Vector3 position, Vector3 velocity)
    {
        if (IsServer && IsSpawned)
        {
            TurretShotRpc(index, position, velocity);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SideItemCollectedRpc(int index)
    {
        if (FacilityGenerator.Instance != null)
        {
            FacilityGenerator.Instance.RemoveSideItem(index);
        }
    }

    [Rpc(SendTo.NotServer)]
    private void TurretStateRpc(int index, int state, ulong targetId)
    {
        Turret turret = FacilityGenerator.Instance != null ? FacilityGenerator.Instance.GetTurret(index) : null;
        if (turret != null)
        {
            turret.ApplyRemoteState(state, targetId);
        }
    }

    [Rpc(SendTo.NotServer)]
    private void TurretShotRpc(int index, Vector3 position, Vector3 velocity)
    {
        Turret turret = FacilityGenerator.Instance != null ? FacilityGenerator.Instance.GetTurret(index) : null;
        if (turret != null)
        {
            turret.ApplyRemoteShot(position, velocity);
        }
    }

    private void OnSeedChanged(int previous, int current)
    {
        ApplySeed(current);
    }

    private void ApplySeed(int seed)
    {
        if (seed == appliedSeed)
        {
            return;
        }

        FacilityGenerator generator = FacilityGenerator.Instance;
        if (generator != null)
        {
            if (appliedSeed != 0)
            {
                generator.ClearRun();
            }

            if (seed != 0)
            {
                generator.Generate(seed, IsServer, seed & 31);
            }
        }

        appliedSeed = seed;
        Physics.SyncTransforms();

        if (PlayerNetwork.Local != null)
        {
            PlayerNetwork.Local.MoveToSpawn();
        }
    }
}
