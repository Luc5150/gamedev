using Unity.Netcode;
using UnityEngine;

public class RunDirector : NetworkBehaviour
{
    private readonly NetworkVariable<int> activeSeed = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> runsCompleted = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> runLevel = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> levelsInRun = new NetworkVariable<int>(5);
    private readonly NetworkVariable<int> bankedScore = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> vips = new NetworkVariable<int>(0);
    private int appliedSeed;
    private int eventLevel;
    private int eventKind;
    private string banner;
    private float bannerTimer;
    private GUIStyle hudStyle;
    private GUIStyle bannerStyle;

    public static RunDirector Instance { get; private set; }

    public bool RunInProgress => activeSeed.Value != 0;
    public int RunsCompleted => runsCompleted.Value;
    public int Level => runLevel.Value;
    public int LevelsInRun => levelsInRun.Value;
    public int BankedScore => bankedScore.Value;
    public int Vips => vips.Value;
    public bool MidRun => runLevel.Value > 0;
    public static int LevelFromSeed(int seed) => Mathf.Clamp((seed >> 7) & 15, 1, 15);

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

        if (runLevel.Value <= 0)
        {
            levelsInRun.Value = Mathf.Clamp(DevSettings.LevelsPerRun, 1, 10);
            bankedScore.Value = 0;
            vips.Value = 0;
            runLevel.Value = 1;
            PickRunEvent();
        }

        int level = runLevel.Value;
        int seed = NewSeed(level, EventFor(level));
        Debug.Log("Run " + (RunCounter.Completed + 1) + ", level " + level + " of " + levelsInRun.Value + " started with layout seed " + seed + ".");
        activeSeed.Value = seed;
        BannerRpc("LEVEL " + level + " OF " + levelsInRun.Value);
    }

    private static int NewSeed(int level, int trainEvent)
    {
        int turrets = Mathf.Clamp(DevSettings.Turrets + (DevSettings.Turrets > 0 ? (level - 1) / 2 : 0), 0, 31);
        return (Random.Range(1, int.MaxValue >> 13) << 13) | ((trainEvent & 3) << 11) | (Mathf.Min(level, 15) << 7) | (DevSettings.LowGravityMode << 5) | turrets;
    }

    private void PickRunEvent()
    {
        eventLevel = Random.value < 0.8f ? Random.Range(1, levelsInRun.Value + 1) : 0;
        eventKind = Random.Range(1, 4);
    }

    private int EventFor(int level)
    {
        int mode = DevSettings.TrainEventMode;
        if (mode >= 1 && mode <= 3)
        {
            return mode;
        }

        if (mode == 4)
        {
            return 0;
        }

        return level == eventLevel ? eventKind : 0;
    }

    private void SendAwards()
    {
        string text = PlayerStats.ServerBuildAwards();
        PlayerStats.ServerResetAll();
        if (!string.IsNullOrEmpty(text))
        {
            AwardsRpc(text);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void AwardsRpc(string text)
    {
        LevelAwards.Show(text);
    }

    public void ShowBanner(string text)
    {
        banner = text;
        bannerTimer = 7f;
    }

    public void ServerPlunge(int boardedThisLevel)
    {
        if (!IsServer || !RunInProgress)
        {
            return;
        }

        SendAwards();

        vips.Value += Mathf.Max(0, boardedThisLevel);
        if (runLevel.Value >= levelsInRun.Value)
        {
            EndRun(true);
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

        int levelScore = MissionState.Instance != null ? MissionState.Instance.Score : 0;
        bankedScore.Value += levelScore;
        if (MissionState.Instance != null)
        {
            MissionState.Instance.ResetForNewRun();
        }

        foreach (PlayerHealth player in PlayerHealth.All)
        {
            player.ReviveFull();
        }

        runLevel.Value++;
        int seed = NewSeed(runLevel.Value, EventFor(runLevel.Value));
        Debug.Log("Moved on to level " + runLevel.Value + " of " + levelsInRun.Value + " with layout seed " + seed + ".");
        activeSeed.Value = seed;
        BannerRpc("NEXT STATION!  LEVEL " + runLevel.Value + " OF " + levelsInRun.Value + "   VIPs aboard: " + vips.Value + "   Run score " + bankedScore.Value);
    }

    public void EndRun(bool completed)
    {
        if (!IsServer || !RunInProgress)
        {
            return;
        }

        SendAwards();

        HazardNet.CountLevelPlayed();
        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            PlayerCarry carry = motor != null ? motor.GetComponent<PlayerCarry>() : null;
            if (carry != null && carry.IsTethered)
            {
                carry.ServerRelease(Vector3.zero, false);
            }
        }

        int levelScore = MissionState.Instance != null ? MissionState.Instance.Score : 0;
        int finalScore = bankedScore.Value + levelScore;
        if (completed && runLevel.Value < levelsInRun.Value)
        {
            bankedScore.Value = finalScore;
            Debug.Log("Level " + runLevel.Value + " cleared. Run score so far: " + finalScore + ".");
            BannerRpc("LEVEL " + runLevel.Value + " CLEARED!  Run score " + finalScore + ".  Launch when ready for level " + (runLevel.Value + 1) + ".");
            runLevel.Value++;
        }
        else if (completed)
        {
            BannerRpc("RUN COMPLETE!  All " + levelsInRun.Value + " levels.  Final score " + finalScore + ".");
            runLevel.Value = 0;
            vips.Value = 0;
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
            BannerRpc("RUN OVER.  Everyone went down on level " + runLevel.Value + ".  Final score " + finalScore + " (half goes to the shop).");
            runLevel.Value = 0;
            vips.Value = 0;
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

    public void AbandonRun()
    {
        if (!IsServer || RunInProgress || runLevel.Value <= 0)
        {
            return;
        }

        if (ShopNet.Instance != null)
        {
            ShopNet.Instance.ServerRunEnded(false, bankedScore.Value, RunCounter.Completed);
        }

        BannerRpc("Run abandoned. Banked score " + bankedScore.Value + " (half goes to the shop).");
        runLevel.Value = 0;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestReturnToHubRpc()
    {
        ServerReturnToHub(true);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestResetRunRpc()
    {
        if (!IsServer)
        {
            return;
        }

        ServerReturnToHub(false);
        runLevel.Value = 0;
        bankedScore.Value = 0;
        vips.Value = 0;
        BannerRpc("Run reset. The next launch starts a fresh run at level 1.");
    }

    private void ServerReturnToHub(bool announce)
    {
        if (!IsServer || !RunInProgress)
        {
            return;
        }

        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            PlayerCarry carry = motor != null ? motor.GetComponent<PlayerCarry>() : null;
            if (carry != null && carry.IsTethered)
            {
                carry.ServerRelease(Vector3.zero, false);
            }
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
        if (announce)
        {
            BannerRpc("Back at the ship. Level " + runLevel.Value + " is still next; launch when ready.");
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestAbandonRpc()
    {
        AbandonRun();
    }

    [Rpc(SendTo.Everyone)]
    private void BannerRpc(string text)
    {
        banner = text;
        bannerTimer = 7f;
    }

    private void Update()
    {
        if (bannerTimer > 0f)
        {
            bannerTimer -= Time.deltaTime;
        }
    }

    private void OnGUI()
    {
        if (!IsSpawned)
        {
            return;
        }

        hudStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
        bannerStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        hudStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);
        bannerStyle.normal.textColor = Color.white;
        if (runLevel.Value > 0)
        {
            string text = (RunInProgress ? "LEVEL " : "NEXT: LEVEL ") + runLevel.Value + " / " + levelsInRun.Value;
            GUI.Label(new Rect(Screen.width - 420f, 12f, 410f, 26f), text, hudStyle);
        }

        if (bannerTimer > 0f && !string.IsNullOrEmpty(banner))
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(bannerTimer));
            GUI.Label(new Rect(0f, Screen.height * 0.22f, Screen.width, 40f), banner, bannerStyle);
            GUI.color = old;
        }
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
        LevelAwards.Hide();
        if (banner == null || !banner.StartsWith("LEVEL " + runLevel.Value + " OF "))
        {
            bannerTimer = 0f;
        }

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
