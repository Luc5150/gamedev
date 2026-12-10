using UnityEngine;

public static class DevSettings
{
    public const float DefaultWalkSpeed = 6.5f;
    public const float DefaultSprintMultiplier = 1.5f;
    public const int DefaultRedEnemies = 10;
    public const int DefaultSlimes = 2;
    public const int DefaultStalkers = 1;
    public const int DefaultTurrets = 5;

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

    public static void ResetToDefaults()
    {
        WalkSpeed = DefaultWalkSpeed;
        SprintMultiplier = DefaultSprintMultiplier;
        RedEnemies = DefaultRedEnemies;
        Slimes = DefaultSlimes;
        Stalkers = DefaultStalkers;
        Turrets = DefaultTurrets;
        PlayerPrefs.Save();
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }
}
