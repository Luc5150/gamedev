using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class TestBuildTools
{
    private const string BuildFolder = "Builds/Windows";
    private const string ExeName = "GameTest.exe";

    [MenuItem("Tools/Multiplayer Test/Build And Open Second Player")]
    public static void BuildAndRun()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Multiplayer Test", "Stop Play mode first, then try again.", "OK");
            return;
        }

        if (!File.Exists(ProceduralFacilityBuilder.ScenePath))
        {
            EditorUtility.DisplayDialog("Multiplayer Test", "Run Tools > Build Two Floor Facility first.", "OK");
            return;
        }

        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.forceSingleInstance = false;
        PlayerSettings.visibleInBackground = true;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ProceduralFacilityBuilder.ScenePath },
            locationPathName = ExePath(),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            EditorUtility.DisplayDialog("Multiplayer Test", "The test build failed. Check the Console for red errors and send them to Claude.", "OK");
            return;
        }

        OpenSecondPlayer();
    }

    [MenuItem("Tools/Multiplayer Test/Open Second Player Again")]
    public static void OpenSecondPlayer()
    {
        string path = ExePath();
        if (!File.Exists(path))
        {
            EditorUtility.DisplayDialog("Multiplayer Test", "There is no test build yet. Use Build And Open Second Player first.", "OK");
            return;
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path) });
    }

    private static string ExePath()
    {
        string projectFolder = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectFolder, BuildFolder, ExeName);
    }
}
