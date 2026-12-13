using UnityEngine;

public static class DevSettings
{
    public const float DefaultWalkSpeed = 5.2f;
    public const int DefaultMonsterBudgetPercent = 100;
    public const float DefaultSprintMultiplier = 1.5f;
    public const float DefaultGroundAcceleration = 90f;
    public const float DefaultGroundDeceleration = 160f;
    public const int DefaultRedEnemies = 10;
    public const int DefaultSlimes = 2;
    public const int DefaultStalkers = 1;
    public const int DefaultTurrets = 5;
    public const int DefaultBrutes = 2;
    public const int DefaultSpiders = 1;
    public const int DefaultMeatballs = 2;
    public const int DefaultGrabbers = 2;
    public const float DefaultEnemyShove = 7f;
    public const float DefaultKnockdownSeconds = 1.4f;
    public const float DefaultRamKnockdownSpeed = 9f;
    public const float DefaultFallKnockdownSpeed = 24f;
    public const int DefaultArmHitsToBreak = 2;
    public const float DefaultCaveBrightness = 1f;

    public static float WalkSpeed
    {
        get => PlayerPrefs.GetFloat("Dev_WalkSpeedPace", DefaultWalkSpeed);
        set => PlayerPrefs.SetFloat("Dev_WalkSpeedPace", Mathf.Clamp(value, 2f, 16f));
    }

    public static float SprintMultiplier
    {
        get => PlayerPrefs.GetFloat("Dev_SprintMultiplier", DefaultSprintMultiplier);
        set => PlayerPrefs.SetFloat("Dev_SprintMultiplier", Mathf.Clamp(value, 1f, 3f));
    }

    public static float GroundAcceleration
    {
        get => PlayerPrefs.GetFloat("Dev_GroundAcceleration", DefaultGroundAcceleration);
        set => PlayerPrefs.SetFloat("Dev_GroundAcceleration", Mathf.Clamp(value, 10f, 300f));
    }

    public static float GroundDeceleration
    {
        get => PlayerPrefs.GetFloat("Dev_GroundDeceleration", DefaultGroundDeceleration);
        set => PlayerPrefs.SetFloat("Dev_GroundDeceleration", Mathf.Clamp(value, 10f, 400f));
    }

    public static int RedEnemies
    {
        get => PlayerPrefs.GetInt("Dev_RedEnemies", DefaultRedEnemies);
        set => PlayerPrefs.SetInt("Dev_RedEnemies", Mathf.Clamp(value, 0, 40));
    }

    public static int Slimes
    {
        get => PlayerPrefs.GetInt("Dev_Slimes", DefaultSlimes);
        set => PlayerPrefs.SetInt("Dev_Slimes", Mathf.Clamp(value, 0, 10));
    }

    public static int Stalkers
    {
        get => PlayerPrefs.GetInt("Dev_Stalkers", DefaultStalkers);
        set => PlayerPrefs.SetInt("Dev_Stalkers", Mathf.Clamp(value, 0, 10));
    }

    public static int Brutes
    {
        get => PlayerPrefs.GetInt("Dev_Brutes", DefaultBrutes);
        set => PlayerPrefs.SetInt("Dev_Brutes", Mathf.Clamp(value, 0, 10));
    }

    public static int Spiders
    {
        get => PlayerPrefs.GetInt("Dev_Spiders", DefaultSpiders);
        set => PlayerPrefs.SetInt("Dev_Spiders", Mathf.Clamp(value, 0, 6));
    }

    public static int Meatballs
    {
        get => PlayerPrefs.GetInt("Dev_Meatballs", DefaultMeatballs);
        set => PlayerPrefs.SetInt("Dev_Meatballs", Mathf.Clamp(value, 0, 10));
    }

    public static int Grabbers
    {
        get => PlayerPrefs.GetInt("Dev_Grabbers", DefaultGrabbers);
        set => PlayerPrefs.SetInt("Dev_Grabbers", Mathf.Clamp(value, 0, 6));
    }

    public static int MonsterBudgetPercent
    {
        get => PlayerPrefs.GetInt("Dev_MonsterBudget", DefaultMonsterBudgetPercent);
        set => PlayerPrefs.SetInt("Dev_MonsterBudget", Mathf.Clamp(value, 0, 300));
    }

    public static float SprintSpeed => WalkSpeed * SprintMultiplier;

    public static int Turrets
    {
        get => PlayerPrefs.GetInt("Dev_Turrets", DefaultTurrets);
        set => PlayerPrefs.SetInt("Dev_Turrets", Mathf.Clamp(value, 0, 20));
    }

    public static float EnemyShove
    {
        get => PlayerPrefs.GetFloat("Dev_EnemyShove", DefaultEnemyShove);
        set => PlayerPrefs.SetFloat("Dev_EnemyShove", Mathf.Clamp(value, 0f, 25f));
    }

    public static float KnockdownSeconds
    {
        get => PlayerPrefs.GetFloat("Dev_KnockdownSeconds", DefaultKnockdownSeconds);
        set => PlayerPrefs.SetFloat("Dev_KnockdownSeconds", Mathf.Clamp(value, 0.4f, 5f));
    }

    public static float RamKnockdownSpeed
    {
        get => PlayerPrefs.GetFloat("Dev_RamKnockdownSpeed", DefaultRamKnockdownSpeed);
        set => PlayerPrefs.SetFloat("Dev_RamKnockdownSpeed", Mathf.Clamp(value, 0f, 30f));
    }

    public static float FallKnockdownSpeed
    {
        get => PlayerPrefs.GetFloat("Dev_FallKnockdownSpeed", DefaultFallKnockdownSpeed);
        set => PlayerPrefs.SetFloat("Dev_FallKnockdownSpeed", Mathf.Clamp(value, 0f, 60f));
    }

    public static int ArmHitsToBreak
    {
        get => PlayerPrefs.GetInt("Dev_ArmHitsToBreak", DefaultArmHitsToBreak);
        set => PlayerPrefs.SetInt("Dev_ArmHitsToBreak", Mathf.Clamp(value, 0, 10));
    }

    public static float CaveBrightness
    {
        get => PlayerPrefs.GetFloat("Dev_CaveBrightnessHaze", DefaultCaveBrightness);
        set => PlayerPrefs.SetFloat("Dev_CaveBrightnessHaze", Mathf.Clamp(value, 0.2f, 3f));
    }

    public static bool HideRoof { get; set; }

    public static bool InfiniteCredits
    {
        get => PlayerPrefs.GetInt("Dev_InfiniteCredits", 0) == 1;
        set => PlayerPrefs.SetInt("Dev_InfiniteCredits", value ? 1 : 0);
    }

    public static bool SpaceRespawn
    {
        get => PlayerPrefs.GetInt("Dev_SpaceRespawn", 1) == 1;
        set => PlayerPrefs.SetInt("Dev_SpaceRespawn", value ? 1 : 0);
    }

    public static int LevelsPerRun
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("Dev_LevelsPerRun", 5), 1, 10);
        set => PlayerPrefs.SetInt("Dev_LevelsPerRun", Mathf.Clamp(value, 1, 10));
    }

    public static int TrainEventMode
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("Dev_TrainEvent", 0), 0, 4);
        set => PlayerPrefs.SetInt("Dev_TrainEvent", Mathf.Clamp(value, 0, 4));
    }

    public static int TrainDriveMode
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("Dev_TrainDrive", 0), 0, 2);
        set => PlayerPrefs.SetInt("Dev_TrainDrive", Mathf.Clamp(value, 0, 2));
    }

    public static int LowGravityMode
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("Dev_LowGravity", 0), 0, 2);
        set => PlayerPrefs.SetInt("Dev_LowGravity", Mathf.Clamp(value, 0, 2));
    }

    public static void ResetToDefaults()
    {
        EnemyShove = DefaultEnemyShove;
        KnockdownSeconds = DefaultKnockdownSeconds;
        RamKnockdownSpeed = DefaultRamKnockdownSpeed;
        FallKnockdownSpeed = DefaultFallKnockdownSpeed;
        ArmHitsToBreak = DefaultArmHitsToBreak;
        WalkSpeed = DefaultWalkSpeed;
        SprintMultiplier = DefaultSprintMultiplier;
        GroundAcceleration = DefaultGroundAcceleration;
        GroundDeceleration = DefaultGroundDeceleration;
        RedEnemies = DefaultRedEnemies;
        Slimes = DefaultSlimes;
        Stalkers = DefaultStalkers;
        Turrets = DefaultTurrets;
        Brutes = DefaultBrutes;
        Spiders = DefaultSpiders;
        Meatballs = DefaultMeatballs;
        Grabbers = DefaultGrabbers;
        MonsterBudgetPercent = DefaultMonsterBudgetPercent;
        CaveBrightness = DefaultCaveBrightness;
        PlayerPrefs.Save();
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }
}
