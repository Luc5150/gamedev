using UnityEngine;

public static class DevScreen
{
    private static int summonKind;

    public static void DrawControls()
    {
        GUILayout.Label("DEV SETTINGS");
        GUILayout.Label("PLAYER (this PC, applies right away)");
        float walk = DevSettings.WalkSpeed;
        GUILayout.Label("Walk speed: " + walk.ToString("0.0"));
        float newWalk = Mathf.Round(GUILayout.HorizontalSlider(walk, 2f, 16f) * 10f) / 10f;
        if (!Mathf.Approximately(newWalk, walk))
        {
            DevSettings.WalkSpeed = newWalk;
        }

        float sprint = DevSettings.SprintMultiplier;
        GUILayout.Label("Sprint multiplier: x" + sprint.ToString("0.00") + "   (sprint speed " + (DevSettings.WalkSpeed * sprint).ToString("0.0") + ")");
        float newSprint = Mathf.Round(GUILayout.HorizontalSlider(sprint, 1f, 3f) * 20f) / 20f;
        if (!Mathf.Approximately(newSprint, sprint))
        {
            DevSettings.SprintMultiplier = newSprint;
        }

        float accel = DevSettings.GroundAcceleration;
        GUILayout.Label("Grip when speeding up: " + Mathf.RoundToInt(accel));
        float newAccel = Mathf.Round(GUILayout.HorizontalSlider(accel, 10f, 300f));
        if (!Mathf.Approximately(newAccel, accel))
        {
            DevSettings.GroundAcceleration = newAccel;
        }

        float decel = DevSettings.GroundDeceleration;
        GUILayout.Label("Grip when stopping or turning: " + Mathf.RoundToInt(decel));
        float newDecel = Mathf.Round(GUILayout.HorizontalSlider(decel, 10f, 400f));
        if (!Mathf.Approximately(newDecel, decel))
        {
            DevSettings.GroundDeceleration = newDecel;
        }

        float cave = DevSettings.CaveBrightness;
        GUILayout.Label("Cave brightness: x" + cave.ToString("0.0"));
        float newCave = Mathf.Round(GUILayout.HorizontalSlider(cave, 0.2f, 3f) * 10f) / 10f;
        if (!Mathf.Approximately(newCave, cave))
        {
            DevSettings.CaveBrightness = newCave;
        }

        TrainSettings.DrawControls();
        GUILayout.Space(10f);

        PlayerNetwork local = PlayerNetwork.Local;
        PlayerHealth localHealth = local != null ? local.GetComponent<PlayerHealth>() : null;
        if (localHealth != null && GUILayout.Button(localHealth.IsGhost ? "Free cam: ON (click or press N to stop)" : "Free cam: OFF (click or press N to fly)"))
        {
            local.ToggleFreeCam();
        }

        if (GUILayout.Button(DevSettings.HideRoof ? "Cave roof: HIDDEN (click to show)" : "Cave roof: shown (click to hide for an aerial view)"))
        {
            DevSettings.HideRoof = !DevSettings.HideRoof;
        }

        if (HazardNet.Instance != null && GUILayout.Button("Trigger a spider attack on me (during a run)"))
        {
            HazardNet.Instance.DevSpiderAttackRpc();
        }

        DevSettings.LevelsPerRun = Mathf.Max(1, CountSlider("Levels per run (host, next run)", DevSettings.LevelsPerRun, 10));
        if (RunDirector.Instance != null && RunDirector.Instance.MidRun && !RunDirector.Instance.RunInProgress && GUILayout.Button("Abandon this run (between levels)"))
        {
            RunDirector.Instance.RequestAbandonRpc();
        }

        if (GUILayout.Button("Spawn a rivet gun 9 m in front of me (during a run)") && HazardNet.Instance != null)
        {
            HazardNet.Instance.DevRivetGunRpc();
        }

        if (GUILayout.Button("Summon a " + (MonsterKind)summonKind + " 10 m in front of me (during a run)") && HazardNet.Instance != null)
        {
            HazardNet.Instance.DevSummonRpc((byte)summonKind);
        }

        if (GUILayout.Button("Next monster to summon"))
        {
            summonKind = (summonKind + 1) % ((int)MonsterKind.Brute + 1);
        }

        if (GUILayout.Button("Make the stalker strike me (during a run)") && HazardNet.Instance != null)
        {
            HazardNet.Instance.DevStalkerStrikeRpc();
        }

        if (GUILayout.Button(DevSettings.SpaceRespawn ? "Dev respawn: ON (when down, press Space to respawn)" : "Dev respawn: OFF (click to turn on)"))
        {
            DevSettings.SpaceRespawn = !DevSettings.SpaceRespawn;
        }

        if (GUILayout.Button(DevSettings.InfiniteCredits ? "Infinite shop credits: ON (host)" : "Infinite shop credits: OFF (host)"))
        {
            DevSettings.InfiniteCredits = !DevSettings.InfiniteCredits;
        }

        string[] eventNames = { "Train event: random (at most one per run)", "Train event: boulder every level", "Train event: lost part every level", "Train event: ravine bridge every level", "Train event: never" };
        if (GUILayout.Button(eventNames[DevSettings.TrainEventMode] + " (host, next level)"))
        {
            DevSettings.TrainEventMode = (DevSettings.TrainEventMode + 1) % eventNames.Length;
        }

        string[] driveNames = { "Train: handcar until " + TeamTrain.LocoPartsNeeded + " parts, then locomotive", "Train: always the pump handcar", "Train: always the locomotive" };
        if (GUILayout.Button(driveNames[DevSettings.TrainDriveMode] + " (host, next level)"))
        {
            DevSettings.TrainDriveMode = (DevSettings.TrainDriveMode + 1) % driveNames.Length;
        }

        if (ShopNet.Instance != null)
        {
            GUILayout.Label("Locomotive parts: " + ShopNet.Instance.LocoParts + " / " + TeamTrain.LocoPartsNeeded);
            if (GUILayout.Button("Give one locomotive part (host)"))
            {
                ShopNet.Instance.DevSetLocoPartsRpc(ShopNet.Instance.LocoParts + 1);
            }

            if (GUILayout.Button("Reset locomotive parts to 0 (host)"))
            {
                ShopNet.Instance.DevSetLocoPartsRpc(0);
            }
        }

        if (GUILayout.Button("Run collision audit (train path + stuck loot, this level)"))
        {
            CollisionAudit.Run();
        }

        if (CollisionAudit.LastSummary.Length > 0)
        {
            GUILayout.Label(CollisionAudit.LastSummary);
        }

        string[] lowGravityNames = { "Low-gravity cave: random (1 in 3 levels)", "Low-gravity cave: every level", "Low-gravity cave: never" };
        if (GameFeatures.GravityFeatures && GUILayout.Button(lowGravityNames[DevSettings.LowGravityMode] + " (host, next level)"))
        {
            DevSettings.LowGravityMode = (DevSettings.LowGravityMode + 1) % 3;
        }

        GUILayout.Space(10f);
        GUILayout.Label("MECH PHYSICS");
        DevSettings.KnockdownSeconds = FloatSlider("Seconds lying down after a knockdown (Space gets up sooner)", DevSettings.KnockdownSeconds, 0.4f, 5f, 0.1f);
        DevSettings.RamKnockdownSpeed = FloatSlider("Ram speed that tips a teammate over (0 = never)", DevSettings.RamKnockdownSpeed, 0f, 30f, 0.5f);
        DevSettings.FallKnockdownSpeed = FloatSlider("Landing speed that tips you over, no damage (0 = never)", DevSettings.FallKnockdownSpeed, 0f, 60f, 1f);
        DevSettings.EnemyShove = FloatSlider("How hard monster hits shove you (host)", DevSettings.EnemyShove, 0f, 25f, 0.5f);
        DevSettings.ArmHitsToBreak = CountSlider("Hits on one side to knock an arm off (host, 0 = never)", DevSettings.ArmHitsToBreak, 10);

        GUILayout.Space(10f);
        GUILayout.Label("MONSTERS (host's values, next level)");
        GUILayout.Label("Monster budget: " + DevSettings.MonsterBudgetPercent + "%   (level 1 about " + MonsterBudget.CountHint(1) + " monsters, level 5 about " + MonsterBudget.CountHint(5) + ")");
        DevSettings.MonsterBudgetPercent = Mathf.RoundToInt(GUILayout.HorizontalSlider(DevSettings.MonsterBudgetPercent, 0f, 300f) / 10f) * 10;
        if (MonsterBudget.Instance != null && MonsterBudget.Instance.Planned > 0)
        {
            GUILayout.Label("This level: " + MonsterBudget.Instance.Woken + " of " + MonsterBudget.Instance.Planned + " monsters awake, next in " + Mathf.CeilToInt(MonsterBudget.Instance.NextIn) + " s");
        }

        GUILayout.Label("Most of each type the budget may pick:");
        DevSettings.RedEnemies = CountSlider("Red chasers", DevSettings.RedEnemies, 10);
        DevSettings.Slimes = CountSlider("Slimes", DevSettings.Slimes, 10);
        DevSettings.Stalkers = CountSlider("Stalkers", DevSettings.Stalkers, 10);
        DevSettings.Brutes = CountSlider("Brutes (big club)", DevSettings.Brutes, 10);
        DevSettings.Spiders = CountSlider("Kidnapper spiders", DevSettings.Spiders, 6);
        DevSettings.Meatballs = CountSlider("Meatballs", DevSettings.Meatballs, 10);
        DevSettings.Turrets = CountSlider("Rivet guns (not in the budget)", DevSettings.Turrets, 20);
        DevSettings.Grabbers = CountSlider("Ceiling grabbers over the track", DevSettings.Grabbers, 6);
        int mystery = HazardNet.MysteryMode;
        string[] modes = { "Auto (nice for your first 2 levels / 30 min)", "Always nice", "Can explode" };
        GUILayout.Label("Mystery mines: " + modes[Mathf.Clamp(mystery, 0, 2)] + "   (levels played " + HazardNet.LevelsPlayed + ", " + Mathf.FloorToInt(HazardNet.PlaytimeSeconds / 60f) + " min)");
        if (GUILayout.Button("Change mystery mine mode"))
        {
            HazardNet.MysteryMode = (mystery + 1) % 3;
        }
        if (GameFeatures.ElementalTools)
        {
            ToolSettings.DrawControls();
        }

        GUILayout.Space(10f);
        if (GUILayout.Button("Reset to defaults"))
        {
            ToolSettings.ResetToDefaults();
            TrainSettings.ResetToDefaults();
            DevSettings.ResetToDefaults();
        }

        GUILayout.Label("Saved on this PC.");
    }


    private static float FloatSlider(string label, float value, float min, float max, float step)
    {
        GUILayout.Label(label + ": " + value.ToString(step < 1f ? "0.0" : "0"));
        float result = Mathf.Round(GUILayout.HorizontalSlider(value, min, max) / step) * step;
        return Mathf.Approximately(result, value) ? value : result;
    }

    private static int CountSlider(string label, int value, int max)
    {
        GUILayout.Label(label + ": " + value);
        return Mathf.RoundToInt(GUILayout.HorizontalSlider(value, 0f, max));
    }
}
