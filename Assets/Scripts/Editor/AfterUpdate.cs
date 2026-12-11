using UnityEditor;

[InitializeOnLoad]
public static class AfterUpdate
{
    private const string PendingKey = "GetLatestUpdate.RebuildPending";
    private const string PublishKey = "GetLatestUpdate.AlsoPublishToItch";
    private const string MessageKey = "GetLatestUpdate.DoneMessage";
    private const string DefaultMessage = "Done! You have the latest version and the facility was rebuilt. Press Play to try it.";
    private const string PublishMenu = "Tools/Also Publish To Itch After Update";

    static AfterUpdate()
    {
        if (SessionState.GetBool(PendingKey, false))
        {
            EditorApplication.update -= WaitThenRebuild;
            EditorApplication.update += WaitThenRebuild;
        }
    }

    public static void Schedule()
    {
        Schedule(DefaultMessage);
    }

    public static void Schedule(string doneMessage)
    {
        SessionState.SetString(MessageKey, doneMessage);
        SessionState.SetBool(PendingKey, true);
        EditorApplication.update -= WaitThenRebuild;
        EditorApplication.update += WaitThenRebuild;
    }

    [MenuItem(PublishMenu)]
    private static void TogglePublish()
    {
        EditorPrefs.SetBool(PublishKey, !EditorPrefs.GetBool(PublishKey, false));
    }

    [MenuItem(PublishMenu, true)]
    private static bool TogglePublishCheck()
    {
        Menu.SetChecked(PublishMenu, EditorPrefs.GetBool(PublishKey, false));
        return true;
    }

    private static void WaitThenRebuild()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        EditorApplication.update -= WaitThenRebuild;
        if (!SessionState.GetBool(PendingKey, false))
        {
            return;
        }

        SessionState.SetBool(PendingKey, false);

        if (EditorUtility.scriptCompilationFailed)
        {
            EditorUtility.DisplayDialog("Get Latest Update", "The update downloaded, but there are red errors in the Console, so the game was not rebuilt. Send the errors to Claude.", "OK");
            return;
        }

        ProceduralFacilityBuilder.Build(false);

        if (EditorPrefs.GetBool(PublishKey, false) && !GitTools.OnTestBuild())
        {
            ItchPublisher.PublishInBackground();
            return;
        }

        EditorUtility.DisplayDialog("Get Latest Update", SessionState.GetString(MessageKey, DefaultMessage), "OK");
    }
}
