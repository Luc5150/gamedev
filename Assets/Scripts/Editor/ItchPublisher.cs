using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using UnityEditor;
using UnityEngine;

public class ItchPublisher : EditorWindow
{
    private const string PageKey = "ItchPageUrl";
    private const string ButlerUrl = "https://broth.itch.zone/butler/windows-amd64/LATEST/archive/default";
    private const string GameFolder = "Builds/Itch/SpaceGame";
    private const string ButlerFolder = "Builds/ItchTools";

    private string pageUrl;

    [MenuItem("Tools/Publish To Itch")]
    public static void Open()
    {
        ItchPublisher window = GetWindow<ItchPublisher>(true, "Publish To Itch");
        window.minSize = new Vector2(460f, 170f);
    }

    private void OnEnable()
    {
        pageUrl = EditorPrefs.GetString(PageKey, "https://squiimbus.itch.io/spacegame");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Your itch.io game page address", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Example: https://yourname.itch.io/space-game", EditorStyles.miniLabel);
        pageUrl = EditorGUILayout.TextField(pageUrl);
        GUILayout.Space(10f);
        if (GUILayout.Button("Build and upload", GUILayout.Height(36f)))
        {
            EditorPrefs.SetString(PageKey, pageUrl.Trim());
            Publish(pageUrl.Trim());
        }

        if (GUILayout.Button("Build and upload in the background (keep using Unity)", GUILayout.Height(30f)))
        {
            EditorPrefs.SetString(PageKey, pageUrl.Trim());
            PublishInBackground();
        }

        EditorGUILayout.HelpBox("A black window opens to upload the game. The first time, it opens your browser so you can allow it to use your itch.io account.", MessageType.Info);
    }

    [MenuItem("Tools/Publish To Itch (Background)")]
    public static void PublishInBackground()
    {
        string url = EditorPrefs.GetString(PageKey, "https://squiimbus.itch.io/spacegame");
        if (!TryParsePage(url, out string target))
        {
            Open();
            return;
        }

        string credentials = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "itch", "butler_creds");
        if (!File.Exists(credentials))
        {
            EditorUtility.DisplayDialog("Publish To Itch", "Do one normal upload first (Tools > Publish To Itch > Build and upload) so itch.io can sign you in. After that, background uploads work.", "OK");
            return;
        }

        string projectFolder = Directory.GetParent(Application.dataPath).FullName;
        string toolsFolder = Path.Combine(projectFolder, ButlerFolder);
        string butler = Path.Combine(toolsFolder, "butler.exe");
        if (!File.Exists(butler) && !DownloadButler(toolsFolder))
        {
            return;
        }

        string origin = GitTools.OriginUrl();
        if (string.IsNullOrEmpty(origin) || !GitTools.SaveQuietly())
        {
            return;
        }

        string buildProject = Path.Combine(Directory.GetParent(projectFolder).FullName, Path.GetFileName(projectFolder) + "-build");
        string output = Path.Combine(buildProject, GameFolder);
        string logFile = Path.Combine(projectFolder, "Builds", "itch_background_log.txt");
        string version = DateTime.Now.ToString("yyyy.MM.dd-HHmm");
        string unity = EditorApplication.applicationPath;

        StringBuilder lines = new StringBuilder();
        lines.AppendLine("@echo off");
        lines.AppendLine("echo Background itch upload started %date% %time%");
        lines.AppendLine("if not exist \"" + buildProject + "\\.git\" git clone \"" + origin + "\" \"" + buildProject + "\"");
        lines.AppendLine("cd /d \"" + buildProject + "\"");
        lines.AppendLine("git fetch origin main");
        lines.AppendLine("if errorlevel 1 goto fail");
        lines.AppendLine("git reset --hard origin/main");
        lines.AppendLine("if errorlevel 1 goto fail");
        lines.AppendLine("echo Building the game with a hidden copy of Unity. The first time this takes a while.");
        lines.AppendLine("\"" + unity + "\" -batchmode -quit -projectPath \"" + buildProject + "\" -executeMethod ItchPublisher.BatchBuild -itchOut \"" + output + "\" -logFile \"" + buildProject + "\\unity_build_log.txt\"");
        lines.AppendLine("if errorlevel 1 goto fail");
        lines.AppendLine("\"" + butler + "\" push \"" + output + "\" " + target + ":windows --userversion " + version);
        lines.AppendLine("if errorlevel 1 goto fail");
        lines.AppendLine("echo SUCCESS");
        lines.AppendLine("powershell -NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.MessageBox]::Show('Version " + version + " is on itch.io. Your friend will get it automatically.', 'Space Game upload done')\"");
        lines.AppendLine("exit /b 0");
        lines.AppendLine(":fail");
        lines.AppendLine("echo FAILED");
        lines.AppendLine("powershell -NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.MessageBox]::Show('The background upload failed. Send Claude the file Builds\\itch_background_log.txt', 'Space Game upload failed')\"");
        lines.AppendLine("exit /b 1");

        string script = Path.Combine(toolsFolder, "publish_background.bat");
        File.WriteAllText(script, lines.ToString(), Encoding.ASCII);
        Process.Start(new ProcessStartInfo("cmd.exe", "/c \"\"" + script + "\" > \"" + logFile + "\" 2>&1\"")
        {
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Minimized,
            WorkingDirectory = toolsFolder
        });

        EditorUtility.DisplayDialog("Publish To Itch", "The upload is running in the background. Keep working! Your PC may be a bit slower for a few minutes. A popup tells you when it is done.", "OK");
    }

    public static void BatchBuild()
    {
        string output = null;
        string[] arguments = Environment.GetCommandLineArgs();
        for (int i = 0; i < arguments.Length - 1; i++)
        {
            if (arguments[i] == "-itchOut")
            {
                output = arguments[i + 1];
            }
        }

        if (string.IsNullOrEmpty(output))
        {
            UnityEngine.Debug.LogError("BatchBuild needs -itchOut <folder>.");
            EditorApplication.Exit(1);
            return;
        }

        ProceduralFacilityBuilder.Build(false);
        if (Directory.Exists(output))
        {
            Directory.Delete(output, true);
        }

        bool built = TestBuildTools.BuildTo(Path.Combine(output, "SpaceGame.exe"));
        if (built)
        {
            TestBuildTools.RemoveExtras(output);
        }

        EditorApplication.Exit(built ? 0 : 1);
    }

    public static void PublishSaved()
    {
        Publish(EditorPrefs.GetString(PageKey, "https://squiimbus.itch.io/spacegame"));
    }

    private static void Publish(string url)
    {
        if (!TryParsePage(url, out string target))
        {
            EditorUtility.DisplayDialog("Publish To Itch", "That address does not look right. Open your game page on itch.io and copy the address from the browser bar. It looks like https://yourname.itch.io/space-game", "OK");
            return;
        }

        string projectFolder = Directory.GetParent(Application.dataPath).FullName;
        string gameFolder = Path.Combine(projectFolder, GameFolder);
        string toolsFolder = Path.Combine(projectFolder, ButlerFolder);
        string butler = Path.Combine(toolsFolder, "butler.exe");

        if (!File.Exists(butler) && !DownloadButler(toolsFolder))
        {
            return;
        }

        if (Directory.Exists(gameFolder))
        {
            Directory.Delete(gameFolder, true);
        }

        if (!TestBuildTools.BuildTo(Path.Combine(gameFolder, "SpaceGame.exe")))
        {
            return;
        }

        TestBuildTools.RemoveExtras(gameFolder);

        string version = DateTime.Now.ToString("yyyy.MM.dd-HHmm");
        string script = Path.Combine(toolsFolder, "publish.bat");
        StringBuilder lines = new StringBuilder();
        lines.AppendLine("@echo off");
        lines.AppendLine("echo Checking your itch.io sign-in. The first time, your browser opens: click Authorize.");
        lines.AppendLine("\"" + butler + "\" login");
        lines.AppendLine("if errorlevel 1 goto fail");
        lines.AppendLine("echo.");
        lines.AppendLine("echo Uploading version " + version + " to " + target + " ...");
        lines.AppendLine("\"" + butler + "\" push \"" + gameFolder + "\" " + target + ":windows --userversion " + version);
        lines.AppendLine("if errorlevel 1 goto fail");
        lines.AppendLine("echo.");
        lines.AppendLine("echo SUCCESS! The new version is on itch.io. Your friend's itch app will update by itself.");
        lines.AppendLine("pause");
        lines.AppendLine("exit /b 0");
        lines.AppendLine(":fail");
        lines.AppendLine("echo.");
        lines.AppendLine("echo Something went wrong. Copy the text in this window and send it to Claude.");
        lines.AppendLine("pause");
        File.WriteAllText(script, lines.ToString(), Encoding.ASCII);

        Process.Start(new ProcessStartInfo("cmd.exe", "/c \"\"" + script + "\"\"") { UseShellExecute = true, WorkingDirectory = toolsFolder });
    }

    private static bool TryParsePage(string url, out string target)
    {
        target = null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || !uri.Host.EndsWith(".itch.io", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string user = uri.Host.Substring(0, uri.Host.Length - ".itch.io".Length);
        string game = uri.AbsolutePath.Trim('/');
        if (user.Length == 0 || game.Length == 0 || game.Contains("/"))
        {
            return false;
        }

        target = user.ToLowerInvariant() + "/" + game.ToLowerInvariant();
        return true;
    }

    private static bool DownloadButler(string toolsFolder)
    {
        string zip = Path.Combine(toolsFolder, "butler.zip");
        try
        {
            Directory.CreateDirectory(toolsFolder);
            EditorUtility.DisplayProgressBar("Publish To Itch", "Downloading itch.io's upload tool (butler)...", 0.3f);
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (WebClient client = new WebClient())
            {
                client.DownloadFile(ButlerUrl, zip);
            }

            ZipFile.ExtractToDirectory(zip, toolsFolder);
            File.Delete(zip);
            return true;
        }
        catch (Exception error)
        {
            EditorUtility.DisplayDialog("Publish To Itch", "Could not download itch.io's upload tool:\n" + error.Message + "\n\nSend this message to Claude.", "OK");
            return false;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }
}
