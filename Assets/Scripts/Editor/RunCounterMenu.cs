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
}
