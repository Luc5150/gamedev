using System;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

[InitializeOnLoad]
public static class LoadTimer
{
    private const string CompileStartKey = "LoadTimer.CompileStart";
    private const string PlayStartKey = "LoadTimer.PlayStart";

    static LoadTimer()
    {
        CompilationPipeline.compilationStarted -= OnCompilationStarted;
        CompilationPipeline.compilationStarted += OnCompilationStarted;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;

        string started = SessionState.GetString(CompileStartKey, string.Empty);
        if (started.Length > 0)
        {
            SessionState.EraseString(CompileStartKey);
            double seconds = (DateTime.UtcNow - new DateTime(long.Parse(started), DateTimeKind.Utc)).TotalSeconds;
            Debug.Log("Loading time: scripts recompiled and reloaded in " + seconds.ToString("0.0") + " s.");
        }
    }

    private static void OnCompilationStarted(object context)
    {
        if (SessionState.GetString(CompileStartKey, string.Empty).Length == 0)
        {
            SessionState.SetString(CompileStartKey, DateTime.UtcNow.Ticks.ToString());
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode)
        {
            SessionState.SetString(PlayStartKey, DateTime.UtcNow.Ticks.ToString());
        }
        else if (change == PlayModeStateChange.EnteredPlayMode)
        {
            string started = SessionState.GetString(PlayStartKey, string.Empty);
            SessionState.EraseString(PlayStartKey);
            if (started.Length > 0)
            {
                double seconds = (DateTime.UtcNow - new DateTime(long.Parse(started), DateTimeKind.Utc)).TotalSeconds;
                Debug.Log("Loading time: entered Play mode in " + seconds.ToString("0.0") + " s.");
            }
        }
    }
}
