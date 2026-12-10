using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GitTools
{
    private const string Branch = "main";
    private const int TimeoutMilliseconds = 120000;

    [MenuItem("Tools/Save Progress")]
    public static void SaveProgress()
    {
        StringBuilder log = new StringBuilder();
        if (!PrepareAndCommit(log))
        {
            return;
        }

        if (!PullLatest(log))
        {
            return;
        }

        if (!Run("push origin " + Branch, log))
        {
            ShowFailure("Your work was saved on this PC, but it could not be uploaded to GitHub.", log);
            return;
        }

        EditorUtility.DisplayDialog("Save Progress", "Done! Your work is saved and uploaded to GitHub.", "OK");
    }

    public static bool SaveQuietly()
    {
        StringBuilder log = new StringBuilder();
        if (!PrepareAndCommit(log) || !PullLatest(log))
        {
            return false;
        }

        if (!Run("push origin " + Branch, log))
        {
            ShowFailure("Your work could not be uploaded to GitHub, so the background build cannot see it.", log);
            return false;
        }

        return true;
    }

    public static string OriginUrl()
    {
        return RunForOutput("remote get-url origin", new StringBuilder());
    }

    [MenuItem("Tools/Get Latest Update")]
    public static void GetLatestUpdate()
    {
        StringBuilder log = new StringBuilder();
        if (!PrepareAndCommit(log))
        {
            return;
        }

        if (!PullLatest(log))
        {
            return;
        }

        AfterUpdate.Schedule();
        AssetDatabase.Refresh();
    }

    private static bool PrepareAndCommit(StringBuilder log)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Git", "Stop Play mode first, then try again.", "OK");
            return false;
        }

        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();

        string branch = RunForOutput("rev-parse --abbrev-ref HEAD", log);
        if (branch == null)
        {
            ShowFailure("Git did not answer. Is Git installed?", log);
            return false;
        }

        if (branch != Branch)
        {
            ShowFailure("You are on the branch '" + branch + "', not '" + Branch + "'. Ask Claude for help.", log);
            return false;
        }

        if (!Run("add -A", log))
        {
            ShowFailure("Could not prepare your changes.", log);
            return false;
        }

        string changes = RunForOutput("status --porcelain", log);
        if (!string.IsNullOrEmpty(changes))
        {
            string message = "Progress saved " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            if (!Run("commit -m \"" + message + "\"", log))
            {
                ShowFailure("Could not save your changes.", log);
                return false;
            }
        }

        return true;
    }

    private static bool PullLatest(StringBuilder log)
    {
        if (Run("pull origin " + Branch + " --no-edit", log))
        {
            return true;
        }

        Run("merge --abort", new StringBuilder());
        ShowFailure("Could not download the latest version. Nothing was lost. Ask Claude for help and paste this message.", log);
        return false;
    }

    private static bool Run(string arguments, StringBuilder log)
    {
        return Execute(arguments, log, out _);
    }

    private static string RunForOutput(string arguments, StringBuilder log)
    {
        return Execute(arguments, log, out string output) ? output.Trim() : null;
    }

    private static bool Execute(string arguments, StringBuilder log, out string output)
    {
        output = string.Empty;
        string projectFolder = Directory.GetParent(Application.dataPath).FullName;

        ProcessStartInfo start = new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = projectFolder,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";

        try
        {
            EditorUtility.DisplayProgressBar("Git", "git " + arguments, 0.5f);
            using (Process process = Process.Start(start))
            {
                System.Threading.Tasks.Task<string> errorTask = process.StandardError.ReadToEndAsync();
                output = process.StandardOutput.ReadToEnd();
                if (!process.WaitForExit(TimeoutMilliseconds))
                {
                    process.Kill();
                    log.AppendLine("git " + arguments + " took too long and was stopped.");
                    return false;
                }

                string error = errorTask.Result;
                log.AppendLine("> git " + arguments);
                log.AppendLine(output.Trim());
                log.AppendLine(error.Trim());
                return process.ExitCode == 0;
            }
        }
        catch (Exception exception)
        {
            log.AppendLine("> git " + arguments);
            log.AppendLine(exception.Message);
            return false;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private static void ShowFailure(string message, StringBuilder log)
    {
        string details = log.ToString().Trim();
        UnityEngine.Debug.LogError(message + "\n" + details);
        if (details.Length > 1500)
        {
            details = "..." + details.Substring(details.Length - 1500);
        }

        EditorUtility.DisplayDialog("Git problem", message + "\n\nDetails (also in the Console):\n" + details, "OK");
    }
}
