using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

public static class TestBuildTools
{
    private const string BuildFolder = "Builds/Windows";
    private const string ExeName = "GameTest.exe";
    private const string FriendFolder = "Builds/Friend/SpaceGame";
    private const string FriendExeName = "SpaceGame.exe";
    private const string FriendZipName = "Builds/SpaceGame_ForFriend.zip";

    [MenuItem("Tools/Multiplayer Test/Build And Open Second Player")]
    public static void BuildAndRun()
    {
        if (BuildTo(ExePath()))
        {
            OpenSecondPlayer();
        }
    }

    [MenuItem("Tools/Multiplayer Test/Build Zip For Friend")]
    public static void BuildZipForFriend()
    {
        string projectFolder = Directory.GetParent(Application.dataPath).FullName;
        string folder = Path.Combine(projectFolder, FriendFolder);
        string zipPath = Path.Combine(projectFolder, FriendZipName);

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }

        if (!BuildTo(Path.Combine(folder, FriendExeName)))
        {
            return;
        }

        RemoveExtras(folder);

        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        ZipFile.CreateFromDirectory(folder, zipPath, System.IO.Compression.CompressionLevel.Optimal, true);
        string size = (new FileInfo(zipPath).Length / (1024f * 1024f)).ToString("0.0") + " MB";
        UnityEngine.Debug.Log("Zip for your friend is ready (" + size + "): " + zipPath);
        Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + zipPath + "\"") { UseShellExecute = true });
        EditorUtility.DisplayDialog("Build Zip For Friend", "Done! The zip is " + size + " and it is here:\n" + zipPath + "\n\nSend it to your friend. They unzip it and run SpaceGame.exe.", "OK");
    }

    public static void RemoveExtras(string folder)
    {
        foreach (string extra in Directory.GetDirectories(folder))
        {
            string name = Path.GetFileName(extra);
            if (name.Contains("DoNotShip") || name.Contains("DontShip") || name == "D3D12")
            {
                Directory.Delete(extra, true);
            }
        }
    }

    public static bool BuildTo(string exePath)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Multiplayer Test", "Stop Play mode first, then try again.", "OK");
            return false;
        }

        if (!File.Exists(ProceduralFacilityBuilder.ScenePath))
        {
            EditorUtility.DisplayDialog("Multiplayer Test", "Run Tools > Build Two Floor Facility first.", "OK");
            return false;
        }

        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.forceSingleInstance = false;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Medium);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ProceduralFacilityBuilder.ScenePath },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            EditorUtility.DisplayDialog("Multiplayer Test", "The build failed. Check the Console for red errors and send them to Claude.", "OK");
            return false;
        }

        return true;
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
