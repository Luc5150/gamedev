using UnityEditor;
using UnityEngine;

public static class RunCounterMenu
{
    [MenuItem("Tools/Reset Run Counter")]
    public static void ResetRunCounter()
    {
        RunCounter.ResetCount();
        Debug.Log("Run counter reset to 0.");
    }

    [MenuItem("Tools/Add One Completed Run (testing)")]
    public static void AddRun()
    {
        RunCounter.AddCompletedRun();
        Debug.Log("Runs completed is now " + RunCounter.Completed + ". Start hosting again to see the ship change.");
    }
}
