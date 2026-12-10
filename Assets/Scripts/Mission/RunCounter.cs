using UnityEngine;

public static class RunCounter
{
    private const string SaveKey = "RunsCompleted";

    public static int Completed => PlayerPrefs.GetInt(SaveKey, 0);

    public static void AddCompletedRun()
    {
        PlayerPrefs.SetInt(SaveKey, Completed + 1);
        PlayerPrefs.Save();
    }

    public static void ResetCount()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }
}
