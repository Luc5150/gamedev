using UnityEngine;

public static class DevSettings
{
    public const float DefaultWalkSpeed = 6.5f;
    public const float DefaultSprintMultiplier = 1.5f;
    public const float DefaultGroundAcceleration = 90f;
    public const float DefaultGroundDeceleration = 160f;
    public const int DefaultRedEnemies = 10;
    public const int DefaultSlimes = 2;
    public const int DefaultStalkers = 1;
    public const int DefaultTurrets = 5;
    public const float DefaultCaveBrightness = 1f;

    public static float WalkSpeed
    {
        get => PlayerPrefs.GetFloat("Dev_WalkSpeed", DefaultWalkSpeed);
        set => PlayerPrefs.SetFloat("Dev_WalkSpeed", Mathf.Clamp(value, 2f, 16f));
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

    public static int Turrets
    {
        get => PlayerPrefs.GetInt("Dev_Turrets", DefaultTurrets);
        set => PlayerPrefs.SetInt("Dev_Turrets", Mathf.Clamp(value, 0, 20));
    }

    public static float CaveBrightness
    {
        get => PlayerPrefs.GetFloat("Dev_CaveBrightness", DefaultCaveBrightness);
        set => PlayerPrefs.SetFloat("Dev_CaveBrightness", Mathf.Clamp(value, 0.2f, 3f));
    }

    public static void ResetToDefaults()
    {
        WalkSpeed = DefaultWalkSpeed;
        SprintMultiplier = DefaultSprintMultiplier;
        GroundAcceleration = DefaultGroundAcceleration;
        GroundDeceleration = DefaultGroundDeceleration;
        RedEnemies = DefaultRedEnemies;
        Slimes = DefaultSlimes;
        Stalkers = DefaultStalkers;
        Turrets = DefaultTurrets;
        CaveBrightness = DefaultCaveBrightness;
        PlayerPrefs.Save();
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }
}
