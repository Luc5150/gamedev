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
    public const string TestBranch = "test";
    private const int TimeoutMilliseconds = 120000;

    [MenuItem("Tools/Save Progress")]
    public static void SaveProgress()
    {
        if (OnTestBuild())
        {
            EditorUtility.DisplayDialog("Save Progress", "You are on the test build right now, so nothing is saved from here. Use Tools > Back To Main first, then Save Progress.", "OK");
            return;
        }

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
        if (OnTestBuild())
        {
            EditorUtility.DisplayDialog("Publish To Itch", "You are on the test build, so nothing goes to itch.io from here. Use Tools > Back To Main first.", "OK");
            return false;
        }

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
        if (OnTestBuild())
        {
            UpdateTestBuild();
            return;
        }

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

    [MenuItem("Tools/Try Test Build", false, 0)]
    public static void TryTestBuild()
    {
        StringBuilder log = new StringBuilder();
        if (!PrepareAndCommit(log))
        {
            return;
        }

        string remote = RunForOutput("ls-remote --heads origin " + TestBranch, log);
        if (remote == null)
        {
            ShowFailure("Could not reach GitHub. Check your internet and try again.", log);
            return;
        }

        if (remote.Length == 0)
        {
            EditorUtility.DisplayDialog("Try Test Build", "There is no test build right now. Ask Claude to put one up.", "OK");
            return;
        }

        if (!Run("fetch origin " + TestBranch, log))
        {
            ShowFailure("Could not download the test build. Nothing was changed.", log);
            return;
        }

        if (!Run("checkout -B " + TestBranch + " origin/" + TestBranch, log))
        {
            Run("checkout " + Branch, new StringBuilder());
            ShowFailure("Could not switch to the test build. You are still on main and nothing was lost.", log);
            return;
        }

        AfterUpdate.Schedule("You are now on the TEST build and the facility was rebuilt. Press Play to try it.\n\nWhen you are done, use Tools > Back To Main.");
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/Try Test Build", true)]
    private static bool TryTestBuildCheck()
    {
        return !OnTestBuild();
    }

    [MenuItem("Tools/Back To Main", false, 1)]
    public static void BackToMain()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Back To Main", "Stop Play mode first, then try again.", "OK");
            return;
        }

        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();

        StringBuilder log = new StringBuilder();
        if (!PutAsideTestChanges(log))
        {
            return;
        }

        if (!Run("checkout " + Branch, log))
        {
            ShowFailure("Could not switch back to main. Nothing was lost. Ask Claude for help and paste this message.", log);
            return;
        }

        if (!PullLatest(log))
        {
            return;
        }

        AfterUpdate.Schedule("You are back on MAIN, with the latest update, and the facility was rebuilt.");
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/Back To Main", true)]
    private static bool BackToMainCheck()
    {
        return OnTestBuild();
    }

    public static bool OnTestBuild()
    {
        return CurrentBranch() == TestBranch;
    }

    private static string CurrentBranch()
    {
        string projectFolder = Directory.GetParent(Application.dataPath).FullName;
        string headFile = Path.Combine(projectFolder, ".git", "HEAD");
        if (!File.Exists(headFile))
        {
            return string.Empty;
        }

        string head = File.ReadAllText(headFile).Trim();
        const string prefix = "ref: refs/heads/";
        return head.StartsWith(prefix) ? head.Substring(prefix.Length) : string.Empty;
    }

    private static void UpdateTestBuild()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Get Latest Update", "Stop Play mode first, then try again.", "OK");
            return;
        }

        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();

        StringBuilder log = new StringBuilder();
        if (!PutAsideTestChanges(log))
        {
            return;
        }

        if (!Run("fetch origin " + TestBranch, log) || !Run("reset --hard origin/" + TestBranch, log))
        {
            ShowFailure("Could not download the newest test build. Nothing was lost.", log);
            return;
        }

        AfterUpdate.Schedule("You have the newest TEST build and the facility was rebuilt. Press Play to try it.\n\nWhen you are done, use Tools > Back To Main.");
        AssetDatabase.Refresh();
    }

    private static bool PutAsideTestChanges(StringBuilder log)
    {
        string changes = RunForOutput("status --porcelain", log);
        if (changes == null)
        {
            ShowFailure("Git did not answer. Is Git installed?", log);
            return false;
        }

        if (changes.Length == 0)
        {
            return true;
        }

        string message = "Test build leftovers " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        if (!Run("stash push --include-untracked -m \"" + message + "\"", log))
        {
            ShowFailure("Could not put your test-build changes aside. Nothing was changed. Ask Claude for help and paste this message.", log);
            return false;
        }

        return true;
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
        StringBuilder retryLog = new StringBuilder();
        if (Run("pull origin " + Branch + " --no-edit -X theirs", retryLog))
        {
            return true;
        }

        Run("merge --abort", new StringBuilder());
        log.AppendLine(retryLog.ToString());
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
