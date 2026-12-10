using UnityEngine;

public static class DevSettings
{
    public const float DefaultWalkSpeed = 6.5f;
    public const float DefaultSprintMultiplier = 1.5f;

    private const string WalkKey = "Dev_WalkSpeed";
    private const string SprintKey = "Dev_SprintMultiplier";

    private static bool loaded;
    private static float walkSpeed;
    private static float sprintMultiplier;

    public static float WalkSpeed
    {
        get
        {
            Load();
            return walkSpeed;
        }
        set
        {
            Load();
            walkSpeed = Mathf.Clamp(value, 2f, 16f);
            PlayerPrefs.SetFloat(WalkKey, walkSpeed);
        }
    }

    public static float SprintMultiplier
    {
        get
        {
            Load();
            return sprintMultiplier;
        }
        set
        {
            Load();
            sprintMultiplier = Mathf.Clamp(value, 1f, 3f);
            PlayerPrefs.SetFloat(SprintKey, sprintMultiplier);
        }
    }

    public static void ResetToDefaults()
    {
        WalkSpeed = DefaultWalkSpeed;
        SprintMultiplier = DefaultSprintMultiplier;
        PlayerPrefs.Save();
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    private static void Load()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        walkSpeed = PlayerPrefs.GetFloat(WalkKey, DefaultWalkSpeed);
        sprintMultiplier = PlayerPrefs.GetFloat(SprintKey, DefaultSprintMultiplier);
    }
}
